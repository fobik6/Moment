const fs = require("node:fs"),
  path = require("node:path");
const { randomUUID } = require("node:crypto");
const { safe, field, inner, parse, escape, display } = require("./catalog.cjs");
const bin = (c) => path.join(c.root, ".trash");
const side = (file) => file + ".deleted.xml";
function list(c, all = false) {
  const dir = bin(c),
    entries = [];
  if (fs.lstatSync(dir, { throwIfNoEntry: false })?.isSymbolicLink()) throw Error("Unsafe trash");
  if (fs.existsSync(dir))
    for (const name of fs.readdirSync(dir)) {
      if (!name.endsWith(".deleted.xml")) continue;
      const meta = path.join(dir, name);
      if (!fs.lstatSync(meta).isFile()) continue;
      const xml = fs.readFileSync(meta, "utf8"),
        item = parse(inner(xml, "Item"));
      if (!item.id || side(item.file) !== name) continue;
      const missing = field(xml, "Missing") === "true";
      if (!missing && !fs.existsSync(safe(dir, item.file))) continue;
      const deleted_at = field(xml, "DeletedAt"),
        age = Math.floor((Date.now() - Date.parse(deleted_at)) / 86400000) || 0;
      if (all || age < 30)
        entries.push({
          xml,
          item,
          missing,
          deleted_at,
          days_left: Math.max(0, 30 - age),
          original_file: field(xml, "OriginalFile"),
          position: Number(field(xml, "Position")) || 0,
          music: field(xml, "Music") === "true",
        });
    }
  entries.sort((a, b) => b.deleted_at.localeCompare(a.deleted_at));
  const items = entries.map((e) => {
    const m = display(dir, e.item);
    return {
      ...m,
      kind: e.music ? "audio" : m.kind,
      trashed: true,
      deleted_at: e.deleted_at,
      days_left: e.days_left,
      music: e.music,
      title: m.name || m.file,
      size: m.size_bytes,
    };
  });
  return { items, entries, total: items.length };
}
function unique(dir, file, trash = false) {
  let dest = safe(dir, file);
  while (fs.existsSync(dest) || (trash && fs.existsSync(side(dest))))
    dest = safe(dir, randomUUID() + path.extname(file));
  return dest;
}
function renameItem(xml, tag, file) {
  return (
    "<" +
    tag +
    ">" +
    xml
      .replace(/^<[^>]+>|<\/\w+>\s*$/g, "")
      .replace(/<File>.*?<\/File>/s, () => "<File>" + escape(file) + "</File>") +
    "</" +
    tag +
    ">"
  );
}
function change(c, action, data) {
  const dir = bin(c),
    undo = [],
    cleanup = [];
  const ids = new Set([data.media_ids ?? data.id].flat());
  const move = (src, dst) => {
    fs.renameSync(src, dst);
    undo.push(() => fs.renameSync(dst, src));
  };
  const stage = (file) => {
    const temp = path.join(dir, randomUUID() + ".pending");
    move(file, temp);
    cleanup.push(temp);
  };
  let count = 0,
    total,
    track;
  try {
    c.transaction(() => {
      const entries = list(c, true).entries;
      fs.mkdirSync(dir, { recursive: true });
      const media = c.rows("media"),
        music = c.rows("music");
      if (action === "music" || action === "remove") {
        if (action === "music") {
          const tracks = music.concat(media.filter((m) => m.audio));
          track = tracks.find((m) => m.id === data.id) || tracks.find((m) => m.file === data.id);
          if (!track) throw Error("Track not found");
        }
        const rows = track && music.includes(track) ? music : media,
          isMusic = rows === music;
        const selected = new Set(rows.filter((m) => (track ? m === track : ids.has(m.id))));
        const files = new Set(
          media
            .concat(music)
            .filter((m) => !selected.has(m))
            .map((m) => safe(c.root, m.file).toLowerCase()),
        );
        rows.forEach((m, i) => {
          if (!selected.has(m)) return;
          const src = safe(c.root, m.file),
            dst = unique(dir, m.file, true),
            name = path.basename(dst);
          const missing = !fs.existsSync(src);
          if (!missing && !fs.statSync(src).isFile()) throw Error("Invalid file");
          const xml =
            "<DeletedMemory>" +
            (missing ? "<Missing>true</Missing>" : "") +
            (name === m.file ? "" : "<OriginalFile>" + escape(m.file) + "</OriginalFile>") +
            renameItem(m.xml, "Item", name) +
            "<Music>" +
            isMusic +
            "</Music><DeletedAt>" +
            new Date().toISOString() +
            "</DeletedAt><Position>" +
            i +
            "</Position></DeletedMemory>";
          fs.writeFileSync(side(dst), xml, { flag: "wx" });
          undo.push(() => fs.unlinkSync(side(dst)));
          if (!missing) {
            if (files.has(src.toLowerCase())) {
              fs.copyFileSync(src, dst, fs.constants.COPYFILE_EXCL);
              undo.push(() => fs.unlinkSync(dst));
            } else move(src, dst);
          }
          count++;
        });
        if (count)
          c.save(
            isMusic ? "music" : "media",
            rows.filter((m) => !selected.has(m)),
          );
      } else {
        const dirty = new Set();
        for (const e of entries.sort((a, b) => a.position - b.position)) {
          if (!(action === "purge" && data.media_ids == null && data.id == null) && !ids.has(e.item.id))
            continue;
          const src = safe(dir, e.item.file);
          if (fs.existsSync(src) && !fs.statSync(src).isFile()) throw Error("Invalid trash file");
          if (action === "restore") {
            const dst = unique(c.root, e.original_file || e.item.file);
            if (!e.missing) move(src, dst);
            const rows = e.music ? music : media;
            rows.splice(e.position, 0, {
              xml: renameItem(
                "<Item>" + inner(e.xml, "Item") + "</Item>",
                e.music ? "MusicItem" : "Memory",
                path.basename(dst),
              ),
            });
            dirty.add(rows);
          } else if (fs.existsSync(src)) stage(src);
          stage(side(src));
          count++;
        }
        for (const rows of dirty) c.save(rows === music ? "music" : "media", rows);
      }
      const after = list(c, true);
      total = after.total;
      c.save("trash", after.entries);
    });
  } catch (err) {
    for (const rollback of undo.reverse())
      try {
        rollback();
      } catch (e) {
        console.error(e);
      }
    throw err;
  }
  for (const file of cleanup) fs.unlinkSync(file);
  c.publish();
  if (track) return { ok: true, deleted: true, trashed: true, id: track.id, trash_count: total };
  return {
    [action === "restore" ? "restored" : action === "remove" ? "trashed" : "purged"]: count,
    trash_count: total,
  };
}
module.exports = { list, change };
