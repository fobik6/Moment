"""WebView2 file responses and library imports."""
import sys
import base64
from datetime import datetime
import hashlib
import mimetypes
import os
import platform_support as desktop
from pathlib import Path
import re
import shutil
import tempfile
import threading
import perf_guard
from contextlib import nullcontext
import time
from urllib.parse import unquote
import uuid
import xml.etree.ElementTree as ET

from PIL import Image, ImageOps
from collections import Counter
import doc_classifier as formats
from catalog_store import _library_lock, invalidate_library, library_snapshot, CatalogStore, _memory_to_xml

MUSIC = {".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac"}
SUPPORTED = formats.PHOTO_EXTS | formats.AUDIO_EXTS | formats.VIDEO_EXTS | formats.EXTENSION_MAP.keys()


def app_root(config_dir=None):
    if config_dir is not None:
        return Path(config_dir).resolve()
    if os.getenv("MOMENT_ELECTRON") or (sys.platform != "win32" and not os.getenv("MOMENT_WEB_DIR")):
        return desktop.data_dir()
    web = os.getenv("MOMENT_WEB_DIR")
    return Path(web).resolve().parent if web else Path(__file__).resolve().parent.parent


def get_library_root(config_dir=None):
    base = app_root(config_dir)
    try:
        path = (base / "library-path.txt").read_text(encoding="utf-8-sig").strip()
        if os.path.isabs(path) and os.path.isdir(path):
            return {"root": str(Path(path).resolve())}
    except (OSError, ValueError, RuntimeError):
        pass
    if config_dir is None and os.getenv("MOMENT_ELECTRON"):
        legacy = os.getenv("MOMENT_LEGACY_DIR")
        if legacy and not (base / "library-path.txt").exists():
            try:
                saved = (Path(legacy) / "library-path.txt").read_text(encoding="utf-8-sig").strip()
                if os.path.isabs(saved) and os.path.isdir(saved):
                    return {"root": str(Path(saved).resolve())}
            except (OSError, ValueError, RuntimeError):
                pass
        base = desktop.library_base()
        if sys.platform == "win32":
            return {"root": str(base)}
    return {"root": str(base / "Library")}


def set_library_root(data, config_dir=None):
    path = data.get("path") if isinstance(data, dict) else None
    if not isinstance(path, str) or not path.strip() or not os.path.isabs(path):
        raise ValueError("Expected an absolute directory path")
    create = data.get("create_if_missing", True)
    if not isinstance(create, bool):
        raise ValueError("create_if_missing must be a boolean")
    root = Path(path).resolve()
    created = not root.exists()
    if created and create:
        os.makedirs(root, exist_ok=True)
    if not root.is_dir():
        raise ValueError("Invalid library directory")

    base = app_root(config_dir)
    base.mkdir(parents=True, exist_ok=True)
    tmp = tempfile.NamedTemporaryFile(dir=base, delete=False)
    try:
        with tmp:
            tmp.write(str(root).encode("utf-8"))
        os.replace(tmp.name, base / "library-path.txt")
        invalidate_library()
    finally:
        Path(tmp.name).unlink(missing_ok=True)
    return {"root": str(root), "created": created}


def media_path(root, name):
    if (not root or not name or Path(name).name != name or name in (".", "..")
            or any(c in name for c in "/\\:\0") or name.rstrip(" .") != name):
        raise ValueError("invalid filename")
    base = Path(root).resolve()
    path = (base / name).resolve()
    if path.parent != base or not path.is_file():
        raise FileNotFoundError
    return path


TEXT_PREVIEW = set("txt md markdown json py js ts cs html css xml csv log ini yaml yml sql sh ps1 bat".split())


def library_file(root, name):
    if not root or not isinstance(name, str) or not name:
        raise ValueError("missing path")
    base = Path(root).resolve()
    relative = Path(name)
    if relative.is_absolute():
        relative = relative.relative_to(base)
    if relative.anchor or any(":" in part or part.rstrip(" .") != part for part in relative.parts):
        raise ValueError("invalid path")
    path = (base / relative).resolve()
    if not path.is_relative_to(base) or not path.is_file():
        raise FileNotFoundError
    return path


def display_item(root, item):
    name = item.get("file") or item.get("name") or ""
    kind = next((key for key in ("video", "audio", "document") if item.get(key)), "photo")
    try:
        stat = library_file(root, name).stat()
    except (ValueError, OSError, RuntimeError):
        stat = None
    try:
        date = datetime.fromisoformat((item.get("added") or "").replace("Z", "+00:00"))
    except ValueError:
        date = datetime.fromtimestamp(stat.st_mtime) if stat else None
    day = date.date().isoformat() if date else ""
    return dict(item, kind=kind, trashed=False, ext=Path(name).suffix.lower()[1:], size_bytes=stat.st_size if stat else 0,
                date_day=day, date_month=day[:7],
                date_label=f"{date.year}年{date.month}月{date.day}日" if date else "",
                doc_category=formats.classify_extension(name) if kind == "document" else "")


def document_preview(path):
    size = path.stat().st_size
    ext = path.suffix.lower()[1:]
    if ext in TEXT_PREVIEW:
        import codecs
        limit = 16 * 1024
        with path.open("rb") as stream:
            raw = stream.read(limit)
        truncated = size > limit
        for encoding in ("utf-8-sig", "gb18030", "latin-1"):
            try:
                preview = codecs.getincrementaldecoder(encoding)().decode(raw, final=not truncated)
                break
            except UnicodeDecodeError:
                continue
        readable = True
    else:
        try:
            from doc_index import extract_text
            content = extract_text(path) or ""
        except Exception:
            content = ""
        preview, truncated = content[:8000], len(content) > 8000
        readable = bool(preview)
    return dict(ext=ext, size_bytes=size, preview=preview, truncated=truncated, readable=readable)


THUMB_BUDGET = 512 * 1024 * 1024
_thumb_locks = [threading.Lock() for _ in range(64)]
_decode_slots = threading.BoundedSemaphore(2)
_battery_slot = threading.Lock()
_prune_lock = threading.Lock()
_next_prune = 0.0
_new_bytes = 0


def _trim_cache(cache, target):
    global _next_prune, _new_bytes
    with _prune_lock:
        now = time.monotonic()
        _new_bytes += target.stat().st_size
        if now < _next_prune and _new_bytes < 16 * 1024 * 1024:
            return
        _next_prune, _new_bytes = now + 120, 0
        entries = []
        for entry in cache.glob("*.jpg"):
            try:
                info = entry.stat()
                entries.append((info.st_mtime_ns, info.st_size, entry))
            except OSError:
                continue
        size = sum(row[1] for row in entries)
        if size <= THUMB_BUDGET:
            return
        for _, length, entry in sorted(entries):
            if entry == target:
                continue
            try:
                entry.unlink()
                size -= length
            except OSError:
                continue
            if size <= THUMB_BUDGET * 0.9:
                break


def thumbnail(path, width):
    stat = path.stat()
    key = hashlib.sha256(repr((str(path), stat.st_mtime_ns, stat.st_size, width)).encode()).hexdigest()
    cache = desktop.data_dir() / "thumbs-v1"
    target = cache / (key + ".jpg")
    if target.is_file():
        return target
    with _thumb_locks[int(key[:4], 16) % len(_thumb_locks)]:
        if not target.is_file():
            with (_battery_slot if perf_guard.on_battery() else nullcontext()), _decode_slots:
                _render_thumb(path, width, cache, target)
            try:
                _trim_cache(cache, target)
            except OSError:
                pass
        return target


def _render_thumb(path, width, cache, target):
    cache.mkdir(parents=True, exist_ok=True)
    tmp = cache / (uuid.uuid4().hex + ".tmp")
    try:
        if formats.classify_media_kind(path) == "video":
            import cv2
            capture = cv2.VideoCapture(str(path))
            try:
                ok, frame = capture.read()
                if not ok:
                    raise FileNotFoundError
                image = Image.fromarray(cv2.cvtColor(frame, cv2.COLOR_BGR2RGB))
            finally:
                capture.release()
        else:
            with Image.open(path) as source:
                if source.format == "JPEG":
                    source.draft("RGB", (width, width))
                if source.width * source.height > 32_000_000:
                    raise ValueError("Thumbnail pixel limit exceeded")
                image = ImageOps.exif_transpose(source)
        with image:
            image.thumbnail((width, width))
            image.convert("RGB").save(tmp, "JPEG", quality=82)
        os.replace(tmp, target)
        return target
    except Exception as exc:
        raise FileNotFoundError from exc
    finally:
        tmp.unlink(missing_ok=True)


def byte_range(header, size):
    match = re.fullmatch(r"bytes=([0-9]*)-([0-9]*)", header.strip())
    if not match:
        raise ValueError
    left, right = match.groups()
    start = int(left) if left else max(0, size - int(right))
    end = min(size - 1, int(right)) if left and right else size - 1
    if start > end:
        raise ValueError
    return start, end


class WebFiles:
    def serve_web(self, route, query, media):
        try:
            if media:
                path = media_path(query["root"][0], query["file"][0])
                if route == "/library/thumb":
                    width = int(query.get("w", ["480"])[0])
                    if not 1 <= width <= 4096:
                        raise ValueError
                    path = thumbnail(path, width)
            else:
                base = Path(os.getenv("MOMENT_WEB_DIR") or Path(__file__).resolve().parents[2] / "apps/frontend").resolve()
                name = "index.html" if route == "/" else unquote(route[1:])
                if ":" in name or "\\" in name or ".." in Path(name).parts:
                    raise FileNotFoundError
                if route in ("/assets/logo.png", "/Moment-logo.png"):
                    base = base.parent
                    if base.name == "apps":
                        base = base.parent
                    name = "build/icon.png" if (base / "build/icon.png").is_file() else "assets/icon.png"
                path = (base / name).resolve()
                if not path.is_relative_to(base) or not path.is_file():
                    raise FileNotFoundError
            stream = path.open("rb")
        except (ValueError, KeyError, OSError, RuntimeError):
            return self._send_json(404, {"error": "not found"})

        with stream:
            size = os.fstat(stream.fileno()).st_size
            start, end = 0, size - 1
            header = self.headers.get("Range") if route == "/library/file" else None
            if header:
                try:
                    start, end = byte_range(header, size)
                except ValueError:
                    self.send_response(416)
                    self.send_header("Content-Range", f"bytes */{size}")
                    self.send_header("Content-Length", "0")
                    self.end_headers()
                    return
                stream.seek(start)
            remaining = end - start + 1
            self.send_response(206 if header else 200)
            if header:
                self.send_header("Content-Range", f"bytes {start}-{end}/{size}")
            if route == "/library/file":
                self.send_header("Accept-Ranges", "bytes")
                self.send_header("Content-Security-Policy", "sandbox; default-src 'none'")
            mime = mimetypes.guess_type(path.name)[0] or "application/octet-stream"
            self.send_header("Content-Type", mime)
            self.send_header("X-Content-Type-Options", "nosniff")
            self.send_header("Content-Length", str(remaining))
            self.send_header("Connection", "close")
            self.end_headers()
            while remaining:
                chunk = stream.read(min(remaining, 256 * 1024))
                if not chunk:
                    break
                self.wfile.write(chunk)
                remaining -= len(chunk)


def digest(path):
    result = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            result.update(block)
    return result.hexdigest()


def music_item(root, element):
    item = {key.lower(): element.findtext(key, "") for key in ("Id", "Name", "File")}
    if element.findtext("CategoryId"):
        item["category_id"] = element.findtext("CategoryId")
    return dict(item, path=str(root / item["file"]))


def _document_library_view(snapshot):
    from library_health import _fmt_size

    def pod(key, kind, label, color):
        return dict(id=key, kind=kind, label=label, color=color, count=0, preview_items=[])

    recent = pod("recent", "recent", "最近添加", "#0EA5E9")
    by_format = {k: pod(k, "format", v["zh"], v["color"]) for k, v in formats.CATEGORY_META.items()}
    custom = {c["id"]: pod(c["id"], "custom", c["name"], c["color"]) for c in snapshot.categories}
    docs = [item for item in snapshot.media if item["document"] and not item.get("trashed")]
    docs.sort(key=lambda item: item["added"], reverse=True)
    for item in docs:
        key = formats.classify_extension(item["file"] or item["name"])
        preview = None
        for group in (recent, by_format[key], custom.get(item["category_id"])):
            if group is None:
                continue
            group["count"] += 1
            if len(group["preview_items"]) >= 7:
                continue
            if preview is None:
                if id(item) not in snapshot.display:
                    snapshot.display[id(item)] = display_item(snapshot.root, item)
                row = snapshot.display[id(item)]
                size = row["size_bytes"]
                preview = dict(id=item["id"], name=item["name"] or item["file"], ext=row["ext"],
                               size=size, size_human=_fmt_size(size), doc_category=key,
                               color=by_format[key]["color"])
            group["preview_items"].append(preview)
    recent["count"] = len(recent["preview_items"])
    pods = [recent] if docs else []
    pods.extend(by_format.values())
    pods.extend(c for c in custom.values() if c["count"])
    return dict(ok=True, total=len(docs), pods=pods)


def document_request(route, data):
    if not isinstance(data, dict) or not isinstance(data.get("root"), str) or not data["root"].strip():
        raise ValueError("valid library root required")
    with _library_lock(data["root"]):
        return _document_request(route, data)


def _document_request(route, data):
    if not data.get("root"):
        raise ValueError("root required")
    if route == "/library/docs/library-view":
        snapshot = library_snapshot(data["root"])
        with snapshot.lock:
            if "docs-view" not in snapshot.results:
                snapshot.results["docs-view"] = _document_library_view(snapshot)
            return snapshot.results["docs-view"]
    if route == "/library/docs/summary":
        snapshot = library_snapshot(data["root"])
        with snapshot.lock:
            if "docs" not in snapshot.results:
                snapshot.results["docs"] = _document_summary(snapshot.media, snapshot.categories)
            return snapshot.results["docs"]
    store = CatalogStore(data["root"])
    if route == "/library/docs/assign":
        ids = data.get("media_ids")
        category = data.get("category_id")
        if not isinstance(ids, list) or not all(isinstance(i, str) and i for i in ids):
            raise ValueError("Invalid media_ids")
        if "category_id" not in data or not isinstance(category, (str, type(None))):
            raise ValueError("Invalid category_id")
        return dict(ok=True, updated=store.assign_documents(set(ids), category or ""))

    return _document_summary(store.list_media(), store.list_categories(), store)


def _document_summary(items, categories, store=None):
    docs = [item for item in items if item["document"]]
    counts = Counter()
    custom = Counter(item["category_id"] for item in docs)
    dirty = False
    for item in docs:
        key = formats.classify_extension(item["file"] or item["name"])
        counts[key] += 1
        if store and item["doc_category"] != key:
            item["doc_category"] = key
            dirty = True
    result = dict(ok=True, total=len(docs),
                  format_categories=[dict(id=k, label=v["zh"], color=v["color"], count=counts[k])
                                     for k, v in formats.CATEGORY_META.items()],
                  custom_categories=[dict(c, count=custom[c["id"]]) for c in categories])
    if store:
        if dirty:
            store.save_media(items)
        result["classified"] = len(docs)
    return result


UPLOAD_LIMIT = 100 * 1024 * 1024


def reserved_name(name):
    if hasattr(os.path, "isreserved"):
        return os.path.isreserved(name)
    return Path(name).is_reserved()


def stage_upload(raw, directory):
    if not isinstance(raw, dict):
        raise ValueError("Invalid file")
    name = raw.get("name")
    encoded = raw.get("data_base64") or raw.get("data_url")
    if not isinstance(name, str) or not isinstance(encoded, str):
        raise ValueError("Invalid file")
    name = name.replace("\\", "/").split("/")[-1].replace("..", "").strip(" .")
    if not name or re.search(r'[<>:"|?*\x00-\x1f]', name) or reserved_name(name):
        raise ValueError("Invalid filename")
    if encoded.startswith("data:"):
        header, sep, encoded = encoded.partition(",")
        if not sep or not header.lower().endswith(";base64"):
            raise ValueError("Invalid data URL")
    if len(encoded) > 4 * ((UPLOAD_LIMIT + 2) // 3):
        raise ValueError("File too large")
    content = base64.b64decode(encoded, validate=True)
    if len(content) > UPLOAD_LIMIT:
        raise ValueError("File too large")
    path = Path(directory) / name
    path.write_bytes(content)
    return path


def library_request(route, data):
    if not isinstance(data, dict) or not isinstance(data.get("root"), str) or not data["root"].strip():
        raise ValueError("valid library root required")
    with _library_lock(data["root"]):
        return _library_request(route, data)


def _library_request(route, data):
    if route == "/library/music/delete":
        root, track_id = data.get("root"), data.get("id")
        if not isinstance(root, str) or not root.strip() or not Path(root).is_dir():
            raise ValueError("valid library root required")
        if not isinstance(track_id, str) or not track_id.strip():
            raise ValueError("track id required")
        root = Path(root).resolve()
        store = CatalogStore(root)
        music = list(store._read_collection_xml("music", "music-library.xml"))
        collection = store._read_collection_xml("media", "library.xml")
        media = list(collection) if collection is not None else []
        audio = [el for el in media if Path(el.findtext("File", "")).suffix.lower() in formats.AUDIO_EXTS]
        candidates = music + audio
        track = next((el for el in candidates if el.findtext("Id") == track_id), None)
        if track is None:
            # Older clients may send the listed filename or absolute path.
            matches = [el for el in candidates if el.findtext("File")
                       and root / el.findtext("File") == root / track_id]
            if len(matches) != 1:
                return {"ok": False, "error": "track not found"}
            track = matches[0]
        track_id = track.findtext("Id", track_id)
        from trash_manager import TrashManager
        shared = any(el is not track and root / el.findtext("File", "") == root / track.findtext("File", "")
                     for el in music + media)
        result = TrashManager(root).move_to_trash(track_id, music=track in music, shared=shared)
        if not result["trashed"]:
            return {"ok": False, "error": "track not found"}
        return {"ok": True, "deleted": True, "trashed": True, "id": track_id,
                "trash_count": result["trash_count"]}
    if route == "/library/import-upload":
        if (not isinstance(data, dict) or not isinstance(data.get("root"), str)
                or not data["root"].strip() or not isinstance(data.get("files"), list)
                or data.get("channel", "all") not in ("all", "image", "video", "document", "favorite", "music")
                or not isinstance(data.get("category_id"), (str, type(None)))):
            raise ValueError("Invalid upload request")
        root = Path(data["root"]).resolve()
        root.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=root) as staging:
            return _import_collection(route, data, staging)
    return _import_collection(route, data)


def _import_collection(route, data, staging=None):
    rejected = []
    music = data.get("channel") == "music" if staging else route.startswith("/library/music/")
    listing = route.endswith("/list")
    paths = data["files"] if staging else data.get("paths", [] if listing else None)
    if not data.get("root") or not isinstance(paths, list):
        raise ValueError("root and paths required")
    root = Path(data["root"]).resolve()
    store = CatalogStore(root)
    kind, filename, tag = (("music", "music-library.xml", "ArrayOfMusicItem") if music
                           else ("media", "library.xml", "ArrayOfMemory"))
    collection = store._read_collection_xml(kind, filename)
    records = list(collection) if collection is not None else []
    if listing:
        return {"items": [music_item(root, el) for el in records]}
    hashes = set()
    if not music:
        for el in records:
            value = el.findtext("ContentHash")
            if not value:
                try:
                    value = digest(media_path(root, el.findtext("File")))
                except (OSError, ValueError):
                    continue
                node = el.find("ContentHash")
                if node is None:
                    node = ET.SubElement(el, "ContentHash")
                node.text = value
            hashes.add(value.lower())
    items = []
    skipped = failed = 0
    for index, raw in enumerate(paths):
        dest = None
        try:
            src = stage_upload(raw, staging) if staging else Path(raw)
            ext = src.suffix.lower()
            if ext not in (MUSIC if music else SUPPORTED):
                rejected.append(index)
                skipped += 1
                continue
            if not src.is_file():
                raise FileNotFoundError
            if not music:
                value = digest(src)
                if value in hashes:
                    rejected.append(index)
                    skipped += 1
                    continue
            uid = uuid.uuid4().hex
            dest = root / (("music-" if music else "") + uid + ext)
            if staging:
                os.replace(src, dest)
            else:
                shutil.copy2(src, dest)
        except (TypeError, ValueError, OSError):
            if dest:
                dest.unlink(missing_ok=True)
            rejected.append(index)
            failed += 1
            continue
        if music:
            el = ET.Element("MusicItem")
            for key, text in (("Id", uid), ("Name", src.stem), ("File", dest.name)):
                ET.SubElement(el, key).text = text
            if staging and data.get("category_id"):
                ET.SubElement(el, "CategoryId").text = data["category_id"]
            item = music_item(root, el)
        else:
            hashes.add(value)
            category = data.get("category_id") or ""
            media = formats.classify_media_kind(src)
            item = dict(id=uid, name=src.stem, file=dest.name, added=datetime.now().isoformat(),
                        video=media == "video", audio=media == "audio", document=media == "document",
                        doc_category=formats.classify_extension(dest.name) if media == "document" else "",
                        favorite=bool(staging and data.get("channel") == "favorite"),
                        category_id=category, tag_ids=[category] if category else [],
                        project_id=data.get("project_id") or "", content_hash=value)
            el = _memory_to_xml(item)
            item = display_item(root, item)
        records.append(el)
        items.append(item)
    if items:
        try:
            # XML publication is retried by CatalogStore after the SQLite commit.
            store._write_collection(kind, tag, records, filename)
        except Exception:
            for item in items:
                (root / item["file"]).unlink(missing_ok=True)
            raise
    if staging:
        if items:
            invalidate_library(root)
        return dict(ok=True, imported=len(items), skipped=rejected, items=items)
    if music:
        return dict(imported=len(items), items=items)
    return dict(imported=len(items), skipped=skipped, failed=failed, items=items)
