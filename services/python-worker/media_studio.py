"""Local PCM mixing and frame-based video editing."""
import sys
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import wave
from contextlib import contextmanager



@contextmanager
def _output(path):
    target = Path(path)
    target.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=target.parent) as folder:
        tmp = Path(folder) / ("render" + target.suffix)
        yield tmp
        if not tmp.stat().st_size:
            raise ValueError("导出文件为空")
        os.replace(tmp, target)


def _run(tool, *args):
    exe = shutil.which(tool)
    if not exe:
        raise ValueError("非 WAV 音频需要本机安装 ffmpeg，或先转换为 WAV 格式")
    proc = subprocess.run([exe, "-v", "error", *args], capture_output=True,
                          stdin=subprocess.DEVNULL, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if proc.returncode:
        raise ValueError(proc.stderr.decode(errors="replace") or "媒体处理失败")
    return proc.stdout


def probe_audio(path):
    path = str(path)
    if Path(path).suffix.lower() == ".wav":
        with wave.open(path, "rb") as src:
            rate, channels = src.getframerate(), src.getnchannels()
            duration = src.getnframes() / rate
    elif shutil.which("ffprobe"):
        info = json.loads(_run("ffprobe", "-select_streams", "a:0", "-show_entries",
                               "stream=channels,sample_rate,duration:format=duration", "-of", "json", path))
        if not info["streams"]:
            raise ValueError("没有音轨")
        stream = info["streams"][0]
        rate, channels = int(stream["sample_rate"]), stream["channels"]
        duration = float(stream.get("duration", info["format"].get("duration")))
    elif sys.platform == "win32":
        import win_audio
        samples, rate, channels = win_audio.decode_audio_mf(path)
        duration = len(samples) / float(rate) if rate else 0.0
    else:
        with tempfile.TemporaryDirectory() as folder:
            wav = Path(folder) / "decoded.wav"
            _run("ffmpeg", "-i", path, "-vn", "-acodec", "pcm_s16le", str(wav))
            return dict(probe_audio(wav), path=path)
    return dict(path=path, duration_sec=duration, sample_rate=rate, channels=channels)


def _decode(path, rate, *, all_channels=False):
    import numpy as np
    if Path(path).suffix.lower() != ".wav":
        if shutil.which("ffmpeg"):
            raw = _run("ffmpeg", "-i", str(path), "-vn", "-ac", "2", "-ar", str(rate), "-f", "f32le", "-")
            return np.frombuffer(raw, "<f4").reshape(-1, 2).copy()
        if sys.platform == "win32":
            import win_audio
            samples, hz, _ = win_audio.decode_audio_mf(path)
            if not all_channels and samples.shape[1] > 2:
                samples = samples[:, :2]
            if hz != rate and len(samples):
                x = np.arange(round(len(samples) * rate / hz)) * hz / rate
                grid = np.arange(len(samples))
                samples = np.column_stack([np.interp(x, grid, c) for c in samples.T]).astype(np.float32)
            return samples
        raw = _run("ffmpeg", "-i", str(path), "-vn", "-ac", "2", "-ar", str(rate), "-f", "f32le", "-")
        return np.frombuffer(raw, "<f4").reshape(-1, 2).copy()
    with wave.open(str(path), "rb") as src:
        width, channels, hz = src.getsampwidth(), src.getnchannels(), src.getframerate()
        raw = src.readframes(src.getnframes())
    if width == 3:
        b = np.frombuffer(raw, "u1").reshape(-1, 3).astype(np.int32)
        pcm = (b[:, 0] | b[:, 1] << 8 | b[:, 2] << 16) << 8 >> 8
    elif width == 1:
        pcm = np.frombuffer(raw, "u1").astype(np.int16) - 128
    else:
        pcm = np.frombuffer(raw, {2: "<i2", 4: "<i4"}[width])
    samples = pcm.astype(np.float32).reshape(-1, channels) / float(2 ** (8 * width - 1))
    if not all_channels:
        samples = samples[:, :2]
    if hz != rate and len(samples):
        x = np.arange(round(len(samples) * rate / hz)) * hz / rate
        grid = np.arange(len(samples))
        samples = np.column_stack([np.interp(x, grid, c) for c in samples.T]).astype(np.float32)
    return samples  # Mono broadcasts to both channels during mixing.


def _peaks(samples, buckets):
    import numpy as np
    buckets = min(256, max(16, int(buckets)))
    return [round(float(np.abs(part).max(initial=0)), 3)
            for part in np.array_split(samples, buckets)]


def audio_waveform(path, buckets=96):
    if Path(path).suffix.lower() != ".wav":
        if shutil.which("ffmpeg"):
            with tempfile.TemporaryDirectory() as folder:
                wav = Path(folder) / "decoded.wav"
                _run("ffmpeg", "-i", str(path), "-map", "0:a:0", "-acodec", "pcm_s16le", str(wav))
                return dict(audio_waveform(wav, buckets), path=str(path))
        if sys.platform == "win32":
            import win_audio
            samples, rate, channels = win_audio.decode_audio_mf(path)
            duration = len(samples) / float(rate) if rate else 0.0
            return dict(path=str(path), duration_sec=duration, sample_rate=rate, channels=channels, peaks=_peaks(samples, buckets))
    meta = probe_audio(path)
    samples = _decode(path, meta["sample_rate"], all_channels=True)
    return dict(meta, peaks=_peaks(samples, buckets))


def synthesize_audio(tracks, mode="mix", output_path="output.wav", sample_rate=44100, normalize=True):
    import numpy as np
    rate = int(sample_rate)
    if not tracks or mode not in ("mix", "concat") or rate <= 0:
        raise ValueError("请检查音轨、合成模式和采样率")
    parts, length = [], 0
    for track in tracks:
        def frames(key):
            return max(0, round(float(track.get(key, 0)) * rate))

        samples = _decode(track["path"], rate)
        samples = samples[frames("trim_start"):frames("trim_end") or None]
        if not len(samples):
            raise ValueError("音轨裁剪区间为空")
        samples *= float(track.get("volume", 1))
        for key, view in (("fade_in", samples), ("fade_out", samples[::-1])):
            n = min(len(samples), frames(key))
            if n:
                view[:n] *= np.linspace(0, 1, n, dtype=np.float32)[:, None]
        offset = frames("delay_sec") + (length if mode == "concat" else 0)
        parts.append((offset, samples))
        length = max(length, offset + len(samples))
    mixed = np.zeros((length, 2), np.float32)
    for offset, samples in parts:
        mixed[offset:offset + len(samples)] += samples
    del parts, samples, view
    if normalize:
        peak = max(abs(mixed.min()), abs(mixed.max()))
        if peak:
            mixed /= peak
    with _output(output_path) as tmp:
        with wave.open(str(tmp), "wb") as out:
            out.setparams((2, 2, rate, 0, "NONE", "not compressed"))
            for start in range(0, length, 65536):
                block = mixed[start:start + 65536]
                block *= 32768
                np.rint(block, out=block)
                np.clip(block, -32768, 32767, out=block)
                out.writeframesraw(block.astype("<i2").tobytes())
                block /= 32768
    return dict(ok=True, output_path=str(output_path), duration_sec=length / rate,
                sample_rate=rate, channels=2, size_bytes=os.path.getsize(output_path),
                peaks=_peaks(mixed, 64))


@contextmanager
def _capture(path):
    import cv2
    cap = cv2.VideoCapture(str(path))
    try:
        if not cap.isOpened():
            raise ValueError(f"无法打开视频 {path}")
        yield cap
    finally:
        cap.release()


def probe_video(path):
    import cv2
    with _capture(path) as cap:
        fps = cap.get(cv2.CAP_PROP_FPS)
        count = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
        width = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
        height = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
        if min(width, height, count, fps) <= 0 or not math.isfinite(fps):
            raise ValueError("无法读取视频参数")
        return dict(path=str(path), width=width, height=height, fps=fps,
                    frame_count=count, duration_sec=count / fps)


def _fit(frame, width, height):
    import cv2
    h, w = frame.shape[:2]
    scale = min(width / w, height / h)
    nw, nh = max(1, round(w * scale)), max(1, round(h * scale))
    if (nw, nh) != (w, h):
        frame = cv2.resize(frame, (nw, nh), interpolation=cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR)
    dx, dy = width - nw, height - nh
    if dx or dy:
        frame = cv2.copyMakeBorder(frame, dy//2, dy-dy//2, dx//2, dx-dx//2, cv2.BORDER_CONSTANT)
    return frame


def edit_video(clips, output_path, resolution="original", fps=0, brightness=0.0,
               contrast=0.0, audio_path="", mute_original=False):
    import cv2
    import numpy as np
    if not clips:
        raise ValueError("请选择视频片段")
    first = probe_video(clips[0]["path"])
    fps = float(fps) or first["fps"]
    heights = {"original": first["height"], "480p": 480, "720p": 720, "1080p": 1080}
    if resolution not in heights or not math.isfinite(fps) or fps <= 0:
        raise ValueError("分辨率或帧率无效")
    height = max(2, heights[resolution] // 2 * 2)
    width = max(2, round(first["width"] * height / first["height"] / 2) * 2)
    codec = {".avi": "MJPG", ".mp4": "mp4v"}.get(Path(output_path).suffix.lower())
    if not codec:
        raise ValueError("视频输出格式仅支持 MP4 或 AVI")
    gain = 1 + np.clip(float(contrast), -100, 100) / 100
    bias = np.clip(float(brightness), -100, 100) * 2.55
    lut = np.clip((np.arange(256) - 127.5) * gain + 127.5 + bias, 0, 255).round().astype("uint8")
    total, muxed = 0, False
    segments = []
    with _output(output_path) as tmp:
        writer = cv2.VideoWriter(str(tmp), cv2.VideoWriter_fourcc(*codec), fps, (width, height))
        try:
            if not writer.isOpened():
                raise ValueError("无法创建视频，请尝试 AVI 格式")
            for clip in clips:
                info = probe_video(clip["path"])
                hz = info["fps"]
                start = max(0, float(clip.get("start_sec", 0)))
                end = float(clip.get("end_sec", 0))
                end = min(end, info["duration_sec"]) if end > 0 else info["duration_sec"]
                speed = float(np.clip(float(clip.get("speed", 1)), .25, 4))
                if end <= start:
                    raise ValueError("视频裁剪区间为空")
                with _capture(info["path"]) as cap:
                    index = int(start * hz)
                    if index and not cap.set(cv2.CAP_PROP_POS_FRAMES, index):
                        raise ValueError("无法定位视频起始帧")
                    previous = -1
                    frames = max(1, round((end - start) * fps / speed))
                    segments.append((info["path"], start, speed, frames / fps))
                    for i in range(frames):
                        target = min(info["frame_count"] - 1, int((start + i * speed / fps) * hz + 1e-8))
                        if target != previous:
                            while index < target:
                                if not cap.grab():
                                    raise ValueError("视频读取失败")
                                index += 1
                            ok, frame = cap.read()
                            if not ok:
                                raise ValueError("视频解码失败")
                            index += 1
                            previous = target
                            frame = _fit(cv2.LUT(frame, lut), width, height)
                        writer.write(frame)
                        total += 1
        finally:
            writer.release()
        # OpenCV emits silent frames. External audio replaces the source soundtrack.
        if not mute_original and not audio_path and shutil.which("ffmpeg"):
            muxed = _restore_audio(tmp, segments, codec)
        if audio_path and shutil.which("ffmpeg"):
            dest = tmp.with_name("mux" + tmp.suffix)
            try:
                _run("ffmpeg", "-i", str(tmp), "-i", str(audio_path), "-map", "0:v:0",
                     "-map", "1:a:0", "-c:v", "copy", "-c:a", "aac" if codec == "mp4v" else "pcm_s16le",
                     "-t", str(total / fps), str(dest))
                os.replace(dest, tmp)
                muxed = True
            except (ValueError, OSError):
                pass
    return dict(ok=True, output_path=str(output_path), width=width, height=height,
                fps=fps, duration_sec=total / fps, size_bytes=os.path.getsize(output_path),
                audio_muxed=muxed)


def _restore_audio(tmp, segments, codec):
    # Match each audio segment to the actual rounded video frame duration.
    inputs, filters = [], []
    has_audio = False
    for i, (path, start, speed, duration) in enumerate(segments):
        if shutil.which("ffprobe"):
            sound = bool(_run("ffprobe", "-select_streams", "a:0", "-show_entries",
                              "stream=index", "-of", "csv=p=0", path).strip())
        else:
            try:
                _run("ffmpeg", "-i", path, "-map", "0:a:0", "-t", "0", "-f", "null", "-")
                sound = True
            except ValueError:
                sound = False
        if sound:
            has_audio = True
            inputs.extend(["-ss", str(start), "-t", str(duration * speed), "-i", path])
            source = f"[{i+1}:a:0]atempo={math.sqrt(speed)},atempo={math.sqrt(speed)},apad"
        else:
            inputs.extend(["-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo"])
            source = f"[{i+1}:a:0]anull"
        filters.append(f"{source},atrim=duration={duration},asetpts=PTS-STARTPTS[a{i}]")
    if not has_audio:
        return False
    labels = "".join(f"[a{i}]" for i in range(len(segments)))
    filters.append(f"{labels}concat=n={len(segments)}:v=0:a=1[out]")
    dest = tmp.with_name("mux" + tmp.suffix)
    _run("ffmpeg", "-i", str(tmp), *inputs, "-filter_complex", ";".join(filters),
         "-map", "0:v:0", "-map", "[out]", "-c:v", "copy", "-c:a",
         "aac" if codec == "mp4v" else "pcm_s16le", str(dest))
    os.replace(dest, tmp)
    return True
