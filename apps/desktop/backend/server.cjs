const http = require("node:http"),
  fs = require("node:fs"),
  path = require("node:path");
const { randomBytes } = require("node:crypto");
const formats = require("./formats.json");
const { category, Catalog, field, safe, atomic } = require("./catalog.cjs");
const settings = require("./settings.cjs"),
  trash = require("./trash.cjs");
const mime = {
  html: "text/html",
  js: "text/javascript",
  css: "text/css",
  png: "image/png",
  webp: "image/webp",
  jpg: "image/jpeg",
  jpeg: "image/jpeg",
  gif: "image/gif",
  avif: "image/avif",
  bmp: "image/bmp",
  ico: "image/x-icon",
  mp3: "audio/mpeg",
  wav: "audio/wav",
  flac: "audio/flac",
  m4a: "audio/mp4",
  aac: "audio/aac",
  ogg: "audio/ogg",
  mp4: "video/mp4",
  mov: "video/quicktime",
  webm: "video/webm",
  mkv: "video/x-matroska",
  pdf: "application/pdf",
};
function sendFile(req, res, file, media) {
  const stat = fs.statSync(file);
  if (!stat.isFile()) throw Error("File not found");
  const size = stat.size,
    range = media && req.headers.range;
  let start = 0,
    end = size - 1;
  if (range) {
    const match = /^bytes=(\d*)-(\d*)$/.exec(range);
    if (match) {
      start = match[1] ? Number(match[1]) : Math.max(0, size - Number(match[2]));
      if (match[1] && match[2]) end = Math.min(end, Number(match[2]));
    }
    if (!match || start > end) return res.writeHead(416, { "Content-Range": "bytes */" + size }).end();
    res.setHeader("Content-Range", "bytes " + start + "-" + end + "/" + size);
  }
  let type = mime[path.extname(file).slice(1).toLowerCase()] || "application/octet-stream";
  if (media && type.startsWith("text/")) type = "application/octet-stream";
  res.writeHead(range ? 206 : 200, {
    "Content-Type": type,
    "Content-Length": end - start + 1,
    "Accept-Ranges": "bytes",
  });
  if (!size || req.method === "HEAD") return res.end();
  const stream = fs.createReadStream(file, { start, end });
  res.on("close", () => stream.destroy());
  stream.on("error", () => res.destroy()).pipe(res);
}
function summary(c) {
  const counts = { photo: 0, video: 0, audio: 0, document: 0 };
  let favorite = 0,
    total = 0;
  for (const row of c.db
    .prepare("SELECT type,count(*) n,sum(favorite) f FROM media_page GROUP BY type")
    .all()) {
    counts[row.type] = row.n;
    favorite += row.f;
    total += row.n;
  }
  const docCounts = {};
  for (const { file } of c.db
    .prepare("SELECT file FROM records JOIN media_page USING(id) WHERE kind='media' AND type='document'")
    .iterate()) {
    const key = category(file);
    docCounts[key] = (docCounts[key] || 0) + 1;
  }
  const document_categories = Object.entries(formats.categories).map(([category, m]) => ({
    category,
    label_zh: m.zh,
    label_en: m.en,
    count: docCounts[category] || 0,
  }));
  return {
    ...counts,
    total,
    all: total,
    photos: counts.photo,
    image: counts.photo,
    images: counts.photo,
    videos: counts.video,
    audios: counts.audio,
    documents: counts.document,
    favorite,
    favorites: favorite,
    categories: c.rows("categories").length,
    music: c.db.prepare("SELECT count(*) n FROM records WHERE kind='music'").get().n,
    trash: trash.list(c).total,
    document_categories,
  };
}
let lastCPU = process.cpuUsage(),
  lastTime = performance.now();
function performanceStats() {
  const now = performance.now(),
    usage = process.cpuUsage(),
    memory = process.memoryUsage();
  const micros = usage.user + usage.system;
  const cpu_percent = (micros - lastCPU.user - lastCPU.system) / Math.max(1, now - lastTime) / 10;
  lastTime = now;
  lastCPU = usage;
  return {
    pid: process.pid,
    active_tasks: 0,
    busy: false,
    ...memory,
    uptime: process.uptime(),
    rss_mb: memory.rss / 1048576,
    cpu_seconds: micros / 1e6,
    cpu_percent,
    quiet_threads: Math.min(2, require("node:os").availableParallelism()),
  };
}
function api(c, route, d, post) {
  if (route === "/library/formats") return formats;
  if (route === "/health") return { status: "ok", pid: process.pid, uptime: process.uptime() };
  if (route === "/perf" || route === "/system/perf") return performanceStats();
  if (route === "/ambiance" || route === "/system/ambiance") {
    const now = new Date();
    return {
      local_date: now.toLocaleDateString("sv-SE"),
      season: { id: ["winter", "spring", "summer", "autumn"][Math.floor(((now.getMonth() + 1) % 12) / 3)] },
      festivals: [],
    };
  }
  if (route === "/library/root/get") return { root: c.root };
  if ((!post && route === "/ai/status") || (post && route === "/ai/test"))
    return settings(c.root, "get").then(({ settings }) =>
      require("./ai.cjs")(c.root, settings.ai, post ? "test" : "status"));
  if (route === "/settings" || (post && /^\/settings\/(get|update|reset)$/.test(route)))
    return settings(
      c.root,
      route === "/settings" ? (post ? "update" : "get") : route.split("/").pop(),
      d.settings ?? d,
    );
  if (!post) return;
  switch (route) {
    case "/library/summary":
      return summary(c);
    case "/library/media":
      return c.query({ limit: 60, ...d });
    case "/library/items":
    case "/library/list":
    case "/library/query":
      return c.query(d);
    case "/library/music":
    case "/library/music/list":
      return c.query({ ...d, view: "music" });
    case "/library/tags":
    case "/library/tags/list": {
      const categories = c
        .rows("categories")
        .map(({ id, name, xml }) => ({ id, name, color: field(xml, "Color") || "#3B82F6" }));
      return { categories, items: categories, tags: categories };
    }
    case "/library/trash/list":
      return trash.list(c);
    case "/library/music/delete":
      return trash.change(c, "music", d);
    case "/library/trash/delete":
    case "/library/trash/remove":
    case "/library/trash/purge":
    case "/library/trash/restore":
      return trash.change(c, route.split("/").pop(), d);
  }
}
async function startBackend({
  root,
  base = path.resolve(__dirname, "../.."),
  token = randomBytes(32).toString("hex"),
  config,
  thumbnail,
}) {
  const python = require("./python.cjs")(base, token);
  let c = new Catalog(path.resolve(root));
  const server = http.createServer(async (req, res) => {
    res.setHeader("X-Content-Type-Options", "nosniff");
    res.setHeader("Referrer-Policy", "no-referrer");
    res.setHeader("Cache-Control", "no-store");
    const json = (status, obj) =>
      res.writeHead(status, { "Content-Type": "application/json; charset=utf-8" }).end(JSON.stringify(obj));
    try {
      const url = new URL(req.url, "http://127.0.0.1"),
        route = decodeURIComponent(url.pathname),
        q = url.searchParams;
      const post = req.method === "POST";
      if (!post && !["GET", "HEAD"].includes(req.method)) return json(405, { error: "Method" });
      if (!post) {
        if (route === "/assets/logo.png" || route === "/Moment-logo.png")
          return sendFile(req, res, path.join(base, process.resourcesPath === base ? "build" : "../assets", "icon.png"));
        if (route === "/" || (/^\/(js|styles|assets)\/[\w./-]+$/.test(route) && !route.includes("..")))
          return sendFile(req, res, path.join(base, process.resourcesPath === base ? "web" : "frontend", route === "/" ? "index.html" : route));
      }
      const media = !post && /^\/(media\/|thumb\/|library\/(file|thumb)$)/.test(route);
      if (req.headers["x-moment-token"] !== token && !(media && q.get("token") === token))
        return json(401, { error: "Unauthorized" });
      if (media) {
        const name = q.get("file") || route.split("/").slice(2).join("/");
        const file = safe(c.root, name);
        if (route.startsWith("/thumb/") || route === "/library/thumb") {
          const width = Number(q.get("w") || 480);
          if (!Number.isInteger(width) || width < 1 || width > 4096) throw Error("Invalid width");
          if (thumbnail) {
            const png = await thumbnail(file, width);
            if (png?.length) return res.writeHead(200, { "Content-Type": "image/png" }).end(png);
          }
        }
        return sendFile(req, res, file, true);
      }
      const core = /^\/(health|perf|ambiance|system\/(perf|ambiance)|settings(\/(get|update|reset))?|ai\/(status|test)|library\/(formats|root\/(get|set)|summary|media|items|list|query|music(\/(list|delete))?|tags(\/list)?|trash\/(list|delete|remove|purge|restore)))$/;
      if (!core.test(route) && /^\/(cloud|ai|tasks|studio|multitrack|audio|lyrics|library|desktop|system|photo|video|media|docs|doc)(\/|$)/.test(route))
        return python.forward(req, res, json);
      const parts = [];
      let length = 0;
      for await (const chunk of req) {
        if ((length += chunk.length) > 1024 * 1024) return json(413, { error: "Too large" });
        parts.push(chunk);
      }
      const d = length ? JSON.parse(Buffer.concat(parts).toString()) : {};
      if (post && route === "/library/root/set" && config) {
        if (!path.isAbsolute(d.path)) throw Error("Absolute path required");
        const created = !fs.existsSync(d.path);
        if (created && d.create_if_missing === false) throw Error("Missing directory");
        const next = new Catalog(path.resolve(d.path));
        try {
          atomic(config, next.root);
        } catch (e) {
          next.db.close();
          throw e;
        }
        c.db.close();
        c = next;
        return json(200, { root: c.root, created });
      }
      if (d.root && path.resolve(d.root) !== c.root) throw Error("Library changed");
      const result = await api(c, route, d, post);
      return result === undefined ? json(404, { error: "Unsupported route" }) : json(200, result);
    } catch (e) {
      json(e.code === "ENOENT" ? 404 : 400, { error: e.message });
    }
  });
  server.once("close", () => { python.stop(); c.db.close(); });
  await new Promise((resolve, reject) => server.once("error", reject).listen(0, "127.0.0.1", resolve));
  return { origin: "http://127.0.0.1:" + server.address().port, root: c.root, token, server };
}
module.exports = { startBackend };
