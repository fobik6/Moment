"""Unified local loopback microservice (127.0.0.1 + one-time bearer token).

Consolidates image processing, incremental feature/document search, AI forwarding,
and persistent background task queue management inside a single authenticated process.
"""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from datetime import datetime
import re
import multitrack_engine as timeline
import audio_multitrack_engine as audio_timeline
import json
import logging
from logging.handlers import RotatingFileHandler
import os
import platform_support as desktop
from pathlib import Path
import secrets
import sys
import threading
import time

import perf_guard

perf_guard.configure_quiet_env()

from urllib.parse import parse_qs, urlsplit
import ai_service
import web_api
import lyrics_engine
import cloud_hub
from ambiance_engine import get_ambiance
from settings_store import settings_request
import ai_worker
from catalog_store import CatalogStore
import doc_classifier
from doc_index import DocumentIndex, default_db_path as doc_path
from feature_store import default_db_path as feature_path
from contextlib import closing
import sqlite3
import media_ops
import media_studio
import photo
from task_queue import TaskQueue
from trash_manager import TrashManager


def _document_hits(store, root, query, db):
    if not query:
        return []
    try:
        if not Path(db or doc_path()).is_file():
            return []
        files = []
        for item in store.list_media():
            if item["document"]:
                try:
                    path = web_api.library_file(root, item["file"])
                except (ValueError, OSError, RuntimeError):
                    continue
                files.append(dict(item, path=str(path)))
        with closing(DocumentIndex(db)) as index:
            return [dict(files[i], score=score, snippet=snippet)
                    for i, score, snippet in index.search(query, files, limit=6)]
    except Exception:
        return []


def _spotlight(data, db):
    root = data["root"]
    store = CatalogStore(root)
    query = (data.get("query") or "").strip()
    needle = query.casefold()
    try:
        limit = max(1, min(30, int(data.get("limit", 12))))
    except (TypeError, ValueError, OverflowError):
        limit = 12
    music = web_api.library_request("/library/music/list", {"root": root})["items"]
    tags = store.list_categories()
    if query:
        music = [m for m in music if any(needle in (m.get(k) or "").casefold()
                                         for k in ("title", "name", "file"))]
        tags = [t for t in tags if needle in t["name"].casefold()]
    else:
        music.reverse()
        tags.reverse()
    items = store.query_media(query=query)[:limit if query else min(limit, 6)]
    return dict(media=[web_api.display_item(root, item) for item in items],
                music=music[:limit if query else min(limit, 4)],
                tags=tags[:limit if query else min(limit, 8)],
                doc_hits=_document_hits(store, root, query, db))


def _photo_info(path, result):
    try:
        from PIL import Image
        with Image.open(path) as image:
            result["width"], result["height"] = image.size
            exif = image.getexif()
            fields = dict(exif)
            if 34665 in exif:
                fields.update(exif.get_ifd(34665))
            for key, tag in (("camera", 272), ("lens", 42036), ("iso", 34855),
                             ("aperture", 33437), ("shutter", 33434),
                             ("focal_length", 37386), ("taken_at", 36867)):
                value = fields.get(tag)
                if value is None:
                    continue
                if isinstance(value, bytes):
                    value = value.decode("utf-8", "replace")
                clean = str(value).replace("\x00", "").strip()
                if clean:
                    result["exif"][key] = clean
    except Exception:
        pass


def _inspect(data):
    root = data["root"]
    store = CatalogStore(root)
    if data.get("media_id"):
        item = store.get_media(data["media_id"])
        if not item:
            raise FileNotFoundError
        path = web_api.library_file(root, item["file"])
    else:
        path = web_api.library_file(root, data.get("path"))
        relative = path.relative_to(Path(root).resolve())
        item = next((m for m in store.list_media() if Path(m["file"]) == relative), None)
        if not item:
            kind = doc_classifier.classify_media_kind(path)
            item = dict(id="", name=path.stem, file=str(relative), added="")
            item[kind] = True
    result = web_api.display_item(root, item)
    result.update(full_path=str(path), modified=datetime.fromtimestamp(path.stat().st_mtime).isoformat(),
                  width=0, height=0, exif={},
                  palette=[c for c in item.get("palette", []) if re.fullmatch(r"#[0-9a-fA-F]{6}", c)])
    if result["kind"] == "photo":
        _photo_info(path, result)
    return result


def _setup_logger():
    logger = logging.getLogger("moment.backend")
    if logger.handlers:
        return logger
    logger.setLevel(logging.INFO)
    try:
        log_dir = desktop.data_dir()
        log_dir.mkdir(parents=True, exist_ok=True)
        handler = RotatingFileHandler(log_dir / "backend.log", maxBytes=1024 * 1024, backupCount=2, encoding="utf-8")
        handler.setFormatter(logging.Formatter("%(asctime)s %(levelname)s %(message)s"))
        logger.addHandler(handler)
    except Exception:
        logger.addHandler(logging.NullHandler())
    return logger


class PayloadSizeError(ValueError):
    pass


class _BoundedServer(ThreadingHTTPServer):
    def __init__(self, *args, **kwargs):
        self.slots = threading.BoundedSemaphore(16)
        super().__init__(*args, **kwargs)

    def process_request(self, request, client_address):
        if not self.slots.acquire(blocking=False):
            self.shutdown_request(request)
            return
        try:
            request.settimeout(15)
            super().process_request(request, client_address)
        except BaseException:
            self.slots.release()
            raise

    def process_request_thread(self, request, client_address):
        try:
            super().process_request_thread(request, client_address)
        finally:
            self.slots.release()


class MomentLocalServer:
    def __init__(self, host="127.0.0.1", port=0, token=None, task_db=None, feature_db=None, doc_db=None):
        self.token = token or secrets.token_urlsafe(32)
        self.started_at = time.time()
        self.last_activity = time.time()
        self.logger = _setup_logger()
        cloud_hub.startup()
        self.queue = TaskQueue(db_path=task_db, feature_db=feature_db, doc_db=doc_db)
        self.feature_db = feature_db
        self.doc_db = doc_db
        self._shutdown_event = threading.Event()
        self._counts = (0, 0)
        self._refresh_at = 0
        self._counts_lock = threading.Lock()
        parent = self

        class Handler(web_api.WebFiles, BaseHTTPRequestHandler):
            protocol_version = "HTTP/1.1"

            def log_message(self, format, *args):
                # Keep stdout clean for startup handshake JSON
                pass

            def _check_auth(self, token=None):
                provided = self.headers.get("X-Moment-Token") or ""
                if not any(secrets.compare_digest(candidate.encode(), parent.token.encode())
                           for candidate in (provided, token) if candidate):
                    self._send_json(401, {"error": "unauthorized"})
                    return False
                parent.last_activity = time.time()
                return True

            def _read_body(self, limit=64 * 1024 * 1024):
                length = int(self.headers.get("Content-Length") or "0")
                if length < 0 or length > limit:
                    raise PayloadSizeError("payload size out of bounds")
                return self.rfile.read(length) if length > 0 else b""

            def _send_bytes(self, code, data, content_type="application/octet-stream"):
                self.send_response(code)
                self.send_header("Content-Type", content_type)
                self.send_header("Content-Length", str(len(data)))
                self.send_header("Connection", "close")
                self.end_headers()
                if data:
                    self.wfile.write(data)

            def _send_json(self, code, obj):
                raw = json.dumps(obj, ensure_ascii=False).encode("utf-8")
                self._send_bytes(code, raw, "application/json; charset=utf-8")

            def do_GET(self):
                t0 = time.monotonic()
                url = urlsplit(self.path)
                route, query = url.path, parse_qs(url.query)
                media = route in ("/library/file", "/library/thumb")
                if route in ("/", "/favicon.ico", "/Moment-logo.png") or route.startswith(("/assets/", "/styles/", "/js/")):
                    return self.serve_web(route, query, False)
                if not self._check_auth(query.get("token", [None])[0] if media else None):
                    parent.logger.warning("GET %s -> 401", route)
                    return
                try:
                    if route in ("/cloud/oauth/config", "/cloud/providers"):
                        action = "oauth/config/read" if route.endswith("/config") else "providers"
                        try:
                            result = cloud_hub.request(action, {k: v[0] for k, v in query.items()})
                        except (ValueError, TypeError, OSError, RuntimeError) as exc:
                            return self._send_json(400, {"ok": False, "error": str(exc)})
                        return self._send_json(200, result)
                    if route in ("/settings", "/ai/status"):
                        root = query.get("root", [None])[0] or web_api.get_library_root()["root"]
                        result = settings_request("/settings/get", {"root": root})
                        if route == "/ai/status":
                            result = ai_service.probe(root, result["settings"]["ai"], "status")
                        return self._send_json(200, result)
                    if media:
                        return self.serve_web(route, query, True)
                    if route == "/health":
                        tasks, active_tasks = parent.queue.counts()
                        f_count, d_count = parent.index_counts()
                        self._send_json(200, {
                            "status": "ok",
                            "pid": os.getpid(),
                            "uptime": round(time.time() - parent.started_at, 2),
                            "active_tasks": active_tasks,
                            "tasks": tasks,
                            "feature_cache_count": f_count,
                            "doc_fts_count": d_count,
                        })
                    elif route == "/system/ambiance":
                        try:
                            result = get_ambiance(query.get("date", [None])[0],
                                                  query.get("region", [None])[0])
                        except ValueError as exc:
                            return self._send_json(400, {"ok": False, "error": str(exc)})
                        self._send_json(200, result)
                    elif route == "/system/perf":
                        _, active = parent.queue.counts()
                        self._send_json(200, dict(perf_guard.process_stats(),
                                                  active_tasks=active, busy=active > 0))
                    elif route == "/library/root/get":
                        self._send_json(200, web_api.get_library_root())
                    elif route == "/library/formats":
                        self._send_json(200, doc_classifier.supported_formats())
                    elif route == "/tasks":
                        self._send_json(200, {"tasks": parent.queue.list_tasks(30)})
                    elif route.startswith("/tasks/"):
                        task_id = route[len("/tasks/"):].strip("/")
                        task = parent.queue.get(task_id)
                        if task is None:
                            self._send_json(404, {"error": "task not found"})
                        else:
                            self._send_json(200, task)
                    else:
                        self._send_json(404, {"error": "not found"})
                except Exception as exc:
                    parent.logger.error("GET %s failed: %s (%.1fms)", route, type(exc).__name__, (time.monotonic() - t0) * 1000)
                    self._send_json(500, {"error": str(exc)})

            def do_POST(self):
                route = urlsplit(self.path).path
                if not self._check_auth():
                    return
                try:
                    if route == "/system/trim-memory":
                        import gc
                        self._read_body()
                        self._send_json(200, {"ok": True, "collected": gc.collect()})
                        return
                    if route == "/shutdown":
                        self._send_json(200, {"ok": True})
                        parent.request_shutdown()
                        return
                    if route == "/photo/enhance":
                        out = photo.enhance_bytes(self._read_body(), upscale=False)
                        self._send_bytes(200, out, "image/png")
                        return
                    if route == "/photo/upscale":
                        out = photo.enhance_bytes(self._read_body(), upscale=True)
                        self._send_bytes(200, out, "image/png")
                        return

                    body = (self._read_body(144 * 1024 * 1024) if route == "/library/import-upload"
                            else self._read_body())
                    data = json.loads(body.decode("utf-8-sig")) if body else {}
                    # Accept desktop shortcuts alongside the original WebView API.
                    if route in ("/ai/search", "/ai/duplicates", "/ai/faces", "/ai/health"):
                        data = dict(data, task="media", mode=route.split("/")[-1])
                        data.setdefault("files", [])
                        if route == "/ai/health":
                            data.setdefault("repair", False)
                        route = "/ai/run"
                    elif route == "/ai/index":
                        route, data = "/tasks/enqueue", {"kind": "index_all", "payload": data.get("payload", data)}
                    elif route in ("/library/favorite", "/library/rename"):
                        route = route.replace("/library/", "/library/media/")
                    elif route.startswith("/multitrack/"):
                        route = "/studio" + route
                    elif route.startswith("/audio/"):
                        route = "/media" + route
                    elif route in ("/lyrics/get", "/lyrics/read", "/lyrics/save"):
                        route = "/library/music/lyrics" + ("/save" if route.endswith("/save") else "")


                    if route in ("/settings", "/ai/test"):
                        root = data.get("root") or web_api.get_library_root()["root"]
                        if route == "/settings":
                            data = dict(root=root, settings=data.get("settings", data))
                            route = "/settings/update"
                        else:
                            result = settings_request("/settings/get", {"root": root})
                            return self._send_json(200, ai_service.probe(root, result["settings"]["ai"], "test"))
                    if route == "/desktop/open" and os.getenv("MOMENT_ELECTRON"):
                        desktop.open_target(data["path"], data.get("reveal") is True)
                        return self._send_json(200, {"ok": True})
                    if route.startswith("/cloud/"):
                        try:
                            result = cloud_hub.request(route[7:], data)
                        except (ValueError, TypeError, OSError, RuntimeError) as exc:
                            return self._send_json(400, {"ok": False, "error": str(exc)})
                        return self._send_json(200, result)
                    if route.startswith("/studio/audio-multitrack/"):
                        try:
                            if not isinstance(data, dict):
                                raise ValueError("Expected JSON object")
                            root = data.get("root")
                            action = route.removeprefix("/studio/audio-multitrack/")
                            if action == "list":
                                result = dict(ok=True, projects=audio_timeline.list_audio_projects(root))
                            elif action == "save":
                                result = audio_timeline.save_audio_project(root, data.get("project"))
                            elif action == "render":
                                result = audio_timeline.render_audio_project(
                                    root, data.get("project"), data.get("format", "wav"))
                            else:
                                return self._send_json(404, {"error": "not found"})
                        except (ValueError, TypeError, OverflowError, OSError) as exc:
                            return self._send_json(400, {"ok": False, "error": str(exc)})
                        return self._send_json(200, result)
                    if route.startswith("/studio/multitrack/"):
                        try:
                            if not isinstance(data, dict):
                                raise ValueError("Expected JSON object")
                            root = data.get("root")
                            action = route.split("/")[-1]
                            if action == "probe":
                                result = timeline.probe_media(timeline.source(root, data.get("path")))
                            elif action == "list":
                                result = dict(ok=True, projects=timeline.list_projects(root))
                            elif action == "save":
                                result = timeline.save_project(root, data.get("project"))
                            elif action == "render":
                                result = timeline.render_timeline(root, data.get("project"))
                            else:
                                return self._send_json(404, {"error": "not found"})
                        except (ValueError, TypeError, OverflowError, OSError) as exc:
                            return self._send_json(400, {"ok": False, "error": str(exc)})
                        return self._send_json(200, result)
                    if route == "/library/root/get":
                        self._send_json(200, web_api.get_library_root())
                    elif route == "/library/root/set":
                        try:
                            result = web_api.set_library_root(data)
                        except ValueError as exc:
                            self._send_json(400, {"error": str(exc)})
                            return
                        self._send_json(200, result)
                    elif route in ("/settings/get", "/settings/update", "/settings/reset"):
                        try:
                            result = settings_request(route, data)
                        except ValueError:
                            self._send_json(400, {"error": "Invalid library directory"})
                            return
                        self._send_json(200, result)
                    elif route in ("/library/music/lyrics", "/library/music/lyrics/save"):
                        try:
                            args = data.get("root"), data.get("id")
                            if route.endswith("/save"):
                                result = lyrics_engine.save_lyrics(*args, data.get("raw_lrc"))
                            else:
                                result = lyrics_engine.get_or_generate_lyrics(*args, data.get("regenerate") is True)
                        except (ValueError, OSError) as exc:
                            return self._send_json(400, {"error": str(exc)})
                        self._send_json(200, result)
                    elif route in ("/library/import-upload", "/library/import", "/library/music/list",
                                   "/library/music/import", "/library/music/delete"):
                        try:
                            result = web_api.library_request(route, data)
                        except ValueError as exc:
                            return self._send_json(400, {"error": str(exc)})
                        if route == "/library/music/delete" and not result["ok"]:
                            return self._send_json(404, result)
                        self._send_json(200, result)
                    elif route == "/media/audio/probe":
                        self._send_json(200, media_studio.probe_audio(data["path"]))
                    elif route == "/media/audio/waveform":
                        self._send_json(200, media_studio.audio_waveform(
                            data["path"], buckets=int(data.get("buckets", 96))))
                    elif route == "/media/audio/synthesize":
                        self._send_json(200, media_studio.synthesize_audio(**data))
                    elif route == "/media/video/probe":
                        self._send_json(200, media_studio.probe_video(data["path"]))
                    elif route == "/media/video/edit":
                        self._send_json(200, media_studio.edit_video(**data))
                    elif route == "/photo/palette":
                        cols = photo.indexed_colors(Path(data["path"]), persistent=True)
                        self._send_json(200, {"colors": cols})
                    elif route == "/photo/decode":
                        raw = photo.decode_bytes(data["path"])
                        self._send_bytes(200, raw, "application/octet-stream")
                    elif route == "/ai/run":
                        task = data.get("task")
                        if task == "media":
                            res = media_ops.run(data, ai_worker.send, ai_worker.ask)
                            self._send_json(200, res)
                        elif task == "sort":
                            res = ai_worker.classify(data)
                            self._send_json(200, res)
                        elif task == "test":
                            code = ai_worker.send(data)
                            self._send_bytes(200, str(code).encode("ascii"), "text/plain")
                        else:
                            self._send_json(400, {"error": "unsupported task"})
                    elif route == "/library/docs/classify":
                        self._send_json(200, doc_classifier.classify_batch(data.get("items") or []))
                    elif route == "/library/doc/preview":
                        try:
                            path = web_api.library_file(data.get("root"), data.get("path"))
                            result = web_api.document_preview(path)
                        except (TypeError, ValueError, OSError, RuntimeError):
                            return self._send_json(404, {"error": "not found"})
                        self._send_json(200, result)
                    elif route == "/library/summary":
                        root = data["root"]
                        snapshot = web_api.library_snapshot(root)
                        with snapshot.lock:
                            if "summary" not in snapshot.results:
                                info = snapshot.store.summary(snapshot)
                                info.update(all=info["total"], image=info["photos"], images=info["photos"],
                                            video=info["videos"], audio=info["audios"],
                                            document=info["documents"], favorite=info["favorites"])
                                info["music"] = snapshot.store.music_count()
                                snapshot.results["summary"] = info
                            info = snapshot.results["summary"].copy()
                        # Files can disappear or expire during the catalog snapshot lifetime.
                        info["trash"] = len(TrashManager(root).list_trash(purge_expired=False, hide_expired=True))
                        self._send_json(200, info)
                    elif route == "/library/spotlight":
                        self._send_json(200, _spotlight(data, parent.doc_db))
                    elif route == "/library/inspect":
                        try:
                            result = _inspect(data)
                        except (TypeError, ValueError, OSError, RuntimeError, KeyError):
                            return self._send_json(404, {"error": "not found"})
                        self._send_json(200, result)
                    elif route in ("/library/docs/summary", "/library/docs/library-view", "/library/docs/assign", "/library/docs/auto-classify"):
                        try:
                            result = web_api.document_request(route, data)
                        except ValueError as exc:
                            return self._send_json(400, {"error": str(exc)})
                        self._send_json(200, result)
                    elif route in ("/library/query", "/library/list", "/library/items"):
                        view = data.get("view")
                        if view == "music":
                            music = web_api.library_request("/library/music/list", data)["items"]
                            category = data.get("category_id")
                            needle = (data.get("query") or "").strip().casefold()
                            res = [item for item in music
                                   if (category is None or item.get("category_id", "") == category)
                                   and needle in item["name"].casefold()]
                            return self._send_json(200, {"items": res, "total": len(res)})
                        if "limit" in data or "offset" in data:
                            limit, offset = data.get("limit", 60), data.get("offset", 0)
                            if type(limit) is not int or type(offset) is not int or not 1 <= limit <= 200 or offset < 0:
                                raise ValueError("Invalid page range")
                            rows, total = CatalogStore(data["root"]).page(data, limit, offset)
                            items = [web_api.display_item(data["root"], row) for row in rows]
                            return self._send_json(200, {"items": items, "total": total})
                        snapshot = web_api.library_snapshot(data["root"])
                        with snapshot.lock:
                            res = snapshot.store.query_media(snapshot=snapshot,
                                kind=data.get("kind") or view,
                                tag_id=data.get("tag_id"),
                                project_id=data.get("project_id"),
                                favorite=view == "favorite" or data.get("favorite"),
                                category_id=data.get("category_id"),
                                doc_category=data.get("doc_category"),
                                query=data.get("query"),
                                sort=data.get("sort", "newest"),
                            )
                            total = len(res)
                            for item in res:
                                if id(item) not in snapshot.display:
                                    snapshot.display[id(item)] = web_api.display_item(data["root"], item)
                            res = [snapshot.display[id(item)] for item in res]
                        self._send_json(200, {"items": res, "total": total})
                    elif route == "/library/media/rename":
                        self._send_json(200, CatalogStore(data["root"]).rename_media(data["id"], data["name"]))
                    elif route == "/library/media/favorite":
                        self._send_json(200, CatalogStore(data["root"]).toggle_favorite(data["id"], data.get("value")))
                    elif route == "/library/tags/list":
                        snapshot = web_api.library_snapshot(data["root"])
                        with snapshot.lock:
                            categories = snapshot.categories
                        self._send_json(200, {"categories": categories})
                    elif route == "/library/tags/create":
                        self._send_json(200, CatalogStore(data["root"]).create_category(data["name"], data.get("color")))
                    elif route == "/library/tags/rename":
                        self._send_json(200, CatalogStore(data["root"]).rename_category(data["id"], data["name"], data.get("color")))
                    elif route == "/library/tags/delete":
                        self._send_json(200, CatalogStore(data["root"]).delete_category(data["id"]))
                    elif route == "/library/tags/toggle":
                        self._send_json(200, CatalogStore(data["root"]).toggle_tag(data["media_id"], data["category_id"]))
                    elif route == "/library/projects/list":
                        self._send_json(200, CatalogStore(data["root"]).list_projects())
                    elif route == "/library/projects/move":
                        self._send_json(200, CatalogStore(data["root"]).move_to_project(data["media_ids"], data.get("project_id", "")))
                    elif route == "/library/trash/list":
                        manager = TrashManager(data["root"])
                        entries = manager.list_trash(purge_expired=bool(data.get("purge_expired", True)),
                                                     hide_expired=True)
                        items = []
                        for entry in entries:
                            item = web_api.display_item(manager.bin_dir, entry["item"])
                            if entry["music"]:
                                item["kind"] = "audio"
                            elif item["kind"] == "photo":
                                item["kind"] = web_api.formats.classify_media_kind(Path(item["file"])) or "photo"
                            item.update(trashed=True, deleted_at=entry["deleted_at"], size=item["size_bytes"],
                                        title=item["name"] or item["file"], music=entry["music"],
                                        days_left=entry["days_left"])
                            items.append(item)
                        self._send_json(200, {"entries": entries, "items": items, "total": len(items)})
                    elif route == "/library/trash/remove":
                        self._send_json(200, TrashManager(data["root"]).move_to_trash(data["media_ids"]))
                    elif route == "/library/trash/restore":
                        self._send_json(200, TrashManager(data["root"]).restore(data["media_ids"]))
                    elif route == "/library/trash/delete":
                        self._send_json(200, TrashManager(data["root"]).purge(data.get("media_ids") or []))
                    elif route == "/library/trash/purge":
                        self._send_json(200, TrashManager(data["root"]).purge(data.get("media_ids")))
                    elif route == "/tasks/enqueue":
                        payload = data.get("payload") or {}
                        if data["kind"] == "index_all" and not payload.get("files") and payload.get("root"):
                            base = Path(payload["root"]).resolve()
                            files = []
                            for item in CatalogStore(base).list_media():
                                if item["video"] or item["audio"]:
                                    continue
                                path = (base / item["file"]).resolve()
                                if not path.is_relative_to(base):
                                    continue
                                files.append(dict(path=str(path), name=item["name"],
                                                  kind="document" if item["document"] else "photo"))
                            payload["files"] = files
                        task = parent.queue.enqueue(data["kind"], payload)
                        self._send_json(200, task)
                    elif route.startswith("/tasks/") and route.endswith("/retry"):
                        task = parent.queue.retry_index(route.split("/")[2])
                        self._send_json(200, task)
                    elif route.startswith("/tasks/") and route.endswith("/pause"):
                        tid = route[len("/tasks/"):-len("/pause")].strip("/")
                        self._send_json(200, parent.queue.pause(tid) or {"error": "not found"})
                    elif route.startswith("/tasks/") and route.endswith("/resume"):
                        tid = route[len("/tasks/"):-len("/resume")].strip("/")
                        self._send_json(200, parent.queue.resume(tid) or {"error": "not found"})
                    elif route.startswith("/tasks/") and route.endswith("/cancel"):
                        tid = route[len("/tasks/"):-len("/cancel")].strip("/")
                        self._send_json(200, parent.queue.cancel(tid) or {"error": "not found"})
                    else:
                        self._send_json(404, {"error": "not found"})
                except PayloadSizeError:
                    self.close_connection = True
                    self._send_json(413, {"error": "payload size out of bounds"})
                except (json.JSONDecodeError, UnicodeDecodeError):
                    self._send_json(400, {"error": "Invalid JSON"})
                except SystemExit as exc:
                    code = exc.code if isinstance(exc.code, int) and 300 <= exc.code <= 599 else 502
                    parent.logger.warning("POST %s -> HTTP %d", route, code)
                    self._send_json(code, {"error": f"HTTP {code}"})
                except Exception as exc:
                    parent.logger.error("POST %s failed: %s", route, type(exc).__name__)
                    self._send_json(500, {"error": str(exc)})

        self.httpd = _BoundedServer((host, port), Handler)
        self.httpd.daemon_threads = True
        self.port = self.httpd.server_address[1]

    def index_counts(self):
        if time.monotonic() >= self._refresh_at and self._counts_lock.acquire(False):
            try:
                def count(path, table, previous):
                    try:
                        if not path.is_file():
                            return 0
                        uri = path.resolve().as_uri() + "?mode=ro"
                        with closing(sqlite3.connect(uri, uri=True, timeout=0)) as db:
                            return db.execute(f"SELECT COUNT(*) FROM {table}").fetchone()[0]
                    except (sqlite3.Error, OSError):
                        return previous

                self._counts = (
                    count(Path(self.feature_db or feature_path()), "media_features", self._counts[0]),
                    count(Path(self.doc_db or doc_path()), "doc_meta", self._counts[1]),
                )
                self._refresh_at = time.monotonic() + 30
            finally:
                self._counts_lock.release()
        return self._counts

    def request_shutdown(self):
        self._shutdown_event.set()
        threading.Thread(target=self.httpd.shutdown, daemon=True).start()

    def serve_forever(self, idle_timeout=600):
        """Run server until /shutdown or idle_timeout seconds of inactivity."""
        if idle_timeout and idle_timeout > 0:
            def watchdog():
                while not self._shutdown_event.wait(timeout=15):
                    if time.time() - self.last_activity >= idle_timeout:
                        self.request_shutdown()
                        break
            threading.Thread(target=watchdog, daemon=True).start()
        try:
            self.httpd.serve_forever(poll_interval=1.0)
        finally:
            self.queue.shutdown()
            photo.close_palette_db()
            self.httpd.server_close()


def main():
    if sys.platform == "win32":
        try:
            import ctypes
            kernel = ctypes.windll.kernel32
            kernel.GetCurrentProcess.restype = ctypes.c_void_p
            if not kernel.SetPriorityClass(ctypes.c_void_p(kernel.GetCurrentProcess()), 0x4000):  # BELOW_NORMAL_PRIORITY_CLASS
                raise ctypes.WinError()
        except Exception:
            logging.warning("Could not lower server priority", exc_info=True)
    os.environ["OPENCV_FOR_THREADS_NUM"] = "2"
    idle = int(os.environ.get("MOMENT_SERVER_IDLE", "600"))
    token = os.environ.pop("MOMENT_ELECTRON_TOKEN", None) if os.getenv("MOMENT_ELECTRON") else None
    srv = MomentLocalServer(token=token)
    # Emit single-line handshake JSON on stdout for parent C# process
    ready = {"port": srv.port, "token": srv.token, "pid": os.getpid()}
    if os.getenv("MOMENT_ELECTRON"):
        import web_api
        ready.update(web_api.get_library_root())
        Path(ready["root"]).mkdir(parents=True, exist_ok=True)
    sys.stdout.write(json.dumps(ready) + "\n")
    sys.stdout.flush()
    srv.serve_forever(idle_timeout=idle)


if __name__ == "__main__":
    import sys
    if sys.argv[1:] == ["--ai"]:
        ai_service.cli()
    else:
        main()
