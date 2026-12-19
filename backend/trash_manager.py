"""Crash-safe Recycle Bin (.trash) transaction and recovery manager.

Fully compatible with Moment's C# Trash.cs sidecar `.deleted.xml` format and
`moment.sqlite` `trash` collection. Handles atomic move-to-trash with rollback,
restore (preserving tags, project box, favorite, and original index), permanent purge,
and automatic 30-day expiry cleanup.
"""
from datetime import datetime, timedelta, timezone
import os
from pathlib import Path
import shutil
import xml.etree.ElementTree as ET

from catalog_store import _serialized, _atomic_write, invalidate_library, CatalogStore, _memory_from_xml, _memory_to_xml, _set_sub, _text, _bool


def _deleted_from_xml(elem):
    item_el = elem.find("Item")
    return {
        "item": _memory_from_xml(item_el) if item_el is not None else None,
        "music": _bool(elem, "Music"),
        "deleted_at": _text(elem, "DeletedAt"),
        "position": int(_text(elem, "Position", "0") or 0),
    }


def _deleted_to_xml(entry):
    el = ET.Element("DeletedMemory")
    item_el = _memory_to_xml(entry["item"])
    item_el.tag = "Item"
    el.append(item_el)
    _set_sub(el, "Music", "true" if entry.get("music") else "false")
    _set_sub(el, "DeletedAt", entry.get("deleted_at") or datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"))
    _set_sub(el, "Position", str(int(entry.get("position", 0))))
    return el


def _parse_utc(iso_str):
    if not iso_str:
        return None
    text = iso_str.strip()
    if text.endswith("Z"):
        text = text[:-1] + "+00:00"
    try:
        dt = datetime.fromisoformat(text)
        return dt if dt.tzinfo else dt.replace(tzinfo=timezone.utc)
    except ValueError:
        return None


class TrashManager:
    def __init__(self, root):
        self.root = Path(root)
        self.bin_dir = self.root / ".trash"
        self.store = CatalogStore(self.root)

    def _stored_path(self, filename):
        return self.bin_dir / filename

    def _sidecar_path(self, filename):
        return self.bin_dir / (filename + ".deleted.xml")

    def _sync_sqlite_trash(self, entries):
        root_el = ET.Element("ArrayOfDeletedMemory")
        root_el.set("xmlns:xsi", "http://www.w3.org/2001/XMLSchema-instance")
        elements = [_deleted_to_xml(e) for e in entries]
        conn = self.store._connect()
        try:
            conn.execute("BEGIN IMMEDIATE")
            conn.execute("DELETE FROM records WHERE kind='trash'")
            conn.execute("INSERT OR REPLACE INTO collections VALUES('trash','ArrayOfDeletedMemory')")
            for ordinal, el in enumerate(elements):
                target = el.find("Item")
                conn.execute(
                    "INSERT INTO records VALUES('trash',?,?,?,?,?,?,?)",
                    (
                        _text(target, "Id"),
                        ordinal,
                        _text(target, "Name"),
                        _text(target, "File"),
                        _text(target, "ProjectId"),
                        _text(target, "ContentHash"),
                        ET.tostring(el, encoding="unicode"),
                    ),
                )
            conn.commit()
            invalidate_library(self.root)
        except Exception:
            conn.rollback()
            raise
        finally:
            conn.close()

    @_serialized
    def list_trash(self, purge_expired=True, *, hide_expired=False):
        if not self.bin_dir.is_dir():
            return []
        entries = []
        cutoff = datetime.now(timezone.utc) - timedelta(days=30)
        changed = False
        for sidecar in sorted(self.bin_dir.glob("*.deleted.xml")):
            try:
                entry = _deleted_from_xml(ET.parse(sidecar).getroot())
                item = entry.get("item")
                if not item or not item.get("file"):
                    continue
                fname = item["file"]
                if Path(fname).name != fname or not self._stored_path(fname).is_file():
                    continue
                dt = _parse_utc(entry.get("deleted_at"))
                if dt and dt < cutoff and (purge_expired or hide_expired):
                    if purge_expired:
                        self._delete_files(fname)
                        changed = True
                    continue
                entries.append(entry)
            except Exception:
                continue
        if changed:
            self._sync_sqlite_trash(entries)
        entries.sort(key=lambda e: e.get("deleted_at") or "", reverse=True)
        return entries

    def _delete_files(self, filename):
        self._stored_path(filename).unlink(missing_ok=True)
        self._sidecar_path(filename).unlink(missing_ok=True)

    @_serialized
    def move_to_trash(self, media_ids):
        if isinstance(media_ids, str):
            media_ids = [media_ids]
        target_ids = set(media_ids)
        items = self.store.list_media()
        self.bin_dir.mkdir(parents=True, exist_ok=True)
        now_iso = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
        staged = []
        remaining = []
        try:
            for pos, m in enumerate(items):
                if m["id"] not in target_ids:
                    remaining.append(m)
                    continue
                fname = m["file"]
                src = self.root / fname
                dst = self._stored_path(fname)
                sidecar = self._sidecar_path(fname)
                entry = {"item": m, "music": False, "deleted_at": now_iso, "position": pos}
                _atomic_write(sidecar, b'<?xml version="1.0" encoding="utf-8"?>\r\n' + ET.tostring(_deleted_to_xml(entry), encoding="utf-8"))
                staged.append((entry, src, dst, sidecar))
                if src.exists():
                    shutil.move(str(src), str(dst))
            if not staged:
                return {"trashed": 0}
            self.store.save_media(remaining)
            all_trash = self.list_trash(purge_expired=False)
            self._sync_sqlite_trash(all_trash)
            return {"trashed": len(staged), "trash_count": len(all_trash)}
        except Exception:
            for entry, src, dst, sidecar in staged:
                try:
                    if dst.exists() and not src.exists():
                        shutil.move(str(dst), str(src))
                    sidecar.unlink(missing_ok=True)
                except Exception:
                    pass
            raise

    @_serialized
    def restore(self, media_ids):
        if isinstance(media_ids, str):
            media_ids = [media_ids]
        target_ids = set(media_ids)
        trash_entries = self.list_trash(purge_expired=False)
        to_restore = [e for e in trash_entries if e["item"]["id"] in target_ids and not e.get("music")]
        if not to_restore:
            return {"restored": 0}
        items = self.store.list_media()
        moved = []
        try:
            for entry in sorted(to_restore, key=lambda e: e.get("position", 0)):
                m = entry["item"]
                fname = m["file"]
                src = self._stored_path(fname)
                dst = self.root / fname
                if src.exists():
                    shutil.move(str(src), str(dst))
                    moved.append((src, dst, m))
                pos = max(0, min(entry.get("position", len(items)), len(items)))
                items.insert(pos, m)
            self.store.save_media(items)
            for entry in to_restore:
                self._sidecar_path(entry["item"]["file"]).unlink(missing_ok=True)
            remaining_trash = self.list_trash(purge_expired=False)
            self._sync_sqlite_trash(remaining_trash)
            return {"restored": len(to_restore), "trash_count": len(remaining_trash)}
        except Exception:
            for src, dst, _ in moved:
                try:
                    if dst.exists() and not src.exists():
                        shutil.move(str(dst), str(src))
                except Exception:
                    pass
            raise

    @_serialized
    def purge(self, media_ids=None):
        """Permanently delete specified trash IDs, or empty entire trash if media_ids is None."""
        trash_entries = self.list_trash(purge_expired=False)
        target_ids = None if media_ids is None else set([media_ids] if isinstance(media_ids, str) else media_ids)
        purged = 0
        remaining = []
        for entry in trash_entries:
            mid = entry["item"]["id"]
            if target_ids is None or mid in target_ids:
                self._delete_files(entry["item"]["file"])
                purged += 1
            else:
                remaining.append(entry)
        self._sync_sqlite_trash(remaining)
        return {"purged": purged, "trash_count": len(remaining)}
