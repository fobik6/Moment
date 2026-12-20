const test = require("node:test"),
  assert = require("node:assert/strict");
const fs = require("node:fs"),
  path = require("node:path"),
  os = require("node:os");
const { startBackend } = require("./server.cjs");
const { DatabaseSync } = require("node:sqlite");
async function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "moment-"));
  const write = (name, data) => fs.writeFileSync(path.join(root, name), data);
  write(
    "library.xml",
    "<ArrayOfMemory><Memory><Id>1</Id><Name>A &amp; B</Name><File>a.jpg</File><Added>2025-01-01</Added><Favorite>true</Favorite><TagIds><string>red</string></TagIds></Memory><Memory><Id>2</Id><Name>B</Name><File>b.mp4</File><Video>true</Video></Memory></ArrayOfMemory>",
  );
  write(
    "categories.xml",
    "<ArrayOfCategory><Category><Id>red</Id><Name>Red</Name></Category></ArrayOfCategory>",
  );
  write(
    "music-library.xml",
    "<ArrayOfMusicItem><MusicItem><Id>3</Id><Name>C</Name><File>c.mp3</File><Artist>Test</Artist></MusicItem></ArrayOfMusicItem>",
  );
  for (const name of ["a.jpg", "b.mp4", "c.mp3"]) write(name, "0123456789");
  const { origin, token, server } = await startBackend({ root });
  t.after(async () => {
    await new Promise((done) => server.close(done));
    fs.rmSync(root, { recursive: true, force: true });
  });
  const headers = { "X-Moment-Token": token };
  async function api(route, data) {
    const r = await fetch(origin + route, {
      headers,
      ...(data ? { method: "POST", body: JSON.stringify({ root, ...data }) } : {}),
    });
    const body = await r.json();
    assert.equal(r.status, 200, route + JSON.stringify(body));
    return body;
  }
  return { api, origin, headers, token, root, write };
}
test("static web, authentication and byte ranges", async (t) => {
  const { api, origin, token, headers } = await fixture(t);
  for (const route of ["/", "/styles/app.css", "/js/api.js", "/assets/logo.png"]) {
    const r = await fetch(origin + route);
    assert.equal(r.status, 200);
    assert.ok((await r.arrayBuffer()).byteLength);
  }
  assert.equal((await api("/health")).status, "ok");
  assert.equal((await fetch(origin + "/health")).status, 401);
  for (const route of ["/thumb/a.jpg", "/library/thumb?file=a.jpg&w=120"])
    assert.equal(await (await fetch(origin + route, { headers })).text(), "0123456789");
  for (const [route, range, expected] of [
    ["/media/b.mp4", "bytes=2-5", "2345"],
    ["/library/file?file=c.mp3", "bytes=-3", "789"],
  ]) {
    const r = await fetch(origin + route + (route.includes("?") ? "&" : "?") + "token=" + token, {
      headers: { Range: range },
    });
    assert.equal(r.status, 206);
    assert.equal(await r.text(), expected);
  }
  assert.equal(
    (await fetch(origin + "/media/b.mp4", { headers: { ...headers, Range: "bytes=11-" } })).status,
    416,
  );
  assert.equal((await fetch(origin + "/library/file?file=..%2Fsecret", { headers })).status, 400);
});
test("summary, pages, tags, music, settings and system", async (t) => {
  const { api } = await fixture(t);
  const s = await api("/library/summary", {});
  assert.deepEqual([s.total, s.video, s.image, s.music, s.favorite], [2, 1, 1, 1, 1]);
  assert.equal((await api("/library/media", { limit: 1, offset: 1 })).items[0].id, "2");
  assert.equal((await api("/library/query", { tag_id: "red" })).items[0].name, "A & B");
  for (const r of ["/library/tags", "/library/tags/list"])
    assert.equal((await api(r, {})).categories[0].id, "red");
  for (const r of ["/library/music", "/library/music/list"])
    assert.equal((await api(r, {})).items[0].file, "c.mp3");
  await api("/settings", { settings: { audio: { loop: true } } });
  assert.equal((await api("/settings")).settings.audio.loop, true);
  assert.equal((await api("/settings/reset", {})).settings.audio.loop, false);
  assert.ok((await api("/ambiance")).season.id);
  assert.ok((await api("/perf")).rss);
});
test("music sidecars, collision-safe restore, SQLite and mirrors", async (t) => {
  const { api, root, write } = await fixture(t);
  const ids = { media_ids: ["3"] };
  assert.ok((await api("/library/music/delete", { id: "3" })).trashed);
  assert.equal((await api("/library/trash/list", {})).items[0].music, true);
  assert.ok(fs.existsSync(path.join(root, ".trash/c.mp3.deleted.xml")));
  assert.equal(fs.existsSync(path.join(root, "c.mp3")), false);
  write("c.mp3", "new");
  assert.equal((await api("/library/trash/restore", ids)).restored, 1);
  assert.equal(fs.readFileSync(path.join(root, "c.mp3"), "utf8"), "new");
  assert.match(fs.readFileSync(path.join(root, "music-library.xml"), "utf8"), /<Artist>Test/);
  const db = new DatabaseSync(path.join(root, "moment.sqlite"), { readOnly: true });
  try {
    assert.equal(db.prepare("SELECT count(*) n FROM records WHERE kind='music'").get().n, 1);
  } finally {
    db.close();
  }
  await api("/library/music/delete", { id: "3" });
  assert.equal((await api("/library/trash/delete", ids)).purged, 1);
  await api("/library/trash/remove", { media_ids: ["1", "2"] });
  assert.equal((await api("/library/trash/purge", {})).purged, 2);
  assert.equal((await api("/library/trash/list", {})).total, 0);
});
test("shared audio stays available to media", async (t) => {
  const { api, root } = await fixture(t);
  const db = new DatabaseSync(path.join(root, "moment.sqlite"));
  db.exec("UPDATE records SET file='c.mp3',payload=replace(payload,'a.jpg','c.mp3') WHERE id='1'");
  db.close();
  await api("/library/music/delete", { id: "3" });
  assert.ok(fs.existsSync(path.join(root, "c.mp3")));
  assert.ok(fs.existsSync(path.join(root, ".trash/c.mp3")));
});

test("AI credentials, settings and local readiness", async (t) => {
  const { root, api } = await fixture(t);
  await api("/settings", { ai: { api_key: "private-marker", python_device: "cpu",
    api_base: "https://example.org/v1/", api_model: "demo" } });
  const saved = await api("/settings");
  assert.equal(saved.settings.ai.has_api_key, true);
  assert.ok(!JSON.stringify(saved).includes("private-marker"));
  assert.ok(!fs.readFileSync(path.join(root, ".moment-settings.json"), "utf8").includes("private-marker"));
  const status = await api("/ai/status");
  assert.equal(status.device, "cpu");
  assert.equal(status.api_base, "https://example.org/v1");
  assert.equal(status.capabilities.fts5, true);
  assert.equal((await api("/ai/test", {})).ok, true);
  await api("/settings", { ai: { clear_api_key: true, has_api_key: true } });
  assert.equal((await api("/settings")).settings.ai.has_api_key, false);
});
