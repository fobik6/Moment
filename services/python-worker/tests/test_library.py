"""End-to-end tests for Python library CRUD engine (catalog_store, doc_classifier, trash_manager, local_server)."""
import http.client
import json
from pathlib import Path
import subprocess
import sys
import tempfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from catalog_store import CatalogStore
import doc_classifier
from trash_manager import TrashManager


def test_unit():
    # 1) Document classifier
    assert doc_classifier.classify_extension("report.docx") == "office"
    assert doc_classifier.classify_extension("book.epub") == "pdf"
    assert doc_classifier.classify_extension("budget.xlsx") == "data"
    assert doc_classifier.classify_extension("deck.pptx") == "slide"
    assert doc_classifier.classify_extension("notes.md") == "code"
    assert doc_classifier.classify_extension("design.psd") == "other"
    fmt = doc_classifier.supported_formats()
    assert fmt["extension_count"] >= 70

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        (root / "a.jpg").write_bytes(b"img-a")
        (root / "b.pdf").write_bytes(b"pdf-b")
        (root / "c.md").write_text("# hello", encoding="utf-8")

        store = CatalogStore(root)
        # 2) Categories / Tags CRUD
        t_trip = store.create_category("旅行", "#3B82F6")
        t_work = store.create_category("工作", "#10B981")
        t_work = store.rename_category(t_work["id"], "项目资料")
        assert len(store.list_categories()) == 2

        # 3) Media CRUD + tags + projects + query
        store.save_media([
            {"id": "m1", "name": "海边日落", "file": "a.jpg", "added": "2026-12-18T10:00:00",
             "video": False, "audio": False, "document": False, "favorite": False,
             "category_id": t_trip["id"], "tag_ids": [t_trip["id"]], "project_id": ""},
            {"id": "m2", "name": "旅行预算", "file": "b.pdf", "added": "2026-12-17T10:00:00",
             "video": False, "audio": False, "document": True, "favorite": True,
             "category_id": t_work["id"], "tag_ids": [t_work["id"]], "project_id": t_trip["id"]},
            {"id": "m3", "name": "设计笔记", "file": "c.md", "added": "2026-12-16T10:00:00",
             "video": False, "audio": False, "document": True, "favorite": False,
             "category_id": "", "tag_ids": [], "project_id": ""},
        ])
        assert store.rename_media("m1", "青岛日落")["name"] == "青岛日落"
        assert store.toggle_favorite("m1")["favorite"] is True
        assert t_work["id"] in store.toggle_tag("m1", t_work["id"])["tag_ids"]
        assert store.move_to_project(["m1", "m3"], t_trip["id"])["moved"] == 2
        proj = store.list_projects()
        assert proj["projects"][0]["count"] == 3 and proj["unassigned_count"] == 0
        assert len(store.query_media(doc_category="pdf")) == 1
        assert len(store.query_media(query="青岛")) == 1

        # 4) Trash move -> restore -> purge
        tm = TrashManager(root)
        assert tm.move_to_trash(["m1"])["trashed"] == 1
        assert not (root / "a.jpg").exists() and (root / ".trash" / "a.jpg").exists()
        assert len(store.list_media()) == 2 and len(tm.list_trash()) == 1
        assert tm.restore(["m1"])["restored"] == 1
        assert (root / "a.jpg").exists() and len(store.list_media()) == 3
        assert tm.move_to_trash(["m3"])["trashed"] == 1
        assert tm.purge(["m3"])["purged"] == 1
        assert not (root / ".trash" / "c.md").exists() and len(tm.list_trash()) == 0

        # 5) Delete category cleans media references
        store.delete_category(t_work["id"])
        m1 = store.get_media("m1")
        assert t_work["id"] not in m1["tag_ids"]


def test_http_crud(worker):
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        (root / "demo.docx").write_bytes(b"docx")
        store = CatalogStore(root)
        store.save_media([
            {"id": "d1", "name": "方案", "file": "demo.docx", "added": "2026-12-18T12:00:00",
             "video": False, "audio": False, "document": True, "favorite": False,
             "category_id": "", "tag_ids": [], "project_id": ""},
        ])
        srv = subprocess.Popen(worker + ["server"], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        try:
            hs = json.loads(srv.stdout.readline().decode("utf-8"))
            port, token = hs["port"], hs["token"]

            def req(method, path, body=None):
                conn = http.client.HTTPConnection("127.0.0.1", port, timeout=20)
                try:
                    raw = json.dumps(body).encode("utf-8") if body is not None else None
                    conn.request(method, path, raw, {"Content-Type": "application/json", "X-Moment-Token": token})
                    r = conn.getresponse()
                    return r.status, json.loads(r.read().decode("utf-8"))
                finally:
                    conn.close()

            assert req("GET", "/library/formats")[1]["extension_count"] >= 70
            st, tag = req("POST", "/library/tags/create", {"root": str(root), "name": "文档盒"})
            assert st == 200 and tag["name"] == "文档盒"
            st, mv = req("POST", "/library/projects/move", {"root": str(root), "media_ids": ["d1"], "project_id": tag["id"]})
            assert st == 200 and mv["moved"] == 1
            st, sm = req("POST", "/library/summary", {"root": str(root)})
            assert st == 200 and sm["documents"] == 1 and sm["categories"] == 1
            st, tr = req("POST", "/library/trash/remove", {"root": str(root), "media_ids": ["d1"]})
            assert st == 200 and tr["trashed"] == 1
            st, rs = req("POST", "/library/trash/restore", {"root": str(root), "media_ids": ["d1"]})
            assert st == 200 and rs["restored"] == 1
            assert req("POST", "/shutdown")[0] == 200
            srv.wait(timeout=10)
        finally:
            if srv.poll() is None:
                srv.kill()


if __name__ == "__main__":
    test_unit()
    test_http_crud(sys.argv[1:] or [sys.executable, "-I", str(Path(__file__).resolve().parents[1].joinpath("photo.py"))])
    print("PASS: Python library CRUD (catalog_store, doc_classifier, trash_manager, HTTP APIs)")
