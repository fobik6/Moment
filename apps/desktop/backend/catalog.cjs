const fs = require("node:fs"),
  path = require("node:path");
const { DatabaseSync } = require("node:sqlite");
const { randomUUID } = require("node:crypto");

function safe(dir, name) {
  if (
    !name ||
    /[\\/:<>"|?*\x00-\x1f]|[. ]$/.test(name) ||
    name.startsWith(".") ||
    /^(moment\.sqlite|library\.xml|categories\.xml|music-library\.xml|.*\.deleted\.xml)($|[-.])/i.test(name)
  )
    throw Error("Invalid library filename");
  const file = path.join(dir, name);
  if (
    fs.lstatSync(dir, { throwIfNoEntry: false })?.isSymbolicLink() ||
    fs.lstatSync(file, { throwIfNoEntry: false })?.isSymbolicLink()
  )
    throw Error("Unsafe link");
  return file;
}
function atomic(file, data) {
  const temp = file + "." + randomUUID();
  fs.writeFileSync(temp, data, { flag: "wx" });
  try {
    fs.renameSync(temp, file);
  } finally {
    fs.rmSync(temp, { force: true });
  }
}
// Moment's fixed XML vocabulary. Keep raw elements so unknown fields survive edits.
const inner = (xml, key) =>
  xml.match(new RegExp("<" + key + "(?:\\s[^>/]*)?>([\\s\\S]*?)</" + key + ">"))?.[1] || "";
const decode = (s) =>
  s.replace(
    /&(lt|gt|amp|quot|apos|#x[\da-f]+|#\d+);/gi,
    (_, k) =>
      ({ lt: "<", gt: ">", amp: "&", quot: '"', apos: "'" })[k] ??
      String.fromCodePoint(k[1] === "x" ? parseInt(k.slice(2), 16) : Number(k.slice(1))),
  );
const field = (xml, key) => decode(inner(xml, key));
const escape = (s) => s.replaceAll("&", "&amp;").replaceAll("<", "&lt;").replaceAll(">", "&gt;");
const strings = (xml, key) =>
  Array.from(inner(xml, key).matchAll(/<string>(.*?)<\/string>/gs), (m) => decode(m[1]));
function parse(xml) {
  const get = (k) => field(xml, k),
    yes = (k) => /^(true|1)$/i.test(get(k));
  const tag_ids = strings(xml, "TagIds"),
    category_id = get("CategoryId");
  if (category_id && !tag_ids.includes(category_id)) tag_ids.unshift(category_id);
  return {
    id: get("Id"),
    name: get("Name"),
    file: get("File"),
    added: get("Added"),
    favorite: yes("Favorite"),
    video: yes("Video"),
    audio: yes("Audio"),
    document: yes("Document"),
    kind:
      ["video", "audio", "document"].find((yesKey) => yes(yesKey[0].toUpperCase() + yesKey.slice(1))) ||
      "photo",
    project_id: get("ProjectId"),
    content_hash: get("ContentHash"),
    category_id,
    tag_ids,
    doc_category: get("DocCategory"),
    palette: strings(xml, "Palette"),
    palette_angle: get("PaletteAngle"),
  };
}
const formats = require("./formats.json");
function category(file) {
  return formats.extensions[path.extname(file).toLowerCase()] || "other";
}
function matches(file, key) {
  const subset = {
    markdown: [".md", ".markdown"],
    text: [".txt"],
    archive: [".zip", ".rar", ".7z", ".tar", ".gz"],
  }[key];
  if (Array.isArray(subset)) return +subset.includes(path.extname(file).toLowerCase());
  return +(category(file) === ({ word: "office", spreadsheet: "data", presentation: "slide" }[key] || key));
}
function display(dir, item) {
  let stat;
  try {
    stat = fs.statSync(safe(dir, item.file));
  } catch {}
  const day = (item.added || stat?.mtime.toISOString() || "").slice(0, 10);
  return {
    ...item,
    doc_category: item.document ? category(item.file) : "",
    trashed: false,
    size_bytes: stat?.size || 0,
    ext: path.extname(item.file).slice(1).toLowerCase(),
    date_day: day,
    date_month: day.slice(0, 7),
    date_label: day.replace(/(\d+)-0?(\d+)-0?(\d+)/, "$1年$2月$3日"),
  };
}
const mirrors = {
  media: ["Memory", "library.xml"],
  music: ["MusicItem", "music-library.xml"],
  categories: ["Category", "categories.xml"],
  trash: ["DeletedMemory"],
};
class Catalog {
  constructor(root) {
    this.root = root;
    fs.mkdirSync(root, { recursive: true });
    const file = path.join(root, "moment.sqlite");
    if (fs.lstatSync(file, { throwIfNoEntry: false })?.isSymbolicLink()) throw Error("Invalid database");
    const db = (this.db = new DatabaseSync(file));
    try {
      if (db.prepare("PRAGMA user_version").get().user_version > 1) throw Error("Unsupported database");
      db.function("format_match", matches);
      db.function("fold", (s) => (s || "").toLowerCase());
      db.function("category", (xml) => field(xml, "CategoryId"));
      const needsIndex = !db.prepare("SELECT 1 FROM sqlite_master WHERE name='media_page'").get();
      db.exec(require("node:fs").readFileSync(path.join(__dirname, "schema.sql"), "utf8"));
      this.publish();
      this.transaction(() => {
        if (needsIndex && db.prepare("SELECT 1 FROM records WHERE kind='media'").get())
          this.save("media", this.rows("media"), false);
        for (const kind of ["media", "categories", "music"]) {
          const [tag, name] = mirrors[kind],
            file = path.join(root, name);
          const exists = db.prepare("SELECT 1 FROM collections WHERE kind=?").get(kind);
          if ((exists && kind !== "music") || !fs.existsSync(file)) continue;
          const xml = fs.readFileSync(file, "utf8");
          const rows = this.rows(kind),
            ids = new Set(rows.map((r) => r.id));
          const elements =
            xml.match(new RegExp("<" + tag + "(?:\\s[^>]*)?>[\\s\\S]*?</" + tag + ">", "g")) || [];
          if (!xml.includes("ArrayOf" + tag) || (!elements.length && xml.includes("<" + tag + ">")))
            throw Error("Invalid " + name);
          for (const el of elements) if (!ids.has(field(el, "Id"))) rows.push({ xml: el });
          if (!exists || rows.length > ids.size) this.save(kind, rows, false);
        }
      });
    } catch (e) {
      db.close();
      throw e;
    }
  }
  rows(kind) {
    return this.db
      .prepare("SELECT id,payload xml FROM records WHERE kind=? ORDER BY ordinal")
      .all(kind)
      .map(({ id, xml }) => {
        if (kind === "music" && !field(xml, "Id")) {
          const tag = "<Id>" + escape(id) + "</Id>";
          xml = /<Id\s*\/>|<Id><\/Id>/.test(xml)
            ? xml.replace(/<Id\s*\/>|<Id><\/Id>/, () => tag)
            : xml.replace(/^[^>]+>/, (head) => head + tag);
        }
        return { ...parse(xml), id, xml };
      });
  }
  transaction(fn) {
    this.db.exec("BEGIN IMMEDIATE");
    try {
      fn();
      this.db.exec("COMMIT");
    } catch (e) {
      this.db.exec("ROLLBACK");
      throw e;
    }
  }
  save(kind, rows, publish = true) {
    const db = this.db,
      [tag, name] = mirrors[kind];
    db.prepare("INSERT OR REPLACE INTO collections VALUES(?,?)").run(kind, "ArrayOf" + tag);
    db.prepare("DELETE FROM records WHERE kind=?").run(kind);
    if (kind === "media") db.exec("DELETE FROM tags; DELETE FROM media_page");
    const insert = db.prepare("INSERT INTO records VALUES(?,?,?,?,?,?,?,?)");
    rows.forEach(({ xml }, i) => {
      const m = parse(xml);
      if (!m.id) throw Error("Missing ID");
      insert.run(kind, m.id, i, m.name, m.file, m.project_id, m.content_hash, xml);
      if (kind === "media") {
        db.prepare("INSERT INTO media_page VALUES(?,?,?,?,?,?)").run(
          m.id,
          m.added,
          m.kind,
          +m.favorite,
          m.category_id,
          m.name.toLowerCase(),
        );
        for (const t of m.tag_ids) db.prepare("INSERT OR IGNORE INTO tags VALUES(?,?)").run(m.id, t);
      }
    });
    if (name && publish) db.prepare("INSERT OR REPLACE INTO pending_xml VALUES(?,?)").run(kind, name);
  }
  publish() {
    this.transaction(() => {
      for (const { kind } of this.db.prepare("SELECT kind FROM pending_xml").all()) {
        if (!["media", "music", "categories"].includes(kind)) continue;
        const [tag, name] = mirrors[kind];
        atomic(
          path.join(this.root, name),
          '<?xml version="1.0" encoding="utf-8"?>\n<ArrayOf' +
            tag +
            ' xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">' +
            this.rows(kind)
              .map((r) => r.xml)
              .join("") +
            "</ArrayOf" +
            tag +
            ">",
        );
        this.db.prepare("DELETE FROM pending_xml WHERE kind=?").run(kind);
      }
    });
  }
  query(data) {
    const music = data.view === "music",
      args = [music ? "music" : "media"];
    const filters = ["r.kind=?"];
    const add = (s, v) => {
      filters.push(s);
      args.push(v);
    };
    const type = data.kind || data.view;
    if (!music) {
      if (["photo", "image", "audio", "video", "document"].includes(type))
        add("m.type=?", type === "image" ? "photo" : type);
      if (data.favorite || type === "favorite") filters.push("m.favorite=1");
      if (data.category_id != null) add("m.category=?", data.category_id);
      if (data.doc_category)
        add("m.type='document' AND format_match(coalesce(nullif(r.file,''),r.name),?)", data.doc_category);
      if (data.tag_id === "")
        filters.push(
          "NOT EXISTS(SELECT 1 FROM tags JOIN records t ON t.id=category_id AND t.kind='categories' WHERE media_id=r.id)",
        );
      else if (data.tag_id != null)
        add("EXISTS(SELECT 1 FROM tags WHERE media_id=r.id AND category_id=?)", data.tag_id);
    } else if (data.category_id != null) add("category(r.payload)=?", data.category_id);
    if (data.project_id != null) add("r.project=?", data.project_id);
    if (data.query) {
      const needle = data.query.trim().toLowerCase();
      if (music) add("instr(fold(r.name),?)", needle);
      else {
        add(
          "(instr(m.folded,?) OR EXISTS(SELECT 1 FROM tags JOIN records t ON t.id=category_id AND t.kind='categories' WHERE media_id=r.id AND instr(fold(t.name),?)))",
          needle,
        );
        args.push(needle);
      }
    }
    const from =
      " FROM records r " +
      (music ? "" : "JOIN media_page m ON m.id=r.id ") +
      "WHERE " +
      filters.join(" AND ");
    const order = music
      ? "r.ordinal"
      : ({ name: "m.folded", oldest: "m.added" }[data.sort] || "m.added DESC") + ",r.ordinal";
    const { limit = null, offset = 0 } = data;
    if (
      !Number.isSafeInteger(offset) ||
      offset < 0 ||
      (limit !== null && (!Number.isInteger(limit) || limit < 1 || limit > 200))
    )
      throw Error("Invalid page");
    const total = this.db.prepare("SELECT count(*) n" + from).get(...args).n;
    const items = this.db
      .prepare("SELECT r.payload" + from + " ORDER BY " + order + " LIMIT ? OFFSET ?")
      .all(...args, limit ?? -1, offset)
      .map((row) => {
        const m = parse(row.payload);
        return music ? { ...m, kind: "audio", path: safe(this.root, m.file) } : display(this.root, m);
      });
    return { items, total };
  }
}
module.exports = { category, Catalog, field, inner, parse, escape, atomic, safe, display };
