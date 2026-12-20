"""Multi-track timeline storage and local FFmpeg rendering."""
from datetime import datetime
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import uuid


def _ffmpeg():
    exe = shutil.which("ffmpeg")
    if exe:
        return exe
    try:
        import imageio_ffmpeg
        return imageio_ffmpeg.get_ffmpeg_exe()
    except (ImportError, RuntimeError, OSError) as exc:
        raise ValueError("请安装 FFmpeg 并加入 PATH，或安装 imageio-ffmpeg。") from exc


def _run(args):
    return subprocess.run(args, timeout=300, capture_output=True, stdin=subprocess.DEVNULL,
                          encoding="utf-8", errors="replace",
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))


def _root(root):
    if not isinstance(root, str) or not Path(root).is_absolute() or not Path(root).is_dir():
        raise ValueError("Invalid library directory")
    return Path(root).resolve()


def _inside(root, name):
    if not isinstance(name, str) or not name.strip() or ".." in Path(name).parts:
        raise ValueError("Invalid library path")
    path = (root / name).resolve()
    if not path.is_relative_to(root):
        raise ValueError("Path outside library")
    return path


def source(root, name):
    path = _inside(_root(root), name)
    if not path.is_file():
        raise ValueError("Media file not found")
    return str(path)


def probe_media(path: str) -> dict:
    path = str(Path(path).resolve())
    if not Path(path).is_file():
        raise ValueError("Media file not found")
    # FFmpeg reports input metadata on stderr and exits nonzero without an output.
    info = _run([_ffmpeg(), "-hide_banner", "-protocol_whitelist", "file", "-i", path]).stderr
    time = re.search(r"Duration: (\d+):(\d+):([\d.]+)", info)
    video = re.search(r"Stream #.*?Video:.*?\b([1-9]\d*)x([1-9]\d*)\b(.*)", info)
    audio = bool(re.search(r"Stream #.*?Audio:", info))
    if not (video or audio):
        raise ValueError("Cannot read media file")
    rate = video and re.search(r"([\d.]+) fps", video[3])
    return dict(ok=True, path=path, has_audio=audio,
                duration=int(time[1])*3600 + int(time[2])*60 + float(time[3]) if time else 0,
                width=int(video[1]) if video else 0, height=int(video[2]) if video else 0,
                fps=float(rate[1]) if rate else 0)


def _number(data, key, default=0):
    value = float(data.get(key, default))
    if not math.isfinite(value) or value < 0:
        raise ValueError("Invalid " + key)
    return value


def _clips(root, project):
    if not isinstance(project, dict) or not isinstance(project.get("tracks"), list):
        raise ValueError("Expected project with tracks")
    layer = 0
    for track in project["tracks"]:
        if not isinstance(track, dict) or not isinstance(track.get("clips"), list):
            raise ValueError("Invalid track")
        kind = track.get("type")
        if kind not in ("video", "audio", "text"):
            raise ValueError("Invalid track type")
        layer += kind == "video"
        for clip in track["clips"]:
            if not isinstance(clip, dict):
                raise ValueError("Invalid clip")
            start = _number(clip, "start_sec")
            path = None
            if kind == "text":
                length = _number(clip, "duration_sec")
                if "source_path" in clip:
                    source(root, clip["source_path"])
            else:
                path = source(root, clip.get("source_path"))
                length = _number(clip, "out_sec") - _number(clip, "in_sec")
            if length <= 0 or not math.isfinite(start + length):
                raise ValueError("Invalid clip duration")
            yield kind, layer, track.get("muted"), clip, path, start, start + length


def save_project(root: str, project: dict) -> dict:
    folder = _inside(_root(root), ".moment-timelines")
    list(_clips(root, project))
    key = project.get("id") or uuid.uuid4().hex
    if (not isinstance(key, str) or not re.fullmatch(r"[a-zA-Z0-9_-]{1,100}", key)
            or re.fullmatch(r"con|prn|aux|nul|com\d|lpt\d", key, re.I)):
        raise ValueError("Invalid project ID")
    project = dict(project, id=key)
    folder.mkdir(exist_ok=True)
    tmp = tempfile.NamedTemporaryFile(dir=folder, mode="w", encoding="utf8", delete=False)
    try:
        with tmp:
            json.dump(project, tmp, ensure_ascii=False, allow_nan=False)
        os.replace(tmp.name, folder / (key + ".json"))
    finally:
        Path(tmp.name).unlink(missing_ok=True)
    return dict(ok=True, id=key, project=project)


def list_projects(root: str) -> list[dict]:
    folder = _inside(_root(root), ".moment-timelines")
    projects = []
    for path in sorted(folder.glob("*.json")):
        try:
            if path.is_symlink() or not path.is_file():
                continue
            project = json.loads(path.read_text(encoding="utf8"))
            if isinstance(project, dict) and project.get("id") == path.stem:
                projects.append(project)
        except (OSError, ValueError):
            continue
    return projects


_EFFECTS = {"none": "", "bw": ",hue=s=0", "warm": ",colorbalance=rs=.12:bs=-.1",
            "cinema": ",eq=contrast=1.12:saturation=.8", "vivid": ",eq=saturation=1.5"}


def _escape(text):
    # Escape the drawtext option first, then the filtergraph parser.
    text = re.sub(r"([\\':])", r"\\\1", text)
    return re.sub(r"([\\',;\[\]])", r"\\\1", text)


def build_ffmpeg_command(project: dict, output_path: str, ffmpeg_exe: str) -> list[str]:
    output = Path(output_path).absolute()
    root = project.get("root") or str(output.parent.parent if output.parent.name == "Exports" else output.parent)
    clips = list(_clips(root, project))
    if not clips:
        raise ValueError("Empty timeline")
    total = max(row[-1] for row in clips)
    w, h = (max(160, min(3840, int(_number(project, k, d)))) for k, d in (("width", 1280), ("height", 720)))
    fps = max(1, min(60, _number(project, "fps", 30)))
    if min(w, h) < 2 or w % 2 or h % 2 or not fps:
        raise ValueError("Expected even dimensions and positive fps")
    args = [ffmpeg_exe, "-nostdin", "-v", "error", "-n"]
    graph = [f"color=c=black:s={w}x{h}:d={total}:r={fps}[base]"]
    base, audio, metadata = "base", [], {}
    index = 0
    for n, (kind, layer, muted, clip, path, start, end) in enumerate(
            sorted(clips, key=lambda row: row[0] == "text")):
        enable = f"enable='between(t,{start},{end})'"
        if kind == "text":
            text = clip.get("text", "")
            if not text.strip() or muted:
                continue
            color = clip.get("color", "white")
            if not re.fullmatch(r"#[0-9a-fA-F]{6,8}|[a-zA-Z]+", color):
                raise ValueError("Invalid text color")
            size = int(_number(clip, "font_size", 42))
            graph.append(f"[{base}]drawtext=text={_escape(text)}:expansion=none:fontsize={size}:"
                         f"fontcolor={color}:x=(w-text_w)/2:y=h*.85-text_h/2:{enable}[v{n}]")
            base = f"v{n}"
            continue
        if kind == "audio" and muted:
            continue
        args.extend(["-protocol_whitelist", "file", "-i", path])
        i = index
        index += 1
        trim = f"start={_number(clip, 'in_sec')}:end={_number(clip, 'out_sec')}"
        if kind == "video":
            x, y = (w, h) if layer == 1 else (max(2, w//6*2), max(2, h//6*2))
            effect = _EFFECTS.get(clip.get("filter"), "")
            alpha = min(1, _number(clip, "opacity", 1))
            graph.append(f"[{i}:v]trim={trim},setpts=PTS-STARTPTS+{start}/TB,"
                         f"scale={x}:{y}:force_original_aspect_ratio=decrease,"
                         f"pad={x}:{y}:(ow-iw)/2:(oh-ih)/2,setsar=1{effect},"
                         f"format=rgba,colorchannelmixer=aa={alpha}[p{n}]")
            graph.append(f"[{base}][p{n}]overlay=eof_action=pass:x=W-w:y=H-h:{enable}[v{n}]")
            base = f"v{n}"
            if not muted and path not in metadata:
                metadata[path] = probe_media(path)
        if not muted and (kind == "audio" or metadata[path]["has_audio"]):
            graph.append(f"[{i}:a]atrim={trim},asetpts=PTS-STARTPTS,"
                         f"adelay={round(start*1000)}:all=1,volume={_number(clip, 'volume', 1)}[a{n}]")
            audio.append(f"[a{n}]")
    if audio:
        graph.append("".join(audio) + f"amix=inputs={len(audio)}:normalize=0[mix]")
    args.extend(["-filter_complex", ";".join(graph), "-map", f"[{base}]"])
    if audio:
        args.extend(["-map", "[mix]", "-c:a", "aac"])
    return args + ["-c:v", "libx264", "-pix_fmt", "yuv420p", "-t", str(total), str(output)]


def render_timeline(root: str, project: dict) -> dict:
    folder = _inside(_root(root), "Exports")
    folder.mkdir(exist_ok=True)
    output = folder / datetime.now().strftime("moment_edit_%Y%m%d_%H%M%S_%f.mp4")
    with tempfile.TemporaryDirectory(dir=folder) as temp:
        tmp = Path(temp) / output.name
        args = build_ffmpeg_command(dict(project, root=root), str(tmp), _ffmpeg())
        result = _run(args)
        if result.returncode:
            raise ValueError(result.stderr[-1500:] or "FFmpeg export failed")
        os.replace(tmp, output)
    return dict(ok=True, output_path=str(output), filename=output.name, duration=float(args[-2]))
