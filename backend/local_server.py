"""Unified local loopback microservice (127.0.0.1 + one-time bearer token).

Consolidates image processing, incremental feature/document search, AI forwarding,
and persistent background task queue management inside a single authenticated process.
"""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import logging
from logging.handlers import RotatingFileHandler
import os
from pathlib import Path
import secrets
import sys
import threading
import time

import ai_worker
from catalog_store import CatalogStore
import doc_classifier
from doc_index import DocumentIndex
from feature_store import FeatureStore
import media_ops
import photo
from task_queue import TaskQueue
from trash_manager import TrashManager


def _setup_logger():
    logger = logging.getLogger("moment.backend")
    if logger.handlers:
        return logger
    logger.setLevel(logging.INFO)
    try:
        log_dir = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "Moment"
        log_dir.mkdir(parents=True, exist_ok=True)
        handler = RotatingFileHandler(log_dir / "backend.log", maxBytes=1024 * 1024, backupCount=2, encoding="utf-8")
        handler.setFormatter(logging.Formatter("%(asctime)s %(levelname)s %(message)s"))
        logger.addHandler(handler)
    except Exception:
        logger.addHandler(logging.NullHandler())
    return logger


class MomentLocalServer:
    def __init__(self, host="127.0.0.1", port=0, token=None, task_db=None, feature_db=None, doc_db=None):
        self.token = token or secrets.token_urlsafe(32)
        self.started_at = time.time()
        self.last_activity = time.time()
        self.logger = _setup_logger()
        self.queue = TaskQueue(db_path=task_db, feature_db=feature_db, doc_db=doc_db)
        self.feature_db = feature_db
        self.doc_db = doc_db
        self._shutdown_event = threading.Event()
        parent = self

        class Handler(BaseHTTPRequestHandler):
            protocol_version = "HTTP/1.1"

            def log_message(self, format, *args):
                # Keep stdout clean for startup handshake JSON
                pass

            def _check_auth(self):
                provided = self.headers.get("X-Moment-Token") or ""
                if not secrets.compare_digest(provided, parent.token):
                    self._send_json(401, {"error": "unauthorized"})
                    return False
                parent.last_activity = time.time()
                return True

            def _read_body(self, limit=64 * 1024 * 1024):
                length = int(self.headers.get("Content-Length") or "0")
                if length < 0 or length > limit:
                    raise ValueError("payload size out of bounds")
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
                if not self._check_auth():
                    parent.logger.warning("GET %s -> 401", self.path.split("?")[0])
                    return
                try:
                    if self.path == "/health":
                        all_tasks = parent.queue.list_tasks(50)
                        active_tasks = sum(1 for t in all_tasks if t["status"] in ("pending", "running"))
                        f_count = d_count = 0
                        try:
                            with FeatureStore(parent.feature_db) as fs:
                                f_count = fs.conn.execute("SELECT COUNT(*) FROM media_features").fetchone()[0]
                        except Exception:
                            pass
                        try:
                            with DocumentIndex(parent.doc_db) as di:
                                d_count = di.conn.execute("SELECT COUNT(*) FROM doc_meta").fetchone()[0]
                        except Exception:
                            pass
                        self._send_json(200, {
                            "status": "ok",
                            "pid": os.getpid(),
                            "uptime": round(time.time() - parent.started_at, 2),
                            "active_tasks": active_tasks,
                            "tasks": len(all_tasks),
                            "feature_cache_count": f_count,
                            "doc_fts_count": d_count,
                        })
                    elif self.path == "/library/formats":
                        self._send_json(200, doc_classifier.supported_formats())
                    elif self.path == "/tasks":
                        self._send_json(200, {"tasks": parent.queue.list_tasks(30)})
                    elif self.path.startswith("/tasks/"):
                        task_id = self.path[len("/tasks/"):].strip("/")
                        task = parent.queue.get(task_id)
                        if task is None:
                            self._send_json(404, {"error": "task not found"})
                        else:
                            self._send_json(200, task)
                    else:
                        self._send_json(404, {"error": "not found"})
                except Exception as exc:
                    parent.logger.error("GET %s failed: %s (%.1fms)", self.path.split("?")[0], type(exc).__name__, (time.monotonic() - t0) * 1000)
                    self._send_json(500, {"error": str(exc)})

            def do_POST(self):
                if not self._check_auth():
                    return
                try:
                    if self.path == "/shutdown":
                        self._send_json(200, {"ok": True})
                        parent.request_shutdown()
                        return
                    if self.path == "/photo/enhance":
                        out = photo.enhance_bytes(self._read_body(), upscale=False)
                        self._send_bytes(200, out, "image/png")
                        return
                    if self.path == "/photo/upscale":
                        out = photo.enhance_bytes(self._read_body(), upscale=True)
                        self._send_bytes(200, out, "image/png")
                        return

                    body = self._read_body()
                    data = json.loads(body.decode("utf-8-sig")) if body else {}

                    if self.path == "/photo/palette":
                        cols = photo.indexed_colors(Path(data["path"]), persistent=True)
                        self._send_json(200, {"colors": cols})
                    elif self.path == "/photo/decode":
                        raw = photo.decode_bytes(data["path"])
                        self._send_bytes(200, raw, "application/octet-stream")
                    elif self.path == "/ai/run":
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
                    elif self.path == "/library/docs/classify":
                        self._send_json(200, doc_classifier.classify_batch(data.get("items") or []))
                    elif self.path == "/library/summary":
                        root = data["root"]
                        info = CatalogStore(root).summary()
                        info["trash"] = len(TrashManager(root).list_trash(purge_expired=False))
                        self._send_json(200, info)
                    elif self.path == "/library/query":
                        res = CatalogStore(data["root"]).query_media(
                            kind=data.get("kind"),
                            tag_id=data.get("tag_id"),
                            project_id=data.get("project_id"),
                            favorite=data.get("favorite"),
                            doc_category=data.get("doc_category"),
                            query=data.get("query"),
                            sort=data.get("sort", "newest"),
                        )
                        self._send_json(200, {"items": res, "total": len(res)})
                    elif self.path == "/library/media/rename":
                        self._send_json(200, CatalogStore(data["root"]).rename_media(data["id"], data["name"]))
                    elif self.path == "/library/media/favorite":
                        self._send_json(200, CatalogStore(data["root"]).toggle_favorite(data["id"], data.get("value")))
                    elif self.path == "/library/tags/list":
                        self._send_json(200, {"categories": CatalogStore(data["root"]).list_categories()})
                    elif self.path == "/library/tags/create":
                        self._send_json(200, CatalogStore(data["root"]).create_category(data["name"], data.get("color")))
                    elif self.path == "/library/tags/rename":
                        self._send_json(200, CatalogStore(data["root"]).rename_category(data["id"], data["name"], data.get("color")))
                    elif self.path == "/library/tags/delete":
                        self._send_json(200, CatalogStore(data["root"]).delete_category(data["id"]))
                    elif self.path == "/library/tags/toggle":
                        self._send_json(200, CatalogStore(data["root"]).toggle_tag(data["media_id"], data["category_id"]))
                    elif self.path == "/library/projects/list":
                        self._send_json(200, CatalogStore(data["root"]).list_projects())
                    elif self.path == "/library/projects/move":
                        self._send_json(200, CatalogStore(data["root"]).move_to_project(data["media_ids"], data.get("project_id", "")))
                    elif self.path == "/library/trash/list":
                        entries = TrashManager(data["root"]).list_trash(purge_expired=bool(data.get("purge_expired", True)))
                        self._send_json(200, {"entries": entries, "total": len(entries)})
                    elif self.path == "/library/trash/remove":
                        self._send_json(200, TrashManager(data["root"]).move_to_trash(data["media_ids"]))
                    elif self.path == "/library/trash/restore":
                        self._send_json(200, TrashManager(data["root"]).restore(data["media_ids"]))
                    elif self.path == "/library/trash/purge":
                        self._send_json(200, TrashManager(data["root"]).purge(data.get("media_ids")))
                    elif self.path == "/tasks/enqueue":
                        task = parent.queue.enqueue(data["kind"], data.get("payload") or {})
                        self._send_json(200, task)
                    elif self.path.startswith("/tasks/") and self.path.endswith("/pause"):
                        tid = self.path[len("/tasks/"):-len("/pause")].strip("/")
                        self._send_json(200, parent.queue.pause(tid) or {"error": "not found"})
                    elif self.path.startswith("/tasks/") and self.path.endswith("/resume"):
                        tid = self.path[len("/tasks/"):-len("/resume")].strip("/")
                        self._send_json(200, parent.queue.resume(tid) or {"error": "not found"})
                    elif self.path.startswith("/tasks/") and self.path.endswith("/cancel"):
                        tid = self.path[len("/tasks/"):-len("/cancel")].strip("/")
                        self._send_json(200, parent.queue.cancel(tid) or {"error": "not found"})
                    else:
                        self._send_json(404, {"error": "not found"})
                except SystemExit as exc:
                    code = exc.code if isinstance(exc.code, int) and 300 <= exc.code <= 599 else 502
                    parent.logger.warning("POST %s -> HTTP %d", self.path.split("?")[0], code)
                    self._send_json(code, {"error": f"HTTP {code}"})
                except Exception as exc:
                    parent.logger.error("POST %s failed: %s", self.path.split("?")[0], type(exc).__name__)
                    self._send_json(500, {"error": str(exc)})

        self.httpd = ThreadingHTTPServer((host, port), Handler)
        self.httpd.daemon_threads = True
        self.port = self.httpd.server_address[1]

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
            self.httpd.serve_forever(poll_interval=0.25)
        finally:
            self.queue.shutdown()
            photo.close_palette_db()
            self.httpd.server_close()


def main():
    idle = int(os.environ.get("MOMENT_SERVER_IDLE", "600"))
    srv = MomentLocalServer()
    # Emit single-line handshake JSON on stdout for parent C# process
    sys.stdout.write(json.dumps({"port": srv.port, "token": srv.token, "pid": os.getpid()}) + "\n")
    sys.stdout.flush()
    srv.serve_forever(idle_timeout=idle)


if __name__ == "__main__":
    main()
