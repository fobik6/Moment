"""Persistent incremental feature store backed by SQLite WAL.

Caches per-file SHA-256, perceptual dHash, dimensions, EXIF metadata,
dominant palette, and facial descriptors keyed by (resolved path hash, mtime_ns, size)
so repeated duplicate scans, face clustering, and offline searches skip unchanged files.
"""
import base64
import hashlib
import json
import os
from pathlib import Path
import sqlite3
import time


def default_db_path():
    base = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "Moment"
    base.mkdir(parents=True, exist_ok=True)
    return base / "features-v1.sqlite"


def path_key(path):
    return hashlib.sha256(os.fsencode(str(Path(path).resolve()))).hexdigest()


class FeatureStore:
    def __init__(self, db_path=None):
        self.db_path = Path(db_path) if db_path else default_db_path()
        self.db_path.parent.mkdir(parents=True, exist_ok=True)
        self.conn = sqlite3.connect(self.db_path, timeout=3)
        self.conn.execute("PRAGMA journal_mode=WAL")
        self.conn.execute("PRAGMA synchronous=NORMAL")
        self._init_schema()

    def _init_schema(self):
        with self.conn:
            self.conn.execute("""
                CREATE TABLE IF NOT EXISTS media_features (
                    path_hash TEXT PRIMARY KEY,
                    path TEXT NOT NULL,
                    mtime_ns INTEGER NOT NULL,
                    size INTEGER NOT NULL,
                    kind TEXT NOT NULL DEFAULT '',
                    sha256 TEXT,
                    dhash TEXT,
                    width INTEGER,
                    height INTEGER,
                    palette_json TEXT,
                    exif_json TEXT,
                    faces_json TEXT,
                    updated INTEGER NOT NULL
                )
            """)
            self.conn.execute("CREATE INDEX IF NOT EXISTS idx_mf_updated ON media_features(updated)")

    def close(self):
        if self.conn is not None:
            self.conn.close()
            self.conn = None

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc, tb):
        self.close()

    def get_record(self, path, stat=None):
        """Return cached feature dict if (path, mtime_ns, size) matches, else None."""
        p = Path(path)
        if stat is None:
            stat = p.stat()
        key = path_key(p)
        row = self.conn.execute(
            "SELECT path, mtime_ns, size, kind, sha256, dhash, width, height, palette_json, exif_json, faces_json "
            "FROM media_features WHERE path_hash=? AND mtime_ns=? AND size=?",
            (key, stat.st_mtime_ns, stat.st_size),
        ).fetchone()
        if not row:
            return None
        return {
            "path_hash": key,
            "path": row[0],
            "mtime_ns": row[1],
            "size": row[2],
            "kind": row[3],
            "sha256": row[4],
            "dhash": row[5],
            "width": row[6],
            "height": row[7],
            "palette": json.loads(row[8]) if row[8] else None,
            "exif": json.loads(row[9]) if row[9] else None,
            "faces": json.loads(row[10]) if row[10] else None,
        }

    def upsert(self, path, stat=None, kind="", **fields):
        """Merge provided non-None feature fields into the incremental cache."""
        p = Path(path)
        if stat is None:
            stat = p.stat()
        key = path_key(p)
        now = int(time.time())
        existing = self.get_record(p, stat)
        if existing is None:
            data = {
                "sha256": fields.get("sha256"),
                "dhash": fields.get("dhash"),
                "width": fields.get("width"),
                "height": fields.get("height"),
                "palette_json": json.dumps(fields["palette"]) if fields.get("palette") is not None else None,
                "exif_json": json.dumps(fields["exif"], ensure_ascii=False) if fields.get("exif") is not None else None,
                "faces_json": json.dumps(fields["faces"]) if fields.get("faces") is not None else None,
            }
            with self.conn:
                self.conn.execute(
                    "INSERT OR REPLACE INTO media_features "
                    "(path_hash, path, mtime_ns, size, kind, sha256, dhash, width, height, palette_json, exif_json, faces_json, updated) "
                    "VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?)",
                    (key, str(p.resolve()), stat.st_mtime_ns, stat.st_size, kind or "",
                     data["sha256"], data["dhash"], data["width"], data["height"],
                     data["palette_json"], data["exif_json"], data["faces_json"], now),
                )
        else:
            updates = []
            params = []
            mapping = {
                "sha256": ("sha256", lambda v: v),
                "dhash": ("dhash", lambda v: v),
                "width": ("width", lambda v: v),
                "height": ("height", lambda v: v),
                "palette": ("palette_json", lambda v: json.dumps(v)),
                "exif": ("exif_json", lambda v: json.dumps(v, ensure_ascii=False)),
                "faces": ("faces_json", lambda v: json.dumps(v)),
            }
            for k, (col, enc) in mapping.items():
                if k in fields and fields[k] is not None:
                    updates.append(f"{col}=?")
                    params.append(enc(fields[k]))
            if kind and not existing["kind"]:
                updates.append("kind=?")
                params.append(kind)
            if updates:
                updates.append("updated=?")
                params.append(now)
                params.append(key)
                with self.conn:
                    self.conn.execute(f"UPDATE media_features SET {', '.join(updates)} WHERE path_hash=?", params)

    def get_records_batch(self, items):
        """Batch fetch cached feature dicts for [(id_key, path, stat), ...], returning {id_key: record}."""
        key_map = {}
        for id_key, path, stat in items:
            try:
                pk = path_key(path)
                key_map.setdefault(pk, []).append((id_key, stat))
            except OSError:
                continue
        result = {}
        keys = list(key_map.keys())
        for start in range(0, len(keys), 400):
            chunk = keys[start:start + 400]
            placeholders = ",".join("?" for _ in chunk)
            rows = self.conn.execute(
                f"SELECT path_hash, path, mtime_ns, size, kind, sha256, dhash, width, height, palette_json, exif_json, faces_json "
                f"FROM media_features WHERE path_hash IN ({placeholders})",
                chunk,
            ).fetchall()
            for row in rows:
                pk = row[0]
                for id_key, stat in key_map.get(pk, ()):
                    if row[2] == stat.st_mtime_ns and row[3] == stat.st_size:
                        result[id_key] = {
                            "path_hash": pk,
                            "path": row[1],
                            "mtime_ns": row[2],
                            "size": row[3],
                            "kind": row[4],
                            "sha256": row[5],
                            "dhash": row[6],
                            "width": row[7],
                            "height": row[8],
                            "palette": json.loads(row[9]) if row[9] else None,
                            "exif": json.loads(row[10]) if row[10] else None,
                            "faces": json.loads(row[11]) if row[11] else None,
                        }
        return result

    def upsert_batch(self, entries):
        """Batch merge [(path, stat, kind, fields_dict), ...] inside a single SQLite transaction."""
        if not entries:
            return
        now = int(time.time())
        with self.conn:
            for path, stat, kind, fields in entries:
                p = Path(path)
                if stat is None:
                    stat = p.stat()
                key = path_key(p)
                row = self.conn.execute(
                    "SELECT mtime_ns, size, kind FROM media_features WHERE path_hash=?", (key,)
                ).fetchone()
                if row is None or row[0] != stat.st_mtime_ns or row[1] != stat.st_size:
                    self.conn.execute(
                        "INSERT OR REPLACE INTO media_features "
                        "(path_hash, path, mtime_ns, size, kind, sha256, dhash, width, height, palette_json, exif_json, faces_json, updated) "
                        "VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?)",
                        (key, str(p.resolve()), stat.st_mtime_ns, stat.st_size, kind or "",
                         fields.get("sha256"), fields.get("dhash"), fields.get("width"), fields.get("height"),
                         json.dumps(fields["palette"]) if fields.get("palette") is not None else None,
                         json.dumps(fields["exif"], ensure_ascii=False) if fields.get("exif") is not None else None,
                         json.dumps(fields["faces"]) if fields.get("faces") is not None else None, now),
                    )
                else:
                    updates, params = [], []
                    mapping = {
                        "sha256": ("sha256", lambda v: v),
                        "dhash": ("dhash", lambda v: v),
                        "width": ("width", lambda v: v),
                        "height": ("height", lambda v: v),
                        "palette": ("palette_json", lambda v: json.dumps(v)),
                        "exif": ("exif_json", lambda v: json.dumps(v, ensure_ascii=False)),
                        "faces": ("faces_json", lambda v: json.dumps(v)),
                    }
                    for k, (col, enc) in mapping.items():
                        if k in fields and fields[k] is not None:
                            updates.append(f"{col}=?")
                            params.append(enc(fields[k]))
                    if kind and not row[2]:
                        updates.append("kind=?")
                        params.append(kind)
                    if updates:
                        updates.append("updated=?")
                        params.append(now)
                        params.append(key)
                        self.conn.execute(f"UPDATE media_features SET {', '.join(updates)} WHERE path_hash=?", params)

    def stats(self):
        total = self.conn.execute("SELECT COUNT(*) FROM media_features").fetchone()[0]
        stale = 0
        for (p,) in self.conn.execute("SELECT path FROM media_features"):
            if not Path(p).exists():
                stale += 1
        size_bytes = self.db_path.stat().st_size if self.db_path.exists() else 0
        return {"total": total, "stale": stale, "size_bytes": size_bytes}

    def prune_and_vacuum(self):
        removed = 0
        stale_keys = []
        for key, p in self.conn.execute("SELECT path_hash, path FROM media_features"):
            if not Path(p).exists():
                stale_keys.append((key,))
        if stale_keys:
            with self.conn:
                self.conn.executemany("DELETE FROM media_features WHERE path_hash=?", stale_keys)
            removed = len(stale_keys)
        self.conn.execute("PRAGMA wal_checkpoint(TRUNCATE)")
        self.conn.execute("VACUUM")
        return removed


def encode_face_vectors(vectors):
    """Serialize list of float32 numpy arrays into compact base64 strings for SQLite storage."""
    import numpy as np
    return [base64.b64encode(np.asarray(v, dtype=np.float32).tobytes()).decode("ascii") for v in vectors]


def decode_face_vectors(encoded_list):
    """Restore list of float32 numpy arrays from cached base64 strings."""
    import numpy as np
    return [np.frombuffer(base64.b64decode(s), dtype=np.float32).copy() for s in encoded_list]


def extract_photo_exif(path):
    """Extract lightweight camera/shooting EXIF metadata via Pillow without external tools."""
    from PIL import Image, ExifTags
    result = {}
    with Image.open(path) as img:
        w, h = img.size
        exif = img.getexif()
        if exif:
            tag_map = ExifTags.TAGS
            wanted = {
                "Make": "make",
                "Model": "model",
                "DateTimeOriginal": "date",
                "DateTime": "date",
                "LensModel": "lens",
                "ISOSpeedRatings": "iso",
                "PhotographicSensitivity": "iso",
            }
            for tag_id, val in exif.items():
                name = tag_map.get(tag_id)
                if name in wanted and wanted[name] not in result:
                    text = str(val).strip().replace("\x00", "")
                    if text:
                        result[wanted[name]] = text[:80]
    return w, h, result
