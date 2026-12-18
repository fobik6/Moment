"""Moment SQLite + XML compatible media library business & persistence engine.

Reads and writes the exact `moment.sqlite` schema (`collections`, `records`, `tags`,
`user_version=1`) and XML compatibility snapshots (`library.xml`, `categories.xml`)
used by the WPF frontend, providing full CRUD for media items, tags/categories,
and project boxes.
"""
from datetime import datetime
import hashlib
import os
from pathlib import Path
import re
import shutil
import sqlite3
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
        "category_id": cat_id or (tag_ids[0] if tag_ids else ""),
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
    if cat_id:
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


class CatalogStore:
    """SQLite + XML dual-write library engine compatible with Moment's C# Catalog."""

    def __init__(self, root):
        self.root = Path(root)
        self.root.mkdir(parents=True, exist_ok=True)
        self.db_path = self.root / "moment.sqlite"
        self._init_db()

    def _connect(self):
        conn = sqlite3.connect(self.db_path, timeout=4)
        conn.execute("PRAGMA busy_timeout=3500")
        conn.execute("PRAGMA synchronous=FULL")
        conn.execute("PRAGMA trusted_schema=OFF")
        return conn

    def _init_db(self):
        conn = self._connect()
        try:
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
        finally:
            conn.close()

    def _read_collection_xml(self, kind, fallback_filename):
        conn = self._connect()
        try:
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

    def _write_collection(self, kind, root_tag, elements, xml_filename):
        root_el = ET.Element(root_tag)
        root_el.set("xmlns:xsi", "http://www.w3.org/2001/XMLSchema-instance")
        for el in elements:
            root_el.append(el)

        xml_path = self.root / xml_filename
        tmp_path = self.root / (xml_filename + ".tmp")
        bak_path = self.root / (xml_filename + ".bak")
        xml_bytes = b'<?xml version="1.0" encoding="utf-8"?>\r\n' + ET.tostring(root_el, encoding="utf-8")
        tmp_path.write_bytes(xml_bytes)

        conn = self._connect()
        try:
            conn.execute("BEGIN IMMEDIATE")
            conn.execute("DELETE FROM records WHERE kind=?", (kind,))
            conn.execute("INSERT OR REPLACE INTO collections VALUES(?,?)", (kind, root_tag))
            if kind == "media":
                conn.execute("DELETE FROM tags")
            for ordinal, el in enumerate(elements):
                target = el.find("Item") if kind == "trash" else el
                rec_id = _text(target, "Id")
                name = _text(target, "Name")
                fname = _text(target, "File")
                proj = _text(target, "ProjectId")
                chash = _text(target, "ContentHash")
                payload = ET.tostring(el, encoding="unicode")
                conn.execute(
                    "INSERT INTO records VALUES(?,?,?,?,?,?,?,?)",
                    (kind, rec_id, ordinal, name, fname, proj, chash, payload),
                )
                if kind == "media":
                    for tag in target.findall("TagIds/string"):
                        if tag.text and tag.text.strip():
                            conn.execute("INSERT OR IGNORE INTO tags VALUES(?,?)", (rec_id, tag.text.strip()))
            existed = xml_path.exists()
            if existed:
                shutil.copy2(xml_path, bak_path)
            os.replace(tmp_path, xml_path)
            conn.commit()
        except Exception:
            conn.rollback()
            if tmp_path.exists():
                tmp_path.unlink(missing_ok=True)
            raise
        finally:
            conn.close()

    # ---- Media CRUD ----

    def list_media(self):
        root_el = self._read_collection_xml("media", "library.xml")
        if root_el is None:
            return []
        return [_memory_from_xml(child) for child in root_el]

    def save_media(self, items):
        elements = [_memory_to_xml(item) for item in items]
        self._write_collection("media", "ArrayOfMemory", elements, "library.xml")

    def get_media(self, media_id):
        return next((m for m in self.list_media() if m["id"] == media_id), None)

    def rename_media(self, media_id, new_name):
        clean = (new_name or "").strip()
        if not clean or len(clean) > 120:
            raise ValueError("名称不能为空且不能超过 120 个字符")
        items = self.list_media()
        target = next((m for m in items if m["id"] == media_id), None)
        if target is None:
            raise KeyError("未找到指定素材")
        target["name"] = clean
        self.save_media(items)
        return target

    def toggle_favorite(self, media_id, value=None):
        items = self.list_media()
        target = next((m for m in items if m["id"] == media_id), None)
        if target is None:
            raise KeyError("未找到指定素材")
        target["favorite"] = (not target["favorite"]) if value is None else bool(value)
        self.save_media(items)
        return target

    def query_media(self, kind=None, tag_id=None, project_id=None, favorite=None,
                    doc_category=None, query=None, sort="newest"):
        items = self.list_media()
        categories = {c["id"]: c for c in self.list_categories()}
        if kind == "photo":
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
        if doc_category:
            items = [m for m in items if m["document"] and doc_classifier.classify_extension(m["file"] or m["name"]) == doc_category]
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

    def save_categories(self, categories):
        elements = [_category_to_xml(c) for c in categories]
        self._write_collection("categories", "ArrayOfCategory", elements, "categories.xml")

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

    def toggle_tag(self, media_id, category_id):
        cats = {c["id"] for c in self.list_categories()}
        if category_id not in cats:
            raise ValueError("无效的标签 ID")
        items = self.list_media()
        target = next((m for m in items if m["id"] == media_id), None)
        if target is None:
            raise KeyError("未找到指定素材")
        if category_id in target["tag_ids"]:
            target["tag_ids"] = [t for t in target["tag_ids"] if t != category_id]
        else:
            target["tag_ids"].append(category_id)
        target["category_id"] = target["tag_ids"][0] if target["tag_ids"] else ""
        self.save_media(items)
        return target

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

    def summary(self):
        items = self.list_media()
        cats = self.list_categories()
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
