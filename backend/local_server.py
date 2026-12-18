"""Unified local loopback microservice (127.0.0.1 + one-time bearer token).

Consolidates image processing, incremental feature/document search, AI forwarding,
and persistent background task queue management inside a single authenticated process.
"""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import secrets
import sys
import threading
import time

import ai_worker
import media_ops
import photo
from task_queue import TaskQueue


class MomentLocalServer:
    def __init__(self, host="127.0.0.1", port=0, token=None, task_db=None, feature_db=None, doc_db=None):
        self.token = token or secrets.token_urlsafe(32)
        self.started_at = time.time()
        self.last_activity = time.time()
        self.queue = TaskQueue(db_path=task_db, feature_db=feature_db, doc_db=doc_db)
        self._shutdown_event = threading.Event()
        parent = self

        class Handler(BaseHTTPRequestHandler):
            protocol_version = "HTTP/1.1"

            def log_message(self, format, *args):
                # Keep stdout clean for startup handshake JSON
                pass

            def _check_auth(self):
                if self.headers.get("X-Moment-Token") != parent.token:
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
                if not self._check_auth():
                    return
                try:
                    if self.path == "/health":
                        self._send_json(200, {
                            "status": "ok",
                            "pid": os.getpid(),
                            "uptime": round(time.time() - parent.started_at, 2),
                            "tasks": len(parent.queue.list_tasks(50)),
                        })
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
                        cols = photo.indexed_colors(Path(data["path"]), persistent=False)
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
                    self._send_json(code, {"error": f"HTTP {code}"})
                except Exception as exc:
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
