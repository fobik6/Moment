const { spawn } = require("node:child_process");
const { createInterface } = require("node:readline");
const http = require("node:http");
const path = require("node:path");

module.exports = function pythonBridge(base, token) {
  const worker = path.join(base, "worker", process.platform === "win32" ? "MomentWorker.exe" : "MomentWorker");
  const bundled = process.resourcesPath === base;
  let child, ready;
  function start() {
    if (ready) return ready;
    ready = new Promise((resolve, reject) => {
      const proc = child = spawn(bundled ? worker : process.env.MOMENT_PYTHON || (process.platform === "win32" ? "python" : "python3"),
        bundled ? [] : ["-E", "-u", path.join(base, "../services/python-worker", "local_server.py")], {
          windowsHide: true, stdio: ["ignore", "pipe", "inherit"],
          env: { ...process.env, MOMENT_ELECTRON: "1", MOMENT_ELECTRON_TOKEN: token,
            MOMENT_WEB_DIR: path.join(base, bundled ? "web" : "frontend") }
        });
      const timeout = setTimeout(() => { reject(Error("Startup timeout")); proc.kill(); }, 45000);
      proc.once("error", reject);
      proc.once("close", () => {
        clearTimeout(timeout);
        if (child === proc) child = ready = undefined;
        reject(Error("Python stopped"));
      });
      createInterface({ input: proc.stdout }).on("line", line => {
        try {
          const info = JSON.parse(line);
          if (info.token === token && Number.isInteger(info.port)) {
            clearTimeout(timeout);
            resolve(info.port);
          }
        } catch { /* Ignore diagnostic lines. */ }
      });
    });
    return ready;
  }
  return {
    stop() { child?.kill(); },
    async forward(req, res, json) {
      const unavailable = () => {
        if (res.headersSent) return res.destroy();
        json(503, { ok: false, error: "Python service unavailable. Check Python and services/python-worker/requirements.txt." });
      };
      let port;
      try { port = await start(); } catch { return unavailable(); }
      if (res.destroyed) return;
      const headers = { "X-Moment-Token": token };
      for (const key of ["content-type", "content-length", "range"])
        if (req.headers[key]) headers[key] = req.headers[key];
      const upstream = http.request({ host: "127.0.0.1", port, method: req.method,
        path: req.url, headers, agent: false }, response => {
        res.writeHead(response.statusCode, response.headers);
        response.on("error", () => res.destroy()).pipe(res);
      });
      upstream.on("error", unavailable);
      res.on("close", () => upstream.destroy());
      req.pipe(upstream);
    }
  };
};
