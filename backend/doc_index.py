"""Pure-Python document text extractor + SQLite FTS5 full-text search engine.

Supports CJK + Latin full-text search with BM25 ranking and hit snippets,
using only Python's standard library (zero extra packaging bloat).
"""
import hashlib
import os
from pathlib import Path
import re
import sqlite3
import time
import xml.etree.ElementTree as ET
import zipfile
import zlib

_TEXT_EXTS = {
    ".txt", ".md", ".markdown", ".rst", ".csv", ".tsv", ".json", ".xml",
    ".yaml", ".yml", ".ini", ".cfg", ".conf", ".log", ".toml",
    ".py", ".cs", ".js", ".ts", ".jsx", ".tsx", ".java", ".c", ".cpp",
    ".h", ".hpp", ".go", ".rs", ".rb", ".php", ".sh", ".ps1", ".bat",
    ".html", ".htm", ".css", ".scss", ".sql",
}
_MAX_DOC_BYTES = 10 * 1024 * 1024
_MAX_TEXT_CHARS = 120000


def default_db_path():
    base = Path(os.environ.get("LOCALAPPDATA") or Path.home()) / "Moment"
    base.mkdir(parents=True, exist_ok=True)
    return base / "doc-fts-v1.sqlite"


def normalize_cjk(text):
    """Insert spaces around CJK characters so SQLite FTS5 unicode61 indexes Chinese cleanly."""
    if not text:
        return ""
    spaced = re.sub(r"([\u4e00-\u9fff\u3400-\u4dbf\uf900-\ufaff])", r" \1 ", text)
    return re.sub(r"\s+", " ", spaced).strip()


def _decode_bytes(raw):
    for enc in ("utf-8-sig", "utf-8", "gb18030", "utf-16"):
        try:
            return raw.decode(enc)
        except UnicodeDecodeError:
            continue
    return raw.decode("utf-8", errors="ignore")


def _extract_xml_text(xml_bytes):
    try:
        root = ET.fromstring(xml_bytes)
        parts = [t.strip() for t in root.itertext() if t and t.strip()]
        return " ".join(parts)
    except ET.ParseError:
        return ""


class _Archive(zipfile.ZipFile):
    member_limit = 8 << 20
    remaining = 24 << 20

    def read(self, name, pwd=None):
        limit = min(self.member_limit, self.remaining)
        if self.getinfo(name).file_size > limit:
            raise ValueError("Archive exceeds indexing budget")
        data = bytearray()
        with self.open(name, pwd=pwd) as stream:
            while chunk := stream.read(min(65536, limit - len(data) + 1)):
                if len(data) + len(chunk) > limit:
                    raise ValueError("Archive exceeds indexing budget")
                data.extend(chunk)
                self.remaining -= len(chunk)
        return bytes(data)


def _extract_docx(path):
    with _Archive(path, "r") as zf:
        texts = []
        for name in ("word/document.xml", "word/header1.xml", "word/footer1.xml"):
            if name in zf.namelist():
                texts.append(_extract_xml_text(zf.read(name)))
        return "\n".join(t for t in texts if t)


def _extract_pptx(path):
    with _Archive(path, "r") as zf:
        slides = sorted(n for n in zf.namelist() if re.match(r"ppt/slides/slide\d+\.xml$", n))
        return "\n".join(_extract_xml_text(zf.read(s)) for s in slides[:120])


def _extract_xlsx(path):
    with _Archive(path, "r") as zf:
        if "xl/sharedStrings.xml" in zf.namelist():
            return _extract_xml_text(zf.read("xl/sharedStrings.xml"))
    return ""


def _extract_epub(path):
    with _Archive(path, "r") as zf:
        pages = sorted(n for n in zf.namelist() if n.lower().endswith((".xhtml", ".html", ".htm")))
        chunks = []
        total = 0
        for p in pages[:80]:
            raw = _decode_bytes(zf.read(p))
            clean = re.sub(r"<[^>]+>", " ", raw)
            clean = re.sub(r"\s+", " ", clean).strip()
            if clean:
                chunks.append(clean)
                total += len(clean)
                if total >= _MAX_TEXT_CHARS:
                    break
        return "\n".join(chunks)


def _extract_pdf_basic(path):
    """Best-effort pure-Python PDF text extraction for FlateDecode / plain text streams."""
    raw = Path(path).read_bytes()[:_MAX_DOC_BYTES]
    chunks = []
    streams = [m.group(1) for m in re.finditer(rb"stream\r?\n(.*?)\r?\nendstream", raw, re.DOTALL)]
    streams.append(raw)
    for blob in streams[:200]:
        data = blob
        if blob is not raw:
            try:
                data = zlib.decompressobj().decompress(blob, _MAX_DOC_BYTES)
            except zlib.error:
                pass
        for m in re.finditer(rb"\(([^()\\]*(?:\\.[^()\\]*)*)\)\s*Tj", data):
            txt = m.group(1).replace(rb"\(", b"(").replace(rb"\)", b")").replace(rb"\\", b"\\")
            decoded = _decode_bytes(txt).strip()
            if decoded and any(ch.isalnum() or "\u4e00" <= ch <= "\u9fff" for ch in decoded):
                chunks.append(decoded)
        for m in re.finditer(rb"\[(.*?)\]\s*TJ", data, re.DOTALL):
            parts = re.findall(rb"\(([^()\\]*(?:\\.[^()\\]*)*)\)", m.group(1))
            joined = "".join(_decode_bytes(p) for p in parts).strip()
            if joined and any(ch.isalnum() or "\u4e00" <= ch <= "\u9fff" for ch in joined):
                chunks.append(joined)
        if sum(len(c) for c in chunks) >= _MAX_TEXT_CHARS:
            break
    return " ".join(chunks)


def extract_text(path):
    """Extract searchable plain text from common document formats."""
    p = Path(path)
    if not p.is_file():
        return ""
    if p.stat().st_size > _MAX_DOC_BYTES:
        return ""
    ext = p.suffix.lower()
    try:
        if ext in _TEXT_EXTS:
            text = _decode_bytes(p.read_bytes())
            if ext in (".html", ".htm", ".xml"):
                text = re.sub(r"<[^>]+>", " ", text)
        elif ext == ".docx":
            text = _extract_docx(p)
        elif ext == ".pptx":
            text = _extract_pptx(p)
        elif ext == ".xlsx":
            text = _extract_xlsx(p)
        elif ext == ".epub":
            text = _extract_epub(p)
        elif ext == ".pdf":
            text = _extract_pdf_basic(p)
        else:
            return ""
    except Exception:
        return ""
    text = re.sub(r"\s+", " ", text).strip()
    return text[:_MAX_TEXT_CHARS]


class DocumentIndex:
    def __init__(self, db_path=None):
        self.db_path = Path(db_path) if db_path else default_db_path()
        self.db_path.parent.mkdir(parents=True, exist_ok=True)
        self.conn = sqlite3.connect(self.db_path, timeout=3)
        self.conn.execute("PRAGMA journal_mode=WAL")
        self.conn.execute("PRAGMA synchronous=NORMAL")
        self._init_schema()

    def _init_schema(self):
        with self.conn:
            self.conn.execute("""
                CREATE TABLE IF NOT EXISTS doc_meta (
                    path_hash TEXT PRIMARY KEY,
                    path TEXT NOT NULL,
                    name TEXT NOT NULL,
                    mtime_ns INTEGER NOT NULL,
                    size INTEGER NOT NULL,
                    raw_text TEXT NOT NULL,
                    updated INTEGER NOT NULL
                )
            """)
            self.conn.execute("""
                CREATE VIRTUAL TABLE IF NOT EXISTS doc_fts USING fts5(
                    path_hash UNINDEXED,
                    title_norm,
                    body_norm,
                    tokenize='unicode61'
                )
            """)

    def close(self):
        if self.conn is not None:
            self.conn.close()
            self.conn = None

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc, tb):
        self.close()

    @staticmethod
    def _key(path):
        return hashlib.sha256(os.fsencode(str(Path(path).resolve()))).hexdigest()

    def index_files(self, files):
        """Incrementally index document files; skips files whose mtime_ns and size haven't changed."""
        from itertools import islice
        iterator = iter(files)
        return sum(self._index_batch(batch) for batch in iter(lambda: list(islice(iterator, 16)), []))

    def _index_batch(self, files):
        updates = []
        for item in files:
            fpath = item.get("path") or ""
            if not fpath:
                continue
            p = Path(fpath)
            if not p.is_file():
                continue
            ext = p.suffix.lower()
            if ext not in _TEXT_EXTS and ext not in (".docx", ".pptx", ".xlsx", ".epub", ".pdf"):
                continue
            try:
                stat = p.stat()
            except OSError:
                continue
            key = self._key(p)
            row = self.conn.execute(
                "SELECT mtime_ns, size FROM doc_meta WHERE path_hash=?", (key,)
            ).fetchone()
            if row and row[0] == stat.st_mtime_ns and row[1] == stat.st_size:
                continue
            raw_text = extract_text(p)
            title = item.get("name") or p.stem
            now = int(time.time())
            updates.append((key, str(p.resolve()), title, stat.st_mtime_ns, stat.st_size, raw_text, now))
        with self.conn:
            for key, path, title, mtime, size, raw_text, now in updates:
                self.conn.execute(
                    "INSERT OR REPLACE INTO doc_meta (path_hash, path, name, mtime_ns, size, raw_text, updated) "
                    "VALUES (?,?,?,?,?,?,?)",
                    (key, path, title, mtime, size, raw_text, now),
                )
                self.conn.execute("DELETE FROM doc_fts WHERE path_hash=?", (key,))
                if raw_text or title:
                    self.conn.execute(
                        "INSERT INTO doc_fts (path_hash, title_norm, body_norm) VALUES (?,?,?)",
                        (key, normalize_cjk(title), normalize_cjk(raw_text)),
                    )
        return len(updates)

    def search(self, query, files, limit=40):
        """Run FTS5 BM25 search restricted to the provided files list; returns [(index, score, snippet)]."""
        norm_q = normalize_cjk(query)
        terms = [t for t in re.findall(r"[\w\u4e00-\u9fff]+", norm_q) if t]
        if not terms:
            return []
        fts_query = " AND ".join(f'"{t}"' for t in terms[:12])
        key_to_idx = {}
        for i, item in enumerate(files):
            fpath = item.get("path") or ""
            if fpath:
                try:
                    key_to_idx[self._key(fpath)] = i
                except OSError:
                    pass
        if not key_to_idx:
            return []
        try:
            rows = self.conn.execute(
                "SELECT f.path_hash, bm25(doc_fts) AS rank, m.raw_text "
                "FROM doc_fts f JOIN doc_meta m ON f.path_hash = m.path_hash "
                "WHERE doc_fts MATCH ? ORDER BY rank LIMIT ?",
                (fts_query, limit * 3),
            ).fetchall()
        except sqlite3.OperationalError:
            return []
        hits = []
        raw_terms = [t for t in re.split(r"[\s,，、;；/|]+", (query or "").strip()) if t]
        for key, rank, raw_text in rows:
            if key not in key_to_idx:
                continue
            excerpt = _make_snippet(raw_text, raw_terms)
            hits.append((key_to_idx[key], float(-rank) + 4.0, excerpt))
            if len(hits) >= limit:
                break
        return hits

    def stats(self):
        total = self.conn.execute("SELECT COUNT(*) FROM doc_meta").fetchone()[0]
        stale = 0
        for (p,) in self.conn.execute("SELECT path FROM doc_meta"):
            if not Path(p).exists():
                stale += 1
        size_bytes = self.db_path.stat().st_size if self.db_path.exists() else 0
        return {"total": total, "stale": stale, "size_bytes": size_bytes}

    def prune_and_vacuum(self):
        stale_keys = [
            (key,) for key, p in self.conn.execute("SELECT path_hash, path FROM doc_meta")
            if not Path(p).exists()
        ]
        if stale_keys:
            with self.conn:
                self.conn.executemany("DELETE FROM doc_meta WHERE path_hash=?", stale_keys)
                self.conn.executemany("DELETE FROM doc_fts WHERE path_hash=?", stale_keys)
        self.conn.execute("PRAGMA wal_checkpoint(TRUNCATE)")
        self.conn.execute("VACUUM")
        return len(stale_keys)


def _make_snippet(text, terms, radius=28):
    if not text:
        return ""
    lower = text.lower()
    pos = -1
    for t in terms:
        idx = lower.find(t.lower())
        if idx >= 0:
            pos = idx
            break
    if pos < 0:
        return text[:64] + ("…" if len(text) > 64 else "")
    start = max(0, pos - radius)
    end = min(len(text), pos + radius + 24)
    prefix = "…" if start > 0 else ""
    suffix = "…" if end < len(text) else ""
    return prefix + text[start:end].strip() + suffix
