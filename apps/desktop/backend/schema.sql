
CREATE TABLE IF NOT EXISTS collections(kind TEXT PRIMARY KEY, root TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS records(
    kind TEXT, id TEXT, ordinal INTEGER, name TEXT, file TEXT,
    project TEXT, hash TEXT, payload TEXT NOT NULL,
    PRIMARY KEY(kind, id)
);
CREATE INDEX IF NOT EXISTS by_position ON records(kind, ordinal);
CREATE INDEX IF NOT EXISTS by_project ON records(project);
CREATE INDEX IF NOT EXISTS by_hash ON records(hash);
CREATE TABLE IF NOT EXISTS tags(media_id TEXT, category_id TEXT, PRIMARY KEY(media_id, category_id));
PRAGMA user_version=1;
CREATE TABLE IF NOT EXISTS pending_xml(kind TEXT PRIMARY KEY, filename TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS media_page(id TEXT PRIMARY KEY, added TEXT, type TEXT, favorite INTEGER, category TEXT, folded TEXT);
CREATE INDEX IF NOT EXISTS page_date ON media_page(added DESC);
CREATE INDEX IF NOT EXISTS page_type ON media_page(type,added DESC);
CREATE INDEX IF NOT EXISTS page_name ON media_page(folded);