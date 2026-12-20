import sqlite3
import xml.etree.ElementTree as ET
from concurrent.futures import ThreadPoolExecutor
import json
from array import array
import wave
import lyrics_engine
from http.client import HTTPConnection
from pathlib import Path
import tempfile
import threading
import time
import unittest
from unittest.mock import patch
from urllib.parse import urlencode

from PIL import Image
from local_server import MomentLocalServer
from catalog_store import CatalogStore
import multitrack_engine as timeline


class WebTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = base = Path(tmp.name).resolve()
        self.root = base / "library"
        web = base / "web"
        web.mkdir()
        (web / "index.html").write_text("hello")
        (base / "secret").write_text("secret")
        env = patch.dict("os.environ", MOMENT_WEB_DIR=str(web), LOCALAPPDATA=str(base))
        env.start()
        self.addCleanup(env.stop)
        with patch("local_server.TaskQueue"), patch("local_server._setup_logger"):
            server = MomentLocalServer(token="test")
        self.queue = server.queue
        server.queue.counts.return_value = ({}, 0)
        self.port = server.port
        threading.Thread(target=server.httpd.serve_forever, daemon=True).start()
        self.addCleanup(server.httpd.server_close)
        self.addCleanup(server.httpd.shutdown)

    def request(self, url, status=200, body=None, **headers):
        conn = HTTPConnection("127.0.0.1", self.port, timeout=5)
        try:
            conn.request("POST" if body else "GET", url, body, headers)
            response = conn.getresponse()
            result = response.read()
            self.assertEqual(response.status, status, result[:200])
            return response.headers, result
        finally:
            conn.close()

    def post(self, route, **data):
        body = json.dumps(dict(root=str(self.root), **data))
        return json.loads(self.request(route+"?v=1", body=body, **{"X-Moment-Token":"test"})[1])

    def test_ai_settings_and_probe(self):
        from urllib.parse import urlencode
        self.root.mkdir()
        def get(route):
            return json.loads(self.request(route + "?" + urlencode(dict(root=self.root)),
                                           **{"X-Moment-Token": "test"})[1])
        self.post("/settings", ai=dict(api_key="private-marker", python_device="cpu",
                                       api_base="https://example.org/v1/", api_model="demo"))
        saved = get("/settings")
        self.assertTrue(saved["settings"]["ai"]["has_api_key"])
        self.assertNotIn("private-marker", json.dumps(saved))
        self.assertNotIn("private-marker", (self.root / ".moment-settings.json").read_text())
        status = get("/ai/status")
        self.assertEqual(status["device"], "cpu")
        self.assertEqual(status["api_base"], "https://example.org/v1")
        self.assertTrue(status["capabilities"]["fts5"])
        self.assertTrue(self.post("/ai/test")["ok"])
        self.post("/settings", ai=dict(clear_api_key=True, has_api_key=True))
        self.assertFalse(get("/settings")["settings"]["ai"]["has_api_key"])

    def test_paging_and_xml_recovery(self):
        import sqlite3
        import xml.etree.ElementTree as ET
        store = CatalogStore(self.root)
        store.save_media([dict(id=str(i), name=str(i), file=str(i)+".jpg") for i in range(65)])
        first = self.post("/library/query", limit=60)
        last = self.post("/library/query", limit=60, offset=60)
        self.assertEqual((first["total"], len(first["items"]), len(last["items"])), (65, 60, 5))
        self.assertEqual(len({m["id"] for m in first["items"] + last["items"]}), 65)
        db = sqlite3.connect(store.db_path)
        self.addCleanup(db.close)
        db.execute("CREATE TRIGGER no_delete BEFORE DELETE ON records BEGIN SELECT RAISE(ABORT,'unexpected delete'); END")
        with patch("catalog_store._atomic_write", side_effect=OSError("disk busy")), self.assertLogs("catalog_store"):
            store.rename_media("2", "changed")
        self.assertEqual(db.execute("SELECT COUNT(*) FROM pending_xml").fetchone()[0], 1)
        store = CatalogStore(self.root)
        self.assertEqual(ET.parse(self.root / "library.xml").getroot()[2].findtext("Name"), "changed")
        self.assertTrue(store.toggle_favorite("2")["favorite"])
        store.save_media(store.list_media())
        self.assertEqual(db.execute("SELECT COUNT(*) FROM pending_xml").fetchone()[0], 0)

    def test_thumbnail_single_flight(self):
        import web_api
        from PIL import Image
        path = self.base / "thumb.jpg"
        Image.new("RGB", (20, 20)).save(path)
        with patch.object(web_api, "_render_thumb", wraps=web_api._render_thumb) as render:
            with ThreadPoolExecutor(max_workers=6) as pool:
                files = list(pool.map(lambda _: web_api.thumbnail(path, 128), range(12)))
            self.assertEqual(render.call_count, 1)
            self.assertEqual(len(set(files)), 1)
        with patch.object(web_api, "THUMB_BUDGET", 700), patch.object(web_api, "_next_prune", 0):
            self.assertTrue(web_api.thumbnail(path, 64).exists())
            self.assertFalse(files[0].exists())

    def test_index_missing_file_report(self):
        from task_queue import TaskQueue
        queue = TaskQueue(self.base / "tasks.db", self.base / "features.db", self.base / "docs.db")
        self.addCleanup(queue.shutdown)
        task = queue.enqueue("index_all", {"files": [{"kind": "photo", "path": str(self.base / "missing.jpg")}]})
        for _ in range(100):
            task = queue.get(task["id"])
            if task["status"] in ("failed", "completed"):
                break
            time.sleep(.03)
        self.assertEqual(task["result"]["failed_count"], 1)
        self.assertTrue(task["result"]["failures"][0]["path"].endswith("missing.jpg"))

        Image.new("RGB", (24, 24)).save(self.base / "missing.jpg")
        retry = queue.retry_index(task["id"])
        for _ in range(100):
            retry = queue.get(retry["id"])
            if retry["status"] in ("failed", "completed"):
                break
            time.sleep(.03)
        self.assertEqual(retry["result"]["failed_count"], 0)
        self.assertEqual(retry["result"]["indexed_features"], 1)

    def test_index_library_selection(self):
        store = CatalogStore(self.root)
        store.save_media([dict(id="1", name="a", file="a.jpg"),
                          dict(id="2", name="b", file="b.md", document=True),
                          dict(id="3", name="c", file="c.mp4", video=True)])
        self.queue.enqueue.return_value = {"id": "test"}
        self.post("/tasks/enqueue", kind="index_all", payload=dict(root=str(self.root), files=[]))
        files = self.queue.enqueue.call_args.args[1]["files"]
        self.assertEqual([f["kind"] for f in files], ["photo","document"])

    def test_page_filters_and_upgrade(self):
        import sqlite3
        store = CatalogStore(self.root)
        cat = store.create_category("Travel")
        cid = cat["id"]
        store.save_media([dict(id=str(i), name=str(80-i), file=str(i)+".md",
                               document=i%2==0, favorite=i%4==0, added="2025-01-01",
                               tag_ids=[cid] if i%3==0 else []) for i in range(80)])
        db = sqlite3.connect(store.db_path)
        db.execute("DROP TABLE media_page")
        db.close()
        store = CatalogStore(self.root)
        for options in [dict(sort="oldest"), dict(kind="document", doc_category="code"),
                        dict(favorite=True), dict(tag_id=cid), dict(tag_id=""),
                        dict(query="travel"), dict(sort="name")]:
            expected = store.query_media(**options)
            with patch.object(store, "list_media", side_effect=AssertionError("full scan")):
                rows, total = store.page(options, 10, 3)
            self.assertEqual(total, len(expected))
            self.assertEqual(rows, expected[3:13])

    def test_invalid_request_bodies(self):
        headers = {"X-Moment-Token": "test"}
        self.request("/library/query", 400, body="{", **headers)
        headers["Content-Length"] = str(64 * 1024 * 1024 + 1)
        self.request("/library/query", 413, body="x", **headers)

    def test_concurrent_catalog_mutations(self):
        barrier = threading.Barrier(5)

        def create(name):
            barrier.wait(timeout=5)
            self.post("/library/tags/create", name=name)

        names = [f"tag{i}" for i in range(5)]
        with ThreadPoolExecutor(max_workers=5) as pool:
            list(pool.map(create, names))
        self.assertCountEqual([c["name"] for c in CatalogStore(self.root).list_categories()], names)

    def test_cloud_providers(self):
        providers = self.post("/cloud/providers")["providers"]
        self.assertEqual([p["id"] for p in providers],
                         ["baidu", "aliyun", "quark", "xunlei", "pan115", "pan123", "tianyi", "webdav"])
        self.assertFalse(any(p["connected"] for p in providers))

    def test_cloud_transfer(self):
        def connect(pid):
            (self.base / pid).mkdir()
            result = self.post("/cloud/connect", provider_id=pid, auth_mode="local_sync", sync_dir=str(self.base / pid))
            return Path(result["provider"]["sync_dir"])

        source, target = connect("baidu"), connect("aliyun")
        self.assertNotIn("test-secret", str(self.post("/cloud/providers")))
        doc = self.base / "report.pdf"
        doc.write_bytes(b"report" * 100000)
        item = self.post("/library/import", paths=[str(doc)])["items"][0]
        self.post("/cloud/upload-from-library", provider_id="baidu", media_ids=[item["id"]])
        name = self.post("/cloud/files", provider_id="baidu")["files"][0]["rel_path"]
        import cloud_hub
        with patch.object(cloud_hub, "TRANSFER_SLOTS", threading.BoundedSemaphore(0)):
            with self.assertRaises(ValueError):
                cloud_hub.request("transfer", dict(root=str(self.root), source_provider="baidu",
                                  target_provider="aliyun", file_names=[name], mode="copy"))
            self.assertEqual(self.post("/cloud/transfers/list")["tasks"], [])
        for mode in ("copy", "move"):
            result = self.post("/cloud/transfer", source_provider="baidu", target_provider="aliyun",
                               file_names=[name], mode=mode)
            for _ in range(100):
                task = self.post("/cloud/transfers/list")["tasks"][0]
                if task["status"] in ("completed", "failed"):
                    break
                time.sleep(.02)
            self.assertEqual(task["id"], result["task_id"])
            self.assertEqual(task["status"], "completed", task)
            self.assertEqual(task["progress"], 100)
            self.assertEqual(task["bytes_transferred"], doc.stat().st_size)
            self.assertEqual((target / name).read_bytes(), doc.read_bytes())
            self.assertEqual((source / name).exists(), mode == "copy")
        self.assertEqual(self.post("/cloud/transfers/clear")["tasks"], [])
        (target / "extra.pdf").write_bytes(b"new")
        self.post("/cloud/download-to-library", provider_id="aliyun", file_names=["extra.pdf"])
        self.assertEqual(self.post("/library/summary")["total"], 2)
        body = json.dumps(dict(root=str(self.root), provider_id="aliyun", file_names=["../baidu/x.pdf"]))
        self.request("/cloud/download-to-library", 400, body, **{"X-Moment-Token": "test"})
        self.post("/cloud/disconnect", provider_id="aliyun")
        self.assertTrue((target / name).exists())

    def test_snapshot_refresh(self):
        self.assertEqual(self.post("/library/summary")["total"], 0)
        doc = self.base / "report.pdf"
        doc.write_bytes(b"report")
        self.post("/library/import", paths=[str(doc)])
        item = self.post("/library/items")["items"][0]
        with patch.object(CatalogStore, "list_media", side_effect=AssertionError), \
                patch("web_api.display_item", side_effect=AssertionError):
            self.assertEqual(self.post("/library/summary")["favorites"], 0)
            self.assertEqual(self.post("/library/docs/summary")["total"], 1)
            self.assertEqual(self.post("/library/items")["items"], [item])
        self.post("/library/media/favorite", id=item["id"], value=True)
        self.assertEqual(self.post("/library/summary")["favorites"], 1)
        self.assertTrue(self.post("/library/items")["items"][0]["favorite"])
        self.post("/library/trash/remove", media_ids=[item["id"]])
        self.assertEqual(self.post("/library/docs/summary")["total"], 0)
        self.assertEqual(self.post("/library/items")["total"], 0)

    def test_trash_summary_tracks_missing_files(self):
        names = ["missing.pdf", "restore.pdf", "delete.pdf", "purge.pdf"]
        CatalogStore(self.root).save_media([dict(id=f, file=f, name=f, document=True) for f in names])
        for name in names:
            (self.root / name).write_bytes(b"pdf")
        self.post("/library/trash/remove", media_ids=names)

        def check(expected):
            count = self.post("/library/summary")["trash"]
            listing = self.post("/library/trash/list")
            self.assertEqual(count, len(listing["items"]))
            self.assertCountEqual([item["id"] for item in listing["items"]], expected)

        check(names)
        (self.root / ".trash" / names[0]).unlink()
        check(names[1:])
        for index, action in enumerate(("restore", "delete", "purge"), 1):
            self.post("/library/trash/" + action, media_ids=[names[index]])
            check(names[index + 1:])
        self.assertTrue((self.root / names[1]).is_file())

    def test_document_library_view(self):
        route = "/library/docs/library-view"
        self.request(route, 401, body="{}")
        store = CatalogStore(self.root)
        cat = store.create_category("Work")
        names = [f"{i}.pdf" for i in range(9)]
        store.save_media([dict(id=f, name=f, file=f, document=True, category_id=cat["id"],
                               added=f"2026-01-{i + 1:02d}") for i, f in enumerate(names)]
                         + [dict(id="photo", name="photo.jpg", file="photo.jpg")])
        self.post("/library/trash/remove", media_ids=[names[-1]])
        result = self.post(route)
        self.assertTrue(result["ok"])
        self.assertEqual(result["total"], 8)
        pods = {p["id"]: p for p in result["pods"]}
        self.assertEqual(pods["recent"]["count"], 7)
        self.assertEqual(pods["recent"]["label"], "最近添加")
        self.assertEqual(pods["code"]["count"], 0)
        self.assertEqual(pods[cat["id"]]["label"], "Work")
        for key in ("pdf", cat["id"]):
            self.assertEqual(pods[key]["count"], 8)
            self.assertEqual(pods[key]["preview_items"], pods["recent"]["preview_items"])
        previews = pods["recent"]["preview_items"]
        self.assertEqual([p["id"] for p in previews], names[7:0:-1])
        self.assertEqual(set(previews[0]), {"id", "name", "ext", "size", "size_human", "doc_category", "color"})

    def test_document_categories(self):
        prefix = "/library/docs/"
        for action in ("summary", "assign", "auto-classify"):
            self.request(prefix + action, 401, body="{}")
        store = CatalogStore(self.root)
        cat = store.create_category("Work")
        store.save_media([dict(id=f, file=f, name=f, document=f != "photo.jpg",
                               doc_category="other") for f in ("a.pdf", "b.md", "c.pdf", "photo.jpg")])
        self.post("/library/trash/remove", media_ids=["c.pdf"])
        summary = self.post(prefix + "summary")
        self.assertEqual(summary["total"], 2)
        self.assertEqual({c["id"]: c["count"] for c in summary["format_categories"]},
                         dict(pdf=1, code=1, office=0, data=0, slide=0, other=0))
        assigned = self.post(prefix + "assign", media_ids=["a.pdf", "b.md", "photo.jpg", "c.pdf"],
                             category_id=cat["id"])
        self.assertEqual(assigned, dict(ok=True, updated=2))
        result = self.post(prefix + "auto-classify")
        self.assertEqual(result["classified"], 2)
        for response in (summary, result):
            self.assertEqual({c["id"]: c["color"] for c in response["format_categories"]},
                             dict(office="#2563EB", pdf="#E11D48", data="#16A34A",
                                  slide="#EA580C", code="#7C3AED", other="#0891B2"))
        self.assertEqual(result["custom_categories"], [dict(cat, count=2)])
        self.assertEqual(store.get_media("b.md")["doc_category"], "code")
        for key, expected in (("pdf", "a.pdf"), ("markdown", "b.md")):
            items = self.post("/library/items", doc_category=key, category_id=cat["id"])
            self.assertEqual([i["id"] for i in items["items"]], [expected])
        for name, value in (("a.pdf", None), ("b.md", "")):
            self.assertEqual(self.post(prefix + "assign", media_ids=[name], category_id=value)["updated"], 1)
        self.assertEqual(self.post("/library/items", category_id=cat["id"])["total"], 0)

    def test_audio_multitrack_api(self):
        self.root.mkdir()
        prefix = "/studio/audio-multitrack/"
        for action in ("save", "list", "render"):
            self.request(prefix + action, 401, body="{}")
        with wave.open(str(self.root / "mono.wav"), "wb") as wav:
            wav.setparams((1, 2, 22050, 0, "NONE", "NONE"))
            wav.writeframes(array("h", [8192] * 2205))
        file = dict(kind="file", source_path="mono.wav", in_sec=0, out_sec=.1)
        synth = dict(kind="synth", synth_type="sine", duration_sec=.1)
        a, b = dict(pan=-1, clips=[file]), dict(pan=1, clips=[synth])
        project = dict(tracks=[a, b])
        saved = self.post(prefix + "save", project=project)["project"]
        updated = self.post(prefix + "save", project=dict(saved, title="updated"))["project"]
        self.assertEqual(self.post(prefix + "list")["projects"], [updated])

        def render():
            result = self.post(prefix + "render", project=project, format="wav")
            path = Path(result["output_path"])
            self.assertEqual(path.parent, self.root / "Exports")
            with wave.open(str(path), "rb") as wav:
                self.assertEqual(wav.getparams()[:4], (2, 2, 44100, 4410))
                pcm = array("h", wav.readframes(4410))
            return any(pcm[::2]), any(pcm[1::2])

        self.assertEqual(render(), (True, True))
        b["solo"] = True
        self.assertEqual(render(), (False, True))
        a.update(solo=True, muted=True)
        self.assertEqual(render(), (False, True))
        (self.base / "outside.wav").touch()
        file["source_path"] = "../outside.wav"
        for action in ("save", "render"):
            body = json.dumps(dict(root=str(self.root), project=project))
            self.request(prefix + action, 400, body, **{"X-Moment-Token": "test"})

    def test_multitrack_api(self):
        self.root.mkdir()
        prefix = "/studio/multitrack/"
        for action in ("save", "list", "probe", "render"):
            self.request(prefix + action, 401, body="{}")
        project = dict(title="Draft", tracks=[])
        saved = self.post(prefix + "save", project=project)["project"]
        self.assertTrue(saved["id"])
        saved["title"] = "Updated"
        self.post(prefix + "save", project=saved)
        self.assertEqual(self.post(prefix + "list")["projects"], [saved])
        for action, payload in [("save", dict(project=dict(project, id="../bad"))),
                                ("probe", dict(path="../secret")), ("probe", dict(path="missing"))]:
            body = json.dumps(dict(root=str(self.root), **payload))
            result = self.request(prefix + action, 400, body, **{"X-Moment-Token": "test"})
            self.assertFalse(json.loads(result[1])["ok"])
        (self.root / "movie.mp4").touch()
        with patch.object(timeline, "_ffmpeg", return_value="ffmpeg"), patch.object(timeline, "_run") as run:
            run.return_value.stderr = ("Duration: 00:00:03.20\nStream #0:0: Video: h264 (avc1 / 0x31637661), 640x360, 25 fps"
                                       "\nStream #0:1: Audio: aac")
            info = self.post(prefix + "probe", path="movie.mp4")
            self.assertEqual((info["width"], info["fps"], info["duration"], info["has_audio"]),
                             (640, 25, 3.2, True))
            run.return_value.stderr = "Invalid input"
            self.request(prefix + "probe", 400, json.dumps(dict(root=str(self.root), path="movie.mp4")),
                         **{"X-Moment-Token": "test"})

    @patch.object(timeline, "probe_media", return_value={"has_audio": True})
    def test_multitrack_command(self, probe):
        self.root.mkdir()
        (self.root / "movie.mp4").touch()
        clip = dict(source_path="movie.mp4", start_sec=1, in_sec=2, out_sec=5, filter="bw")
        project = dict(tracks=[dict(type="video", clips=[clip]), dict(type="video", muted=True, clips=[clip]),
                               dict(type="audio", clips=[clip]),
                               dict(type="text", clips=[dict(text="Hello: 100%", duration_sec=2)])])
        output = str(self.root / "Exports" / "test.mp4")
        args = timeline.build_ffmpeg_command(project, output, "ffmpeg")
        graph = args[args.index("-filter_complex") + 1]
        self.assertEqual(graph.count("overlay=eof_action=pass"), 2)
        for part in ("color=c=black", "scale=426:240", "hue=s=0", "atrim", "adelay=1000",
                     "amix=inputs=2", "drawtext", "between(t,1.0,4.0)"):
            self.assertIn(part, graph)
        clip["source_path"] = "../secret"
        with self.assertRaises(ValueError):
            timeline.build_ffmpeg_command(project, output, "ffmpeg")

    def test_library_root(self):
        get, update = "/library/root/get", "/library/root/set"
        self.request(get, 401)
        for route in (get, update):
            self.request(route, 401, body="{}")
        config = self.base / "library-path.txt"
        default = {"root": str(self.base.resolve() / "Library")}
        self.assertEqual(self.post(get), default)
        config.write_text("relative", encoding="utf-8")
        self.assertEqual(self.post(get), default)
        target = (self.base / "new library").resolve()
        headers = {"X-Moment-Token": "test"}
        for data in ({"path": "relative"}, {"path": str(self.base / "secret")},
                     {"path": str(target), "create_if_missing": False}):
            self.request(update, 400, body=json.dumps(data), **headers)
        self.assertFalse(target.exists())
        self.assertEqual(config.read_bytes(), b"relative")
        self.assertEqual(self.post(update, path=str(target)), {"root": str(target), "created": True})
        self.assertTrue(target.is_dir())
        self.assertEqual(config.read_bytes(), str(target).encode("utf-8"))
        self.assertEqual(json.loads(self.request(get, **headers)[1]), {"root": str(target)})
        self.assertEqual(self.post(get), {"root": str(target)})
        self.assertFalse(self.post(update, path=str(target))["created"])

    def test_settings_access(self):
        for action in ("get", "update", "reset"):
            route = "/settings/" + action
            self.request(route, 401, body="{}")
            for data in ({}, {"root": str(self.root)}, {"root": str(self.base / "secret")}):
                self.request(route, 400, body=json.dumps(data), **{"X-Moment-Token": "test"})

    def test_settings(self):
        self.root.mkdir()
        defaults = self.post("/settings/get")["settings"]
        self.assertEqual(defaults, {
            "ai": dict(enabled=True, inference_provider="python-local", python_device="auto",
                       auto_index=True, api_base="", api_model="", has_api_key=False),
            "appearance": dict(mode="dark", preset="ocean", glass="balanced", motion=True,
                               nav_flip_motion=True, nav_invert_style="invert-flip",
                       auto_season=True, festival_celebration=True,
                       festival_duration_sec=12,
                               custom_primary="#38bdf8", custom_secondary="#6366f1"),
            "gallery": dict(card_min=216, sort="newest", timeline_group=True),
            "audio": dict(default_volume=0.85, loop=False),
            "privacy": dict(confirm_delete=True, auto_index=False),
        })
        for preset in ("classic", "rose", "grove", "ocean", "ember", "iris", "aurora", "amber", "pine"):
            with self.subTest(preset=preset):
                result = self.post("/settings/update", settings={"appearance": {"preset": preset}})
                self.assertEqual(result["settings"]["appearance"]["preset"], preset)
                self.assertEqual(self.post("/settings/get")["settings"]["appearance"]["preset"], preset)
        updated = self.post("/settings/update", settings={
            "appearance": {"preset": "unknown", "motion": False},
            "gallery": {"card_min": 999, "extra": True},
            "audio": {"default_volume": -1, "loop": 1},
            "privacy": {"confirm_delete": "false"}, "unknown": {},
        })["settings"]
        self.assertEqual(updated, dict(defaults,
            appearance=dict(defaults["appearance"], preset="pine", motion=False),
            gallery=dict(defaults["gallery"], card_min=280),
            audio=dict(defaults["audio"], default_volume=0.0)))
        path = self.root / ".moment-settings.json"
        self.assertEqual(json.loads(path.read_text()), updated)
        self.assertEqual(self.post("/settings/get")["settings"], updated)
        custom = dict(updated["appearance"], preset="custom",
                      custom_primary="#abcdef", custom_secondary="#12ef90")
        result = self.post("/settings/update", settings={"appearance": {
            "preset": "custom", "custom_primary": "#ABCdef", "custom_secondary": "#12EF90",
        }})
        self.assertEqual(result["settings"]["appearance"], custom)
        self.assertEqual(self.post("/settings/get")["settings"]["appearance"], custom)
        for invalid in ("#abc", "abcdef", "#12345g", "#12345678", "#123456\n", 123456):
            with self.subTest(invalid=invalid):
                result = self.post("/settings/update", settings={"appearance": {
                    "custom_primary": invalid, "custom_secondary": invalid,
                }})
                self.assertEqual(result["settings"]["appearance"], custom)
        self.assertEqual(self.post("/settings/get")["settings"]["appearance"], custom)
        self.assertEqual(self.post("/settings/reset")["settings"], defaults)
        self.assertEqual(json.loads(path.read_text()), defaults)
        path.write_text("{")
        self.assertEqual(self.post("/settings/get")["settings"], defaults)

    def test_static(self):
        self.assertEqual(self.request("/?v=1")[1], b"hello")
        self.request("/assets/%2e%2e/../secret", 404)

    def test_logo(self):
        self.request("/assets/logo.png", 404)
        (self.base / "assets").mkdir(parents=True)
        (self.base / "assets/icon.png").write_bytes(b"logo")
        headers, raw = self.request("/assets/logo.png")
        self.assertEqual((headers["Content-Type"], raw), ("image/png", b"logo"))

    def test_list_summary(self):
        paths = []
        for name in ("a.JPG", "b.md", "c.mp3"):
            src = self.base / name
            src.write_bytes(name.encode())
            paths.append(str(src))
        self.post("/library/import", paths=paths)
        self.post("/library/music/import", paths=paths[-1:])
        for kind in ("image", "photo"):
            item, = self.post("/library/list", kind=kind)["items"]
            self.assertEqual((item["kind"], item["ext"], item["size_bytes"], item["doc_category"]),
                             ("photo", "jpg", 5, ""))
        doc, = self.post("/library/list", kind="document")["items"]
        self.assertTrue(doc["doc_category"])
        audio, = self.post("/library/list", kind="audio")["items"]
        self.post("/library/trash/remove", media_ids=[audio["id"]])
        stats = self.post("/library/summary")
        for key in ("image", "images", "photos", "document", "documents", "trash", "music"):
            self.assertEqual(stats[key], 1, key)
        self.assertEqual((stats["total"], stats["all"]), (2, 2))

    def test_spotlight(self):
        from contextlib import closing
        from doc_index import DocumentIndex
        self.request("/library/spotlight", 401, body="{}")
        doc = self.base / "Spring.txt"
        doc.write_text("Spring blossoms")
        song = self.base / "Spring.mp3"
        song.write_bytes(b"music")
        self.post("/library/import", paths=[str(doc)])
        self.post("/library/music/import", paths=[str(song)])
        self.post("/library/tags/create", name="Spring")
        item, = self.post("/library/query")["items"]
        self.assertEqual(item["date_day"], item["added"][:10])
        self.assertEqual(item["date_month"], item["added"][:7])
        self.assertRegex(item["date_label"], r"^[0-9]{4}年[0-9]+月[0-9]+日$")
        with closing(DocumentIndex()) as index:
            index.index_files([{"path": str(self.root / item["file"])}])
        result = self.post("/library/spotlight", query=" sPrInG ")
        for key in ("media", "music", "tags", "doc_hits"):
            self.assertEqual(len(result[key]), 1, key)
        with patch("local_server.doc_path", side_effect=OSError):
            self.assertEqual(self.post("/library/spotlight", query="Spring")["doc_hits"], [])
        recent = self.post("/library/spotlight", query="  ")
        self.assertEqual(recent["doc_hits"], [])
        self.assertEqual(recent["media"], [item])

    def test_inspect(self):
        self.request("/library/inspect", 401, body="{}")
        photo = self.base / "sample.jpg"
        exif = Image.Exif()
        exif[272] = "Test camera"
        Image.new("RGB", (32, 19)).save(photo, exif=exif)
        doc = self.base / "notes.md"
        doc.write_text("notes")
        self.post("/library/import", paths=[str(photo), str(doc)])
        item, = self.post("/library/query", kind="photo")["items"]
        info = self.post("/library/inspect", media_id=item["id"])
        self.assertEqual((info["width"], info["height"]), (32, 19))
        self.assertEqual(info["exif"]["camera"], "Test camera")
        self.assertTrue(info["modified"])
        item, = self.post("/library/query", kind="document")["items"]
        info = self.post("/library/inspect", path=item["file"])
        self.assertEqual(info["id"], item["id"])
        self.assertTrue(info["doc_category"])
        self.assertEqual((info["width"], info["height"], info["exif"]), (0, 0, {}))
        for path in ("../secret", str(self.base / "secret")):
            self.request("/library/inspect", 404, json.dumps(dict(root=str(self.root), path=path)),
                         **{"X-Moment-Token": "test"})

    def test_preview(self):
        route = "/library/doc/preview"
        self.root.mkdir()
        self.request(route+"?token=test", 401, body="{}")
        for name in ("../secret", str(self.base / "secret")):
            self.request(route, 404, json.dumps(dict(root=str(self.root), path=name)),
                         **{"X-Moment-Token": "test"})
        for name in ("note.md", "note.txt"):
            path = self.root / name
            path.write_bytes(b"hello")
            result = self.post(route, path=name if name.endswith("md") else str(path))
            self.assertEqual(result, dict(ext=path.suffix[1:], preview="hello", readable=True,
                                          truncated=False, size_bytes=5))
        path.write_bytes(b"x" * 17000)
        result = self.post(route, path=name)
        self.assertTrue(result["truncated"])
        self.assertEqual(len(result["preview"]), 16384)

    def test_ambiance(self):
        route = "/system/ambiance"
        headers = {"X-Moment-Token": "test"}
        self.request(route, 401)
        self.request(route + "?date=2025-02-29", 400, **headers)
        current = json.loads(self.request(route, **headers)[1])
        self.assertTrue(current["ok"])
        self.assertRegex(current["local_time"], r"^\d{2}:\d{2}$")
        for day, region, season, festival in (
            ("2025-01-29", "CN", "winter", "spring_festival"),
            ("2025-04-01", "JP", "spring", "hanami"),
            ("2025-07-01", "CN", "summer", None),
            ("2025-10-06", "CN", "autumn", "mid_autumn"),
            ("2025-12-21", "CN", "winter", "winter_solstice"),
            ("2025-12-25", "US", "winter", "christmas"),
            ("2025-12-25", "AU", "summer", "christmas"),
            ("2027-02-07", "KR", "winter", "seollal"),
            ("2026-11-26", "US", "autumn", "thanksgiving"),
        ):
            with self.subTest(day=day, region=region):
                url = f"{route}?date={day}&region={region}"
                data = json.loads(self.request(url, **headers)[1])
                self.assertEqual(data["local_date"], day)
                self.assertEqual(data["season"]["id"], season)
                self.assertEqual(data["festival"]["id"], festival)
                self.assertEqual(data["festival"]["active"], festival is not None)
                self.assertGreater(data["festival"]["days_until"], 0)

                previews = {item["id"]: item for item in data["region_festivals"]}
                self.assertIn("new_year", previews)
                for item in previews.values():
                    self.assertRegex(item["motif"], r"^[a-z_]+$")
                    self.assertEqual(len(item["custom_ritual"]), 4)
                    self.assertTrue(item["custom_effect"])
                    self.assertTrue(item["custom_summary"])
                    self.assertEqual(len(item["palette"]), 3)
                    for color in item["palette"]:
                        self.assertRegex(color, r"^#[0-9A-F]{6}$")
                if festival:
                    for field, value in previews[festival].items():
                        self.assertEqual(data["festival"][field], value)

    def test_ambiance_preheat(self):
        for days in range(1, 5):
            url = f"/system/ambiance?date=2026-12-{21-days}&region=CN"
            data = json.loads(self.request(url, **{"X-Moment-Token": "test"})[1])
            festival = data["festival"]
            self.assertFalse(festival["active"])
            self.assertIsNone(festival["motif"])
            self.assertIsNone(festival["custom_ritual"])
            self.assertIs(festival["preheat"], days <= 3)
            expected = dict(id="winter_solstice", name="冬至", custom_effect="plum_snow",
                            motif="plum_branch", custom_ritual="疏影踏雪",
                            custom_summary="冬至大如年 · 踏雪寻梅、围炉暖冬",
                            palette=["#E11D48", "#38BDF8", "#F59E0B"])
            self.assertIn(expected, data["region_festivals"])
            self.assertEqual(festival["preheat_festival"],
                             dict(expected, days_until=days) if days <= 3 else None)

    def test_navigation_settings(self):
        self.root.mkdir()
        (self.root / ".moment-settings.json").write_text('{"appearance":{"mode":"light"}}')

        def update(**fields):
            return self.post("/settings/update", settings={"appearance": fields})["settings"]["appearance"]

        defaults = self.post("/settings/get")["settings"]["appearance"]
        self.assertEqual(defaults["mode"], "light")
        self.assertIs(defaults["nav_flip_motion"], True)
        self.assertEqual(defaults["nav_invert_style"], "invert-flip")
        for style in ("flip", "subtle", "invert-flip"):
            expected = dict(defaults, nav_flip_motion=False, nav_invert_style=style)
            self.assertEqual(update(nav_flip_motion=False, nav_invert_style=style), expected)
            self.assertEqual(self.post("/settings/get")["settings"]["appearance"], expected)
        update(nav_invert_style="flip")
        self.assertEqual(update(nav_flip_motion="false", nav_invert_style="unknown"), defaults)
        update(nav_flip_motion=False, nav_invert_style="subtle")
        self.assertEqual(self.post("/settings/reset")["settings"]["appearance"], dict(defaults, mode="dark"))

    def test_festival_duration(self):
        self.root.mkdir()

        def duration(action, **fields):
            result = self.post("/settings/" + action, settings={"appearance": fields})
            return result["settings"]["appearance"]["festival_duration_sec"]

        self.assertEqual(duration("get"), 12)
        for value in (0, 25, 60):
            self.assertEqual(duration("update", festival_duration_sec=value), value)
            self.assertEqual(duration("get"), value)
        for value in (-1, 61, True, 2.5, "20", None):
            with self.subTest(value=value):
                duration("update", festival_duration_sec=25)
                self.assertEqual(duration("update", festival_duration_sec=value), 12)
        duration("update", festival_duration_sec=0)
        self.assertEqual(duration("reset"), 12)
        self.assertEqual(duration("get"), 12)

    def test_ambiance_settings(self):
        self.root.mkdir()
        for value in (False, 1, "true"):
            self.post("/settings/update", settings={"appearance": {
                "auto_season": value, "festival_celebration": value}})
            appearance = self.post("/settings/get")["settings"]["appearance"]
            self.assertIs(appearance["auto_season"], False)
            self.assertIs(appearance["festival_celebration"], False)

    def test_perf(self):
        stats = json.loads(self.request("/system/perf", **{"X-Moment-Token": "test"})[1])
        for key in ("rss_mb", "cpu_percent"):
            self.assertIsInstance(stats[key], float)
            self.assertEqual(stats[key], round(stats[key], 1))

    def test_file(self):
        raw = bytes(range(100))
        (self.base / "video.mp4").write_bytes(raw)
        url = "/library/file?" + urlencode(dict(root=self.base, file="video.mp4"))
        self.request(url, 401)
        self.assertEqual(self.request(url, **{"X-Moment-Token":"test"})[1], raw)
        url += "&token=test"
        headers, data = self.request(url, 206, Range="bytes=0-9")
        self.assertEqual(headers["Content-Range"], "bytes 0-9/100")
        self.assertEqual(data, raw[:10])
        self.assertEqual(self.request(url, 206, Range="bytes=-5")[1], raw[-5:])
        self.request(url, 416, Range="bytes=101-")
        self.request(url.replace("video.mp4", "..%5Csecret"), 404)

    def test_thumb(self):
        Image.new("RGBA", (100, 50)).save(self.base / "a.png")
        url = "/library/thumb?" + urlencode(dict(root=self.base, file="a.png", token="test", w=40))
        headers, data = self.request(url)
        self.assertEqual(headers["Content-Type"], "image/jpeg")
        cached, = (self.base / "Moment/thumbs-v1").glob("*.jpg")
        with Image.open(cached) as image:
            self.assertEqual(image.size, (40, 20))
        with patch("web_api.Image.open", side_effect=AssertionError):
            self.assertEqual(self.request(url)[1], data)

    def test_upload_immediate_views(self):
        import base64

        def upload(channel, name):
            payload = base64.b64encode(name.encode()).decode()
            result = self.post("/library/import-upload", channel=channel,
                               files=[{"name": name, "data_base64": payload}])
            self.assertEqual(result["imported"], 1)
            return result["items"][0]["id"]

        for route in ("/library/query", "/library/docs/summary", "/library/summary"):
            self.assertEqual(self.post(route)["total"], 0)
        docs = set()
        for ext in "txt md pdf docx xlsx pptx csv json py".split():
            docs.add(upload("document", "note." + ext))
            rows = self.post("/library/query", view="document")["items"]
            self.assertEqual({row["id"] for row in rows}, docs)
            self.assertTrue(all(row["document"] and row["doc_category"] and not row["trashed"]
                                for row in rows))
            self.assertEqual(self.post("/library/docs/summary")["total"], len(docs))
        photo = upload("image", "photo.jpg")
        self.assertEqual(self.post("/library/query", view="image")["items"][0]["id"], photo)
        self.assertEqual(self.post("/library/docs/summary")["total"], len(docs))
        video = upload("video", "clip.mp4")
        star = upload("favorite", "star.png")
        song = upload("music", "song.mp3")
        for view, expected in {"all": docs | {photo, video, star}, "image": {photo, star},
                               "document": docs, "favorite": {star}, "video": {video},
                               "music": {song}}.items():
            result = self.post("/library/query", view=view)
            self.assertEqual({row["id"] for row in result["items"]}, expected, view)
            self.assertEqual(result["total"], len(expected))

    def test_import_upload_data_url(self):
        result = self.post("/library/import-upload", channel="document", files=[
            {"name": "note.txt", "data_url": "data:text/plain;base64,aGVsbG8="},
        ])
        self.assertEqual(result["imported"], 1)
        item, = self.post("/library/query", view="document")["items"]
        self.assertEqual((self.root / item["file"]).read_bytes(), b"hello")

    def test_import_upload(self):
        route = "/library/import-upload"
        self.request(route, 401, body="{}")
        self.assertEqual(self.post("/library/summary")["total"], 0)
        result = self.post(route, channel="favorite", category_id="cat", files=[
            {"name": r"../..\report.pdf", "data_base64": "data:application/pdf;base64,YQ=="},
            {"name": "report.pdf", "data_base64": "Yg=="},
            {"name": "../", "data_base64": "Yw=="},
            {"name": "bad.pdf", "data_base64": "!!!"},
            {"name": "duplicate.pdf", "data_base64": "YQ=="},
        ])
        self.assertTrue(result["ok"])
        self.assertEqual(result["imported"], 2)
        self.assertEqual(result["skipped"], [2, 3, 4])
        self.assertEqual(self.post("/library/summary")["total"], 2)
        self.assertFalse((self.base / "report.pdf").exists())
        items = CatalogStore(self.root).list_media()
        self.assertEqual({(self.root / i["file"]).read_bytes() for i in items}, {b"a", b"b"})
        for item in items:
            self.assertEqual(item["name"], "report")
            self.assertTrue(item["favorite"])
            self.assertEqual(item["category_id"], "cat")
            self.assertEqual(item["tag_ids"], ["cat"])

    def test_lyrics_parser(self):
        lines = lyrics_engine.parse_lrc("[00:12.50][01:00]B\n[00:02]A", 70)
        self.assertEqual([(x["time"], x["end"]) for x in lines], [(2, 12.5), (12.5, 60), (60, 70)])
        self.assertTrue(all(.45 <= x["energy"] <= 1 for x in lines))

    def test_lyrics_embedded(self):
        song = self.base / "verse.mp3"
        payload = b"\x03eng\0" + "星光\n潮声".encode()
        song.write_bytes(b"USLT" + len(payload).to_bytes(4, "big") + b"\0\0" + payload)
        lines = lyrics_engine.extract_lyrics_from_file(song)
        self.assertEqual([line["text"] for line in lines], ["星光", "潮声"])

    def test_lyrics_document(self):
        doc = self.base / "verse.txt"
        doc.write_text("月光\n海浪", encoding="utf-8")
        item, = self.post("/library/import", paths=[str(doc)])["items"]
        result = self.post("/library/music/lyrics", id=item["id"])
        self.assertEqual(result["source"], "document")
        self.assertEqual([x["text"] for x in result["lines"]], ["月光", "海浪"])

    def test_music_lyrics(self):
        song = self.base / "night.wav"
        with wave.open(str(song), "wb") as wav:
            wav.setparams((1, 2, 8000, 0, "NONE", ""))
            wav.writeframes(bytes(160000))
        item, = self.post("/library/music/import", paths=[str(song)])["items"]
        route = "/library/music/lyrics"
        result = self.post(route, id=item["id"])
        self.assertEqual(result["source"], "generated")
        self.assertEqual(result["lines"][-1]["end"], 10)
        raw = "[00:01.25]晚风"
        saved = self.post(route + "/save", id=item["id"], raw_lrc=raw)
        self.assertEqual(saved["lines"][0]["time"], 1.25)
        self.assertEqual(self.post(route, id=item["id"])["raw_lrc"], raw)
        Path(item["path"]).with_suffix(".lrc").write_text(raw, encoding="utf-8")
        self.assertEqual(self.post(route, id=item["id"], regenerate=True)["source"], "sidecar")

    def test_music_delete(self):
        song = self.base / "song.mp3"
        song.write_bytes(b"music")
        item, = self.post("/library/music/import", paths=[str(song)])["items"]
        self.assertEqual(self.post("/library/music/list")["items"], [item])
        self.assertEqual(self.post("/library/summary")["music"], 1)
        route = "/library/music/delete"
        body = json.dumps(dict(root=str(self.root), id=item["id"]))
        self.request(route, 401, body=body)
        self.assertEqual(self.post(route, id=item["id"]),
                         {"ok": True, "deleted": True, "trashed": True, "id": item["id"], "trash_count": 1})
        self.assertFalse(Path(item["path"]).exists())
        self.assertTrue(song.exists())
        self.assertEqual(self.post("/library/music/list")["items"], [])
        self.assertEqual(self.post("/library/summary")["music"], 0)
        self.request(route, 404, body=body, **{"X-Moment-Token": "test"})

        deleted, = self.post("/library/trash/list")["items"]
        self.assertEqual((deleted["id"], deleted["kind"], deleted["music"], deleted["size"], deleted["days_left"]),
                         (item["id"], "audio", True, 5, 30))
        path = Path(item["path"])
        path.write_bytes(b"replacement")
        self.post("/library/trash/restore", media_ids=[item["id"]])
        restored, = self.post("/library/music/list")["items"]
        self.assertEqual(restored["id"], item["id"])
        self.assertEqual(path.read_bytes(), b"replacement")
        self.assertEqual(Path(restored["path"]).read_bytes(), b"music")
        self.post(route, id=item["id"])
        self.assertEqual(self.post("/library/trash/purge")["purged"], 1)
        self.assertEqual(self.post("/library/trash/list")["items"], [])
        self.assertEqual(list((self.root / ".trash").iterdir()), [])

    def test_music_delete_sqlite_only(self):
        song = self.base / "song.mp3"
        song.write_bytes(b"music")
        item, = self.post("/library/music/import", paths=[str(song)])["items"]
        mirror = self.root / "music-library.xml"
        mirror.unlink()
        self.assertEqual(self.post("/library/music/delete", id=item["path"])["id"], item["id"])
        self.assertEqual(len(ET.parse(mirror).getroot()), 0)
        self.assertFalse(Path(item["path"]).exists())

    def test_music_delete_mixed_catalog(self):
        song = self.base / "song.mp3"
        song.write_bytes(b"music")
        item, = self.post("/library/music/import", paths=[str(song)])["items"]
        mirror = self.root / "music-library.xml"
        tree = ET.parse(mirror)
        extra = ET.SubElement(tree.getroot(), "MusicItem")
        ET.SubElement(extra, "Id").text = "legacy"
        ET.SubElement(extra, "File").text = item["file"]
        tree.write(mirror)
        route = "/library/music/delete"
        self.assertTrue(self.post(route, id="legacy")["deleted"])
        self.assertTrue(Path(item["path"]).exists())
        unlink = Path.unlink

        def locked(path, **kwargs):
            if path == Path(item["path"]):
                raise PermissionError
            return unlink(path, **kwargs)

        with patch.object(Path, "unlink", locked):
            self.assertTrue(self.post(route, id=item["file"])["deleted"])
        self.assertFalse(Path(item["path"]).exists())
        self.assertEqual(len(self.post("/library/trash/list")["items"]), 2)
        self.assertEqual(len(ET.parse(mirror).getroot()), 0)
        with sqlite3.connect(self.root / "moment.sqlite") as db:
            self.assertEqual(db.execute("SELECT id FROM records WHERE kind='music'").fetchall(), [])
        db.close()

    def test_music_delete_media_audio(self):
        song = self.base / "song.mp3"
        song.write_bytes(b"music")
        item, = self.post("/library/import", paths=[str(song)])["items"]
        self.assertTrue(self.post("/library/music/delete", id=item["id"])["deleted"])
        self.assertEqual(CatalogStore(self.root).list_media(), [])

    def test_music_upload(self):
        with patch("web_api.UPLOAD_LIMIT", 1):
            result = self.post("/library/import-upload", channel="music", category_id="cat", files=[
                {"name": "song.mp3", "data_base64": "YQ=="},
                {"name": "large.mp3", "data_base64": "YWI="},
            ])
        self.assertEqual(result["imported"], 1)
        self.assertEqual(result["skipped"], [1])
        self.assertEqual(result["items"][0]["category_id"], "cat")
        self.assertEqual(self.post("/library/music/list")["items"], result["items"])

    def test_import(self):
        src = self.base / "song.mp3"
        src.write_bytes(b"audio")
        paths = [str(src)]
        self.request("/library/import?token=test", 401, body="{}")
        result = self.post("/library/import", paths=paths, category_id="cat", project_id="p")
        self.assertEqual(result["imported"], 1)
        self.assertEqual(self.post("/library/import", paths=paths)["skipped"], 1)
        item, = CatalogStore(self.root).list_media()
        self.assertTrue(item["audio"])
        self.assertEqual(item["tag_ids"], ["cat"])
        self.assertEqual(item["project_id"], "p")
        music = self.post("/library/music/import", paths=paths)
        self.assertEqual(music["imported"], 1)
        self.assertEqual(self.post("/library/music/list")["items"], music["items"])
        self.assertEqual(Path(music["items"][0]["path"]).read_bytes(), b"audio")
        for name in ("library.xml", "music-library.xml", "moment.sqlite"):
            self.assertTrue((self.root / name).is_file())


if __name__ == "__main__":
    unittest.main()
