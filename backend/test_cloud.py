import os
import tempfile
import time
import unittest
from pathlib import Path
from unittest.mock import patch, MagicMock
from urllib.parse import parse_qs, urlsplit
import requests

import cloud_auth as auth
import cloud_hub as hub
import cloud_dav as dav


class CloudTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "library"
        self.root.mkdir()
        env = patch.dict(os.environ, LOCALAPPDATA=tmp.name)
        env.start()
        self.addCleanup(env.stop)

    def api(self, action, **kw):
        return hub.request(
            action, dict(root=str(self.root), provider_id="webdav", **kw)
        )

    def test_invalid(self):
        for payload in [
            {},
            dict(sync_dir=str(self.root)),
            dict(auth_mode="token", token="abc"),
            dict(auth_mode="webdav", webdav_url="http://example.org"),
        ]:
            with self.assertRaises(ValueError):
                self.api("connect", **payload)
        self.assertFalse((self.root / ".moment-cloud-space").exists())
        with self.assertRaises(ValueError):
            self.api("network", mode="manual", url="http://a:b@localhost:8900")
        self.api("network", mode="direct")
        self.assertEqual(self.api("providers")["network"]["mode"], "direct")

    def test_callback(self):
        cfg = dict(
            client_id="client",
            authorize="https://example.org/login",
            token="https://example.org/token",
            dav="https://example.org/dav",
            scope="read",
        )
        with patch.object(auth, "profile", return_value=cfg), patch.object(
            auth.webbrowser, "open", return_value=True
        ) as browser, patch.object(
            auth, "exchange", return_value={"access": "abc"}
        ) as exchange:
            finish = MagicMock()
            auth.start(self.root, "webdav", finish)
            for _ in range(100):
                if browser.called:
                    break
                time.sleep(0.01)
            params = parse_qs(urlsplit(browser.call_args.args[0]).query)
            url = params["redirect_uri"][0]
            self.assertTrue(url.startswith("http://127.0.0.1:"))
            self.assertEqual(params["code_challenge_method"], ["S256"])
            with requests.Session() as client:
                client.trust_env = False
                self.assertEqual(
                    client.get(
                        url, params=dict(code="test", state="bad"), timeout=3
                    ).status_code,
                    400,
                )
                self.assertEqual(
                    client.get(
                        url,
                        params=dict(code="test", state=params["state"][0]),
                        timeout=3,
                    ).status_code,
                    200,
                )
            for _ in range(100):
                if finish.called:
                    break
                time.sleep(0.01)
            finish.assert_called_once()
            self.assertEqual(exchange.call_args.args[2]["code"], "test")

    @unittest.skipUnless(os.name == "nt", "Windows DPAPI")
    def test_vault(self):
        with patch.object(
            dav, "scan", return_value=([], dict(total_bytes=500, used_bytes=20))
        ):
            self.api(
                "connect",
                auth_mode="webdav",
                username="test",
                password="very-private-value",
                webdav_url="https://example.org/dav/",
            )
        self.assertEqual(
            auth.credentials(self.root, "webdav")["password"], "very-private-value"
        )
        for path in auth.home(self.root).glob("*"):
            if path.is_file():
                self.assertNotIn(b"very-private-value", path.read_bytes())
        self.assertNotIn("very-private-value", str(self.api("providers")))
        result = self.api("settings", mode="sync", paused=True)
        self.assertTrue(Path(result["provider"]["sync_dir"]).is_dir())
        self.api("disconnect")
        self.assertFalse((auth.home(self.root) / "webdav.dpapi").exists())

    def test_dav(self):
        xml = b'<D:multistatus xmlns:D="DAV:"><D:response><D:href>/dav/</D:href><D:propstat><D:prop><D:quota-used-bytes>10</D:quota-used-bytes><D:quota-available-bytes>90</D:quota-available-bytes></D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response></D:multistatus>'
        with patch.object(dav, "call") as req:
            res = req.return_value.__enter__.return_value
            res.status_code = 207
            res.raw.read.return_value = xml
            self.assertEqual(
                dav.scan(self.root, {"url": "https://example.org/dav/"})[1][
                    "total_bytes"
                ],
                100,
            )
            self.api("providers")
            path = dav.cache(self.root) / "test.part"
            path.write_bytes(b"abc")
            res.status_code = 206
            res.headers = {"Content-Range": "bytes 3-5/6"}
            res.iter_content.return_value = [b"def"]
            dav.download(
                self.root, {}, dict(name="a", size=6, etag="v1"), path, lambda _: None
            )
            self.assertEqual(req.call_args.kwargs["headers"]["Range"], "bytes=3-")
            self.assertEqual(path.read_bytes(), b"abcdef")
            self.api("clear")
            self.assertFalse(path.exists())
            with self.assertRaises(ValueError):
                dav.check(self.root, dav.LIMIT + 1)

    def test_retry(self):
        for pid in ("baidu", "aliyun"):
            directory = self.root.parent / pid
            directory.mkdir()
            hub.request(
                "connect",
                dict(root=str(self.root), provider_id=pid, sync_dir=str(directory)),
            )
        (self.root.parent / "baidu" / "a.pdf").write_bytes(b"one")
        dest = self.root.parent / "aliyun" / "a.pdf"
        dest.write_bytes(b"two")

        def wait_for(status):
            for _ in range(100):
                task = self.api("transfers/list")["tasks"][0]
                if task["status"] == status:
                    return task
                time.sleep(0.01)
            self.fail(str(task))

        self.api(
            "transfer",
            source_provider="baidu",
            target_provider="aliyun",
            file_names=["a.pdf"],
        )
        task = wait_for("failed")
        self.assertEqual(dest.read_bytes(), b"two")
        with hub.TASK_LOCK:
            hub.TASKS.pop(self.root)
        self.assertEqual(self.api("transfers/list")["tasks"][0]["id"], task["id"])
        dest.unlink()
        self.api("control", task_id=task["id"], command="retry")
        wait_for("completed")
        self.assertEqual(dest.read_bytes(), b"one")

    def test_pause_and_resume(self):
        for pid in ("baidu", "aliyun"):
            directory = self.root.parent / pid
            directory.mkdir()
            hub.request(
                "connect",
                dict(root=str(self.root), provider_id=pid, sync_dir=str(directory)),
            )
        source = self.root.parent / "baidu" / "data.txt"
        source.write_bytes(b"test")
        import threading

        gate = threading.Event()
        original = hub.copy_file

        def hold(*args):
            gate.wait(3)
            return original(*args)

        def wait(status):
            for _ in range(150):
                t = self.api("transfers/list")["tasks"][0]
                if t["status"] == status:
                    return
                time.sleep(0.01)
            self.fail(str(t))

        with patch.object(hub, "copy_file", hold):
            result = self.api(
                "transfer",
                source_provider="baidu",
                target_provider="aliyun",
                file_names=[source.name],
            )
            self.api("control", task_id=result["task_id"], command="pause")
            gate.set()
            wait("paused")
        self.api("control", task_id=result["task_id"], command="resume")
        wait("completed")
        self.assertEqual(
            (self.root.parent / "aliyun" / source.name).read_bytes(), b"test"
        )
