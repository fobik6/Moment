"""Per-library credentials and native browser OAuth for DAV-capable endpoints."""

import sys
import base64
import ctypes as c
import hashlib
import json
import os
import secrets
import threading
import time
import subprocess
import shutil
import tempfile
import webbrowser
from http.server import HTTPServer, BaseHTTPRequestHandler
import platform_support as desktop
from pathlib import Path
from urllib.parse import urlsplit, parse_qs, urlencode
from urllib.request import getproxies

import requests

AUTH = {}
LOCK = threading.RLock()
NETWORK = "当前网络无法连接该网盘，请检查代理或切换网络"
EXPIRED = "授权已过期或权限不足，请重新登录"
LIMITED = "网盘限流，请稍后重试"


def home(root):
    key = hashlib.sha256(os.fsencode(root)).hexdigest()
    return desktop.data_dir() / "cloud" / key


def endpoint(url):
    p = urlsplit(url)
    if (
        p.scheme != "https"
        or not p.hostname
        or p.username is not None
        or p.fragment
        or p.query
        or "\\" in url
        or any(ch.isspace() for ch in url)
    ):
        raise ValueError("请使用不含密码和参数的 HTTPS 地址")
    return url


TEMPLATES = {
    "baidu": dict(authorizeUrl="https://openapi.baidu.com/oauth/2.0/authorize",
                  tokenUrl="https://openapi.baidu.com/oauth/2.0/token",
                  scope="basic,netdisk", docsHint="百度网盘开放平台 https://pan.baidu.com/union/"),
    "aliyun": dict(authorizeUrl="https://openapi.alipan.com/oauth/authorize",
                   tokenUrl="https://openapi.alipan.com/oauth/access_token",
                   scope="user:base,file:all:read,file:all:write",
                   docsHint="阿里云盘开放平台 https://www.alipan.com/developer"),
    "pan123": dict(authorizeUrl="https://open-api.123pan.com/api/v1/oauth2/user/authorize",
                   tokenUrl="https://open-api.123pan.com/api/v1/oauth2/access_token",
                   scope="", docsHint="123 云盘开放平台 https://www.123pan.com/developer"),
}
APP_ROOT = "Moment OAuth applications"
FIELDS = dict(client_id="clientId", client_secret="clientSecret", authorize="authorizeUrl",
              token="tokenUrl", dav="davUrl", scope="scope")


def saved_app(pid):
    with LOCK:
        path = _path(APP_ROOT, pid)
        if sys.platform.startswith("linux") and path.exists() and path.read_bytes() != b"keyring":
            # A legacy plaintext profile must not prevent reconnecting or clearing it.
            return {}
        return _read(path) or {}


def _path(root, pid):
    if not pid or not all(ch.isalnum() or ch in "_-" for ch in pid):
        raise ValueError("Invalid provider")
    if sys.platform == "win32":
        return home(root) / (pid + ".dpapi")
    base = home(root)
    if sys.platform.startswith("linux"):
        base = desktop.xdg("XDG_CONFIG_HOME", Path.home() / ".config") / "cloud" / base.name
    return base / (pid + ".credential")


def _keyring(path, action, raw=None):
    account = path.parent.name + "." + path.stem
    service = "com.moment.app"
    if sys.platform == "darwin":
        command = {"read": "find", "write": "add", "delete": "delete"}[action]
        args = ["security", command + "-generic-password", "-s", service, "-a", account]
        if action == "write":
            # Interactive mode keeps credentials out of the process argument list.
            line = " ".join(args[1:] + ["-U", "-w", base64.b64encode(raw).decode()])
            args, raw = ["security", "-i"], (line + "\n").encode()
        elif action == "read":
            args.append("-w")
    else:
        command = {"read": "lookup", "write": "store", "delete": "clear"}[action]
        args = ["secret-tool", command]
        if action == "write":
            args.append("--label=Moment")
        args.extend(["service", service, "account", account])
    try:
        result = subprocess.run(args, input=raw, capture_output=True, timeout=15, check=True)
        if action == "read":
            return base64.b64decode(result.stdout) if sys.platform == "darwin" else result.stdout
    except (OSError, subprocess.SubprocessError) as exc:
        raise RuntimeError("Credential service unavailable") from exc


def _read(path):
    if not path.exists():
        return None
    raw = path.read_bytes()
    if sys.platform == "win32":
        raw = protect(raw, False)
    elif raw == b"keyring":
        raw = _keyring(path, "read")
    else:
        raise RuntimeError("Legacy credentials: reconnect using secure storage")
    return json.loads(raw)


def storage_status(path):
    if sys.platform == "win32":
        return "DPAPI"
    if sys.platform == "darwin":
        return "Keychain"
    if path.exists():
        return "Secret Service" if path.read_bytes() == b"keyring" else "Legacy credential (reauthorize)"
    return "Secret Service" if shutil.which("secret-tool") else "Secret Service unavailable"


def app_config(pid, data=None):
    template = TEMPLATES.get(pid, {})
    with LOCK:
        if data is not None and data.get("clear") is True:
            store(APP_ROOT, pid, None)
        elif data is not None:
            old = saved_app(pid)
            values = {}
            for key, public in FIELDS.items():
                snake = key + "_url" if key in ("authorize", "token", "dav") else key
                value = data.get(public, data.get(snake))
                if value is None:
                    continue
                if not isinstance(value, str):
                    raise ValueError("OAuth 配置必须为字符串")
                value = value.strip()
                if value and public.endswith("Url"):
                    endpoint(value)
                if value:
                    values[key] = value
            if not values.get("client_id"):
                raise ValueError("请输入 Client ID")
            if ("clientSecret" not in data and "client_secret" not in data
                    and old.get("client_id") == values["client_id"]
                    and old.get("token") == values.get("token") and old.get("client_secret")):
                values["client_secret"] = old["client_secret"]
            store(APP_ROOT, pid, values)
        cfg = resolve_app(pid)
        return dict(credentialStorage=storage_status(_path(APP_ROOT, pid)),
                    hasClientSecret=bool(cfg["client_secret"]),
                    oauthConfigured=configured(cfg), docsHint=template.get("docsHint", ""),
                    **{v: cfg[k] for k, v in FIELDS.items() if k != "client_secret"})


def resolve_app(pid):
    saved = saved_app(pid)
    prefix = "MOMENT_" + pid.upper() + "_"
    template = TEMPLATES.get(pid, {})
    cfg = {}
    for key, public in FIELDS.items():
        env = os.getenv(prefix + key.upper() + "_URL") if public.endswith("Url") else None
        cfg[key] = saved.get(key) or env or os.getenv(prefix + key.upper()) or template.get(public, "")
    # Never send an environment secret to a user-supplied application.
    if saved:
        cfg["client_secret"] = saved.get("client_secret", "")
    return cfg


def configured(cfg):
    return all(cfg[k] for k in ("client_id", "authorize", "token"))


def profile(pid):
    cfg = resolve_app(pid)
    return cfg if configured(cfg) else {}


def protect(raw, encrypt):
    if sys.platform != "win32":
        raise ValueError("当前系统未启用安全凭证存储")

    class Blob(c.Structure):
        _fields_ = [("n", c.c_uint32), ("p", c.c_void_p)]

    buf = c.create_string_buffer(raw)
    src, out = Blob(len(raw), c.addressof(buf)), Blob()
    fn = (
        c.windll.crypt32.CryptProtectData
        if encrypt
        else c.windll.crypt32.CryptUnprotectData
    )
    if not fn(c.byref(src), None, None, None, None, 1, c.byref(out)):
        raise ValueError("无法访问本机凭证，请重新授权")
    try:
        return c.string_at(out.p, out.n)
    finally:
        c.windll.kernel32.LocalFree(c.c_void_p(out.p))


def store(root, pid, secret):
    path = _path(root, pid)
    with LOCK:
        existing = path.exists() and sys.platform != "win32" and path.read_bytes() == b"keyring"
        if secret is None:
            if existing:
                _keyring(path, "delete")
            path.unlink(missing_ok=True)
            return
        path.parent.mkdir(mode=0o700, parents=True, exist_ok=True)
        raw = json.dumps(secret).encode()
        if sys.platform == "win32":
            raw = protect(raw, True)
        else:
            _keyring(path, "write", raw)
            if _keyring(path, "read") != raw:
                raise RuntimeError("Credential storage verification failed")
            raw = b"keyring"
        with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as tmp:
            try:
                tmp.write(raw)
                tmp.close()
                os.replace(tmp.name, path)
            finally:
                Path(tmp.name).unlink(missing_ok=True)


def network(root, data=None):
    path = home(root) / "network.json"
    if data is None:
        return (
            json.loads(path.read_text())
            if path.exists()
            else dict(mode="system", url="")
        )
    mode = data.get("mode")
    if mode not in ("system", "manual", "direct"):
        raise ValueError("网络模式无效")
    url = data.get("url", "").strip() if mode == "manual" else ""
    if mode == "manual":
        p = urlsplit(url)
        if (
            p.scheme not in ("http", "https")
            or not p.hostname
            or not p.port
            or p.username is not None
            or p.path not in ("", "/")
            or p.query
            or p.fragment
        ):
            raise ValueError("请输入代理地址和端口，例如 http://127.0.0.1:7890")
    cfg = dict(mode=mode, url=url)
    if data.get("test"):
        pid = data.get("provider_id") or "webdav"
        hosts = dict(
            baidu="pan.baidu.com",
            aliyun="www.alipan.com",
            quark="pan.quark.cn",
            pan123="www.123pan.com",
            pan115="115.com",
            xunlei="pan.xunlei.com",
            tianyi="cloud.189.cn",
            webdav="dav.jianguoyun.com",
        )
        if pid not in hosts:
            raise ValueError("未知服务商")
        host = profile(pid).get("dav") or "https://" + hosts[pid] + "/"
        if _path(root, pid).exists():
            host = credentials(root, pid)["url"]
        with http(root, "OPTIONS", host, cfg=cfg, probe=True):
            pass
    else:
        path.parent.mkdir(parents=True, exist_ok=True)
        tmp = path.with_suffix(".tmp")
        tmp.write_text(json.dumps(cfg))
        os.replace(tmp, path)
    return cfg


def http(root, method, url, cfg=None, probe=False, **kwargs):
    endpoint(url)
    cfg = cfg or network(root)
    proxies = {"https": cfg["url"]} if cfg["mode"] == "manual" else {}
    if cfg["mode"] == "system":
        proxies = getproxies()
    try:
        with requests.Session() as session:
            session.trust_env = False
            res = session.request(
                method,
                url,
                proxies=proxies,
                allow_redirects=False,
                timeout=(8, 35),
                stream=True,
                **kwargs,
            )
    except requests.RequestException:
        raise ValueError(NETWORK) from None
    if 200 <= res.status_code < 300 or (
        probe and (300 <= res.status_code < 400 or res.status_code in (401, 403, 405))
    ):
        return res
    res.close()
    raise ValueError(
        {
            401: EXPIRED,
            403: EXPIRED,
            429: LIMITED,
            507: "网盘空间不足",
            412: "目标已存在同名文件",
            404: "文件或服务地址不存在",
        }.get(res.status_code, f"网盘请求失败（HTTP {res.status_code}）")
    )


def exchange(root, cfg, payload):
    params = dict(payload, client_id=cfg["client_id"])
    if cfg.get("client_secret"):
        params["client_secret"] = cfg["client_secret"]
    body = "json" if cfg["token"] in (TEMPLATES["aliyun"]["tokenUrl"], TEMPLATES["pan123"]["tokenUrl"]) else "data"
    with http(root, "POST", cfg["token"], **{body: params}) as res:
        try:
            obj = res.json()
            if not obj.get("access_token"):
                raise ValueError(EXPIRED)
            return dict(
                access=obj["access_token"],
                refresh=obj.get("refresh_token") or payload.get("refresh_token"),
                expires=time.time() + int(obj.get("expires_in", 3600)),
                url=endpoint(cfg["dav"]) if cfg["dav"] else "",
            )
        except (TypeError, AttributeError, ValueError):
            raise ValueError(EXPIRED) from None


def credentials(root, pid):
    with LOCK:
        path = _path(root, pid)
        if not path.exists():
            raise ValueError(EXPIRED)
        obj = _read(path)
        if obj.get("expires", float("inf")) <= time.time() + 60:
            cfg = profile(pid)
            if not obj.get("refresh") or not cfg or cfg["dav"] != obj["url"]:
                raise ValueError(EXPIRED)
            obj = exchange(
                root,
                cfg,
                dict(grant_type="refresh_token", refresh_token=obj["refresh"]),
            )
            store(root, pid, obj)
        return obj


def start(root, pid, finish):
    cfg = profile(pid)
    if not cfg:
        raise ValueError("该网盘尚未配置公开客户端授权，可连接本地同步文件夹")
    for k in ("dav", "token", "authorize"):
        if cfg[k]:
            endpoint(cfg[k])
    state, verifier = secrets.token_urlsafe(32), secrets.token_urlsafe(48)
    challenge = (
        base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest())
        .decode()
        .rstrip("=")
    )
    result = {}

    class Callback(BaseHTTPRequestHandler):
        def setup(self):
            super().setup()
            self.connection.settimeout(3)

        def log_message(self, *args):
            pass

        def do_GET(self):
            parts = urlsplit(self.path)
            args = parse_qs(parts.query)
            if (
                parts.path != "/callback"
                or self.headers.get("Host") != host
                or args.get("state") != [state]
            ):
                self.send_error(400)
                return
            result["code"] = args.get("code", [""])[0]
            self.send_response(200)
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(b"Return to Moment to check your connection.")

    server = HTTPServer(("127.0.0.1", 0), Callback)
    server.timeout = 1
    host = "127.0.0.1:" + str(server.server_port)
    callback = "http://" + host + "/callback"
    params = dict(
        client_id=cfg["client_id"],
        response_type="code",
        redirect_uri=callback,
        state=state,
        code_challenge=challenge,
        code_challenge_method="S256",
        scope=cfg["scope"],
    )
    record = dict(provider=pid, status="pending", error="")
    AUTH[root] = record

    def worker():
        try:
            with server:
                open_url = desktop.open_target if os.getenv("MOMENT_ELECTRON") else webbrowser.open
                if not open_url(cfg["authorize"] + "?" + urlencode(params)):
                    raise ValueError("无法打开默认浏览器")
                end = time.monotonic() + 180
                while (
                    not result and time.monotonic() < end and AUTH.get(root) is record
                ):
                    server.handle_request()
            if not result.get("code"):
                raise ValueError("授权取消或超时，请重新连接")
            secret = exchange(
                root,
                cfg,
                dict(
                    grant_type="authorization_code",
                    code=result["code"],
                    code_verifier=verifier,
                    redirect_uri=callback,
                ),
            )
            finish(secret, record)
            record.update(status="success")
        except Exception as exc:
            record.update(
                status="failed",
                error=str(exc) if isinstance(exc, ValueError) else "授权失败",
            )

    threading.Thread(target=worker, daemon=True).start()
