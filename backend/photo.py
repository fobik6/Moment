"""Moment local photo worker. Standard output is reserved for the caller."""
import hashlib
import json
import os
from pathlib import Path
import sqlite3
import struct
import sys


def palette(image):
    image.thumbnail((128, 128))
    buckets = {}
    for r, g, b, a in image.convert("RGBA").get_flattened_data():
        if a < 24:
            continue
        key = (r >> 4, g >> 4, b >> 4)
        total = buckets.setdefault(key, [0, 0, 0, 0])
        total[0] += 1
        total[1] += r
        total[2] += g
        total[3] += b
    colors = []
    for count, r, g, b in sorted(buckets.values(), reverse=True):
        rgb = (round(r/count), round(g/count), round(b/count))
        if all(sum((x-y)**2 for x, y in zip(rgb, c)) >= 1024 for c in colors):
            colors.append(rgb)
        if len(colors) == 5:
            break
    return ["#%02X%02X%02X" % c for c in colors]


def indexed_colors(path):
    from PIL import Image
    stat = path.stat()
    key = hashlib.sha256(os.fsencode(str(path.resolve()))).hexdigest()
    folder = Path(os.environ["LOCALAPPDATA"]) / "Moment"
    folder.mkdir(parents=True, exist_ok=True)
    db = sqlite3.connect(folder / "palette-v1.sqlite", timeout=1)
    try:
        with db:
            db.execute("CREATE TABLE IF NOT EXISTS colors (id TEXT PRIMARY KEY, modified INTEGER, size INTEGER, palette TEXT, updated INTEGER)")
            row = db.execute("SELECT palette FROM colors WHERE id=? AND modified=? AND size=?",
                             (key, stat.st_mtime_ns, stat.st_size)).fetchone()
            if row:
                return json.loads(row[0])
            with Image.open(path) as image:
                colors = palette(image)
            db.execute("INSERT OR REPLACE INTO colors VALUES(?,?,?,?,unixepoch())",
                       (key, stat.st_mtime_ns, stat.st_size, json.dumps(colors)))
            db.execute("DELETE FROM colors WHERE rowid IN (SELECT rowid FROM colors ORDER BY updated DESC LIMIT -1 OFFSET 10000)")
            return colors
    finally:
        db.close()


def decode(path):
    from PIL import Image, ImageOps
    with Image.open(path) as photo:
        if photo.width * photo.height > 100000000:
            raise ValueError("Image exceeds pixel budget")
        image = ImageOps.exif_transpose(photo).convert("RGBA")
        sys.stdout.buffer.write(struct.pack("<II", *image.size))
        sys.stdout.buffer.write(image.tobytes("raw", "BGRA"))


def enhance(upscale=False):
    import sys, cv2 as cv, numpy as np
    cv.setNumThreads(2)
    data=sys.stdin.buffer.read()
    start=data.index(bytes([137,80,78,71,13,10,26,10]))
    src=cv.imdecode(np.frombuffer(data,np.uint8,offset=start),cv.IMREAD_UNCHANGED)
    if upscale and src.shape[0]*src.shape[1]>12000000:
        raise ValueError("input too large")
    color=cv.cvtColor(src,cv.COLOR_GRAY2BGR) if src.ndim==2 else src[:,:,:3]
    if color.dtype==np.uint16: color=(color/257).astype(np.uint8)
    lab=cv.cvtColor(color,cv.COLOR_BGR2LAB)
    l=cv.bilateralFilter(lab[:,:,0],5,16,3)
    eq=cv.createCLAHE(clipLimit=1.6,tileGridSize=(8,8)).apply(l)
    light=cv.addWeighted(l,.74,eq,.26,0)
    lab[:,:,0]=cv.addWeighted(light,1.28,cv.GaussianBlur(light,(0,0),1.2),-.28,0)
    out=cv.cvtColor(lab,cv.COLOR_LAB2BGR)
    if upscale:
        sr=cv.dnn_superres.DnnSuperResImpl_create()
        sr.readModel(str(Path(__file__).with_name("FSRCNN_x2.pb")))
        sr.setModel("fsrcnn",2)
        h,w=out.shape[:2]
        enlarged=np.empty((h*2,w*2,3),np.uint8)
        for y in range(0,h,384):
            for x in range(0,w,384):
                y0,x0=max(0,y-16),max(0,x-16)
                y1,x1=min(h,y+384),min(w,x+384)
                tile=sr.upsample(out[y0:y1+16,x0:x1+16])
                enlarged[y*2:y1*2,x*2:x1*2]=tile[(y-y0)*2:(y1-y0)*2,(x-x0)*2:(x1-x0)*2]
        out=enlarged
    if src.ndim==3 and src.shape[2]==4:
        alpha=src[:,:,3]
        if alpha.dtype==np.uint16: alpha=(alpha/257).astype(np.uint8)
        if upscale:
            alpha=cv.resize(alpha,(w*2,h*2),interpolation=cv.INTER_LINEAR)
        out=np.dstack((out,alpha))
    sys.stdout.buffer.write(cv.imencode('.png',out)[1].tobytes())


if __name__ == "__main__":
    mode = sys.argv[1]
    if mode == "ai":
        if not getattr(sys, "frozen", False):
            sys.path.insert(0, str(Path(__file__).resolve().parent))
        import ai_worker
        ai_worker.main()
    elif mode in ("enhance","upscale"):
        enhance(mode=="upscale")
    elif mode == "decode":
        decode(sys.argv[2])
    elif mode == "palette":
        print(",".join(indexed_colors(Path(sys.argv[2]))))
    else:
        raise ValueError("Unknown operation")
