import { api, state, $ } from "./state.js";
import { ICONS, escHtml, mediaName, mediaKind, formatSize, formatTimelineDate } from "./ui.js";
import { updateNavIndicator, switchView, loadCurrentView } from "./navigation.js";
import { openLightbox } from "./gallery.js";

// Apple Spotlight Command Palette (Ctrl+K)
export function initSpotlight() {
  const modal = $("spotlightModal");
  const input = $("spotlightInput");
  const resultsEl = $("spotlightResults");
  const triggerBtn = $("spotlightTriggerBtn");
  if (!modal || !input || !resultsEl) return;

  let timer = null;
  let reqSeq = 0;

  const QUICK_COMMANDS = [
    {
      id: "cmd_import",
      title: "导入媒体",
      sub: "从本地选择照片、视频、文档或音乐",
      icon: ICONS.plus(15),
      run: () => $("importBtn").click()
    },
    {
      id: "cmd_theme",
      title: "切换深色 / 浅色模式",
      sub: "在深色液态玻璃与浅色磨砂玻璃间切换",
      icon: ICONS.sun(15),
      run: () => $("modeToggleBtn").click()
    },
    {
      id: "cmd_motion",
      title: "开关氛围动效",
      sub: "开启或暂停极光流体与季节微粒动效",
      icon: ICONS.sparkles(15),
      run: () => $("motionToggleBtn").click()
    },
    {
      id: "cmd_music",
      title: "打开音乐频道",
      sub: "进入音乐播放器与音频创作工坊",
      icon: ICONS.music(15),
      run: () => switchView("music")
    },
    {
      id: "cmd_health",
      title: "健康体检与智能分析",
      sub: "检测失效路径、重复素材并运行离线分析",
      icon: ICONS.activity(15),
      run: () => switchView("ai")
    }
  ];

  const closeSpotlight = () => {
    modal.classList.remove("open");
  };

  const openSpotlight = () => {
    modal.classList.add("open");
    input.value = "";
    state.spotlightIndex = 0;
    renderSpotlight("");
    requestAnimationFrame(() => input.focus());
  };

  const updateActiveRow = () => {
    const rows = resultsEl.querySelectorAll(".spotlight-row");
    rows.forEach((r, idx) => {
      const isActive = idx === state.spotlightIndex;
      r.classList.toggle("active", isActive);
      if (isActive) r.scrollIntoView({ block: "nearest" });
    });
  };

  const executeRow = (entry) => {
    if (!entry) return;
    closeSpotlight();
    if (typeof entry.run === "function") entry.run();
  };

  const renderGroups = (groups) => {
    resultsEl.innerHTML = "";
    state.spotlightFlat = [];
    let flatIdx = 0;

    groups.forEach((g) => {
      if (!g.items || !g.items.length) return;
      const heading = document.createElement("div");
      heading.className = "spotlight-group-title";
      heading.textContent = g.title;
      resultsEl.appendChild(heading);

      g.items.forEach((entry) => {
        const idx = flatIdx++;
        state.spotlightFlat.push(entry);
        const row = document.createElement("button");
        row.type = "button";
        row.className = "spotlight-row" + (idx === state.spotlightIndex ? " active" : "");
        row.innerHTML = `
          <span class="spotlight-row-icon">${entry.icon}</span>
          <span class="spotlight-row-body">
            <span class="spotlight-row-title">${escHtml(entry.title)}</span>
            ${entry.sub ? `<span class="spotlight-row-sub">${escHtml(entry.sub)}</span>` : ""}
          </span>
        `;
        row.addEventListener("mouseenter", () => {
          state.spotlightIndex = idx;
          updateActiveRow();
        });
        row.addEventListener("click", () => executeRow(entry));
        resultsEl.appendChild(row);
      });
    });

    if (!state.spotlightFlat.length) {
      resultsEl.innerHTML = `<div class="spotlight-empty">未找到匹配的结果</div>`;
    } else if (state.spotlightIndex >= state.spotlightFlat.length) {
      state.spotlightIndex = 0;
      updateActiveRow();
    }
  };

  const renderSpotlight = async (q) => {
    const query = String(q || "").trim();
    const lower = query.toLowerCase();
    const matchedCmds = query
      ? QUICK_COMMANDS.filter((c) => c.title.toLowerCase().includes(lower) || c.sub.toLowerCase().includes(lower))
      : QUICK_COMMANDS;

    if (!query) {
      renderGroups([{ title: "快捷操作", items: matchedCmds }]);
      return;
    }

    const seq = ++reqSeq;
    let data = null;
    try {
      data = await api.post("/library/spotlight", { root: api.root, query, limit: 12 });
    } catch (_) {
      data = null;
    }
    if (seq !== reqSeq) return;

    const groups = [];
    if (matchedCmds.length) {
      groups.push({ title: "快捷操作", items: matchedCmds });
    }

    const mediaItems = (data && (data.media || data.items || data.memories)) || [];
    if (Array.isArray(mediaItems) && mediaItems.length) {
      groups.push({
        title: "回忆素材",
        items: mediaItems.map((item) => {
          const kind = mediaKind(item);
          return {
            title: mediaName(item),
            sub: [formatTimelineDate(item), formatSize(item.size_bytes ?? item.size)].filter(Boolean).join(" · "),
            icon: kind === "video" ? ICONS.video(14) : kind === "document" ? ICONS.fileText(15) : ICONS.grid(14),
            run: () => openLightbox(item)
          };
        })
      });
    }

    const musicItems = (data && (data.music || data.tracks)) || [];
    if (Array.isArray(musicItems) && musicItems.length) {
      groups.push({
        title: "音乐",
        items: musicItems.map((track) => ({
          title: mediaName(track),
          sub: formatSize(track.size_bytes ?? track.size) || "音乐频道",
          icon: ICONS.music(15),
          run: async () => {
            state.currentTrack = track;
            switchView("music");
          }
        }))
      });
    }

    const tagItems = (data && data.tags) || [];
    if (Array.isArray(tagItems) && tagItems.length) {
      groups.push({
        title: "标签",
        items: tagItems.map((t) => ({
          title: t.name || String(t),
          sub: "按此标签筛选媒体库",
          icon: ICONS.tag(14),
          run: async () => {
            state.view = "all";
            state.tagId = t.id;
            document.querySelectorAll(".nav-item").forEach((b) => {
              b.classList.toggle("active", b.dataset.view === "all");
            });
            updateNavIndicator();
            await loadCurrentView();
          }
        }))
      });
    }

    const docHits = (data && (data.documents || data.doc_hits || data.snippets)) || [];
    if (Array.isArray(docHits) && docHits.length) {
      groups.push({
        title: "文档内容命中",
        items: docHits.map((doc) => ({
          title: mediaName(doc),
          sub: doc.snippet || doc.excerpt || doc.preview || "点击预览文档内容",
          icon: ICONS.fileText(15),
          run: () => openLightbox(Object.assign({ kind: "document" }, doc))
        }))
      });
    }

    state.spotlightIndex = 0;
    renderGroups(groups);
  };

  if (triggerBtn) {
    triggerBtn.addEventListener("click", openSpotlight);
  }

  input.addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(() => renderSpotlight(input.value), 160);
  });

  input.addEventListener("keydown", (e) => {
    if (e.key === "ArrowDown") {
      e.preventDefault();
      if (state.spotlightFlat.length) {
        state.spotlightIndex = (state.spotlightIndex + 1) % state.spotlightFlat.length;
        updateActiveRow();
      }
    } else if (e.key === "ArrowUp") {
      e.preventDefault();
      if (state.spotlightFlat.length) {
        state.spotlightIndex = (state.spotlightIndex - 1 + state.spotlightFlat.length) % state.spotlightFlat.length;
        updateActiveRow();
      }
    } else if (e.key === "Enter") {
      e.preventDefault();
      executeRow(state.spotlightFlat[state.spotlightIndex]);
    } else if (e.key === "Escape") {
      e.preventDefault();
      closeSpotlight();
    }
  });

  modal.addEventListener("click", (e) => {
    if (e.target === modal) closeSpotlight();
  });

  document.addEventListener("keydown", (e) => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
      e.preventDefault();
      if (modal.classList.contains("open")) closeSpotlight();
      else openSpotlight();
    }
  });
}
