"""Stereo audio timeline renderer. Only compressed formats require FFmpeg."""
from array import array
from datetime import datetime, timezone
import json
import math
import os
from pathlib import Path
import random
import re
import tempfile
import uuid
import wave

from multitrack_engine import _ffmpeg, _inside, _number, _root, _run, source

RATE = 44100
PRESETS = ("sine", "triangle", "square", "pad", "ambient_chord", "lo_fi_beat")


def _volume(item):
    value = _number(item, "volume", 1)
    if value > 2:
        raise ValueError("Invalid volume")
    return value


def _clips(root, project):
    if not isinstance(project, dict) or not isinstance(project.get("tracks"), list):
        raise ValueError("Expected project with tracks")
    for track in project["tracks"]:
        if not isinstance(track, dict) or not isinstance(track.get("clips"), list):
            raise ValueError("Invalid track")
        pan = float(track.get("pan", 0))
        if not -1 <= pan <= 1:
            raise ValueError("Invalid pan")
        gain = _volume(track)
        for clip in track["clips"]:
            if not isinstance(clip, dict):
                raise ValueError("Invalid clip")
            path = None
            if clip.get("kind") == "file":
                path = Path(source(root, clip.get("source_path")))
                if path.suffix.lower() not in (".wav", ".mp3", ".flac", ".m4a", ".ogg"):
                    raise ValueError("Unsupported audio format")
                if _number(clip, "out_sec") <= _number(clip, "in_sec"):
                    raise ValueError("Invalid trim range")
            elif clip.get("kind") == "synth" and clip.get("synth_type") in PRESETS:
                if not (0 < _number(clip, "freq_hz", 261.63) < RATE / 2
                        and 0 < _number(clip, "bpm", 100) <= 1000
                        and _number(clip, "duration_sec") > 0):
                    raise ValueError("Invalid synth settings")
            else:
                raise ValueError("Unknown audio clip or preset")
            start, attack, release = (round(_number(clip, key) * RATE)
                                      for key in ("start_sec", "fade_in_sec", "fade_out_sec"))
            volume = gain * _volume(clip)
            yield track, clip, path, start, attack, release, volume * min(1, 1-pan), volume * min(1, 1+pan)


def save_audio_project(root, project):
    folder = _inside(_root(root), ".moment-audio-projects")
    list(_clips(root, project))
    key = project.get("id") or uuid.uuid4().hex
    if (not isinstance(key, str) or not re.fullmatch(r"[a-zA-Z0-9_-]{1,100}", key)
            or re.fullmatch(r"con|prn|aux|nul|com\d|lpt\d", key, re.I)):
        raise ValueError("Invalid project ID")
    saved = dict(project, id=key, saved_at=datetime.now(timezone.utc).isoformat(timespec="microseconds"))
    folder.mkdir(exist_ok=True)
    tmp = tempfile.NamedTemporaryFile(dir=folder, mode="w", encoding="utf8", delete=False)
    try:
        with tmp:
            json.dump(saved, tmp, ensure_ascii=False, allow_nan=False)
        os.replace(tmp.name, folder / (key + ".json"))
    finally:
        Path(tmp.name).unlink(missing_ok=True)
    return dict(ok=True, id=key, project=saved)


def list_audio_projects(root):
    folder = _inside(_root(root), ".moment-audio-projects")
    projects = []
    for path in folder.glob("*.json"):
        try:
            if path.is_symlink() or not path.is_file():
                continue
            item = json.loads(path.read_text(encoding="utf8"))
            if isinstance(item, dict) and item.get("id") == path.stem:
                projects.append(item)
        except (OSError, ValueError):
            continue
    return sorted(projects, key=lambda p: str(p.get("saved_at", "")), reverse=True)


def _synth(clip, count):
    preset = clip["synth_type"]
    step = float(clip.get("freq_hz", 261.63)) / RATE
    beat = 60 / float(clip.get("bpm", 100))
    noise = random.Random(42)
    sin = math.sin
    for i in range(count):
        phase = step * i
        x = math.tau * phase
        t = i / RATE
        if preset == "sine":
            value = sin(x)
        elif preset == "triangle":
            value = 1 - 4 * abs(phase % 1 - .5)
        elif preset == "square":
            value = .8 if phase % 1 < .5 else -.8
        elif preset == "pad":
            value = (sin(x) + .35 * sin(x * .5)) * min(1, t * 4)
            yield .35 * (value + .55 * sin(x * .996)), .35 * (value + .55 * sin(x * 1.004))
            continue
        elif preset == "ambient_chord":
            value = (sin(x) + sin(x * 1.25) + sin(x * 1.5) + sin(x * 1.875)) * (.18 + .06 * sin(t))
        else:
            kick = t % (2 * beat)
            snare = (t + beat) % (2 * beat)
            value = sin(math.tau * (52 * kick + 2 * (1 - math.exp(-42 * kick)))) * math.exp(-11 * kick)
            value += noise.uniform(-1, 1) * (.45 * math.exp(-23 * snare) + .2 * math.exp(-95 * (t % (beat / 2))))
            value += .25 * sin(x / 4) * math.exp(-4 * (t % beat))
        yield .65 * value, .65 * value


def _convert(args):
    result = _run([_ffmpeg(), "-v", "error", "-nostdin", "-protocol_whitelist", "file", *args])
    if result.returncode:
        raise ValueError(result.stderr[-1500:] or "FFmpeg audio conversion failed")


def _decode(path, clip, temp):
    begin, end = float(clip.get("in_sec", 0)), float(clip["out_sec"])
    if path.suffix.lower() != ".wav":
        decoded = temp / (uuid.uuid4().hex + ".wav")
        _convert(["-ss", str(begin), "-i", str(path), "-t", str(end-begin), "-vn",
                  "-ac", "2", "-ar", str(RATE), "-c:a", "pcm_s16le", str(decoded)])
        path, begin, end = decoded, 0, end-begin
    try:
        with wave.open(str(path), "rb") as wav:
            rate, width, channels = wav.getframerate(), wav.getsampwidth(), wav.getnchannels()
            first = round(begin * rate)
            length = min(wav.getnframes(), round(end * rate)) - first
            if length <= 0:
                raise ValueError("Empty audio range")
            wav.setpos(first)
            raw = wav.readframes(length)
    except (wave.Error, EOFError) as exc:
        raise ValueError("Invalid PCM WAV") from exc
    stride = width * channels
    frames = len(raw) // stride
    scale = 1 << (8 * width - 1)

    def sample(offset):
        if width == 1:
            return (raw[offset] - 128) / 128
        return int.from_bytes(raw[offset:offset+width], "little", signed=True) / scale

    count = round(frames * RATE / rate)

    def samples():
        for i in range(count):
            index, rem = divmod(i * rate, RATE)
            a = index * stride
            b = min(index + 1, frames - 1) * stride
            f = rem / RATE
            left = sample(a) * (1-f) + sample(b) * f
            right = left if channels == 1 else sample(a+width) * (1-f) + sample(b+width) * f
            yield left, right

    return count, samples()


def render_audio_project(root, project, format="wav"):
    folder = _inside(_root(root), "Exports")
    if format not in ("wav", "mp3"):
        raise ValueError("Unsupported export format")
    clips = list(_clips(root, project))
    solo = any(track.get("solo") for track in project["tracks"])
    folder.mkdir(exist_ok=True)
    output = folder / (datetime.now().strftime("moment_audio_%Y%m%d_%H%M%S_%f.") + format)
    with tempfile.TemporaryDirectory(dir=folder) as directory:
        temp = Path(directory)
        streams = []
        total = 0
        for track, clip, path, start, attack, release, left, right in clips:
            if track.get("muted") or (solo and not track.get("solo")):
                continue
            if path:
                count, samples = _decode(path, clip, temp)
            else:
                count = round(float(clip["duration_sec"]) * RATE)
                samples = _synth(clip, count)
            total = max(total, start + count)
            streams.append((start, count, attack, release, left, right, samples))
        if not 0 < total <= (2**32 - 45) // 4:
            raise ValueError("Empty timeline or exceeds WAV size limit")
        wav_path = temp / "mix.wav"
        with wave.open(str(wav_path), "wb") as wav:
            wav.setparams((2, 2, RATE, total, "NONE", "NONE"))
            for pos in range(0, total, 4096):
                stop = min(total, pos + 4096)
                mix = [0.] * (2 * (stop-pos))
                for start, count, attack, release, left, right, samples in streams:
                    for i in range(max(pos, start), min(stop, start + count)):
                        j = i - start
                        fade = min(1, j / attack if attack else 1,
                                   (count-1-j) / release if release else 1)
                        l, r = next(samples)
                        offset = 2 * (i-pos)
                        mix[offset] += l * left * fade
                        mix[offset+1] += r * right * fade
                wav.writeframesraw(array("h", (round(32767 * math.tanh(v)) for v in mix)))
        result = wav_path
        if format == "mp3":
            result = temp / "mix.mp3"
            _convert(["-i", str(wav_path), "-b:a", "192k", str(result)])
        os.replace(result, output)
    return dict(ok=True, output_path=str(output), filename=output.name, duration=total / RATE)
