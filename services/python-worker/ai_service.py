"""AI credential and readiness operations shared with Electron over JSON stdin."""
import json
import platform
from pathlib import Path
import sys
import time

SECRET = "ai-inference"


def credentials(root, ai, patch):
    import cloud_auth
    root = str(Path(root).resolve())
    key = patch.get("api_key")
    if patch.get("clear_api_key") is True:
        cloud_auth.store(root, SECRET, None)
    elif isinstance(key, str) and key.strip():
        cloud_auth.store(root, SECRET, dict(key=key.strip(), base=ai["api_base"]))
    return cloud_auth._read(cloud_auth._path(root, SECRET)) or {}


def capabilities():
    try:
        import cv2
        fsrcnn = hasattr(cv2, "dnn_superres") and Path(__file__).with_name("FSRCNN_x2.pb").is_file()
        opencv = True
    except (ImportError, OSError):
        opencv = fsrcnn = False
    try:
        from PIL import Image
        pillow = True
    except (ImportError, OSError):
        pillow = False
    return dict(fts5=True, opencv=opencv, pillow=pillow, fsrcnn=fsrcnn)


def probe(root, ai, action):
    start = time.monotonic()
    base = ai["api_base"]
    provider = ai["inference_provider"]
    if action == "status":
        return dict(ok=True, provider=provider, python_version=platform.python_version(),
                    capabilities=capabilities(), has_api_key=ai["has_api_key"],
                    api_base=base, api_model=ai["api_model"], device=ai["python_device"])
    if provider != "python-local" and base:
        import requests
        secret = credentials(root, ai, {})
        headers = {}
        if secret.get("base") == base and secret.get("key"):
            headers["Authorization"] = "Bearer " + secret["key"]
        try:
            with requests.get(base + "/models", headers=headers, timeout=5,
                              allow_redirects=False, stream=True) as response:
                ok = 200 <= response.status_code < 300
                message = f"HTTP {response.status_code}"
        except (requests.RequestException, ValueError):
            ok, message = False, "API connection failed"
    else:
        caps = capabilities()
        ok = caps["opencv"] or caps["pillow"]
        message = "Python ready" if ok else "Python needs OpenCV or Pillow"
    return dict(ok=ok, message=message, latency_ms=int((time.monotonic() - start) * 1000))


def cli():
    data = json.loads(sys.stdin.buffer.read())
    root, ai, action = data["root"], data["ai"], data["action"]
    if action == "credentials":
        result = bool(credentials(root, ai, data["patch"]).get("key"))
    else:
        result = probe(root, ai, action)
    print(json.dumps(result))


if __name__ == "__main__":
    cli()
