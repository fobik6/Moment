(function () {
  const params = new URLSearchParams(window.location.search);
  const TOKEN = params.get("token") || "";
  let currentRoot = params.get("root") || "";

  let reqCounter = 0;
  const pendingReplies = new Map();

  window.__momentNativeReply = function (id, payload) {
    const resolver = pendingReplies.get(id);
    if (resolver) {
      pendingReplies.delete(id);
      resolver(payload);
    }
  };

  function hasNativeBridge() {
    return Boolean(window.chrome && window.chrome.webview && window.chrome.webview.postMessage);
  }

  function postNative(msg) {
    if (window.momentElectron) {
      if (msg.type === "shell:open") {
        if (/^https?:\/\//i.test(msg.path)) {
          window.momentElectron.openExternal(msg.path).catch(console.error);
          return true;
        }
        apiRequest("/desktop/open", { method: "POST", body: { path: msg.path } }).catch(console.error);
        return true;
      }
      if (["win:min", "win:max", "win:toggle-max", "win:close", "win:drag"].includes(msg.type)) {
        window.momentElectron.postMessage(msg);
        return true;
      }
      return false;
    }
    if (hasNativeBridge()) {
      window.chrome.webview.postMessage(msg);
      return true;
    }
    return false;
  }

  function callNative(msg) {
    if (window.momentElectron && msg.type === "dialog:pick-folder") {
      return window.momentElectron.pickFolder(msg.title).then(path => ({ path }));
    }
    return new Promise((resolve) => {
      if (!hasNativeBridge()) {
        resolve(null);
        return;
      }
      const id = "req_" + (++reqCounter) + "_" + Date.now();
      pendingReplies.set(id, resolve);
      window.chrome.webview.postMessage(Object.assign({}, msg, { id }));
    });
  }

  async function apiRequest(path, options) {
    const opts = options || {};
    const method = opts.method || "GET";
    const headers = Object.assign({}, opts.headers || {});
    if (TOKEN) {
      headers["X-Moment-Token"] = TOKEN;
    }
    let body = undefined;
    if (opts.body !== undefined) {
      headers["Content-Type"] = "application/json";
      body = JSON.stringify(opts.body);
    }
    const resp = await fetch(path, { method, headers, body, signal: opts.signal });
    const text = await resp.text();
    let data = null;
    try {
      data = text ? JSON.parse(text) : {};
    } catch (_) {
      data = { raw: text };
    }
    if (!resp.ok) {
      const msg = (data && (data.error || data.message)) || ("HTTP " + resp.status);
      throw new Error(msg);
    }
    return data;
  }

  function fileUrl(file) {
    const qs = new URLSearchParams({
      root: currentRoot,
      file: file || "",
      token: TOKEN
    });
    return "/library/file?" + qs.toString();
  }

  function thumbUrl(file, width) {
    const qs = new URLSearchParams({
      root: currentRoot,
      file: file || "",
      w: String(width || 480),
      token: TOKEN
    });
    return "/library/thumb?" + qs.toString();
  }

  window.MomentAPI = {
    token: TOKEN,
    root: currentRoot,
    setRoot: (newRoot) => {
      currentRoot = newRoot ? String(newRoot) : "";
      window.MomentAPI.root = currentRoot;
    },
    get: (path) => apiRequest(path, { method: "GET" }),
    post: (path, body, signal) => apiRequest(path, { method: "POST", body, signal }),
    importUpload: (root, filesPayload, options) => {
      const opts = options || {};
      return apiRequest("/library/import-upload", {
        method: "POST",
        body: {
          root: root || currentRoot,
          channel: opts.channel || "all",
          category_id: opts.category_id || "",
          files: Array.isArray(filesPayload) ? filesPayload : []
        }
      });
    },
    docsSummary: (root) => apiRequest("/library/docs/summary", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    docsLibraryView: (root) => apiRequest("/library/docs/library-view", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    docsAssign: (root, mediaIds, categoryId) => apiRequest("/library/docs/assign", {
      method: "POST",
      body: {
        root: root || currentRoot,
        media_ids: Array.isArray(mediaIds) ? mediaIds : [mediaIds],
        category_id: categoryId || ""
      }
    }),
    docsAutoClassify: (root) => apiRequest("/library/docs/auto-classify", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    createCategory: (root, name, color) => apiRequest("/library/tags/create", {
      method: "POST",
      body: { root: root || currentRoot, name, color: color || "#38bdf8" }
    }),
    renameCategory: (root, id, name, color) => apiRequest("/library/tags/rename", {
      method: "POST",
      body: { root: root || currentRoot, id, name, color }
    }),
    deleteCategory: (root, id) => apiRequest("/library/tags/delete", {
      method: "POST",
      body: { root: root || currentRoot, id }
    }),
    musicDelete: (root, id) => apiRequest("/library/music/delete", {
      method: "POST",
      body: { root: root || currentRoot, id }
    }),
    musicLyrics: (root, id, regenerate = false) => apiRequest("/library/music/lyrics", {
      method: "POST",
      body: { root: root || currentRoot, id, regenerate: Boolean(regenerate) }
    }),
    musicLyricsSave: (root, id, rawLrc) => apiRequest("/library/music/lyrics/save", {
      method: "POST",
      body: { root: root || currentRoot, id, raw_lrc: rawLrc }
    }),
    cloudProviders: (root) => apiRequest("/cloud/providers", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    cloudOAuth: (root, providerId) => apiRequest("/cloud/oauth", {
      method: "POST",
      body: { root: root || currentRoot, provider_id: providerId }
    }),
    cloudOAuthConfig: (payload) => apiRequest("/cloud/oauth/config", {
      method: "POST",
      body: Object.assign({ root: currentRoot }, payload || {})
    }),
    cloudOpenOfficial: (provider, target) => apiRequest("/cloud/open-official", {
      method: "POST",
      body: { provider, target: target || "official" }
    }),
    cloudConnect: (payload) => apiRequest("/cloud/connect", {
      method: "POST",
      body: Object.assign({ root: currentRoot }, payload || {})
    }),
    cloudDisconnect: (root, providerId) => apiRequest("/cloud/disconnect", {
      method: "POST",
      body: { root: root || currentRoot, provider_id: providerId }
    }),
    cloudSettings: (payload) => apiRequest("/cloud/settings", {
      method: "POST",
      body: Object.assign({ root: currentRoot }, payload || {})
    }),
    cloudNetwork: (payload) => apiRequest("/cloud/network", {
      method: "POST",
      body: Object.assign({ root: currentRoot }, payload || {})
    }),
    cloudCacheClear: (root) => apiRequest("/cloud/clear", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    cloudSync: (root, providerId) => apiRequest("/cloud/sync", {
      method: "POST",
      body: { root: root || currentRoot, provider_id: providerId }
    }),
    cloudControl: (root, taskId, command) => apiRequest("/cloud/control", {
      method: "POST",
      body: { root: root || currentRoot, task_id: taskId, command }
    }),
    cloudFiles: (root, providerId) => apiRequest("/cloud/files", {
      method: "POST",
      body: { root: root || currentRoot, provider_id: providerId }
    }),
    cloudUploadFromLibrary: (root, providerId, mediaIds) => apiRequest("/cloud/upload-from-library", {
      method: "POST",
      body: {
        root: root || currentRoot,
        provider_id: providerId,
        media_ids: Array.isArray(mediaIds) ? mediaIds : [mediaIds]
      }
    }),
    cloudDownloadToLibrary: (root, providerId, fileNames) => apiRequest("/cloud/download-to-library", {
      method: "POST",
      body: {
        root: root || currentRoot,
        provider_id: providerId,
        file_names: Array.isArray(fileNames) ? fileNames : [fileNames]
      }
    }),
    cloudTransfer: (payload) => apiRequest("/cloud/transfer", {
      method: "POST",
      body: Object.assign({ root: currentRoot }, payload || {})
    }),
    cloudTransfersList: (root) => apiRequest("/cloud/transfers/list", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    cloudTransfersClear: (root) => apiRequest("/cloud/transfers/clear", {
      method: "POST",
      body: { root: root || currentRoot }
    }),
    fileUrl,
    thumbUrl,
    libraryStage: stage => postNative({ type: "library:" + stage }),
    winMin: () => postNative({ type: "win:min" }),
    winMax: () => postNative({ type: "win:max" }),
    winClose: () => postNative({ type: "win:close" }),
    winDrag: () => postNative({ type: "win:drag" }),
    pickFiles: (filter, multi) => callNative({ type: "dialog:pick", filter: filter || "All Files (*.*)|*.*", multi: multi !== false }),
    pickFolder: (title) => callNative({ type: "dialog:pick-folder", title: title || "选择媒体库目录" }).then((r) => (r && r.path) ? r.path : ""),
    saveFile: (filter, defaultName) => callNative({ type: "dialog:save", filter: filter || "All Files (*.*)|*.*", defaultName: defaultName || "" }),
    openPath: (path) => postNative({ type: "shell:open", path }),
    openInShell: (path) => postNative({ type: "shell:open", path })
  };
})();
