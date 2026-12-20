"""Bounded transfers. Persist verified file boundaries and resumable DAV downloads."""

import hashlib
import os
import shutil
import threading
import time
from pathlib import Path
import requests
import cloud_auth as auth
import cloud_dav as dav

RESERVED = {}
LOCK = threading.RLock()


class Pause(Exception):
    pass


def reserve(root, key, size):
    with LOCK:
        active = RESERVED.setdefault(root, {})
        dav.check(root, size + sum(active.values()))
        active[key] = size


def release(root, key):
    with LOCK:
        RESERVED.get(root, {}).pop(key, None)


def clear(root):
    with LOCK:
        if RESERVED.get(root):
            raise ValueError("正在传输，请暂停后再清理缓存")
        for pattern in ("*.part", "*.part.json"):
            for path in dav.cache(root).glob(pattern):
                path.unlink(missing_ok=True)


def reason(exc):
    if isinstance(exc, requests.RequestException):
        return auth.NETWORK
    if isinstance(exc, OSError) and exc.errno == 28:
        return "本地磁盘空间不足"
    return str(exc) if isinstance(exc, ValueError) else "传输失败，请检查网络和目录权限"


def tick(task, pos, phase):
    if task.get("pause_requested"):
        raise Pause()
    t = time.monotonic()
    if phase != task["phase"] or pos < task.get("_pos", 0):
        task.update(_start=t, _initial=pos, phase=phase)
    speed = int((pos - task.get("_initial", 0)) / max(0.1, t - task.get("_start", t)))
    done = task["verified"] + pos
    task.update(
        _pos=pos,
        speed=speed,
        bytes_done=done,
        bytes_transferred=done,
        progress=min(99, done * 100 // max(1, task["total_bytes"])),
        eta=int(max(0, task["total_bytes"] - done) / speed) if speed else None,
    )


def perform(root, task, cfg, safe, copy, checkpoint):
    src, dst = task["source_provider"], task["target_provider"]
    source, target = cfg[src], cfg[dst]
    for item in task["items"][task["index"] :]:
        name, size = item["name"], item["size"]
        tick(task, 0, "准备中")
        if source.get("remote"):
            key = hashlib.sha256((task["id"] + name).encode()).hexdigest()
            path = dav.cache(root) / (key + ".part")
            reserve(
                root, key, max(0, size - dav.resume_size(path, item))
            )
        else:
            key = None
            path = safe(Path(source["sync_dir"]), name)
        try:
            if key:
                dav.download(
                    root,
                    auth.credentials(root, src),
                    item,
                    path,
                    lambda pos: tick(task, pos, "下载中"),
                )
            if target.get("remote") and not task.get("sync"):
                dav.upload(
                    root,
                    auth.credentials(root, dst),
                    name,
                    path,
                    lambda pos: tick(task, pos, "上传中"),
                    lambda: tick(task, size, "校验中"),
                )
            else:
                dest = safe(Path(target["sync_dir"]), name)
                if shutil.disk_usage(target["sync_dir"]).free < size:
                    raise ValueError("目标磁盘空间不足")
                copy(path, dest, task)
            task["verified"] += size
            task["index"] += 1
            checkpoint(root, task)
            if key:
                path.unlink(missing_ok=True)
                dav.metadata(path).unlink(missing_ok=True)
        finally:
            if key:
                release(root, key)
