const { execFile } = require("node:child_process");
const path = require("node:path");
const fs = require("node:fs");
const script = path.resolve(__dirname, "../../../services/python-worker/ai_service.py");
const bundled = !fs.existsSync(script) && !!process.resourcesPath;
const worker = bundled && path.join(process.resourcesPath, "worker", process.platform === "win32" ? "MomentWorker.exe" : "MomentWorker");

module.exports = function aiService(root, ai, action, patch = {}) {
  const start = Date.now();
  return new Promise((resolve, reject) => {
    const child = execFile(bundled ? worker : process.platform === "win32" ? "python" : "python3",
      bundled ? ["--ai"] : ["-E", script], { windowsHide: true, timeout: 20000 }, (error, stdout) => {
        if (!error) {
          try { return resolve(JSON.parse(stdout)); } catch {}
        }
        if (action === "test")
          return resolve({ ok: false, message: "Python service unavailable", latency_ms: Date.now() - start });
        if (action === "status")
          return resolve({ ok: false, python_version: "", provider: ai.inference_provider,
            capabilities: { fts5: true, opencv: false, pillow: false, fsrcnn: false },
            has_api_key: ai.has_api_key, api_base: ai.api_base, api_model: ai.api_model, device: ai.python_device });
        if (patch.clear_api_key === true || patch.api_key?.trim())
          return reject(Error("Credential service unavailable"));
        resolve(false);
      });
    child.stdin.on("error", () => {});
    child.stdin.end(JSON.stringify({ root, ai, action, patch }));
  });
};
