"""Canonical document format classifier and attribute statistics engine.

Supports 70+ file extensions across 6 primary document categories
(office, pdf, data, slide, code, other) with Chinese/English display metadata.
"""
from collections import Counter
from pathlib import Path

CATEGORY_META = {
    "office": {"color": "#2563EB", "zh": "办公文档", "en": "Office Docs", "order": 1},
    "pdf": {"color": "#E11D48", "zh": "PDF 与电子书", "en": "PDF & eBooks", "order": 2},
    "data": {"color": "#16A34A", "zh": "表格与数据", "en": "Sheets & Data", "order": 3},
    "slide": {"color": "#EA580C", "zh": "演示汇报", "en": "Presentations", "order": 4},
    "code": {"color": "#7C3AED", "zh": "笔记与代码", "en": "Notes & Code", "order": 5},
    "other": {"color": "#0891B2", "zh": "其他文档", "en": "Other Files", "order": 6},
}

_RAW_GROUPS = {
    "office": "doc docx wps rtf odt pages",
    "pdf": "pdf epub mobi azw3 djvu fb2 chm ofd caj",
    "data": "xls xlsx et csv tsv ods num numbers",
    "slide": "ppt pptx dps odp pps key",
    "code": (
        "txt md markdown log ini cfg conf tex org json xml yaml yml toml "
        "html htm css js ts jsx tsx cs py java c cpp h hpp go rs rb php sql sh ps1 bat"
    ),
    "other": "zip rar 7z tar gz xmind mmap vsdx psd ai fig sketch cad dwg",
}

EXTENSION_MAP = {}
for _cat, _exts in _RAW_GROUPS.items():
    for _ext in _exts.split():
        EXTENSION_MAP["." + _ext.lower()] = _cat

PHOTO_EXTS = {".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff", ".heic", ".heif", ".avif", ".jfif"}
VIDEO_EXTS = {".mp4", ".mov", ".avi", ".mkv", ".wmv", ".webm", ".m4v", ".flv", ".mpg", ".mpeg", ".3gp"}
AUDIO_EXTS = {".mp3", ".wav", ".flac", ".aac", ".m4a", ".ogg", ".wma", ".opus", ".aiff"}


def classify_extension(filename_or_ext):
    """Return document category key ('office', 'pdf', 'data', 'slide', 'code', 'other')."""
    if not filename_or_ext:
        return "other"
    text = str(filename_or_ext).strip()
    ext = text.lower() if text.startswith(".") and "/" not in text and "\\" not in text else Path(text).suffix.lower()
    return EXTENSION_MAP.get(ext, "other")


def matches_format(filename, category):
    subsets = {"markdown": (".md", ".markdown"), "text": (".txt",),
               "archive": (".zip", ".rar", ".7z", ".tar", ".gz")}
    if category in subsets:
        return Path(filename).suffix.lower() in subsets[category]
    aliases = {"word": "office", "spreadsheet": "data", "presentation": "slide"}
    return classify_extension(filename) == aliases.get(category, category)


def classify_media_kind(filename):
    """Classify a file into 'photo', 'video', 'audio', or 'document'."""
    ext = Path(str(filename or "")).suffix.lower()
    if ext in PHOTO_EXTS:
        return "photo"
    if ext in VIDEO_EXTS:
        return "video"
    if ext in AUDIO_EXTS:
        return "audio"
    return "document"


def classify_batch(items):
    """Classify a list of dicts containing 'file' and/or 'name' into document categories and counts."""
    counts = Counter()
    classified = []
    for item in items:
        fname = item.get("file") or item.get("path") or ""
        ext = Path(fname).suffix.lower() if fname else ""
        if not ext and item.get("name"):
            ext = Path(str(item["name"])).suffix.lower()
        cat = EXTENSION_MAP.get(ext, "other")
        counts[cat] += 1
        meta = CATEGORY_META[cat]
        classified.append({
            "id": item.get("id", ""),
            "name": item.get("name", ""),
            "ext": ext.lstrip("."),
            "category": cat,
            "label_zh": meta["zh"],
            "label_en": meta["en"],
        })
    summary = [
        {
            "category": cat,
            "label_zh": meta["zh"],
            "label_en": meta["en"],
            "count": counts.get(cat, 0),
        }
        for cat, meta in sorted(CATEGORY_META.items(), key=lambda kv: kv[1]["order"])
    ]
    return {"items": classified, "summary": summary, "total": len(classified)}


def supported_formats():
    return {
        "categories": CATEGORY_META,
        "extensions": dict(EXTENSION_MAP),
        "extension_count": len(EXTENSION_MAP),
    }
