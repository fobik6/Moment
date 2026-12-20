import { api, state, $, invalidateViewCache } from "./state.js";

function svgIcon(paths, size = 16, extra = "") {
  return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" ${extra}>${paths}</svg>`;
}

export const ICONS = {
  sun: (s = 16) => svgIcon('<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M4.93 19.07l1.41-1.41M17.66 6.34l1.41-1.41"/>', s),
  moon: (s = 16) => svgIcon('<path d="M21 12.79A9 9 0 1 1 11.21 3a7 7 0 0 0 9.79 9.79z"/>', s),
  heart: (s = 14) => svgIcon('<path d="M12 20.5l-1.45-1.32C5.4 14.56 2 11.48 2 7.75 2 4.92 4.24 3 6.95 3c1.54 0 3.04.74 4.05 1.9C12.01 3.74 13.51 3 15.05 3 17.76 3 20 4.92 20 7.75c0 3.73-3.4 6.81-8.55 11.44L12 20.5z"/>', s),
  heartFilled: (s = 14) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20.5l-1.45-1.32C5.4 14.56 2 11.48 2 7.75 2 4.92 4.24 3 6.95 3c1.54 0 3.04.74 4.05 1.9C12.01 3.74 13.51 3 15.05 3 17.76 3 20 4.92 20 7.75c0 3.73-3.4 6.81-8.55 11.44L12 20.5z"/></svg>`,
  pencil: (s = 14) => svgIcon('<path d="M12 20h9"/><path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z"/>', s),
  trash: (s = 14) => svgIcon('<polyline points="3 6 5 6 21 6"/><path d="M8 6V4a1.5 1.5 0 0 1 1.5-1.5h5A1.5 1.5 0 0 1 16 4v2"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/>', s),
  play: (s = 18) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><polygon points="6 4 20 12 6 20 6 4"/></svg>`,
  pause: (s = 16) => svgIcon('<rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/>', s),
  prev: (s = 16) => svgIcon('<polygon points="19 20 9 12 19 4 19 20"/><line x1="5" y1="19" x2="5" y2="5"/>', s),
  next: (s = 16) => svgIcon('<polygon points="5 4 15 12 5 20 5 4"/><line x1="19" y1="5" x2="19" y2="19"/>', s),
  scissors: (s = 14) => svgIcon('<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><line x1="20" y1="4" x2="8.12" y2="15.88"/><line x1="14.47" y1="14.48" x2="20" y2="20"/><line x1="8.12" y1="8.12" x2="12" y2="12"/>', s),
  music: (s = 15) => svgIcon('<path d="M9 18V5l12-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="18" cy="16" r="3"/>', s),
  sliders: (s = 15) => svgIcon('<line x1="4" y1="21" x2="4" y2="14"/><line x1="4" y1="10" x2="4" y2="3"/><line x1="12" y1="21" x2="12" y2="12"/><line x1="12" y1="8" x2="12" y2="3"/><line x1="20" y1="21" x2="20" y2="16"/><line x1="20" y1="12" x2="20" y2="3"/><line x1="1" y1="14" x2="7" y2="14"/><line x1="9" y1="8" x2="15" y2="8"/><line x1="17" y1="16" x2="23" y2="16"/>', s),
  plus: (s = 14) => svgIcon('<line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/>', s),
  search: (s = 16) => svgIcon('<circle cx="11" cy="11" r="7"/><line x1="20" y1="20" x2="16.65" y2="16.65"/>', s),
  copy: (s = 16) => svgIcon('<rect x="9" y="9" width="13" height="13" rx="2"/><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"/>', s),
  users: (s = 16) => svgIcon('<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>', s),
  activity: (s = 16) => svgIcon('<polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>', s),
  zap: (s = 16) => svgIcon('<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>', s),
  rotateCcw: (s = 14) => svgIcon('<polyline points="1 4 1 10 7 10"/><path d="M3.51 15a9 9 0 1 0 2.13-9.36L1 10"/>', s),
  fileText: (s = 20) => svgIcon('<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><polyline points="14 3 14 8 19 8"/><line x1="9" y1="13" x2="15" y2="13"/><line x1="9" y1="17" x2="13" y2="17"/>', s),
  fileCode: (s = 20) => svgIcon('<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><polyline points="14 3 14 8 19 8"/><polyline points="10 13 8 15 10 17"/><polyline points="14 13 16 15 14 17"/>', s),
  video: (s = 13) => svgIcon('<rect x="3" y="5" width="14" height="14" rx="2.5"/><path d="M17 10l4-2.5v9L17 14"/>', s),
  folderOpen: (s = 24) => svgIcon('<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/>', s),
  info: (s = 14) => svgIcon('<circle cx="12" cy="12" r="9"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/>', s),
  tag: (s = 14) => svgIcon('<path d="M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z"/><line x1="7" y1="7" x2="7.01" y2="7"/>', s),
  grid: (s = 14) => svgIcon('<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>', s),
  sparkles: (s = 15) => svgIcon('<path d="M12 3l1.6 4.4L18 9l-4.4 1.6L12 15l-1.6-4.4L6 9l4.4-1.6L12 3z"/><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8L19 15z"/>', s),
  externalLink: (s = 14) => svgIcon('<path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/>', s),
  palette: (s = 15) => svgIcon('<circle cx="13.5" cy="6.5" r=".5" fill="currentColor"/><circle cx="17.5" cy="10.5" r=".5" fill="currentColor"/><circle cx="8.5" cy="7.5" r=".5" fill="currentColor"/><circle cx="6.5" cy="12.5" r=".5" fill="currentColor"/><path d="M12 2C6.5 2 2 6.5 2 12s4.5 10 10 10c.926 0 1.648-.746 1.648-1.688 0-.437-.18-.835-.437-1.125-.29-.289-.438-.652-.438-1.125a1.64 1.64 0 0 1 1.668-1.668h1.996c3.051 0 5.555-2.503 5.555-5.554C21.965 6.012 17.461 2 12 2z"/>', s),
  image: (s = 15) => svgIcon('<rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8.5" cy="8.5" r="1.5"/><path d="M21 15l-5-5L5 21"/>', s),
  hardDrive: (s = 15) => svgIcon('<line x1="22" y1="12" x2="2" y2="12"/><path d="M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/><line x1="6" y1="16" x2="6.01" y2="16"/><line x1="10" y1="16" x2="10.01" y2="16"/>', s),
  shield: (s = 15) => svgIcon('<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>', s),
  filmTimeline: (s = 15) => svgIcon('<rect x="2" y="4" width="20" height="16" rx="2.5"/><line x1="7" y1="4" x2="7" y2="20"/><line x1="17" y1="4" x2="17" y2="20"/><line x1="2" y1="12" x2="22" y2="12"/>', s),
  fileSheet: (s = 15) => svgIcon('<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><polyline points="14 3 14 8 19 8"/><line x1="8" y1="13" x2="16" y2="13"/><line x1="8" y1="17" x2="16" y2="17"/><line x1="12" y1="13" x2="12" y2="19"/>', s),
  fileSlide: (s = 15) => svgIcon('<rect x="3" y="4" width="18" height="12" rx="2"/><line x1="12" y1="16" x2="12" y2="20"/><line x1="8" y1="20" x2="16" y2="20"/><polyline points="8 11 11 8.5 13.5 10.5 16 8"/>', s),
  fileArchive: (s = 15) => svgIcon('<path d="M21 8v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8"/><rect x="2" y="3" width="20" height="5" rx="1"/><line x1="10" y1="12" x2="14" y2="12"/>', s),
  fileGeneric: (s = 15) => svgIcon('<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><polyline points="14 3 14 8 19 8"/>', s),
  layers: (s = 14) => svgIcon('<polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/>', s),
  folderPlus: (s = 14) => svgIcon('<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/><line x1="12" y1="11" x2="12" y2="17"/><line x1="9" y1="14" x2="15" y2="14"/>', s),
  check: (s = 13) => svgIcon('<polyline points="20 6 9 17 4 12"/>', s),
  x: (s = 12) => svgIcon('<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>', s),
  alertTriangle: (s = 20) => svgIcon('<path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>', s)
};

export function toast(msg) {
  const el = $("toast");
  el.textContent = msg;
  el.classList.add("show");
  clearTimeout(toast._t);
  toast._t = setTimeout(() => el.classList.remove("show"), 2600);
}

export function escHtml(s) {
  return String(s == null ? "" : s)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

export function mediaPath(item) {
  return item.path || item.full_path || item.rel_path || item.file || "";
}

export function mediaRel(item) {
  return item.rel_path || item.file || item.path || "";
}

export function mediaName(item) {
  return item.name || item.title || (mediaRel(item).split(/[\\/]/).pop()) || "未命名";
}

export function mediaKind(item) {
  if (!item) return "photo";
  const raw = String(item.kind || "").toLowerCase().trim();
  if (raw === "image" || raw === "photo") return "photo";
  if (raw === "video" || raw === "audio" || raw === "document") return raw;
  if (item.video) return "video";
  if (item.audio) return "audio";
  if (item.document) return "document";
  return "photo";
}

export function fileExt(item) {
  const name = mediaName(item);
  const idx = name.lastIndexOf(".");
  if (idx <= 0 || idx === name.length - 1) return "DOC";
  return name.slice(idx + 1).toUpperCase().slice(0, 6);
}

export function docCategoryMeta(ext) {
  const e = ext.toUpperCase();
  if (["MD", "MARKDOWN", "TXT", "LOG", "RTF"].includes(e)) {
    return { label: "文本笔记", icon: ICONS.fileText(20), color: "#38bdf8", tint: "rgba(56, 189, 248, 0.14)" };
  }
  if (["PDF"].includes(e)) {
    return { label: "PDF 文档", icon: ICONS.fileText(20), color: "#f43f5e", tint: "rgba(244, 63, 94, 0.14)" };
  }
  if (["DOC", "DOCX", "WPS", "PAGES"].includes(e)) {
    return { label: "办公文档", icon: ICONS.fileText(20), color: "#6366f1", tint: "rgba(99, 102, 241, 0.14)" };
  }
  if (["XLS", "XLSX", "CSV"].includes(e)) {
    return { label: "数据表格", icon: ICONS.fileText(20), color: "#10b981", tint: "rgba(16, 185, 129, 0.14)" };
  }
  if (["JS", "TS", "PY", "JSON", "YAML", "YML", "HTML", "CSS", "SQL", "SH", "CS", "CPP", "JAVA", "GO", "RS"].includes(e)) {
    return { label: "代码文件", icon: ICONS.fileCode(20), color: "#a855f7", tint: "rgba(168, 85, 247, 0.14)" };
  }
  return { label: "文档资料", icon: ICONS.fileText(20), color: "#fb923c", tint: "rgba(251, 146, 60, 0.14)" };
}

export function formatSize(bytes) {
  if (!bytes && bytes !== 0) return "";
  const units = ["B", "KB", "MB", "GB"];
  let v = Number(bytes);
  if (Number.isNaN(v)) return "";
  let i = 0;
  while (v >= 1024 && i < units.length - 1) {
    v /= 1024;
    i++;
  }
  return v.toFixed(i === 0 ? 0 : 1) + " " + units[i];
}

export function formatShortDate(item) {
  const raw = item.created_at || item.mtime || item.date || "";
  if (!raw) return "";
  if (typeof raw === "number") {
    const d = new Date(raw > 1e12 ? raw : raw * 1000);
    if (!Number.isNaN(d.getTime())) return d.toISOString().slice(0, 10);
  }
  return String(raw).slice(0, 10);
}

export function formatTimelineDate(item) {
  const raw = item.date_label || item.date_day || formatShortDate(item);
  if (!raw) return "较早回忆";
  const m = String(raw).match(/^(\d{4})-(\d{2})-(\d{2})/);
  if (m) return `${m[1]}年${parseInt(m[2], 10)}月${parseInt(m[3], 10)}日`;
  return String(raw);
}

// Titlebar & Window controls
export function initWindowControls() {
  $("winMinBtn").addEventListener("click", () => api.winMin());
  $("winMaxBtn").addEventListener("click", () => api.winMax());
  $("winCloseBtn").addEventListener("click", () => api.winClose());

  const dragEl = $("titlebarDrag");
  dragEl.addEventListener("mousedown", (e) => {
    if (e.button === 0) api.winDrag();
  });
  dragEl.addEventListener("dblclick", () => api.winMax());
}

export function setNavBadge(id, value) {
  const el = $(id);
  if (!el) return;
  const n = Number(value) || 0;
  el.textContent = n > 99 ? "99+" : String(n);
  el.classList.toggle("is-zero", n <= 0);
}

// Summary & Perf
export async function refreshSummary(opts = {}) {
  const force = opts.force !== false;
  const now = Date.now();
  if (!force && now - (state.lastSummaryAt || 0) < 4000) {
    return;
  }
  if (force) {
    invalidateViewCache();
  }
  try {
    const data = await api.post("/library/summary", { root: api.root });
    state.lastSummaryAt = Date.now();
    const counts = data.counts || data || {};
    state.summaryCounts = counts;
    setNavBadge("cntAll", counts.total ?? counts.all ?? 0);
    setNavBadge("cntImage", counts.photos ?? counts.image ?? counts.images ?? 0);
    setNavBadge("cntVideo", counts.videos ?? counts.video ?? 0);
    setNavBadge("cntDoc", counts.documents ?? counts.document ?? 0);
    setNavBadge("cntFav", counts.favorites ?? counts.favorite ?? 0);
    if (counts.music !== undefined) setNavBadge("cntMusic", counts.music);
    if (counts.trash !== undefined) setNavBadge("cntTrash", counts.trash);
  } catch (_) {
  }
}

export function formatPerfChip(p) {
  const rawMem = p && (p.rss_mb ?? p.memory_mb ?? p.mem_mb);
  const memNum = Number(rawMem);
  const memStr = Number.isFinite(memNum) && memNum > 0 ? memNum.toFixed(1) + " MB" : "已连接";

  const rawCpu = p && (p.cpu_percent ?? p.cpu);
  const cpuNum = Number(rawCpu);
  const cpuStr = Number.isFinite(cpuNum) && cpuNum > 0 ? Math.round(cpuNum) + "%" : "空闲";

  return `${memStr} · ${cpuStr}`;
}

export async function refreshPerf() {
  const pill = $("perfPill");
  const perfText = $("perfText");
  try {
    const p = await api.get("/system/perf");
    state.lastPerf = p;
    if (pill) pill.dataset.health = p.busy ? "busy" : "online";
    if (perfText) perfText.textContent = p.busy ? "处理中 · " + p.active_tasks + " 项" : formatPerfChip(p);
  } catch (_) {
    state.lastPerf = null;
    if (pill) pill.dataset.health = "offline";
    if (perfText) perfText.textContent = "本地服务暂时无法连接";
  }
  if (pill && perfText) {
    pill.setAttribute("aria-label", "系统健康状态 · " + perfText.textContent);
  }
}

// Visually Centered Liquid-Glass Confirm Modal
export function showConfirmDialog({
  title = "确认操作",
  message = "",
  confirmText = "确定",
  cancelText = "取消",
  danger = false
} = {}) {
  return new Promise((resolve) => {
    const backdrop = document.createElement("div");
    backdrop.className = "confirm-modal-backdrop";
    backdrop.setAttribute("role", "dialog");
    backdrop.setAttribute("aria-modal", "true");

    const iconSvg = danger ? ICONS.trash(22) : ICONS.info(22);
    backdrop.innerHTML = `
      <div class="confirm-modal-card${danger ? " is-danger" : ""}">
        <div class="confirm-modal-icon${danger ? " is-danger" : ""}">${iconSvg}</div>
        <h3 class="confirm-modal-title">${escHtml(title)}</h3>
        ${message ? `<p class="confirm-modal-message">${escHtml(message)}</p>` : ""}
        <div class="confirm-modal-actions">
          <button type="button" class="confirm-btn confirm-btn-cancel">${escHtml(cancelText)}</button>
          <button type="button" class="confirm-btn confirm-btn-confirm${danger ? " is-danger" : ""}">${escHtml(confirmText)}</button>
        </div>
      </div>
    `;

    const cancelBtn = backdrop.querySelector(".confirm-btn-cancel");
    const confirmBtn = backdrop.querySelector(".confirm-btn-confirm");

    let settled = false;
    const close = (result) => {
      if (settled) return;
      settled = true;
      window.removeEventListener("keydown", onKeyDown, true);
      backdrop.classList.remove("open");
      setTimeout(() => {
        if (backdrop.parentNode) backdrop.parentNode.removeChild(backdrop);
      }, 180);
      resolve(result);
    };

    const onKeyDown = (e) => {
      if (e.key === "Escape") {
        e.preventDefault();
        e.stopPropagation();
        close(false);
      } else if (e.key === "Enter") {
        e.preventDefault();
        e.stopPropagation();
        close(true);
      }
    };

    backdrop.addEventListener("mousedown", (e) => {
      if (e.target === backdrop) close(false);
    });
    cancelBtn.addEventListener("click", () => close(false));
    confirmBtn.addEventListener("click", () => close(true));
    window.addEventListener("keydown", onKeyDown, true);

    document.body.appendChild(backdrop);
    requestAnimationFrame(() => {
      backdrop.classList.add("open");
      confirmBtn.focus();
    });
  });
}

// Visually Centered Liquid-Glass Prompt Modal
export function showPromptDialog({
  title = "输入内容",
  message = "",
  placeholder = "",
  defaultValue = "",
  confirmText = "确定",
  cancelText = "取消"
} = {}) {
  return new Promise((resolve) => {
    const backdrop = document.createElement("div");
    backdrop.className = "confirm-modal-backdrop";
    backdrop.setAttribute("role", "dialog");
    backdrop.setAttribute("aria-modal", "true");

    backdrop.innerHTML = `
      <div class="confirm-modal-card prompt-modal-card">
        <div class="confirm-modal-icon">${ICONS.pencil(20)}</div>
        <h3 class="confirm-modal-title">${escHtml(title)}</h3>
        ${message ? `<p class="confirm-modal-message">${escHtml(message)}</p>` : ""}
        <div class="prompt-modal-field">
          <input type="text" class="prompt-modal-input" placeholder="${escHtml(placeholder)}" value="${escHtml(defaultValue)}" autocomplete="off" spellcheck="false" />
        </div>
        <div class="confirm-modal-actions">
          <button type="button" class="confirm-btn confirm-btn-cancel">${escHtml(cancelText)}</button>
          <button type="button" class="confirm-btn confirm-btn-confirm">${escHtml(confirmText)}</button>
        </div>
      </div>
    `;

    const inputEl = backdrop.querySelector(".prompt-modal-input");
    const cancelBtn = backdrop.querySelector(".confirm-btn-cancel");
    const confirmBtn = backdrop.querySelector(".confirm-btn-confirm");

    let settled = false;
    const close = (result) => {
      if (settled) return;
      settled = true;
      window.removeEventListener("keydown", onKeyDown, true);
      backdrop.classList.remove("open");
      setTimeout(() => {
        if (backdrop.parentNode) backdrop.parentNode.removeChild(backdrop);
      }, 180);
      resolve(result);
    };

    const onKeyDown = (e) => {
      if (e.isComposing) return;
      if (e.key === "Escape") {
        e.preventDefault();
        e.stopPropagation();
        close(null);
      } else if (e.key === "Enter") {
        e.preventDefault();
        e.stopPropagation();
        close(inputEl.value);
      }
    };

    backdrop.addEventListener("mousedown", (e) => {
      if (e.target === backdrop) close(null);
    });
    cancelBtn.addEventListener("click", () => close(null));
    confirmBtn.addEventListener("click", () => close(inputEl.value));
    window.addEventListener("keydown", onKeyDown, true);

    document.body.appendChild(backdrop);
    requestAnimationFrame(() => {
      backdrop.classList.add("open");
      inputEl.focus();
      if (defaultValue) {
        inputEl.select();
      }
    });
  });
}

// Visually Centered Liquid-Glass Alert Modal
export function showAlertDialog({
  title = "提示",
  message = "",
  confirmText = "知道了"
} = {}) {
  return new Promise((resolve) => {
    const backdrop = document.createElement("div");
    backdrop.className = "confirm-modal-backdrop";
    backdrop.setAttribute("role", "alertdialog");
    backdrop.setAttribute("aria-modal", "true");

    backdrop.innerHTML = `
      <div class="confirm-modal-card">
        <div class="confirm-modal-icon">${ICONS.info(22)}</div>
        <h3 class="confirm-modal-title">${escHtml(title)}</h3>
        ${message ? `<p class="confirm-modal-message">${escHtml(message)}</p>` : ""}
        <div class="confirm-modal-actions">
          <button type="button" class="confirm-btn confirm-btn-confirm">${escHtml(confirmText)}</button>
        </div>
      </div>
    `;

    const confirmBtn = backdrop.querySelector(".confirm-btn-confirm");

    let settled = false;
    const close = () => {
      if (settled) return;
      settled = true;
      window.removeEventListener("keydown", onKeyDown, true);
      backdrop.classList.remove("open");
      setTimeout(() => {
        if (backdrop.parentNode) backdrop.parentNode.removeChild(backdrop);
      }, 180);
      resolve();
    };

    const onKeyDown = (e) => {
      if (e.key === "Escape" || e.key === "Enter") {
        e.preventDefault();
        e.stopPropagation();
        close();
      }
    };

    backdrop.addEventListener("mousedown", (e) => {
      if (e.target === backdrop) close();
    });
    confirmBtn.addEventListener("click", () => close());
    window.addEventListener("keydown", onKeyDown, true);

    document.body.appendChild(backdrop);
    requestAnimationFrame(() => {
      backdrop.classList.add("open");
      confirmBtn.focus();
    });
  });
}
