"""Local lyric discovery, timing and editing."""
import math
import os
from pathlib import Path
import re
import tempfile

from catalog_store import CatalogStore
import doc_classifier
import doc_index
import media_studio

STAMP = re.compile(r"\[(\d{1,6}):([0-5]\d(?:\.\d{1,3})?)\]")
LIMIT = 4 * 1024 * 1024


def parse_lrc(raw_text, duration=0.0):
    entries = []
    for line in raw_text.lstrip("\ufeff").splitlines():
        stamps = STAMP.findall(line)
        text = STAMP.sub("", line).strip()
        if text:
            entries.extend((int(m)*60 + float(s), text) for m, s in stamps)
    entries.sort(key=lambda pair: pair[0])
    lines = []
    end = duration
    for i in reversed(range(len(entries))):
        start, text = entries[i]
        if i == len(entries)-1:
            end = duration if duration > start else start + 5
        elif entries[i+1][0] > start:
            end = entries[i+1][0]
        lines.append(dict(time=start, end=end, text=text, energy=(.72, .55, .85, .65, 1, .6, .8, .45)[i % 8]))
    return lines[::-1]


def _timed(text, duration):
    parsed = parse_lrc(text, duration)
    if parsed:
        return parsed
    words = [s.strip() for s in text.splitlines() if s.strip() and not re.fullmatch(r"\[\w+:.*\]", s.strip())]
    raw = []
    for i, word in enumerate(words):
        minutes, ticks = divmod(int(i * duration * 100 / len(words)), 6000)
        raw.append(f"[{minutes:02}:{ticks//100:02}.{ticks%100:02}]{word}")
    return parse_lrc("\n".join(raw), duration)


def generate_timed_lyrics(title, artist, duration):
    title = " ".join(title.split()) or "无名的歌"
    voice = " ".join((artist or "").split()) or "你"
    return _timed(f"""天桥下，雨落得很轻
末班车划过一排街灯
{voice}的声音从耳机里传来
我又听见那一年夏天

慢一点，慢一点
让风追上单车的后轮
唱到《{title}》这一句
整条街都亮了起来

旧车票夹在哪一页
那家小店还开到几点
玻璃窗上写过的名字
呵一口气又浮现

慢一点，慢一点
让风追上单车的后轮
唱到《{title}》这一句
整条街都亮了起来

雨停在回家的路口
天边有一颗星没睡
我把最后一句轻轻哼完
留给明天的你来接""", duration if duration > 0 else 180)


def _embedded(path):
    # Bound reads even for large audio files. WAV may contain an ID3 chunk.
    with path.open("rb") as stream:
        data = stream.read(LIMIT)
        if path.suffix.lower() == ".m4a" and path.stat().st_size > LIMIT:
            stream.seek(-LIMIT, 2)
            data += stream.read()
    pos = data.find(b"USLT")
    if pos >= 0 and pos + 14 <= len(data):
        size = data[pos+4:pos+8]
        length = int.from_bytes(size, "big")
        if data.startswith(b"ID3\x04"):
            length = sum(v << (7*(3-i)) for i, v in enumerate(size))
        frame = data[pos+10:pos+10+length]
        if len(frame) >= 4 and frame[0] <= 3:
            codec = ("latin1", "utf-16", "utf-16-be", "utf8")[frame[0]]
            decoded = frame[4:].decode(codec, errors="replace")
            return decoded.partition("\0")[2].strip("\ufeff\0")
    # Vorbis comments use a little-endian field length. MP4 uses a nested data atom.
    match = re.search(rb"(?i)(?:UNSYNCED)?LYRICS=", data)
    if match and match.start() >= 4:
        size = int.from_bytes(data[match.start()-4:match.start()], "little")
        if len(match[0]) < size <= len(data)-match.start():
            return data[match.end():match.start()+size].decode("utf8", "replace")
    pos = data.find(b"\xa9lyr")
    if pos >= 0 and data[pos+8:pos+12] == b"data":
        size = int.from_bytes(data[pos+4:pos+8], "big")
        if 16 < size <= len(data)-pos-4:
            return data[pos+20:pos+4+size].decode("utf8", "replace")
    return ""


def _read(path):
    if path.stat().st_size > LIMIT:
        return ""
    data = path.read_bytes()
    return data.decode("utf-16" if data.startswith((b"\xff\xfe", b"\xfe\xff")) else "utf-8-sig", "replace")


def _discover(path, duration):
    for ext in (".lrc", ".txt"):
        side = path.with_suffix(ext)
        if side != path and side.is_file() and side.resolve().parent == path.parent:
            lines = _timed(_read(side), duration)
            if lines:
                return "sidecar", lines
    if not path.is_file():
        return "", []
    if doc_classifier.classify_media_kind(path) == "audio":
        return "embedded", _timed(_embedded(path), duration)
    text = _read(path) if path.suffix.lower() in (".lrc", ".txt", ".md") else doc_index.extract_text(path)
    return "document", _timed(text, duration)


def extract_lyrics_from_file(path, duration=180):
    return _discover(Path(path).resolve(), duration if duration > 0 else 180)[1]


def _track(root, track_id):
    if not root or not isinstance(root, (str, Path)) or not Path(root).is_dir():
        raise ValueError("Invalid library")
    if not isinstance(track_id, str) or not re.fullmatch(r"[a-zA-Z0-9_-]{1,128}", track_id):
        raise ValueError("Invalid track id")
    root = Path(root).resolve()
    saved = root / ".moment-lyrics" / (track_id + ".lrc")
    if saved.resolve() != saved or re.fullmatch(r"(?i:con|prn|aux|nul|com[0-9]|lpt[0-9])", track_id):
        raise ValueError("Invalid lyrics path")
    store = CatalogStore(root)
    for kind, filename in (("music", "music-library.xml"), ("media", "library.xml")):
        records = store._read_collection_xml(kind, filename)
        if records is None:
            continue
        for item in records:
            if item.findtext("Id") != track_id:
                continue
            path = (root / item.findtext("File", "")).resolve()
            if path.parent != root or doc_classifier.classify_media_kind(path) not in ("audio", "document"):
                raise ValueError("Invalid track file")
            return saved, path, item.findtext("Name") or path.stem, item.findtext("Artist", "")
    raise ValueError("Unknown track")


def _write(saved, raw, replace=True):
    if len(raw.encode("utf8")) > LIMIT:
        raise ValueError("Lyrics too large")
    saved.parent.mkdir(exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=saved.parent, delete=False) as tmp:
        temp = Path(tmp.name)
    try:
        temp.write_bytes(raw.encode("utf8"))
        if replace or not saved.exists():
            os.replace(temp, saved)
    finally:
        temp.unlink(missing_ok=True)


def _duration(path):
    if doc_classifier.classify_media_kind(path) == "audio":
        try:
            seconds = media_studio.probe_audio(path)["duration_sec"]
            if math.isfinite(seconds) and seconds > 0:
                return seconds
        except Exception:
            # Optional codecs and malformed audio must not prevent editing.
            pass
    return 180.0


def get_or_generate_lyrics(root, track_id, regenerate=False):
    saved, path, title, artist = _track(root, track_id)
    duration = _duration(path)
    raw = _read(saved) if not regenerate and saved.is_file() else ""
    source, lines = "saved", parse_lrc(raw, duration)
    if not lines:
        source, lines = _discover(path, duration)
        if not lines:
            source, lines = "generated", generate_timed_lyrics(title, artist, duration)
        rows = []
        for line in lines:
            minutes, ticks = divmod(round(line["time"] * 1000), 60000)
            rows.append(f"[{minutes:02}:{ticks//1000:02}.{ticks%1000:03}]{line['text']}")
        raw = "\n".join(rows)
        _write(saved, raw, regenerate)
    return dict(ok=True, track_id=track_id, title=title, artist=artist, duration=duration,
                source=source, lines=lines, raw_lrc=raw)


def save_lyrics(root, track_id, raw_lrc):
    saved, path, _, _ = _track(root, track_id)
    if not isinstance(raw_lrc, str) or len(raw_lrc.encode("utf8")) > LIMIT:
        raise ValueError("Invalid lyrics")
    lines = parse_lrc(raw_lrc, _duration(path))
    if not lines:
        raise ValueError("Expected timestamped lyrics")
    _write(saved, raw_lrc)
    return dict(ok=True, track_id=track_id, source="saved", lines=lines, raw_lrc=raw_lrc)
