import { api, state, $, invalidateViewCache } from "./state.js";
import { ICONS, toast, escHtml, mediaPath, mediaRel, mediaName, mediaKind, fileExt, docCategoryMeta, formatSize, formatShortDate, formatTimelineDate, refreshSummary, showConfirmDialog, showPromptDialog } from "./ui.js";
import { switchView, loadCurrentView } from "./navigation.js";
// Tags
export async function loadTags(seq = state.viewSwitchSeq, force = false) {
    const now = Date.now();
    const useCache = !force && Array.isArray(state.tags) && state.tags.length > 0 && (now - (state.lastTagsAt || 0) < 10000);
    if (!useCache) {
        try {
            const res = await api.post("/library/tags/list", { root: api.root });
            if (seq !== state.viewSwitchSeq)
                return;
            state.tags = res.categories || res.tags || res.items || (Array.isArray(res) ? res : []);
            state.lastTagsAt = Date.now();
        }
        catch (_) {
            if (seq !== state.viewSwitchSeq)
                return;
            state.tags = [];
        }
    }
    if (seq !== state.viewSwitchSeq)
        return;
    const bar = $("tagBar");
    if (!bar)
        return;
    bar.style.display = "flex";
    const frag = document.createDocumentFragment();
    const allChip = document.createElement("button");
    allChip.type = "button";
    allChip.className = "chip" + (state.tagId === null ? " active" : "");
    allChip.textContent = "全部标签";
    allChip.onclick = () => {
        state.tagId = null;
        loadGallery();
        renderTagActive();
    };
    frag.appendChild(allChip);
    state.tags.forEach((t) => {
        const chip = document.createElement("button");
        chip.type = "button";
        chip.className = "chip" + (state.tagId === t.id ? " active" : "");
        const dotColor = t.color || "var(--accent)";
        chip.innerHTML = `<span class="chip-dot" style="background:${escHtml(dotColor)};"></span><span>${escHtml(t.name)}</span>`;
        chip.onclick = () => {
            state.tagId = state.tagId === t.id ? null : t.id;
            loadGallery();
            renderTagActive();
        };
        frag.appendChild(chip);
    });
    const addChip = document.createElement("button");
    addChip.type = "button";
    addChip.className = "chip";
    addChip.innerHTML = `${ICONS.plus(12)}<span>新建标签</span>`;
    addChip.onclick = async () => {
        const name = await showPromptDialog({
            title: "新建标签",
            placeholder: "输入新标签名称",
            confirmText: "创建"
        });
        if (!name || !name.trim())
            return;
        try {
            await api.post("/library/tags/create", { root: api.root, name: name.trim(), color: "#38bdf8" });
            toast("标签已创建");
            invalidateViewCache();
            await loadTags(state.viewSwitchSeq, true);
        }
        catch (err) {
            toast("创建失败: " + err.message);
        }
    };
    frag.appendChild(addChip);
    bar.innerHTML = "";
    bar.appendChild(frag);
}
function renderTagActive() {
    const chips = $("tagBar").querySelectorAll(".chip");
    chips.forEach((c, idx) => {
        if (idx === 0)
            c.classList.toggle("active", state.tagId === null);
        else if (state.tags[idx - 1])
            c.classList.toggle("active", state.tagId === state.tags[idx - 1].id);
    });
}
// Document Classification Bar (only active in Document view)
const DOC_FORMAT_LABELS = {
    pdf: "PDF 文档",
    word: "Word 文档",
    office: "办公文档",
    excel: "表格",
    sheet: "表格",
    data: "表格",
    ppt: "演示文稿",
    slide: "演示文稿",
    markdown: "Markdown",
    md: "Markdown",
    text: "纯文本",
    txt: "纯文本",
    code: "代码",
    archive: "压缩包",
    zip: "压缩包",
    other: "其他"
};
const DOC_FORMAT_COLORS = {
    all: "#0EA5E9",
    office: "#2563EB",
    word: "#2563EB",
    pdf: "#E11D48",
    spreadsheet: "#16A34A",
    excel: "#16A34A",
    sheet: "#16A34A",
    data: "#16A34A",
    presentation: "#EA580C",
    ppt: "#EA580C",
    slide: "#EA580C",
    notes: "#7C3AED",
    markdown: "#7C3AED",
    md: "#7C3AED",
    text: "#7C3AED",
    txt: "#7C3AED",
    code: "#7C3AED",
    archive: "#0891B2",
    zip: "#0891B2",
    other: "#0891B2"
};
const DOC_CATEGORY_COLORS = ["#8B5CF6", "#0EA5E9", "#16A34A", "#E11D48", "#EA580C", "#2563EB", "#0891B2"];
function docFormatIcon(id, size = 14) {
    const key = String(id || "").toLowerCase();
    if (key === "excel" || key === "sheet" || key === "data")
        return ICONS.fileSheet(size);
    if (key === "ppt" || key === "slide")
        return ICONS.fileSlide(size);
    if (key === "code")
        return ICONS.fileCode(size);
    if (key === "archive" || key === "zip")
        return ICONS.fileArchive(size);
    if (key === "other")
        return ICONS.fileGeneric(size);
    return ICONS.fileText(size);
}
function normalizeDocSummary(raw) {
    const src = raw && typeof raw === "object" ? raw : {};
    const rawFormats = src.formats || src.format_categories || src.summary || src.document_categories || [];
    let formats = [];
    if (Array.isArray(rawFormats)) {
        formats = rawFormats.map((f) => {
            const id = String(f.id || f.category || f.key || "").trim();
            const label = f.label || f.label_zh || f.name || DOC_FORMAT_LABELS[id] || id;
            const count = Number(f.count ?? 0);
            const color = f.color || DOC_FORMAT_COLORS[id.toLowerCase()] || "#0891B2";
            return { id, label, count, color };
        }).filter((f) => f.id);
    }
    else if (rawFormats && typeof rawFormats === "object") {
        formats = Object.entries(rawFormats).map(([id, val]) => {
            const count = typeof val === "object" && val !== null ? Number(val.count ?? 0) : Number(val ?? 0);
            const label = (typeof val === "object" && val !== null && (val.label || val.label_zh || val.name)) || DOC_FORMAT_LABELS[id] || id;
            const color = (typeof val === "object" && val !== null && val.color) || DOC_FORMAT_COLORS[id.toLowerCase()] || "#0891B2";
            return { id, label, count, color };
        });
    }
    const rawCustom = src.custom_categories || src.categories || src.tags || state.tags || [];
    const customCategories = Array.isArray(rawCustom)
        ? rawCustom.map((c) => ({
            id: String(c.id ?? ""),
            name: c.name || "未命名分类",
            color: c.color || "#8B5CF6",
            count: Number(c.count ?? c.doc_count ?? 0)
        })).filter((c) => c.id)
        : [];
    const total = Number(src.total ?? src.total_documents ?? formats.reduce((acc, f) => acc + f.count, 0));
    return { total, formats, customCategories };
}
async function fetchDocSummary() {
    try {
        const res = await api.docsSummary(api.root);
        state.docSummary = normalizeDocSummary(res);
    }
    catch (_) {
        try {
            const tagRes = await api.post("/library/tags/list", { root: api.root });
            state.tags = tagRes.categories || tagRes.tags || tagRes.items || [];
        }
        catch (__) {
            state.tags = [];
        }
        state.docSummary = normalizeDocSummary({ custom_categories: state.tags });
    }
    return state.docSummary;
}
const DOC_POD_GROUPS = [
    { id: "office", label: "办公文档", color: "#2563EB", exts: ["doc", "docx", "rtf", "odt", "pages", "wps"] },
    { id: "pdf", label: "PDF 与电子书", color: "#E11D48", exts: ["pdf", "epub", "mobi", "azw3", "djvu"] },
    { id: "spreadsheet", label: "表格与数据", color: "#16A34A", exts: ["xls", "xlsx", "csv", "tsv", "numbers", "ods"] },
    { id: "presentation", label: "演示汇报", color: "#EA580C", exts: ["ppt", "pptx", "key", "odp"] },
    { id: "notes", label: "笔记与代码", color: "#7C3AED", exts: ["md", "markdown", "txt", "json", "xml", "yaml", "yml", "js", "ts", "jsx", "tsx", "py", "html", "css", "sql", "sh", "log", "ini", "toml", "c", "cpp", "h", "cs", "go", "rs", "java"] },
    { id: "other", label: "其他文档", color: "#0891B2", exts: [] }
];
function docPodFormatKeyForItem(item) {
    const rawCat = String(item.doc_category || item.category || item.format_category || "").toLowerCase();
    if (rawCat) {
        if (["office", "word", "doc"].includes(rawCat))
            return "office";
        if (["pdf", "ebook"].includes(rawCat))
            return "pdf";
        if (["spreadsheet", "excel", "sheet", "data"].includes(rawCat))
            return "spreadsheet";
        if (["presentation", "ppt", "slide"].includes(rawCat))
            return "presentation";
        if (["notes", "markdown", "md", "text", "txt", "code"].includes(rawCat))
            return "notes";
        if (["other", "archive", "zip"].includes(rawCat))
            return "other";
    }
    const ext = String(fileExt(item) || "").toLowerCase();
    for (const grp of DOC_POD_GROUPS) {
        if (grp.exts.length && grp.exts.includes(ext))
            return grp.id;
    }
    return "other";
}
function docPodTileIcon(ext, size = 22) {
    const e = String(ext || "").toLowerCase();
    if (["xls", "xlsx", "csv", "tsv", "numbers", "ods"].includes(e))
        return ICONS.fileSheet(size);
    if (["ppt", "pptx", "key", "odp"].includes(e))
        return ICONS.fileSlide(size);
    if (["js", "ts", "jsx", "tsx", "py", "html", "css", "json", "xml", "yaml", "yml", "sql", "sh", "c", "cpp", "cs", "go", "rs", "java"].includes(e))
        return ICONS.fileCode(size);
    if (["zip", "rar", "7z", "tar", "gz"].includes(e))
        return ICONS.fileArchive(size);
    if (["pdf", "doc", "docx", "rtf", "odt", "pages", "md", "markdown", "txt", "epub"].includes(e))
        return ICONS.fileText(size);
    return ICONS.fileGeneric(size);
}
function docPodTileColor(item, fallbackColor) {
    const ext = String(fileExt(item) || "").toLowerCase();
    if (["pdf", "epub", "mobi"].includes(ext))
        return "#E11D48";
    if (["doc", "docx", "rtf", "odt", "pages", "wps"].includes(ext))
        return "#2563EB";
    if (["xls", "xlsx", "csv", "tsv", "numbers", "ods"].includes(ext))
        return "#16A34A";
    if (["ppt", "pptx", "key", "odp"].includes(ext))
        return "#EA580C";
    if (["md", "markdown", "txt", "json", "js", "ts", "py", "html", "css", "sql", "yaml", "yml"].includes(ext))
        return "#7C3AED";
    return fallbackColor || "#0891B2";
}
function resolveDocSummaryFormatId(groupId, docSummary) {
    const formats = (docSummary && Array.isArray(docSummary.formats)) ? docSummary.formats : [];
    if (!formats.length)
        return groupId;
    const aliasMap = {
        office: ["office", "word"],
        pdf: ["pdf"],
        spreadsheet: ["spreadsheet", "excel", "sheet", "data"],
        presentation: ["presentation", "ppt", "slide"],
        notes: ["notes", "markdown", "md", "text", "txt", "code"],
        other: ["other", "archive", "zip"]
    };
    const candidates = aliasMap[groupId] || [groupId];
    const hit = formats.find((f) => candidates.includes(String(f.id || "").toLowerCase()));
    return hit ? hit.id : groupId;
}
function buildClientDocPods(items, docSummary) {
    const arr = Array.isArray(items) ? items : [];
    if (!arr.length)
        return [];
    const pods = [];
    // 1. Recently added pod
    const recentSorted = arr.slice().sort((a, b) => {
        const ta = new Date(a.created_at || a.added_at || a.mtime || 0).getTime() || 0;
        const tb = new Date(b.created_at || b.added_at || b.mtime || 0).getTime() || 0;
        return tb - ta;
    });
    pods.push({
        id: "recent",
        kind: "recent",
        filterValue: "__recent__",
        label: "最近添加",
        color: "#0EA5E9",
        count: recentSorted.length,
        items: recentSorted.slice(0, 8)
    });
    // 2. Format groups
    const buckets = new Map();
    DOC_POD_GROUPS.forEach((g) => buckets.set(g.id, []));
    arr.forEach((item) => {
        const key = docPodFormatKeyForItem(item);
        if (!buckets.has(key))
            buckets.set("other", []);
        buckets.get(key).push(item);
    });
    DOC_POD_GROUPS.forEach((grp) => {
        const grpItems = buckets.get(grp.id) || [];
        if (!grpItems.length)
            return;
        pods.push({
            id: grp.id,
            kind: "format",
            filterValue: resolveDocSummaryFormatId(grp.id, docSummary),
            label: grp.label,
            color: grp.color,
            count: grpItems.length,
            items: grpItems.slice(0, 8)
        });
    });
    // 3. User custom categories
    const customCats = (docSummary && Array.isArray(docSummary.customCategories)) ? docSummary.customCategories : [];
    customCats.forEach((cat) => {
        const catId = String(cat.id || "");
        if (!catId)
            return;
        const matched = arr.filter((item) => {
            const ids = (Array.isArray(item.tag_ids) ? item.tag_ids : [])
                .concat(Array.isArray(item.tags) ? item.tags.map((t) => t && t.id) : [])
                .filter(Boolean)
                .map(String);
            return ids.includes(catId);
        });
        if (!matched.length && !cat.count)
            return;
        pods.push({
            id: "custom_" + catId,
            kind: "custom",
            filterValue: catId,
            label: cat.name || "自定义分类",
            color: cat.color || "#8B5CF6",
            count: matched.length || cat.count,
            items: matched.slice(0, 8)
        });
    });
    return pods;
}
function normalizeDocLibraryPods(raw, fallbackItems, docSummary) {
    const rawPods = Array.isArray(raw)
        ? raw
        : (raw && (raw.pods || raw.categories || raw.groups || raw.items));
    if (!Array.isArray(rawPods) || !rawPods.length) {
        return buildClientDocPods(fallbackItems, docSummary);
    }
    const byId = new Map();
    (Array.isArray(fallbackItems) ? fallbackItems : []).forEach((it) => {
        if (it && it.id != null)
            byId.set(String(it.id), it);
    });
    const normalized = rawPods.map((p) => {
        const id = String(p.id || p.key || p.category_id || "").trim();
        const rawKind = String(p.kind || p.type || "").toLowerCase();
        const isRecent = rawKind === "recent" || id === "recent" || id === "__recent__";
        const isCustom = rawKind === "custom" || rawKind === "tag" || Boolean(p.is_custom);
        const kind = isRecent ? "recent" : (isCustom ? "custom" : "format");
        const filterValue = isRecent
            ? "__recent__"
            : String(p.filter_value || p.category_id || p.tag_id || p.doc_category || id);
        const rawItems = Array.isArray(p.items) ? p.items : (Array.isArray(p.preview_items) ? p.preview_items : (Array.isArray(p.docs) ? p.docs : []));
        const resolvedItems = rawItems.map((it) => {
            if (it && typeof it === "object") {
                return (it.id != null && byId.has(String(it.id))) ? Object.assign({}, byId.get(String(it.id)), it) : it;
            }
            return byId.get(String(it)) || null;
        }).filter(Boolean);
        const count = Number(p.count ?? p.total ?? resolvedItems.length);
        const label = p.label || p.label_zh || p.name || DOC_FORMAT_LABELS[id] || id || "文档";
        const color = p.color || DOC_FORMAT_COLORS[id.toLowerCase()] || (isRecent ? "#0EA5E9" : isCustom ? "#8B5CF6" : "#0891B2");
        return { id: id || label, kind, filterValue, label, color, count, items: resolvedItems };
    }).filter((p) => p.count > 0 || p.items.length > 0);
    return normalized.length ? normalized : buildClientDocPods(fallbackItems, docSummary);
}
async function fetchDocLibraryView(items, docSummary) {
    try {
        if (api && typeof api.docsLibraryView === "function") {
            const res = await api.docsLibraryView(api.root);
            state.docLibraryPods = normalizeDocLibraryPods(res, items, docSummary);
            return state.docLibraryPods;
        }
    }
    catch (_) {
    }
    state.docLibraryPods = buildClientDocPods(items, docSummary);
    return state.docLibraryPods;
}
function drillIntoDocPod(pod) {
    if (!pod)
        return;
    if (pod.kind === "custom") {
        state.docCustomCategoryFilter = pod.filterValue;
        state.docFormatFilter = "";
    }
    else if (pod.kind === "recent") {
        state.docFormatFilter = "__recent__";
        state.docCustomCategoryFilter = "";
        state.sort = "newest";
    }
    else {
        state.docFormatFilter = pod.filterValue;
        state.docCustomCategoryFilter = "";
    }
    loadGallery();
}
function renderDocDrillHeader(mainPane) {
    const summary = state.docSummary || normalizeDocSummary({});
    let title = "文档分类";
    let color = "#0EA5E9";
    if (state.docCustomCategoryFilter) {
        const found = (summary.customCategories || []).find((c) => String(c.id) === String(state.docCustomCategoryFilter));
        if (found) {
            title = found.name;
            color = found.color || "#8B5CF6";
        }
    }
    else if (state.docFormatFilter === "__recent__") {
        title = "最近添加";
        color = "#0EA5E9";
    }
    else if (state.docFormatFilter) {
        const found = (summary.formats || []).find((f) => String(f.id) === String(state.docFormatFilter));
        const grp = DOC_POD_GROUPS.find((g) => g.id === state.docFormatFilter);
        title = (found && found.label) || (grp && grp.label) || DOC_FORMAT_LABELS[state.docFormatFilter] || state.docFormatFilter;
        color = (found && found.color) || (grp && grp.color) || DOC_FORMAT_COLORS[state.docFormatFilter.toLowerCase()] || "#0EA5E9";
    }
    const header = document.createElement("div");
    header.className = "doc-drill-header";
    header.style.setProperty("--pod-color", color);
    header.innerHTML = `
    <button type="button" class="doc-back-btn">
      <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="19" y1="12" x2="5" y2="12"/><polyline points="12 19 5 12 12 5"/></svg>
      <span>返回全部文档资源库</span>
    </button>
    <div class="doc-drill-meta">
      <span class="doc-drill-dot"></span>
      <span class="doc-drill-title">${escHtml(title)}</span>
      <span class="doc-drill-count">${state.items.length} 份</span>
    </div>
  `;
    header.querySelector(".doc-back-btn").onclick = () => {
        state.docFormatFilter = "";
        state.docCustomCategoryFilter = "";
        loadGallery();
    };
    mainPane.appendChild(header);
}
function renderDocAppLibraryGrid(mainPane, pods) {
    const list = Array.isArray(pods) && pods.length ? pods : buildClientDocPods(state.items, state.docSummary);
    const grid = document.createElement("div");
    grid.className = "doc-app-library-grid";
    const createLargeTile = (item, podColor) => {
        const ext = String(fileExt(item) || "DOC").toUpperCase().slice(0, 4);
        const name = mediaName(item);
        const tileColor = docPodTileColor(item, podColor);
        const tile = document.createElement("button");
        tile.type = "button";
        tile.className = "doc-pod-tile";
        tile.title = name;
        tile.style.setProperty("--tile-color", tileColor);
        tile.innerHTML = `
      <span class="doc-pod-tile-icon">${docPodTileIcon(ext, 24)}</span>
      <span class="doc-pod-tile-ext">${escHtml(ext)}</span>
      <span class="doc-pod-tile-name">${escHtml(name)}</span>
    `;
        tile.addEventListener("click", (e) => {
            e.stopPropagation();
            openLightbox(item);
        });
        return tile;
    };
    list.forEach((pod, podIdx) => {
        const card = document.createElement("div");
        card.className = "doc-pod-card";
        card.style.setProperty("--pod-color", pod.color || "#0EA5E9");
        card.style.setProperty("--i", String(Math.min(podIdx, 8)));
        const box = document.createElement("div");
        box.className = "doc-pod-box";
        box.setAttribute("role", "button");
        box.setAttribute("tabindex", "0");
        box.setAttribute("aria-label", `${pod.label} (${pod.count})`);
        const podGrid = document.createElement("div");
        podGrid.className = "doc-pod-grid";
        const podItems = Array.isArray(pod.items) ? pod.items : [];
        const hasOverflow = pod.count > 4 || podItems.length > 4;
        // Slots 1-3
        for (let i = 0; i < 3; i++) {
            if (podItems[i]) {
                podGrid.appendChild(createLargeTile(podItems[i], pod.color));
            }
            else {
                const emptySlot = document.createElement("div");
                emptySlot.className = "doc-pod-tile-empty";
                emptySlot.setAttribute("aria-hidden", "true");
                podGrid.appendChild(emptySlot);
            }
        }
        // Slot 4: either 2x2 mini-cluster (> 4 items), 4th large tile (== 4 items), or empty placeholder (< 4 items)
        if (hasOverflow) {
            const miniBtn = document.createElement("button");
            miniBtn.type = "button";
            miniBtn.className = "doc-pod-mini-grid";
            miniBtn.title = `查看全部 ${pod.count} 份「${pod.label}」`;
            const miniItems = podItems.slice(3, 7);
            for (let m = 0; m < 4; m++) {
                const mi = miniItems[m];
                const miniTile = document.createElement("span");
                if (mi) {
                    const mExt = String(fileExt(mi) || "DOC").toUpperCase().slice(0, 3);
                    miniTile.className = "doc-pod-mini-tile";
                    miniTile.style.setProperty("--tile-color", docPodTileColor(mi, pod.color));
                    miniTile.innerHTML = `<span class="doc-pod-mini-icon">${docPodTileIcon(mExt, 12)}</span>`;
                }
                else {
                    miniTile.className = "doc-pod-mini-tile is-placeholder";
                }
                miniBtn.appendChild(miniTile);
            }
            miniBtn.addEventListener("click", (e) => {
                e.stopPropagation();
                drillIntoDocPod(pod);
            });
            podGrid.appendChild(miniBtn);
        }
        else if (podItems[3]) {
            podGrid.appendChild(createLargeTile(podItems[3], pod.color));
        }
        else {
            const emptySlot = document.createElement("div");
            emptySlot.className = "doc-pod-tile-empty";
            emptySlot.setAttribute("aria-hidden", "true");
            podGrid.appendChild(emptySlot);
        }
        box.appendChild(podGrid);
        box.addEventListener("click", () => drillIntoDocPod(pod));
        box.addEventListener("keydown", (e) => {
            if (e.key === "Enter" || e.key === " ") {
                e.preventDefault();
                drillIntoDocPod(pod);
            }
        });
        const footer = document.createElement("button");
        footer.type = "button";
        footer.className = "doc-pod-footer";
        footer.innerHTML = `
      <span class="doc-pod-label">${escHtml(pod.label)}</span>
      <span class="doc-pod-count">${pod.count}</span>
    `;
        footer.addEventListener("click", () => drillIntoDocPod(pod));
        card.appendChild(box);
        card.appendChild(footer);
        grid.appendChild(card);
    });
    mainPane.appendChild(grid);
}
function closeAllAssignMenus() {
    document.querySelectorAll(".doc-assign-menu.open").forEach((m) => m.classList.remove("open"));
}
if (typeof document !== "undefined") {
    document.addEventListener("click", (e) => {
        if (!e.target.closest(".doc-assign-wrap")) {
            closeAllAssignMenus();
        }
    });
}
function renderDocSidebar(container) {
    const summary = state.docSummary || normalizeDocSummary({});
    const formats = summary.formats || [];
    const customCategories = summary.customCategories || [];
    container.innerHTML = "";
    // Section 1: Format auto-classification
    const sec1 = document.createElement("div");
    sec1.className = "doc-sidebar-section";
    sec1.innerHTML = `<div class="doc-sidebar-heading">${ICONS.layers(15)}<span>格式分类</span></div>`;
    const list1 = document.createElement("div");
    list1.className = "doc-sidebar-list";
    const allItem = document.createElement("button");
    allItem.type = "button";
    allItem.className = "doc-sidebar-item" + (!state.docFormatFilter && !state.docCustomCategoryFilter ? " active" : "");
    allItem.style.setProperty("--cat-color", DOC_FORMAT_COLORS.all);
    allItem.innerHTML = `<span class="doc-sidebar-icon">${ICONS.grid(18)}</span><span class="doc-sidebar-label">全部文档</span><span class="doc-sidebar-count">${summary.total}</span>`;
    allItem.onclick = () => {
        if (!state.docFormatFilter && !state.docCustomCategoryFilter)
            return;
        state.docFormatFilter = "";
        state.docCustomCategoryFilter = "";
        loadGallery();
    };
    list1.appendChild(allItem);
    formats.forEach((fmt) => {
        const item = document.createElement("button");
        item.type = "button";
        item.className = "doc-sidebar-item" + (state.docFormatFilter === fmt.id ? " active" : "");
        item.style.setProperty("--cat-color", fmt.color || DOC_FORMAT_COLORS.other);
        item.innerHTML = `<span class="doc-sidebar-icon">${docFormatIcon(fmt.id, 18)}</span><span class="doc-sidebar-label">${escHtml(fmt.label)}</span><span class="doc-sidebar-count">${fmt.count}</span>`;
        item.onclick = () => {
            state.docFormatFilter = state.docFormatFilter === fmt.id ? "" : fmt.id;
            loadGallery();
        };
        list1.appendChild(item);
    });
    sec1.appendChild(list1);
    container.appendChild(sec1);
    // Section 2: Custom categories
    const sec2 = document.createElement("div");
    sec2.className = "doc-sidebar-section";
    sec2.innerHTML = `<div class="doc-sidebar-heading">${ICONS.tag(15)}<span>自定义分类</span></div>`;
    const list2 = document.createElement("div");
    list2.className = "doc-sidebar-list";
    customCategories.forEach((cat) => {
        const isActive = state.docCustomCategoryFilter === cat.id;
        const row = document.createElement("div");
        row.className = "doc-sidebar-item doc-custom-item" + (isActive ? " active" : "");
        row.style.setProperty("--cat-color", cat.color || "#8B5CF6");
        const mainBtn = document.createElement("button");
        mainBtn.type = "button";
        mainBtn.className = "doc-sidebar-item-main";
        mainBtn.innerHTML = `<span class="doc-sidebar-icon">${ICONS.tag(18)}</span><span class="doc-sidebar-label" title="${escHtml(cat.name)}">${escHtml(cat.name)}</span><span class="doc-sidebar-count">${cat.count}</span>`;
        mainBtn.onclick = () => {
            state.docCustomCategoryFilter = isActive ? "" : cat.id;
            loadGallery();
        };
        row.appendChild(mainBtn);
        const actions = document.createElement("span");
        actions.className = "doc-sidebar-item-actions";
        const renameBtn = document.createElement("button");
        renameBtn.type = "button";
        renameBtn.className = "doc-pill-icon-btn";
        renameBtn.title = "重命名分类";
        renameBtn.innerHTML = ICONS.pencil(11);
        renameBtn.onclick = async (e) => {
            e.stopPropagation();
            const next = await showPromptDialog({
                title: "重命名分类",
                placeholder: "输入新的分类名称",
                defaultValue: cat.name,
                confirmText: "保存"
            });
            if (!next || !next.trim() || next.trim() === cat.name)
                return;
            try {
                await api.renameCategory(api.root, cat.id, next.trim(), cat.color);
                toast("分类已重命名");
                invalidateViewCache();
                await loadGallery();
            }
            catch (err) {
                toast("重命名失败: " + err.message);
            }
        };
        const delBtn = document.createElement("button");
        delBtn.type = "button";
        delBtn.className = "doc-pill-icon-btn danger";
        delBtn.title = "删除分类";
        delBtn.innerHTML = ICONS.x(11);
        delBtn.onclick = async (e) => {
            e.stopPropagation();
            if (!(await showConfirmDialog({
                title: "删除分类",
                message: `确定删除分类「${cat.name}」？文档本身不会被删除。`,
                confirmText: "删除",
                danger: true
            })))
                return;
            try {
                await api.deleteCategory(api.root, cat.id);
                if (state.docCustomCategoryFilter === cat.id)
                    state.docCustomCategoryFilter = "";
                toast("分类已删除");
                invalidateViewCache();
                await loadGallery();
            }
            catch (err) {
                toast("删除失败: " + err.message);
            }
        };
        actions.appendChild(renameBtn);
        actions.appendChild(delBtn);
        row.appendChild(actions);
        list2.appendChild(row);
    });
    sec2.appendChild(list2);
    // Full-width + 新建分类 button (expands inline form when clicked)
    const addBtn = document.createElement("button");
    addBtn.type = "button";
    addBtn.className = "doc-sidebar-add-btn";
    addBtn.innerHTML = `${ICONS.plus(16)}<span>新建分类</span>`;
    addBtn.onclick = () => {
        if (sec2.querySelector(".doc-sidebar-inline-create"))
            return;
        const form = document.createElement("form");
        form.className = "doc-sidebar-inline-create";
        let pickedColor = DOC_CATEGORY_COLORS[customCategories.length % DOC_CATEGORY_COLORS.length];
        form.innerHTML = `
      <div class="doc-inline-row">
        <span class="chip-dot doc-inline-preview-dot" style="background:${pickedColor};"></span>
        <input type="text" class="doc-inline-input" placeholder="输入分类名称..." maxlength="24" />
        <button type="submit" class="doc-pill-icon-btn" title="确认">${ICONS.check(13)}</button>
        <button type="button" class="doc-pill-icon-btn cancel-btn" title="取消">${ICONS.x(13)}</button>
      </div>
      <div class="doc-color-swatches" role="radiogroup" aria-label="选择分类颜色">
        ${DOC_CATEGORY_COLORS.map((c) => `<button type="button" class="doc-color-swatch${c === pickedColor ? " active" : ""}" data-color="${c}" style="--swatch:${c};" title="${c}"></button>`).join("")}
      </div>
    `;
        const input = form.querySelector(".doc-inline-input");
        const previewDot = form.querySelector(".doc-inline-preview-dot");
        form.querySelectorAll(".doc-color-swatch").forEach((sw) => {
            sw.onclick = () => {
                pickedColor = sw.dataset.color || pickedColor;
                if (previewDot)
                    previewDot.style.background = pickedColor;
                form.querySelectorAll(".doc-color-swatch").forEach((b) => b.classList.toggle("active", b === sw));
            };
        });
        form.querySelector(".cancel-btn").onclick = () => {
            form.remove();
            addBtn.style.display = "";
        };
        form.onsubmit = async (e) => {
            e.preventDefault();
            const name = input.value.trim();
            if (!name)
                return;
            try {
                await api.createCategory(api.root, name, pickedColor);
                toast(`已创建分类「${name}」`);
                invalidateViewCache();
                await loadGallery();
            }
            catch (err) {
                toast("创建失败: " + err.message);
            }
        };
        addBtn.style.display = "none";
        sec2.appendChild(form);
        input.focus();
    };
    sec2.appendChild(addBtn);
    container.appendChild(sec2);
}
function renderDocBatchBar(host) {
    if (!host)
        return;
    const selectedIds = Array.isArray(state.docSelectedIds) ? state.docSelectedIds : [];
    if (!selectedIds.length) {
        host.innerHTML = "";
        host.style.display = "none";
        return;
    }
    const summary = state.docSummary || normalizeDocSummary({});
    const customCategories = summary.customCategories || [];
    host.style.display = "flex";
    host.innerHTML = `
    <span class="doc-batch-info">已选择 <strong>${selectedIds.length}</strong> 份文档</span>
    <div class="doc-batch-actions">
      <select class="sort-select doc-batch-select" title="选择目标分类">
        <option value="">归类到自定义分类...</option>
        ${customCategories.map((c) => `<option value="${escHtml(c.id)}">${escHtml(c.name)}</option>`).join("")}
      </select>
      <button type="button" class="btn btn-primary doc-batch-apply">${ICONS.folderPlus(13)}<span>批量归类</span></button>
      <button type="button" class="btn doc-batch-clear">${ICONS.x(12)}<span>取消选择</span></button>
    </div>
  `;
    host.querySelector(".doc-batch-apply").onclick = async () => {
        const catId = host.querySelector(".doc-batch-select").value;
        if (!catId) {
            toast("请先选择一个目标分类");
            return;
        }
        try {
            await api.docsAssign(api.root, selectedIds, catId);
            toast(`已将 ${selectedIds.length} 份文档归类`);
            state.docSelectedIds = [];
            invalidateViewCache();
            await loadGallery();
        }
        catch (err) {
            toast("批量归类失败: " + err.message);
        }
    };
    host.querySelector(".doc-batch-clear").onclick = () => {
        state.docSelectedIds = [];
        loadGallery();
    };
}
// Channel Empty State & Direct Drag-and-Drop Dropzone
const CHANNEL_EMPTY_META = {
    all: {
        title: "把第一组回忆放进映集",
        hint: "照片、视频与文档一站汇聚，按时间轴优雅流淌，用标签串起每个故事。",
        buttonLabel: "选择本地素材",
        droppable: true
    },
    image: {
        title: "把第一组照片拖进来",
        hint: "支持 JPG · PNG · WebP · HEIC，导入后可按日期浏览与智能检索。",
        buttonLabel: "导入照片",
        droppable: true
    },
    video: {
        title: "拖入视频开启精彩剪辑",
        hint: "支持 MP4 · MOV · MKV 等主流格式，随时进入多轨时间轴精细剪辑。",
        buttonLabel: "导入视频",
        droppable: true
    },
    document: {
        title: "拖入文档自动智能归类",
        hint: "支持 PDF · Word · Markdown · 表格与代码，自动按格式与自定义分类整理。",
        buttonLabel: "导入文档",
        droppable: true
    },
    favorite: {
        title: "把挚爱瞬间收藏于此",
        hint: "点击素材上的爱心标记，或直接将珍贵文件拖入此处一键导入并收藏。",
        buttonLabel: "浏览所有回忆",
        droppable: true
    },
    music: {
        title: "拖入音频开启 Hi-Fi 音乐之旅",
        hint: "支持 MP3 · WAV · FLAC · M4A，导入后自动生成交互式波形轨道。",
        buttonLabel: "导入音乐",
        droppable: true
    },
    trash: {
        title: "最近删除为空",
        hint: "删除的文件会先暂存在这里，随时可以一键还原。",
        buttonLabel: "",
        droppable: false
    }
};
function buildChannelDynamicIcon(channel) {
    const ch = CHANNEL_EMPTY_META[channel] ? channel : "all";
    if (ch === "all") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="empAllOrb" x1="16" y1="14" x2="80" y2="82" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#38bdf8"/>
            <stop offset="55%" stop-color="#6366f1"/>
            <stop offset="100%" stop-color="#a855f7"/>
          </linearGradient>
          <linearGradient id="empAllRing" x1="12" y1="12" x2="84" y2="84" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#7dd3fc" stop-opacity="0.9"/>
            <stop offset="100%" stop-color="#818cf8" stop-opacity="0.18"/>
          </linearGradient>
        </defs>
        <g class="emp-orbit-ring">
          <circle cx="48" cy="48" r="37" stroke="url(#empAllRing)" stroke-width="1.6" stroke-dasharray="10 7"/>
          <circle cx="48" cy="11" r="3.4" fill="#7dd3fc"/>
        </g>
        <circle cx="48" cy="48" r="25" fill="url(#empAllOrb)" fill-opacity="0.24" stroke="url(#empAllOrb)" stroke-width="1.6"/>
        <g class="emp-compass-star">
          <path d="M48 25L53.2 42.8L71 48L53.2 53.2L48 71L42.8 53.2L25 48L42.8 42.8L48 25Z" fill="url(#empAllOrb)"/>
          <circle cx="48" cy="48" r="4.5" fill="#f8fafc"/>
        </g>
      </svg>
    `;
    }
    if (ch === "image") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="empImgGrad" x1="16" y1="18" x2="82" y2="78" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#22d3ee"/>
            <stop offset="100%" stop-color="#3b82f6"/>
          </linearGradient>
        </defs>
        <g class="emp-card-back">
          <rect x="18" y="24" width="44" height="36" rx="9" transform="rotate(-11 40 42)" fill="#38bdf8" fill-opacity="0.18" stroke="#38bdf8" stroke-opacity="0.55" stroke-width="1.5"/>
        </g>
        <g class="emp-card-mid">
          <rect x="34" y="22" width="44" height="36" rx="9" transform="rotate(9 56 40)" fill="#60a5fa" fill-opacity="0.18" stroke="#60a5fa" stroke-opacity="0.55" stroke-width="1.5"/>
        </g>
        <g class="emp-card-front">
          <rect x="23" y="29" width="50" height="40" rx="10" fill="url(#empImgGrad)" fill-opacity="0.22" stroke="url(#empImgGrad)" stroke-width="1.8"/>
          <circle class="emp-sun-glint" cx="37" cy="42" r="4.5" fill="#bae6fd"/>
          <path d="M27 63L41 49L51 58L58 51L69 63H27Z" fill="url(#empImgGrad)" fill-opacity="0.88"/>
        </g>
      </svg>
    `;
    }
    if (ch === "video") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="empVidGrad" x1="16" y1="20" x2="80" y2="78" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#8b5cf6"/>
            <stop offset="100%" stop-color="#3b82f6"/>
          </linearGradient>
        </defs>
        <g class="emp-vid-frame">
          <rect x="17" y="25" width="62" height="46" rx="11" fill="url(#empVidGrad)" fill-opacity="0.2" stroke="url(#empVidGrad)" stroke-width="1.8"/>
          <line x1="18" y1="36" x2="78" y2="36" stroke="url(#empVidGrad)" stroke-width="1.5" stroke-opacity="0.7"/>
          <path d="M29 25L35 36M44 25L50 36M59 25L65 36" stroke="#c4b5fd" stroke-width="1.6" stroke-linecap="round"/>
        </g>
        <g class="emp-play-prism">
          <circle cx="48" cy="53" r="13" fill="url(#empVidGrad)" fill-opacity="0.28"/>
          <polygon points="44,46 57,53 44,60" fill="#f8fafc"/>
        </g>
      </svg>
    `;
    }
    if (ch === "document") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <g class="emp-doc-back">
          <rect x="30" y="18" width="40" height="52" rx="8" fill="var(--emp-accent)" fill-opacity="0.14" stroke="var(--emp-accent)" stroke-opacity="0.45" stroke-width="1.5"/>
        </g>
        <g class="emp-doc-front">
          <path d="M24 26C24 22.686 26.686 20 30 20H54L66 32V70C66 73.314 63.314 76 60 76H30C26.686 76 24 73.314 24 70V26Z" fill="var(--emp-accent)" fill-opacity="0.2" stroke="var(--emp-accent)" stroke-width="1.8"/>
          <path d="M54 20V32H66" stroke="var(--emp-accent)" stroke-width="1.6" stroke-linejoin="round"/>
          <line x1="33" y1="43" x2="57" y2="43" stroke="var(--emp-accent-soft)" stroke-width="2.4" stroke-linecap="round"/>
          <line x1="33" y1="52" x2="53" y2="52" stroke="var(--emp-accent-soft)" stroke-width="2.4" stroke-linecap="round" stroke-opacity="0.8"/>
          <line x1="33" y1="61" x2="47" y2="61" stroke="var(--emp-accent-soft)" stroke-width="2.4" stroke-linecap="round" stroke-opacity="0.6"/>
        </g>
        <rect class="emp-doc-beam" x="22" y="34" width="46" height="3.2" rx="1.6" fill="var(--emp-accent-soft)"/>
      </svg>
    `;
    }
    if (ch === "favorite") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="empFavGrad" x1="20" y1="22" x2="76" y2="76" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#fb7185"/>
            <stop offset="100%" stop-color="#e11d48"/>
          </linearGradient>
        </defs>
        <circle class="emp-heart-halo" cx="48" cy="48" r="27" stroke="#fb7185" stroke-width="1.6" stroke-opacity="0.65"/>
        <g class="emp-heart-core">
          <path d="M48 72.5L44.2 69C30.8 56.8 22 48.8 22 39C22 31.1 28.2 25 36 25C40.4 25 44.6 27.1 48 30.4C51.4 27.1 55.6 25 60 25C67.8 25 74 31.1 74 39C74 48.8 65.2 56.8 51.8 69L48 72.5Z" fill="url(#empFavGrad)" fill-opacity="0.28" stroke="url(#empFavGrad)" stroke-width="2"/>
          <path d="M36 33.5C32.5 34.4 30.2 37.3 30.2 40.8" stroke="#ffe4e6" stroke-width="2.2" stroke-linecap="round"/>
        </g>
      </svg>
    `;
    }
    if (ch === "music") {
        return `
      <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
        <defs>
          <linearGradient id="empMusGrad" x1="16" y1="16" x2="80" y2="80" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#f59e0b"/>
            <stop offset="100%" stop-color="#ec4899"/>
          </linearGradient>
        </defs>
        <g class="emp-vinyl-spin">
          <circle cx="44" cy="50" r="24" fill="url(#empMusGrad)" fill-opacity="0.18" stroke="url(#empMusGrad)" stroke-width="1.8"/>
          <circle cx="44" cy="50" r="15" stroke="#f9a8d4" stroke-opacity="0.45" stroke-width="1.2" stroke-dasharray="6 5"/>
          <circle cx="44" cy="50" r="6" fill="url(#empMusGrad)"/>
          <circle cx="44" cy="50" r="2.2" fill="#0f172a"/>
        </g>
        <g class="emp-eq-bars">
          <rect class="emp-eq-b1" x="64" y="42" width="4" height="22" rx="2" fill="#fbbf24"/>
          <rect class="emp-eq-b2" x="71" y="36" width="4" height="28" rx="2" fill="#f472b6"/>
          <rect class="emp-eq-b3" x="78" y="46" width="4" height="18" rx="2" fill="#fb7185"/>
        </g>
        <g class="emp-music-note">
          <path d="M58 29V18L70 15V26" stroke="#fde68a" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>
          <circle cx="55.5" cy="29.5" r="2.8" fill="#fde68a"/>
          <circle cx="67.5" cy="26.5" r="2.8" fill="#f9a8d4"/>
        </g>
      </svg>
    `;
    }
    return `
    <svg class="empty-icon-svg" viewBox="0 0 96 96" fill="none" aria-hidden="true">
      <g class="emp-trash-lid">
        <path d="M30 31H66" stroke="#94a3b8" stroke-width="2.2" stroke-linecap="round"/>
        <path d="M40 31V25.5C40 23.8 41.3 22.5 43 22.5H53C54.7 22.5 56 23.8 56 25.5V31" stroke="#94a3b8" stroke-width="1.8" stroke-linecap="round"/>
      </g>
      <path d="M32 36H64L61.2 69.5C60.9 72.6 58.3 75 55.2 75H40.8C37.7 75 35.1 72.6 34.8 69.5L32 36Z" fill="#64748b" fill-opacity="0.2" stroke="#94a3b8" stroke-width="1.8" stroke-linejoin="round"/>
      <line x1="42" y1="45" x2="43" y2="65" stroke="#cbd5e1" stroke-opacity="0.65" stroke-width="1.8" stroke-linecap="round"/>
      <line x1="48" y1="45" x2="48" y2="65" stroke="#cbd5e1" stroke-opacity="0.65" stroke-width="1.8" stroke-linecap="round"/>
      <line x1="54" y1="45" x2="53" y2="65" stroke="#cbd5e1" stroke-opacity="0.65" stroke-width="1.8" stroke-linecap="round"/>
    </svg>
  `;
}
if (typeof window !== "undefined" && !window.__momentGlobalDropGuard) {
    window.__momentGlobalDropGuard = true;
    window.addEventListener("dragover", (e) => {
        e.preventDefault();
    });
    window.addEventListener("drop", (e) => {
        e.preventDefault();
    });
}
function readFileAsDataUrl(file) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve({
            name: file.name || "untitled",
            type: file.type || "",
            size: file.size || 0,
            data_base64: String(reader.result || "")
        });
        reader.onerror = () => reject(new Error("读取文件失败: " + (file.name || "")));
        reader.readAsDataURL(file);
    });
}
export function renderChannelEmptyState(view, options = {}) {
    const channel = CHANNEL_EMPTY_META[view] ? view : "all";
    const defaults = CHANNEL_EMPTY_META[channel];
    const droppable = options.droppable !== undefined ? Boolean(options.droppable) : defaults.droppable;
    const isFilterEmpty = Boolean(options.isFilterEmpty);
    const title = options.title !== undefined ? options.title : defaults.title;
    const hint = options.hint !== undefined ? options.hint : defaults.hint;
    const buttonLabel = options.buttonLabel !== undefined ? options.buttonLabel : defaults.buttonLabel;
    const compact = Boolean(options.compact);
    const section = document.createElement("section");
    section.className = "empty-state library-guide empty-dropzone"
        + (droppable ? " is-droppable" : " is-readonly")
        + (compact ? " is-compact" : "");
    section.dataset.channel = channel;
    if (options.accentColor) {
        section.style.setProperty("--emp-accent", options.accentColor);
        section.style.setProperty("--emp-accent-soft", options.accentColor);
    }
    const defaultDropHint = "拖入文件或点击导入";
    const triggerLabel = isFilterEmpty ? (defaults.buttonLabel || "选择本地素材") : (buttonLabel || defaults.buttonLabel || "选择本地素材");
    const iconMarkup = droppable
        ? `
      <button type="button" class="empty-unified-trigger empty-dynamic-icon" aria-label="${escHtml(triggerLabel)}">
        <div class="empty-icon-aura" aria-hidden="true"></div>
        <div class="empty-drop-halo" aria-hidden="true"></div>
        <div class="empty-icon-glass">
          ${buildChannelDynamicIcon(channel)}
        </div>
        <div class="empty-trigger-meta">
          <span class="empty-trigger-label">${escHtml(triggerLabel)}</span>
          <span class="empty-trigger-sub">
            <span class="empty-drop-hint-dot" aria-hidden="true"></span>
            <span class="empty-drop-hint-text">${defaultDropHint}</span>
          </span>
        </div>
      </button>
    `
        : `
      <div class="empty-dynamic-icon is-display-only" role="img" aria-label="${escHtml(title)}">
        <div class="empty-icon-aura" aria-hidden="true"></div>
        <div class="empty-icon-glass">
          ${buildChannelDynamicIcon(channel)}
        </div>
      </div>
    `;
    section.innerHTML = `
    ${iconMarkup}
    <h3></h3>
    <p></p>
    ${isFilterEmpty && buttonLabel ? `<button type="button" class="btn empty-secondary-pill"></button>` : ""}
  `;
    section.querySelector("h3").textContent = title;
    section.querySelector("p").textContent = hint;
    const defaultImportAction = () => {
        const importBtn = $("importBtn");
        if (importBtn)
            importBtn.click();
    };
    const triggerBtn = section.querySelector(".empty-unified-trigger");
    if (triggerBtn) {
        triggerBtn.onclick = !isFilterEmpty && typeof options.onAction === "function"
            ? options.onAction
            : defaultImportAction;
    }
    const secondaryBtn = section.querySelector(".empty-secondary-pill");
    if (secondaryBtn) {
        secondaryBtn.textContent = buttonLabel;
        secondaryBtn.onclick = typeof options.onAction === "function" ? options.onAction : defaultImportAction;
    }
    if (droppable) {
        const hintTextEl = section.querySelector(".empty-drop-hint-text");
        let dragDepth = 0;
        let isImporting = false;
        const setDragOver = (active) => {
            if (isImporting)
                return;
            section.classList.toggle("is-dragover", active);
            if (hintTextEl) {
                hintTextEl.textContent = active ? "松手即可导入到当前频道" : defaultDropHint;
            }
        };
        const onDragEnter = (e) => {
            e.preventDefault();
            e.stopPropagation();
            dragDepth += 1;
            setDragOver(true);
        };
        const onDragOver = (e) => {
            e.preventDefault();
            e.stopPropagation();
            if (e.dataTransfer) {
                e.dataTransfer.dropEffect = "copy";
            }
            if (!section.classList.contains("is-dragover")) {
                setDragOver(true);
            }
        };
        const onDragLeave = (e) => {
            e.preventDefault();
            e.stopPropagation();
            dragDepth = Math.max(0, dragDepth - 1);
            if (dragDepth === 0) {
                setDragOver(false);
            }
        };
        const onDrop = async (e) => {
            e.preventDefault();
            e.stopPropagation();
            dragDepth = 0;
            setDragOver(false);
            if (isImporting)
                return;
            const fileList = e.dataTransfer && e.dataTransfer.files ? Array.from(e.dataTransfer.files) : [];
            if (!fileList.length) {
                toast("未检测到可导入的本地文件");
                return;
            }
            isImporting = true;
            section.classList.add("is-importing");
            if (hintTextEl) {
                hintTextEl.textContent = `正在导入 ${fileList.length} 个文件...`;
            }
            if (triggerBtn) {
                triggerBtn.disabled = true;
            }
            try {
                const payload = await Promise.all(fileList.map((file) => readFileAsDataUrl(file)));
                const targetChannel = options.channel || channel || state.view || "all";
                const categoryId = options.categoryId !== undefined
                    ? options.categoryId
                    : (targetChannel === "document" ? (state.docCustomCategoryFilter || "") : "");
                const res = await api.importUpload(api.root, payload, {
                    channel: targetChannel,
                    category_id: categoryId
                });
                const importedCount = typeof res?.imported === "number"
                    ? res.imported
                    : Number(res?.imported_count ?? res?.count ?? (Array.isArray(res?.imported) ? res.imported.length : 0));
                invalidateViewCache();
                state.lastSummaryAt = 0;
                state.lastTagsAt = 0;
                if (state.query) {
                    state.query = "";
                    const searchInput = $("searchInput");
                    if (searchInput)
                        searchInput.value = "";
                }
                if (targetChannel === "document" && state.docFormatFilter) {
                    state.docFormatFilter = "";
                }
                await refreshSummary({ force: true });
                if (typeof options.onImported === "function") {
                    await options.onImported(res, importedCount);
                }
                else {
                    await loadGallery({ force: true });
                }
                if (importedCount > 0) {
                    toast(`已成功导入 ${importedCount} 个文件`);
                }
                else if (res && res.error) {
                    toast("导入失败: " + res.error);
                }
                else {
                    toast("未导入文件（可能为重复文件或不支持的格式）");
                }
            }
            catch (err) {
                isImporting = false;
                section.classList.remove("is-importing");
                if (hintTextEl) {
                    hintTextEl.textContent = defaultDropHint;
                }
                if (triggerBtn) {
                    triggerBtn.disabled = false;
                }
                toast("导入失败: " + (err && err.message ? err.message : "未知错误"));
            }
        };
        section.addEventListener("dragenter", onDragEnter);
        section.addEventListener("dragover", onDragOver);
        section.addEventListener("dragleave", onDragLeave);
        section.addEventListener("drop", onDrop);
    }
    return section;
}
// Gallery
export function galleryAction(title, hint, label, action, options = {}) {
    const area = $("contentArea");
    area.innerHTML = "";
    const emptyEl = renderChannelEmptyState(options.view || state.view || "all", Object.assign({}, options, {
        title,
        hint,
        buttonLabel: label,
        onAction: action
    }));
    area.appendChild(emptyEl);
}
const VIEW_CACHE_TTL_MS = 30000;
const VIEW_CACHE_FRESH_MS = 2000;
let galleryRenderRaf = 0;
function getGalleryCacheKey() {
    return [
        state.view,
        state.query || "",
        state.sort || "newest",
        state.tagId ?? "",
        state.docFormatFilter || "",
        state.docCustomCategoryFilter || ""
    ].join("|");
}
function computeGallerySignature(items, docSummary) {
    const arr = Array.isArray(items) ? items : [];
    let sig = String(arr.length) + ":";
    for (let i = 0; i < arr.length; i++) {
        const it = arr[i];
        sig += `${it.id ?? ""}|${it.name || it.title || ""}|${it.favorite || it.is_favorite ? 1 : 0}|${Array.isArray(it.tag_ids) ? it.tag_ids.length : (Array.isArray(it.tags) ? it.tags.length : 0)};`;
    }
    if (docSummary) {
        sig += "#doc:" + docSummary.total + ":" + (docSummary.formats ? docSummary.formats.map((f) => f.id + "=" + f.count).join(",") : "") + ":" + (docSummary.customCategories ? docSummary.customCategories.map((c) => c.id + "=" + c.name + ":" + c.count).join(",") : "");
    }
    return sig;
}
let galleryRequest = null;
let pageObserver = null;
function stopGallery() {
    galleryEpoch++;
    galleryRequest?.abort();
    pageObserver?.disconnect();
    if (galleryRenderRaf)
        cancelAnimationFrame(galleryRenderRaf);
}
window.addEventListener("moment:leave-gallery", stopGallery);
let galleryEpoch = 0;
let galleryTotal = 0;
let nextPage = null;
export async function loadGallery(seqOrOpts = state.viewSwitchSeq, maybeOpts = {}) {
    const isOptsArg = seqOrOpts && typeof seqOrOpts === "object";
    const seq = isOptsArg ? state.viewSwitchSeq : seqOrOpts;
    const opts = isOptsArg ? seqOrOpts : (maybeOpts || {});
    const force = Boolean(opts && opts.force);
    const isDocView = state.view === "document";
    const cacheKey = getGalleryCacheKey();
    stopGallery();
    const epoch = galleryEpoch;
    galleryRequest = new AbortController();
    const { signal } = galleryRequest;
    const stale = () => epoch !== galleryEpoch || seq !== state.viewSwitchSeq || cacheKey !== getGalleryCacheKey();
    const kindParam = state.view === "image"
        ? "photo"
        : ["video", "document"].includes(state.view)
            ? state.view
            : "";
    const payload = {
        root: api.root, limit: 60, offset: 0,
        kind: kindParam,
        tag_id: isDocView ? (state.docCustomCategoryFilter || null) : state.tagId,
        doc_category: isDocView && state.docFormatFilter && state.docFormatFilter !== "__recent__" ? state.docFormatFilter : undefined,
        favorite: state.view === "favorite" ? true : undefined,
        query: state.query || "",
        sort: state.sort || "newest"
    };
    const isDocOverview = isDocView && !state.docFormatFilter && !state.docCustomCategoryFilter && !state.query;
    nextPage = isDocOverview ? null : async () => {
        const offset = state.items.length;
        const data = await api.post("/library/query", { ...payload, offset }, signal);
        if (stale() || state.items.length !== offset)
            return;
        const page = data.items || [];
        const ids = new Set(state.items.map(item => item.id));
        if (!page.length || page.some(item => ids.has(item.id)) || data.total !== galleryTotal) {
            toast("媒体库已变化，已刷新列表");
            await loadGallery({ force: true });
            return;
        }
        state.items = state.items.concat(page);
    };
    const cached = state.viewCache && state.viewCache[cacheKey];
    const now = Date.now();
    const hasValidCache = !force && Boolean(cached && (now - cached.ts < VIEW_CACHE_TTL_MS));
    if (hasValidCache) {
        galleryTotal = cached.total ?? cached.items.length;
        state.items = cached.items;
        if (isDocView && cached.docSummary) {
            state.docSummary = cached.docSummary;
        }
        if (isDocOverview && cached.docLibraryPods) {
            state.docLibraryPods = cached.docLibraryPods;
        }
        scheduleGalleryRender(seq, isDocView);
        // Background stale-while-revalidate if older than VIEW_CACHE_FRESH_MS
        if (now - cached.ts >= VIEW_CACHE_FRESH_MS) {
            (async () => {
                try {
                    const [res, freshDocSummary] = await Promise.all([
                        api.post("/library/query", payload, signal),
                        isDocView ? fetchDocSummary() : Promise.resolve(null)
                    ]);
                    if (stale())
                        return;
                    const freshItems = res.items || res.media || (Array.isArray(res) ? res : []);
                    const freshDocPods = isDocOverview ? await fetchDocLibraryView(freshItems, freshDocSummary) : null;
                    if (stale())
                        return;
                    const freshSig = computeGallerySignature(freshItems, isDocView ? freshDocSummary : null);
                    state.viewCache[cacheKey] = {
                        items: freshItems, total: res.total,
                        docSummary: isDocView ? freshDocSummary : null,
                        docLibraryPods: freshDocPods,
                        sig: freshSig,
                        ts: Date.now()
                    };
                    if (state.items === cached.items && (freshSig !== cached.sig || cached.total !== res.total)) {
                        galleryTotal = res.total ?? freshItems.length;
                        state.items = freshItems;
                        if (isDocView && freshDocSummary)
                            state.docSummary = freshDocSummary;
                        if (isDocOverview && freshDocPods)
                            state.docLibraryPods = freshDocPods;
                        scheduleGalleryRender(seq, isDocView);
                    }
                }
                catch (_) {
                }
            })();
        }
        return true;
    }
    try {
        const [res, freshDocSummary] = await Promise.all([
            api.post("/library/query", payload, signal),
            isDocView ? fetchDocSummary() : Promise.resolve(null)
        ]);
        if (stale())
            return false;
        state.items = res.items || res.media || (Array.isArray(res) ? res : []);
        galleryTotal = res.total ?? state.items.length;
        if (isDocView && freshDocSummary)
            state.docSummary = freshDocSummary;
        const freshDocPods = isDocOverview ? await fetchDocLibraryView(state.items, state.docSummary) : null;
        if (stale())
            return false;
        const sig = computeGallerySignature(state.items, isDocView ? state.docSummary : null);
        state.viewCache[cacheKey] = {
            items: state.items, total: galleryTotal,
            docSummary: isDocView ? state.docSummary : null,
            docLibraryPods: freshDocPods,
            sig,
            ts: Date.now()
        };
    }
    catch (err) {
        if (stale())
            return false;
        state.items = [];
        $("viewCount").textContent = "";
        galleryAction("媒体库暂时无法读取", "请确认媒体库所在磁盘已连接，再重新读取。", "重新读取", async () => {
            await refreshSummary();
            await loadCurrentView();
        });
        return false;
    }
    scheduleGalleryRender(seq, isDocView);
    return true;
}
function scheduleGalleryRender(seq, isDocView) {
    if (galleryRenderRaf)
        cancelAnimationFrame(galleryRenderRaf);
    galleryRenderRaf = requestAnimationFrame(() => {
        galleryRenderRaf = 0;
        if (seq !== state.viewSwitchSeq)
            return;
        renderGalleryDOM(isDocView);
    });
}
function renderGalleryDOM(isDocView) {
    $("viewCount").textContent = galleryTotal + " 项";
    const area = $("contentArea");
    if (!area)
        return;
    const rootFrag = document.createDocumentFragment();
    let targetArea = rootFrag;
    let docBatchHost = null;
    if (isDocView) {
        const split = document.createElement("div");
        split.className = "doc-split-layout";
        const sidebar = document.createElement("aside");
        sidebar.id = "docClassBar";
        sidebar.className = "doc-sidebar";
        renderDocSidebar(sidebar);
        const mainPane = document.createElement("div");
        mainPane.className = "doc-main-pane";
        if (state.docFormatFilter || state.docCustomCategoryFilter) {
            renderDocDrillHeader(mainPane);
        }
        docBatchHost = document.createElement("div");
        docBatchHost.id = "docBatchBar";
        docBatchHost.className = "doc-batch-bar";
        renderDocBatchBar(docBatchHost);
        mainPane.appendChild(docBatchHost);
        split.appendChild(sidebar);
        split.appendChild(mainPane);
        rootFrag.appendChild(split);
        targetArea = mainPane;
    }
    if (!state.items.length) {
        let activeDocCatColor = "";
        if (isDocView && state.docCustomCategoryFilter) {
            const cats = (state.docSummary && state.docSummary.customCategories) || [];
            const foundCat = cats.find((c) => String(c.id) === String(state.docCustomCategoryFilter));
            if (foundCat && foundCat.color)
                activeDocCatColor = foundCat.color;
        }
        const renderEmpty = (opts = {}) => {
            const emptyEl = renderChannelEmptyState(state.view, Object.assign({
                accentColor: activeDocCatColor || undefined
            }, opts));
            if (isDocView) {
                targetArea.appendChild(emptyEl);
                area.innerHTML = "";
                area.style.setProperty("--card-min", state.cardMin + "px");
                area.appendChild(rootFrag);
            }
            else {
                area.innerHTML = "";
                area.appendChild(emptyEl);
            }
        };
        if (state.query || state.tagId !== null || (isDocView && (state.docFormatFilter || state.docCustomCategoryFilter))) {
            renderEmpty({
                isFilterEmpty: true,
                title: "没有匹配的素材",
                hint: "试试其他关键词，或清除当前筛选；也可以直接拖入新文件到上方图标。",
                buttonLabel: "清除筛选",
                onAction: () => {
                    state.query = "";
                    state.docFormatFilter = "";
                    state.docCustomCategoryFilter = "";
                    switchView(state.view);
                }
            });
        }
        else if (state.view === "favorite") {
            renderEmpty({
                onAction: () => switchView("all")
            });
        }
        else {
            renderEmpty({
                onAction: () => $("importBtn").click()
            });
        }
        return;
    }
    // Document App Library Liquid-Glass Pods Grid for "全部文档" overview
    if (isDocView && !state.docFormatFilter && !state.docCustomCategoryFilter && !state.query) {
        renderDocAppLibraryGrid(targetArea, state.docLibraryPods);
        area.innerHTML = "";
        area.style.setProperty("--card-min", state.cardMin + "px");
        area.appendChild(rootFrag);
        return;
    }
    const buildMediaCard = (item, idx) => {
        const card = document.createElement("div");
        card.className = "media-card";
        card.style.setProperty("--i", String(Math.min(idx, 10)));
        const kind = mediaKind(item);
        const rel = mediaRel(item);
        const name = mediaName(item);
        const isFav = Boolean(item.favorite || item.is_favorite);
        const dateStr = formatShortDate(item);
        const sizeStr = formatSize(item.size_bytes != null ? item.size_bytes : item.size);
        const tagDots = Array.isArray(item.tags) && item.tags.length
            ? `<span class="tag-dots">${item.tags.slice(0, 3).map((t) => `<span class="tag-dot" style="background:${escHtml(t.color || "var(--accent)")};" title="${escHtml(t.name || "")}"></span>`).join("")}</span>`
            : "";
        let coverHtml = "";
        if (kind === "document") {
            const ext = fileExt(item);
            const docMeta = docCategoryMeta(ext);
            coverHtml = `
        <div class="doc-cover" style="--doc-color:${docMeta.color};--doc-tint:${docMeta.tint};">
          <div class="doc-cover-top">
            <div class="doc-icon-box">${docMeta.icon}</div>
            <span class="doc-ext-pill">${escHtml(ext)}</span>
          </div>
          <div class="doc-lines" aria-hidden="true">
            <div class="doc-line w-85"></div>
            <div class="doc-line w-65"></div>
            <div class="doc-line w-45"></div>
          </div>
          <div class="doc-cover-foot">
            <span>${escHtml(docMeta.label)}</span>
            <span>${escHtml(sizeStr)}</span>
          </div>
        </div>
      `;
        }
        else if (kind === "video") {
            coverHtml = `
        <div class="video-poster-fallback"></div>
        <img class="media-thumb" loading="lazy" decoding="async" fetchpriority="${idx < 8 ? "high" : "auto"}" src="${escHtml(api.thumbUrl(rel, 480))}" alt="${escHtml(name)}" onerror="this.style.display='none'" />
        <span class="video-badge">${ICONS.video(12)}<span>视频</span></span>
        <div class="video-play-overlay">
          <div class="video-play-circle">${ICONS.play(16)}</div>
        </div>
      `;
        }
        else {
            coverHtml = `<img class="media-thumb" loading="lazy" decoding="async" fetchpriority="${idx < 8 ? "high" : "auto"}" src="${escHtml(api.thumbUrl(rel, 480))}" alt="${escHtml(name)}" />`;
        }
        const hoverActions = `
      <div class="card-hover-actions ${isFav ? "has-fav" : ""}">
        ${kind === "video" ? `<button class="card-icon-btn act-edit" type="button" title="视频剪辑">${ICONS.scissors(14)}</button>` : ""}
        <button class="card-icon-btn act-fav ${isFav ? "is-fav" : ""}" type="button" title="${isFav ? "取消收藏" : "收藏"}">${isFav ? ICONS.heartFilled(14) : ICONS.heart(14)}</button>
        <button class="card-icon-btn act-info" type="button" title="显示信息检查器">${ICONS.info(14)}</button>
        <button class="card-icon-btn act-rename" type="button" title="重命名">${ICONS.pencil(14)}</button>
        <button class="card-icon-btn act-trash" type="button" title="移至最近删除">${ICONS.trash(14)}</button>
      </div>
    `;
        const customCats = isDocView && state.docSummary ? (state.docSummary.customCategories || []) : [];
        const itemTagIds = new Set((Array.isArray(item.tag_ids) ? item.tag_ids : [])
            .concat(Array.isArray(item.tags) ? item.tags.map((t) => t && t.id) : [])
            .filter(Boolean)
            .map(String));
        const isDocSelected = isDocView && state.docSelectedIds.includes(item.id);
        if (isDocSelected)
            card.classList.add("is-selected");
        let docCardTagsHtml = "";
        if (isDocView && kind === "document") {
            const assignedCats = customCats.filter((c) => itemTagIds.has(c.id));
            const catTags = assignedCats.slice(0, 2).map((c) => (`<span class="doc-card-cat-tag"><span class="chip-dot" style="background:${escHtml(c.color)};"></span><span>${escHtml(c.name)}</span></span>`)).join("");
            docCardTagsHtml = `
        <div class="doc-card-footer-row">
          <div class="doc-card-tags">${catTags}</div>
          <div class="doc-assign-wrap">
            <button class="mini-btn doc-assign-btn" type="button" title="归类到自定义分类">${ICONS.folderPlus(12)}<span>归类</span></button>
            <div class="doc-assign-menu" role="menu">
              ${customCats.length
                ? customCats.map((c) => {
                    const active = itemTagIds.has(c.id);
                    return `<button type="button" class="doc-assign-option${active ? " is-assigned" : ""}" data-cat-id="${escHtml(c.id)}"><span class="chip-dot" style="background:${escHtml(c.color)};"></span><span class="doc-assign-opt-name">${escHtml(c.name)}</span>${active ? ICONS.check(12) : ""}</button>`;
                }).join("")
                : `<div class="doc-assign-empty">暂无自定义分类，请先点击上方「新建分类」</div>`}
            </div>
          </div>
        </div>
      `;
        }
        const docSelectBtn = isDocView && kind === "document"
            ? `<button class="doc-select-check${isDocSelected ? " checked" : ""}" type="button" title="${isDocSelected ? "取消选择" : "选择文档"}">${isDocSelected ? ICONS.check(12) : ""}</button>`
            : "";
        card.innerHTML = `
      <div class="media-thumb-wrap">
        ${coverHtml}
        ${docSelectBtn}
        ${hoverActions}
      </div>
      <div class="media-info">
        <div class="media-name" title="${escHtml(name)}">${escHtml(name)}</div>
        <div class="media-meta">
          <div class="media-meta-left">
            <span>${escHtml(dateStr || sizeStr)}</span>
            ${tagDots}
          </div>
          <span>${escHtml(dateStr ? sizeStr : "")}</span>
        </div>
        ${docCardTagsHtml}
      </div>
    `;
        card.addEventListener("click", (e) => {
            if (e.target.closest(".card-hover-actions") || e.target.closest(".doc-assign-wrap") || e.target.closest(".doc-select-check"))
                return;
            openLightbox(item);
        });
        const selectBtn = card.querySelector(".doc-select-check");
        if (selectBtn) {
            selectBtn.addEventListener("click", (e) => {
                e.stopPropagation();
                const pos = state.docSelectedIds.indexOf(item.id);
                if (pos >= 0) {
                    state.docSelectedIds.splice(pos, 1);
                    card.classList.remove("is-selected");
                    selectBtn.classList.remove("checked");
                    selectBtn.innerHTML = "";
                }
                else {
                    state.docSelectedIds.push(item.id);
                    card.classList.add("is-selected");
                    selectBtn.classList.add("checked");
                    selectBtn.innerHTML = ICONS.check(12);
                }
                renderDocBatchBar(docBatchHost);
            });
        }
        const assignBtn = card.querySelector(".doc-assign-btn");
        const assignMenu = card.querySelector(".doc-assign-menu");
        if (assignBtn && assignMenu) {
            assignBtn.addEventListener("click", (e) => {
                e.stopPropagation();
                const wasOpen = assignMenu.classList.contains("open");
                closeAllAssignMenus();
                if (!wasOpen)
                    assignMenu.classList.add("open");
            });
            assignMenu.querySelectorAll(".doc-assign-option").forEach((opt) => {
                opt.addEventListener("click", async (e) => {
                    e.stopPropagation();
                    const catId = opt.dataset.catId;
                    closeAllAssignMenus();
                    try {
                        await api.docsAssign(api.root, [item.id], catId);
                        toast("已更新文档分类");
                        invalidateViewCache();
                        await loadGallery();
                    }
                    catch (err) {
                        toast("归类失败: " + err.message);
                    }
                });
            });
        }
        card.querySelector(".act-fav").addEventListener("click", async (e) => {
            e.stopPropagation();
            try {
                await api.post("/library/media/favorite", { root: api.root, id: item.id });
                await refreshSummary();
                await loadGallery();
            }
            catch (err) {
                toast("操作失败: " + err.message);
            }
        });
        card.querySelector(".act-info").addEventListener("click", (e) => {
            e.stopPropagation();
            openLightbox(item, { openInspector: true });
        });
        card.querySelector(".act-rename").addEventListener("click", async (e) => {
            e.stopPropagation();
            const nextName = await showPromptDialog({
                title: "重命名媒体",
                placeholder: "输入新名称",
                defaultValue: name,
                confirmText: "保存"
            });
            if (!nextName || !nextName.trim())
                return;
            try {
                await api.post("/library/media/rename", { root: api.root, id: item.id, name: nextName.trim() });
                toast("已重命名");
                invalidateViewCache();
                await loadGallery();
            }
            catch (err) {
                toast("重命名失败: " + err.message);
            }
        });
        const editBtn = card.querySelector(".act-edit");
        if (editBtn) {
            editBtn.addEventListener("click", (e) => {
                e.stopPropagation();
                openVideoStudio(item);
            });
        }
        card.querySelector(".act-trash").addEventListener("click", async (e) => {
            e.stopPropagation();
            if (state.settings.privacy.confirm_delete) {
                if (!(await showConfirmDialog({
                    title: "移至最近删除",
                    message: `确定将「${mediaName(item)}」移至最近删除？`,
                    confirmText: "移至最近删除",
                    danger: true
                })))
                    return;
            }
            try {
                await api.post("/library/trash/remove", { root: api.root, media_ids: [item.id] });
                toast("已移至最近删除");
                await refreshSummary();
                await loadGallery();
            }
            catch (err) {
                toast("删除失败: " + err.message);
            }
        });
        return card;
    };
    if ((state.sort === "newest" || state.sort === "oldest") && state.settings.gallery.timeline_group) {
        const groups = [];
        const map = new Map();
        state.items.forEach((item) => {
            const label = formatTimelineDate(item);
            if (!map.has(label)) {
                const entry = { label, items: [] };
                map.set(label, entry);
                groups.push(entry);
            }
            map.get(label).items.push(item);
        });
        let runningIdx = 0;
        groups.forEach((g) => {
            const section = document.createElement("section");
            section.className = "timeline-section";
            section.innerHTML = `
        <div class="timeline-header">
          <h2 class="timeline-date">${escHtml(g.label)}</h2>
          <span class="timeline-count">${g.items.length} 项</span>
        </div>
      `;
            const grid = document.createElement("div");
            grid.className = "media-grid";
            g.items.forEach((item) => {
                grid.appendChild(buildMediaCard(item, runningIdx++));
            });
            section.appendChild(grid);
            targetArea.appendChild(section);
        });
    }
    else {
        const grid = document.createElement("div");
        grid.className = "media-grid";
        state.items.forEach((item, idx) => {
            grid.appendChild(buildMediaCard(item, idx));
        });
        targetArea.appendChild(grid);
    }
    area.innerHTML = "";
    area.style.setProperty("--card-min", state.cardMin + "px");
    area.appendChild(rootFrag);
    if (nextPage && state.items.length < galleryTotal) {
        const more = document.createElement("button");
        more.className = "btn";
        more.style.cssText = "display:flex;margin:20px auto";
        more.textContent = "加载更多 · " + state.items.length + " / " + galleryTotal;
        const load = nextPage;
        const host = targetArea instanceof HTMLElement ? targetArea : area;
        const epoch = galleryEpoch;
        const append = async () => {
            if (more.disabled || !more.isConnected || epoch !== galleryEpoch)
                return;
            const start = state.items.length;
            more.disabled = true;
            pageObserver?.unobserve(more);
            try {
                await load();
                if (!more.isConnected || epoch !== galleryEpoch || start === state.items.length)
                    return;
                const grouped = (state.sort === "newest" || state.sort === "oldest") && state.settings.gallery.timeline_group;
                const sections = new Map();
                host.querySelectorAll(".timeline-section").forEach(section => sections.set(section.querySelector(".timeline-date").textContent, section));
                for (let i = start; i < state.items.length; i++) {
                    const item = state.items[i];
                    const card = buildMediaCard(item, i);
                    if (!grouped) {
                        host.querySelector(".media-grid").appendChild(card);
                        continue;
                    }
                    const label = formatTimelineDate(item);
                    let section = sections.get(label);
                    if (!section) {
                        section = document.createElement("section");
                        section.className = "timeline-section";
                        section.innerHTML = '<div class="timeline-header"><h2 class="timeline-date"></h2><span class="timeline-count"></span></div><div class="media-grid"></div>';
                        section.querySelector(".timeline-date").textContent = label;
                        host.insertBefore(section, more);
                        sections.set(label, section);
                    }
                    const grid = section.querySelector(".media-grid");
                    grid.appendChild(card);
                    section.querySelector(".timeline-count").textContent = grid.childElementCount + " 项";
                }
                if (state.items.length >= galleryTotal)
                    more.remove();
                else {
                    more.textContent = "加载更多 · " + state.items.length + " / " + galleryTotal;
                    pageObserver?.observe(more);
                }
            }
            catch {
                if (epoch === galleryEpoch)
                    toast("加载失败，点击加载更多重试");
            }
            finally {
                more.disabled = false;
            }
        };
        more.onclick = append;
        host.appendChild(more);
        pageObserver?.disconnect();
        pageObserver = new IntersectionObserver(entries => {
            if (entries.some(entry => entry.isIntersecting))
                void append();
        }, { rootMargin: "0px 0px 400px 0px" });
        pageObserver.observe(more);
    }
}
// Apple Get-Info / Inspector Panel
function renderInspector(item, info, paletteColors) {
    const pane = $("lightboxInspector");
    if (!pane)
        return;
    const kind = mediaKind(item);
    const kindLabel = kind === "video" ? "视频" : kind === "document" ? "文档" : kind === "audio" ? "音频" : "照片";
    const ext = (info && info.ext) || fileExt(item);
    const name = (info && info.name) || mediaName(item);
    const w = (info && info.width) || item.width;
    const h = (info && info.height) || item.height;
    const dimStr = w && h ? `${w} × ${h}` : "—";
    const sizeBytes = (info && (info.size_bytes ?? info.size)) ?? (item.size_bytes ?? item.size);
    const sizeStr = formatSize(sizeBytes) || "—";
    const addedStr = (info && (info.created_at || info.added_at)) || formatShortDate(item) || "—";
    const modStr = (info && (info.modified_at || info.mtime)) || "—";
    const fullPath = (info && (info.path || info.full_path)) || mediaPath(item) || mediaRel(item);
    const exif = (info && info.exif) || item.exif || null;
    const tags = (info && Array.isArray(info.tags) && info.tags) || (Array.isArray(item.tags) ? item.tags : []);
    const colors = (info && (info.palette || info.colors)) || paletteColors || [];
    let exifHtml = "";
    if (exif && typeof exif === "object" && Object.keys(exif).length) {
        const entries = Object.entries(exif).filter(([, v]) => v != null && String(v).trim() !== "").slice(0, 8);
        if (entries.length) {
            exifHtml = `
        <div class="inspector-section">
          <div class="inspector-section-label">相机 EXIF</div>
          ${entries.map(([k, v]) => `<div class="inspector-kv"><span class="inspector-k">${escHtml(k)}</span><span class="inspector-v">${escHtml(v)}</span></div>`).join("")}
        </div>
      `;
        }
    }
    let paletteHtml = "";
    if (Array.isArray(colors) && colors.length) {
        const top5 = colors.slice(0, 5);
        paletteHtml = `
      <div class="inspector-section">
        <div class="inspector-section-label">色彩提取</div>
        <div class="inspector-palette">
          ${top5.map((hex, i) => {
            const nextHex = top5[(i + 1) % top5.length] || hex;
            return `<div class="inspector-swatch" data-hex="${escHtml(hex)}" title="点击复制 ${escHtml(hex)}" style="background:linear-gradient(135deg, ${escHtml(hex)}, ${escHtml(nextHex)});"></div>`;
        }).join("")}
        </div>
      </div>
    `;
    }
    const tagsHtml = tags.length
        ? `<div class="inspector-tags">${tags.map((t) => `<span class="chip"><span class="chip-dot" style="background:${escHtml(t.color || "var(--accent)")};"></span><span>${escHtml(t.name || t)}</span></span>`).join("")}</div>`
        : `<div style="font-size:12px;color:var(--muted);">暂无标签</div>`;
    pane.innerHTML = `
    <div class="inspector-title">
      <span>信息检查器</span>
      <span style="font-size:11px;font-weight:600;color:var(--accent-text);">${escHtml(ext)}</span>
    </div>
    <div class="inspector-section">
      <div class="inspector-section-label">基本属性</div>
      <div class="inspector-kv"><span class="inspector-k">名称</span><span class="inspector-v">${escHtml(name)}</span></div>
      <div class="inspector-kv"><span class="inspector-k">类型</span><span class="inspector-v">${escHtml(kindLabel)} · ${escHtml(ext)}</span></div>
      <div class="inspector-kv"><span class="inspector-k">尺寸</span><span class="inspector-v">${escHtml(dimStr)}</span></div>
      <div class="inspector-kv"><span class="inspector-k">大小</span><span class="inspector-v">${escHtml(sizeStr)}</span></div>
      <div class="inspector-kv"><span class="inspector-k">添加日期</span><span class="inspector-v">${escHtml(String(addedStr).slice(0, 19))}</span></div>
      <div class="inspector-kv"><span class="inspector-k">修改日期</span><span class="inspector-v">${escHtml(String(modStr).slice(0, 19))}</span></div>
    </div>
    ${exifHtml}
    ${paletteHtml}
    <div class="inspector-section">
      <div class="inspector-section-label">标签</div>
      ${tagsHtml}
    </div>
    <div class="inspector-section" style="margin-top:auto;padding-top:6px;">
      <button class="btn" id="inspectorOpenShellBtn" type="button" style="width:100%;">
        ${ICONS.externalLink(14)}<span>在系统中打开</span>
      </button>
    </div>
  `;
    pane.querySelectorAll(".inspector-swatch").forEach((sw) => {
        sw.onclick = () => {
            const hex = sw.dataset.hex;
            if (navigator.clipboard)
                navigator.clipboard.writeText(hex);
            toast("已复制色值 " + hex);
        };
    });
    const openBtn = $("inspectorOpenShellBtn");
    if (openBtn) {
        openBtn.onclick = () => {
            if (api.openInShell)
                api.openInShell(fullPath);
            else if (api.openPath)
                api.openPath(fullPath);
        };
    }
}
async function loadInspector(item, paletteColors) {
    const pane = $("lightboxInspector");
    if (!pane || !item)
        return;
    renderInspector(item, null, paletteColors);
    try {
        const info = await api.post("/library/inspect", {
            root: api.root,
            id: item.id,
            path: mediaRel(item)
        });
        if (state.lightboxItem && state.lightboxItem.id === item.id) {
            renderInspector(item, info && (info.item || info.meta || info), paletteColors);
        }
    }
    catch (_) {
    }
}
// Lightbox (Photo / Video / Document)
export async function openLightbox(item, opts) {
    const options = opts || {};
    const modal = $("lightboxModal");
    const stage = $("lightboxStage");
    const paletteEl = $("lightboxPalette");
    const videoEditBtn = $("lightboxVideoEditBtn");
    const inspectBtn = $("lightboxInspectBtn");
    const inspectPane = $("lightboxInspector");
    const kind = mediaKind(item);
    const rel = mediaRel(item);
    const fullPath = mediaPath(item);
    const name = mediaName(item);
    state.lightboxItem = item;
    state.inspectorOpen = Boolean(options.openInspector);
    if (inspectPane)
        inspectPane.classList.toggle("open", state.inspectorOpen);
    if (inspectBtn) {
        inspectBtn.classList.toggle("active-toggle", state.inspectorOpen);
        inspectBtn.onclick = () => {
            state.inspectorOpen = !state.inspectorOpen;
            inspectPane.classList.toggle("open", state.inspectorOpen);
            inspectBtn.classList.toggle("active-toggle", state.inspectorOpen);
            if (state.inspectorOpen)
                loadInspector(item, state._lastPalette || []);
        };
    }
    $("lightboxTitle").textContent = name;
    const metaParts = [formatSize(item.size_bytes != null ? item.size_bytes : item.size), formatShortDate(item)].filter(Boolean);
    if (item.width && item.height)
        metaParts.unshift(`${item.width} × ${item.height}`);
    $("lightboxMeta").textContent = metaParts.join(" · ");
    $("lightboxOpenExtBtn").onclick = () => {
        if (api.openInShell)
            api.openInShell(fullPath || rel);
        else if (api.openPath)
            api.openPath(fullPath || rel);
    };
    if (kind === "video") {
        videoEditBtn.style.display = "inline-flex";
        videoEditBtn.onclick = () => {
            stage.innerHTML = "";
            modal.classList.remove("open");
            openVideoStudio(item);
        };
    }
    else {
        videoEditBtn.style.display = "none";
        videoEditBtn.onclick = null;
    }
    paletteEl.innerHTML = "";
    state._lastPalette = [];
    modal.classList.add("open");
    if (state.inspectorOpen) {
        loadInspector(item, []);
    }
    if (kind === "video") {
        stage.innerHTML = `<video controls autoplay src="${escHtml(api.fileUrl(rel))}"></video>`;
    }
    else if (kind === "photo") {
        stage.innerHTML = `<img src="${escHtml(api.fileUrl(rel))}" alt="${escHtml(name)}" />`;
        try {
            const res = await api.post("/photo/palette", { path: fullPath || rel });
            const colors = res.palette || res.colors || [];
            state._lastPalette = colors;
            colors.slice(0, 5).forEach((hex, idx) => {
                const nextHex = colors[(idx + 1) % colors.length] || hex;
                const sw = document.createElement("div");
                sw.className = "swatch";
                sw.style.background = `linear-gradient(135deg, ${hex}, ${nextHex})`;
                sw.textContent = hex;
                sw.title = "点击复制 " + hex;
                sw.onclick = () => {
                    if (navigator.clipboard)
                        navigator.clipboard.writeText(hex);
                    toast("已复制色值 " + hex);
                };
                paletteEl.appendChild(sw);
            });
            if (state.inspectorOpen)
                loadInspector(item, colors);
        }
        catch (_) {
        }
    }
    else {
        stage.innerHTML = `<div class="empty-state"><p>正在加载文档预览...</p></div>`;
        try {
            const res = await api.post("/library/doc/preview", { root: api.root, path: rel });
            const text = res.content ?? res.text ?? res.preview ?? "";
            if (text) {
                stage.innerHTML = `<div class="doc-preview-wrap"><pre class="doc-preview-content">${escHtml(text)}</pre></div>`;
            }
            else {
                stage.innerHTML = `
          <div class="empty-state">
            <div class="empty-state-icon">${ICONS.fileText(24)}</div>
            <h3>${escHtml(name)}</h3>
            <p>此文档暂无纯文本预览内容，点击右上角「打开原文件」查看。</p>
          </div>
        `;
            }
        }
        catch (_) {
            stage.innerHTML = `
        <div class="empty-state">
          <div class="empty-state-icon">${ICONS.fileText(24)}</div>
          <h3>${escHtml(name)}</h3>
          <p>无法直接预览此文档格式，点击右上角「打开原文件」使用系统默认应用打开。</p>
        </div>
      `;
        }
    }
}
// Video Studio
async function openVideoStudio(item) {
    const modal = $("videoStudioModal");
    const body = $("videoStudioBody");
    const fullPath = mediaPath(item) || mediaRel(item);
    let duration = 10;
    try {
        const info = await api.post("/media/video/probe", { path: fullPath });
        if (info && info.duration)
            duration = Number(info.duration);
    }
    catch (_) {
    }
    body.innerHTML = `
    <div style="margin-bottom:12px;font-size:13px;color:var(--muted);">源文件: <strong style="color:var(--text);">${escHtml(mediaName(item))}</strong> (时长约 ${duration.toFixed(1)}s)</div>
    <div class="form-grid">
      <label class="field">开始时间 (秒)<input type="number" id="vsStart" value="0" min="0" step="0.5" /></label>
      <label class="field">结束时间 (秒)<input type="number" id="vsEnd" value="${duration.toFixed(1)}" min="0.5" step="0.5" /></label>
      <label class="field">倍速<input type="number" id="vsSpeed" value="1.0" min="0.25" max="4" step="0.25" /></label>
      <label class="field">分辨率
        <select id="vsRes">
          <option value="">保持原分辨率</option>
          <option value="1920x1080">1080p (1920x1080)</option>
          <option value="1280x720">720p (1280x720)</option>
        </select>
      </label>
      <label class="field">帧率 (FPS)<input type="number" id="vsFps" value="30" min="15" max="60" /></label>
      <label class="field">亮度 (-1 ~ 1)<input type="number" id="vsBright" value="0" min="-1" max="1" step="0.1" /></label>
      <label class="field">对比度 (0.5 ~ 2)<input type="number" id="vsContrast" value="1" min="0.5" max="2" step="0.1" /></label>
      <label class="field">静音原声
        <select id="vsMute"><option value="false">保留原声</option><option value="true">静音</option></select>
      </label>
    </div>
    <div style="display:flex;justify-content:flex-end;gap:10px;">
      <button class="btn btn-primary" id="vsExportBtn" type="button">导出 .mp4</button>
    </div>
  `;
    $("vsExportBtn").onclick = async () => {
        const outPath = await api.saveFile("MP4 Video (*.mp4)|*.mp4", "edited-" + mediaName(item).replace(/\.[^.]+$/, "") + ".mp4");
        if (!outPath)
            return;
        try {
            toast("正在导出视频...");
            await api.post("/media/video/edit", {
                clips: [{
                        path: fullPath,
                        start: parseFloat($("vsStart").value) || 0,
                        end: parseFloat($("vsEnd").value) || duration,
                        speed: parseFloat($("vsSpeed").value) || 1.0
                    }],
                output_path: outPath,
                resolution: $("vsRes").value || null,
                fps: parseInt($("vsFps").value, 10) || 30,
                brightness: parseFloat($("vsBright").value) || 0,
                contrast: parseFloat($("vsContrast").value) || 1,
                audio_path: null,
                mute_original: $("vsMute").value === "true"
            });
            toast("视频导出成功");
            modal.classList.remove("open");
        }
        catch (err) {
            toast("导出失败: " + err.message);
        }
    };
    modal.classList.add("open");
}
