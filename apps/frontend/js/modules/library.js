import { api, state, $, invalidateViewCache } from "./state.js";
import {
  ICONS,
  toast,
  escHtml,
  mediaName,
  mediaKind,
  formatSize,
  refreshSummary,
  setNavBadge,
  formatPerfChip,
  showConfirmDialog
} from "./ui.js";
import { renderChannelEmptyState } from "./gallery.js";

// Smart Analysis & Health Center
export async function loadAIView(seq = state.viewSwitchSeq) {
  if (seq !== state.viewSwitchSeq) return;
  $("viewCount").textContent = state.lastPerf ? formatPerfChip(state.lastPerf) : "本地离线引擎";
  const area = $("contentArea");
  area.innerHTML = `
    <div class="ai-split-layout">
      <div class="ai-grid">
      <div class="ai-card">
        <div class="ai-card-head">
          <span class="ai-card-icon">${ICONS.search(16)}</span>
          <h4>离线全文与语义搜索 (FTS5)</h4>
        </div>
        <p>在本地索引中快速检索文件名、标签、EXIF 与语义描述。</p>
        <div style="display:flex;gap:6px;">
          <input id="aiSearchInput" placeholder="输入关键词..." style="flex:1;height:34px;border-radius:10px;border:1px solid var(--border);background:var(--surface);color:var(--text);padding:0 10px;outline:none;" />
          <button class="btn btn-primary" id="aiSearchBtn" type="button">搜索</button>
        </div>
      </div>
      <div class="ai-card">
        <div class="ai-card-head">
          <span class="ai-card-icon">${ICONS.copy(16)}</span>
          <h4>重复与视觉相似检测</h4>
        </div>
        <p>扫描媒体库中的完全重复与视觉高度相似的照片。</p>
        <button class="btn" id="aiDupBtn" type="button">开始检测</button>
      </div>
      <div class="ai-card">
        <div class="ai-card-head">
          <span class="ai-card-icon">${ICONS.users(16)}</span>
          <h4>相似人脸分组</h4>
        </div>
        <p>离线聚类相似人脸，快速整理人物回忆。</p>
        <button class="btn" id="aiFaceBtn" type="button">开始分组</button>
      </div>
      <div class="ai-card">
        <div class="ai-card-head">
          <span class="ai-card-icon">${ICONS.activity(16)}</span>
          <h4>媒体库健康体检</h4>
        </div>
        <p>检查失效路径、孤立缩略图并自动修复数据库。</p>
        <button class="btn" id="aiHealthBtn" type="button">运行体检与修复</button>
      </div>
      <div class="ai-card">
        <div class="ai-card-head">
          <span class="ai-card-icon">${ICONS.zap(16)}</span>
          <h4>后台增量索引队列</h4>
        </div>
        <p>将媒体库加入后台任务队列，不阻塞界面操作。</p>
        <div style="display:flex;gap:6px;">
          <button class="btn btn-primary" id="aiIndexBtn" type="button">启动全量索引</button>
          <button class="btn" id="aiTasksBtn" type="button">查看队列</button>
        </div>
      </div>
      </div>
      <div class="ai-result-panel">
        <div class="ai-result-header">
          <span class="ai-result-title">分析结果</span>
          <span class="ai-result-sub">本地离线计算输出</span>
        </div>
        <div class="ai-result-box" id="aiResultBox">${escHtml(state.aiOutput || "点击左侧任意分析功能查看结果。")}</div>
      </div>
    </div>
  `;

  const setOut = (obj) => {
    state.aiOutput = typeof obj === "string" ? obj : JSON.stringify(obj, null, 2);
    $("aiResultBox").textContent = state.aiOutput;
  };

  const runAI = async (mode, extra) => {
    setOut("正在运行 " + mode + " ...");
    try {
      const res = await api.post("/ai/run", Object.assign({ task: "media", mode, url: null, root: api.root, files: [] }, extra || {}));
      setOut(res);
    } catch (err) {
      setOut("执行失败: " + err.message);
    }
  };

  $("aiSearchBtn").onclick = () => runAI("search", { query: $("aiSearchInput").value.trim() });
  $("aiDupBtn").onclick = () => runAI("duplicates");
  $("aiFaceBtn").onclick = () => runAI("faces");
  $("aiHealthBtn").onclick = () => runAI("health", { repair: true });
  $("aiIndexBtn").onclick = async () => {
    setOut("正在提交后台索引任务...");
    try {
      const res = await api.post("/tasks/enqueue", { kind: "index_all", payload: { files: [], root: api.root } });
      setOut("已提交 " + res.total + " 项，点击「查看队列」查看进度。");
    } catch (err) {
      setOut("提交失败: " + err.message);
    }
  };
  $("aiTasksBtn").onclick = async () => {
    try {
      const { tasks } = await api.get("/tasks");
      if (seq !== state.viewSwitchSeq) return;
      setOut(tasks.length ? "" : "暂无后台任务");
      const box = $("aiResultBox");
      for (const task of tasks) {
        const row = document.createElement("div");
        const result = task.result || {};
        row.textContent = (task.kind === "index_all" ? "素材索引" : task.kind) +
          " · " + task.cursor + "/" + task.total + " · " + task.message;
        if (task.status === "completed" && result.failed_indices?.length) {
          const retry = document.createElement("button");
          retry.className = "btn";
          retry.textContent = "重试失败项 (" + result.failed_count + ")";
          retry.onclick = async () => {
            retry.disabled = true;
            try {
              await api.post("/tasks/" + task.id + "/retry", {});
              retry.textContent = "已重新排队";
            } catch (err) {
              retry.disabled = false;
              retry.textContent = "重试失败，请再试";
            }
          };
          row.appendChild(retry);
          for (const failure of result.failures || []) {
            const detail = document.createElement("div");
            detail.textContent = failure.path + " · " + failure.error;
            row.appendChild(detail);
          }
        }
        box.appendChild(row);
      }
    } catch (err) {
      if (seq === state.viewSwitchSeq) setOut("查询失败: " + err.message);
    }
  };
}

// Trash View
let trashFilterKind = "all";

function resolveTrashKind(item) {
  if (item && (item.music || item.kind === "audio" || item.kind === "music")) return "audio";
  return mediaKind(item);
}

export async function loadTrashView(seq = state.viewSwitchSeq) {
  try {
    const res = await api.post("/library/trash/list", { root: api.root });
    if (seq !== state.viewSwitchSeq) return;
    state.trash = res.items || res.trash || (Array.isArray(res) ? res : []);
  } catch (err) {
    if (seq !== state.viewSwitchSeq) return;
    state.trash = [];
    toast("加载回收站失败: " + err.message);
  }

  setNavBadge("cntTrash", state.trash.length);

  requestAnimationFrame(() => {
    if (seq !== state.viewSwitchSeq) return;
    $("viewCount").textContent = state.trash.length + " 项";
    setNavBadge("cntTrash", state.trash.length);

    const actions = $("toolbarActions");
    actions.innerHTML = "";
    if (state.trash.length) {
      const restoreAllBtn = document.createElement("button");
      restoreAllBtn.type = "button";
      restoreAllBtn.className = "btn btn-primary";
      restoreAllBtn.innerHTML = `${ICONS.rotateCcw(14)}<span>全部还原</span>`;
      restoreAllBtn.onclick = async () => {
        if (!(await showConfirmDialog({
          title: "还原全部项目",
          message: `确定还原最近删除中的全部 ${state.trash.length} 个项目吗？`,
          confirmText: "全部还原"
        }))) return;
        try {
          await api.post("/library/trash/restore", { root: api.root, media_ids: state.trash.map((x) => x.id) });
          toast("已还原全部项目");
          invalidateViewCache();
          await refreshSummary({ force: true });
          await loadTrashView();
        } catch (err) {
          toast("还原失败: " + err.message);
        }
      };
      actions.appendChild(restoreAllBtn);

      const purgeAllBtn = document.createElement("button");
      purgeAllBtn.type = "button";
      purgeAllBtn.className = "btn btn-danger";
      purgeAllBtn.innerHTML = `${ICONS.trash(14)}<span>清空回收站</span>`;
      purgeAllBtn.onclick = async () => {
        if (!(await showConfirmDialog({
          title: "清空回收站",
          message: "确定永久删除所有已删除项目？此操作不可撤销。",
          confirmText: "永久删除",
          danger: true
        }))) return;
        try {
          await api.post("/library/trash/purge", { root: api.root, media_ids: state.trash.map((x) => x.id) });
          toast("回收站已清空");
          invalidateViewCache();
          await refreshSummary({ force: true });
          await loadTrashView();
        } catch (err) {
          toast("清空失败: " + err.message);
        }
      };
      actions.appendChild(purgeAllBtn);
    }

    const area = $("contentArea");
    if (!state.trash.length) {
      trashFilterKind = "all";
      area.innerHTML = "";
      area.appendChild(renderChannelEmptyState("trash", { droppable: false }));
      return;
    }

    const counts = { all: state.trash.length, image: 0, video: 0, document: 0, audio: 0 };
    for (const item of state.trash) {
      const k = resolveTrashKind(item);
      if (k in counts) counts[k]++;
    }
    if (trashFilterKind !== "all" && !counts[trashFilterKind]) trashFilterKind = "all";

    const filtered = trashFilterKind === "all"
      ? state.trash
      : state.trash.filter((item) => resolveTrashKind(item) === trashFilterKind);

    const frag = document.createDocumentFragment();
    const bar = document.createElement("div");
    bar.className = "trash-filter-bar";
    const tabs = [
      ["all", "全部"],
      ["image", "照片"],
      ["video", "视频"],
      ["document", "文档"],
      ["audio", "音乐"]
    ];
    const tabGroup = document.createElement("div");
    tabGroup.className = "trash-filter-tabs";
    for (const [key, label] of tabs) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "trash-filter-pill" + (trashFilterKind === key ? " active" : "");
      btn.innerHTML = `<span>${label}</span><span class="trash-pill-count">${counts[key]}</span>`;
      btn.onclick = () => {
        trashFilterKind = key;
        loadTrashView(seq);
      };
      tabGroup.appendChild(btn);
    }
    const hint = document.createElement("span");
    hint.className = "trash-retention-hint";
    hint.textContent = "照片、视频、文档与音乐删除后均暂存于此，30 天后自动清理";
    bar.appendChild(tabGroup);
    bar.appendChild(hint);
    frag.appendChild(bar);

    const grid = document.createElement("div");
    grid.className = "trash-grid";
    filtered.forEach((item) => {
      const card = document.createElement("div");
      card.className = "trash-card";
      const kind = resolveTrashKind(item);
      const kindLabel = kind === "video" ? "视频" : kind === "document" ? "文档" : kind === "audio" ? "音乐" : "照片";
      const kindIcon = kind === "video"
        ? ICONS.video(18)
        : kind === "document"
          ? ICONS.file(18)
          : kind === "audio"
            ? ICONS.music(18)
            : ICONS.image(18);
      const daysLeft = typeof item.days_left === "number" ? `剩余 ${Math.max(0, item.days_left)} 天` : "保留 30 天";
      card.innerHTML = `
        <div class="trash-card-head">
          <span class="trash-kind-badge kind-${kind}">${kindIcon}</span>
          <div class="trash-card-titles">
            <div class="media-name" title="${escHtml(mediaName(item))}">${escHtml(mediaName(item))}</div>
            <div class="media-meta">
              <span>${escHtml(kindLabel)}</span>
              <span>${escHtml(formatSize(item.size))}</span>
              <span>${escHtml(daysLeft)}</span>
            </div>
          </div>
        </div>
        <div class="media-actions trash-card-actions">
          <button class="mini-btn act-restore" type="button">${ICONS.rotateCcw(12)}<span>还原</span></button>
          <button class="mini-btn danger act-purge" type="button">${ICONS.trash(12)}<span>彻底删除</span></button>
        </div>
      `;
      card.querySelector(".act-restore").onclick = async () => {
        try {
          await api.post("/library/trash/restore", { root: api.root, media_ids: [item.id] });
          toast("已还原至原频道");
          invalidateViewCache();
          await refreshSummary({ force: true });
          await loadTrashView();
        } catch (err) {
          toast("还原失败: " + err.message);
        }
      };
      card.querySelector(".act-purge").onclick = async () => {
        if (!(await showConfirmDialog({
          title: "永久删除文件",
          message: `确定永久删除「${mediaName(item)}」？此操作不可撤销。`,
          confirmText: "永久删除",
          danger: true
        }))) return;
        try {
          await api.post("/library/trash/purge", { root: api.root, media_ids: [item.id] });
          toast("已彻底删除");
          invalidateViewCache();
          await refreshSummary({ force: true });
          await loadTrashView();
        } catch (err) {
          toast("删除失败: " + err.message);
        }
      };
      grid.appendChild(card);
    });
    frag.appendChild(grid);
    area.innerHTML = "";
    area.appendChild(frag);
  });
}
