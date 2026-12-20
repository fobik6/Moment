"""Cloud drive bindings backed by local sync folders."""

from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timezone
import hashlib
import json
import os
import platform_support as desktop
from pathlib import Path
import tempfile
import threading
from urllib.parse import urlsplit
import uuid
import webbrowser

import cloud_auth as auth
import cloud_dav as dav
import cloud_jobs as jobs
import time
import shutil
import web_api
from catalog_store import _library_lock

CATALOG = {
    "baidu": ("百度网盘", "#06A7FF"),
    "aliyun": ("阿里云盘", "#6366F1"),
    "quark": ("夸克网盘", "#2563EB"),
    "xunlei": ("迅雷云盘", "#0EA5E9"),
    "pan115": ("115 网盘", "#F97316"),
    "pan123": ("123 云盘", "#10B981"),
    "tianyi": ("天翼云盘", "#E11D48"),
    "webdav": ("坚果云 / WebDAV", "#8B5CF6"),
}
PROVIDER_URLS = {
    "baidu": dict(officialUrl="https://pan.baidu.com/", consoleUrl="https://pan.baidu.com/union/"),
    "aliyun": dict(officialUrl="https://www.alipan.com/", consoleUrl="https://www.alipan.com/developer"),
    "quark": dict(officialUrl="https://pan.quark.cn/"),
    "xunlei": dict(officialUrl="https://pan.xunlei.com/"),
    "pan115": dict(officialUrl="https://115.com/"),
    "pan123": dict(officialUrl="https://www.123pan.com/", consoleUrl="https://www.123pan.com/developer"),
    "tianyi": dict(officialUrl="https://cloud.189.cn/"),
    "webdav": dict(officialUrl="https://www.jianguoyun.com/"),
}
TRANSFER_SLOTS = threading.BoundedSemaphore(35)
EXECUTOR = ThreadPoolExecutor(max_workers=3, thread_name_prefix="cloud-xfer")
CONFIG_LOCK = threading.Lock()
TASK_LOCK = threading.Lock()
TASKS = {}


def now():
    return datetime.now(timezone.utc).isoformat()


def human(size):
    for unit in ("B", "KB", "MB", "GB", "TB"):
        if size < 1024 or unit == "TB":
            return f"{size:g} B" if unit == "B" else f"{size:.1f} {unit}"
        size /= 1024


def save(path, config):
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = tempfile.NamedTemporaryFile(
        dir=path.parent, mode="w", encoding="utf8", delete=False
    )
    try:
        with tmp:
            json.dump(config, tmp, ensure_ascii=False)
        os.replace(tmp.name, path)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


def folder(config, pid):
    if pid not in CATALOG or pid not in config:
        raise ValueError("Drive not connected")
    base = Path(config[pid]["sync_dir"])
    if not base.is_absolute() or base.resolve() != base or not base.is_dir():
        raise ValueError("Sync directory unavailable")
    return base


def safe_path(base, name):
    parts = name.split("/")
    if any(
        not p
        or p.rstrip(" .") != p
        or ":" in p
        or "\\" in p
        or "\x00" in p
        or web_api.reserved_name(p)
        for p in parts
    ):
        raise ValueError("Invalid cloud path")
    path = base.joinpath(*parts)
    if path.resolve() != path:
        raise ValueError("Linked paths are not supported")
    return path


def listing(base):
    for directory, dirs, names in os.walk(base):
        parent = Path(directory)
        dirs[:] = [d for d in dirs if (parent / d).resolve() == parent / d]
        for name in names:
            if name.startswith(".moment-part-"):
                continue
            path = parent / name
            rel = path.relative_to(base).as_posix()
            try:
                if not safe_path(base, rel).is_file():
                    continue
                stat = path.stat()
            except (ValueError, OSError, RuntimeError):
                continue
            ext = path.suffix.lower()
            kind = (
                "photo"
                if ext in web_api.formats.PHOTO_EXTS
                else (
                    "audio"
                    if ext in web_api.formats.AUDIO_EXTS
                    else "video" if ext in web_api.formats.VIDEO_EXTS else "document"
                )
            )
            yield dict(
                name=name,
                rel_path=rel,
                size=stat.st_size,
                size_human=human(stat.st_size),
                modified_at=datetime.fromtimestamp(
                    stat.st_mtime, timezone.utc
                ).isoformat(),
                ext=ext[1:],
                kind=kind,
            )


def provider(config, pid):
    name, color = CATALOG[pid]
    entry = config.get(pid, {})
    count = size = 0
    if entry and not entry.get("remote") and Path(entry["sync_dir"]).is_dir():
        for item in listing(folder(config, pid)):
            count += 1
            size += item["size"]
    size = entry.get("used_bytes", size)
    available = bool(auth.profile(pid))
    return dict(
        **PROVIDER_URLS[pid],
        oauth_available=available,
        oauthConfigured=available,
        oauthTemplate=auth.TEMPLATES.get(pid, {}).copy(),
        defaultSyncDir=str(desktop.library_base() / "Cloud" / name),
        mode=entry.get("mode", "local"),
        remote=entry.get("remote", False),
        nickname=entry.get("nickname", ""),
        paused=entry.get("paused", False),
        last_sync=entry.get("last_sync"),
        total_bytes=entry.get("total_bytes"),
        avatar="",
        id=pid,
        provider_id=pid,
        name=name,
        color=color,
        connected=bool(entry),
        account_label=entry.get("account_label", ""),
        auth_mode=entry.get("auth_mode", "local_sync"),
        sync_dir=entry.get("sync_dir", ""),
        file_count=entry.get("file_count", count),
        used_bytes=size,
        used_bytes_human=human(size),
    )


def connect(root, config, pid, data):
    mode = data.get("auth_mode", "local_sync")
    url = data.get("webdav_url") or ""
    token = data.get("token") or ""
    label = data.get("account_label") or ""
    sync = data.get("sync_dir") or ""
    if not all(isinstance(v, str) for v in (url, token, label, sync)):
        raise ValueError("Invalid connection details")
    if mode not in ("local_sync", "token", "webdav") or (
        mode == "token" and not token.strip()
    ):
        raise ValueError("Invalid authentication details")
    if mode != "local_sync":
        url = auth.endpoint(url or auth.profile(pid).get("dav", ""))
        secret = dict(url=url)
        if mode == "token":
            secret.update(access=token.strip())
        else:
            if not data.get("username") or not data.get("password"):
                raise ValueError("请填写账号和应用专用密码")
            secret.update(username=data["username"], password=data["password"])
        return remote(root, config, pid, secret, label, mode)
    if not sync.strip():
        raise ValueError("请选择已有的网盘同步文件夹")
    base = Path(sync)
    if not base.is_dir() or base.resolve().parent == base.resolve():
        raise ValueError("请选择有效子目录，不能使用整个磁盘")
    if not base.is_absolute() or (not sync and base.resolve() != base):
        raise ValueError("Invalid sync directory")
    base = base.resolve()
    if root.is_relative_to(base) or base.is_relative_to(root):
        raise ValueError("Sync directory cannot contain the library")
    for other, entry in config.items():
        path = Path(entry["sync_dir"])
        if (
            other != pid
            and entry.get("sync_dir")
            and (base.is_relative_to(path) or path.is_relative_to(base))
        ):
            raise ValueError("Overlapping sync directories")
    base.mkdir(parents=True, exist_ok=True)
    config[pid] = dict(
        connected=True,
        account_label=label.strip(),
        auth_mode=mode,
        sync_dir=str(base),
        mode="local",
        binding=uuid.uuid4().hex,
    )
    auth.store(root, pid, None)


def copy_file(src, dest, task=None):
    dest.parent.mkdir(parents=True, exist_ok=True)
    before = src.stat()
    digest = hashlib.sha256()
    tmp = tempfile.NamedTemporaryFile(
        dir=dest.parent, prefix=".moment-part-", delete=False
    )
    path = Path(tmp.name)
    try:
        with tmp, src.open("rb") as stream:
            while block := stream.read(256 * 1024):
                tmp.write(block)
                digest.update(block)
                if task:
                    jobs.tick(task, tmp.tell(), "复制中")
        if task:
            jobs.tick(task, before.st_size, "校验中")
        if web_api.digest(path) != digest.hexdigest():
            raise ValueError("Copy verification failed")
        # Publish without overwriting a different file.
        try:
            if os.name == "nt":
                path.rename(dest)
            else:
                os.link(path, dest)
        except FileExistsError:
            if dest.is_symlink() or web_api.digest(dest) != digest.hexdigest():
                raise ValueError("Destination file already exists")
        if task and task["mode"] == "move":
            current = src.stat()
            if (
                not os.path.samestat(before, current)
                or before.st_mtime_ns != current.st_mtime_ns
                or before.st_size != current.st_size
                or src.samefile(dest)
            ):
                raise ValueError("Source changed during transfer")
            src.unlink()
    finally:
        path.unlink(missing_ok=True)


def selection(data, key):
    values = data.get(key)
    if (
        not isinstance(values, list)
        or not values
        or not all(isinstance(v, str) and v for v in values)
    ):
        raise ValueError("Invalid selection")
    return list(dict.fromkeys(values))


def remote(root, config, pid, secret, label, mode):
    items, quota = dav.scan(root, secret)
    quota["file_count"] = len(items)
    quota.setdefault("used_bytes", sum(item["size"] for item in items))
    auth.store(root, pid, secret)
    config[pid] = dict(
        remote=True,
        connected=True,
        auth_mode=mode,
        mode="browser",
        account_label=label.strip(),
        nickname=secret.get("username", ""),
        sync_dir="",
        binding=uuid.uuid4().hex,
        **quota,
    )


def read(root):
    path = auth.home(root) / "drives.json"
    if path.exists():
        return json.loads(path.read_text(encoding="utf8"))
    old = root / ".moment-cloud-drives.json"
    if not old.is_file():
        return {}
    legacy = json.loads(old.read_text(encoding="utf8"))
    # Never label legacy sandbox folders as authorized cloud accounts.
    return {
        pid: dict(
            auth_mode="local_sync",
            mode="local",
            sync_dir=e["sync_dir"],
            account_label=e.get("account_label", ""),
        )
        for pid, e in legacy.items()
        if pid in CATALOG
        and e.get("sync_dir")
        and Path(e["sync_dir"]).is_absolute()
        and not Path(e["sync_dir"]).resolve().is_relative_to(root)
        and not root.is_relative_to(Path(e["sync_dir"]).resolve())
    }


def checkpoint(root, task):
    record = {
        k: v for k, v in task.items() if not k.startswith("_") or k == "_bindings"
    }
    save(auth.home(root) / "tasks" / (task["id"] + ".json"), record)


def restore(root):
    with TASK_LOCK:
        if root in TASKS:
            return
        tasks = []
        for path in (auth.home(root) / "tasks").glob("*.json"):
            try:
                task = json.loads(path.read_text(encoding="utf8"))
                if (
                    path.stem != task["id"]
                    or len(path.stem) != 32
                    or not path.stem.isalnum()
                ):
                    continue
                if task["status"] in ("running", "queued"):
                    task.update(status="paused", phase="等待继续", speed=0, eta=None)
                tasks.append(task)
            except (ValueError, KeyError, OSError, TypeError):
                continue
        TASKS[root] = sorted(tasks, key=lambda t: t["created_at"], reverse=True)


def public(task):
    return dict(
        {
            k: v
            for k, v in task.copy().items()
            if not k.startswith("_") and k != "items"
        },
        completed_files=task["index"],
    )


def run(root, task, cfg):
    task.update(status="running", error="")
    for attempt in range(3):
        try:
            jobs.perform(root, task, cfg, safe_path, copy_file, checkpoint)
            if task.get("sync"):
                with CONFIG_LOCK:
                    current = read(root)
                    pid = task["source_provider"]
                    if current.get(pid, {}).get("binding") == cfg[pid].get("binding"):
                        current[pid]["last_sync"] = now()
                        save(auth.home(root) / "drives.json", current)
            task.update(
                status="completed",
                progress=100,
                phase="已完成",
                error="",
                finished_at=now(),
            )
            break
        except jobs.Pause:
            task.update(status="paused", phase="已暂停")
            break
        except Exception as exc:
            error = jobs.reason(exc)
            if error in (auth.LIMITED, auth.NETWORK) and attempt < 2:
                task.update(phase="排队重试", error=error)
                time.sleep(2 ** (attempt + 1))
                continue
            task.update(
                status="failed", error=error, phase="传输失败", finished_at=now()
            )
            break
    with TASK_LOCK:
        task.update(speed=0, eta=None)
        if task in TASKS.get(root, []):
            checkpoint(root, task)


def submit(root, task, cfg):
    if not TRANSFER_SLOTS.acquire(blocking=False):
        raise ValueError("传输队列已满，请稍后再试")
    old = task.copy()
    try:
        task.update(status="queued", pause_requested=False, finished_at=None, error="")
        checkpoint(root, task)
        future = EXECUTOR.submit(run, root, task, cfg)
    except BaseException:
        task.update(old)
        TRANSFER_SLOTS.release()
        raise
    future.add_done_callback(lambda _: TRANSFER_SLOTS.release())


def enqueue(root, pid, target, items, mode, cfg, sync=False):
    size = sum(i["size"] for i in items)
    if cfg[pid].get("remote"):
        dav.check(root, max((i["size"] for i in items), default=0))
    task = dict(
        id=uuid.uuid4().hex,
        source_provider=pid,
        target_provider=target,
        source_name=CATALOG[pid][0],
        target_name="本地文件夹" if sync else CATALOG[target][0],
        files=[i["name"] for i in items],
        items=items,
        mode=mode,
        sync=sync,
        phase="等待中",
        progress=0,
        index=0,
        verified=0,
        bytes_transferred=0,
        total_bytes=size,
        bytes_total=size,
        bytes_done=0,
        speed=0,
        eta=None,
        created_at=now(),
        _bindings=[cfg[k].get("binding") for k in (pid, target)],
    )
    with TASK_LOCK:
        tasks = TASKS.setdefault(root, [])
        if sync and any(
            t["sync"]
            and t["source_provider"] == pid
            and t["_bindings"][0] == cfg[pid].get("binding")
            and t["status"] in ("running", "queued", "paused")
            for t in tasks
        ):
            raise ValueError("已有同步任务，请在传输中心查看")
        submit(root, task, cfg)
        tasks.insert(0, task)
        for old in tasks[200:]:
            if old["finished_at"]:
                (auth.home(root) / "tasks" / (old["id"] + ".json")).unlink(
                    missing_ok=True
                )
                tasks.remove(old)
        return dict(ok=True, task=public(task), task_id=task["id"])


def control(root, data, cfg):
    with TASK_LOCK:
        task = next(
            (t for t in TASKS.get(root, []) if t["id"] == data.get("task_id")), None
        )
        if not task:
            raise ValueError("找不到传输记录")
        cmd = data.get("command")
        if cmd == "pause" and task["status"] in ("running", "queued"):
            task["pause_requested"] = True
        elif (cmd, task["status"]) in (("resume", "paused"), ("retry", "failed")):
            keys = (task["source_provider"], task["target_provider"])
            if (
                any(k not in cfg for k in keys)
                or [cfg[k].get("binding") for k in keys] != task["_bindings"]
            ):
                raise ValueError("连接已更改，请重新选择文件")
            if task["sync"] and (
                cfg[keys[0]].get("paused") or cfg[keys[0]].get("mode") != "sync"
            ):
                raise ValueError("请先在账号设置中恢复同步")
            submit(root, task, cfg)
        else:
            raise ValueError("任务状态已变化，请刷新")
        return dict(ok=True, task=public(task))


def files(root, cfg, pid):
    if not cfg[pid].get("remote"):
        return list(listing(folder(cfg, pid)))
    items, quota = dav.scan(root, auth.credentials(root, pid))
    quota["file_count"] = len(items)
    quota.setdefault("used_bytes", sum(item["size"] for item in items))
    with CONFIG_LOCK:
        current = read(root)
        if current.get(pid, {}).get("binding") != cfg[pid].get("binding"):
            raise ValueError("连接已变化，请刷新")
        if any(current[pid].get(k) != v for k, v in quota.items()):
            current[pid].update(quota)
            cfg[pid].update(quota)
            save(auth.home(root) / "drives.json", current)
    for item in items:
        ext = "." + item["ext"]
        item.update(
            size_human=human(item["size"]),
            kind=(
                "photo"
                if ext in web_api.formats.PHOTO_EXTS
                else (
                    "audio"
                    if ext in web_api.formats.AUDIO_EXTS
                    else "video" if ext in web_api.formats.VIDEO_EXTS else "document"
                )
            ),
        )
    return items


def sync_now(root, cfg, pid):
    entry = cfg[pid]
    if not entry.get("remote") or entry.get("mode") != "sync" or entry.get("paused"):
        raise ValueError("请先启用文件夹同步")
    base = folder(cfg, pid)
    items = [
        i for i in files(root, cfg, pid) if not safe_path(base, i["name"]).exists()
    ]
    if sum(i["size"] for i in items) > shutil.disk_usage(base).free:
        raise ValueError("本地同步目录空间不足")
    with CONFIG_LOCK:
        current = read(root)
        if current.get(pid) != entry:
            raise ValueError("同步设置已变化")
        if not items:
            current[pid]["last_sync"] = now()
            save(auth.home(root) / "drives.json", current)
            return dict(ok=True, uploaded=0)
        return enqueue(root, pid, pid, items, "copy", cfg, True)


WATCHING = set()


def startup():
    root = Path(web_api.get_library_root()["root"]).resolve()
    with CONFIG_LOCK:
        if (auth.home(root) / "drives.json").is_file():
            watch(root)


def watch(root):
    restore(root)
    if root in WATCHING:
        return
    WATCHING.add(root)

    def worker():
        while True:
            time.sleep(300)
            with CONFIG_LOCK:
                cfg = read(root)
                if not any(e.get("mode") == "sync" for e in cfg.values()):
                    WATCHING.discard(root)
                    return
            for pid, entry in cfg.items():
                if entry.get("mode") == "sync" and not entry.get("paused"):
                    try:
                        sync_now(root, cfg, pid)
                    except Exception as exc:
                        import logging

                        logging.warning("Cloud sync %s: %s", pid, jobs.reason(exc))

    threading.Thread(target=worker, daemon=True).start()


def request(action, data):
    if action == "open-official":
        if not isinstance(data, dict):
            raise ValueError("Expected JSON object")
        pid = data.get("provider")
        target = data.get("target", "official")
        if not isinstance(pid, str) or pid not in CATALOG:
            raise ValueError("Unknown provider")
        if target not in ("official", "console"):
            raise ValueError("Unknown target")
        url = PROVIDER_URLS.get(pid, {}).get(target + "Url", "")
        if not url.startswith("https://") or not urlsplit(url).hostname:
            raise ValueError("Provider URL unavailable")
        if os.getenv("MOMENT_ELECTRON"):
            desktop.open_target(url)
        else:
            webbrowser.open(url, new=2)
        return dict(ok=True, provider=pid, url=url)
    if action in ("oauth/config", "oauth/config/read") and isinstance(data, dict):
        pid = data.get("provider_id") or data.get("provider")
        if pid not in CATALOG:
            raise ValueError("Unknown provider")
        return dict(ok=True, **auth.app_config(pid, data if action == "oauth/config" else None))
    if action == "oauth/start":
        action = "oauth"
    if (
        not isinstance(data, dict)
        or not isinstance(data.get("root"), str)
        or not data["root"].strip()
    ):
        raise ValueError("Library root required")
    root = Path(data["root"]).resolve()
    restore(root)
    path = auth.home(root) / "drives.json"
    pid = data.get(
        "source_provider" if action == "transfer" else "provider_id"
    ) or data.get("provider")
    if action in ("transfers/list", "transfers/clear"):
        with TASK_LOCK:
            tasks = TASKS.setdefault(root, [])
            if action.endswith("clear"):
                for old in tasks:
                    if old["finished_at"]:
                        (auth.home(root) / "tasks" / (old["id"] + ".json")).unlink(
                            missing_ok=True
                        )
                tasks[:] = [t for t in tasks if not t["finished_at"]]
            return dict(ok=True, tasks=[public(t) for t in tasks])
    if action == "clear":
        jobs.clear(root)
        return dict(ok=True, cache=dav.space(root))
    if action == "network":
        return dict(ok=True, network=auth.network(root, data))
    with CONFIG_LOCK:
        cfg = read(root)
        if action == "control":
            return control(root, data, cfg)
        if action in ("providers", "status"):
            if any(e.get("mode") == "sync" for e in cfg.values()):
                watch(root)
        elif pid not in CATALOG:
            raise ValueError("Unknown provider")
        elif action in ("oauth", "connect", "disconnect") and any(
            t["status"] in ("running", "queued")
            and pid in (t["source_provider"], t["target_provider"])
            for t in TASKS.get(root, [])
        ):
            raise ValueError("请先暂停该账号的传输任务")
        elif action == "oauth":

            def finish(secret, record):
                with CONFIG_LOCK:
                    if auth.AUTH.get(root) is not record:
                        return
                    if any(
                        t["status"] in ("running", "queued")
                        and pid in (t["source_provider"], t["target_provider"])
                        for t in TASKS.get(root, [])
                    ):
                        raise ValueError("请先暂停该账号的传输任务")
                    current = read(root)
                    if not secret.get("url"):
                        raise ValueError("授权已完成，文件访问还需配置兼容的 WebDAV 地址")
                    remote(root, current, pid, secret, "", "oauth")
                    save(path, current)

            auth.start(root, pid, finish)
            return dict(ok=True)
        elif action in ("connect", "disconnect", "settings"):
            if action == "connect":
                connect(root, cfg, pid, data)
                auth.AUTH.pop(root, None)
            elif action == "disconnect":
                auth.AUTH.pop(root, None)
                auth.store(root, pid, None)
                cfg.pop(pid, None)
            else:
                entry = cfg.get(pid, {})
                if not entry.get("remote"):
                    raise ValueError("本地目录由网盘客户端管理")
                mode = data.get("mode", entry["mode"])
                if mode not in ("browser", "sync"):
                    raise ValueError("同步模式无效")
                if mode == "sync":
                    base = Path(
                        data.get("sync_dir")
                        or entry.get("sync_dir")
                        or auth.home(root) / "sync" / pid
                    )
                    if (
                        not base.is_absolute()
                        or base.resolve() != base
                        or base.parent == base
                        or base.is_relative_to(root)
                        or root.is_relative_to(base)
                    ):
                        raise ValueError("请选择独立的同步子目录")
                    for other, e in cfg.items():
                        if other != pid and e.get("sync_dir"):
                            dest = Path(e["sync_dir"])
                            if base.is_relative_to(dest) or dest.is_relative_to(base):
                                raise ValueError("同步目录不能重叠")
                    base.mkdir(parents=True, exist_ok=True)
                    entry["sync_dir"] = str(base)
                    watch(root)
                entry.update(mode=mode, paused=bool(data.get("paused", False)))
                with TASK_LOCK:
                    for t in TASKS.get(root, []):
                        if (
                            t["sync"]
                            and t["source_provider"] == pid
                            and t["_bindings"][0] == entry.get("binding")
                        ):
                            if mode != "sync" or entry["paused"]:
                                t["pause_requested"] = True
                            elif t["status"] == "paused":
                                submit(root, t, cfg)
            save(path, cfg)
            return dict(ok=True, provider=provider(cfg, pid))
        elif pid not in cfg:
            raise ValueError("请先连接网盘")
    if action in ("providers", "status"):
        return dict(
            ok=True,
            providers=[provider(cfg, k) for k in CATALOG],
            cache=dav.space(root),
            network=auth.network(root),
            oauth=auth.AUTH.get(root, {}),
        )
    if action == "sync":
        return sync_now(root, cfg, pid)
    if action == "files":
        return dict(ok=True, files=files(root, cfg, pid))
    if action == "upload-from-library":
        ids = selection(data, "media_ids")
        with _library_lock(root):
            snapshot = web_api.library_snapshot(root)
            with snapshot.lock:
                media = {str(m["id"]): m for m in snapshot.media}
            if any(k not in media for k in ids):
                raise ValueError("Unknown media ID")
            sources = [web_api.library_file(root, media[k]["file"]) for k in ids]
        for src in sources:
            if cfg[pid].get("remote"):
                dav.upload(
                    root,
                    auth.credentials(root, pid),
                    src.name,
                    src,
                    lambda _: None,
                    lambda: None,
                )
            else:
                copy_file(src, safe_path(folder(cfg, pid), src.name))
        return dict(ok=True, uploaded=len(ids))
    names = selection(data, "file_names")
    if cfg[pid].get("remote"):
        by_name = {i["name"]: i for i in files(root, cfg, pid)}
        if not all(n in by_name for n in names):
            raise ValueError("文件已变化，请刷新")
        items = [by_name[n] for n in names]
    else:
        paths = [safe_path(folder(cfg, pid), n) for n in names]
        if not all(p.is_file() for p in paths):
            raise ValueError("Missing cloud file")
        items = [dict(name=n, size=p.stat().st_size) for n, p in zip(names, paths)]
    if action == "download-to-library":
        key = uuid.uuid4().hex
        dav.cache(root).mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=dav.cache(root)) as tmp:
            try:
                if cfg[pid].get("remote"):
                    jobs.reserve(root, key, sum(i["size"] for i in items))
                    paths = []
                    for i in items:
                        dest = safe_path(Path(tmp), i["name"])
                        dav.download(
                            root, auth.credentials(root, pid), i, dest, lambda _: None
                        )
                        paths.append(dest)
                with _library_lock(root):
                    result = web_api.library_request(
                        "/library/import",
                        dict(root=str(root), paths=list(map(str, paths))),
                    )
                    web_api.invalidate_library(root)
                return dict(ok=True, **result)
            finally:
                jobs.release(root, key)
    target = data.get("target_provider")
    mode = data.get("mode", "copy")
    if (
        action != "transfer"
        or target == pid
        or target not in cfg
        or mode not in ("copy", "move")
    ):
        raise ValueError("Invalid transfer")
    if (cfg[pid].get("remote") or cfg[target].get("remote")) and (
        mode == "move" or any("/" in n for n in names)
    ):
        raise ValueError("远程传输仅支持根目录文件复制")
    with CONFIG_LOCK:
        current = read(root)
        if any(current.get(k) != cfg[k] for k in (pid, target)):
            raise ValueError("账号已变化，请重新选择文件")
        return enqueue(root, pid, target, items, mode, cfg)
