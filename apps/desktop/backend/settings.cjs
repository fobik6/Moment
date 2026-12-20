const fs = require("node:fs"),
  path = require("node:path");
const { defaults, choices } = require("./defaults.json");
const { atomic } = require("./catalog.cjs");

const aiService = require("./ai.cjs");
let pending = Promise.resolve();
module.exports = function settingsRequest(...args) {
  const result = pending.then(() => readSettings(...args));
  pending = result.catch(() => {});
  return result;
};

async function readSettings(root, action, patch) {
  const file = path.join(root, ".moment-settings.json");
  const settings = structuredClone(defaults);
  function merge(values) {
    for (const [section, fields] of Object.entries(settings)) {
      for (const [key, current] of Object.entries(fields)) {
        let value = values?.[section]?.[key];
        if (typeof value !== typeof current) continue;
        if (key === "has_api_key") continue;
        if (key === "api_model") value = value.trim();
        if (key === "api_base" && (value = value.trim())) {
          if (!/^https?:\/\/[^/]+/i.test(value) || /[\s\\?#\x00-\x1f]/.test(value)) continue;
          try {
            const url = new URL(value);
            if (url.username || url.password || url.port === "0") continue;
          } catch { continue; }
          value = value.replace(/\/+$/, "");
        }
        if (choices[key] && !choices[key].includes(value)) continue;
        if (key.startsWith("custom_") && !/^#[a-f0-9]{6}$/i.test(value)) continue;
        if (key === "festival_duration_sec" && (!Number.isInteger(value) || value < 0 || value > 60))
          continue;
        if (key === "card_min") value = Math.round(Math.max(168, Math.min(280, value)));
        if (key === "default_volume") value = Math.max(0, Math.min(1, value));
        fields[key] = value;
      }
    }
  }
  if (action !== "reset" && fs.existsSync(file)) {
    try {
      merge(JSON.parse(fs.readFileSync(file, "utf8")));
    } catch (e) {
      if (!(e instanceof SyntaxError)) throw e;
    }
  }
  if (action === "update") merge(patch);
  const input = action === "update" ? patch?.ai : {};
  const hasKey = await aiService(root, settings.ai, "credentials", {
    clear_api_key: action === "reset" || input?.clear_api_key === true,
    api_key: typeof input?.api_key === "string" ? input.api_key : "",
  });
  if (action !== "get") atomic(file, JSON.stringify(settings, null, 2));
  settings.ai.has_api_key = hasKey;
  return { settings };
};
