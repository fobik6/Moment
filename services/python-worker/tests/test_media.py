"""Local fixtures for the packaged worker. Does not contact any external model."""
import json
import struct
import subprocess
import sys
import tempfile
import threading
from http.server import HTTPServer, BaseHTTPRequestHandler
from io import BytesIO
from pathlib import Path

import cv2
import numpy as np
from PIL import Image


class Mock(BaseHTTPRequestHandler):
    retry_triggered = False

    def do_POST(self):
        data = self.rfile.read(int(self.headers["Content-Length"]))
        assert b"private-file" not in data
        if self.path.endswith("transcriptions"):
            assert b"audio.wav" in data
            value = dict(text="sample")
        else:
            messages = json.loads(data)["messages"]
            content = messages[0]["content"]
            if isinstance(content, list):
                result = str(len(content) - 1)
            elif "Semantic search" in content:
                if not Mock.retry_triggered:
                    Mock.retry_triggered = True
                    self.send_response(429)
                    self.end_headers()
                    self.wfile.write(b'{"error":"rate_limited"}')
                    return
                # Simulate reasoning tags + markdown code fence around JSON
                result = "<think>analyzing items</think>\n```json\n[1]\n```"
            elif "router" in content:
                result = '{"intent":"project","labels":["demo"]}'
            elif "reviewer" in content:
                result = '["demo","demo"]'
            else:
                assert "sharedLabels" in messages[1]["content"]
                result = '["demo"]'
            value = {"choices": [{"message": {"content": result}}]}
        self.send_response(200)
        self.end_headers()
        self.wfile.write(json.dumps(value).encode())


def test(worker):
    Mock.retry_triggered = False
    server = HTTPServer(("127.0.0.1", 0), Mock)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    url = "http://127.0.0.1:%d/" % server.server_port
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        photo = root / "private-file.png"
        photo_similar = root / "private-file-compressed.jpg"
        portrait = root / "private-portrait.png"
        video = root / "private-file.avi"
        audio = root / "private-file.wav"
        audio.write_bytes(b"RIFFtest")

        # Non-uniform gradient image for realistic palette, dHash, and feathered upscale testing
        arr = np.zeros((211, 399, 4), dtype=np.uint8)
        arr[:, :133] = [220, 60, 60, 128]
        arr[:, 133:266] = [40, 160, 90, 128]
        arr[:, 266:] = [50, 90, 210, 128]
        Image.fromarray(arr, "RGBA").save(photo)
        # Recompressed resized JPEG version -> different bytes/size, same visual dHash
        Image.fromarray(arr[:, :, :3], "RGB").resize((300, 160)).save(photo_similar, quality=82)
        Image.new("RGB", (180, 320), (30, 80, 190)).save(portrait)

        writer = cv2.VideoWriter(str(video), cv2.VideoWriter_fourcc(*"MJPG"), 10, (64, 64))
        for i in range(20):
            writer.write(np.full((64, 64, 3), i * 10, np.uint8))
        writer.release()

        def run(mode, paths):
            files = [dict(path=str(p), name="demo", tags=[], kind="video" if p == video else "photo") for p in paths]
            payload = dict(mode=mode, task="media", model="mock", files=files, query="demo",
                           url=url + ("transcriptions" if mode == "audio" else "chat"))
            if mode == "sort":
                payload.update(task="sort", instruction="demo", files=[dict(name=f["name"], kind=f["kind"]) for f in files])
            return json.loads(subprocess.check_output(worker + ["ai"], input=json.dumps(payload).encode() + b"\n", timeout=40))

        # Exact duplicates (2 matches)
        exact_dups = run("duplicates", [photo, photo, video])
        assert len(exact_dups) == 2 and all("完全重复" in r[1] for r in exact_dups)

        # Perceptual visual near-duplicate (dHash)
        near_dups = run("duplicates", [photo, photo_similar, portrait])
        assert len(near_dups) == 2 and all("视觉相似" in r[1] for r in near_dups), near_dups

        assert run("faces", [photo]) == []
        assert run("audio", [audio]) == [[0, "sample"]]
        assert run("vision", [photo, video]) == [[0, "1"], [1, "4"]]
        # Tests both HTTP 429 retry AND <think>+markdown JSON extraction
        assert run("search", [photo, video])[0][0] == 1 and Mock.retry_triggered
        assert run("sort", [photo, video]) == ["demo", "demo"]

        # Feathered 2x upscale + alpha preservation
        raw = subprocess.check_output(worker + ["upscale"], input=photo.read_bytes(), timeout=60)
        image = Image.open(BytesIO(raw))
        assert image.size == (798, 422) and image.getpixel((20, 10))[3] == 128

        # Offline local semantic search (orientation + concept + tag)
        offline_payload = dict(mode="search", task="media", model="", files=[
            dict(path=str(photo), name="海边日落", tags=["旅行"], kind="photo"),
            dict(path=str(portrait), name="城市夜景", tags=["街拍"], kind="photo"),
            dict(path=str(video), name="会议录像", tags=["工作"], kind="video"),
        ], query="竖图 照片", url=None)
        offline_res = json.loads(subprocess.check_output(worker + ["ai"], input=json.dumps(offline_payload).encode() + b"\n", timeout=40))
        assert offline_res and offline_res[0][0] == 1, offline_res

        # Document FTS5 full-text search (Markdown + DOCX Chinese & English body match + snippet)
        import zipfile
        md_doc = root / "private-notes.md"
        md_doc.write_text("# 旅行手记\n今天在青岛海边看到了绝美的晚霞和灯塔。\n预算明细：交通 800 元。", encoding="utf-8")
        docx_doc = root / "private-plan.docx"
        with zipfile.ZipFile(docx_doc, "w") as zf:
            zf.writestr("word/document.xml",
                        '<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p><w:r><w:t>项目复盘：采用 SQLite FTS5 实现毫秒级全文检索。</w:t></w:r></w:p></w:body></w:document>')
        doc_search_payload = dict(mode="search", task="media", model="", files=[
            dict(path=str(md_doc), name="手记", tags=[], kind="document"),
            dict(path=str(docx_doc), name="复盘", tags=[], kind="document"),
            dict(path=str(photo), name="照片", tags=[], kind="photo"),
        ], query="晚霞 灯塔", url=None)
        doc_res = json.loads(subprocess.check_output(worker + ["ai"], input=json.dumps(doc_search_payload).encode() + b"\n", timeout=40))
        assert doc_res and doc_res[0][0] == 0 and "正文命中" in doc_res[0][1], doc_res
        docx_search_payload = dict(mode="search", task="media", model="", files=[
            dict(path=str(md_doc), name="手记", tags=[], kind="document"),
            dict(path=str(docx_doc), name="复盘", tags=[], kind="document"),
        ], query="FTS5 毫秒级", url=None)
        docx_res = json.loads(subprocess.check_output(worker + ["ai"], input=json.dumps(docx_search_payload).encode() + b"\n", timeout=40))
        assert docx_res and docx_res[0][0] == 1 and "正文命中" in docx_res[0][1], docx_res

        # Library health diagnostics (missing file, zero-byte file, corrupt photo, orphan file, summary)
        corrupt_img = root / "private-corrupt.png"
        corrupt_img.write_bytes(b"NOT_A_VALID_PNG_DATA")
        empty_file = root / "private-empty.txt"
        empty_file.write_bytes(b"")
        orphan_file = root / "private-orphan.bin"
        orphan_file.write_bytes(b"orphan-bytes")
        health_payload = dict(mode="health", task="media", model="", root=str(root), repair=True, files=[
            dict(path=str(photo), name="正常图", tags=[], kind="photo"),
            dict(path=str(root / "missing-file.jpg"), name="丢失图", tags=[], kind="photo"),
            dict(path=str(empty_file), name="空文档", tags=[], kind="document"),
            dict(path=str(corrupt_img), name="坏图", tags=[], kind="photo"),
        ], url=None)
        health_res = json.loads(subprocess.check_output(worker + ["ai"], input=json.dumps(health_payload).encode() + b"\n", timeout=40))
        assert health_res[0][0] == -1 and "丢失死链：1 项" in health_res[0][1] and "损坏图片：1 项" in health_res[0][1], health_res
        assert any(r[0] == 1 and "死链" in r[1] for r in health_res), health_res
        assert any(r[0] == 2 and "空文件" in r[1] for r in health_res), health_res
        assert any(r[0] == 3 and "损坏" in r[1] for r in health_res), health_res

        # Second duplicates run verifies incremental FeatureStore cache hit returns identical results
        exact_dups_2 = run("duplicates", [photo, photo, video])
        assert exact_dups_2 == exact_dups, exact_dups_2

        # Persistent daemon mode (serve): ping + vectorized palette + WAL cache hit + feathered upscale progress + quit
        proc = subprocess.Popen(worker + ["serve"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)
        try:
            def rpc(op, path=None, payload=b""):
                hdr = json.dumps(dict(op=op, path=path, payload_len=len(payload))).encode("utf-8")
                proc.stdin.write(struct.pack("<I", len(hdr)) + hdr + payload)
                proc.stdin.flush()
                progress = []
                while True:
                    frame_hdr = proc.stdout.read(5)
                    assert len(frame_hdr) == 5
                    status, length = struct.unpack("<BI", frame_hdr)
                    body = proc.stdout.read(length) if length else b""
                    if status == 2:
                        progress.append(json.loads(body.decode("utf-8")))
                        continue
                    assert status == 0, body.decode("utf-8", errors="replace")
                    return body, progress

            assert rpc("ping")[0] == b"pong"
            pal1, _ = rpc("palette", str(photo))
            pal2, _ = rpc("palette", str(photo))  # persistent WAL SQLite cache hit
            assert pal1 == pal2 and 3 <= len(pal1.decode().split(",")) <= 5, pal1
            up_bytes, prog = rpc("upscale", None, photo.read_bytes())
            assert len(prog) >= 1 and Image.open(BytesIO(up_bytes)).size == (798, 422)
            rpc("quit")
            proc.wait(timeout=10)
        finally:
            if proc.poll() is None:
                proc.kill()

        # Unified local loopback microservice (127.0.0.1 + token auth + persistent task queue)
        import http.client, time
        srv = subprocess.Popen(worker + ["server"], stdout=subprocess.PIPE, stderr=subprocess.PIPE)
        try:
            handshake = json.loads(srv.stdout.readline().decode("utf-8"))
            port, token = handshake["port"], handshake["token"]
            def call(method, path, body=None, tok=token):
                conn = http.client.HTTPConnection("127.0.0.1", port, timeout=30)
                hdrs = {"Content-Type": "application/json"}
                if tok is not None:
                    hdrs["X-Moment-Token"] = tok
                try:
                    raw_body = json.dumps(body).encode("utf-8") if body is not None else None
                    conn.request(method, path, raw_body, hdrs)
                    resp = conn.getresponse()
                    return resp.status, resp.read()
                finally:
                    conn.close()
            # Unauthorized request must be rejected with 401
            assert call("GET", "/health", tok="wrong-token")[0] == 401
            # Authorized health check + palette + AI offline search
            st, body = call("GET", "/health")
            health_obj = json.loads(body)
            assert st == 200 and health_obj["status"] == "ok" and "active_tasks" in health_obj and "feature_cache_count" in health_obj and "doc_fts_count" in health_obj, health_obj
            st, body = call("POST", "/photo/palette", {"path": str(photo)})
            assert st == 200 and len(json.loads(body)["colors"]) >= 3
            # Enqueue persistent background index_all task and wait for completion
            st, body = call("POST", "/tasks/enqueue", {
                "kind": "index_all",
                "payload": {"files": [
                    {"path": str(photo), "name": "照片", "kind": "photo"},
                    {"path": str(md_doc), "name": "手记", "kind": "document"},
                    {"path": str(docx_doc), "name": "复盘", "kind": "document"},
                ]},
            })
            assert st == 200
            tid = json.loads(body)["id"]
            final_task = None
            for _ in range(50):
                st, body = call("GET", f"/tasks/{tid}")
                assert st == 200
                final_task = json.loads(body)
                if final_task["status"] in ("completed", "failed"):
                    break
                time.sleep(0.1)
            assert final_task and final_task["status"] == "completed" and final_task["cursor"] == 3, final_task
            # Clean shutdown
            assert call("POST", "/shutdown")[0] == 200
            srv.wait(timeout=10)
        finally:
            if srv.poll() is None:
                srv.kill()
    server.shutdown()
    server.server_close()
    print("PASS: all backend modules, FTS5, health, task queue, and authenticated loopback server")


if __name__ == "__main__":
    test(sys.argv[1:] or [sys.executable, "-I", str(Path(__file__).resolve().parents[1].joinpath("photo.py"))])
