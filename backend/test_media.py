"""Local fixtures for the packaged worker. Does not contact any external model."""
import base64
import json
import subprocess
import sys
import tempfile
import threading
from http.server import HTTPServer, BaseHTTPRequestHandler
from pathlib import Path

import cv2
import numpy as np
from PIL import Image
from io import BytesIO


class Mock(BaseHTTPRequestHandler):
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
                result = str(len(content)-1)
            elif "Semantic search" in content:
                result = "[1]"
            elif "router" in content:
                result = '{"intent":"project","labels":["demo"]}'
            elif "reviewer" in content:
                result = '["demo","demo"]'
            else:
                assert "sharedLabels" in messages[1]["content"]
                result = '["demo"]'
            value = {"choices":[{"message":{"content":result}}]}
        self.send_response(200)
        self.end_headers()
        self.wfile.write(json.dumps(value).encode())


def test(worker):
    server = HTTPServer(("127.0.0.1",0), Mock)
    threading.Thread(target=server.serve_forever,daemon=True).start()
    url = "http://127.0.0.1:%d/" % server.server_port
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        photo = root/"private-file.png"
        video = root/"private-file.avi"
        audio = root/"private-file.wav"
        audio.write_bytes(b"RIFFtest")
        Image.new("RGBA",(399,211),(99,100,111,128)).save(photo)
        writer=cv2.VideoWriter(str(video),cv2.VideoWriter_fourcc(*"MJPG"),10,(64,64))
        for i in range(20):
            writer.write(np.full((64,64,3),i*10,np.uint8))
        writer.release()
        def run(mode,paths):
            files=[dict(path=str(p),name="demo",tags=[],kind="video" if p==video else "photo") for p in paths]
            payload=dict(mode=mode,task="media",model="mock",files=files,query="demo",url=url+("transcriptions" if mode=="audio" else "chat"))
            if mode=="sort":
                payload.update(task="sort",instruction="demo",files=[dict(name=f["name"],kind=f["kind"]) for f in files])
            return json.loads(subprocess.check_output(worker+["ai"],input=json.dumps(payload).encode()+b"\n",timeout=40))
        assert len(run("duplicates",[photo,photo,video]))==2
        assert run("faces",[photo])==[]
        assert run("audio",[audio])==[[0,"sample"]]
        assert run("vision",[photo,video])==[[0,"1"],[1,"4"]]
        assert run("search",[photo,video])[0][0]==1
        assert run("sort",[photo,video])==["demo","demo"]
        raw=subprocess.check_output(worker+["upscale"],input=photo.read_bytes(),timeout=60)
        image=Image.open(BytesIO(raw))
        assert image.size==(798,422) and image.getpixel((20,10))[3]==128
        # Offline local semantic search (no external URL)
        offline_payload=dict(mode="search",task="media",model="",files=[
            dict(path=str(photo),name="海边日落",tags=["旅行"],kind="photo"),
            dict(path=str(video),name="会议录像",tags=["工作"],kind="video"),
        ],query="海边 照片",url=None)
        offline_res=json.loads(subprocess.check_output(worker+["ai"],input=json.dumps(offline_payload).encode()+b"\n",timeout=40))
        assert offline_res and offline_res[0][0]==0
        # Persistent daemon mode (serve): ping + palette + upscale progress + quit
        import struct
        proc=subprocess.Popen(worker+["serve"],stdin=subprocess.PIPE,stdout=subprocess.PIPE)
        try:
            def rpc(op,path=None,payload=b""):
                hdr=json.dumps(dict(op=op,path=path,payload_len=len(payload))).encode("utf-8")
                proc.stdin.write(struct.pack("<I",len(hdr))+hdr+payload)
                proc.stdin.flush()
                progress=[]
                while True:
                    frame_hdr=proc.stdout.read(5)
                    assert len(frame_hdr)==5
                    status,length=struct.unpack("<BI",frame_hdr)
                    body=proc.stdout.read(length) if length else b""
                    if status==2:
                        progress.append(json.loads(body.decode("utf-8")))
                        continue
                    assert status==0, body.decode("utf-8",errors="replace")
                    return body,progress
            assert rpc("ping")[0]==b"pong"
            pal,_=rpc("palette",str(photo))
            assert pal.startswith(b"#")
            up_bytes,prog=rpc("upscale",None,photo.read_bytes())
            assert len(prog)>=1 and Image.open(BytesIO(up_bytes)).size==(798,422)
            rpc("quit")
            proc.wait(timeout=10)
        finally:
            if proc.poll() is None:
                proc.kill()
    server.shutdown()
    server.server_close()
    print("PASS: duplicate, face scan, audio, video, photo, search, offline search, daemon serve, routing, review, tiled 2x and alpha")


if __name__=="__main__":
    test(sys.argv[1:] or [sys.executable,"-I",str(Path(__file__).with_name("photo.py"))])
