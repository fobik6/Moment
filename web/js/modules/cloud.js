import { api, state, $, invalidateViewCache } from "./state.js";
import { ICONS, toast, escHtml, formatSize, formatShortDate, mediaName, refreshSummary } from "./ui.js";
function cloudSvg(paths, size = 16) {
    return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`;
}
const CLOUD_ICONS = {
    cloud: (s = 18) => cloudSvg('<path d="M17.5 19H7a4.5 4.5 0 0 1-.4-8.98A6 6 0 0 1 18.2 8.6 4 4 0 0 1 17.5 19z"/>', s),
    upload: (s = 14) => cloudSvg('<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/>', s),
    download: (s = 14) => cloudSvg('<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/>', s),
    transfer: (s = 14) => cloudSvg('<polyline points="17 1 21 5 17 9"/><path d="M3 11V9a4 4 0 0 1 4-4h14"/><polyline points="7 23 3 19 7 15"/><path d="M21 13v2a4 4 0 0 1-4 4H3"/>', s),
    arrowRight: (s = 16) => cloudSvg('<line x1="5" y1="12" x2="19" y2="12"/><polyline points="12 5 19 12 12 19"/>', s),
    link: (s = 14) => cloudSvg('<path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/>', s),
    unlink: (s = 14) => cloudSvg('<path d="M18.84 12.25l1.72-1.71a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M5.17 11.75l-1.71 1.71a5 5 0 0 0 7.07 7.07l1.71-1.71"/><line x1="2" y1="2" x2="22" y2="22"/>', s),
    refresh: (s = 14) => cloudSvg('<polyline points="23 4 23 10 17 10"/><polyline points="1 20 1 14 7 14"/><path d="M3.51 9a9 9 0 0 1 14.85-3.36L23 10M1 14l4.64 4.36A9 9 0 0 0 20.49 15"/>', s),
    globe: (s = 16) => cloudSvg('<circle cx="12" cy="12" r="9"/><line x1="3" y1="12" x2="21" y2="12"/><path d="M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>', s),
    bolt: (s = 16) => cloudSvg('<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>', s),
    server: (s = 16) => cloudSvg('<rect x="3" y="4" width="18" height="6" rx="2"/><rect x="3" y="14" width="18" height="6" rx="2"/><line x1="7" y1="7" x2="7.01" y2="7"/><line x1="7" y1="17" x2="7.01" y2="17"/>', s),
    disc: (s = 16) => cloudSvg('<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3"/>', s),
    box: (s = 16) => cloudSvg('<path d="M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z"/><polyline points="3.27 6.96 12 12.01 20.73 6.96"/><line x1="12" y1="22.08" x2="12" y2="12"/>', s),
    shieldCloud: (s = 16) => cloudSvg('<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>', s),
    key: (s = 14) => cloudSvg('<circle cx="7.5" cy="15.5" r="4.5"/><path d="M21 2l-9.6 9.6"/><path d="M15.5 7.5l3 3L22 7l-3-3"/>', s),
    external: (s = 14) => cloudSvg('<path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/>', s),
    pause: (s = 13) => cloudSvg('<rect x="6" y="4" width="4" height="16"/><rect x="14" y="4" width="4" height="16"/>', s),
    play: (s = 13) => cloudSvg('<polygon points="5 3 19 12 5 21 5 3"/>', s),
    chevron: (s = 14) => cloudSvg('<polyline points="6 9 12 15 18 9"/>', s),
    network: (s = 14) => cloudSvg('<rect x="2" y="3" width="20" height="14" rx="2"/><line x1="8" y1="21" x2="16" y2="21"/><line x1="12" y1="17" x2="12" y2="21"/>', s),
    hardDrive: (s = 14) => cloudSvg('<line x1="22" y1="12" x2="2" y2="12"/><path d="M5.45 5.11L2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/><line x1="6" y1="16" x2="6.01" y2="16"/><line x1="10" y1="16" x2="10.01" y2="16"/>', s)
};
const PRIMARY_PROVIDER_IDS = new Set(["baidu", "aliyun", "pan123", "webdav"]);
const DEFAULT_OAUTH_TEMPLATES = {
    baidu: {
        authorizeUrl: "https://openapi.baidu.com/oauth/2.0/authorize",
        tokenUrl: "https://openapi.baidu.com/oauth/2.0/token",
        scope: "basic,netdisk"
    },
    aliyun: {
        authorizeUrl: "https://openapi.alipan.com/oauth/authorize",
        tokenUrl: "https://openapi.alipan.com/oauth/access_token",
        scope: "user:base,file:all:read,file:all:write"
    },
    pan123: {
        authorizeUrl: "https://open-api.123pan.com/oauth/authorize",
        tokenUrl: "https://open-api.123pan.com/api/v1/access_token",
        scope: "all"
    }
};
const DEFAULT_PROVIDERS = [
    {
        id: "baidu",
        name: "百度网盘",
        color: "#06A7FF",
        icon: "cloud",
        desc: "支持浏览器授权、本地同步目录与 WebDAV 接入",
        guide: [
            "优先使用系统浏览器官方授权（若已配置客户端凭据）。",
            "也可在本地安装百度网盘客户端后，直接选择其本地同步目录。",
            "若使用自建 WebDAV 网关，可在高级设置填写地址与 Bearer Token。"
        ]
    },
    {
        id: "aliyun",
        name: "阿里云盘",
        color: "#6366F1",
        icon: "disc",
        desc: "高速云端相册与文档同步空间",
        guide: [
            "优先使用系统浏览器官方授权（若已配置客户端凭据）。",
            "或通过本地同步目录 / 自建 WebDAV 服务端点接入。"
        ]
    },
    {
        id: "pan123",
        name: "123 云盘",
        color: "#10B981",
        icon: "server",
        desc: "不限速分享与跨端文件同步",
        guide: [
            "123 云盘支持标准 WebDAV：在网页端「设置 → WebDAV」开启并获取应用密码。",
            "也可选择本地同步目录或填写 WebDAV 地址与 Bearer Token。"
        ]
    },
    {
        id: "webdav",
        name: "坚果云 / WebDAV",
        color: "#8B5CF6",
        icon: "link",
        desc: "标准 WebDAV 协议，支持坚果云及自定义服务地址",
        defaultWebdavUrl: "https://dav.jianguoyun.com/dav/",
        guide: [
            "登录坚果云网页端 → 右上角「账户信息」→「安全选项」。",
            "在「第三方应用管理」中添加应用名称（如“映集”），生成应用专用密码。",
            "服务器地址填写 https://dav.jianguoyun.com/dav/，用户名填注册邮箱，密码填应用专用密码。"
        ]
    },
    {
        id: "quark",
        name: "夸克网盘",
        color: "#2563EB",
        icon: "globe",
        desc: "实验性接入，支持本地同步目录或 WebDAV 网关",
        experimental: true
    },
    {
        id: "xunlei",
        name: "迅雷云盘",
        color: "#0EA5E9",
        icon: "bolt",
        desc: "实验性接入，支持本地同步目录或 WebDAV 网关",
        experimental: true
    },
    {
        id: "pan115",
        name: "115 网盘",
        color: "#F97316",
        icon: "box",
        desc: "实验性接入，支持本地同步目录或 WebDAV 网关",
        experimental: true
    },
    {
        id: "tianyi",
        name: "天翼云盘",
        color: "#E11D48",
        icon: "shieldCloud",
        desc: "实验性接入，支持本地同步目录或 WebDAV 网关",
        experimental: true
    }
];
const ui = {
    experimentalOpen: false,
    connectOpen: false,
    connectStep: 1,
    connectTab: "oauth",
    oauthConfigOpen: false,
    advancedOpen: false,
    advancedMethod: "webdav",
    step2Mode: "browser",
    step2SyncDir: "",
    networkPanelOpen: false,
    networkTestMsg: "",
    networkTestOk: null,
    uploadPickerOpen: false,
    uploadQuery: "",
    uploadLibraryItems: [],
    uploadSelectedIds: new Set(),
    transferSource: "baidu",
    transferTarget: "aliyun",
    transferMode: "copy",
    transferFiles: [],
    loadingFiles: false,
    busyAction: false,
    oauthState: { provider: "", status: "", error: "" },
    networkState: { mode: "system", url: "" },
    cacheState: { bytes: 0, limit: 0, free: 0 },
    pollTimer: null,
    oauthPollTimer: null
};
function stopTransferPolling() {
    if (ui.pollTimer) {
        clearInterval(ui.pollTimer);
        ui.pollTimer = null;
    }
}
function stopOAuthPolling() {
    if (ui.oauthPollTimer) {
        clearInterval(ui.oauthPollTimer);
        ui.oauthPollTimer = null;
    }
}
function hasActiveTransfers(list) {
    return (list || []).some((t) => {
        const st = String(t.status || "").toLowerCase();
        return st === "queued" || st === "running" || st === "pending" || st === "in_progress";
    });
}
function ensureTransferPolling() {
    if (state.view !== "cloud") {
        stopTransferPolling();
        return;
    }
    if (!hasActiveTransfers(state.cloudTransfers)) {
        stopTransferPolling();
        return;
    }
    if (ui.pollTimer)
        return;
    ui.pollTimer = window.setInterval(async () => {
        if (state.view !== "cloud") {
            stopTransferPolling();
            return;
        }
        try {
            const [trRes, provRes] = await Promise.all([
                api.cloudTransfersList(api.root),
                api.cloudProviders(api.root).catch(() => null)
            ]);
            const list = normalizeTransfers(trRes);
            const wasActive = hasActiveTransfers(state.cloudTransfers);
            state.cloudTransfers = list;
            if (provRes)
                applyProvidersPayload(provRes);
            const stillActive = hasActiveTransfers(list);
            if (!stillActive) {
                stopTransferPolling();
                if (wasActive) {
                    await refreshProvidersAndFiles(false);
                }
            }
            renderCloudView();
        }
        catch (_) {
            stopTransferPolling();
        }
    }, 1000);
}
function startOAuthPolling(providerId) {
    stopOAuthPolling();
    ui.oauthPollTimer = window.setInterval(async () => {
        if (state.view !== "cloud" || !ui.connectOpen) {
            stopOAuthPolling();
            return;
        }
        try {
            const provRes = await api.cloudProviders(api.root);
            applyProvidersPayload(provRes);
            const st = String(ui.oauthState.status || "").toLowerCase();
            if (ui.oauthState.provider === providerId && (st === "done" || st === "success" || st === "authorized" || st === "connected")) {
                stopOAuthPolling();
                ui.connectStep = 2;
                ui.step2Mode = "browser";
                toast("浏览器授权成功，请选择使用方式");
                await refreshProvidersAndFiles(false);
                renderCloudView();
                return;
            }
            if (ui.oauthState.provider === providerId && (st === "error" || st === "failed" || st === "cancelled")) {
                stopOAuthPolling();
                toast(ui.oauthState.error || "浏览器授权未完成");
                renderCloudView();
                return;
            }
            renderCloudView();
        }
        catch (_) {
            stopOAuthPolling();
        }
    }, 1500);
}
function applyProvidersPayload(res) {
    const rawList = Array.isArray(res) ? res : ((res && (res.providers || res.items || res.drives)) || []);
    const byId = new Map();
    rawList.forEach((p) => {
        const pid = String(p?.id || p?.provider_id || "");
        if (pid)
            byId.set(pid, p);
    });
    if (res && !Array.isArray(res)) {
        if (res.oauth) {
            ui.oauthState = {
                provider: String(res.oauth.provider || ""),
                status: String(res.oauth.status || ""),
                error: String(res.oauth.error || "")
            };
        }
        if (res.network) {
            const m = res.network.mode;
            ui.networkState = {
                mode: m === "manual" || m === "direct" ? m : "system",
                url: String(res.network.url || "")
            };
        }
        if (res.cache) {
            ui.cacheState = {
                bytes: Number(res.cache.bytes || 0) || 0,
                limit: Number(res.cache.limit || 0) || 0,
                free: Number(res.cache.free || 0) || 0
            };
        }
    }
    state.cloudProviders = DEFAULT_PROVIDERS.map((def) => {
        const remote = byId.get(def.id) || {};
        const authMode = String(remote.auth_mode || "");
        const mode = String(remote.mode || (authMode === "local_sync" ? "local" : (remote.connected ? "browser" : "")));
        const officialUrl = remote.officialUrl || remote.official_url || "";
        const consoleUrl = remote.consoleUrl || remote.console_url || "";
        return {
            id: def.id,
            name: remote.name || def.name,
            color: remote.color || def.color,
            icon: def.icon,
            desc: remote.description || remote.desc || def.desc,
            connected: Boolean(remote.connected),
            account: remote.account || remote.account_label || remote.user || "",
            nickname: remote.nickname || remote.account_label || remote.account || "",
            avatar: remote.avatar || "",
            mode,
            auth_mode: authMode,
            sync_dir: remote.sync_dir || remote.local_path || "",
            webdav_url: remote.webdav_url || def.defaultWebdavUrl || "",
            file_count: Number(remote.file_count ?? remote.count ?? 0) || 0,
            used_bytes: Number(remote.used_bytes ?? remote.size ?? 0) || 0,
            total_bytes: Number(remote.total_bytes ?? 0) || 0,
            oauth_available: Boolean(remote.oauth_available ?? remote.oauthConfigured ?? remote.oauth_configured),
            oauth_configured: Boolean(remote.oauthConfigured ?? remote.oauth_configured ?? remote.oauth_available),
            oauth_template: remote.oauthTemplate || remote.oauth_template,
            default_sync_dir: remote.defaultSyncDir || remote.default_sync_dir || "",
            officialUrl,
            official_url: officialUrl,
            consoleUrl,
            console_url: consoleUrl,
            last_sync: remote.last_sync || "",
            paused: Boolean(remote.paused),
            remote: remote.remote !== undefined ? Boolean(remote.remote) : (authMode === "webdav" || authMode === "token" || authMode === "oauth"),
            experimental: !PRIMARY_PROVIDER_IDS.has(def.id)
        };
    });
}
function normalizeFiles(res) {
    const raw = Array.isArray(res) ? res : ((res && (res.files || res.items)) || []);
    return raw.map((f) => {
        const name = f.name || f.filename || f.file_name || "未命名文件";
        const rel_path = f.rel_path || name;
        return {
            name,
            rel_path,
            size: Number(f.size ?? f.bytes ?? 0) || 0,
            mtime: f.mtime || f.modified_at || f.updated_at || "",
            ext: (f.ext || "").toUpperCase(),
            kind: f.kind || ""
        };
    });
}
function normalizeTransfers(res) {
    const raw = Array.isArray(res) ? res : ((res && (res.transfers || res.tasks || res.items)) || []);
    return raw.map((t) => ({
        id: t.id || t.task_id || "",
        source_provider: t.source_provider || t.source || "",
        target_provider: t.target_provider || t.target || "",
        mode: t.mode || "copy",
        files: Array.isArray(t.files) ? t.files : (Array.isArray(t.file_names) ? t.file_names : []),
        status: String(t.status || "queued").toLowerCase(),
        progress: Math.max(0, Math.min(100, Number(t.progress ?? t.percent ?? 0) || 0)),
        completed_files: Number(t.completed_files ?? 0) || 0,
        total_files: Number(t.total_files ?? (Array.isArray(t.files) ? t.files.length : 0)) || 0,
        error: t.error || t.message || "",
        created_at: t.created_at || "",
        phase: t.phase || "",
        speed: Number(t.speed ?? 0) || 0,
        eta: Number(t.eta ?? 0) || 0,
        bytes_total: Number(t.bytes_total ?? 0) || 0,
        bytes_done: Number(t.bytes_done ?? 0) || 0
    }));
}
function getProvider(id) {
    const found = (state.cloudProviders || []).find((p) => p.id === id);
    if (found)
        return found;
    const def = DEFAULT_PROVIDERS.find((d) => d.id === id) || DEFAULT_PROVIDERS[0];
    return {
        id: def.id,
        name: def.name,
        color: def.color,
        icon: def.icon,
        desc: def.desc,
        connected: false,
        account: "",
        nickname: "",
        avatar: "",
        mode: "",
        auth_mode: "",
        sync_dir: "",
        webdav_url: def.defaultWebdavUrl || "",
        file_count: 0,
        used_bytes: 0,
        total_bytes: 0,
        oauth_available: false,
        oauth_configured: false,
        default_sync_dir: "",
        last_sync: "",
        paused: false,
        remote: false,
        experimental: Boolean(def.experimental)
    };
}
function getProviderMeta(id) {
    return DEFAULT_PROVIDERS.find((d) => d.id === id) || DEFAULT_PROVIDERS[0];
}
function providerIconSvg(provider, size = 18) {
    const fn = CLOUD_ICONS[provider.icon] || CLOUD_ICONS.cloud;
    return fn(size);
}
function fileIconSvg(name) {
    const idx = String(name || "").lastIndexOf(".");
    const ext = idx > 0 ? name.slice(idx + 1).toLowerCase() : "";
    if (["jpg", "jpeg", "png", "webp", "gif", "bmp", "heic", "avif"].includes(ext))
        return ICONS.image(16);
    if (["mp4", "mov", "mkv", "avi", "webm"].includes(ext))
        return ICONS.video(16);
    if (["mp3", "wav", "flac", "aac", "ogg", "m4a"].includes(ext))
        return ICONS.music(16);
    if (["xls", "xlsx", "csv"].includes(ext))
        return ICONS.fileSheet(16);
    if (["ppt", "pptx"].includes(ext))
        return ICONS.fileSlide(16);
    if (["zip", "rar", "7z", "tar", "gz"].includes(ext))
        return ICONS.fileArchive(16);
    if (["js", "ts", "py", "json", "html", "css", "md", "txt"].includes(ext))
        return ICONS.fileCode(16);
    return ICONS.fileText(16);
}
function statusMeta(status) {
    const st = String(status || "").toLowerCase();
    if (st === "done" || st === "completed" || st === "success")
        return { label: "已完成", cls: "done" };
    if (st === "failed" || st === "error")
        return { label: "失败", cls: "failed" };
    if (st === "paused")
        return { label: "已暂停", cls: "paused" };
    if (st === "running" || st === "in_progress")
        return { label: "传输中", cls: "running" };
    return { label: "排队中", cls: "queued" };
}
function modeLabel(mode) {
    if (mode === "browser")
        return "仅浏览";
    if (mode === "sync")
        return "同步专用目录";
    if (mode === "local" || mode === "local_sync")
        return "本地同步目录";
    return "已连接";
}
function formatSpeed(bytesPerSec) {
    if (!bytesPerSec || bytesPerSec <= 0)
        return "";
    return `${formatSize(bytesPerSec)}/s`;
}
function formatEta(seconds) {
    if (!seconds || seconds <= 0 || !Number.isFinite(seconds))
        return "";
    const s = Math.round(seconds);
    if (s < 60)
        return `剩余 ${s} 秒`;
    const m = Math.floor(s / 60);
    const rem = s % 60;
    if (m < 60)
        return `剩余 ${m} 分 ${rem} 秒`;
    const h = Math.floor(m / 60);
    return `剩余 ${h} 小时 ${m % 60} 分`;
}
function formatLastSync(iso) {
    if (!iso)
        return "尚未同步";
    const d = new Date(iso);
    if (Number.isNaN(d.getTime()))
        return iso;
    return d.toLocaleString("zh-CN", { month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit" });
}
async function refreshProvidersAndFiles(showSpinner = true) {
    const provRes = await api.cloudProviders(api.root);
    applyProvidersPayload(provRes);
    if (!state.cloudProviders.some((p) => p.id === state.cloudSelectedProvider)) {
        state.cloudSelectedProvider = state.cloudProviders[0]?.id || "baidu";
    }
    const active = getProvider(state.cloudSelectedProvider);
    if (active.connected) {
        if (showSpinner) {
            ui.loadingFiles = true;
            renderCloudView();
        }
        try {
            const filesRes = await api.cloudFiles(api.root, active.id);
            state.cloudFiles = normalizeFiles(filesRes);
        }
        catch (_) {
            state.cloudFiles = [];
        }
        finally {
            ui.loadingFiles = false;
        }
    }
    else {
        state.cloudFiles = [];
    }
    const validPaths = new Set(state.cloudFiles.map((f) => f.rel_path));
    state.cloudSelectedFiles = (state.cloudSelectedFiles || []).filter((p) => validPaths.has(p));
}
export async function loadCloudView(seq) {
    stopTransferPolling();
    stopOAuthPolling();
    const area = $("contentArea");
    area.innerHTML = `<div class="cloud-loading">正在加载云空间…</div>`;
    try {
        const [provRes, trRes] = await Promise.all([
            api.cloudProviders(api.root).catch(() => []),
            api.cloudTransfersList(api.root).catch(() => [])
        ]);
        if (seq !== undefined && seq !== state.viewSwitchSeq)
            return;
        applyProvidersPayload(provRes);
        state.cloudTransfers = normalizeTransfers(trRes);
        if (!state.cloudProviders.some((p) => p.id === state.cloudSelectedProvider)) {
            const firstConn = state.cloudProviders.find((p) => p.connected);
            state.cloudSelectedProvider = (firstConn || state.cloudProviders[0])?.id || "baidu";
        }
        const active = getProvider(state.cloudSelectedProvider);
        if (active.experimental)
            ui.experimentalOpen = true;
        if (active.connected) {
            try {
                const filesRes = await api.cloudFiles(api.root, active.id);
                state.cloudFiles = normalizeFiles(filesRes);
            }
            catch (_) {
                state.cloudFiles = [];
            }
        }
        else {
            state.cloudFiles = [];
        }
        state.cloudSelectedFiles = [];
        if (seq !== undefined && seq !== state.viewSwitchSeq)
            return;
        renderCloudView();
        ensureTransferPolling();
    }
    catch (err) {
        if (seq !== undefined && seq !== state.viewSwitchSeq)
            return;
        applyProvidersPayload([]);
        state.cloudFiles = [];
        state.cloudTransfers = [];
        renderCloudView();
        toast("加载云空间状态失败: " + err.message);
    }
}
function updateToolbarHeader() {
    const connectedCount = (state.cloudProviders || []).filter((p) => p.connected).length;
    $("viewCount").textContent = `已连接 ${connectedCount} 个`;
}
function openTransferComposer(sourceId, relPaths) {
    const connected = (state.cloudProviders || []).filter((p) => p.connected);
    ui.transferSource = sourceId || state.cloudSelectedProvider;
    const other = connected.find((p) => p.id !== ui.transferSource) || state.cloudProviders.find((p) => p.id !== ui.transferSource);
    if (!ui.transferTarget || ui.transferTarget === ui.transferSource) {
        ui.transferTarget = other ? other.id : "aliyun";
    }
    if (Array.isArray(relPaths) && relPaths.length) {
        ui.transferFiles = Array.from(new Set(relPaths));
    }
    else if (state.cloudSelectedFiles.length) {
        ui.transferFiles = Array.from(new Set(state.cloudSelectedFiles));
    }
    else {
        ui.transferFiles = state.cloudFiles.slice(0, 3).map((f) => f.rel_path);
    }
    const src = getProvider(ui.transferSource);
    const dst = getProvider(ui.transferTarget);
    if (src.remote || dst.remote) {
        ui.transferMode = "copy";
    }
    ui.connectOpen = false;
    ui.uploadPickerOpen = false;
    renderCloudView();
    const panel = document.getElementById("cloudTransferPanel");
    if (panel)
        panel.scrollIntoView({ behavior: "smooth", block: "nearest" });
}
function renderDriveItemHtml(p, isActive) {
    const subText = p.connected
        ? `${p.paused ? "已暂停 · " : ""}${p.file_count} 个文件${p.used_bytes > 0 ? " · " + formatSize(p.used_bytes) : ""}`
        : "未连接";
    return `
    <button class="cloud-drive-item ${isActive ? "active" : ""}" data-provider="${escHtml(p.id)}" type="button" style="--cat-color:${escHtml(p.color)};">
      <span class="cloud-drive-badge">${providerIconSvg(p, 17)}</span>
      <span class="cloud-drive-info">
        <span class="cloud-drive-name-row">
          <span class="cloud-drive-name">${escHtml(p.name)}</span>
          ${p.experimental ? `<span class="cloud-exp-tag">实验性</span>` : ""}
        </span>
        <span class="cloud-drive-meta">
          <span class="cloud-status-dot ${p.connected ? (p.paused ? "is-paused" : "is-online") : ""}"></span>
          <span>${escHtml(subText)}</span>
        </span>
      </span>
    </button>
  `;
}
function renderSidebarHtml(activeProvider, activeTransferCount) {
    const all = state.cloudProviders || [];
    const primary = all.filter((p) => !p.experimental);
    const experimental = all.filter((p) => p.experimental);
    const connectedCount = all.filter((p) => p.connected).length;
    return `
    <aside class="cloud-sidebar" aria-label="云空间列表">
      <div class="cloud-sidebar-head">
        <span class="cloud-sidebar-title">云空间</span>
        <span class="cloud-sidebar-pill">已连接 ${connectedCount} 个</span>
      </div>
      <div class="cloud-drive-list">
        ${primary.map((p) => renderDriveItemHtml(p, p.id === activeProvider.id)).join("")}
      </div>
      ${experimental.length ? `
        <div class="cloud-exp-group">
          <button class="cloud-exp-toggle ${ui.experimentalOpen ? "is-open" : ""}" id="cloudExpToggleBtn" type="button" aria-expanded="${ui.experimentalOpen}">
            <span>更多网盘（实验性）</span>
            <span class="cloud-exp-chevron">${CLOUD_ICONS.chevron(13)}</span>
          </button>
          ${ui.experimentalOpen ? `
            <div class="cloud-drive-list cloud-exp-list">
              ${experimental.map((p) => renderDriveItemHtml(p, p.id === activeProvider.id)).join("")}
            </div>
          ` : ""}
        </div>
      ` : ""}
      <button class="cloud-transfer-shortcut ${activeTransferCount > 0 ? "has-active" : ""}" id="cloudTransferShortcutBtn" type="button">
        <span class="cloud-shortcut-icon">${CLOUD_ICONS.transfer(16)}</span>
        <span class="cloud-shortcut-body">
          <span class="cloud-shortcut-title">跨网盘传输</span>
          <span class="cloud-shortcut-sub">${activeTransferCount > 0 ? `${activeTransferCount} 个任务进行中` : `共 ${(state.cloudTransfers || []).length} 条记录`}</span>
        </span>
        <span class="cloud-shortcut-badge">${activeTransferCount}</span>
      </button>
      <button class="cloud-proxy-shortcut ${ui.networkPanelOpen ? "active" : ""}" id="cloudNetworkToggleBtn" type="button">
        <span class="cloud-shortcut-icon">${CLOUD_ICONS.network(15)}</span>
        <span class="cloud-shortcut-body">
          <span class="cloud-shortcut-title">网络与代理</span>
          <span class="cloud-shortcut-sub">${ui.networkState.mode === "manual" ? "手动代理" : (ui.networkState.mode === "direct" ? "直连" : "跟随系统")}</span>
        </span>
      </button>
    </aside>
  `;
}
function renderNetworkPanelHtml(active) {
    if (!ui.networkPanelOpen)
        return "";
    const mode = ui.networkState.mode || "system";
    return `
    <section class="cloud-card cloud-network-card">
      <div class="cloud-section-head">
        <div>
          <h3 class="cloud-section-title">网络与代理设置</h3>
          <p class="cloud-section-sub">配置云盘远程连接与跨盘中转所使用的代理策略</p>
        </div>
        <button class="btn btn-icon" id="cloudNetworkCloseBtn" type="button" aria-label="关闭">${ICONS.x(14)}</button>
      </div>
      <div class="segmented-control cloud-mode-seg" role="tablist">
        <button class="segment-btn ${mode === "system" ? "active" : ""}" data-net-mode="system" type="button">跟随系统</button>
        <button class="segment-btn ${mode === "manual" ? "active" : ""}" data-net-mode="manual" type="button">手动代理</button>
        <button class="segment-btn ${mode === "direct" ? "active" : ""}" data-net-mode="direct" type="button">直连</button>
      </div>
      ${mode === "manual" ? `
        <label class="cloud-field">
          <span>代理服务器地址（仅支持 HTTP / HTTPS）</span>
          <input type="text" id="cloudProxyUrlInput" class="cloud-input" placeholder="例如：http://127.0.0.1:7890" value="${escHtml(ui.networkState.url)}" />
        </label>
      ` : ""}
      ${ui.networkTestMsg ? `
        <div class="cloud-notice ${ui.networkTestOk ? "is-ok" : "is-warn"}">${escHtml(ui.networkTestMsg)}</div>
      ` : ""}
      <div class="cloud-form-actions">
        <button class="btn" id="cloudNetworkTestBtn" type="button" ${ui.busyAction ? "disabled" : ""}>测试连通性 (${escHtml(active.name)})</button>
        <button class="btn btn-primary" id="cloudNetworkSaveBtn" type="button" ${ui.busyAction ? "disabled" : ""}>保存网络设置</button>
      </div>
    </section>
  `;
}
function renderConnectFormHtml(provider) {
    if (!ui.connectOpen)
        return "";
    const meta = getProviderMeta(provider.id);
    const oauthActive = ui.oauthState.provider === provider.id;
    const oauthStatus = oauthActive ? String(ui.oauthState.status || "").toLowerCase() : "";
    if (ui.connectStep === 2) {
        return `
      <section class="cloud-card cloud-connect-card">
        <div class="cloud-section-head">
          <div>
            <div class="cloud-step-badge">第 2 步 / 共 2 步 · 选择使用方式</div>
            <h3 class="cloud-section-title">${escHtml(provider.name)} 已接入，选择工作模式</h3>
            <p class="cloud-section-sub">随时可在连接页切换模式；后台同步仅在映集应用运行时每 5 分钟执行一次</p>
          </div>
          <button class="btn btn-icon" id="cloudConnectCloseBtn" type="button" aria-label="关闭">${ICONS.x(14)}</button>
        </div>
        <div class="cloud-mode-cards">
          <button type="button" class="cloud-mode-card ${ui.step2Mode === "browser" ? "active" : ""}" data-step2-mode="browser">
            <div class="cloud-mode-card-title">仅浏览（默认推荐）</div>
            <div class="cloud-mode-card-desc">直接查看云端文件列表，按需下载或跨盘复制，不占用本地同步空间。</div>
          </button>
          <button type="button" class="cloud-mode-card ${ui.step2Mode === "sync" ? "active" : ""}" data-step2-mode="sync">
            <div class="cloud-mode-card-title">同步专用目录</div>
            <div class="cloud-mode-card-desc">应用运行时每 5 分钟从远程根目录增量下载新增文件，不覆盖同名文件。</div>
          </button>
        </div>
        ${ui.step2Mode === "sync" ? `
          <label class="cloud-field" style="margin-top:12px;">
            <span>专用同步目录（留空默认使用应用专用目录）</span>
            <div class="cloud-input-row">
              <input type="text" id="cloudStep2SyncDir" class="cloud-input" placeholder="留空则默认使用应用专用同步目录，也可自定义目录" value="${escHtml(ui.step2SyncDir || provider.sync_dir || "")}" />
              <button class="btn" id="cloudPickStep2DirBtn" type="button">${ICONS.folderOpen(14)}<span>选择目录</span></button>
            </div>
          </label>
        ` : ""}
        <div class="cloud-form-actions">
          <button class="btn" id="cloudConnectCloseBtn2" type="button">稍后设置</button>
          <button class="btn btn-primary" id="cloudStep2SaveBtn" type="button" ${ui.busyAction ? "disabled" : ""}>完成并进入云空间</button>
        </div>
      </section>
    `;
    }
    const isWebdavPrimary = provider.id === "webdav";
    const oauthConfigured = Boolean(provider.oauth_configured ?? provider.oauth_available);
    const tpl = provider.oauth_template || provider.oauthTemplate || {};
    const defTpl = DEFAULT_OAUTH_TEMPLATES[provider.id] || { authorizeUrl: "", tokenUrl: "", scope: "" };
    const oauthAuthorizeUrl = tpl.authorizeUrl || tpl.authorize_url || defTpl.authorizeUrl || "";
    const oauthTokenUrl = tpl.tokenUrl || tpl.token_url || defTpl.tokenUrl || "";
    const oauthScope = tpl.scope || defTpl.scope || "";
    const oauthDavUrl = tpl.davUrl || tpl.dav_url || defTpl.davUrl || provider.webdav_url || "";
    const oauthClientId = tpl.clientId || tpl.client_id || "";
    const consoleUrl = provider.consoleUrl || provider.console_url || "";
    const defaultSyncDir = provider.default_sync_dir || provider.defaultSyncDir || (api.root ? `${api.root.replace(/[\\/]+$/, "")}\\cloud_sync\\${provider.id}` : "");
    const webdavFormHtml = `
    <div class="segmented-control cloud-mode-seg" role="tablist">
      <button class="segment-btn ${ui.advancedMethod === "webdav" ? "active" : ""}" data-adv-method="webdav" type="button">WebDAV 账号密码</button>
      <button class="segment-btn ${ui.advancedMethod === "token" ? "active" : ""}" data-adv-method="token" type="button">WebDAV Bearer Token</button>
    </div>

    ${meta.guide?.length ? `
      <ol class="cloud-guide-steps">
        ${meta.guide.map((step) => `<li>${escHtml(step)}</li>`).join("")}
      </ol>
    ` : ""}

    <div class="cloud-form-grid">
      <label class="cloud-field">
        <span>账号备注（可选）</span>
        <input type="text" id="cloudAdvAccountInput" class="cloud-input" placeholder="例如：坚果云工作空间" value="${escHtml(provider.nickname || provider.account || "")}" />
      </label>
      <label class="cloud-field">
        <span>WebDAV 服务地址${ui.advancedMethod === "token" ? "（若未预设服务端点则必填）" : "（必填）"}</span>
        <input type="text" id="cloudWebdavUrlInput" class="cloud-input" placeholder="${escHtml(meta.defaultWebdavUrl || "https://example.com/dav/")}" value="${escHtml(provider.webdav_url || meta.defaultWebdavUrl || "")}" />
      </label>
      ${ui.advancedMethod === "webdav" ? `
        <div class="cloud-form-row-2">
          <label class="cloud-field">
            <span>用户名</span>
            <input type="text" id="cloudWebdavUserInput" class="cloud-input" placeholder="邮箱或用户名" />
          </label>
          <label class="cloud-field">
            <span>应用专用密码</span>
            <input type="password" id="cloudWebdavPassInput" class="cloud-input" placeholder="WebDAV 应用密码" />
          </label>
        </div>
      ` : `
        <label class="cloud-field">
          <span>WebDAV Bearer Token</span>
          <input type="password" id="cloudTokenInput" class="cloud-input" placeholder="粘贴 WebDAV Bearer 令牌（需配合上方服务地址使用）" />
        </label>
      `}
    </div>
    <div class="cloud-form-actions">
      <button class="btn" id="cloudConnectCancelBtn" type="button">取消</button>
      <button class="btn btn-primary" id="cloudAdvConnectBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
        ${CLOUD_ICONS.key(14)}<span>${ui.busyAction ? "连接中…" : "连接并进入下一步"}</span>
      </button>
    </div>
  `;
    return `
    <section class="cloud-card cloud-connect-card">
      <div class="cloud-section-head">
        <div>
          <div class="cloud-step-badge">第 1 步 / 共 2 步 · 账号接入</div>
          <h3 class="cloud-section-title">连接 ${escHtml(provider.name)}</h3>
          <p class="cloud-section-sub">${isWebdavPrimary ? "填写 WebDAV 服务地址与应用密码即可接入；不收集浏览器 Cookie" : "支持系统浏览器官方授权、本地同步目录或 WebDAV 接入；不收集浏览器 Cookie"}</p>
        </div>
        <div style="display:flex;align-items:center;gap:8px;flex-shrink:0;">
          <button class="btn" id="cloudOpenOfficialBtn" type="button">
            ${CLOUD_ICONS.external(14)}<span>打开官网</span>
          </button>
          <button class="btn btn-icon" id="cloudConnectCloseBtn" type="button" aria-label="关闭">${ICONS.x(14)}</button>
        </div>
      </div>

      ${isWebdavPrimary ? `
        <div class="cloud-oauth-box">
          ${webdavFormHtml}
        </div>
      ` : (oauthConfigured ? `
        <div class="cloud-oauth-box">
          <div class="cloud-oauth-head">
            <div>
              <div class="cloud-oauth-title">系统浏览器授权（主入口）</div>
              <div class="cloud-oauth-sub">点击后将在系统默认浏览器中打开官方授权页，授权完成后自动返回映集。</div>
            </div>
            <button class="btn btn-primary" id="cloudOAuthBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
              ${CLOUD_ICONS.external(14)}<span>${oauthStatus === "pending" || oauthStatus === "waiting" ? "等待浏览器授权…" : "打开系统浏览器授权连接"}</span>
            </button>
          </div>
          ${oauthActive && (oauthStatus === "pending" || oauthStatus === "waiting") ? `
            <div class="cloud-notice is-info">正在轮询授权状态，请在系统浏览器中完成登录并同意授权…</div>
          ` : ""}
          ${oauthActive && ui.oauthState.error ? `
            <div class="cloud-notice is-warn">授权失败：${escHtml(ui.oauthState.error)}</div>
          ` : ""}
        </div>
      ` : `
        <div class="cloud-oauth-box">
          <details class="cloud-oauth-config-details" id="cloudOAuthConfigDetails" ${ui.oauthConfigOpen ? "open" : ""}>
            <summary class="cloud-oauth-config-summary">
              <div>
                <div class="cloud-oauth-title">配置官方 OAuth 应用凭据</div>
                <div class="cloud-oauth-sub">填写开放平台 Client ID 后即可启用系统浏览器官方授权，已为您预填官方端点</div>
              </div>
              <span class="cloud-exp-chevron">${CLOUD_ICONS.chevron(14)}</span>
            </summary>
            <div class="cloud-oauth-config-body">
              <div class="cloud-form-grid">
                <div class="cloud-form-row-2">
                  <label class="cloud-field">
                    <span>Client ID（必填）</span>
                    <input type="text" id="cloudOAuthClientId" class="cloud-input" placeholder="开放平台应用 Client ID / App Key" value="${escHtml(oauthClientId)}" />
                  </label>
                  <label class="cloud-field">
                    <span>Client Secret（可选）</span>
                    <input type="password" id="cloudOAuthClientSecret" class="cloud-input" placeholder="若开放平台要求密钥则填写" />
                  </label>
                </div>
                <div class="cloud-form-row-2">
                  <label class="cloud-field">
                    <span>Authorize URL</span>
                    <input type="text" id="cloudOAuthAuthorizeUrl" class="cloud-input" placeholder="https://..." value="${escHtml(oauthAuthorizeUrl)}" />
                  </label>
                  <label class="cloud-field">
                    <span>Token URL</span>
                    <input type="text" id="cloudOAuthTokenUrl" class="cloud-input" placeholder="https://..." value="${escHtml(oauthTokenUrl)}" />
                  </label>
                </div>
                <div class="cloud-form-row-2">
                  <label class="cloud-field">
                    <span>Scope（权限范围）</span>
                    <input type="text" id="cloudOAuthScope" class="cloud-input" placeholder="例如：basic,netdisk" value="${escHtml(oauthScope)}" />
                  </label>
                  <label class="cloud-field">
                    <span>DAV / API 端点（可选）</span>
                    <input type="text" id="cloudOAuthDavUrl" class="cloud-input" placeholder="可选，留空使用默认端点" value="${escHtml(oauthDavUrl)}" />
                  </label>
                </div>
              </div>
              <div class="cloud-form-actions">
                ${consoleUrl ? `
                  <button class="btn" id="cloudOpenConsoleBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
                    ${CLOUD_ICONS.external(14)}<span>前往开放平台</span>
                  </button>
                ` : ""}
                <button class="btn btn-primary" id="cloudOAuthConfigSaveBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
                  ${CLOUD_ICONS.key(14)}<span>${ui.busyAction ? "保存中…" : "保存并启用浏览器授权"}</span>
                </button>
              </div>
            </div>
          </details>
        </div>
      `)}

      <div class="cloud-local-entry">
        <div class="cloud-local-head">
          <span class="cloud-local-title">本地同步文件夹</span>
          <span class="cloud-local-sub">已有网盘桌面客户端时，直接选择其本地同步目录（仅读写本地目录）</span>
        </div>
        <div class="cloud-form-grid">
          <div class="cloud-form-row-2">
            <label class="cloud-field">
              <span>账号备注（可选）</span>
              <input type="text" id="cloudLocalAccountInput" class="cloud-input" placeholder="例如：个人主账号" value="${escHtml(provider.nickname || provider.account || "")}" />
            </label>
            <label class="cloud-field">
              <span>本地同步目录（必填）</span>
              <div class="cloud-input-row">
                <input type="text" id="cloudSyncDirInput" class="cloud-input" placeholder="请选择已存在的本地同步目录" value="${escHtml(provider.sync_dir || "")}" />
                <button class="btn" id="cloudPickDirBtn" type="button">${ICONS.folderOpen(14)}<span>选择目录</span></button>
                ${defaultSyncDir ? `<button class="btn cloud-default-dir-btn" id="cloudUseDefaultDirBtn" type="button" data-default-dir="${escHtml(defaultSyncDir)}" title="${escHtml(defaultSyncDir)}">使用默认专用目录</button>` : ""}
              </div>
            </label>
          </div>
          <div class="cloud-form-actions" style="margin-top:4px;">
            <button class="btn ${!isWebdavPrimary && !provider.oauth_available ? "btn-primary" : ""}" id="cloudLocalConnectBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
              ${CLOUD_ICONS.link(14)}<span>连接本地同步目录</span>
            </button>
          </div>
        </div>
      </div>

      ${!isWebdavPrimary ? `
        <details class="cloud-advanced-details" id="cloudAdvancedDetails" ${ui.advancedOpen ? "open" : ""}>
          <summary class="cloud-advanced-summary">
            <span>高级接入方式（WebDAV / Bearer Token / 自定义地址）</span>
            <span class="cloud-advanced-hint">不含 Cookie</span>
          </summary>
          <div class="cloud-advanced-body">
            ${webdavFormHtml}
          </div>
        </details>
      ` : ""}
    </section>
  `;
}
function renderConnectedSummaryHtml(provider) {
    if (!provider.connected)
        return "";
    const hasQuota = provider.total_bytes > 0;
    const quotaPct = hasQuota ? Math.min(100, Math.round((provider.used_bytes / provider.total_bytes) * 100)) : 0;
    const cachePct = ui.cacheState.limit > 0 ? Math.min(100, Math.round((ui.cacheState.bytes / ui.cacheState.limit) * 100)) : 0;
    return `
    <section class="cloud-card cloud-status-strip">
      <div class="cloud-stat-cell">
        <div class="cloud-stat-label">${provider.remote ? "云端容量" : "本地目录占用"}</div>
        <div class="cloud-stat-value">
          ${hasQuota ? `${escHtml(formatSize(provider.used_bytes))} / ${escHtml(formatSize(provider.total_bytes))}` : `${escHtml(formatSize(provider.used_bytes))} · ${provider.file_count} 个文件`}
        </div>
        ${hasQuota ? `
          <div class="cloud-mini-bar"><div class="cloud-mini-fill" style="width:${quotaPct}%;"></div></div>
        ` : ""}
      </div>
      <div class="cloud-stat-cell">
        <div class="cloud-stat-label">工作模式与后台状态</div>
        <div class="cloud-stat-value">
          <span>${escHtml(modeLabel(provider.mode))}</span>
          ${provider.remote
        ? `<span class="cloud-inline-badge ${provider.paused ? "is-paused" : "is-active"}">${provider.paused ? "已暂停" : "应用运行时每 5 分钟同步"}</span>`
        : `<span class="cloud-inline-badge is-paused">本地目录（非云端直连）</span>`}
        </div>
        <div class="cloud-stat-sub">${provider.remote ? `上次同步：${escHtml(formatLastSync(provider.last_sync))}` : `目录：${escHtml(provider.sync_dir || "-")}`}</div>
      </div>
      <div class="cloud-stat-cell">
        <div class="cloud-stat-label">本地缓存与中转空间</div>
        <div class="cloud-stat-value">
          ${escHtml(formatSize(ui.cacheState.bytes))}${ui.cacheState.limit > 0 ? ` / ${escHtml(formatSize(ui.cacheState.limit))}` : ""}
          ${ui.cacheState.free > 0 ? `<span class="cloud-stat-free">（可用 ${escHtml(formatSize(ui.cacheState.free))}）</span>` : ""}
        </div>
        ${ui.cacheState.limit > 0 ? `<div class="cloud-mini-bar"><div class="cloud-mini-fill" style="width:${cachePct}%;"></div></div>` : ""}
      </div>
      <div class="cloud-stat-actions">
        ${provider.remote ? `
          <button class="btn" id="cloudToggleModeBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
            切换为${provider.mode === "sync" ? "仅浏览" : "同步目录"}
          </button>
          <button class="btn" id="cloudSyncNowBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
            ${CLOUD_ICONS.refresh(13)}<span>立即同步</span>
          </button>
          <button class="btn" id="cloudTogglePauseBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
            ${provider.paused ? CLOUD_ICONS.play(13) : CLOUD_ICONS.pause(13)}<span>${provider.paused ? "继续同步" : "暂停同步"}</span>
          </button>
        ` : ""}
        <button class="btn" id="cloudClearCacheBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
          ${ICONS.trash(13)}<span>清理缓存</span>
        </button>
      </div>
    </section>
  `;
}
function renderUploadPickerHtml(provider) {
    if (!ui.uploadPickerOpen || !provider.connected)
        return "";
    const q = ui.uploadQuery.trim().toLowerCase();
    const filtered = (ui.uploadLibraryItems || []).filter((item) => {
        if (!q)
            return true;
        return mediaName(item).toLowerCase().includes(q);
    }).slice(0, 60);
    return `
    <section class="cloud-card cloud-upload-card">
      <div class="cloud-section-head">
        <div>
          <h3 class="cloud-section-title">从本地库上传到 ${escHtml(provider.name)}</h3>
          <p class="cloud-section-sub">勾选映集媒体库中的文件，一键上传至当前云空间</p>
        </div>
        <button class="btn btn-icon" id="cloudUploadCloseBtn" type="button" aria-label="关闭">${ICONS.x(14)}</button>
      </div>
      <div class="cloud-upload-toolbar">
        <input type="text" id="cloudUploadSearch" class="cloud-input" placeholder="搜索本地媒体库文件名…" value="${escHtml(ui.uploadQuery)}" />
        <button class="btn btn-primary" id="cloudUploadConfirmBtn" type="button" ${ui.uploadSelectedIds.size === 0 || ui.busyAction ? "disabled" : ""}>
          ${CLOUD_ICONS.upload(14)}<span>上传选中 (${ui.uploadSelectedIds.size})</span>
        </button>
      </div>
      <div class="cloud-upload-list">
        ${filtered.length ? filtered.map((item) => {
        const id = String(item.id || item.media_id || "");
        const name = mediaName(item);
        const checked = ui.uploadSelectedIds.has(id);
        return `
            <label class="cloud-upload-row ${checked ? "selected" : ""}">
              <input type="checkbox" class="cloud-upload-cb" data-media-id="${escHtml(id)}" ${checked ? "checked" : ""} />
              <span class="cloud-file-icon">${fileIconSvg(name)}</span>
              <span class="cloud-upload-name">${escHtml(name)}</span>
              <span class="cloud-upload-size">${escHtml(formatSize(item.size || item.bytes || 0))}</span>
            </label>
          `;
    }).join("") : `<div class="cloud-empty-inline">未找到可上传的本地媒体文件</div>`}
      </div>
    </section>
  `;
}
function renderFilesSectionHtml(provider) {
    if (!provider.connected) {
        if (ui.connectOpen)
            return "";
        return `
      <section class="cloud-card cloud-empty-card">
        <div class="cloud-empty-badge" style="--cat-color:${escHtml(provider.color)};">${providerIconSvg(provider, 28)}</div>
        <h3>尚未连接 ${escHtml(provider.name)}</h3>
        <p>${escHtml(provider.desc)}</p>
        <button class="btn btn-primary" id="cloudEmptyConnectBtn" type="button">${CLOUD_ICONS.link(14)}<span>立即连接云空间</span></button>
      </section>
    `;
    }
    const files = state.cloudFiles || [];
    const selectedSet = new Set(state.cloudSelectedFiles || []);
    const allChecked = files.length > 0 && selectedSet.size === files.length;
    return `
    <section class="cloud-card cloud-files-card">
      <div class="cloud-section-head">
        <div>
          <h3 class="cloud-section-title">${provider.remote ? "云端文件列表" : "本地同步目录文件"}</h3>
          <p class="cloud-section-sub">${files.length} 个文件${selectedSet.size > 0 ? ` · 已勾选 ${selectedSet.size} 项` : ""}${provider.remote ? "" : " · 仅反映本地目录内容"}</p>
        </div>
        ${selectedSet.size > 0 ? `
          <div class="cloud-batch-actions">
            <button class="btn" id="cloudBatchDownloadBtn" type="button">${CLOUD_ICONS.download(14)}<span>下载到本地库</span></button>
            <button class="btn btn-primary" id="cloudBatchTransferBtn" type="button">${CLOUD_ICONS.transfer(14)}<span>跨网盘传输</span></button>
          </div>
        ` : ""}
      </div>
      ${ui.loadingFiles ? `<div class="cloud-empty-inline">正在读取云端目录…</div>` : (files.length ? `
          <div class="cloud-table-wrap">
            <table class="cloud-table">
              <thead>
                <tr>
                  <th class="col-check"><input type="checkbox" id="cloudCheckAll" ${allChecked ? "checked" : ""} aria-label="全选" /></th>
                  <th>文件路径</th>
                  <th class="col-size">大小</th>
                  <th class="col-date">修改日期</th>
                  <th class="col-ops">快捷操作</th>
                </tr>
              </thead>
              <tbody>
                ${files.map((f) => {
        const isChecked = selectedSet.has(f.rel_path);
        return `
                    <tr class="${isChecked ? "is-selected" : ""}">
                      <td class="col-check"><input type="checkbox" class="cloud-file-cb" data-file="${escHtml(f.rel_path)}" ${isChecked ? "checked" : ""} /></td>
                      <td>
                        <div class="cloud-file-cell">
                          <span class="cloud-file-icon">${fileIconSvg(f.name)}</span>
                          <span class="cloud-file-name" title="${escHtml(f.rel_path)}">${escHtml(f.rel_path)}</span>
                        </div>
                      </td>
                      <td class="col-size">${escHtml(formatSize(f.size) || "-")}</td>
                      <td class="col-date">${escHtml(formatShortDate(f) || "-")}</td>
                      <td class="col-ops">
                        <button class="btn cloud-row-btn" data-dl-file="${escHtml(f.rel_path)}" type="button" title="下载到本地库">
                          ${CLOUD_ICONS.download(13)}<span>下载到本地库</span>
                        </button>
                        <button class="btn cloud-row-btn" data-tr-file="${escHtml(f.rel_path)}" type="button" title="跨网盘传输">
                          ${CLOUD_ICONS.transfer(13)}<span>跨网盘传输</span>
                        </button>
                      </td>
                    </tr>
                  `;
    }).join("")}
              </tbody>
            </table>
          </div>
        ` : `
          <div class="cloud-empty-inline">
            当前云空间暂无文件，点击上方「从本地库上传」即可快速上传文件。
          </div>
        `)}
    </section>
  `;
}
function renderTransferPanelHtml() {
    const srcProv = getProvider(ui.transferSource);
    const dstProv = getProvider(ui.transferTarget);
    const providers = state.cloudProviders || [];
    const transfers = state.cloudTransfers || [];
    const hasSettled = transfers.some((t) => ["done", "completed", "success", "failed", "error"].includes(t.status));
    const remoteOnlyCopy = Boolean(srcProv.remote || dstProv.remote);
    const effectiveMode = remoteOnlyCopy ? "copy" : ui.transferMode;
    return `
    <section class="cloud-card cloud-transfer-panel" id="cloudTransferPanel">
      <div class="cloud-section-head">
        <div>
          <h3 class="cloud-section-title">跨网盘传输工作台</h3>
          <p class="cloud-section-sub">
            跨盘传输经由本地中转空间完成${ui.cacheState.free > 0 ? `（当前可用中转空间 ${escHtml(formatSize(ui.cacheState.free))}）` : ""}
            · 下载按服务能力续传，上传重试时重传当前文件${remoteOnlyCopy ? " · 远程网盘仅支持复制" : ""}
          </p>
        </div>
        ${hasSettled ? `<button class="btn" id="cloudClearTransfersBtn" type="button">${ICONS.trash(13)}<span>清空已完成</span></button>` : ""}
      </div>

      <div class="cloud-transfer-composer">
        <div class="cloud-route-visual">
          <div class="cloud-route-node" style="--cat-color:${escHtml(srcProv.color)};">
            <span class="cloud-route-label">源网盘</span>
            <div class="cloud-route-pill">
              <span class="cloud-route-icon">${providerIconSvg(srcProv, 16)}</span>
              <select id="cloudTransferSrcSelect" class="cloud-route-select" aria-label="源网盘">
                ${providers.map((p) => `<option value="${escHtml(p.id)}" ${p.id === srcProv.id ? "selected" : ""}>${escHtml(p.name)}${p.connected ? "" : " (未连接)"}</option>`).join("")}
              </select>
            </div>
          </div>

          <div class="cloud-route-arrow" aria-hidden="true">
            <span class="cloud-arrow-track"></span>
            <span class="cloud-arrow-head">${CLOUD_ICONS.arrowRight(16)}</span>
          </div>

          <div class="cloud-route-node" style="--cat-color:${escHtml(dstProv.color)};">
            <span class="cloud-route-label">目标网盘</span>
            <div class="cloud-route-pill">
              <span class="cloud-route-icon">${providerIconSvg(dstProv, 16)}</span>
              <select id="cloudTransferDstSelect" class="cloud-route-select" aria-label="目标网盘">
                ${providers.map((p) => `<option value="${escHtml(p.id)}" ${p.id === dstProv.id ? "selected" : ""}>${escHtml(p.name)}${p.connected ? "" : " (未连接)"}</option>`).join("")}
              </select>
            </div>
          </div>
        </div>

        <div class="cloud-transfer-controls">
          <div class="segmented-control" role="tablist" aria-label="传输模式">
            <button class="segment-btn ${effectiveMode === "copy" ? "active" : ""}" data-tr-mode="copy" type="button">复制</button>
            <button class="segment-btn ${effectiveMode === "move" ? "active" : ""}" data-tr-mode="move" type="button" ${remoteOnlyCopy ? "disabled title=\"远程网盘仅支持复制\"" : ""}>迁移</button>
          </div>
          <div class="cloud-relay-hint">
            ${CLOUD_ICONS.hardDrive(13)}
            <span>本地中转占用 ${formatSize(ui.cacheState.bytes)}${ui.cacheState.free > 0 ? ` · 剩余 ${formatSize(ui.cacheState.free)}` : ""}</span>
          </div>
          <button class="btn btn-primary" id="cloudStartTransferBtn" type="button" ${ui.busyAction ? "disabled" : ""}>
            ${CLOUD_ICONS.transfer(14)}<span>开始跨网盘传输</span>
          </button>
        </div>

        <div class="cloud-file-chips">
          ${ui.transferFiles.length ? ui.transferFiles.map((relPath) => `
            <span class="cloud-file-chip">
              <span>${escHtml(relPath)}</span>
              <button type="button" class="cloud-chip-rm" data-rm-chip="${escHtml(relPath)}" aria-label="移除">${ICONS.x(11)}</button>
            </span>
          `).join("") : `<span class="cloud-chips-hint">在上方云端文件列表中勾选文件，或点击单行「跨网盘传输」加入待传列表</span>`}
        </div>
      </div>

      <div class="cloud-queue-wrap">
        <div class="cloud-queue-title">实时传输任务队列 (${transfers.length})</div>
        ${transfers.length ? `
          <div class="cloud-queue-list">
            ${transfers.map((t) => {
        const s = getProvider(t.source_provider);
        const d = getProvider(t.target_provider);
        const st = statusMeta(t.status);
        const pct = Math.round(t.progress);
        const speedStr = formatSpeed(t.speed);
        const etaStr = formatEta(t.eta);
        const bytesStr = t.bytes_total > 0 ? `${formatSize(t.bytes_done)} / ${formatSize(t.bytes_total)}` : "";
        const canPause = st.cls === "running" || st.cls === "queued";
        const canResume = st.cls === "paused";
        const canRetry = st.cls === "failed";
        return `
                <div class="cloud-task-card is-${st.cls}">
                  <div class="cloud-task-top">
                    <div class="cloud-task-route">
                      <span class="cloud-task-pill" style="--cat-color:${escHtml(s.color)};">${escHtml(s.name)}</span>
                      <span class="cloud-task-arrow">${CLOUD_ICONS.arrowRight(13)}</span>
                      <span class="cloud-task-pill" style="--cat-color:${escHtml(d.color)};">${escHtml(d.name)}</span>
                      <span class="cloud-task-mode">${t.mode === "move" ? "迁移" : "复制"}</span>
                      ${t.phase ? `<span class="cloud-task-phase">${escHtml(t.phase)}</span>` : ""}
                    </div>
                    <div class="cloud-task-meta">
                      ${speedStr ? `<span class="cloud-task-metric">${escHtml(speedStr)}</span>` : ""}
                      ${etaStr ? `<span class="cloud-task-metric">${escHtml(etaStr)}</span>` : ""}
                      <span class="cloud-task-status is-${st.cls}">${st.label}</span>
                      <span class="cloud-task-pct">${pct}%</span>
                      ${canPause ? `<button class="btn cloud-task-ctrl" data-ctrl-id="${escHtml(t.id)}" data-ctrl-cmd="pause" type="button">暂停</button>` : ""}
                      ${canResume ? `<button class="btn cloud-task-ctrl" data-ctrl-id="${escHtml(t.id)}" data-ctrl-cmd="resume" type="button">继续</button>` : ""}
                      ${canRetry ? `<button class="btn cloud-task-ctrl" data-ctrl-id="${escHtml(t.id)}" data-ctrl-cmd="retry" type="button">重试</button>` : ""}
                    </div>
                  </div>
                  <div class="cloud-progress-track">
                    <div class="cloud-progress-fill is-${st.cls}" style="width:${pct}%;"></div>
                  </div>
                  <div class="cloud-task-foot">
                    <span>
                      ${escHtml((t.files || []).slice(0, 3).join("、") || "文件传输任务")}${t.files.length > 3 ? ` 等 ${t.files.length} 个文件` : ""}
                      ${bytesStr ? ` · ${escHtml(bytesStr)}` : ""}
                    </span>
                    ${t.error ? `<span class="cloud-task-err">${escHtml(t.error)}</span>` : ""}
                  </div>
                </div>
              `;
    }).join("")}
          </div>
        ` : `<div class="cloud-empty-inline">暂无跨网盘传输任务</div>`}
      </div>
    </section>
  `;
}
function renderCloudView() {
    if (state.view !== "cloud")
        return;
    updateToolbarHeader();
    const active = getProvider(state.cloudSelectedProvider);
    const activeTransferCount = (state.cloudTransfers || []).filter((t) => ["queued", "running", "pending", "in_progress"].includes(t.status)).length;
    const area = $("contentArea");
    const displayName = active.nickname || active.account || "已授权账号";
    area.innerHTML = `
    <div class="cloud-layout">
      ${renderSidebarHtml(active, activeTransferCount)}
      <div class="cloud-main">
        <section class="cloud-card cloud-header-card" style="--cat-color:${escHtml(active.color)};">
          <div class="cloud-header-left">
            ${active.avatar && /^https?:\/\//i.test(active.avatar)
        ? `<img class="cloud-header-avatar" src="${escHtml(active.avatar)}" alt="${escHtml(displayName)}" />`
        : `<span class="cloud-header-badge">${providerIconSvg(active, 24)}</span>`}
            <div class="cloud-header-info">
              <div class="cloud-header-title-row">
                <h2 class="cloud-header-name">${escHtml(active.name)}</h2>
                ${active.experimental ? `<span class="cloud-exp-tag">实验性</span>` : ""}
                <span class="cloud-conn-pill ${active.connected ? (active.paused ? "is-paused" : "is-online") : ""}">
                  <span class="cloud-status-dot ${active.connected ? (active.paused ? "is-paused" : "is-online") : ""}"></span>
                  <span>${active.connected ? (active.paused ? "已暂停" : "已连接") : "未连接"}</span>
                </span>
              </div>
              <div class="cloud-header-sub">
                ${active.connected
        ? `${escHtml(displayName)} · ${escHtml(modeLabel(active.mode))} · ${active.file_count} 个文件${active.used_bytes > 0 ? " · " + formatSize(active.used_bytes) : ""}`
        : escHtml(active.desc)}
              </div>
            </div>
          </div>
          <div class="cloud-header-actions">
            ${active.connected ? `
              <button class="btn btn-primary" id="cloudOpenUploadBtn" type="button">${CLOUD_ICONS.upload(14)}<span>从本地库上传</span></button>
              <button class="btn" id="cloudOpenTransferBtn" type="button">${CLOUD_ICONS.transfer(14)}<span>跨网盘传输</span></button>
              <button class="btn" id="cloudRefreshBtn" type="button">${CLOUD_ICONS.refresh(14)}<span>刷新</span></button>
              <button class="btn" id="cloudReauthBtn" type="button">${CLOUD_ICONS.key(14)}<span>重新授权</span></button>
              <button class="btn" id="cloudDisconnectBtn" type="button">${CLOUD_ICONS.unlink(14)}<span>断开</span></button>
            ` : (ui.connectOpen ? `
              <button class="btn" id="cloudCloseConnectHeaderBtn" type="button">${ICONS.x(14)}<span>收起连接面板</span></button>
            ` : `
              <button class="btn btn-primary" id="cloudOpenConnectBtn" type="button">${CLOUD_ICONS.link(14)}<span>连接云空间</span></button>
            `)}
          </div>
        </section>

        ${renderNetworkPanelHtml(active)}
        ${renderConnectedSummaryHtml(active)}
        ${renderConnectFormHtml(active)}
        ${renderUploadPickerHtml(active)}
        ${renderFilesSectionHtml(active)}
        ${renderTransferPanelHtml()}
      </div>
    </div>
  `;
    bindCloudEvents(active);
}
function bindCloudEvents(active) {
    const area = $("contentArea");
    area.querySelectorAll(".cloud-drive-item").forEach((btn) => {
        btn.addEventListener("click", async () => {
            const id = btn.dataset.provider;
            if (!id || id === state.cloudSelectedProvider)
                return;
            stopOAuthPolling();
            state.cloudSelectedProvider = id;
            state.cloudSelectedFiles = [];
            ui.connectOpen = false;
            ui.connectStep = 1;
            ui.uploadPickerOpen = false;
            await refreshProvidersAndFiles(true);
            renderCloudView();
        });
    });
    $("cloudExpToggleBtn")?.addEventListener("click", () => {
        ui.experimentalOpen = !ui.experimentalOpen;
        renderCloudView();
    });
    $("cloudTransferShortcutBtn")?.addEventListener("click", () => {
        document.getElementById("cloudTransferPanel")?.scrollIntoView({ behavior: "smooth", block: "start" });
    });
    $("cloudNetworkToggleBtn")?.addEventListener("click", () => {
        ui.networkPanelOpen = !ui.networkPanelOpen;
        ui.networkTestMsg = "";
        renderCloudView();
    });
    $("cloudNetworkCloseBtn")?.addEventListener("click", () => {
        ui.networkPanelOpen = false;
        renderCloudView();
    });
    area.querySelectorAll("[data-net-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
            const m = btn.dataset.netMode;
            ui.networkState.mode = m === "manual" || m === "direct" ? m : "system";
            ui.networkTestMsg = "";
            renderCloudView();
        });
    });
    async function submitNetwork(test) {
        const urlInput = $("cloudProxyUrlInput");
        if (urlInput)
            ui.networkState.url = urlInput.value.trim();
        if (ui.networkState.mode === "manual" && !ui.networkState.url) {
            toast("请填写手动代理地址");
            return;
        }
        ui.busyAction = true;
        renderCloudView();
        try {
            const res = await api.cloudNetwork({
                mode: ui.networkState.mode,
                url: ui.networkState.url,
                test,
                provider_id: active.id
            });
            if (test) {
                const ok = res?.ok !== false && res?.reachable !== false;
                ui.networkTestOk = ok;
                ui.networkTestMsg = res?.message || (ok
                    ? `连接测试通过${res?.latency_ms ? `（延迟 ${res.latency_ms} ms）` : ""}`
                    : (res?.error || "连接测试失败"));
            }
            else {
                ui.networkTestOk = true;
                ui.networkTestMsg = "网络设置已保存";
                toast("代理设置已保存");
            }
        }
        catch (err) {
            ui.networkTestOk = false;
            ui.networkTestMsg = err.message;
            toast((test ? "测试失败: " : "保存失败: ") + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    }
    $("cloudNetworkSaveBtn")?.addEventListener("click", () => submitNetwork(false));
    $("cloudNetworkTestBtn")?.addEventListener("click", () => submitNetwork(true));
    const openOfficialSite = (provider, target = "official", silentError = false) => {
        const label = target === "console" ? "开放平台" : "官网";
        api.cloudOpenOfficial(provider.id, target)
            .then(() => {
            toast(`已在浏览器中打开 ${provider.name} ${label}`);
        })
            .catch((err) => {
            if (!silentError) {
                toast(`打开${label}失败: ${err.message}`);
            }
        });
    };
    const openConnect = () => {
        ui.connectOpen = true;
        ui.connectStep = 1;
        ui.advancedOpen = active.id === "webdav";
        ui.advancedMethod = "webdav";
        renderCloudView();
        openOfficialSite(active, "official", true);
    };
    $("cloudOpenConnectBtn")?.addEventListener("click", openConnect);
    $("cloudEmptyConnectBtn")?.addEventListener("click", openConnect);
    $("cloudReauthBtn")?.addEventListener("click", openConnect);
    $("cloudOpenOfficialBtn")?.addEventListener("click", () => openOfficialSite(active, "official", false));
    $("cloudOpenConsoleBtn")?.addEventListener("click", () => openOfficialSite(active, "console", false));
    const closeConnect = () => {
        stopOAuthPolling();
        ui.connectOpen = false;
        ui.connectStep = 1;
        renderCloudView();
    };
    $("cloudConnectCloseBtn")?.addEventListener("click", closeConnect);
    $("cloudConnectCloseBtn2")?.addEventListener("click", closeConnect);
    $("cloudConnectCancelBtn")?.addEventListener("click", closeConnect);
    $("cloudCloseConnectHeaderBtn")?.addEventListener("click", closeConnect);
    const oauthCfgDetails = $("cloudOAuthConfigDetails");
    if (oauthCfgDetails) {
        oauthCfgDetails.addEventListener("toggle", () => {
            ui.oauthConfigOpen = oauthCfgDetails.open;
        });
    }
    $("cloudOAuthConfigSaveBtn")?.addEventListener("click", async () => {
        const clientId = ($("cloudOAuthClientId")?.value || "").trim();
        const clientSecret = ($("cloudOAuthClientSecret")?.value || "").trim();
        const authorizeUrl = ($("cloudOAuthAuthorizeUrl")?.value || "").trim();
        const tokenUrl = ($("cloudOAuthTokenUrl")?.value || "").trim();
        const scope = ($("cloudOAuthScope")?.value || "").trim();
        const davUrl = ($("cloudOAuthDavUrl")?.value || "").trim();
        if (!clientId) {
            toast("请填写 Client ID");
            return;
        }
        ui.busyAction = true;
        renderCloudView();
        try {
            const payload = {
                provider: active.id,
                provider_id: active.id,
                clientId,
                clientSecret,
                authorizeUrl,
                tokenUrl,
                davUrl,
                scope
            };
            if (api.cloudOAuthConfig) {
                await api.cloudOAuthConfig(payload);
            }
            else {
                await api.post("/cloud/oauth/config", Object.assign({ root: api.root }, payload));
            }
            ui.oauthConfigOpen = false;
            toast("已保存 OAuth 凭据，现在可以打开浏览器授权连接");
            await refreshProvidersAndFiles(false);
            const updated = getProvider(active.id);
            updated.oauth_configured = true;
            updated.oauth_available = true;
        }
        catch (err) {
            toast("保存 OAuth 凭据失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    const advDetails = $("cloudAdvancedDetails");
    if (advDetails) {
        advDetails.addEventListener("toggle", () => {
            ui.advancedOpen = advDetails.open;
        });
    }
    area.querySelectorAll("[data-adv-method]").forEach((btn) => {
        btn.addEventListener("click", () => {
            ui.advancedMethod = btn.dataset.advMethod === "token" ? "token" : "webdav";
            ui.advancedOpen = true;
            renderCloudView();
        });
    });
    $("cloudOAuthBtn")?.addEventListener("click", async () => {
        if (!active.oauth_available && !active.oauth_configured)
            return;
        ui.busyAction = true;
        renderCloudView();
        try {
            const res = await api.cloudOAuth(api.root, active.id);
            if (res?.url) {
                api.openInShell(res.url);
            }
            ui.oauthState = { provider: active.id, status: "waiting", error: "" };
            toast("已在系统浏览器打开授权页面，请完成登录");
            startOAuthPolling(active.id);
        }
        catch (err) {
            ui.oauthState = { provider: active.id, status: "error", error: err.message };
            toast("发起浏览器授权失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudPickDirBtn")?.addEventListener("click", async () => {
        const dir = await api.pickFolder(`选择 ${active.name} 本地同步目录`);
        if (dir) {
            const input = $("cloudSyncDirInput");
            if (input)
                input.value = dir;
        }
    });
    $("cloudUseDefaultDirBtn")?.addEventListener("click", () => {
        const btn = $("cloudUseDefaultDirBtn");
        const defaultDir = btn?.dataset.defaultDir || "";
        const input = $("cloudSyncDirInput");
        if (input && defaultDir) {
            input.value = defaultDir;
            toast("已填入默认专用目录");
        }
    });
    $("cloudLocalConnectBtn")?.addEventListener("click", async () => {
        const syncDir = ($("cloudSyncDirInput")?.value || "").trim();
        if (!syncDir) {
            toast("请先选择或输入本地同步目录");
            return;
        }
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudConnect({
                provider_id: active.id,
                auth_mode: "local_sync",
                account_label: ($("cloudLocalAccountInput")?.value || "").trim(),
                sync_dir: syncDir
            });
            ui.connectOpen = false;
            toast(`已连接 ${active.name} 本地同步目录`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("连接失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudAdvConnectBtn")?.addEventListener("click", async () => {
        const webdavUrl = ($("cloudWebdavUrlInput")?.value || "").trim();
        const accountLabel = ($("cloudAdvAccountInput")?.value || "").trim();
        const payload = {
            provider_id: active.id,
            auth_mode: ui.advancedMethod,
            account_label: accountLabel,
            webdav_url: webdavUrl
        };
        if (ui.advancedMethod === "webdav") {
            if (!webdavUrl) {
                toast("请填写 WebDAV 服务地址");
                return;
            }
            payload.username = ($("cloudWebdavUserInput")?.value || "").trim();
            payload.password = ($("cloudWebdavPassInput")?.value || "").trim();
        }
        else {
            const token = ($("cloudTokenInput")?.value || "").trim();
            if (!token) {
                toast("请填写 WebDAV Bearer Token");
                return;
            }
            payload.token = token;
        }
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudConnect(payload);
            ui.connectStep = 2;
            ui.step2Mode = "browser";
            ui.step2SyncDir = active.sync_dir || "";
            toast(`账号已连接，请选择 ${active.name} 的使用方式`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("连接失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    area.querySelectorAll("[data-step2-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
            ui.step2Mode = btn.dataset.step2Mode === "sync" ? "sync" : "browser";
            renderCloudView();
        });
    });
    $("cloudPickStep2DirBtn")?.addEventListener("click", async () => {
        const dir = await api.pickFolder(`选择 ${active.name} 专用同步目录`);
        if (dir) {
            ui.step2SyncDir = dir;
            const input = $("cloudStep2SyncDir");
            if (input)
                input.value = dir;
        }
    });
    $("cloudStep2SaveBtn")?.addEventListener("click", async () => {
        const syncDir = ($("cloudStep2SyncDir")?.value || ui.step2SyncDir || "").trim();
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudSettings({
                provider_id: active.id,
                mode: ui.step2Mode,
                sync_dir: ui.step2Mode === "sync" ? syncDir : "",
                paused: false
            });
            ui.connectOpen = false;
            ui.connectStep = 1;
            toast(`已保存 ${active.name} 工作模式`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("保存模式失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudToggleModeBtn")?.addEventListener("click", async () => {
        const nextMode = active.mode === "sync" ? "browser" : "sync";
        const syncDir = nextMode === "sync" ? (active.sync_dir || "") : "";
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudSettings({
                provider_id: active.id,
                mode: nextMode,
                sync_dir: syncDir,
                paused: active.paused
            });
            toast(`已切换为${nextMode === "sync" ? "同步专用目录" : "仅浏览"}模式`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("切换模式失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudSyncNowBtn")?.addEventListener("click", async () => {
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudSync(api.root, active.id);
            toast(`已触发 ${active.name} 立即同步（仅下载新增文件）`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("同步失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudTogglePauseBtn")?.addEventListener("click", async () => {
        const nextPaused = !active.paused;
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudSettings({
                provider_id: active.id,
                mode: active.mode === "sync" ? "sync" : "browser",
                sync_dir: active.sync_dir,
                paused: nextPaused
            });
            toast(nextPaused ? `已暂停 ${active.name} 同步` : `已恢复 ${active.name} 同步`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("操作失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudClearCacheBtn")?.addEventListener("click", async () => {
        ui.busyAction = true;
        renderCloudView();
        try {
            const res = await api.cloudCacheClear(api.root);
            toast(`缓存已清理${res?.freed_bytes ? `，释放 ${formatSize(res.freed_bytes)}` : ""}`);
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("清理缓存失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudDisconnectBtn")?.addEventListener("click", async () => {
        try {
            await api.cloudDisconnect(api.root, active.id);
            toast(`已断开 ${active.name}`);
            state.cloudSelectedFiles = [];
            await refreshProvidersAndFiles(false);
            renderCloudView();
        }
        catch (err) {
            toast("断开失败: " + err.message);
        }
    });
    $("cloudRefreshBtn")?.addEventListener("click", async () => {
        await refreshProvidersAndFiles(true);
        renderCloudView();
        toast("已刷新云端文件列表");
    });
    $("cloudOpenUploadBtn")?.addEventListener("click", async () => {
        ui.uploadPickerOpen = !ui.uploadPickerOpen;
        ui.uploadSelectedIds.clear();
        if (ui.uploadPickerOpen) {
            try {
                const res = await api.post("/library/list", { root: api.root, kind: "all", sort: "newest" });
                ui.uploadLibraryItems = (res && (res.items || res.media)) || [];
            }
            catch (_) {
                ui.uploadLibraryItems = state.items || [];
            }
        }
        renderCloudView();
    });
    $("cloudUploadCloseBtn")?.addEventListener("click", () => {
        ui.uploadPickerOpen = false;
        renderCloudView();
    });
    const uploadSearch = $("cloudUploadSearch");
    if (uploadSearch) {
        uploadSearch.addEventListener("input", (e) => {
            ui.uploadQuery = e.target.value;
            renderCloudView();
            const next = $("cloudUploadSearch");
            if (next) {
                next.focus();
                next.setSelectionRange(next.value.length, next.value.length);
            }
        });
    }
    area.querySelectorAll(".cloud-upload-cb").forEach((cb) => {
        cb.addEventListener("change", () => {
            const id = cb.dataset.mediaId;
            if (!id)
                return;
            if (cb.checked)
                ui.uploadSelectedIds.add(id);
            else
                ui.uploadSelectedIds.delete(id);
            renderCloudView();
        });
    });
    $("cloudUploadConfirmBtn")?.addEventListener("click", async () => {
        const ids = Array.from(ui.uploadSelectedIds);
        if (!ids.length)
            return;
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudUploadFromLibrary(api.root, active.id, ids);
            toast(`已上传 ${ids.length} 个文件到 ${active.name}`);
            ui.uploadPickerOpen = false;
            ui.uploadSelectedIds.clear();
            await refreshProvidersAndFiles(false);
        }
        catch (err) {
            toast("上传失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    $("cloudOpenTransferBtn")?.addEventListener("click", () => openTransferComposer(active.id, state.cloudSelectedFiles));
    const checkAll = $("cloudCheckAll");
    if (checkAll) {
        checkAll.addEventListener("change", () => {
            state.cloudSelectedFiles = checkAll.checked ? (state.cloudFiles || []).map((f) => f.rel_path) : [];
            renderCloudView();
        });
    }
    area.querySelectorAll(".cloud-file-cb").forEach((cb) => {
        cb.addEventListener("change", () => {
            const relPath = cb.dataset.file;
            const set = new Set(state.cloudSelectedFiles || []);
            if (cb.checked)
                set.add(relPath);
            else
                set.delete(relPath);
            state.cloudSelectedFiles = Array.from(set);
            renderCloudView();
        });
    });
    async function downloadFiles(relPaths) {
        if (!relPaths || !relPaths.length)
            return;
        try {
            await api.cloudDownloadToLibrary(api.root, active.id, relPaths);
            toast(`已下载 ${relPaths.length} 个文件到映集本地库`);
            invalidateViewCache();
            await refreshSummary({ force: true });
        }
        catch (err) {
            toast("下载失败: " + err.message);
        }
    }
    area.querySelectorAll("[data-dl-file]").forEach((btn) => {
        btn.addEventListener("click", () => downloadFiles([btn.dataset.dlFile]));
    });
    area.querySelectorAll("[data-tr-file]").forEach((btn) => {
        btn.addEventListener("click", () => openTransferComposer(active.id, [btn.dataset.trFile]));
    });
    $("cloudBatchDownloadBtn")?.addEventListener("click", () => downloadFiles(state.cloudSelectedFiles));
    $("cloudBatchTransferBtn")?.addEventListener("click", () => openTransferComposer(active.id, state.cloudSelectedFiles));
    const srcSelect = $("cloudTransferSrcSelect");
    if (srcSelect) {
        srcSelect.addEventListener("change", () => {
            ui.transferSource = srcSelect.value;
            if (getProvider(ui.transferSource).remote || getProvider(ui.transferTarget).remote) {
                ui.transferMode = "copy";
            }
            renderCloudView();
        });
    }
    const dstSelect = $("cloudTransferDstSelect");
    if (dstSelect) {
        dstSelect.addEventListener("change", () => {
            ui.transferTarget = dstSelect.value;
            if (getProvider(ui.transferSource).remote || getProvider(ui.transferTarget).remote) {
                ui.transferMode = "copy";
            }
            renderCloudView();
        });
    }
    area.querySelectorAll("[data-tr-mode]").forEach((btn) => {
        btn.addEventListener("click", () => {
            if (btn.disabled)
                return;
            ui.transferMode = btn.dataset.trMode === "move" ? "move" : "copy";
            renderCloudView();
        });
    });
    area.querySelectorAll("[data-rm-chip]").forEach((btn) => {
        btn.addEventListener("click", () => {
            const name = btn.dataset.rmChip;
            ui.transferFiles = ui.transferFiles.filter((f) => f !== name);
            renderCloudView();
        });
    });
    $("cloudStartTransferBtn")?.addEventListener("click", async () => {
        if (ui.transferSource === ui.transferTarget) {
            toast("源网盘与目标网盘不能相同");
            return;
        }
        const files = ui.transferFiles.length ? ui.transferFiles : state.cloudSelectedFiles;
        if (!files.length) {
            toast("请先选择要传输的文件");
            return;
        }
        const remoteOnlyCopy = getProvider(ui.transferSource).remote || getProvider(ui.transferTarget).remote;
        ui.busyAction = true;
        renderCloudView();
        try {
            await api.cloudTransfer({
                source_provider: ui.transferSource,
                target_provider: ui.transferTarget,
                file_names: files,
                mode: remoteOnlyCopy ? "copy" : ui.transferMode
            });
            toast("已创建跨网盘传输任务");
            const trRes = await api.cloudTransfersList(api.root);
            state.cloudTransfers = normalizeTransfers(trRes);
            ensureTransferPolling();
        }
        catch (err) {
            toast("创建传输任务失败: " + err.message);
        }
        finally {
            ui.busyAction = false;
            renderCloudView();
        }
    });
    area.querySelectorAll("[data-ctrl-id]").forEach((btn) => {
        btn.addEventListener("click", async () => {
            const taskId = btn.dataset.ctrlId;
            const cmd = btn.dataset.ctrlCmd;
            try {
                await api.cloudControl(api.root, taskId, cmd);
                const trRes = await api.cloudTransfersList(api.root);
                state.cloudTransfers = normalizeTransfers(trRes);
                ensureTransferPolling();
                renderCloudView();
            }
            catch (err) {
                toast("任务控制失败: " + err.message);
            }
        });
    });
    $("cloudClearTransfersBtn")?.addEventListener("click", async () => {
        try {
            await api.cloudTransfersClear(api.root);
            const trRes = await api.cloudTransfersList(api.root);
            state.cloudTransfers = normalizeTransfers(trRes);
            renderCloudView();
            toast("已清空已完成传输记录");
        }
        catch (err) {
            toast("清空失败: " + err.message);
        }
    });
}
