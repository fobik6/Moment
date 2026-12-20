import http.client
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import wave
from unittest.mock import patch

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import media_studio as studio


def read_pcm(path):
    with wave.open(str(path), "rb") as src:
        assert src.getnchannels() == 2 and src.getsampwidth() == 2
        return np.frombuffer(src.readframes(src.getnframes()), "<i2").reshape(-1, 2)


def test():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        wav = str(root / "音轨.wav")
        with wave.open(wav, "wb") as out:
            out.setparams((1, 2, 8000, 0, "NONE", "not compressed"))
            out.writeframes(np.full(8000, 10000, "<i2").tobytes())
        meta = studio.probe_audio(wav)
        with patch.object(studio.shutil, "which", return_value=None):
            expected = dict(meta, peaks=[0.305] * 96)
            assert studio.audio_waveform(wav) == expected
            assert len(studio.audio_waveform(wav, 1)["peaks"]) == 16
            assert len(studio.audio_waveform(wav, 999)["peaks"]) == 256
        if studio.shutil.which("ffmpeg"):
            flac = str(root / "test.flac")
            studio._run("ffmpeg", "-i", wav, flac)
            assert studio.audio_waveform(flac) == dict(expected, path=flac)
        assert meta == dict(path=wav, sample_rate=8000, duration_sec=1, channels=1)
        track = dict(path=wav, trim_start=.2, trim_end=.7, fade_in=.1, fade_out=.1, volume=.5)
        audio = dict(tracks=[track, dict(path=wav, delay_sec=.25)], sample_rate=16000,
                     normalize=False, output_path=str(root / "mixed.wav"))
        result = studio.synthesize_audio(**audio)
        pcm = read_pcm(result["output_path"])
        assert result["duration_sec"] == 1.25 and len(pcm) == 20000
        assert np.array_equal(pcm[:, 0], pcm[:, 1])
        assert pcm[[0, 1600, 4000, 7999], 0].tolist() == [0, 5000, 15000, 10000]
        audio.update(mode="concat", normalize=True)
        result = studio.synthesize_audio(**audio)
        pcm = read_pcm(result["output_path"])
        assert result["duration_sec"] == 1.75 and pcm.max() == 32767
        assert not pcm[7999:12000].any()
        assert result["peaks"] == studio.audio_waveform(result["output_path"], 64)["peaks"]
        assert min(result["peaks"]) == 0 and max(result["peaks"]) == 1
        src = str(root / "片段.avi")
        writer = cv2.VideoWriter(src, cv2.VideoWriter_fourcc(*"MJPG"), 10, (160, 120))
        assert writer.isOpened()
        for i in range(20):
            writer.write(np.full((120, 160, 3), 60 + i * 5, np.uint8))
        writer.release()
        info = studio.probe_video(src)
        assert info["frame_count"] == 20 and info["duration_sec"] == 2
        video = dict(clips=[dict(path=src, start_sec=.4, end_sec=1.4, speed=2),
                            dict(path=src, start_sec=1.5, speed=.5)],
                     resolution="480p", brightness=10, contrast=50,
                     output_path=str(root / "edited.avi"), audio_path=wav)
        with patch.object(studio.shutil, "which", return_value=None):
            result = studio.edit_video(**video)
            assert not result["audio_muxed"]
            try:
                studio.probe_audio("missing.mp3")
            except ValueError as exc:
                assert "无法打开" in str(exc) or "ffmpeg" in str(exc)
            else:
                raise AssertionError("Expected missing decoder error")
        info = studio.probe_video(result["output_path"])
        assert (info["width"], info["height"], info["frame_count"]) == (640, 480, 15)
        cap = cv2.VideoCapture(result["output_path"])
        try:
            levels = [cap.read()[1].mean() for _ in range(15)]
            np.testing.assert_allclose(levels[:7], [82, 97, 112, 127, 142, 164, 164], atol=4)
        finally:
            cap.release()
        video.update(output_path=str(root / "http.mp4"), fps=20)
        check_http(wav, src, audio, video)


def check_http(wav, src, audio, video):
    server = subprocess.Popen([sys.executable, str(Path(__file__).resolve().parents[1].joinpath("local_server.py"))],
                              stdout=subprocess.PIPE)
    try:
        hello = json.loads(server.stdout.readline())

        def request(endpoint, data=None, authorized=True):
            conn = http.client.HTTPConnection("127.0.0.1", hello["port"], timeout=30)
            try:
                headers = {"X-Moment-Token": hello["token"]} if authorized else {}
                if data is None:
                    conn.request("GET", endpoint, headers=headers)
                else:
                    conn.request("POST", endpoint, json.dumps(data), headers)
                response = conn.getresponse()
                body = response.read()
                assert response.status == (200 if authorized else 401), body
                if authorized:
                    return json.loads(body)
            finally:
                conn.close()

        for route in ("audio/probe", "audio/waveform", "audio/synthesize", "video/probe", "video/edit"):
            request("/media/" + route, {}, False)
        assert request("/media/audio/probe", dict(path=wav))["sample_rate"] == 8000
        assert request("/media/audio/waveform", dict(path=wav, buckets="32")) == studio.audio_waveform(wav, 32)
        result = request("/media/audio/synthesize", audio)
        assert result["duration_sec"] == 1.75 and len(result["peaks"]) == 64
        assert request("/media/video/probe", dict(path=src))["frame_count"] == 20
        assert request("/media/video/edit", video)["duration_sec"] == 1.5
        assert studio.probe_video(video["output_path"])["frame_count"] == 30
        request("/shutdown", {})
        assert server.wait(timeout=10) == 0
    finally:
        if server.poll() is None:
            server.kill()
            server.wait()
        server.stdout.close()


if __name__ == "__main__":
    test()
    print("PASS: audio, video and authenticated studio endpoints")
