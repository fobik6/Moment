const { app, BrowserWindow, ipcMain, dialog, shell, nativeImage } = require("electron");
const fs = require("node:fs");
const path = require("node:path");
const { randomBytes } = require("node:crypto");
const { setTimeout: delay } = require("node:timers/promises");

const base = app.isPackaged ? process.resourcesPath : path.resolve(__dirname, "..");
const token = randomBytes(32).toString("hex");
let server,
  origin,
  win,
  stopping = false;

async function startBackend() {
  const home = app.getPath("home");
  const dir =
    process.platform === "win32"
      ? path.join(process.env.LOCALAPPDATA || path.join(home, "AppData/Local"), "Moment")
      : process.platform === "darwin"
        ? path.join(app.getPath("appData"), "Moment")
        : path.join(process.env.XDG_DATA_HOME || path.join(home, ".local/share"), "moment");
  fs.mkdirSync(dir, { recursive: true });
  const config = path.join(dir, "library-path.txt");
  const legacy = path.join(app.isPackaged ? path.dirname(process.execPath) : base, "library-path.txt");
  let root =
    process.platform === "win32" ? path.join(app.getPath("documents"), "Moment") : path.join(dir, "Library");
  const source = fs.existsSync(config) ? config : legacy;
  if (fs.existsSync(source)) {
    const saved = fs.readFileSync(source, "utf8").trim();
    if (path.isAbsolute(saved) && fs.statSync(saved, { throwIfNoEntry: false })?.isDirectory()) root = saved;
  }
  if (!fs.existsSync(config)) fs.writeFileSync(config, root, "utf8");
  async function thumbnail(file, width) {
    if (process.platform !== "linux") {
      try {
        return (await nativeImage.createThumbnailFromPath(file, { width, height: width })).toPNG();
      } catch {
        /* Fall through to the image decoder. */
      }
    }
    const image = nativeImage.createFromPath(file);
    if (!image.isEmpty()) return image.resize({ width: Math.min(width, image.getSize().width) }).toPNG();
  }
  const { startBackend: listen } = require("./backend/server.cjs");
  const backend = await listen({ base, root, token, config, thumbnail });
  ({ server, origin } = backend);
  return backend.root;
}

app.on("before-quit", () => {
  stopping = true;
  server?.close();
  server?.closeAllConnections();
});
app.on("window-all-closed", () => app.quit());

function trusted(event) {
  return (
    win &&
    !win.isDestroyed() &&
    event.senderFrame === win.webContents.mainFrame &&
    new URL(event.senderFrame.url).origin === origin
  );
}
function toggle() {
  if (win.isMaximized()) win.unmaximize();
  else win.maximize();
}
for (const [name, action] of Object.entries({
  "win:min": () => win.minimize(),
  "win:max": toggle,
  "win:toggle-max": toggle,
  "win:close": () => win.close(),
}))
  ipcMain.on(name, (event) => {
    if (trusted(event)) action();
  });

ipcMain.handle("open-external", (event, value) => {
  if (!trusted(event)) return;
  const url = new URL(value);
  if (["http:", "https:"].includes(url.protocol)) return shell.openExternal(url.href);
});
ipcMain.handle("pick-folder", async (event, title) => {
  if (!trusted(event)) return "";
  const result = await dialog.showOpenDialog(win, { title, properties: ["openDirectory"] });
  return result.filePaths[0] || "";
});

app
  .whenReady()
  .then(async () => {
    const appIcon = path.join(
      app.isPackaged ? path.join(process.resourcesPath, "build") : path.resolve(__dirname, "../../assets"),
      process.platform === "win32" ? "icon.ico" : "icon.png"
    );
    const splashWin = new BrowserWindow({
      width: 1280, height: 820, minWidth: 980, minHeight: 640, frame: false, resizable: false, center: true,
      backgroundColor: "#F7F9FC", alwaysOnTop: false, show: false, icon: appIcon,
      webPreferences: { sandbox: true, contextIsolation: true, backgroundThrottling: false },
    });
    const opened = performance.now();
    const cancelStartup = () => { if (!stopping) app.quit(); };
    splashWin.once("closed", cancelStartup);
    splashWin.once("ready-to-show", () => {
      if (!stopping && !splashWin.isDestroyed()) splashWin.show();
    });
    await splashWin.loadFile(path.join(__dirname, "splash.html"));
    if (!stopping && !splashWin.isDestroyed() && !splashWin.isVisible()) splashWin.show();
    async function progress(percent, message) {
      if (stopping || splashWin.isDestroyed()) return;
      await splashWin.webContents.executeJavaScript(
        `window.setProgress(${percent}, ${JSON.stringify(message)})`
      );
    }
    await progress(18, "正在启动本地核心服务");
    if (stopping) return;
    const timeout = setTimeout(() => fail(new Error("Backend startup timed out")), 45000);
    const root = await startBackend().finally(() => clearTimeout(timeout));
    if (stopping) return;
    await progress(55, "正在连接媒体库");
    if (stopping) return;
    const splashBounds = splashWin.isDestroyed() ? { width: 1280, height: 820 } : splashWin.getBounds();
    win = new BrowserWindow({
      show: false,
      x: splashBounds.x,
      y: splashBounds.y,
      width: splashBounds.width || 1280,
      height: splashBounds.height || 820,
      minWidth: 980,
      minHeight: 640,
      center: splashBounds.x === undefined,
      frame: false,
      backgroundColor: "#F7F9FC",
      icon: appIcon,
      webPreferences: {
        preload: path.join(__dirname, "preload.cjs"),
        contextIsolation: true,
        nodeIntegration: false,
        sandbox: true,
        backgroundThrottling: false,
      },
    });
    win.webContents.setWindowOpenHandler(() => ({ action: "deny" }));
    win.webContents.on("will-navigate", (event, url) => {
      if (new URL(url).origin !== origin) event.preventDefault();
    });
    win.webContents.once("dom-ready", () => {
      progress(85, "正在渲染界面").catch(fail);
    });
    const readyToShow = new Promise((resolve) => {
      win.once("ready-to-show", resolve);
      setTimeout(resolve, 4000);
    });
    await win.loadURL(origin + "/?" + new URLSearchParams({ token, root }));
    await readyToShow;
    if (!stopping && !win.isDestroyed()) {
      await win.webContents
        .executeJavaScript("new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))")
        .catch(() => {});
    }
    await delay(Math.max(0, 950 - (performance.now() - opened)));
    await progress(100, "映集已就绪");
    await delay(180);
    if (stopping || win.isDestroyed()) return;
    if (!splashWin.isDestroyed()) {
      win.setBounds(splashWin.getBounds());
      splashWin.setAlwaysOnTop(true, "screen-saver");
    }
    win.show();
    await delay(60);
    splashWin.removeListener("closed", cancelStartup);
    if (!splashWin.isDestroyed()) {
      for (const opacity of [0.85, 0.68, 0.5, 0.32, 0.16, 0]) {
        if (splashWin.isDestroyed()) break;
        splashWin.setOpacity(opacity);
        await delay(22);
      }
      if (!splashWin.isDestroyed()) splashWin.destroy();
    }
    if (!win.isDestroyed()) win.focus();
  })
  .catch(fail);

function fail(error) {
  if (stopping) return;
  dialog.showErrorBox("Moment", error.message.replaceAll(token, "[redacted]"));
  app.quit();
}
