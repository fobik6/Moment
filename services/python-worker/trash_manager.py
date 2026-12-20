"""Crash-safe Recycle Bin (.trash) transaction and recovery manager.

Fully compatible with Moment's C# Trash.cs sidecar `.deleted.xml` format and
`moment.sqlite` `trash` collection. Handles atomic move-to-trash with rollback,
restore (preserving tags, project box, favorite, and original index), permanent purge,
and automatic 30-day expiry cleanup.
"""
from datetime import datetime, timedelta, timezone
import logging
import os
import uuid
from pathlib import Path
import shutil
import xml.etree.ElementTree as ET

from catalog_store import _serialized, _atomic_write, invalidate_library, CatalogStore, _memory_from_xml, _memory_to_xml, _set_sub, _text, _bool


def _deleted_from_xml(elem):
    item_el = elem.find("Item")
    return {
        "item": _memory_from_xml(item_el) if item_el is not None else None,
        "music": _bool(elem, "Music"),
        "missing": _bool(elem, "Missing"),
        "original_file": _text(elem, "OriginalFile"),
        "music_xml": ET.tostring(item_el, encoding="unicode") if item_el is not None and _bool(elem, "Music") else "",
        "deleted_at": _text(elem, "DeletedAt"),
        "position": int(_text(elem, "Position", "0") or 0),
    }


def _deleted_to_xml(entry):
    el = ET.Element("DeletedMemory")
    if entry.get("music_xml"):
        item_el = ET.fromstring(entry["music_xml"])
        item_el.find("File").text = entry["item"]["file"]
    else:
        item_el = _memory_to_xml(entry["item"])
    if entry.get("missing"):
        _set_sub(el, "Missing", "true")
    if entry.get("original_file"):
        _set_sub(el, "OriginalFile", entry["original_file"])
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
        self._checked(self.root)
        self.store = CatalogStore(self.root)

    @staticmethod
    def _checked(path):
        try:
            info = path.lstat()
        except FileNotFoundError:
            return path
        if path.is_symlink() or getattr(info, "st_file_attributes", 0) & 0x400:
            raise ValueError("Unsafe library link")
        return path

    def _safe(self, name, trash=False):
        if (not name or name in (".", "..") or name.rstrip(" .") != name
                or any(c in name for c in "/\\:\0") or (os.path.isreserved(name) if hasattr(os.path, "isreserved") else Path(name).is_reserved())):
            raise ValueError("Invalid library filename")
        base = self._checked(self.root)
        if trash:
            base = self._checked(self.bin_dir)
        path = self._checked(base / name)
        if path.resolve().parent != base.resolve():
            raise ValueError("Outside library")
        return path

    @property
    def pending(self):
        return self._safe(".sync-pending", True)

    def _stored_path(self, filename):
        return self._safe(filename, True)

    def _sidecar_path(self, filename):
        return self._safe(filename + ".deleted.xml", True)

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
        self._checked(self.root)
        if not self._checked(self.bin_dir).is_dir():
            return []
        entries = []
        now = datetime.now(timezone.utc)
        cutoff = now - timedelta(days=30)
        retry = self.pending.exists()
        cleanup_failed = False
        changed = False
        active = {}
        for sidecar in sorted(self.bin_dir.glob("*.deleted.xml")):
            try:
                entry = _deleted_from_xml(ET.parse(self._safe(sidecar.name, True)).getroot())
                item = entry.get("item")
                if not item or not item.get("file"):
                    continue
                fname = item["file"]
                if self._sidecar_path(fname) != sidecar:
                    continue
                if not self._stored_path(fname).is_file() and not entry["missing"]:
                    if retry:
                        music = entry["music"]
                        if music not in active:
                            active[music] = {m["id"] for m in self._items(music)}
                        if item["id"] in active[music]:
                            sidecar.unlink(missing_ok=True)
                    continue
                dt = _parse_utc(entry.get("deleted_at"))
                entry["days_left"] = max(0, min(30, 30 - (now - dt).days)) if dt else 30
                if dt and dt < cutoff and (purge_expired or hide_expired):
                    if purge_expired:
                        self._delete_files(fname)
                        changed = True
                        continue
                entries.append(entry)
            except Exception:
                cleanup_failed = True
                continue
        if changed or retry:
            try:
                self.pending.touch()
                self._sync_sqlite_trash(entries)
                if not cleanup_failed:
                    self.pending.unlink(missing_ok=True)
            except Exception:
                logging.getLogger(__name__).warning("Trash sync pending retry", exc_info=True)
        if hide_expired:
            entries = [e for e in entries if (_parse_utc(e["deleted_at"]) or cutoff) >= cutoff]
        entries.sort(key=lambda e: e.get("deleted_at") or "", reverse=True)
        return entries

    def _delete_files(self, filename):
        self._stored_path(filename).unlink(missing_ok=True)
        self._sidecar_path(filename).unlink(missing_ok=True)

    def _items(self, music):
        if not music:
            return self.store.list_media()
        return [dict(_memory_from_xml(el), music_xml=ET.tostring(el, encoding="unicode"))
                for el in self.store._read_collection_xml("music", "music-library.xml")]

    def _save(self, items, music):
        if not music:
            return self.store.save_media(items)
        elements = []
        for item in items:
            el = ET.fromstring(item["music_xml"])
            el.tag = "MusicItem"
            el.find("File").text = item["file"]
            elements.append(el)
        self.store._write_collection("music", "ArrayOfMusicItem", elements, "music-library.xml")

    @_serialized
    def move_to_trash(self, media_ids, *, music=False, shared=False):
        if isinstance(media_ids, str):
            media_ids = [media_ids]
        target_ids = set(media_ids)
        items = self._items(music)
        self._safe(".sync-pending", True)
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
                src = self._safe(fname)
                original = fname
                if src.exists() and not src.is_file():
                    raise ValueError("Invalid library file")
                while self._stored_path(fname).exists() or self._sidecar_path(fname).exists():
                    fname = uuid.uuid4().hex + src.suffix
                dst = self._stored_path(fname)
                sidecar = self._sidecar_path(fname)
                entry = {"item": dict(m, file=fname), "music": music, "music_xml": m.get("music_xml"),
                         "original_file": original if original != fname else "", "missing": not src.exists(), "deleted_at": now_iso, "position": pos}
                _atomic_write(sidecar, b'<?xml version="1.0" encoding="utf-8"?>\r\n' + ET.tostring(_deleted_to_xml(entry), encoding="utf-8"))
                staged.append((entry, src, dst, sidecar))
                if shared and src.exists():
                    shutil.copy2(src, dst)
                elif src.exists():
                    shutil.move(str(src), str(dst))
            if not staged:
                return {"trashed": 0}
            self.pending.touch()
            self._save(remaining, music)
        except Exception:
            for entry, src, dst, sidecar in staged:
                try:
                    if shared:
                        dst.unlink(missing_ok=True)
                    elif dst.exists() and not src.exists():
                        shutil.move(str(dst), str(src))
                    sidecar.unlink(missing_ok=True)
                except Exception:
                    pass
            raise
        all_trash = self.list_trash(purge_expired=False)
        return {"trashed": len(staged), "trash_count": len(all_trash)}

    @_serialized
    def restore(self, media_ids):
        if isinstance(media_ids, str):
            media_ids = [media_ids]
        target_ids = set(media_ids)
        trash_entries = self.list_trash(purge_expired=False)
        selected = [e for e in trash_entries if e["item"]["id"] in target_ids]
        for music in (False, True):
            group = [e for e in selected if e["music"] == music]
            if group:
                self._restore_group(group, music)
        return {"restored": len(selected), "trash_count": len(trash_entries) - len(selected)}

    def _restore_group(self, to_restore, music):
        items = self._items(music)
        moved = []
        try:
            for entry in sorted(to_restore, key=lambda e: e.get("position", 0)):
                m = entry["item"]
                fname = m["file"]
                src = self._stored_path(fname)
                dst = self._safe(entry["original_file"] or fname)
                if music:
                    m["music_xml"] = entry["music_xml"]
                if entry["missing"]:
                    while dst.exists():
                        dst = self._safe(uuid.uuid4().hex + src.suffix)
                    m["file"] = dst.name
                    items.insert(max(0, entry["position"]), m)
                    continue
                # Windows rename fails if the destination exists. On POSIX
                # reserve it exclusively before replacing our own placeholder.
                while True:
                    try:
                        if os.name == "nt":
                            src.rename(dst)
                        else:
                            with dst.open("xb"):
                                pass
                            try:
                                os.replace(src, dst)
                            except Exception:
                                dst.unlink(missing_ok=True)
                                raise
                        break
                    except FileExistsError:
                        dst = self._safe(uuid.uuid4().hex + src.suffix)
                moved.append((src, dst, m))
                m["file"] = dst.name
                pos = max(0, min(entry.get("position", len(items)), len(items)))
                items.insert(pos, m)
            self.pending.touch()
            self._save(items, music)
        except Exception:
            for src, dst, _ in moved:
                try:
                    if dst.exists() and not src.exists():
                        shutil.move(str(dst), str(src))
                except Exception:
                    pass
            raise
        for entry in to_restore:
            if entry["missing"]:
                self._sidecar_path(entry["item"]["file"]).unlink(missing_ok=True)
        self.list_trash(purge_expired=False)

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
        self.pending.touch()
        self._sync_sqlite_trash(remaining)
        self.pending.unlink(missing_ok=True)
        return {"purged": purged, "trash_count": len(remaining)}
