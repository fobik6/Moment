"""Library health diagnostics and safe cache maintenance.

Checks missing/broken links, zero-byte or corrupted photos, orphan files inside
the Library folder, duplicate space waste, and SQLite cache bloat.
Never deletes user media files; repair mode only prunes stale cache entries and vacuums DBs.
"""
from collections import defaultdict
import os
from pathlib import Path
import sqlite3

from doc_index import DocumentIndex
from feature_store import FeatureStore

_SYSTEM_NAMES = {
    "library.xml", "library.sqlite", "library.db", "moment.db", "moment.sqlite",
    "preferences.xml", "preferences.json", "music.xml", "trash.xml",
}


def _fmt_size(num_bytes):
    if num_bytes >= 1024 * 1024 * 1024:
        return f"{num_bytes / (1024 ** 3):.2f} GB"
    if num_bytes >= 1024 * 1024:
        return f"{num_bytes / (1024 ** 2):.1f} MB"
    if num_bytes >= 1024:
        return f"{num_bytes / 1024:.1f} KB"
    return f"{num_bytes} B"


def _check_palette_db(repair=False):
    db_path = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "Moment" / "palette-v1.sqlite"
    if not db_path.exists():
        return {"total": 0, "size_bytes": 0}
    db = sqlite3.connect(db_path, timeout=2)
    try:
        exists = db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='colors'").fetchone()
        total = db.execute("SELECT COUNT(*) FROM colors").fetchone()[0] if exists else 0
        if repair and exists:
            db.execute("PRAGMA wal_checkpoint(TRUNCATE)")
            db.execute("VACUUM")
        return {"total": total, "size_bytes": db_path.stat().st_size}
    finally:
        db.close()


def inspect_library(files, library_root=None, repair=False, feature_db=None, doc_db=None):
    """Return structured health findings as [[index_or_-1, message], ...] for Moment UI."""
    from PIL import Image

    rows = []
    known_resolved = set()
    missing_count = 0
    empty_count = 0
    corrupt_count = 0
    total_size = 0
    size_groups = defaultdict(list)

    for i, item in enumerate(files):
        fpath = item.get("path") or ""
        p = Path(fpath)
        if not fpath or not p.exists():
            missing_count += 1
            rows.append([i, "文件丢失或已移动（死链）"])
            continue
        try:
            resolved = str(p.resolve()).lower()
            known_resolved.add(resolved)
            sz = p.stat().st_size
            total_size += sz
            if sz == 0:
                empty_count += 1
                rows.append([i, "0 字节空文件"])
                continue
            size_groups[sz].append(i)
            if item.get("kind") == "photo":
                try:
                    with Image.open(p) as im:
                        im.verify()
                except Exception:
                    corrupt_count += 1
                    rows.append([i, "图片头部异常或已损坏"])
        except OSError:
            missing_count += 1
            rows.append([i, "文件无读取权限"])

    # Detect orphan files inside Library root (excluding metadata DB/XML and hidden .trash)
    orphan_files = []
    if library_root:
        root_path = Path(library_root)
        if root_path.is_dir():
            for entry in root_path.iterdir():
                if not entry.is_file():
                    continue
                low = entry.name.lower()
                if low in _SYSTEM_NAMES or low.endswith((".xml", ".sqlite", ".sqlite-wal", ".sqlite-shm", ".db", ".bak", ".tmp")):
                    continue
                if str(entry.resolve()).lower() not in known_resolved:
                    orphan_files.append(entry)

    # Estimate potential duplicate waste from same-size groups using cached SHA-256 when available
    dup_waste = 0
    with FeatureStore(feature_db) as fstore, DocumentIndex(doc_db) as dindex:
        sha_groups = defaultdict(list)
        for sz, indices in size_groups.items():
            if len(indices) < 2:
                continue
            for idx in indices:
                try:
                    rec = fstore.get_record(files[idx]["path"])
                    if rec and rec.get("sha256"):
                        sha_groups[(sz, rec["sha256"])].append(idx)
                except OSError:
                    pass
        for (sz, _), indices in sha_groups.items():
            if len(indices) > 1:
                dup_waste += sz * (len(indices) - 1)

        f_stats = fstore.stats()
        d_stats = dindex.stats()
        pruned_f = fstore.prune_and_vacuum() if repair else 0
        pruned_d = dindex.prune_and_vacuum() if repair else 0

    p_stats = _check_palette_db(repair=repair)
    cache_total = f_stats["size_bytes"] + d_stats["size_bytes"] + p_stats["size_bytes"]

    summary_lines = [
        f"共扫描 {len(files)} 项素材（总占用 {_fmt_size(total_size)}）",
        f"丢失死链：{missing_count} 项 · 空文件：{empty_count} 项 · 损坏图片：{corrupt_count} 项",
        f"库目录未索引孤儿文件：{len(orphan_files)} 项" + (f"（示例：{orphan_files[0].name}）" if orphan_files else ""),
        f"已缓存特征库：{f_stats['total']} 条（失效 {f_stats['stale']} 条） · 文档 FTS5 索引：{d_stats['total']} 篇",
        f"本地索引与色彩缓存总占用：{_fmt_size(cache_total)}" + (f" · 已清理失效缓存 {pruned_f + pruned_d} 条并压缩数据库" if repair else ""),
    ]
    if dup_waste > 0:
        summary_lines.append(f"已发现完全重复素材约可释放：{_fmt_size(dup_waste)}（请使用「重复文件检测」核对）")

    # Prepend summary as index -1 (handled cleanly by UI) or index 0
    rows.insert(0, [-1, "\n".join(summary_lines)])
    return rows
