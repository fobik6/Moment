import hashlib
import sqlite3
import tempfile
import unittest
import zipfile
from contextlib import closing
from pathlib import Path
from unittest.mock import MagicMock, patch

import catalog_store
import cloud_dav as dav
import doc_index
from trash_manager import TrashManager
from local_server import _BoundedServer


class Safeguards(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)

    def test_trash_paths(self):
        manager = TrashManager(self.root)
        for name in ("../outside", r"..\outside", "/absolute", r"C:\outside", "file:stream"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                manager._stored_path(name)
        manager.store.save_media([dict(id="a", file="../outside")])
        with self.assertRaises(ValueError):
            manager.move_to_trash("a")
        self.assertEqual(manager.store.list_media()[0]["id"], "a")

    def test_reparse_point(self):
        manager = TrashManager(self.root)
        real = Path.lstat

        def stat(path):
            if path == manager.bin_dir:
                return MagicMock(st_file_attributes=0x400, st_mode=0o040755)
            return real(path)

        with patch.object(Path, "lstat", stat), self.assertRaises(ValueError):
            manager._stored_path("a.jpg")

    def test_archive_limits(self):
        path = self.root / "x.epub"
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as archive:
            for name in ("a.html", "b.html"):
                archive.writestr(name, "x" * 100)
        with patch.object(doc_index._Archive, "remaining", 199):
            self.assertEqual(doc_index.extract_text(path), "")
        with patch.object(doc_index._Archive, "member_limit", 99):
            self.assertEqual(doc_index.extract_text(path), "")
        self.assertIn("xxx", doc_index.extract_text(path))

    def test_mirror_rechecks_generation_without_writer_lock(self):
        store = catalog_store.CatalogStore(self.root)
        write = catalog_store._atomic_write
        calls = []

        def stage(path, content):
            if not calls:
                with closing(sqlite3.connect(store.db_path, timeout=0)) as db, db:
                    db.execute("BEGIN IMMEDIATE")
                    db.execute("UPDATE records SET payload=replace(payload,'old.jpg','new.jpg')")
                    db.execute("UPDATE pending_xml SET rowid=random()")
            calls.append(content)
            write(path, content)

        with patch.object(catalog_store, "_atomic_write", stage):
            store.save_media([dict(id="a", file="old.jpg")])
        self.assertEqual(len(calls), 2)
        self.assertIn("new.jpg", (self.root / "library.xml").read_text())

    def test_dav_stale_complete(self):
        path = self.root / "x.part"
        path.write_bytes(b"old")
        item = dict(name="a", size=3, etag="v2", sha256=hashlib.sha256(b"new").hexdigest())
        dav.metadata(path).write_bytes(dav.identity(dict(item, etag="v1")).encode())
        with patch.object(dav, "check"), patch.object(dav, "call") as call:
            response = call.return_value.__enter__.return_value
            response.status_code = 200
            response.headers = {"ETag": "v2", "Content-Length": "3"}
            response.iter_content.return_value = [b"new"]
            dav.download(self.root, {}, item, path, lambda _: None)
            self.assertNotIn("Range", call.call_args.kwargs["headers"])
            self.assertEqual(path.read_bytes(), b"new")
            path.write_bytes(b"bad")
            with self.assertRaises(ValueError):
                dav.download(self.root, {}, item, path, lambda _: None)
            self.assertEqual(call.call_args.args[2], "HEAD")
            self.assertFalse(dav.metadata(path).exists())

    def test_worker_limit(self):
        with _BoundedServer(("127.0.0.1", 0), MagicMock()) as server:
            sock = MagicMock()
            with patch("threading.Thread.start") as start:
                for _ in range(17):
                    server.process_request(sock, ("127.0.0.1", 1))
                self.assertEqual(start.call_count, 16)
                sock.settimeout.assert_called_with(15)
                sock.close.assert_called_once()

    def test_document_batch(self):
        files = []
        for i in range(5):
            path = self.root / f"{i}.txt"
            path.write_text("example")
            files.append(dict(path=str(path)))
        with doc_index.DocumentIndex(self.root / "docs.db") as index:
            trace = []
            index.conn.set_trace_callback(trace.append)
            self.assertEqual(index.index_files(files), 5)
            self.assertEqual(trace.count("COMMIT"), 1)
            self.assertEqual(index.index_files(files), 0)

    def test_thumbnail_budget_before_transpose(self):
        import web_api
        source_path = self.root / "photo.jpg"
        with patch("PIL.Image.open") as opened, patch("PIL.ImageOps.exif_transpose") as transpose:
            source = opened.return_value.__enter__.return_value
            source.format = "JPEG"
            source.width = source.height = 6000
            with self.assertRaises(FileNotFoundError):
                web_api._render_thumb(source_path, 200, self.root, self.root / "thumb.jpg")
            source.draft.assert_called_once_with("RGB", (200, 200))
            transpose.assert_not_called()
