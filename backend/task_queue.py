"""Persistent background task queue backed by SQLite WAL.

Supports checkpointed resumable execution (pause / resume / cancel / restart recovery)
for heavy local jobs such as incremental library indexing, duplicate scanning,
face clustering, and library health diagnostics.
"""
import json
import os
from pathlib import Path
import sqlite3
import threading
import time
import uuid

from doc_index import DocumentIndex
from feature_store import FeatureStore, extract_photo_exif
import library_health
import media_ops


def default_db_path():
    base = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "Moment"
    base.mkdir(parents=True, exist_ok=True)
    return base / "tasks-v1.sqlite"


class TaskQueue:
    def __init__(self, db_path=None, feature_db=None, doc_db=None):
        self.db_path = Path(db_path) if db_path else default_db_path()
        self.db_path.parent.mkdir(parents=True, exist_ok=True)
        self.feature_db = feature_db
        self.doc_db = doc_db
        self._lock = threading.Lock()
        self._wake = threading.Event()
        self._stop = threading.Event()
        self._conn = sqlite3.connect(self.db_path, timeout=5, check_same_thread=False)
        self._conn.execute("PRAGMA journal_mode=WAL")
        self._conn.execute("PRAGMA synchronous=NORMAL")
        self._init_db()
        # Recover any tasks interrupted mid-run from a previous unexpected exit
        self._recover_interrupted()
        self._thread = threading.Thread(target=self._worker_loop, name="moment-task-worker", daemon=True)
        self._thread.start()

    def _init_db(self):
        with self._lock, self._conn:
            self._conn.execute("""
                CREATE TABLE IF NOT EXISTS tasks (
                    id TEXT PRIMARY KEY,
                    kind TEXT NOT NULL,
                    status TEXT NOT NULL,
                    payload_json TEXT NOT NULL,
                    cursor INTEGER NOT NULL DEFAULT 0,
                    total INTEGER NOT NULL DEFAULT 0,
                    message TEXT NOT NULL DEFAULT '',
                    result_json TEXT,
                    error TEXT,
                    created INTEGER NOT NULL,
                    updated INTEGER NOT NULL
                )
            """)
            self._conn.execute("CREATE INDEX IF NOT EXISTS idx_tasks_status ON tasks(status, created)")

    def _recover_interrupted(self):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='pending', message='已从断点恢复排队', updated=? WHERE status='running'",
                (now,),
            )

    def shutdown(self):
        self._stop.set()
        self._wake.set()
        if self._thread.is_alive():
            self._thread.join(timeout=3)
        with self._lock:
            if self._conn is not None:
                try:
                    self._conn.close()
                except Exception:
                    pass
                self._conn = None

    def enqueue(self, kind, payload):
        task_id = uuid.uuid4().hex[:12]
        now = int(time.time())
        files = payload.get("files") or []
        total = len(files) if isinstance(files, list) else 0
        with self._lock, self._conn:
            self._conn.execute(
                "INSERT INTO tasks (id, kind, status, payload_json, cursor, total, message, created, updated) "
                "VALUES (?,?,?,?,0,?,?,?,?)",
                (task_id, kind, "pending", json.dumps(payload, ensure_ascii=False), total, "等待执行", now, now),
            )
            # Keep at most 100 recent completed/cancelled/failed history rows
            self._conn.execute(
                "DELETE FROM tasks WHERE status IN ('completed','cancelled','failed') "
                "AND id NOT IN (SELECT id FROM tasks ORDER BY created DESC LIMIT 100)"
            )
        self._wake.set()
        return self.get(task_id)

    def get(self, task_id):
        with self._lock:
            if self._conn is None:
                return None
            row = self._conn.execute(
                "SELECT id, kind, status, cursor, total, message, result_json, error, created, updated "
                "FROM tasks WHERE id=?",
                (task_id,),
            ).fetchone()
        return self._row_to_dict(row) if row else None

    def list_tasks(self, limit=30):
        with self._lock:
            if self._conn is None:
                return []
            rows = self._conn.execute(
                "SELECT id, kind, status, cursor, total, message, result_json, error, created, updated "
                "FROM tasks ORDER BY created DESC LIMIT ?",
                (limit,),
            ).fetchall()
        return [self._row_to_dict(r) for r in rows]

    def _row_to_dict(self, row):
        return {
            "id": row[0],
            "kind": row[1],
            "status": row[2],
            "cursor": row[3],
            "total": row[4],
            "message": row[5],
            "result": json.loads(row[6]) if row[6] else None,
            "error": row[7],
            "created": row[8],
            "updated": row[9],
        }

    def pause(self, task_id):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='paused', message='已暂停（保留断点）', updated=? "
                "WHERE id=? AND status IN ('pending','running')",
                (now, task_id),
            )
        return self.get(task_id)

    def resume(self, task_id):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='pending', message='已恢复，继续从断点执行', updated=? "
                "WHERE id=? AND status='paused'",
                (now, task_id),
            )
        self._wake.set()
        return self.get(task_id)

    def cancel(self, task_id):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='cancelled', message='已取消', updated=? "
                "WHERE id=? AND status IN ('pending','running','paused')",
                (now, task_id),
            )
        return self.get(task_id)

    def _status_of(self, task_id):
        with self._lock:
            if self._conn is None:
                return "cancelled"
            row = self._conn.execute("SELECT status FROM tasks WHERE id=?", (task_id,)).fetchone()
        return row[0] if row else "cancelled"

    def _update_progress(self, task_id, cursor, total, message):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET cursor=?, total=?, message=?, updated=? WHERE id=? AND status='running'",
                (cursor, total, message, now, task_id),
            )

    def _complete(self, task_id, result, cursor, total, message="已完成"):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='completed', cursor=?, total=?, message=?, result_json=?, updated=? "
                "WHERE id=? AND status='running'",
                (cursor, total, message, json.dumps(result, ensure_ascii=False), now, task_id),
            )

    def _fail(self, task_id, err):
        now = int(time.time())
        with self._lock, self._conn:
            self._conn.execute(
                "UPDATE tasks SET status='failed', error=?, message=?, updated=? WHERE id=? AND status='running'",
                (str(err), f"执行失败：{err}", now, task_id),
            )

    def _claim_next(self):
        now = int(time.time())
        with self._lock, self._conn:
            row = self._conn.execute(
                "SELECT id, kind, payload_json, cursor FROM tasks WHERE status='pending' ORDER BY created ASC LIMIT 1"
            ).fetchone()
            if not row:
                return None
            self._conn.execute(
                "UPDATE tasks SET status='running', message='正在后台处理…', updated=? WHERE id=?",
                (now, row[0]),
            )
            return row[0], row[1], json.loads(row[2]), row[3]

    def _worker_loop(self):
        while not self._stop.is_set():
            claimed = self._claim_next()
            if not claimed:
                self._wake.wait(timeout=1.0)
                self._wake.clear()
                continue
            task_id, kind, payload, cursor = claimed
            try:
                self._execute(task_id, kind, payload, cursor)
            except Exception as exc:
                self._fail(task_id, exc)

    def _execute(self, task_id, kind, payload, start_cursor):
        files = payload.get("files") or []
        total = len(files)
        if kind == "index_all":
            indexed_features = 0
            indexed_docs = 0
            last_flush = time.monotonic()
            pending_upserts = []
            with FeatureStore(self.feature_db) as fstore, DocumentIndex(self.doc_db) as dindex:
                for idx in range(start_cursor, total):
                    if self._stop.is_set() or self._status_of(task_id) != "running":
                        if pending_upserts:
                            fstore.upsert_batch(pending_upserts)
                        self._update_progress(task_id, idx, total, f"已暂停于断点（{idx}/{total}）")
                        return
                    item = files[idx]
                    fpath = item.get("path") or ""
                    fkind = item.get("kind") or ""
                    if fpath and Path(fpath).is_file():
                        try:
                            st = Path(fpath).stat()
                            rec = fstore.get_record(fpath, st)
                            if fkind == "photo":
                                if rec is None or rec.get("dhash") is None or rec.get("width") is None:
                                    dh = media_ops._photo_dhash(fpath)
                                    w, h, exif = extract_photo_exif(fpath)
                                    pending_upserts.append((fpath, st, "photo", {"dhash": f"{dh:016x}", "width": w, "height": h, "exif": exif}))
                                    indexed_features += 1
                            elif fkind == "document":
                                indexed_docs += dindex.index_files([item])
                        except Exception:
                            pass
                    now_mono = time.monotonic()
                    if (idx + 1) % 10 == 0 or (now_mono - last_flush) >= 0.25 or idx + 1 == total:
                        if pending_upserts:
                            fstore.upsert_batch(pending_upserts)
                            pending_upserts.clear()
                        self._update_progress(task_id, idx + 1, total, f"后台增量索引中（{idx + 1}/{total}）")
                        last_flush = now_mono
                if pending_upserts:
                    fstore.upsert_batch(pending_upserts)
            self._complete(
                task_id,
                {"indexed_features": indexed_features, "indexed_docs": indexed_docs, "total": total},
                total,
                total,
                f"增量索引完成（特征 +{indexed_features} · 文档 +{indexed_docs}）",
            )
            return

        should_stop = lambda: self._stop.is_set() or self._status_of(task_id) != "running"
        if kind == "duplicates":
            res = media_ops.duplicates(files, feature_db=self.feature_db, should_stop=should_stop)
            if should_stop():
                return
            self._complete(task_id, res, total, total, f"查重完成（{len(res)} 条结果）")
            return
        if kind == "faces":
            res = media_ops.faces(files, feature_db=self.feature_db, should_stop=should_stop)
            if should_stop():
                return
            self._complete(task_id, res, total, total, f"人脸分组完成（{len(res)} 条结果）")
            return
        if kind == "health":
            res = library_health.inspect_library(
                files,
                library_root=payload.get("root"),
                repair=bool(payload.get("repair", True)),
                feature_db=self.feature_db,
                doc_db=self.doc_db,
            )
            self._complete(task_id, res, total, total, "媒体库健康体检完成")
            return
        raise ValueError(f"Unknown background task kind: {kind}")
