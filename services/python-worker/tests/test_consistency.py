from contextlib import closing
from pathlib import Path
import sqlite3
import tempfile
import unittest
from unittest.mock import patch

from catalog_store import CatalogStore
from trash_manager import TrashManager
from web_api import _import_collection


class ConsistencyTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.tm = TrashManager(self.root)
        self.file = self.root / "a.jpg"
        self.file.write_bytes(b"original")
        self.tm.store.save_media([dict(id="a", file=self.file.name)])

    def trash_count(self):
        with closing(sqlite3.connect(self.tm.store.db_path)) as db:
            return db.execute("SELECT count(*) FROM records WHERE kind='trash'").fetchone()[0]

    def test_restore_collision(self):
        self.tm.move_to_trash("a")
        self.file.write_bytes(b"replacement")
        self.tm.restore("a")
        restored, = CatalogStore(self.root).list_media()
        self.assertNotEqual(restored["file"], self.file.name)
        self.assertEqual(self.file.read_bytes(), b"replacement")
        self.assertEqual((self.root / restored["file"]).read_bytes(), b"original")
        self.assertFalse(self.tm._sidecar_path("a.jpg").exists())

    def test_import_export_failure(self):
        src = self.root / "new.jpg"
        src.write_bytes(b"new")
        with patch.object(CatalogStore, "_publish_pending", side_effect=RuntimeError), self.assertLogs("catalog_store"):
            _import_collection("/library/import", dict(root=str(self.root), paths=[str(src)]))
        with closing(sqlite3.connect(self.tm.store.db_path)) as db:
            self.assertEqual(db.execute("SELECT kind FROM pending_xml").fetchall(), [("media",)])
            name, = db.execute("SELECT file FROM records WHERE kind='media' AND id!='a'").fetchone()
        self.assertEqual((self.root / name).read_bytes(), b"new")
        CatalogStore(self.root)
        self.assertIn(name, (self.root / "library.xml").read_text())

    def test_secondary_sync_failures(self):
        for operation, count in [(self.tm.move_to_trash, 1), (self.tm.restore, 0)]:
            with patch.object(self.tm, "_sync_sqlite_trash", side_effect=sqlite3.OperationalError), self.assertLogs("trash_manager"):
                operation("a")
            self.assertEqual(self.file.exists(), not count)
            self.assertEqual(len(self.tm.store.list_media()), 1 - count)
            self.assertEqual(self.tm._stored_path("a.jpg").exists(), bool(count))
            self.assertEqual(len(TrashManager(self.root).list_trash()), count)
            self.assertEqual(self.trash_count(), count)
            self.assertFalse(self.tm.pending.exists())

    def test_sidecar_retry(self):
        self.tm.move_to_trash("a")
        sidecar = self.tm._sidecar_path("a.jpg")
        unlink = Path.unlink

        def busy(path, **kwargs):
            if path == sidecar:
                raise PermissionError
            return unlink(path, **kwargs)

        with patch.object(Path, "unlink", busy):
            self.tm.restore("a")
        self.assertTrue(sidecar.exists())
        self.assertEqual(self.file.read_bytes(), b"original")
        self.assertEqual(TrashManager(self.root).list_trash(), [])
        self.assertFalse(sidecar.exists())
