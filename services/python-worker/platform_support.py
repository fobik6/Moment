"""Desktop integration shared by the server and workers."""
import os
from pathlib import Path
import subprocess
import sys
from urllib.parse import urlsplit


def xdg(name, default):
    path = Path(os.getenv(name) or default)
    return (path if path.is_absolute() else default) / "moment"


def data_dir():
    home = Path.home()
    if sys.platform == "win32":
        return Path(os.getenv("LOCALAPPDATA") or home / "AppData/Local") / "Moment"
    if sys.platform == "darwin":
        return home / "Library/Application Support/Moment"
    return xdg("XDG_DATA_HOME", home / ".local/share")


def library_base():
    return Path.home() / "Documents/Moment" if sys.platform == "win32" else data_dir()


def open_target(target, reveal=False):
    value = str(target)
    url = urlsplit(value)
    if url.scheme in ("http", "https") and url.hostname:
        reveal = False
    else:
        path = Path(value)
        if not path.is_absolute():
            raise ValueError("Expected an absolute path or HTTP(S) URL")
        value = str(path.resolve(strict=True))
    if sys.platform == "win32":
        if reveal:
            subprocess.Popen(["explorer.exe", "/select,", value])
        else:
            os.startfile(value)
    elif sys.platform == "darwin":
        subprocess.Popen(["open", "-R", value] if reveal else ["open", value])
    else:
        subprocess.Popen(["xdg-open", str(Path(value).parent) if reveal else value])
    return True
