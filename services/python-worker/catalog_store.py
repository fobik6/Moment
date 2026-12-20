"""Moment SQLite + XML compatible media library business & persistence engine.

Reads and writes the exact `moment.sqlite` schema (`collections`, `records`, `tags`,
`user_version=1`) and XML compatibility snapshots (`library.xml`, `categories.xml`)
used by the WPF frontend, providing full CRUD for media items, tags/categories,
and project boxes.
"""
from datetime import datetime
from contextlib import closing
import hashlib
import os
from pathlib import Path
import re
import shutil
import sqlite3
import tempfile
import threading
from weakref import WeakValueDictionary
import time
from functools import cached_property, wraps
import uuid
import xml.etree.ElementTree as ET

import doc_classifier

_HEX_COLOR_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
_TAG_PALETTE = ("#3B82F6", "#10B981", "#F59E0B", "#EF4444", "#8B5CF6", "#EC4899", "#06B6D4", "#84CC16")


def _text(elem, tag, default=""):
    child = elem.find(tag)
    return child.text if (child is not None and child.text is not None) else default


def _bool(elem, tag, default=False):
    val = _text(elem, tag, "").strip().lower()
    if val in ("true", "1"):
        return True
    if val in ("false", "0"):
        return False
    return default


def _set_sub(parent, tag, value):
    sub = ET.SubElement(parent, tag)
    sub.text = str(value)
    return sub


def _memory_from_xml(elem):
    tag_ids = [
        t.text.strip()
        for t in elem.findall("TagIds/string")
        if t.text and t.text.strip()
    ]
    cat_id = _text(elem, "CategoryId", "").strip()
    if cat_id and cat_id not in tag_ids:
        tag_ids.insert(0, cat_id)
    palette = [
        c.text.strip()
        for c in elem.findall("Palette/string")
        if c.text and c.text.strip()
    ]
    return {
        "id": _text(elem, "Id"),
        "name": _text(elem, "Name"),
        "file": _text(elem, "File"),
        "added": _text(elem, "Added"),
        "video": _bool(elem, "Video"),
        "audio": _bool(elem, "Audio"),
        "document": _bool(elem, "Document"),
        "favorite": _bool(elem, "Favorite"),
        "category_id": cat_id if elem.find("CategoryId") is not None else next(iter(tag_ids), ""),
        "doc_category": _text(elem, "DocCategory"),
        "tag_ids": tag_ids,
        "project_id": _text(elem, "ProjectId"),
        "content_hash": _text(elem, "ContentHash"),
        "palette": palette,
        "palette_angle": _text(elem, "PaletteAngle", ""),
    }


def _memory_to_xml(item):
    el = ET.Element("Memory")
    _set_sub(el, "Id", item["id"])
    _set_sub(el, "Name", item.get("name", ""))
    _set_sub(el, "File", item.get("file", ""))
    _set_sub(el, "Added", item.get("added") or datetime.now().isoformat())
    _set_sub(el, "Video", "true" if item.get("video") else "false")
    _set_sub(el, "Audio", "true" if item.get("audio") else "false")
    _set_sub(el, "Document", "true" if item.get("document") else "false")
    _set_sub(el, "Favorite", "true" if item.get("favorite") else "false")
    cat_id = item.get("category_id") or ""
    if item.get("document") and item.get("doc_category"):
        _set_sub(el, "DocCategory", item["doc_category"])
    if cat_id or (item.get("document") and item.get("tag_ids")):
        _set_sub(el, "CategoryId", cat_id)
    tag_ids = [t for t in (item.get("tag_ids") or []) if t]
    if tag_ids:
        tags_el = ET.SubElement(el, "TagIds")
        for tid in dict.fromkeys(tag_ids):
            _set_sub(tags_el, "string", tid)
    proj_id = item.get("project_id") or ""
    if proj_id:
        _set_sub(el, "ProjectId", proj_id)
    chash = item.get("content_hash") or ""
    if chash:
        _set_sub(el, "ContentHash", chash)
    pal = [c for c in (item.get("palette") or []) if c]
    if pal:
        pal_el = ET.SubElement(el, "Palette")
        for c in pal[:5]:
            _set_sub(pal_el, "string", c)
    if item.get("palette_angle"):
        _set_sub(el, "PaletteAngle", item["palette_angle"])
    return el


def _category_from_xml(elem):
    return {
        "id": _text(elem, "Id"),
        "name": _text(elem, "Name"),
        "color": _text(elem, "Color", "#3B82F6"),
    }


def _category_to_xml(cat):
    el = ET.Element("Category")
    _set_sub(el, "Id", cat["id"])
    _set_sub(el, "Name", cat["name"])
    _set_sub(el, "Color", cat.get("color") or "#3B82F6")
    return el


_library_locks = WeakValueDictionary()
_registry_lock = threading.Lock()


def _library_lock(root):
    key = Path(root).resolve()
    with _registry_lock:
        lock = _library_locks.get(key)
        if lock is None:
            lock = _library_locks[key] = threading.RLock()
        return lock


_exports = threading.local()


def _serialized(method):
    @wraps(method)
    def wrapped(self, *args, **kwargs):
        outer = not hasattr(_exports, "pending")
        if outer:
            _exports.pending = {}
        try:
            with _library_lock(self.root):
                return method(self, *args, **kwargs)
        finally:
            if outer:
                pending = _exports.pending
                del _exports.pending
                for store in pending.values():
                    store._retry_xml_publish()
    return wrapped


def _atomic_write(path, content):
    tmp = tempfile.NamedTemporaryFile(dir=path.parent, delete=False)
    try:
        with tmp:
            tmp.write(content)
        os.replace(tmp.name, path)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


_snapshots = {}
_snapshot_lock = threading.Lock()


def invalidate_library(root=None):
    with _snapshot_lock:
        if root is None:
            _snapshots.clear()
        else:
            _snapshots.pop(os.path.normcase(os.path.abspath(root)), None)


def library_snapshot(root):
    key = os.path.normcase(os.path.abspath(root))
    with _snapshot_lock:
        now = time.monotonic()
        for path in list(_snapshots):
            if _snapshots[path].expires <= now:
                del _snapshots[path]
        if key not in _snapshots:
            if len(_snapshots) >= 4:
                del _snapshots[next(iter(_snapshots))]
            _snapshots[key] = LibrarySnapshot(key, now + 2.5)
        return _snapshots[key]


class LibrarySnapshot:
    """Read-only API data. Detached snapshots cannot repopulate the cache after writes."""
    def __init__(self, root, expires):
        self.root = root
        self.expires = expires
        self.lock = threading.RLock()
        self.display = {}
        self.results = {}

    @cached_property
    def store(self):
        return CatalogStore(self.root)

    @cached_property
    def media(self):
        return self.store.list_media()

    @cached_property
    def categories(self):
        return self.store.list_categories()


class CatalogStore:
    """SQLite + XML dual-write library engine compatible with Moment's C# Catalog."""

    def __init__(self, root):
        self.root = Path(root)
        self.root.mkdir(parents=True, exist_ok=True)
        self.db_path = self.root / "moment.sqlite"
        with _library_lock(self.root):
            self._init_db()
        self._retry_xml_publish()

    def _connect(self):
        conn = sqlite3.connect(self.db_path, timeout=4)
        try:
            conn.execute("PRAGMA busy_timeout=3500")
            conn.execute("PRAGMA synchronous=FULL")
            conn.execute("PRAGMA trusted_schema=OFF")
        except BaseException:
            conn.close()
            raise
        return conn

    def _init_db(self):
        conn = self._connect()
        try:
            conn.execute("CREATE TABLE IF NOT EXISTS pending_xml(kind TEXT PRIMARY KEY, filename TEXT NOT NULL)")
            ver = conn.execute("PRAGMA user_version").fetchone()[0]
            if ver == 0:
                conn.executescript("""
                    CREATE TABLE IF NOT EXISTS collections(kind TEXT PRIMARY KEY, root TEXT NOT NULL);
                    CREATE TABLE IF NOT EXISTS records(
                        kind TEXT, id TEXT, ordinal INTEGER, name TEXT, file TEXT,
                        project TEXT, hash TEXT, payload TEXT NOT NULL,
                        PRIMARY KEY(kind, id)
                    );
                    CREATE INDEX IF NOT EXISTS by_position ON records(kind, ordinal);
                    CREATE INDEX IF NOT EXISTS by_project ON records(project);
                    CREATE INDEX IF NOT EXISTS by_hash ON records(hash);
                    CREATE TABLE IF NOT EXISTS tags(media_id TEXT, category_id TEXT, PRIMARY KEY(media_id, category_id));
                    PRAGMA user_version=1;
                """)
            elif ver != 1:
                raise ValueError(f"Unsupported moment.sqlite user_version: {ver}")
            if not conn.execute("SELECT 1 FROM sqlite_master WHERE name='media_page'").fetchone():
                with conn:
                    conn.execute("BEGIN IMMEDIATE")
                    conn.execute("CREATE TABLE media_page(id TEXT PRIMARY KEY, added TEXT, type TEXT, favorite INTEGER, category TEXT, folded TEXT)")
                    conn.execute("CREATE INDEX page_date ON media_page(added DESC)")
                    conn.execute("CREATE INDEX page_type ON media_page(type,added DESC)")
                    conn.execute("CREATE INDEX page_name ON media_page(folded)")
                    for payload, in conn.execute("SELECT payload FROM records WHERE kind='media'"):
                        self._index_row(conn, ET.fromstring(payload))
        finally:
            conn.close()

    @staticmethod
    def _index_row(db, element):
        item = _memory_from_xml(element)
        kind = next((k for k in ("video", "audio", "document") if item[k]), "photo")
        db.execute("INSERT OR REPLACE INTO media_page VALUES(?,?,?,?,?,?)",
                   (item["id"], item["added"], kind, item["favorite"], item["category_id"], item["name"].lower()))
        db.execute("DELETE FROM tags WHERE media_id=?", (item["id"],))
        db.executemany("INSERT OR IGNORE INTO tags VALUES(?,?)", ((item["id"], t) for t in item["tag_ids"]))

    @_serialized
    def page(self, data, limit, offset):
        with closing(self._connect()) as db:
            if not db.execute("SELECT 1 FROM collections WHERE kind='media'").fetchone():
                if not (self.root / "library.xml").exists():
                    return [], 0
                self.save_media(self.list_media())
            db.create_function("format_match", 2, doc_classifier.matches_format)
            db.create_function("fold", 1, lambda value: (value or "").lower())
            args = []
            clauses = ["r.kind='media'"]
            kind = data.get("kind") or data.get("view")
            if kind in ("photo", "image", "document", "video", "audio"):
                clauses.append("m.type=?")
                args.append("photo" if kind == "image" else kind)
            if data.get("favorite") is True or data.get("view") == "favorite":
                clauses.append("m.favorite=1")
            for key, column in (("project_id","r.project"),("category_id","m.category")):
                if data.get(key) is not None:
                    clauses.append(column + "=?")
                    args.append(data[key])
            tag = data.get("tag_id")
            if tag == "":
                clauses.append("NOT EXISTS(SELECT 1 FROM tags t JOIN records c ON c.kind='categories' AND c.id=t.category_id WHERE t.media_id=m.id)")
            elif tag is not None:
                clauses.append("EXISTS(SELECT 1 FROM tags t WHERE t.media_id=m.id AND t.category_id=?)")
                args.append(tag)
            if data.get("doc_category"):
                clauses.append("m.type='document' AND format_match(coalesce(nullif(r.file,''),r.name),?)")
                args.append(data["doc_category"])
            if data.get("query"):
                needle = data["query"].strip().lower()
                clauses.append("(instr(m.folded,?) OR EXISTS(SELECT 1 FROM tags t JOIN records c ON c.kind='categories' AND c.id=t.category_id WHERE t.media_id=m.id AND instr(fold(c.name),?)))")
                args.extend([needle,needle])
            order = {"name":"m.folded","oldest":"m.added"}.get(data.get("sort"),"m.added DESC")
            sql = " FROM media_page m JOIN records r ON r.id=m.id WHERE " + " AND ".join(clauses)
            db.execute("BEGIN")
            total = db.execute("SELECT count(*)"+sql,args).fetchone()[0]
            rows = db.execute("SELECT r.payload"+sql+" ORDER BY "+order+",r.ordinal LIMIT ? OFFSET ?",[*args,limit,offset])
            return [_memory_from_xml(ET.fromstring(row[0])) for row in rows], total

    def music_count(self):
        return len(self._read_collection_xml("music", "music-library.xml"))

    def _music_collection(self, db, mirror):
        result = ET.Element("ArrayOfMusicItem")
        ids = set()
        for rid, payload in db.execute(
                "SELECT id,payload FROM records WHERE kind='music' ORDER BY ordinal"):
            item = ET.fromstring(payload)
            if not item.findtext("Id"):
                if item.find("Id") is None:
                    _set_sub(item, "Id", rid)
                else:
                    item.find("Id").text = rid
            ids.add(item.findtext("Id"))
            result.append(item)
        # A pending export means the mirror may still contain deleted tracks.
        if mirror.is_file() and not db.execute(
                "SELECT 1 FROM pending_xml WHERE kind='music'").fetchone():
            try:
                xml = ET.parse(mirror).getroot()
            except (ET.ParseError, OSError):
                if not db.execute("SELECT 1 FROM collections WHERE kind='music'").fetchone():
                    raise
            else:
                for item in xml:
                    if item.findtext("Id") not in ids:
                        result.append(item)
        return result

    def _read_collection_xml(self, kind, fallback_filename):
        conn = self._connect()
        try:
            if kind == "music":
                return self._music_collection(conn, self.root / fallback_filename)
            row = conn.execute("SELECT root FROM collections WHERE kind=?", (kind,)).fetchone()
            if row:
                payloads = [
                    r[0] for r in conn.execute("SELECT payload FROM records WHERE kind=? ORDER BY ordinal", (kind,))
                ]
                xml_str = f"<{row[0]} xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance'>{''.join(payloads)}</{row[0]}>"
                return ET.fromstring(xml_str)
        finally:
            conn.close()
        xml_path = self.root / fallback_filename
        if xml_path.is_file():
            return ET.parse(xml_path).getroot()
        return None

    @_serialized
    def _write_collection(self, kind, root_tag, elements, xml_filename):
        conn = self._connect()
        try:
            conn.execute("BEGIN IMMEDIATE")
            existing = {rid: (pos, xml) for rid, pos, xml in conn.execute(
                "SELECT id,ordinal,payload FROM records WHERE kind=?", (kind,))}
            seen = set()
            conn.execute("INSERT OR REPLACE INTO collections VALUES(?,?)", (kind, root_tag))
            for ordinal, el in enumerate(elements):
                target = el.find("Item") if kind == "trash" else el
                rec_id = _text(target, "Id")
                name = _text(target, "Name")
                fname = _text(target, "File")
                proj = _text(target, "ProjectId")
                chash = _text(target, "ContentHash")
                payload = ET.tostring(el, encoding="unicode")
                if rec_id in seen:
                    raise ValueError("Duplicate record id")
                seen.add(rec_id)
                previous = existing.pop(rec_id, None)
                if previous and previous[1] == payload:
                    if previous[0] != ordinal:
                        conn.execute("UPDATE records SET ordinal=? WHERE kind=? AND id=?", (ordinal, kind, rec_id))
                    continue
                conn.execute(
                    "INSERT OR REPLACE INTO records VALUES(?,?,?,?,?,?,?,?)",
                    (kind, rec_id, ordinal, name, fname, proj, chash, payload),
                )
                if kind == "media":
                    self._index_row(conn, target)
            conn.executemany("DELETE FROM records WHERE kind=? AND id=?", ((kind, rid) for rid in existing))
            if kind == "media":
                conn.executemany("DELETE FROM media_page WHERE id=?", ((rid,) for rid in existing))
                conn.executemany("DELETE FROM tags WHERE media_id=?", ((rid,) for rid in existing))
            conn.execute("INSERT OR REPLACE INTO pending_xml(rowid,kind,filename) VALUES(random(),?,?)", (kind, xml_filename))
            conn.commit()
        except Exception:
            conn.rollback()
            raise
        finally:
            conn.close()

        invalidate_library(self.root)
        self._retry_xml_publish()

    def _retry_xml_publish(self):
        # The pending row commits with the collection. Even opening the export
        # connection can fail, and callers must never undo committed files.
        if hasattr(_exports, "pending"):
            _exports.pending[self.db_path] = self
            return
        try:
            with _library_lock(self.root / ".xml-export"):
                self._publish_pending()
        except Exception:
            import logging
            logging.getLogger(__name__).warning("XML export pending retry", exc_info=True)

    def _publish_pending(self):
        # SQLite is authoritative. Unfinished exports survive crashes and are retried.
        with closing(self._connect()) as db:
            while True:
                with db:
                    db.execute("BEGIN")
                    job = db.execute(
                        "SELECT pending_xml.rowid, kind, filename, root FROM pending_xml "
                        "JOIN collections USING(kind) LIMIT 1"
                    ).fetchone()
                    if not job:
                        return
                    generation, kind, filename, tag = job
                    if filename not in ("library.xml", "music-library.xml", "categories.xml"):
                        raise ValueError("Unexpected collection name")
                    body = "".join(row[0] for row in db.execute(
                        "SELECT payload FROM records WHERE kind=? ORDER BY ordinal", (kind,)))
                path = self.root / filename
                xml = f'<?xml version="1.0" encoding="utf-8"?>\r\n<{tag} xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">{body}</{tag}>'
                staged = path.with_name(uuid.uuid4().hex + ".tmp")
                try:
                    _atomic_write(staged, xml.encode())
                    if path.exists():
                        shutil.copy2(path, str(path) + ".bak")
                    # A replacement row has a fresh generation even after an empty queue.
                    with db:
                        removed = db.execute("DELETE FROM pending_xml WHERE kind=? AND rowid=?",
                                             (kind, generation))
                        if removed.rowcount:
                            os.replace(staged, path)
                finally:
                    staged.unlink(missing_ok=True)

    def _edit_one(self, media_id, change):
        with closing(self._connect()) as db, db:
            if not db.execute("SELECT 1 FROM collections WHERE kind='media'").fetchone():
                self.save_media(self.list_media())
            db.execute("BEGIN IMMEDIATE")
            row = db.execute("SELECT payload FROM records WHERE kind='media' AND id=?", (media_id,)).fetchone()
            if not row:
                raise KeyError("未找到指定素材")
            item = _memory_from_xml(ET.fromstring(row[0]))
            change(item)
            payload = ET.tostring(_memory_to_xml(item), encoding="unicode")
            db.execute("UPDATE records SET name=?,payload=? WHERE kind='media' AND id=?", (item["name"], payload, media_id))
            self._index_row(db, ET.fromstring(payload))
            db.execute("INSERT OR REPLACE INTO pending_xml(rowid,kind,filename) VALUES(random(),'media','library.xml')")
        invalidate_library(self.root)
        self._retry_xml_publish()
        return item

    # ---- Media CRUD ----

    def list_media(self):
        root_el = self._read_collection_xml("media", "library.xml")
        if root_el is None:
            return []
        return [_memory_from_xml(child) for child in root_el]

    @_serialized
    def save_media(self, items):
        elements = [_memory_to_xml(item) for item in items]
        self._write_collection("media", "ArrayOfMemory", elements, "library.xml")

    def get_media(self, media_id):
        return next((m for m in self.list_media() if m["id"] == media_id), None)

    @_serialized
    def rename_media(self, media_id, new_name):
        clean = (new_name or "").strip()
        if not clean or len(clean) > 120:
            raise ValueError("名称不能为空且不能超过 120 个字符")
        def change(target):
            target["name"] = clean
        return self._edit_one(media_id, change)

    @_serialized
    def toggle_favorite(self, media_id, value=None):
        def change(target):
            target["favorite"] = not target["favorite"] if value is None else bool(value)
        return self._edit_one(media_id, change)

    @_serialized
    def assign_documents(self, media_ids, category_id):
        if category_id and category_id not in {c["id"] for c in self.list_categories()}:
            raise ValueError("Unknown category")
        items = self.list_media()
        updated = 0
        for item in items:
            if not item["document"] or item["id"] not in media_ids or item["category_id"] == category_id:
                continue
            tags = [t for t in item["tag_ids"] if t not in (item["category_id"], category_id)]
            item["tag_ids"] = ([category_id] if category_id else []) + tags
            item["category_id"] = category_id
            updated += 1
        if updated:
            self.save_media(items)
        return updated

    def query_media(self, kind=None, tag_id=None, project_id=None, favorite=None,
                    doc_category=None, query=None, sort="newest", category_id=None, *, snapshot=None):
        items = list(snapshot.media) if snapshot else self.list_media()
        if tag_id == "" or query:
            cats = snapshot.categories if snapshot else self.list_categories()
            categories = {c["id"]: c for c in cats}
        if kind in ("photo", "image"):
            items = [m for m in items if not m["video"] and not m["audio"] and not m["document"]]
        elif kind == "video":
            items = [m for m in items if m["video"]]
        elif kind == "audio":
            items = [m for m in items if m["audio"]]
        elif kind == "document":
            items = [m for m in items if m["document"]]
        if favorite is True:
            items = [m for m in items if m["favorite"]]
        if tag_id is not None:
            if tag_id == "":
                items = [m for m in items if not any(t in categories for t in m["tag_ids"])]
            else:
                items = [m for m in items if tag_id in m["tag_ids"]]
        if project_id is not None:
            items = [m for m in items if (m.get("project_id") or "") == project_id]
        if category_id is not None:
            items = [m for m in items if m["category_id"] == category_id]
        if doc_category:
            items = [m for m in items if m["document"] and
                     doc_classifier.matches_format(m["file"] or m["name"], doc_category)]
        if query:
            needle = query.strip().lower()
            matching_cat_ids = {cid for cid, c in categories.items() if needle in c["name"].lower()}
            items = [
                m for m in items
                if needle in (m.get("name") or "").lower()
                or any(tid in matching_cat_ids for tid in m["tag_ids"])
            ]
        if sort == "oldest":
            items.sort(key=lambda m: m.get("added") or "")
        elif sort == "name":
            items.sort(key=lambda m: (m.get("name") or "").lower())
        else:
            items.sort(key=lambda m: m.get("added") or "", reverse=True)
        return items

    # ---- Category / Tag CRUD ----

    def list_categories(self):
        root_el = self._read_collection_xml("categories", "categories.xml")
        if root_el is None:
            return []
        return [_category_from_xml(child) for child in root_el]

    @_serialized
    def save_categories(self, categories):
        elements = [_category_to_xml(c) for c in categories]
        self._write_collection("categories", "ArrayOfCategory", elements, "categories.xml")

    @_serialized
    def create_category(self, name, color=None):
        clean = (name or "").strip()
        if not clean or len(clean) > 32:
            raise ValueError("标签名称需为 1–32 个字符")
        cats = self.list_categories()
        if any(c["name"].lower() == clean.lower() for c in cats):
            raise ValueError("已存在同名标签")
        chosen_color = color if (color and _HEX_COLOR_RE.match(color)) else _TAG_PALETTE[len(cats) % len(_TAG_PALETTE)]
        created = {"id": uuid.uuid4().hex, "name": clean, "color": chosen_color}
        cats.append(created)
        self.save_categories(cats)
        return created

    @_serialized
    def rename_category(self, category_id, new_name, color=None):
        clean = (new_name or "").strip()
        if not clean or len(clean) > 32:
            raise ValueError("标签名称需为 1–32 个字符")
        cats = self.list_categories()
        target = next((c for c in cats if c["id"] == category_id), None)
        if target is None:
            raise KeyError("未找到指定标签")
        if any(c["id"] != category_id and c["name"].lower() == clean.lower() for c in cats):
            raise ValueError("已存在同名标签")
        target["name"] = clean
        if color and _HEX_COLOR_RE.match(color):
            target["color"] = color
        self.save_categories(cats)
        return target

    @_serialized
    def delete_category(self, category_id):
        cats = self.list_categories()
        remaining = [c for c in cats if c["id"] != category_id]
        if len(remaining) == len(cats):
            raise KeyError("未找到指定标签")
        self.save_categories(remaining)
        items = self.list_media()
        changed = False
        for m in items:
            if category_id in m["tag_ids"]:
                m["tag_ids"] = [t for t in m["tag_ids"] if t != category_id]
                m["category_id"] = m["tag_ids"][0] if m["tag_ids"] else ""
                changed = True
            if m.get("project_id") == category_id:
                m["project_id"] = ""
                changed = True
        if changed:
            self.save_media(items)
        return {"deleted": category_id, "remaining": len(remaining)}

    @_serialized
    def toggle_tag(self, media_id, category_id):
        cats = {c["id"] for c in self.list_categories()}
        if category_id not in cats:
            raise ValueError("无效的标签 ID")
        def change(target):
            if category_id in target["tag_ids"]:
                target["tag_ids"] = [t for t in target["tag_ids"] if t != category_id]
            else:
                target["tag_ids"].append(category_id)
            target["category_id"] = target["tag_ids"][0] if target["tag_ids"] else ""
        return self._edit_one(media_id, change)

    # ---- Project Boxes CRUD ----

    def list_projects(self):
        cats = self.list_categories()
        items = self.list_media()
        projects = []
        for c in cats:
            members = [m for m in items if m.get("project_id") == c["id"]]
            projects.append({
                "id": c["id"],
                "name": c["name"],
                "color": c["color"],
                "count": len(members),
                "preview_ids": [m["id"] for m in members[:4]],
            })
        unassigned = [m for m in items if not m.get("project_id")]
        return {"projects": projects, "unassigned_count": len(unassigned)}

    @_serialized
    def move_to_project(self, media_ids, project_id):
        if isinstance(media_ids, str):
            media_ids = [media_ids]
        target_ids = set(media_ids)
        cats = {c["id"] for c in self.list_categories()}
        if project_id and project_id not in cats:
            raise ValueError("无效的项目收纳盒 ID")
        items = self.list_media()
        moved = 0
        for m in items:
            if m["id"] in target_ids:
                m["project_id"] = project_id or ""
                moved += 1
        if moved:
            self.save_media(items)
        return {"moved": moved, "project_id": project_id or ""}

    # ---- Summary ----

    def summary(self, snapshot=None):
        items = snapshot.media if snapshot else self.list_media()
        cats = snapshot.categories if snapshot else self.list_categories()
        docs = [m for m in items if m["document"]]
        doc_stats = doc_classifier.classify_batch(docs)["summary"]
        return {
            "total": len(items),
            "photos": sum(1 for m in items if not m["video"] and not m["audio"] and not m["document"]),
            "videos": sum(1 for m in items if m["video"]),
            "audios": sum(1 for m in items if m["audio"]),
            "documents": len(docs),
            "favorites": sum(1 for m in items if m["favorite"]),
            "categories": len(cats),
            "document_categories": doc_stats,
        }
