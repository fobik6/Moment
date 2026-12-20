"""Per-library preferences shared by the local server's request threads."""
import ai_service
from urllib.parse import urlsplit
import copy
import json
import math
import os
from pathlib import Path
import re
import tempfile
import threading


DEFAULTS = {
    "ai": dict(enabled=True, inference_provider="python-local", python_device="auto",
               auto_index=True, api_base="", api_model="", has_api_key=False),
    "appearance": dict(mode="dark", preset="ocean", glass="balanced", motion=True,
                       nav_flip_motion=True, nav_invert_style="invert-flip",
                       auto_season=True, festival_celebration=True,
                       festival_duration_sec=12,  # 0 keeps the celebration visible continuously.
                       custom_primary="#38bdf8", custom_secondary="#6366f1"),
    "gallery": dict(card_min=216, sort="newest", timeline_group=True),
    "audio": dict(default_volume=0.85, loop=False),
    "privacy": dict(confirm_delete=True, auto_index=False),
}
_CHOICES = {
    "inference_provider": ("python-local", "openai-compatible", "hybrid"),
    "python_device": ("auto", "cpu", "gpu"),
    "mode": ("dark", "light"),
    "preset": ("classic", "rose", "grove", "ocean", "ember", "iris",
               "aurora", "pine", "amber", "custom"),
    "glass": ("clear", "balanced", "frosted"),
    "nav_invert_style": ("invert-flip", "flip", "subtle"),
    "sort": ("newest", "oldest", "name"),
}
_LOCK = threading.Lock()


def _merge(settings, patch):
    if not isinstance(patch, dict):
        return
    for category, fields in settings.items():
        values = patch.get(category)
        if not isinstance(values, dict):
            continue
        for key, current in fields.items():
            value = values.get(key)
            if key == "has_api_key":
                continue
            if key == "api_model" and isinstance(value, str):
                fields[key] = value.strip()
            elif key == "api_base" and isinstance(value, str):
                value = value.strip()
                try:
                    url = urlsplit(value)
                    if not value or (url.scheme in ("http", "https") and url.hostname
                                     and url.username is None and url.port != 0
                                     and not re.search(r"[\s\\?#\x00-\x1f]", value)):
                        fields[key] = value.rstrip("/")
                except ValueError:
                    pass
            elif isinstance(current, bool) and isinstance(value, bool):
                fields[key] = value
            elif key in _CHOICES and value in _CHOICES[key]:
                fields[key] = value
            elif key in ("nav_flip_motion", "nav_invert_style") and key in values:
                fields[key] = DEFAULTS[category][key]
            elif key in ("custom_primary", "custom_secondary"):
                if isinstance(value, str) and re.fullmatch(r"#[0-9a-fA-F]{6}", value):
                    fields[key] = value.lower()
            elif key == "festival_duration_sec" and key in values:
                fields[key] = value if type(value) is int and 0 <= value <= 60 else DEFAULTS[category][key]
            elif key == "card_min" and type(value) is int:
                fields[key] = max(168, min(280, value))
            elif key == "default_volume" and type(value) in (int, float):
                if type(value) is int or math.isfinite(value):
                    fields[key] = float(max(0, min(1, value)))


def _save(path, settings):
    tmp = tempfile.NamedTemporaryFile(dir=path.parent, delete=False, mode="w",
                                      encoding="utf-8")
    try:
        with tmp:
            json.dump(settings, tmp, indent=2)
        os.replace(tmp.name, path)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


def settings_request(route, data):
    root = data.get("root") if isinstance(data, dict) else None
    if not isinstance(root, str) or not root.strip() or not Path(root).is_dir():
        raise ValueError("Invalid library directory")
    path = Path(root) / ".moment-settings.json"
    with _LOCK:
        settings = copy.deepcopy(DEFAULTS)
        if route != "/settings/reset":
            try:
                saved = json.loads(path.read_text(encoding="utf-8"))
            except (FileNotFoundError, ValueError, RecursionError):
                saved = {}
            _merge(settings, saved)
        if route == "/settings/update":
            _merge(settings, data.get("settings"))
        patch = data.get("settings")
        ai = patch.get("ai") if isinstance(patch, dict) and route == "/settings/update" else {}
        if route == "/settings/reset":
            ai = {"clear_api_key": True}
        secret = ai_service.credentials(root, settings["ai"], ai if isinstance(ai, dict) else {})
        if route != "/settings/get":
            _save(path, settings)
        settings["ai"]["has_api_key"] = bool(secret.get("key"))
        return {"settings": settings}
