"""Moment local photo worker. Standard output is reserved for the caller."""
import hashlib
import json
import os
from pathlib import Path
import sqlite3
import struct
import sys
import threading

# Isolated (-I) launches omit the script directory.
if __name__ == "__main__" and sys.flags.isolated and not getattr(sys, "frozen", False):
    sys.path.insert(0, str(Path(__file__).resolve().parent))

import platform_support as desktop
import perf_guard

perf_guard.configure_quiet_env()

_SR_MODEL = None
_SR_LOCK = threading.Lock()
_PALETTE_DB = None
_PALETTE_LOCK = threading.Lock()
_PALETTE_WRITES = 0


def palette(image):
    """Extract up to 5 distinct dominant HEX colors using vectorized NumPy bucketing."""
    import numpy as np
    thumb = image.copy()
    thumb.thumbnail((128, 128))
    arr = np.asarray(thumb.convert("RGBA"), dtype=np.uint8).reshape(-1, 4)
    opaque = arr[arr[:, 3] >= 24]
    if opaque.size == 0:
        return []
    rgb = opaque[:, :3].astype(np.int32)
    keys = ((rgb[:, 0] >> 4) << 8) | ((rgb[:, 1] >> 4) << 4) | (rgb[:, 2] >> 4)
    uniq, inv, counts = np.unique(keys, return_inverse=True, return_counts=True)
    r_sum = np.bincount(inv, weights=rgb[:, 0])
    g_sum = np.bincount(inv, weights=rgb[:, 1])
    b_sum = np.bincount(inv, weights=rgb[:, 2])
    order = np.argsort(-counts)
    colors = []
    for idx in order:
        cnt = counts[idx]
        cand = (int(round(r_sum[idx] / cnt)), int(round(g_sum[idx] / cnt)), int(round(b_sum[idx] / cnt)))
        if all((cand[0] - c[0]) ** 2 + (cand[1] - c[1]) ** 2 + (cand[2] - c[2]) ** 2 >= 1024 for c in colors):
            colors.append(cand)
            if len(colors) == 5:
                break
    return ["#%02X%02X%02X" % c for c in colors]


def _get_palette_db(persistent=False):
    global _PALETTE_DB
    if persistent and _PALETTE_DB is not None:
        return _PALETTE_DB
    folder = desktop.data_dir()
    folder.mkdir(parents=True, exist_ok=True)
    db = sqlite3.connect(folder / "palette-v1.sqlite", timeout=2, check_same_thread=False)
    db.execute("PRAGMA journal_mode=WAL")
    db.execute("PRAGMA synchronous=NORMAL")
    db.execute("CREATE TABLE IF NOT EXISTS colors (id TEXT PRIMARY KEY, modified INTEGER, size INTEGER, palette TEXT, updated INTEGER)")
    if persistent:
        _PALETTE_DB = db
    return db


def close_palette_db():
    global _PALETTE_DB
    with _PALETTE_LOCK:
        if _PALETTE_DB is not None:
            try:
                _PALETTE_DB.close()
            except Exception:
                pass
            _PALETTE_DB = None


def indexed_colors(path, persistent=False):
    global _PALETTE_WRITES
    from PIL import Image
    stat = path.stat()
    key = hashlib.sha256(os.fsencode(str(path.resolve()))).hexdigest()
    with _PALETTE_LOCK:
        db = _get_palette_db(persistent=persistent)
        try:
            row = db.execute("SELECT palette FROM colors WHERE id=? AND modified=? AND size=?",
                             (key, stat.st_mtime_ns, stat.st_size)).fetchone()
            if row:
                return json.loads(row[0])
        finally:
            if not persistent:
                db.close()
    with Image.open(path) as image:
        colors = palette(image)
    with _PALETTE_LOCK:
        db = _get_palette_db(persistent=persistent)
        try:
            with db:
                db.execute("INSERT OR REPLACE INTO colors VALUES(?,?,?,?,unixepoch())",
                           (key, stat.st_mtime_ns, stat.st_size, json.dumps(colors)))
                _PALETTE_WRITES += 1
                if not persistent or _PALETTE_WRITES >= 50:
                    _PALETTE_WRITES = 0
                    db.execute("DELETE FROM colors WHERE rowid IN (SELECT rowid FROM colors ORDER BY updated DESC LIMIT -1 OFFSET 10000)")
        finally:
            if not persistent:
                db.close()
    return colors


def decode_bytes(path):
    from PIL import Image, ImageOps
    with Image.open(path) as photo:
        if photo.width * photo.height > 100000000:
            raise ValueError("Image exceeds pixel budget")
        image = ImageOps.exif_transpose(photo).convert("RGBA")
        return struct.pack("<II", *image.size) + image.tobytes("raw", "BGRA")


def decode(path):
    sys.stdout.buffer.write(decode_bytes(path))


def _get_sr_model(cv):
    global _SR_MODEL
    if _SR_MODEL is None:
        sr = cv.dnn_superres.DnnSuperResImpl_create()
        sr.readModel(str(Path(__file__).with_name("FSRCNN_x2.pb")))
        sr.setModel("fsrcnn", 2)
        _SR_MODEL = sr
    return _SR_MODEL


def _upscale_feathered(sr, img, np, on_progress=None):
    """Tiled 2x FSRCNN upscale with linear feathered overlap blending to eliminate tile seams."""
    h, w = img.shape[:2]
    step = 384
    pad = 16
    acc = np.zeros((h * 2, w * 2, 3), dtype=np.float32)
    wsum = np.zeros((h * 2, w * 2, 1), dtype=np.float32)
    ys = list(range(0, h, step))
    xs = list(range(0, w, step))
    total = len(ys) * len(xs)
    done = 0
    for y in ys:
        for x in xs:
            y0, x0 = max(0, y - pad), max(0, x - pad)
            y1, x1 = min(h, y + step + pad), min(w, x + step + pad)
            tile = sr.upsample(img[y0:y1, x0:x1]).astype(np.float32)
            th, tw = tile.shape[:2]
            wy = np.ones(th, dtype=np.float32)
            wx = np.ones(tw, dtype=np.float32)
            ramp = min(pad * 2, th // 2, tw // 2)
            if ramp > 1:
                lin = np.linspace(0.0, 1.0, ramp, dtype=np.float32)
                if y0 > 0:
                    wy[:ramp] = lin
                if y1 < h:
                    wy[-ramp:] = lin[::-1]
                if x0 > 0:
                    wx[:ramp] = lin
                if x1 < w:
                    wx[-ramp:] = lin[::-1]
            weight = (wy[:, None] * wx[None, :])[:, :, None]
            acc[y0 * 2:y1 * 2, x0 * 2:x1 * 2] += tile * weight
            wsum[y0 * 2:y1 * 2, x0 * 2:x1 * 2] += weight
            done += 1
            if on_progress is not None:
                on_progress(done, total)
    np.maximum(wsum, 1e-6, out=wsum)
    acc /= wsum
    return np.clip(acc, 0, 255, out=acc).astype(np.uint8)


def enhance_bytes(data, upscale=False, on_progress=None):
    import cv2 as cv, numpy as np
    cv.setNumThreads(2)
    start = data.index(bytes([137, 80, 78, 71, 13, 10, 26, 10]))
    src = cv.imdecode(np.frombuffer(data, np.uint8, offset=start), cv.IMREAD_UNCHANGED)
    if src is None:
        raise ValueError("invalid png input")
    if upscale and src.shape[0] * src.shape[1] > 12000000:
        raise ValueError("input too large")
    color = cv.cvtColor(src, cv.COLOR_GRAY2BGR) if src.ndim == 2 else src[:, :, :3]
    if color.dtype == np.uint16:
        color = (color / 257).astype(np.uint8)
    # Gentle white-balance normalization (18% blend) for faded/tinted photos
    means = color.mean(axis=(0, 1))
    gray_mean = float(means.mean())
    if gray_mean > 15 and means.min() > 8:
        gains = np.clip(gray_mean / means, 0.85, 1.18)
        balanced = np.clip(color.astype(np.float32) * gains, 0, 255).astype(np.uint8)
        color = cv.addWeighted(color, 0.82, balanced, 0.18, 0)
    lab = cv.cvtColor(color, cv.COLOR_BGR2LAB)
    l = cv.bilateralFilter(lab[:, :, 0], 5, 16, 3)
    eq = cv.createCLAHE(clipLimit=1.6, tileGridSize=(8, 8)).apply(l)
    light = cv.addWeighted(l, .74, eq, .26, 0)
    lab[:, :, 0] = cv.addWeighted(light, 1.28, cv.GaussianBlur(light, (0, 0), 1.2), -.28, 0)
    out = cv.cvtColor(lab, cv.COLOR_LAB2BGR)
    h, w = out.shape[:2]
    if upscale:
        with _SR_LOCK:
            sr = _get_sr_model(cv)
            out = _upscale_feathered(sr, out, np, on_progress=on_progress)
    if src.ndim == 3 and src.shape[2] == 4:
        alpha = src[:, :, 3]
        if alpha.dtype == np.uint16:
            alpha = (alpha / 257).astype(np.uint8)
        if upscale:
            alpha = cv.resize(alpha, (w * 2, h * 2), interpolation=cv.INTER_LINEAR)
        out = np.dstack((out, alpha))
    return cv.imencode('.png', out)[1].tobytes()


def enhance(upscale=False):
    sys.stdout.buffer.write(enhance_bytes(sys.stdin.buffer.read(), upscale=upscale))


def _read_exact(stream, count):
    buf = bytearray()
    while len(buf) < count:
        chunk = stream.read(count - len(buf))
        if not chunk:
            return None
        buf.extend(chunk)
    return bytes(buf)


def _write_frame(stream, status, payload):
    stream.write(struct.pack("<BI", status, len(payload)))
    if payload:
        stream.write(payload)
    stream.flush()


def serve():
    """Persistent binary-framed RPC loop over stdin/stdout."""
    global _PALETTE_DB
    inp = sys.stdin.buffer
    out = sys.stdout.buffer
    try:
        while True:
            hdr_len_raw = _read_exact(inp, 4)
            if hdr_len_raw is None:
                break
            (hdr_len,) = struct.unpack("<I", hdr_len_raw)
            if hdr_len == 0 or hdr_len > 1048576:
                break
            hdr_raw = _read_exact(inp, hdr_len)
            if hdr_raw is None:
                break
            req = json.loads(hdr_raw.decode("utf-8"))
            payload_len = int(req.get("payload_len", 0))
            payload = _read_exact(inp, payload_len) if payload_len > 0 else b""
            if payload is None:
                break
            op = req.get("op", "")
            if op == "quit":
                _write_frame(out, 0, b"")
                break
            if op == "ping":
                _write_frame(out, 0, b"pong")
                continue
            try:
                if op == "palette":
                    res = ",".join(indexed_colors(Path(req["path"]), persistent=True)).encode("utf-8")
                    _write_frame(out, 0, res)
                elif op == "decode":
                    _write_frame(out, 0, decode_bytes(req["path"]))
                elif op in ("enhance", "upscale"):
                    def progress(done, total):
                        _write_frame(out, 2, json.dumps({"done": done, "total": total}).encode("utf-8"))
                    res = enhance_bytes(payload, upscale=(op == "upscale"), on_progress=progress if op == "upscale" else None)
                    _write_frame(out, 0, res)
                else:
                    _write_frame(out, 1, b"Unknown operation")
            except Exception as exc:
                _write_frame(out, 1, str(exc).encode("utf-8", errors="replace"))
    finally:
        close_palette_db()


if __name__ == "__main__":
    mode = sys.argv[1]
    if mode == "serve":
        serve()
    elif mode == "server":
        import local_server
        local_server.main()
    elif mode == "ai":
        import ai_worker
        ai_worker.main()
    elif mode in ("enhance", "upscale"):
        enhance(mode == "upscale")
    elif mode == "decode":
        decode(sys.argv[2])
    elif mode == "palette":
        print(",".join(indexed_colors(Path(sys.argv[2]))))
    else:
        raise ValueError("Unknown operation")
