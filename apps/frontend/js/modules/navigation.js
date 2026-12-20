import { api, state, VIEW_TITLES, $, invalidateViewCache } from "./state.js";
import { ICONS, toast, refreshSummary } from "./ui.js";

let indicatorRaf = 0;
let lastIndicatorHeight = -1;

export function updateNavIndicator() {
  if (indicatorRaf) cancelAnimationFrame(indicatorRaf);
  indicatorRaf = requestAnimationFrame(() => {
    indicatorRaf = 0;
    const indicator = $("navIndicator");
    const activeBtn = document.querySelector(".nav-item.active");
    if (!indicator || !activeBtn) return;
    // Batch DOM reads before writes
    const top = activeBtn.offsetTop;
    const height = activeBtn.offsetHeight;
    indicator.style.transform = `translate3d(0, ${top}px, 0)`;
    if (height !== lastIndicatorHeight) {
      lastIndicatorHeight = height;
      indicator.style.height = `${height}px`;
    }
    indicator.style.opacity = "1";
  });
}

let viewEnterRaf = 0;

function triggerViewEnter() {
  const area = $("contentArea");
  if (!area) return;
  if (viewEnterRaf) cancelAnimationFrame(viewEnterRaf);
  area.classList.remove("view-entering");
  viewEnterRaf = requestAnimationFrame(() => {
    viewEnterRaf = 0;
    area.classList.add("view-entering");
  });
}

let multiTrackInstance = null;

function closeMultiTrackEditor() {
  if (multiTrackInstance) {
    try {
      multiTrackInstance.destroy();
    } catch (_) {
    }
    multiTrackInstance = null;
  }
  const main = document.querySelector(".main-content");
  if (main) main.classList.remove("mt-mode");
}

async function openMultiTrackEditor() {
  closeMultiTrackEditor();
  let musicItems = Array.isArray(state.music) ? state.music : [];
  if (!musicItems.length) {
    try {
      const res = await api.post("/library/music/list", { root: api.root });
      musicItems = (res && (res.music || res.tracks || res.items)) || [];
      state.music = musicItems;
    } catch (_) {
      musicItems = [];
    }
  }

  let mt = window.MomentMultiTrack;
  if (!mt) {
    try {
      mt = await import("./multitrack.js");
    } catch (err) {
      toast("多轨剪辑模块加载失败: " + err.message);
      return;
    }
  }

  const main = document.querySelector(".main-content");
  if (main) main.classList.add("mt-mode");
  $("tagBar").style.display = "none";

  const area = $("contentArea");
  multiTrackInstance = mt.mount(area, {
    api,
    items: state.items || [],
    musicItems,
    toast,
    onExportDone: async () => {
      await refreshSummary();
    },
    onExit: () => {
      closeMultiTrackEditor();
      loadCurrentView();
    }
  });
}

const navFlipTimers = new WeakMap();
const navRippleTimers = new WeakMap();
let navFlipRaf = 0;

function triggerNavFlip(view) {
  const items = Array.from(document.querySelectorAll(".nav-rail .nav-item"));
  const targetIdx = items.findIndex((b) => b.dataset.view === view);
  if (targetIdx === -1) return;
  const activeBtn = items[targetIdx];
  const neighbors = [items[targetIdx - 1], items[targetIdx + 1]].filter(Boolean);

  if (navFlipRaf) cancelAnimationFrame(navFlipRaf);

  // Batch class removals without forcing synchronous reflow
  activeBtn.classList.remove("is-flipping");
  clearTimeout(navFlipTimers.get(activeBtn));
  neighbors.forEach((neighbor) => {
    neighbor.classList.remove("is-ripple");
    clearTimeout(navRippleTimers.get(neighbor));
  });

  // Re-add animation classes on the next animation frame
  navFlipRaf = requestAnimationFrame(() => {
    navFlipRaf = 0;
    activeBtn.classList.add("is-flipping");
    navFlipTimers.set(
      activeBtn,
      setTimeout(() => {
        activeBtn.classList.remove("is-flipping");
      }, 640)
    );

    neighbors.forEach((neighbor) => {
      neighbor.classList.add("is-ripple");
      navRippleTimers.set(
        neighbor,
        setTimeout(() => {
          neighbor.classList.remove("is-ripple");
        }, 420)
      );
    });
  });
}

function postNavPulse(view) {
  try {
    window.chrome?.webview?.postMessage(JSON.stringify({ type: "nav:pulse", view }));
  } catch (_) {
  }
}

export function switchView(view) {
  window.dispatchEvent(new Event("moment:leave-gallery"));
  const seq = ++state.viewSwitchSeq;
  closeMultiTrackEditor();
  state.view = view;
  state.tagId = null;
  state.docFormatFilter = "";
  state.docCustomCategoryFilter = "";
  state.docSelectedIds = [];
  document.querySelectorAll(".nav-item").forEach((b) => {
    b.classList.toggle("active", b.dataset.view === view);
  });
  triggerNavFlip(view);
  postNavPulse(view);
  updateNavIndicator();
  triggerViewEnter();
  loadCurrentView(seq);
}

// Navigation
let views;

export function initNav(loaders) {
  views = loaders;
  const navItems = Array.from(document.querySelectorAll(".nav-rail .nav-item"));
  const clearNeighbors = () => {
    navItems.forEach((el) => el.removeAttribute("data-neighbor"));
  };
  navItems.forEach((btn, idx) => {
    btn.addEventListener("click", () => switchView(btn.dataset.view));
    btn.addEventListener("mouseenter", () => {
      clearNeighbors();
      if (navItems[idx - 1]) navItems[idx - 1].setAttribute("data-neighbor", "prev");
      if (navItems[idx + 1]) navItems[idx + 1].setAttribute("data-neighbor", "next");
    });
  });
  const navRail = $("navRail");
  if (navRail) {
    navRail.addEventListener("mouseleave", clearNeighbors);
  }
  document.querySelectorAll(".nav-badge").forEach((el) => {
    el.classList.toggle("is-zero", (Number(el.textContent) || 0) <= 0);
  });
  const navShortcutViews = ["all", "image", "video", "document", "favorite", "music", "ai", "trash", "cloud"];
  document.addEventListener("keydown", (e) => {
    if ((e.ctrlKey || e.metaKey) && !e.shiftKey && !e.altKey) {
      if (e.key === ",") {
        e.preventDefault();
        switchView("settings");
        return;
      }
      const idx = parseInt(e.key, 10) - 1;
      if (idx >= 0 && idx < navShortcutViews.length) {
        e.preventDefault();
        switchView(navShortcutViews[idx]);
      }
    }
  });
  window.addEventListener("resize", updateNavIndicator);
  requestAnimationFrame(updateNavIndicator);

  const searchInput = $("searchInput");
  const searchClear = $("searchClearBtn");
  let searchTimer = null;

  if (searchInput && searchClear) {
    const triggerSearch = () => {
      state.query = searchInput.value.trim();
      searchClear.classList.toggle("visible", state.query.length > 0);
      clearTimeout(searchTimer);
      searchTimer = setTimeout(() => {
        if (["all", "image", "video", "document", "favorite"].includes(state.view)) {
          views.loadGallery();
        }
      }, 200);
    };

    searchInput.addEventListener("input", triggerSearch);
    searchClear.addEventListener("click", () => {
      searchInput.value = "";
      triggerSearch();
      searchInput.focus();
    });
  }

  $("importBtn").addEventListener("click", async () => {
    const paths = await api.pickFiles(
      "Media Files|*.jpg;*.jpeg;*.png;*.webp;*.gif;*.bmp;*.mp4;*.mov;*.mkv;*.avi;*.pdf;*.docx;*.txt;*.md;*.mp3;*.wav;*.flac|All Files (*.*)|*.*",
      true
    );
    if (!paths || !paths.length) return;
    try {
      await api.post("/library/import", { root: api.root, paths });
      toast("已导入 " + paths.length + " 个文件");
      invalidateViewCache();
      await refreshSummary();
      await loadCurrentView();
    } catch (err) {
      toast("导入失败: " + err.message);
    }
  });
}

function applyCardSize(px) {
  const clamped = Math.max(168, Math.min(280, Number(px) || 216));
  state.cardMin = clamped;
  localStorage.setItem("moment_card_min", String(clamped));
  const area = $("contentArea");
  if (area) area.style.setProperty("--card-min", clamped + "px");
}

function renderGalleryToolbar() {
  const actions = $("toolbarActions");
  actions.innerHTML = "";

  // Apple Photos-style Segmented Control
  const seg = document.createElement("div");
  seg.className = "segmented-control";
  seg.setAttribute("role", "tablist");
  seg.setAttribute("aria-label", "媒体类型筛选");
  const segItems = [
    { view: "all", label: "全部" },
    { view: "image", label: "照片" },
    { view: "video", label: "视频" },
    { view: "document", label: "文档" }
  ];
  segItems.forEach((s) => {
    const b = document.createElement("button");
    b.type = "button";
    b.className = "segment-btn" + (state.view === s.view ? " active" : "");
    b.textContent = s.label;
    b.onclick = () => {
      if (state.view !== s.view) switchView(s.view);
    };
    seg.appendChild(b);
  });
  actions.appendChild(seg);

  const select = document.createElement("select");
  select.className = "sort-select";
  select.title = "排序方式";
  select.innerHTML = `
    <option value="newest" ${state.sort === "newest" ? "selected" : ""}>最新优先</option>
    <option value="oldest" ${state.sort === "oldest" ? "selected" : ""}>最早优先</option>
    <option value="name" ${state.sort === "name" ? "selected" : ""}>按名称</option>
  `;
  select.addEventListener("change", (e) => {
    state.sort = e.target.value;
    views.loadGallery();
  });
  actions.appendChild(select);

  if (state.view === "video") {
    const mtBtn = document.createElement("button");
    mtBtn.type = "button";
    mtBtn.className = "btn btn-primary mt-launch-btn";
    mtBtn.innerHTML = `${ICONS.filmTimeline(15)}<span>多轨剪辑</span>`;
    mtBtn.onclick = () => openMultiTrackEditor();
    actions.appendChild(mtBtn);
  }

  if (state.view === "document") {
    const autoBtn = document.createElement("button");
    autoBtn.type = "button";
    autoBtn.className = "btn btn-primary doc-auto-classify-btn";
    autoBtn.innerHTML = `${ICONS.sparkles(14)}<span>智能分类</span>`;
    autoBtn.onclick = async () => {
      autoBtn.disabled = true;
      const origHtml = autoBtn.innerHTML;
      autoBtn.innerHTML = `${ICONS.sparkles(14)}<span>分类中...</span>`;
      try {
        const res = await api.docsAutoClassify(api.root);
        const count = (res && (res.classified ?? res.updated ?? res.total ?? res.count)) ?? 0;
        toast(count > 0 ? `智能分类完成，已整理 ${count} 份文档` : "智能分类完成");
        invalidateViewCache();
        await refreshSummary();
        await views.loadGallery();
      } catch (err) {
        toast("智能分类失败: " + err.message);
      } finally {
        autoBtn.disabled = false;
        autoBtn.innerHTML = origHtml;
      }
    };
    actions.appendChild(autoBtn);
  }
}

export async function loadCurrentView(seq) {
  window.dispatchEvent(new Event("moment:leave-gallery"));
  const activeSeq = seq === undefined ? ++state.viewSwitchSeq : seq;
  const targetView = state.view;

  $("viewTitle").textContent = VIEW_TITLES[targetView] || "映集";
  $("toolbarActions").innerHTML = "";
  $("tagBar").style.display = "none";
  const docBar = $("docClassBar");
  if (docBar) docBar.style.display = "none";

  if (["all", "image", "video", "document", "favorite"].includes(targetView)) {
    renderGalleryToolbar();
    if (targetView !== "document") {
      // Load tags concurrently with gallery so tab switching doesn't waterfall two sequential awaits
      views.loadTags(activeSeq);
    }
    return await views.loadGallery(activeSeq);
  } else if (targetView === "music") {
    await views.loadMusicView(activeSeq);
  } else if (targetView === "ai") {
    await views.loadAIView(activeSeq);
  } else if (targetView === "cloud") {
    await views.loadCloudView(activeSeq);
  } else if (targetView === "trash") {
    await views.loadTrashView(activeSeq);
  } else if (targetView === "settings") {
    await views.loadSettingsView(activeSeq);
  }
}

// Modal Close Bindings
export function initModals() {
  $("lightboxCloseBtn").onclick = () => {
    $("lightboxStage").innerHTML = "";
    $("lightboxModal").classList.remove("open");
  };
  $("audioStudioCloseBtn").onclick = () => $("audioStudioModal").classList.remove("open");
  $("videoStudioCloseBtn").onclick = () => $("videoStudioModal").classList.remove("open");

  ["lightboxModal", "audioStudioModal", "videoStudioModal"].forEach((id) => {
    $(id).addEventListener("click", (e) => {
      if (e.target.id === id) {
        if (id === "lightboxModal") $("lightboxStage").innerHTML = "";
        $(id).classList.remove("open");
      }
    });
  });

  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape") {
      $("lightboxStage").innerHTML = "";
      ["lightboxModal", "audioStudioModal", "videoStudioModal", "spotlightModal"].forEach((id) => {
        const el = $(id);
        if (el) el.classList.remove("open");
      });
    }
  });
}
