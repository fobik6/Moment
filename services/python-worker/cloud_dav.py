"""HTTPS WebDAV root collection. No overwrites, no remote deletion."""

import base64
import json
import hashlib
import shutil
from pathlib import Path
from urllib.parse import quote, unquote, urlsplit
from defusedxml import ElementTree
import cloud_auth as auth

LIMIT = 5 * 1024**3
BLOCK = 256 * 1024


def cache(root):
    return auth.home(root) / "cache"


def space(root):
    base = cache(root)
    base.mkdir(parents=True, exist_ok=True)
    used = 0
    for f in base.glob("*.part"):
        try:
            if f.is_file():
                used += f.stat().st_size
        except FileNotFoundError:
            continue
    return dict(
        bytes=used,
        limit=LIMIT,
        free=shutil.disk_usage(base).free,
    )


def check(root, size):
    info = space(root)
    if size > min(info["free"], LIMIT - info["bytes"]):
        raise ValueError("本地缓存不足，请清理缓存或分批传输")


def headers(secret):
    if "access" in secret:
        return {"Authorization": "Bearer " + secret["access"]}
    pair = secret["username"] + ":" + secret["password"]
    return {"Authorization": "Basic " + base64.b64encode(pair.encode()).decode()}


def call(root, secret, method, name="", **kwargs):
    if name and ("/" in name or "\\" in name or name in (".", "..")):
        raise ValueError("当前仅支持网盘根目录文件")
    url = secret["url"].rstrip("/") + "/" + quote(name, safe="")
    return auth.http(
        root,
        method,
        url,
        headers={**headers(secret), **kwargs.pop("headers", {})},
        **kwargs,
    )


def scan(root, secret):
    body = b'<propfind xmlns="DAV:"><prop><resourcetype/><getcontentlength/><getlastmodified/><quota-used-bytes/><quota-available-bytes/><getetag/></prop></propfind>'
    with call(
        root,
        secret,
        "PROPFIND",
        data=body,
        headers={"Depth": "1", "Content-Type": "application/xml"},
    ) as res:
        if res.status_code != 207:
            raise ValueError("请检查 WebDAV 地址和授权")
        buf = res.raw.read(8 * 1024**2 + 1, decode_content=True)
        if len(buf) > 8 * 1024**2:
            raise ValueError("目录过大，请选择较小的 WebDAV 子目录")
        try:
            tree = ElementTree.fromstring(buf)
        except ElementTree.ParseError:
            raise ValueError("无效的 WebDAV 响应") from None
    files, quota = [], {}
    base = unquote(urlsplit(secret["url"]).path).rstrip("/")
    for row in tree.findall("{DAV:}response"):
        path = unquote(urlsplit(row.findtext("{DAV:}href", "")).path).rstrip("/")
        props = next(
            (
                p.find("{DAV:}prop")
                for p in row.findall("{DAV:}propstat")
                if " 200 " in p.findtext("{DAV:}status", "")
            ),
            None,
        )
        if props is None:
            continue
        if path == base:
            quota["verified"] = True
            used = props.findtext("{DAV:}quota-used-bytes", "")
            free = props.findtext("{DAV:}quota-available-bytes", "")
            if used.isdecimal() and free.isdecimal():
                quota.update(used_bytes=int(used), total_bytes=int(used) + int(free))
            continue
        if props.find(".//{DAV:}collection") is not None or not path.startswith(
            base + "/"
        ):
            continue
        name = path[len(base) + 1 :]
        if not name or "/" in name or "\\" in name or name in (".", ".."):
            continue
        size = props.findtext("{DAV:}getcontentlength", "")
        if not size.isdecimal():
            continue
        files.append(
            dict(
                name=name,
                rel_path=name,
                size=int(size),
                ext=Path(name).suffix[1:].lower(),
                etag=props.findtext("{DAV:}getetag", ""),
                modified_at=props.findtext("{DAV:}getlastmodified", ""),
            )
        )
    if not quota.pop("verified", False):
        raise ValueError("未能确认 WebDAV 根目录，请检查地址")
    return files, quota


def metadata(path):
    return path.with_suffix(".part.json")


def identity(item):
    return json.dumps([item["name"], item["size"], item.get("etag"), item.get("sha256")])


def resume_size(path, item):
    if not item.get("etag") or item["etag"].startswith("W/"):
        return 0
    try:
        with metadata(path).open("rb") as stream:
            matches = stream.read(16384) == identity(item).encode()
        if matches:
            size = path.stat().st_size
            return size if size <= item["size"] else 0
    except FileNotFoundError:
        pass
    return 0


def verify_digest(path, item, headers):
    expected = item.get("sha256") or headers.get("X-Checksum-Sha256")
    if expected:
        digest = hashlib.sha256()
        with path.open("rb") as stream:
            while block := stream.read(BLOCK):
                digest.update(block)
        if digest.hexdigest() != expected.lower():
            metadata(path).unlink(missing_ok=True)
            raise ValueError("SHA-256 mismatch")


def download(root, secret, item, path, tick):
    offset = resume_size(path, item)
    if offset and offset == item["size"]:
        with call(root, secret, "HEAD", item["name"], headers={"Accept-Encoding": "identity"}) as res:
            if (res.status_code == 200 and res.headers.get("ETag") == item["etag"]
                    and res.headers.get("Content-Length") == str(offset)):
                verify_digest(path, item, res.headers)
                return
        offset = 0
    if not offset:
        metadata(path).unlink(missing_ok=True)
        path.unlink(missing_ok=True)
    extra = {"Accept-Encoding": "identity"}
    if item.get("etag") and not item["etag"].startswith("W/"):
        extra["If-Match"] = item["etag"]
    if offset:
        extra["Range"] = f"bytes={offset}-"
    check(root, item["size"] - offset)
    with call(root, secret, "GET", item["name"], headers=extra) as res:
        if res.status_code == 206:
            if res.headers.get("Content-Range") != f"bytes {offset}-{item['size'] - 1}/{item['size']}":
                raise ValueError("断点位置无效")
        elif res.status_code == 200:
            offset = 0
        else:
            raise ValueError("下载响应无效")
        if item.get("etag") and res.headers.get("ETag", item["etag"]) != item["etag"]:
            raise ValueError("ETag mismatch")
        if int(res.headers.get("Content-Length", item["size"] - offset)) != item["size"] - offset:
            raise ValueError("Content-Length mismatch")
        if not offset:
            path.write_bytes(b"")
            check(root, item["size"])
            metadata(path).write_bytes(identity(item).encode())
        with path.open("ab" if offset else "wb") as out:
            for chunk in res.iter_content(BLOCK):
                if out.tell() + len(chunk) > item["size"]:
                    raise ValueError("源文件大小变化，请重新读取目录")
                out.write(chunk)
                tick(out.tell())
            if out.tell() != item["size"]:
                raise ValueError(auth.NETWORK)

    verify_digest(path, item, res.headers)


def upload(root, secret, name, path, tick, verify):
    class Reader:
        def __len__(self):
            return path.stat().st_size

        def read(self, n=-1):
            chunk = stream.read(n)
            tick(stream.tell())
            return chunk

    with path.open("rb") as stream:
        try:
            with call(
                root,
                secret,
                "PUT",
                name,
                data=Reader() if path.stat().st_size else b"",
                headers={
                    "If-None-Match": "*",
                    "Content-Type": "application/octet-stream",
                },
            ):
                pass
        except ValueError as exc:
            if str(exc) != "目标已存在同名文件":
                raise
    verify()
    with call(root, secret, "GET", name) as res, path.open("rb") as stream:
        for chunk in res.iter_content(BLOCK):
            if stream.read(len(chunk)) != chunk:
                raise ValueError("目标文件内容不一致，未覆盖同名文件")
        if stream.read(1):
            raise ValueError("上传校验失败")
