import { api, DEFAULT_SETTINGS, normalizeHex, mergeSettings, saveLocalSettings, state, $ } from "./state.js";
import { ICONS, toast, escHtml } from "./ui.js";
// Theme, Presets & Settings Persistence
let setMotionEnabledFn = null;
let setAmbianceEffectFn = null;
function applyAllSettings() {
    const s = state.settings;
    document.documentElement.setAttribute("data-glass", s.appearance.glass);
    document.documentElement.setAttribute("data-nav-motion", s.appearance.nav_flip_motion ? "on" : "off");
    document.documentElement.setAttribute("data-nav-style", s.appearance.nav_invert_style || "invert-flip");
    applyMode(s.appearance.mode);
    applyPreset(s.appearance.preset);
    if (typeof setMotionEnabledFn === "function") {
        setMotionEnabledFn(s.appearance.motion);
    }
    else {
        document.documentElement.classList.toggle("motion-off", !s.appearance.motion);
    }
    applyAmbiance();
    state.cardMin = s.gallery.card_min;
    state.sort = s.gallery.sort;
    document.documentElement.style.setProperty("--card-min", state.cardMin + "px");
    const sortEl = $("sortSelect");
    if (sortEl && sortEl.value !== state.sort)
        sortEl.value = state.sort;
}
export async function loadSettingsFromBackend() {
    try {
        const res = await api.post("/settings/get", { root: api.root });
        if (res && typeof res === "object") {
            state.settings = mergeSettings(res);
            saveLocalSettings(state.settings);
            applyAllSettings();
        }
    }
    catch (_) {
        // Fallback to localStorage already loaded in state.settings
    }
}
export function updateSettings(patch) {
    const next = {
        appearance: { ...state.settings.appearance, ...(patch.appearance || {}) },
        gallery: { ...state.settings.gallery, ...(patch.gallery || {}) },
        audio: { ...state.settings.audio, ...(patch.audio || {}) },
        privacy: { ...state.settings.privacy, ...(patch.privacy || {}) },
        ai: { ...state.settings.ai, ...(patch.ai || {}) }
    };
    state.settings = mergeSettings(next);
    saveLocalSettings(state.settings);
    applyAllSettings();
    const payloadSettings = patch.ai ? { ...state.settings, ai: { ...state.settings.ai, ...patch.ai } } : state.settings;
    api.post("/settings/update", { root: api.root, settings: payloadSettings, ...patch }).catch(() => { });
}
export async function resetSettings() {
    let next = mergeSettings(DEFAULT_SETTINGS);
    try {
        const res = await api.post("/settings/reset", { root: api.root });
        if (res && typeof res === "object") {
            next = mergeSettings(res);
        }
    }
    catch (_) {
    }
    state.settings = next;
    saveLocalSettings(state.settings);
    applyAllSettings();
    toast("已恢复默认设置");
    if (state.view === "settings")
        refreshSettingsView();
}
let refreshSettingsView;
export function initTheme(onSettingsRefresh) {
    refreshSettingsView = onSettingsRefresh;
    applyAllSettings();
    $("modeToggleBtn").addEventListener("click", () => {
        const next = document.documentElement.getAttribute("data-mode") === "dark" ? "light" : "dark";
        updateSettings({ appearance: { mode: next } });
        if (state.view === "settings")
            refreshSettingsView();
    });
    document.querySelectorAll(".preset-dot").forEach((btn) => {
        btn.addEventListener("click", () => {
            updateSettings({ appearance: { preset: btn.dataset.preset, auto_season: false } });
            if (state.view === "settings")
                refreshSettingsView();
        });
    });
}
function applyMode(mode) {
    document.documentElement.setAttribute("data-mode", mode);
    localStorage.setItem("moment_mode", mode);
    $("modeToggleBtn").innerHTML = mode === "dark" ? ICONS.sun(16) : ICONS.moon(16);
}
const CUSTOM_THEME_VARS = [
    "--accent",
    "--accent-2",
    "--accent-soft",
    "--accent-border",
    "--accent-text",
    "--glow-1",
    "--glow-2"
];
function hexToRgb(hex) {
    const clean = normalizeHex(hex, "#38bdf8").slice(1);
    return {
        r: parseInt(clean.slice(0, 2), 16),
        g: parseInt(clean.slice(2, 4), 16),
        b: parseInt(clean.slice(4, 6), 16)
    };
}
function clearCustomThemeVars() {
    const rootStyle = document.documentElement.style;
    CUSTOM_THEME_VARS.forEach((v) => rootStyle.removeProperty(v));
}
function applyCustomThemeVars(primaryHex, secondaryHex, mode) {
    const pHex = normalizeHex(primaryHex, "#38bdf8");
    const sHex = normalizeHex(secondaryHex, "#6366f1");
    const p = hexToRgb(pHex);
    const s = hexToRgb(sHex);
    const isLight = mode === "light";
    const rootStyle = document.documentElement.style;
    let accentText = pHex;
    if (isLight) {
        const lum = (0.299 * p.r + 0.587 * p.g + 0.114 * p.b) / 255;
        if (lum > 0.62) {
            const dr = Math.round(p.r * 0.72);
            const dg = Math.round(p.g * 0.72);
            const db = Math.round(p.b * 0.72);
            accentText = `rgb(${dr}, ${dg}, ${db})`;
        }
    }
    rootStyle.setProperty("--accent", pHex);
    rootStyle.setProperty("--accent-2", sHex);
    rootStyle.setProperty("--accent-soft", `rgba(${p.r}, ${p.g}, ${p.b}, ${isLight ? 0.14 : 0.16})`);
    rootStyle.setProperty("--accent-border", `rgba(${p.r}, ${p.g}, ${p.b}, ${isLight ? 0.3 : 0.34})`);
    rootStyle.setProperty("--accent-text", accentText);
    rootStyle.setProperty("--glow-1", `rgba(${p.r}, ${p.g}, ${p.b}, ${isLight ? 0.18 : 0.22})`);
    rootStyle.setProperty("--glow-2", `rgba(${s.r}, ${s.g}, ${s.b}, ${isLight ? 0.14 : 0.18})`);
}
export function applyPreset(preset) {
    document.documentElement.setAttribute("data-preset", preset);
    localStorage.setItem("moment_preset", preset);
    if (preset === "custom") {
        applyCustomThemeVars(state.settings.appearance.custom_primary, state.settings.appearance.custom_secondary, state.settings.appearance.mode);
    }
    else {
        clearCustomThemeVars();
    }
    document.querySelectorAll(".preset-dot").forEach((btn) => {
        btn.classList.toggle("active", btn.dataset.preset === preset);
    });
}
// Seasonal & Regional Traditional Festival Ambiance Engine
const SEASON_META = {
    spring: { id: "spring", label: "春 · 繁花", preset: "rose", palette: ["#f472b6", "#fb7185"] },
    summer: { id: "summer", label: "夏 · 青荫", preset: "grove", palette: ["#2dd4bf", "#10b981"] },
    autumn: { id: "autumn", label: "秋 · 枫华", preset: "ember", palette: ["#fb923c", "#f43f5e"] },
    winter: { id: "winter", label: "冬 · 霜雪", preset: "ocean", palette: ["#38bdf8", "#818cf8"] }
};
export function computeLocalAmbianceFallback() {
    const now = new Date();
    const y = now.getFullYear();
    const m = now.getMonth() + 1;
    const d = now.getDate();
    const pad = (n) => String(n).padStart(2, "0");
    const locale = (navigator.language || "zh-CN").trim();
    const parts = locale.split(/[-_]/);
    const region = (parts[1] || (parts[0].toLowerCase() === "zh" ? "CN" : "US")).toUpperCase();
    const southRegions = ["AU", "NZ", "ZA", "AR", "CL", "BR"];
    const hemisphere = southRegions.includes(region) ? "south" : "north";
    const effMonth = hemisphere === "south" ? ((m + 5) % 12) + 1 : m;
    const seasonId = (effMonth >= 3 && effMonth <= 5) ? "spring"
        : (effMonth >= 6 && effMonth <= 8) ? "summer"
            : (effMonth >= 9 && effMonth <= 11) ? "autumn"
                : "winter";
    return {
        ok: true,
        local_date: `${y}-${pad(m)}-${pad(d)}`,
        local_time: `${pad(now.getHours())}:${pad(now.getMinutes())}`,
        locale,
        region,
        hemisphere,
        season: { ...SEASON_META[seasonId] },
        festival: {
            active: false,
            id: null,
            name: null,
            greeting: null,
            effect: null,
            palette: null,
            days_until: null,
            next_name: null,
            next_date: null
        }
    };
}
const FESTIVAL_CUSTOM_CATALOG = {
    winter_solstice: {
        id: "winter_solstice",
        name: "冬至",
        custom_label: "疏影踏雪",
        custom_ritual: "疏影踏雪",
        greeting: "冬至大如年 · 疏影横斜、围炉暖冬",
        custom_effect: "plum_snow",
        effect: "snow_stars",
        palette: ["#e11d48", "#f59e0b"]
    },
    spring_festival: {
        id: "spring_festival",
        name: "春节",
        custom_label: "岁朝悬灯",
        custom_ritual: "岁朝悬灯",
        greeting: "新春快乐 · 岁朝悬灯、瑞气盈门",
        custom_effect: "lantern_fireworks",
        effect: "lanterns",
        palette: ["#dc2626", "#f59e0b"]
    },
    spring_festival_eve: {
        id: "spring_festival_eve",
        name: "除夕",
        custom_label: "岁朝悬灯",
        custom_ritual: "岁朝悬灯",
        greeting: "除夕安康 · 守岁迎春、阖家团圆",
        custom_effect: "lantern_fireworks",
        effect: "fireworks",
        palette: ["#dc2626", "#f59e0b"]
    },
    lantern_festival: {
        id: "lantern_festival",
        name: "元宵节",
        custom_label: "上元放灯",
        custom_ritual: "上元放灯",
        greeting: "花好月圆 · 上元放灯、灯火阑珊",
        custom_effect: "sky_lanterns",
        effect: "lanterns",
        palette: ["#ea580c", "#fbbf24"]
    },
    dragon_boat: {
        id: "dragon_boat",
        name: "端午节",
        custom_label: "青竹竞渡",
        custom_ritual: "青竹竞渡",
        greeting: "端午安康 · 清风摇竹、碧波竞渡",
        custom_effect: "bamboo_waves",
        effect: "confetti",
        palette: ["#059669", "#0d9488"]
    },
    mid_autumn: {
        id: "mid_autumn",
        name: "中秋节",
        custom_label: "金桂望月",
        custom_ritual: "金桂望月",
        greeting: "明月共赏 · 金桂飘香、阖家团圆",
        custom_effect: "osmanthus_moon",
        effect: "lanterns",
        palette: ["#d97706", "#f59e0b"]
    },
    qixi: {
        id: "qixi",
        name: "七夕",
        custom_label: "星河乞巧",
        custom_ritual: "星河乞巧",
        greeting: "七夕快乐 · 银河鹊桥、星河浪漫",
        custom_effect: "star_river",
        effect: "petals",
        palette: ["#8b5cf6", "#06b6d4"]
    },
    qingming: {
        id: "qingming",
        name: "清明节",
        custom_label: "烟雨拂柳",
        custom_ritual: "烟雨拂柳",
        greeting: "清明寄思 · 烟雨拂柳、春和景明",
        custom_effect: "willow_rain",
        effect: "petals",
        palette: ["#10b981", "#0ea5e9"]
    },
    double_ninth: {
        id: "double_ninth",
        name: "重阳节",
        custom_label: "登高赏菊",
        custom_ritual: "登高赏菊",
        greeting: "重阳安康 · 登高赏菊、秋韵悠长",
        custom_effect: "autumn_chrysanthemum",
        effect: "petals",
        palette: ["#ea580c", "#eab308"]
    },
    national_day: {
        id: "national_day",
        name: "国庆节",
        custom_label: "礼花欢庆",
        custom_ritual: "华灯礼花",
        greeting: "国庆快乐 · 盛世华章、礼花绽放",
        custom_effect: "fireworks_confetti",
        effect: "fireworks",
        palette: ["#ef4444", "#f59e0b"]
    },
    hanami: {
        id: "hanami",
        name: "花见",
        custom_label: "樱吹雪",
        custom_ritual: "樱吹雪",
        greeting: "春和景明 · 樱花烂漫、花见安康",
        custom_effect: "sakura_blizzard",
        effect: "petals",
        palette: ["#ec4899", "#fb7185"]
    },
    hinamatsuri: {
        id: "hinamatsuri",
        name: "雏祭",
        custom_label: "樱吹雪",
        custom_ritual: "桃樱祈福",
        greeting: "春日安好 · 桃花绯樱",
        custom_effect: "sakura_blizzard",
        effect: "petals",
        palette: ["#f472b6", "#fb7185"]
    },
    tanabata: {
        id: "tanabata",
        name: "七夕",
        custom_label: "银河星愿",
        custom_ritual: "星河乞巧",
        greeting: "心愿成真 · 星河璀璨",
        custom_effect: "star_river",
        effect: "confetti",
        palette: ["#8b5cf6", "#38bdf8"]
    },
    obon: {
        id: "obon",
        name: "盂兰盆节",
        custom_label: "祈福天灯",
        custom_ritual: "放灯寄思",
        greeting: "灯火寄思 · 岁岁平安",
        custom_effect: "sky_lanterns",
        effect: "lanterns",
        palette: ["#f97316", "#fbbf24"]
    },
    seollal: {
        id: "seollal",
        name: "설날",
        custom_label: "岁朝悬灯",
        custom_ritual: "岁朝悬灯",
        greeting: "새해 복 많이 받으세요",
        custom_effect: "lantern_fireworks",
        effect: "lanterns",
        palette: ["#dc2626", "#f59e0b"]
    },
    chuseok: {
        id: "chuseok",
        name: "추석",
        custom_label: "金桂望月",
        custom_ritual: "金桂望月",
        greeting: "즐거운 추석 보내세요",
        custom_effect: "osmanthus_moon",
        effect: "lanterns",
        palette: ["#d97706", "#f59e0b"]
    },
    christmas: {
        id: "christmas",
        name: "圣诞节",
        custom_label: "瑞雪星光",
        custom_ritual: "瑞雪星光",
        greeting: "圣诞快乐 · 瑞雪纷飞、星光温暖",
        custom_effect: "christmas_snow",
        effect: "snow_stars",
        palette: ["#dc2626", "#16a34a"]
    },
    new_year: {
        id: "new_year",
        name: "元旦",
        custom_label: "礼花迎新",
        custom_ritual: "岁首迎新",
        greeting: "岁序常易 · 华章日新",
        custom_effect: "fireworks_confetti",
        effect: "fireworks",
        palette: ["#f59e0b", "#38bdf8"]
    },
    valentines_day: {
        id: "valentines_day",
        name: "情人节",
        custom_label: "花瓣飘雪",
        custom_ritual: "落英缤纷",
        greeting: "情人节快乐 · 浪漫相伴",
        custom_effect: "sakura_blizzard",
        effect: "petals",
        palette: ["#ec4899", "#f43f5e"]
    },
    halloween: {
        id: "halloween",
        name: "万圣夜",
        custom_label: "秋韵落叶",
        custom_ritual: "秋夜奇趣",
        greeting: "万圣夜快乐 · 秋夜奇趣",
        custom_effect: "autumn_chrysanthemum",
        effect: "confetti",
        palette: ["#ea580c", "#9333ea"]
    },
    thanksgiving: {
        id: "thanksgiving",
        name: "感恩节",
        custom_label: "金秋暖枫",
        custom_ritual: "金秋暖枫",
        greeting: "感恩相伴 · 温暖如初",
        custom_effect: "autumn_chrysanthemum",
        effect: "confetti",
        palette: ["#d97706", "#ea580c"]
    }
};
const NAME_TO_FESTIVAL_ID = {
    "冬至": "winter_solstice",
    "春节": "spring_festival",
    "除夕": "spring_festival_eve",
    "元宵节": "lantern_festival",
    "元宵": "lantern_festival",
    "端午节": "dragon_boat",
    "端午": "dragon_boat",
    "中秋节": "mid_autumn",
    "中秋": "mid_autumn",
    "七夕": "qixi",
    "清明节": "qingming",
    "清明": "qingming",
    "重阳节": "double_ninth",
    "重阳": "double_ninth",
    "国庆节": "national_day",
    "花见": "hanami",
    "樱花祭": "hanami",
    "雏祭": "hinamatsuri",
    "盂兰盆节": "obon",
    "圣诞节": "christmas",
    "元旦": "new_year",
    "情人节": "valentines_day",
    "万圣夜": "halloween",
    "感恩节": "thanksgiving"
};
function lookupFestivalMeta(idOrName) {
    if (!idOrName)
        return null;
    const key = String(idOrName).trim();
    if (FESTIVAL_CUSTOM_CATALOG[key])
        return FESTIVAL_CUSTOM_CATALOG[key];
    const mappedId = NAME_TO_FESTIVAL_ID[key];
    return mappedId ? FESTIVAL_CUSTOM_CATALOG[mappedId] : null;
}
function enrichFestival(raw, fallbackIdOrName) {
    const meta = lookupFestivalMeta(raw?.id || raw?.next_id || raw?.name || raw?.next_name || fallbackIdOrName);
    const customEffect = raw?.custom_effect || meta?.custom_effect || (raw?.effect === "lanterns" ? "lantern_fireworks"
        : raw?.effect === "fireworks" ? "fireworks_confetti"
            : raw?.effect === "petals" ? "sakura_blizzard"
                : raw?.effect === "snow_stars" ? "plum_snow"
                    : "fireworks_confetti");
    return {
        active: Boolean(raw?.active),
        preheat: Boolean(raw?.preheat),
        id: raw?.id || raw?.next_id || meta?.id || "celebration",
        name: raw?.name || raw?.next_name || meta?.name || "传统佳节",
        custom_label: raw?.custom_label || meta?.custom_label || "",
        custom_ritual: raw?.custom_ritual || meta?.custom_ritual || raw?.custom_label || meta?.custom_label || "",
        greeting: raw?.custom_summary || raw?.greeting || meta?.greeting || "",
        custom_effect: customEffect,
        effect: raw?.effect || meta?.effect || "confetti",
        palette: (Array.isArray(raw?.palette) && raw.palette.length >= 2)
            ? raw.palette
            : (meta?.palette || ["#ef4444", "#f59e0b"]),
        days_until: raw?.days_until ?? null
    };
}
export function getRegionPreviewList(region, rawFest) {
    const r = String(region || "CN").toUpperCase();
    let ids;
    if (["CN", "TW", "HK", "MO", "SG"].includes(r)) {
        ids = ["winter_solstice", "spring_festival", "lantern_festival", "dragon_boat", "mid_autumn", "qixi"];
    }
    else if (r === "JP") {
        ids = ["hanami", "tanabata", "obon", "christmas", "new_year"];
    }
    else if (r === "KR") {
        ids = ["seollal", "chuseok", "christmas", "new_year"];
    }
    else {
        ids = ["christmas", "new_year", "valentines_day", "halloween"];
    }
    // Place active or upcoming festival first so clicking "预览庆典效果" defaults to it
    const preferredMeta = lookupFestivalMeta(rawFest?.id || rawFest?.next_id || rawFest?.name || rawFest?.next_name);
    if (preferredMeta) {
        ids = [preferredMeta.id, ...ids.filter((id) => id !== preferredMeta.id)];
    }
    return ids.map((id) => ({
        ...FESTIVAL_CUSTOM_CATALOG[id],
        active: true,
        preheat: false
    }));
}
let festivalShowcaseNonce = 0;
export function cycleFestivalPreview() {
    const amb = state.ambiance || computeLocalAmbianceFallback();
    const list = getRegionPreviewList(amb.region, amb.festival);
    if (!state.festivalPreview) {
        state.festivalPreview = true;
        state.festivalPreviewIndex = 0;
    }
    else {
        state.festivalPreviewIndex = ((state.festivalPreviewIndex || 0) + 1) % list.length;
    }
    festivalShowcaseNonce += 1;
    applyAmbiance();
    if (state.view === "settings" && typeof refreshSettingsView === "function") {
        refreshSettingsView();
    }
    return list[state.festivalPreviewIndex] || list[0];
}
function getFestivalIconSvg(effect) {
    if (effect === "lanterns" || effect === "lantern_fireworks" || effect === "sky_lanterns") {
        return `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="12" y1="2" x2="12" y2="5"/><rect x="7" y="5" width="10" height="12" rx="5"/><line x1="9" y1="17" x2="15" y2="17"/><line x1="12" y1="17" x2="12" y2="22"/></svg>`;
    }
    return `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3l1.7 4.6L18.5 9.3l-4.8 1.7L12 15.6l-1.7-4.6L5.5 9.3l4.8-1.7L12 3z"/><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8L19 15z"/></svg>`;
}
function renderFestivalBanner(fest, region, isPreview, isPreheat) {
    const el = $("festivalBanner");
    if (!el)
        return;
    if (!fest) {
        el.style.display = "none";
        el.innerHTML = "";
        return;
    }
    const key = `${fest.id || fest.name || "fest"}:${state.ambiance?.local_date || ""}:${isPreheat ? "preheat" : "active"}`;
    if (!isPreview && state.festivalDismissedKey === key) {
        el.style.display = "none";
        return;
    }
    const regionLabel = region || "CN";
    const ritualText = fest.custom_ritual || fest.custom_label || "";
    const titleText = fest.name || "传统佳节";
    const preheatDays = Number.isFinite(Number(fest.days_until)) && Number(fest.days_until) > 0
        ? `还有 ${fest.days_until} 天`
        : "预热中";
    el.innerHTML = `
    <div class="festival-banner-left">
      <span class="festival-banner-icon">${getFestivalIconSvg(fest.custom_effect || fest.effect)}</span>
      <div class="festival-banner-text">
        <span class="festival-banner-name">${escHtml(titleText)}</span>
        ${ritualText ? `<span class="festival-ritual-badge">${escHtml(ritualText)}</span>` : ""}
        <span class="festival-region-badge">${escHtml(regionLabel)}</span>
        ${isPreview ? `<span class="festival-preview-tag">预览模式</span>` : ""}
        ${!isPreview && isPreheat ? `<span class="festival-preview-tag">${escHtml(preheatDays)}</span>` : ""}
        ${fest.greeting ? `<span class="festival-banner-greeting">${escHtml(fest.greeting)}</span>` : ""}
      </div>
    </div>
    <div class="festival-banner-actions">
      ${isPreview ? `<button class="festival-cycle-btn" id="festivalBannerCycleBtn" type="button" title="切换下一个本地传统习俗">切换习俗</button>` : ""}
      <button class="festival-banner-close" id="festivalBannerCloseBtn" type="button" title="${isPreview ? "退出预览" : "关闭提示"}" aria-label="${isPreview ? "退出预览" : "关闭提示"}">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">
          <line x1="18" y1="6" x2="6" y2="18" />
          <line x1="6" y1="6" x2="18" y2="18" />
        </svg>
      </button>
    </div>
  `;
    el.style.display = "flex";
    const cycleBtn = $("festivalBannerCycleBtn");
    if (cycleBtn) {
        cycleBtn.onclick = () => {
            cycleFestivalPreview();
        };
    }
    const closeBtn = $("festivalBannerCloseBtn");
    if (closeBtn) {
        closeBtn.onclick = () => {
            if (isPreview) {
                state.festivalPreview = false;
                applyAmbiance();
                if (state.view === "settings" && typeof refreshSettingsView === "function")
                    refreshSettingsView();
            }
            else {
                state.festivalDismissedKey = key;
                el.style.display = "none";
            }
        };
    }
}
export function applyAmbiance() {
    const amb = state.ambiance || computeLocalAmbianceFallback();
    const root = document.documentElement;
    const appSet = state.settings.appearance;
    const seasonObj = (amb && amb.season) ? amb.season : computeLocalAmbianceFallback().season;
    const seasonId = SEASON_META[seasonObj.id] ? seasonObj.id : "winter";
    if (appSet.auto_season) {
        root.setAttribute("data-season", seasonId);
        const targetPreset = seasonObj.preset || SEASON_META[seasonId].preset;
        if (targetPreset && appSet.preset !== targetPreset) {
            state.settings.appearance.preset = targetPreset;
            saveLocalSettings(state.settings);
            applyPreset(targetPreset);
        }
    }
    else {
        root.removeAttribute("data-season");
    }
    const rawFest = (amb && amb.festival) ? amb.festival : null;
    const isPreview = Boolean(state.festivalPreview);
    const daysUntil = rawFest && rawFest.days_until !== null && rawFest.days_until !== undefined
        ? Number(rawFest.days_until)
        : NaN;
    const isPreheatEligible = Boolean(rawFest && !rawFest.active && (rawFest.preheat === true ||
        (Number.isFinite(daysUntil) && daysUntil >= 0 && daysUntil <= 3 && (rawFest.next_name || rawFest.next_id))));
    let activeFest = null;
    let isPreheat = false;
    if (isPreview) {
        const previewList = getRegionPreviewList(amb.region, rawFest);
        const idx = ((state.festivalPreviewIndex || 0) % previewList.length + previewList.length) % previewList.length;
        activeFest = previewList[idx] || previewList[0];
    }
    else if (appSet.festival_celebration && rawFest && rawFest.active) {
        activeFest = enrichFestival(rawFest);
    }
    else if (appSet.festival_celebration && isPreheatEligible) {
        activeFest = enrichFestival({
            ...rawFest,
            id: rawFest.next_id || rawFest.id,
            name: rawFest.next_name || rawFest.name,
            preheat: true
        });
        isPreheat = true;
    }
    if (activeFest) {
        root.setAttribute("data-festival", activeFest.id || "celebration");
        const pal = Array.isArray(activeFest.palette) && activeFest.palette.length >= 2
            ? activeFest.palette
            : ["#94a3b8", "#cbd5e1"];
        const c1 = normalizeHex(pal[0], "#94a3b8");
        const c2 = normalizeHex(pal[1], "#cbd5e1");
        const rgb1 = hexToRgb(c1);
        const isLight = appSet.mode === "light";
        root.style.setProperty("--festival-accent-1", c1);
        root.style.setProperty("--festival-accent-2", c2);
        root.style.setProperty("--festival-glow", `rgba(${rgb1.r}, ${rgb1.g}, ${rgb1.b}, ${isLight ? 0.08 : 0.14})`);
        renderFestivalBanner(activeFest, amb.region, isPreview, isPreheat);
    }
    else {
        root.removeAttribute("data-festival");
        root.style.removeProperty("--festival-accent-1");
        root.style.removeProperty("--festival-accent-2");
        root.style.removeProperty("--festival-glow");
        renderFestivalBanner(null, amb.region, false, false);
    }
    if (typeof setAmbianceEffectFn === "function") {
        const durSec = Number(appSet.festival_duration_sec ?? 12);
        setAmbianceEffectFn({
            seasonId,
            festivalEffect: activeFest ? (activeFest.custom_effect || activeFest.effect || "fireworks_confetti") : null,
            festivalPalette: activeFest && Array.isArray(activeFest.palette) ? activeFest.palette : null,
            festivalIntensity: activeFest ? (isPreheat && !isPreview ? "preheat" : "full") : "off",
            festivalDurationSec: Number.isFinite(durSec) ? Math.max(0, durSec) : 12,
            showcaseNonce: festivalShowcaseNonce
        });
    }
}
export async function fetchAmbiance() {
    try {
        const res = await api.get("/system/ambiance");
        if (res && typeof res === "object" && res.season) {
            state.ambiance = res;
        }
        else {
            state.ambiance = computeLocalAmbianceFallback();
        }
    }
    catch (_) {
        state.ambiance = computeLocalAmbianceFallback();
    }
    applyAmbiance();
    if (state.view === "settings" && state.settingsTab === "appearance") {
        refreshSettingsView();
    }
}
// Lightweight GPU-friendly Seasonal Ambient Particles & Card Specular Sheen
export function initMotionEngine() {
    const motionBtn = $("motionToggleBtn");
    const canvas = $("ambientCanvas");
    const reducedQuery = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)");
    let enabled = state.settings.appearance.motion && !(reducedQuery && reducedQuery.matches);
    const syncMotionState = () => {
        document.documentElement.classList.toggle("motion-off", !enabled);
        if (motionBtn) {
            motionBtn.classList.toggle("active-toggle", enabled);
            motionBtn.title = enabled ? "氛围动效：已开启（点击关闭）" : "氛围动效：已关闭（点击开启）";
        }
    };
    setMotionEnabledFn = (val) => {
        enabled = Boolean(val);
        syncMotionState();
        if (enabled) {
            if (typeof scheduleFrame === "function")
                scheduleFrame();
            if (typeof scheduleFestFrame === "function")
                scheduleFestFrame();
        }
        else if (fctx) {
            fctx.clearRect(0, 0, w, h);
        }
    };
    if (motionBtn) {
        motionBtn.addEventListener("click", () => {
            updateSettings({ appearance: { motion: !enabled } });
            if (state.view === "settings")
                refreshSettingsView();
        });
    }
    syncMotionState();
    // Pointer-tracked liquid-glass specular sheen on cards
    const area = $("contentArea");
    if (area) {
        area.addEventListener("mousemove", (e) => {
            if (!enabled)
                return;
            const card = e.target.closest(".media-card");
            if (!card)
                return;
            const rect = card.getBoundingClientRect();
            card.style.setProperty("--mx", `${e.clientX - rect.left}px`);
            card.style.setProperty("--my", `${e.clientY - rect.top}px`);
        }, { passive: true });
    }
    if (!canvas)
        return;
    const ctx = canvas.getContext("2d");
    if (!ctx)
        return;
    const festCanvas = $("festivalOverlayCanvas");
    const fctx = festCanvas ? festCanvas.getContext("2d") : null;
    const initAmb = state.ambiance || computeLocalAmbianceFallback();
    let season = (initAmb.season && initAmb.season.id) ? initAmb.season.id : "winter";
    let festivalEffect = null;
    let festivalPalette = null;
    let festivalIntensity = "off"; // "off" | "preheat" | "full"
    let festivalDurationSec = Number(state.settings?.appearance?.festival_duration_sec ?? 12);
    let lastShowcaseNonce = -1;
    let w = 0;
    let h = 0;
    let rafId = 0;
    let lastTs = 0;
    let festRafId = 0;
    let festLastTs = 0;
    let festStartTs = 0;
    let festLifecycleDone = false;
    const FEST_FADE_IN_MS = 800;
    const FEST_FADE_OUT_MS = 1800;
    const BASE_COUNT = 28;
    const particles = [];
    const festParticles = [];
    let entranceStartTs = 0;
    const resize = () => {
        const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
        w = window.innerWidth;
        h = window.innerHeight;
        canvas.width = Math.max(1, Math.floor(w * dpr));
        canvas.height = Math.max(1, Math.floor(h * dpr));
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        if (festCanvas && fctx) {
            festCanvas.width = Math.max(1, Math.floor(w * dpr));
            festCanvas.height = Math.max(1, Math.floor(h * dpr));
            fctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        }
    };
    const makeSeasonParticle = (randomY) => {
        const isSummer = season === "summer";
        const isWinter = season === "winter";
        const isAutumn = season === "autumn";
        return {
            x: Math.random() * (w || 1280),
            y: randomY ? Math.random() * (h || 800) : (isSummer ? (h || 800) + 16 : -16),
            r: isWinter ? 2.2 + Math.random() * 3.0
                : isSummer ? 1.8 + Math.random() * 2.6
                    : isAutumn ? 4.2 + Math.random() * 3.6
                        : 3.4 + Math.random() * 2.8,
            vx: (Math.random() - 0.5) * (isSummer ? 0.32 : isAutumn ? 0.55 : 0.42),
            vy: isSummer ? -0.18 - Math.random() * 0.28 : 0.24 + Math.random() * 0.44,
            phase: Math.random() * Math.PI * 2,
            rot: Math.random() * Math.PI * 2,
            vrot: (Math.random() - 0.5) * 0.024,
            alpha: isSummer ? 0.24 + Math.random() * 0.42 : 0.2 + Math.random() * 0.34,
            variant: Math.floor(Math.random() * 3)
        };
    };
    const parseCssColorToRgb = (raw, fallback) => {
        const str = String(raw || "").trim();
        if (!str)
            return fallback;
        if (str.startsWith("#"))
            return hexToRgb(str);
        const m = str.match(/rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)/i);
        if (m) {
            return {
                r: Math.max(0, Math.min(255, Math.round(Number(m[1])))),
                g: Math.max(0, Math.min(255, Math.round(Number(m[2])))),
                b: Math.max(0, Math.min(255, Math.round(Number(m[3]))))
            };
        }
        return fallback;
    };
    const mixRgb = (a, b, t) => ({
        r: Math.round(a.r + (b.r - a.r) * t),
        g: Math.round(a.g + (b.g - a.g) * t),
        b: Math.round(a.b + (b.b - a.b) * t)
    });
    const rgbStr = (c) => `${c.r}, ${c.g}, ${c.b}`;
    const getActiveThemeRgb = () => {
        const cs = getComputedStyle(document.documentElement);
        return {
            accent1: parseCssColorToRgb(cs.getPropertyValue("--accent"), { r: 56, g: 189, b: 248 }),
            accent2: parseCssColorToRgb(cs.getPropertyValue("--accent-2"), { r: 129, g: 140, b: 248 })
        };
    };
    // Edge-weighted coordinate sampling (~75% in outer periphery bands, ~25% softly across)
    const pickEdgeX = (W, band = 0.22) => {
        const roll = Math.random();
        if (roll < 0.375)
            return Math.random() * W * band;
        if (roll < 0.75)
            return W * (1 - band) + Math.random() * W * band;
        return W * band + Math.random() * W * (1 - band * 2);
    };
    const pickEdgeY = (H, band = 0.22) => {
        const roll = Math.random();
        if (roll < 0.375)
            return Math.random() * H * band;
        if (roll < 0.75)
            return H * (1 - band) + Math.random() * H * band;
        return H * band + Math.random() * H * (1 - band * 2);
    };
    // Softly attenuates particles drifting through the central UI area
    const peripheryWeight = (x, y, W, H) => {
        const nx = Math.abs((x / Math.max(1, W)) * 2 - 1); // 0 at center, 1 at left/right edge
        const ny = Math.abs((y / Math.max(1, H)) * 2 - 1); // 0 at center, 1 at top/bottom edge
        const d = Math.max(nx, ny);
        if (d >= 0.56)
            return 1;
        return 0.22 + (d / 0.56) * 0.78;
    };
    const makeFestParticle = (randomY, idx) => {
        const W = w || 1280;
        const H = h || 800;
        const kind = festivalEffect;
        if (kind === "sky_lanterns" || kind === "kongming_lantern") {
            // Refined frosted-glass Kongming sky lanterns rising along left/right edges (no bokeh bubbles)
            const side = idx % 2 === 0 ? 0 : 1;
            const x = side === 0
                ? 28 + Math.random() * Math.max(40, W * 0.14)
                : W - 28 - Math.random() * Math.max(40, W * 0.14);
            return {
                sub: "kongming",
                x,
                y: randomY ? Math.random() * H : H + 48,
                r: 15 + Math.random() * 10,
                vx: (Math.random() - 0.5) * 0.1,
                vy: -(0.22 + Math.random() * 0.18),
                phase: Math.random() * Math.PI * 2,
                alpha: 0.48 + Math.random() * 0.18,
                variant: idx % 3
            };
        }
        if (kind === "bamboo_waves") {
            // Translucent jade-glass water-wave caustic ribbons along top/bottom edges
            return {
                sub: "ribbon",
                yFrac: idx < 2 ? (0.08 + idx * 0.09) : 0.86,
                amp: 14 + Math.random() * 16,
                freq: 0.0022 + Math.random() * 0.0014,
                speed: 0.008 + Math.random() * 0.006,
                phase: Math.random() * Math.PI * 2,
                thickness: 20 + Math.random() * 20,
                alpha: 0.08 + Math.random() * 0.06,
                variant: idx % 2
            };
        }
        if (kind === "osmanthus_moon" || kind === "full_moon_osmanthus") {
            // Delicate translucent golden 4-petal osmanthus blossoms drifting along edges
            return {
                sub: "osmanthus",
                x: pickEdgeX(W, 0.25),
                y: randomY ? Math.random() * H : -14,
                r: 4.2 + Math.random() * 2.6,
                vx: -(0.14 + Math.random() * 0.22),
                vy: 0.14 + Math.random() * 0.22,
                phase: Math.random() * Math.PI * 2,
                rot: Math.random() * Math.PI * 2,
                vrot: (Math.random() - 0.5) * 0.012,
                alpha: 0.42 + Math.random() * 0.22,
                variant: idx % 3
            };
        }
        if (kind === "willow_rain") {
            // Fine diagonal silver rain threads along edges
            return {
                sub: "thread",
                x: pickEdgeX(W, 0.25),
                y: randomY ? Math.random() * H : -28,
                r: 18 + Math.random() * 18,
                vx: -0.36,
                vy: 1.8 + Math.random() * 1.4,
                phase: Math.random() * Math.PI * 2,
                alpha: 0.14 + Math.random() * 0.14,
                variant: idx % 3
            };
        }
        // All other effects render pure Neo-Chinese corner motifs + subtle light veil (zero bubbles, zero 4-point stars)
        return null;
    };
    const rebuildParticles = () => {
        particles.length = 0;
        for (let i = 0; i < BASE_COUNT; i++)
            particles.push(makeSeasonParticle(true));
        festParticles.length = 0;
        if (!festivalEffect || festivalIntensity === "off") {
            if (fctx)
                fctx.clearRect(0, 0, w, h);
            return;
        }
        const scale = festivalIntensity === "preheat" ? 0.6 : 1;
        const baseCounts = {
            sky_lanterns: 8,
            kongming_lantern: 8,
            bamboo_waves: 3,
            osmanthus_moon: 12,
            full_moon_osmanthus: 12,
            willow_rain: 18
        };
        const rawCount = baseCounts[festivalEffect] || 0;
        const festCount = rawCount > 0 ? Math.max(2, Math.round(rawCount * scale)) : 0;
        for (let i = 0; i < festCount; i++) {
            const fp = makeFestParticle(true, i);
            if (fp)
                festParticles.push(fp);
        }
    };
    setAmbianceEffectFn = (cfg) => {
        if (!cfg)
            return;
        const nextSeason = cfg.seasonId || season;
        const nextEffect = cfg.festivalEffect || null;
        const nextIntensity = cfg.festivalIntensity || (nextEffect ? "full" : "off");
        const nextDurationSec = Number.isFinite(Number(cfg.festivalDurationSec))
            ? Math.max(0, Number(cfg.festivalDurationSec))
            : festivalDurationSec;
        const nextNonce = cfg.showcaseNonce ?? lastShowcaseNonce;
        const changed = nextSeason !== season || nextEffect !== festivalEffect || nextIntensity !== festivalIntensity;
        const effectActivatedOrChanged = Boolean(nextEffect) && (nextEffect !== festivalEffect ||
            nextIntensity !== festivalIntensity ||
            nextNonce !== lastShowcaseNonce ||
            nextDurationSec !== festivalDurationSec);
        season = nextSeason;
        festivalEffect = nextEffect;
        festivalPalette = cfg.festivalPalette || null;
        festivalIntensity = nextIntensity;
        festivalDurationSec = nextDurationSec;
        lastShowcaseNonce = nextNonce;
        if (effectActivatedOrChanged) {
            const now = performance.now();
            entranceStartTs = now;
            festStartTs = now;
            festLifecycleDone = false;
        }
        if (changed)
            rebuildParticles();
        if (!festivalEffect || festivalIntensity === "off") {
            festLifecycleDone = true;
            if (festRafId) {
                cancelAnimationFrame(festRafId);
                festRafId = 0;
            }
            if (fctx)
                fctx.clearRect(0, 0, w, h);
        }
        if (enabled && typeof scheduleFrame === "function")
            scheduleFrame();
        if (enabled && festivalEffect && festivalIntensity !== "off" && !festLifecycleDone && typeof scheduleFestFrame === "function") {
            scheduleFestFrame();
        }
    };
    resize();
    rebuildParticles();
    window.addEventListener("resize", resize);
    const drawPetalOn = (target, x, y, r, rot, fillStyle) => {
        target.save();
        target.translate(x, y);
        target.rotate(rot);
        target.beginPath();
        target.moveTo(0, -r);
        target.bezierCurveTo(r * 0.85, -r * 0.55, r * 0.75, r * 0.6, 0, r);
        target.bezierCurveTo(-r * 0.75, r * 0.6, -r * 0.85, -r * 0.55, 0, -r);
        target.fillStyle = fillStyle;
        target.fill();
        target.restore();
    };
    const drawLeafOn = (target, x, y, r, rot, fillStyle, strokeStyle) => {
        target.save();
        target.translate(x, y);
        target.rotate(rot);
        target.beginPath();
        target.moveTo(0, -r);
        target.quadraticCurveTo(r * 0.78, -r * 0.12, 0, r);
        target.quadraticCurveTo(-r * 0.78, -r * 0.12, 0, -r);
        target.fillStyle = fillStyle;
        target.fill();
        if (strokeStyle) {
            target.beginPath();
            target.moveTo(0, -r * 0.78);
            target.lineTo(0, r * 0.78);
            target.strokeStyle = strokeStyle;
            target.lineWidth = 0.9;
            target.stroke();
        }
        target.restore();
    };
    const drawSnowflakeOn = (target, x, y, r, rot, strokeStyle, lineWidth, branched) => {
        target.save();
        target.translate(x, y);
        target.rotate(rot);
        target.strokeStyle = strokeStyle;
        target.lineWidth = lineWidth || 1.1;
        target.lineCap = "round";
        for (let k = 0; k < 3; k++) {
            target.beginPath();
            target.moveTo(-r, 0);
            target.lineTo(r, 0);
            target.stroke();
            if (branched && r >= 4.2) {
                const b = r * 0.55;
                const arm = r * 0.28;
                target.beginPath();
                target.moveTo(b, 0);
                target.lineTo(b + arm * 0.7, -arm);
                target.moveTo(b, 0);
                target.lineTo(b + arm * 0.7, arm);
                target.moveTo(-b, 0);
                target.lineTo(-b - arm * 0.7, -arm);
                target.moveTo(-b, 0);
                target.lineTo(-b - arm * 0.7, arm);
                target.stroke();
            }
            target.rotate(Math.PI / 3);
        }
        target.restore();
    };
    // Optical Liquid-Glass Primitives for Festival Atmosphere
    const drawLightVeil = (target, cx, cy, radius, rgb, alpha) => {
        if (alpha <= 0.002)
            return;
        const g = target.createRadialGradient(cx, cy, 0, cx, cy, radius);
        const col = rgbStr(rgb);
        g.addColorStop(0, `rgba(${col}, ${alpha.toFixed(3)})`);
        g.addColorStop(0.48, `rgba(${col}, ${(alpha * 0.36).toFixed(3)})`);
        g.addColorStop(1, `rgba(${col}, 0)`);
        target.beginPath();
        target.arc(cx, cy, radius, 0, Math.PI * 2);
        target.fillStyle = g;
        target.fill();
    };
    const deepenForLight = (rgb) => ({
        r: Math.max(0, Math.round(rgb.r * 0.78)),
        g: Math.max(0, Math.round(rgb.g * 0.78)),
        b: Math.max(0, Math.round(rgb.b * 0.82))
    });
    // Graceful 1.4s entrance light-sweep across the top band & corners
    const drawEntranceSweep = (target, W, H, c1, c2, progress, isLight) => {
        if (progress <= 0 || progress >= 1)
            return;
        const ease = 1 - Math.pow(1 - progress, 3);
        const env = Math.sin(progress * Math.PI); // smooth 0 -> 1 -> 0 envelope
        const sweepX = -W * 0.25 + (W * 1.5) * ease;
        const bandW = W * 0.34;
        const topH = Math.min(220, H * 0.32);
        const eff1 = isLight ? deepenForLight(c1) : c1;
        const eff2 = isLight ? deepenForLight(c2) : c2;
        const alpha = env * (isLight ? 0.24 : 0.28);
        target.save();
        const grad = target.createLinearGradient(sweepX - bandW, 0, sweepX + bandW, topH * 0.45);
        grad.addColorStop(0, `rgba(${rgbStr(eff1)}, 0)`);
        grad.addColorStop(0.35, `rgba(${rgbStr(eff1)}, ${(alpha * 0.72).toFixed(3)})`);
        grad.addColorStop(0.5, `rgba(255, 255, 255, ${(alpha * (isLight ? 0.65 : 0.88)).toFixed(3)})`);
        grad.addColorStop(0.65, `rgba(${rgbStr(eff2)}, ${(alpha * 0.72).toFixed(3)})`);
        grad.addColorStop(1, `rgba(${rgbStr(eff2)}, 0)`);
        // Silky top-edge light ribbon
        target.fillStyle = grad;
        target.fillRect(0, 0, W, 3.5);
        // Soft atmospheric wash descending from the top edge
        const wash = target.createLinearGradient(0, 0, 0, topH);
        wash.addColorStop(0, `rgba(${rgbStr(eff1)}, ${(alpha * 0.48).toFixed(3)})`);
        wash.addColorStop(0.5, `rgba(${rgbStr(eff2)}, ${(alpha * 0.16).toFixed(3)})`);
        wash.addColorStop(1, `rgba(${rgbStr(eff2)}, 0)`);
        target.fillStyle = wash;
        target.beginPath();
        target.ellipse(sweepX, 0, bandW * 0.9, topH, 0, 0, Math.PI);
        target.fill();
        target.restore();
    };
    // Refined translucent frosted-glass Kongming sky lantern (极简孔明灯)
    const drawKongmingLantern = (target, x, y, r, sway, warmRgb, goldRgb, alpha, isLight) => {
        if (alpha <= 0.005)
            return;
        const effWarm = isLight ? deepenForLight(warmRgb) : warmRgb;
        const effGold = isLight ? deepenForLight(goldRgb) : goldRgb;
        const hL = r * 1.45;
        const topW = r * 0.72;
        const botW = r * 0.42;
        target.save();
        target.translate(x, y);
        target.rotate(sway * 0.08);
        // Soft outer warm aura
        const aura = target.createRadialGradient(0, 0, r * 0.1, 0, 0, r * 2.1);
        aura.addColorStop(0, `rgba(${rgbStr(effGold)}, ${(alpha * (isLight ? 0.24 : 0.34)).toFixed(3)})`);
        aura.addColorStop(0.55, `rgba(${rgbStr(effWarm)}, ${(alpha * 0.12).toFixed(3)})`);
        aura.addColorStop(1, `rgba(${rgbStr(effWarm)}, 0)`);
        target.beginPath();
        target.arc(0, 0, r * 2.1, 0, Math.PI * 2);
        target.fillStyle = aura;
        target.fill();
        // Domed trapezoidal frosted-glass lantern silhouette
        target.beginPath();
        target.moveTo(-botW, hL * 0.5);
        target.bezierCurveTo(-topW * 1.05, hL * 0.08, -topW * 1.02, -hL * 0.45, 0, -hL * 0.56);
        target.bezierCurveTo(topW * 1.02, -hL * 0.45, topW * 1.05, hL * 0.08, botW, hL * 0.5);
        target.closePath();
        const bodyGrad = target.createRadialGradient(0, hL * 0.18, r * 0.08, 0, -hL * 0.06, hL * 0.85);
        bodyGrad.addColorStop(0, `rgba(255, 248, 224, ${Math.min(0.92, alpha * (isLight ? 0.78 : 0.92)).toFixed(3)})`);
        bodyGrad.addColorStop(0.42, `rgba(${rgbStr(effGold)}, ${(alpha * 0.56).toFixed(3)})`);
        bodyGrad.addColorStop(1, `rgba(${rgbStr(effWarm)}, ${(alpha * 0.28).toFixed(3)})`);
        target.fillStyle = bodyGrad;
        target.fill();
        // Delicate Fresnel glass outline
        target.strokeStyle = isLight
            ? `rgba(${rgbStr(effWarm)}, ${(alpha * 0.65).toFixed(3)})`
            : `rgba(255, 244, 214, ${(alpha * 0.56).toFixed(3)})`;
        target.lineWidth = 0.95;
        target.stroke();
        // Fine structural rib lines
        target.strokeStyle = isLight
            ? `rgba(${rgbStr(effWarm)}, ${(alpha * 0.36).toFixed(3)})`
            : `rgba(255, 240, 200, ${(alpha * 0.32).toFixed(3)})`;
        target.lineWidth = 0.65;
        for (const f of [-0.36, 0, 0.36]) {
            target.beginPath();
            target.moveTo(botW * f, hL * 0.48);
            target.quadraticCurveTo(topW * f * 1.15, -hL * 0.05, 0, -hL * 0.54);
            target.stroke();
        }
        // Bottom wire rim & inner flame core
        target.beginPath();
        target.ellipse(0, hL * 0.5, botW, botW * 0.24, 0, 0, Math.PI * 2);
        target.strokeStyle = `rgba(${rgbStr(effGold)}, ${(alpha * 0.72).toFixed(3)})`;
        target.lineWidth = 0.85;
        target.stroke();
        target.beginPath();
        target.arc(0, hL * 0.34, Math.max(1.4, r * 0.14), 0, Math.PI * 2);
        target.fillStyle = `rgba(255, 250, 232, ${Math.min(0.96, alpha * 1.1).toFixed(3)})`;
        target.fill();
        target.restore();
    };
    // Delicate translucent golden 4-petal osmanthus blossom (金桂微花)
    const drawOsmanthusBlossom = (target, x, y, r, rot, goldRgb, alpha, isLight) => {
        if (alpha <= 0.005)
            return;
        const effGold = isLight ? deepenForLight(goldRgb) : goldRgb;
        target.save();
        target.translate(x, y);
        target.rotate(rot);
        for (let k = 0; k < 4; k++) {
            target.rotate(Math.PI / 2);
            target.beginPath();
            target.ellipse(0, -r * 0.55, r * 0.32, r * 0.52, 0, 0, Math.PI * 2);
            target.fillStyle = `rgba(${rgbStr(effGold)}, ${(alpha * 0.68).toFixed(3)})`;
            target.fill();
            target.strokeStyle = isLight
                ? `rgba(${rgbStr(effGold)}, ${(alpha * 0.48).toFixed(3)})`
                : `rgba(255, 250, 230, ${(alpha * 0.42).toFixed(3)})`;
            target.lineWidth = 0.6;
            target.stroke();
        }
        target.beginPath();
        target.arc(0, 0, Math.max(0.9, r * 0.18), 0, Math.PI * 2);
        target.fillStyle = `rgba(255, 248, 220, ${Math.min(0.95, alpha * 0.95).toFixed(3)})`;
        target.fill();
        target.restore();
    };
    // Helper: Silky minimalist Chinese auspicious cloud scroll (祥云细纹)
    const drawCloudScroll = (target, x, y, scale, strokeRgb, fillRgb, alpha, isLight) => {
        target.save();
        target.translate(x, y);
        target.scale(scale, scale);
        target.beginPath();
        target.moveTo(-46, 6);
        target.bezierCurveTo(-40, 6, -34, -4, -22, -4);
        target.bezierCurveTo(-18, -14, -2, -16, 4, -6);
        target.bezierCurveTo(14, -14, 30, -10, 32, 0);
        target.bezierCurveTo(40, 0, 46, 4, 44, 9);
        target.bezierCurveTo(38, 12, 22, 10, 12, 10);
        target.bezierCurveTo(0, 10, -18, 12, -32, 10);
        target.bezierCurveTo(-40, 10, -48, 8, -46, 6);
        target.closePath();
        const grad = target.createLinearGradient(-44, -12, 44, 10);
        grad.addColorStop(0, `rgba(${rgbStr(fillRgb)}, ${(alpha * 0.14).toFixed(3)})`);
        grad.addColorStop(0.5, isLight
            ? `rgba(255, 255, 255, ${(alpha * 0.42).toFixed(3)})`
            : `rgba(255, 255, 255, ${(alpha * 0.24).toFixed(3)})`);
        grad.addColorStop(1, `rgba(${rgbStr(fillRgb)}, ${(alpha * 0.1).toFixed(3)})`);
        target.fillStyle = grad;
        target.fill();
        target.strokeStyle = `rgba(${rgbStr(strokeRgb)}, ${(alpha * 0.78).toFixed(3)})`;
        target.lineWidth = 1.15;
        target.lineCap = "round";
        target.stroke();
        // Inner spiral curl
        target.beginPath();
        target.arc(-10, -2, 4.2, Math.PI * 0.9, Math.PI * 2.35);
        target.strokeStyle = `rgba(${rgbStr(strokeRgb)}, ${(alpha * 0.56).toFixed(3)})`;
        target.lineWidth = 0.95;
        target.stroke();
        target.restore();
    };
    // Neo-Chinese Apple Liquid Glass corner & edge cultural motifs (~110-150px, translucent, refined)
    const drawCornerMotif = (target, effect, W, H, c1, c2, intensityAlpha, tSec, isLight) => {
        const eff1 = isLight ? deepenForLight(c1) : c1;
        const eff2 = isLight ? deepenForLight(c2) : c2;
        // Translucent golden-point alpha: 0.44-0.62 in Light Mode, 0.48-0.68 in Dark Mode
        const a = (isLight ? 0.52 : 0.58) * intensityAlpha;
        const inkRgb = isLight ? { r: 62, g: 56, b: 68 } : { r: 214, g: 220, b: 234 };
        const goldRgb = isLight ? { r: 186, g: 136, b: 58 } : { r: 244, g: 212, b: 146 };
        target.save();
        target.lineCap = "round";
        target.lineJoin = "round";
        if (effect === "plum_snow" || effect === "plum_branch") {
            // 冬至 · 疏影踏雪: Curved ink-wash & frosted-glass plum branch from top-right corner + 4 glass 5-petal blossoms
            const sway = Math.sin(tSec * 0.72) * 0.022;
            target.save();
            target.translate(W + 6, 10);
            target.rotate(sway);
            // Main slender ink-wash bough extending ~145px inward
            const branchGrad = target.createLinearGradient(0, 0, -148, 86);
            branchGrad.addColorStop(0, `rgba(${rgbStr(inkRgb)}, ${(a * 0.88).toFixed(3)})`);
            branchGrad.addColorStop(0.6, `rgba(${rgbStr(inkRgb)}, ${(a * 0.68).toFixed(3)})`);
            branchGrad.addColorStop(1, `rgba(${rgbStr(inkRgb)}, ${(a * 0.34).toFixed(3)})`);
            target.strokeStyle = branchGrad;
            target.lineWidth = 2.6;
            target.beginPath();
            target.moveTo(0, 0);
            target.bezierCurveTo(-42, 18, -86, 16, -138, 66);
            target.stroke();
            // Secondary upper twig
            target.lineWidth = 1.5;
            target.beginPath();
            target.moveTo(-48, 18);
            target.bezierCurveTo(-72, 2, -96, -2, -122, 14);
            target.stroke();
            // Secondary lower twig
            target.lineWidth = 1.4;
            target.beginPath();
            target.moveTo(-84, 30);
            target.bezierCurveTo(-96, 52, -104, 72, -118, 92);
            target.stroke();
            // Helper: translucent frosted-glass 5-petal plum blossom (NOT flat circles!)
            const petalRgb = isLight ? { r: 204, g: 82, b: 112 } : { r: 244, g: 164, b: 186 };
            const drawGlassPlumBlossom = (bx, by, br, rotOffset) => {
                target.save();
                target.translate(bx, by);
                target.rotate(rotOffset + Math.sin(tSec * 1.1 + bx * 0.05) * 0.04);
                // Soft inner bloom
                const halo = target.createRadialGradient(0, 0, 0, 0, 0, br * 1.8);
                halo.addColorStop(0, `rgba(${rgbStr(petalRgb)}, ${(a * 0.3).toFixed(3)})`);
                halo.addColorStop(1, `rgba(${rgbStr(petalRgb)}, 0)`);
                target.beginPath();
                target.arc(0, 0, br * 1.8, 0, Math.PI * 2);
                target.fillStyle = halo;
                target.fill();
                for (let k = 0; k < 5; k++) {
                    target.save();
                    target.rotate((Math.PI * 2 * k) / 5);
                    target.beginPath();
                    target.moveTo(0, -br * 0.16);
                    target.bezierCurveTo(br * 0.52, -br * 0.34, br * 0.56, -br * 1.02, 0, -br * 1.08);
                    target.bezierCurveTo(-br * 0.56, -br * 1.02, -br * 0.52, -br * 0.34, 0, -br * 0.16);
                    target.closePath();
                    const pg = target.createRadialGradient(0, -br * 0.42, br * 0.08, 0, -br * 0.65, br * 0.78);
                    pg.addColorStop(0, isLight
                        ? `rgba(255, 248, 250, ${(a * 0.88).toFixed(3)})`
                        : `rgba(255, 255, 255, ${(a * 0.72).toFixed(3)})`);
                    pg.addColorStop(0.55, `rgba(${rgbStr(petalRgb)}, ${(a * 0.52).toFixed(3)})`);
                    pg.addColorStop(1, `rgba(${rgbStr(petalRgb)}, ${(a * 0.24).toFixed(3)})`);
                    target.fillStyle = pg;
                    target.fill();
                    // Crisp frosted-glass Fresnel rim
                    target.strokeStyle = isLight
                        ? `rgba(${rgbStr(petalRgb)}, ${(a * 0.62).toFixed(3)})`
                        : `rgba(255, 232, 238, ${(a * 0.54).toFixed(3)})`;
                    target.lineWidth = 0.75;
                    target.stroke();
                    target.restore();
                }
                // Fine golden stamens & tiny pollen tips
                target.strokeStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.9).toFixed(3)})`;
                target.lineWidth = 0.65;
                for (let s = 0; s < 6; s++) {
                    const sa = (Math.PI * 2 * s) / 6 + 0.2;
                    const sl = br * 0.42;
                    target.beginPath();
                    target.moveTo(0, 0);
                    target.lineTo(Math.cos(sa) * sl, Math.sin(sa) * sl);
                    target.stroke();
                    target.beginPath();
                    target.arc(Math.cos(sa) * sl, Math.sin(sa) * sl, 1.05, 0, Math.PI * 2);
                    target.fillStyle = `rgba(${rgbStr(goldRgb)}, ${Math.min(0.95, a * 1.1).toFixed(3)})`;
                    target.fill();
                }
                target.restore();
            };
            // 4 refined plum blossoms + 2 delicate buds
            drawGlassPlumBlossom(-54, 26, 13.5, 0.2);
            drawGlassPlumBlossom(-106, 46, 11.5, 0.7);
            drawGlassPlumBlossom(-116, 13, 9.5, 1.2);
            drawGlassPlumBlossom(-108, 78, 10.2, 0.4);
            for (const [bx, by, br] of [[-136, 65, 4.2], [-80, 12, 3.6]]) {
                target.beginPath();
                target.ellipse(bx, by, br, br * 0.72, -0.4, 0, Math.PI * 2);
                target.fillStyle = `rgba(${rgbStr(petalRgb)}, ${(a * 0.68).toFixed(3)})`;
                target.fill();
                target.strokeStyle = `rgba(${rgbStr(inkRgb)}, ${(a * 0.45).toFixed(3)})`;
                target.lineWidth = 0.7;
                target.stroke();
            }
            target.restore();
        }
        else if (effect === "lantern_fireworks" ||
            effect === "palace_lantern" ||
            effect === "lanterns") {
            // 春节 · 岁朝悬灯: 2 sleek translucent frosted-glass minimalist Chinese palace lanterns in top corners
            const vermilionRgb = isLight ? { r: 196, g: 56, b: 52 } : { r: 238, g: 108, b: 92 };
            const drawPalaceLantern = (anchorX, anchorY, cordLen, scale, phaseOffset) => {
                const sway = Math.sin(tSec * 0.92 + phaseOffset) * 0.055;
                target.save();
                target.translate(anchorX, anchorY);
                target.rotate(sway);
                // Hairline silk cord
                target.beginPath();
                target.moveTo(0, 0);
                target.lineTo(0, cordLen);
                target.strokeStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.82).toFixed(3)})`;
                target.lineWidth = 1.0;
                target.stroke();
                target.translate(0, cordLen);
                target.scale(scale, scale);
                const lw = 24;
                const lh = 34;
                // Soft warm inner glow behind lantern
                const bloom = target.createRadialGradient(0, lh * 0.5, 2, 0, lh * 0.5, lw * 2.2);
                bloom.addColorStop(0, `rgba(${rgbStr(goldRgb)}, ${(a * (isLight ? 0.24 : 0.36)).toFixed(3)})`);
                bloom.addColorStop(0.55, `rgba(${rgbStr(vermilionRgb)}, ${(a * 0.14).toFixed(3)})`);
                bloom.addColorStop(1, `rgba(${rgbStr(vermilionRgb)}, 0)`);
                target.beginPath();
                target.arc(0, lh * 0.5, lw * 2.2, 0, Math.PI * 2);
                target.fillStyle = bloom;
                target.fill();
                // Frosted-glass palace lantern body (sleek curved hexagonal barrel)
                target.beginPath();
                target.moveTo(-lw * 0.54, 4);
                target.bezierCurveTo(-lw * 1.08, lh * 0.28, -lw * 1.08, lh * 0.72, -lw * 0.54, lh - 4);
                target.lineTo(lw * 0.54, lh - 4);
                target.bezierCurveTo(lw * 1.08, lh * 0.72, lw * 1.08, lh * 0.28, lw * 0.54, 4);
                target.closePath();
                const glassGrad = target.createRadialGradient(0, lh * 0.48, 2, 0, lh * 0.48, lw * 1.2);
                glassGrad.addColorStop(0, `rgba(255, 246, 214, ${(a * (isLight ? 0.72 : 0.84)).toFixed(3)})`);
                glassGrad.addColorStop(0.45, `rgba(${rgbStr(vermilionRgb)}, ${(a * 0.52).toFixed(3)})`);
                glassGrad.addColorStop(1, `rgba(${rgbStr(vermilionRgb)}, ${(a * 0.24).toFixed(3)})`);
                target.fillStyle = glassGrad;
                target.fill();
                // Crisp Fresnel glass outline
                target.strokeStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.82).toFixed(3)})`;
                target.lineWidth = 1.05;
                target.stroke();
                // Fine geometric lattice ribs (宫灯骨架)
                target.strokeStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.46).toFixed(3)})`;
                target.lineWidth = 0.75;
                for (const sgn of [-1, 1]) {
                    target.beginPath();
                    target.moveTo(sgn * lw * 0.24, 4);
                    target.bezierCurveTo(sgn * lw * 0.52, lh * 0.3, sgn * lw * 0.52, lh * 0.7, sgn * lw * 0.24, lh - 4);
                    target.stroke();
                }
                // Subtle horizontal waist hairline
                target.beginPath();
                target.moveTo(-lw * 0.9, lh * 0.5);
                target.lineTo(lw * 0.9, lh * 0.5);
                target.strokeStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.34).toFixed(3)})`;
                target.stroke();
                // Top & bottom gold-ink caps
                target.fillStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.82).toFixed(3)})`;
                target.fillRect(-lw * 0.58, 0, lw * 1.16, 4.2);
                target.fillRect(-lw * 0.56, lh - 4.2, lw * 1.12, 4.2);
                // Flowing silk tassel with knot bead
                const tasselSway = Math.sin(tSec * 1.25 + phaseOffset + 0.6) * 4.5;
                target.beginPath();
                target.arc(0, lh + 4.5, 2.2, 0, Math.PI * 2);
                target.fillStyle = `rgba(${rgbStr(vermilionRgb)}, ${(a * 0.85).toFixed(3)})`;
                target.fill();
                target.strokeStyle = `rgba(${rgbStr(vermilionRgb)}, ${(a * 0.72).toFixed(3)})`;
                target.lineWidth = 1.0;
                for (const off of [-2.2, 0, 2.2]) {
                    target.beginPath();
                    target.moveTo(off * 0.4, lh + 6.5);
                    target.quadraticCurveTo(off + tasselSway * 0.5, lh + 18, off * 1.3 + tasselSway, lh + 30);
                    target.stroke();
                }
                target.restore();
            };
            drawPalaceLantern(W - 64, 0, 24, 1.05, 0);
            drawPalaceLantern(64, 0, 32, 0.9, 1.7);
            // Delicate corner 祥云 hairline
            drawCloudScroll(target, W - 122, 24, 0.68, goldRgb, goldRgb, a * 0.72, isLight);
        }
        else if (effect === "sky_lanterns" || effect === "kongming_lantern") {
            // 元宵 · 上元放灯: Delicate corner 祥云 hairlines framing the rising frosted-glass Kongming lanterns
            drawCloudScroll(target, W - 82, 34, 0.82, goldRgb, goldRgb, a * 0.78, isLight);
            drawCloudScroll(target, 78, 42, 0.66, goldRgb, goldRgb, a * 0.62, isLight);
        }
        else if (effect === "osmanthus_moon" || effect === "full_moon_osmanthus") {
            // 中秋 · 金桂望月: Luminous pearlescent full moon in top-right + silky drifting 祥云 across lower rim
            const mx = W - 76;
            const my = 72;
            const mr = 40;
            // Soft lunar halo
            const halo = target.createRadialGradient(mx, my, mr * 0.4, mx, my, mr * 2.4);
            halo.addColorStop(0, `rgba(${rgbStr(goldRgb)}, ${(a * (isLight ? 0.22 : 0.34)).toFixed(3)})`);
            halo.addColorStop(0.55, `rgba(255, 248, 232, ${(a * 0.14).toFixed(3)})`);
            halo.addColorStop(1, "rgba(255, 248, 232, 0)");
            target.beginPath();
            target.arc(mx, my, mr * 2.4, 0, Math.PI * 2);
            target.fillStyle = halo;
            target.fill();
            // Pearlescent frosted-glass full moon disc
            const moonGrad = target.createRadialGradient(mx - mr * 0.25, my - mr * 0.25, mr * 0.1, mx, my, mr);
            moonGrad.addColorStop(0, isLight
                ? `rgba(255, 252, 242, ${(a * 0.92).toFixed(3)})`
                : `rgba(255, 252, 244, ${(a * 0.88).toFixed(3)})`);
            moonGrad.addColorStop(0.65, `rgba(${rgbStr(goldRgb)}, ${(a * 0.42).toFixed(3)})`);
            moonGrad.addColorStop(1, `rgba(${rgbStr(goldRgb)}, ${(a * 0.24).toFixed(3)})`);
            target.beginPath();
            target.arc(mx, my, mr, 0, Math.PI * 2);
            target.fillStyle = moonGrad;
            target.fill();
            target.strokeStyle = isLight
                ? `rgba(${rgbStr(goldRgb)}, ${(a * 0.64).toFixed(3)})`
                : `rgba(255, 250, 235, ${(a * 0.56).toFixed(3)})`;
            target.lineWidth = 1.1;
            target.stroke();
            // Silky minimalist Chinese cloud-scroll (祥云) gently drifting across the lower rim
            const drift = Math.sin(tSec * 0.55) * 9;
            drawCloudScroll(target, mx - 18 + drift, my + mr * 0.72, 0.96, goldRgb, { r: 255, g: 248, b: 230 }, a * 0.95, isLight);
        }
        else if (effect === "bamboo_waves") {
            // 端午 · 青竹竞渡: Slender ink-wash / jade-glass bamboo stalks & pointed leaves + subtle Chinese water-wave arcs
            const jadeRgb = isLight ? { r: 22, g: 132, b: 108 } : { r: 120, g: 218, b: 192 };
            const sway = Math.sin(tSec * 0.85) * 0.035;
            const drawBambooCluster = (ox, oy, flipX) => {
                target.save();
                target.translate(ox, oy);
                target.scale(flipX, 1);
                target.rotate(sway);
                // Two slender bamboo stalks with nodes (竹节)
                for (const [sx, len, wStalk] of [[18, 128, 2.6], [40, 96, 1.9]]) {
                    target.strokeStyle = `rgba(${rgbStr(jadeRgb)}, ${(a * 0.72).toFixed(3)})`;
                    target.lineWidth = wStalk;
                    target.beginPath();
                    target.moveTo(sx, 0);
                    target.quadraticCurveTo(sx + 8, len * 0.5, sx + 14, len);
                    target.stroke();
                    // Nodes
                    target.lineWidth = 1.2;
                    for (const f of [0.3, 0.62, 0.88]) {
                        const nx = sx + 14 * f;
                        const ny = len * f;
                        target.beginPath();
                        target.moveTo(nx - 3.5, ny - 0.5);
                        target.lineTo(nx + 3.5, ny + 0.5);
                        target.stroke();
                    }
                }
                // Sharp pointed translucent jade-glass bamboo leaves
                const leaves = [
                    [24, 38, 34, 0.62],
                    [26, 42, 28, 0.98],
                    [32, 76, 36, 0.45],
                    [34, 80, 26, 0.86],
                    [48, 56, 30, 0.52],
                    [49, 60, 24, 0.95]
                ];
                for (const [lx, ly, lr, ang] of leaves) {
                    target.save();
                    target.translate(lx, ly);
                    target.rotate(ang + Math.sin(tSec * 1.2 + ly * 0.05) * 0.05);
                    target.beginPath();
                    target.moveTo(0, 0);
                    target.quadraticCurveTo(lr * 0.45, -lr * 0.16, lr, 0);
                    target.quadraticCurveTo(lr * 0.45, lr * 0.16, 0, 0);
                    target.closePath();
                    target.fillStyle = `rgba(${rgbStr(jadeRgb)}, ${(a * 0.44).toFixed(3)})`;
                    target.fill();
                    target.strokeStyle = `rgba(${rgbStr(jadeRgb)}, ${(a * 0.72).toFixed(3)})`;
                    target.lineWidth = 0.75;
                    target.stroke();
                    target.restore();
                }
                target.restore();
            };
            drawBambooCluster(W - 10, 0, -1);
            drawBambooCluster(10, 0, 1);
            // Subtle translucent Chinese water-wave (水波纹) concentric arcs in lower-left corner
            target.lineWidth = 1.05;
            for (let i = 0; i < 4; i++) {
                const wr = 26 + i * 16;
                target.beginPath();
                target.arc(22, H - 12, wr, -Math.PI * 0.48, -Math.PI * 0.04);
                target.strokeStyle = `rgba(${rgbStr(jadeRgb)}, ${(a * (0.62 - i * 0.12)).toFixed(3)})`;
                target.stroke();
            }
        }
        else if (effect === "star_river" || effect === "magpie_bridge") {
            // 七夕 · 星河乞巧: Graceful diagonal celestial silver-violet ribbon arc + minimalist twin-wing magpie glints
            const starRgb = isLight ? { r: 124, g: 94, b: 196 } : { r: 204, g: 192, b: 248 };
            const cyanRgb = isLight ? { r: 56, g: 148, b: 186 } : { r: 168, g: 228, b: 248 };
            target.save();
            const grad = target.createLinearGradient(W - 220, 18, W - 12, 118);
            grad.addColorStop(0, `rgba(${rgbStr(starRgb)}, 0)`);
            grad.addColorStop(0.5, `rgba(${rgbStr(starRgb)}, ${(a * 0.65).toFixed(3)})`);
            grad.addColorStop(1, `rgba(${rgbStr(cyanRgb)}, ${(a * 0.28).toFixed(3)})`);
            target.strokeStyle = grad;
            target.lineWidth = 2.0;
            target.beginPath();
            target.moveTo(W - 210, 20);
            target.quadraticCurveTo(W - 108, 44, W - 12, 112);
            target.stroke();
            target.lineWidth = 0.9;
            target.beginPath();
            target.moveTo(W - 196, 30);
            target.quadraticCurveTo(W - 102, 54, W - 16, 124);
            target.stroke();
            // Delicate minimalist twin-wing magpie glints along the bridge
            for (const [mx, my, ms, ph] of [[W - 134, 42, 10, 0], [W - 86, 64, 8.5, 1.4], [W - 52, 86, 7, 2.6]]) {
                const flap = Math.sin(tSec * 2.2 + ph) * 2.4;
                target.beginPath();
                target.moveTo(mx - ms, my - flap);
                target.quadraticCurveTo(mx - ms * 0.35, my - ms * 0.45, mx, my);
                target.quadraticCurveTo(mx + ms * 0.35, my - ms * 0.45, mx + ms, my - flap);
                target.strokeStyle = `rgba(${rgbStr(starRgb)}, ${(a * 0.85).toFixed(3)})`;
                target.lineWidth = 1.15;
                target.stroke();
            }
            target.restore();
        }
        else if (effect === "willow_rain") {
            // 清明 · 烟雨拂柳: Slender swaying willow strands with pointed celadon-glass leaves
            const willowRgb = isLight ? { r: 36, g: 138, b: 112 } : { r: 146, g: 218, b: 196 };
            const drawWillowStrand = (sx, len, phaseOffset) => {
                const sway = Math.sin(tSec * 0.9 + phaseOffset) * 14;
                target.beginPath();
                target.moveTo(sx, 0);
                target.quadraticCurveTo(sx + sway * 0.45, len * 0.52, sx + sway, len);
                target.strokeStyle = `rgba(${rgbStr(willowRgb)}, ${(a * 0.62).toFixed(3)})`;
                target.lineWidth = 1.05;
                target.stroke();
                // Pointed willow leaves along strand
                for (let k = 1; k <= 5; k++) {
                    const f = k / 5.5;
                    const lx = sx + sway * f * f;
                    const ly = len * f;
                    const dir = k % 2 === 0 ? 1 : -1;
                    target.save();
                    target.translate(lx, ly);
                    target.rotate(dir * 0.55 + sway * 0.012);
                    target.beginPath();
                    target.moveTo(0, 0);
                    target.quadraticCurveTo(dir * 6, 4, dir * 13, 12);
                    target.quadraticCurveTo(dir * 4, 8, 0, 0);
                    target.fillStyle = `rgba(${rgbStr(willowRgb)}, ${(a * 0.46).toFixed(3)})`;
                    target.fill();
                    target.restore();
                }
            };
            drawWillowStrand(W - 34, 134, 0);
            drawWillowStrand(W - 62, 108, 0.9);
            drawWillowStrand(W - 88, 86, 1.8);
            drawWillowStrand(36, 118, 1.2);
            drawWillowStrand(62, 92, 2.3);
        }
        else if (effect === "autumn_chrysanthemum") {
            // 重阳 · 登高赏菊: Refined fine-line工笔 chrysanthemum in top-right corner
            const cx = W - 64;
            const cy = 62;
            const petalCount = 16;
            const sway = Math.sin(tSec * 0.65) * 0.03;
            target.save();
            target.translate(cx, cy);
            target.rotate(sway);
            // Slender ink-wash stem to top-right edge
            target.beginPath();
            target.moveTo(10, -8);
            target.quadraticCurveTo(38, -28, 66, -54);
            target.strokeStyle = `rgba(${rgbStr(inkRgb)}, ${(a * 0.55).toFixed(3)})`;
            target.lineWidth = 1.4;
            target.stroke();
            // Layered fine-line chrysanthemum petals
            for (let layer = 0; layer < 2; layer++) {
                const count = layer === 0 ? petalCount : 12;
                const len = layer === 0 ? 34 : 22;
                const col = layer === 0 ? goldRgb : eff2;
                for (let i = 0; i < count; i++) {
                    const ang = (Math.PI * 2 * i) / count + layer * 0.2;
                    target.save();
                    target.rotate(ang);
                    target.beginPath();
                    target.moveTo(0, -4);
                    target.bezierCurveTo(3.8, -len * 0.45, 3.2, -len * 0.92, 0, -len);
                    target.bezierCurveTo(-3.2, -len * 0.92, -3.8, -len * 0.45, 0, -4);
                    target.fillStyle = `rgba(${rgbStr(col)}, ${(a * (layer === 0 ? 0.28 : 0.42)).toFixed(3)})`;
                    target.fill();
                    target.strokeStyle = `rgba(${rgbStr(col)}, ${(a * 0.72).toFixed(3)})`;
                    target.lineWidth = 0.8;
                    target.stroke();
                    target.restore();
                }
            }
            // Warm golden heart
            target.beginPath();
            target.arc(0, 0, 5.5, 0, Math.PI * 2);
            target.fillStyle = `rgba(${rgbStr(goldRgb)}, ${(a * 0.85).toFixed(3)})`;
            target.fill();
            target.restore();
        }
        else if (effect === "christmas_snow" || effect === "snow_stars") {
            // Delicate geometric 6-axis frost crystal geometry in upper-right corner
            const cx = W - 64;
            const cy = 64;
            const R = 40;
            target.translate(cx, cy);
            target.rotate(tSec * 0.04);
            target.strokeStyle = `rgba(${rgbStr(eff1)}, ${(a * 0.72).toFixed(3)})`;
            target.lineWidth = 1.2;
            for (let k = 0; k < 6; k++) {
                const ang = (Math.PI / 3) * k;
                const cos = Math.cos(ang);
                const sin = Math.sin(ang);
                target.beginPath();
                target.moveTo(cos * 6, sin * 6);
                target.lineTo(cos * R, sin * R);
                const m1 = R * 0.56;
                const b1 = 9;
                target.moveTo(cos * m1, sin * m1);
                target.lineTo(cos * m1 + Math.cos(ang + 0.72) * b1, sin * m1 + Math.sin(ang + 0.72) * b1);
                target.moveTo(cos * m1, sin * m1);
                target.lineTo(cos * m1 + Math.cos(ang - 0.72) * b1, sin * m1 + Math.sin(ang - 0.72) * b1);
                target.stroke();
            }
        }
        else {
            // Default (fireworks_confetti / sakura_blizzard / etc.): refined corner hairline arcs
            const cx = W - 56;
            const cy = 56;
            target.lineWidth = 1.15;
            target.strokeStyle = `rgba(${rgbStr(eff1)}, ${(a * 0.65).toFixed(3)})`;
            target.beginPath();
            target.arc(cx, cy, 32, Math.PI * 0.45, Math.PI * 1.25);
            target.stroke();
            target.strokeStyle = `rgba(${rgbStr(eff2)}, ${(a * 0.52).toFixed(3)})`;
            target.beginPath();
            target.arc(cx, cy, 48, Math.PI * 0.6, Math.PI * 1.1);
            target.stroke();
        }
        target.restore();
    };
    const drawCausticRibbon = (target, ribbon, W, H, rgb, alpha) => {
        if (alpha <= 0.002)
            return;
        const baseY = H * ribbon.yFrac;
        const col = rgbStr(rgb);
        target.save();
        target.beginPath();
        const step = Math.max(28, Math.floor(W / 24));
        for (let x = -step; x <= W + step; x += step) {
            const y = baseY + Math.sin(x * ribbon.freq + ribbon.phase) * ribbon.amp
                + Math.cos(x * ribbon.freq * 0.55 - ribbon.phase * 0.7) * (ribbon.amp * 0.45);
            if (x === -step)
                target.moveTo(x, y);
            else
                target.lineTo(x, y);
        }
        const grad = target.createLinearGradient(0, baseY - ribbon.thickness, 0, baseY + ribbon.thickness);
        grad.addColorStop(0, `rgba(${col}, 0)`);
        grad.addColorStop(0.5, `rgba(${col}, ${alpha.toFixed(3)})`);
        grad.addColorStop(1, `rgba(${col}, 0)`);
        target.strokeStyle = grad;
        target.lineWidth = ribbon.thickness;
        target.lineCap = "round";
        target.stroke();
        // Fine specular filament along the center of the caustic
        target.strokeStyle = `rgba(255, 255, 255, ${(alpha * 0.45).toFixed(3)})`;
        target.lineWidth = 0.85;
        target.stroke();
        target.restore();
    };
    const draw = (ts) => {
        rafId = 0;
        if (!enabled || document.hidden) {
            return;
        }
        if (ts - lastTs < 15) { // Smooth 60fps optical budget
            rafId = requestAnimationFrame(draw);
            return;
        }
        lastTs = ts;
        ctx.clearRect(0, 0, w, h);
        const isLight = document.documentElement.getAttribute("data-mode") === "light";
        const bgAlphaScale = isLight ? 0.68 : 1;
        // 1. Seasonal ambient particles on background #ambientCanvas
        for (let i = 0; i < particles.length; i++) {
            const p = particles[i];
            p.phase += 0.018;
            p.rot += p.vrot;
            p.x += p.vx + Math.sin(p.phase) * (season === "summer" ? 0.3 : 0.24);
            p.y += p.vy;
            if (p.y > h + 24) {
                p.y = -16;
                p.x = Math.random() * w;
            }
            else if (p.y < -24) {
                p.y = h + 16;
                p.x = Math.random() * w;
            }
            if (p.x < -24)
                p.x = w + 16;
            if (p.x > w + 24)
                p.x = -16;
            const twinkle = 0.72 + 0.28 * Math.sin(p.phase * 1.4);
            const a = p.alpha * twinkle * bgAlphaScale;
            if (season === "spring") {
                const cols = isLight ? ["219, 39, 119", "244, 114, 182", "251, 113, 133"] : ["249, 168, 212", "244, 114, 182", "253, 164, 175"];
                drawPetalOn(ctx, p.x, p.y, p.r, p.rot, `rgba(${cols[p.variant]}, ${a.toFixed(3)})`);
            }
            else if (season === "summer") {
                const glowCol = isLight ? "13, 148, 136" : "167, 243, 208";
                const grad = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, p.r * 2.8);
                grad.addColorStop(0, `rgba(${glowCol}, ${(a * 0.95).toFixed(3)})`);
                grad.addColorStop(1, `rgba(${glowCol}, 0)`);
                ctx.beginPath();
                ctx.arc(p.x, p.y, p.r * 2.8, 0, Math.PI * 2);
                ctx.fillStyle = grad;
                ctx.fill();
            }
            else if (season === "autumn") {
                const cols = isLight ? ["234, 88, 12", "217, 119, 6", "194, 65, 12"] : ["251, 146, 60", "251, 191, 36", "248, 113, 113"];
                drawLeafOn(ctx, p.x, p.y, p.r, p.rot, `rgba(${cols[p.variant]}, ${a.toFixed(3)})`);
            }
            else {
                const snowCol = isLight ? "59, 130, 246" : "226, 232, 240";
                drawSnowflakeOn(ctx, p.x, p.y, p.r, p.rot, `rgba(${snowCol}, ${a.toFixed(3)})`, 1, false);
            }
        }
        rafId = requestAnimationFrame(draw);
    };
    // 2. Dedicated Golden-Point lifecycle loop for #festivalOverlayCanvas
    //    0.8s gentle fade-in -> 12s calm display (0 = continuous) -> 1.8s graceful dissolve -> clear & stop RAF
    const drawFestival = (ts) => {
        festRafId = 0;
        if (!fctx)
            return;
        if (!enabled || document.hidden || !festivalEffect || festivalIntensity === "off" || festLifecycleDone) {
            if (!enabled || !festivalEffect || festivalIntensity === "off" || festLifecycleDone) {
                fctx.clearRect(0, 0, w, h);
            }
            return;
        }
        if (ts - festLastTs < 15) {
            festRafId = requestAnimationFrame(drawFestival);
            return;
        }
        festLastTs = ts;
        fctx.clearRect(0, 0, w, h);
        if (festStartTs <= 0)
            festStartTs = ts;
        const elapsed = Math.max(0, ts - festStartTs);
        let lifecycleAlpha = 1;
        if (elapsed < FEST_FADE_IN_MS) {
            const p = elapsed / FEST_FADE_IN_MS;
            lifecycleAlpha = p * p * (3 - 2 * p); // smoothstep 0 -> 1
        }
        else if (festivalDurationSec > 0) {
            const holdMs = festivalDurationSec * 1000;
            const fadeOutStart = FEST_FADE_IN_MS + holdMs;
            const totalMs = fadeOutStart + FEST_FADE_OUT_MS;
            if (elapsed >= totalMs) {
                festLifecycleDone = true;
                fctx.clearRect(0, 0, w, h);
                return; // Stop overlay RAF loop cleanly (zero idle GPU/CPU cost)
            }
            if (elapsed > fadeOutStart) {
                const p = (elapsed - fadeOutStart) / FEST_FADE_OUT_MS;
                lifecycleAlpha = 1 - p * p * (3 - 2 * p); // smoothstep 1 -> 0
            }
        }
        const isLight = document.documentElement.getAttribute("data-mode") === "light";
        const intensityAlpha = (festivalIntensity === "preheat" ? 0.72 : 1.0) * lifecycleAlpha;
        const modeScale = isLight ? 1.55 : 1.42;
        const themeRgb = getActiveThemeRgb();
        const tSec = ts * 0.001;
        const entranceProgress = entranceStartTs > 0 ? Math.min(1, Math.max(0, (ts - entranceStartTs) / 1400)) : 1;
        const sweepC1 = themeRgb.accent1;
        const sweepC2 = themeRgb.accent2;
        const harmonize = (culturalRgb, blendWithTheme = 0.36, useSecondary = false) => mixRgb(culturalRgb, useSecondary ? themeRgb.accent2 : themeRgb.accent1, blendWithTheme);
        if (festivalEffect === "plum_snow" || festivalEffect === "plum_branch") {
            const pearlRose = harmonize({ r: 226, g: 184, b: 196 }, 0.34);
            const frostedIce = harmonize({ r: 204, g: 224, b: 244 }, 0.42, true);
            const veilR = Math.min(w, h) * 0.44;
            drawLightVeil(fctx, w * 0.96, h * 0.06, veilR, pearlRose, (isLight ? 0.07 : 0.10) * intensityAlpha);
            drawLightVeil(fctx, w * 0.04, h * 0.92, veilR * 0.9, frostedIce, (isLight ? 0.06 : 0.09) * intensityAlpha);
        }
        else if (festivalEffect === "lantern_fireworks" || festivalEffect === "palace_lantern" || festivalEffect === "lanterns") {
            const champagne = harmonize({ r: 238, g: 204, b: 142 }, 0.24);
            const softVermilion = harmonize({ r: 218, g: 122, b: 112 }, 0.30, true);
            const veilR = Math.min(w, h) * 0.42;
            drawLightVeil(fctx, w * 0.05, h * 0.05, veilR, softVermilion, (isLight ? 0.07 : 0.11) * intensityAlpha);
            drawLightVeil(fctx, w * 0.95, h * 0.06, veilR, champagne, (isLight ? 0.08 : 0.12) * intensityAlpha);
        }
        else if (festivalEffect === "sky_lanterns" || festivalEffect === "kongming_lantern") {
            const warmAmber = harmonize({ r: 236, g: 184, b: 118 }, 0.24);
            const candleGold = harmonize({ r: 244, g: 214, b: 158 }, 0.22, true);
            const veilR = Math.min(w, h) * 0.40;
            drawLightVeil(fctx, w * 0.03, h * 0.78, veilR, warmAmber, (isLight ? 0.06 : 0.10) * intensityAlpha);
            drawLightVeil(fctx, w * 0.97, h * 0.72, veilR, candleGold, (isLight ? 0.06 : 0.10) * intensityAlpha);
            for (let i = 0; i < festParticles.length; i++) {
                const p = festParticles[i];
                p.phase += 0.015;
                p.x += p.vx + Math.sin(p.phase) * 0.14;
                p.y += p.vy;
                if (p.y < -48) {
                    p.y = h + 42;
                    p.x = pickEdgeX(w, 0.18);
                }
                const pw = peripheryWeight(p.x, p.y, w, h);
                const shimmer = 0.82 + 0.18 * Math.sin(p.phase * 1.9);
                const a = p.alpha * shimmer * pw * intensityAlpha * (isLight ? 1.0 : 1.08);
                drawKongmingLantern(fctx, p.x, p.y, p.r, Math.sin(p.phase), warmAmber, candleGold, a, isLight);
            }
        }
        else if (festivalEffect === "bamboo_waves") {
            const jadeMist = harmonize({ r: 126, g: 204, b: 182 }, 0.34);
            const celadon = harmonize({ r: 152, g: 216, b: 204 }, 0.38, true);
            const palette = [jadeMist, celadon];
            const veilR = Math.min(w, h) * 0.42;
            drawLightVeil(fctx, w * 0.06, h * 0.10, veilR, jadeMist, (isLight ? 0.06 : 0.09) * intensityAlpha);
            drawLightVeil(fctx, w * 0.94, h * 0.88, veilR, celadon, (isLight ? 0.06 : 0.09) * intensityAlpha);
            for (let i = 0; i < festParticles.length; i++) {
                const p = festParticles[i];
                p.phase += p.speed;
                const col = palette[p.variant % 2];
                drawCausticRibbon(fctx, p, w, h, col, p.alpha * intensityAlpha * modeScale);
            }
        }
        else if (festivalEffect === "osmanthus_moon" || festivalEffect === "full_moon_osmanthus") {
            const moonPearl = harmonize({ r: 244, g: 238, b: 222 }, 0.22);
            const champagneGold = harmonize({ r: 234, g: 204, b: 146 }, 0.28, true);
            const mx = w - Math.min(96, w * 0.08);
            const my = Math.min(92, h * 0.11);
            const haloR = Math.min(w, h) * 0.38;
            drawLightVeil(fctx, mx, my, haloR, moonPearl, (isLight ? 0.10 : 0.15) * intensityAlpha);
            drawLightVeil(fctx, mx, my, haloR * 0.34, champagneGold, (isLight ? 0.08 : 0.13) * intensityAlpha);
            for (let i = 0; i < festParticles.length; i++) {
                const p = festParticles[i];
                p.phase += 0.016;
                p.rot += p.vrot;
                p.x += p.vx + Math.sin(p.phase) * 0.14;
                p.y += p.vy;
                if (p.y > h + 20) {
                    p.y = -14;
                    p.x = pickEdgeX(w, 0.25);
                }
                if (p.x < -20)
                    p.x = w + 14;
                const pw = peripheryWeight(p.x, p.y, w, h);
                const shimmer = 0.78 + 0.22 * Math.sin(p.phase * 1.9);
                const a = p.alpha * shimmer * pw * intensityAlpha;
                drawOsmanthusBlossom(fctx, p.x, p.y, p.r, p.rot, champagneGold, a, isLight);
            }
        }
        else if (festivalEffect === "star_river" || festivalEffect === "magpie_bridge") {
            const lavender = harmonize({ r: 192, g: 178, b: 238 }, 0.36);
            const iceCyan = harmonize({ r: 164, g: 222, b: 238 }, 0.38, true);
            const veilR = Math.min(w, h) * 0.42;
            drawLightVeil(fctx, w * 0.92, h * 0.08, veilR, lavender, (isLight ? 0.07 : 0.11) * intensityAlpha);
            drawLightVeil(fctx, w * 0.08, h * 0.88, veilR, iceCyan, (isLight ? 0.06 : 0.09) * intensityAlpha);
        }
        else if (festivalEffect === "willow_rain") {
            const celadon = harmonize({ r: 146, g: 206, b: 188 }, 0.36);
            const mistBlue = harmonize({ r: 162, g: 206, b: 232 }, 0.42, true);
            const palette = [celadon, mistBlue, celadon];
            const veilR = Math.min(w, h) * 0.42;
            drawLightVeil(fctx, w * 0.05, h * 0.08, veilR, mistBlue, (isLight ? 0.06 : 0.09) * intensityAlpha);
            drawLightVeil(fctx, w * 0.95, h * 0.90, veilR, celadon, (isLight ? 0.06 : 0.09) * intensityAlpha);
            for (let i = 0; i < festParticles.length; i++) {
                const p = festParticles[i];
                p.phase += 0.016;
                p.x += p.vx;
                p.y += p.vy;
                if (p.y > h + 32) {
                    p.y = -24;
                    p.x = pickEdgeX(w, 0.25);
                }
                const pw = peripheryWeight(p.x, p.y, w, h);
                const a = p.alpha * pw * intensityAlpha * modeScale;
                const col = palette[p.variant % palette.length];
                const g = fctx.createLinearGradient(p.x, p.y, p.x - p.r * 0.22, p.y + p.r);
                g.addColorStop(0, `rgba(${rgbStr(col)}, 0)`);
                g.addColorStop(0.5, `rgba(${rgbStr(col)}, ${a.toFixed(3)})`);
                g.addColorStop(1, `rgba(${rgbStr(col)}, 0)`);
                fctx.beginPath();
                fctx.moveTo(p.x, p.y);
                fctx.lineTo(p.x - p.r * 0.22, p.y + p.r);
                fctx.strokeStyle = g;
                fctx.lineWidth = 0.9;
                fctx.lineCap = "round";
                fctx.stroke();
            }
        }
        else {
            const c1 = harmonize({ r: 232, g: 188, b: 138 }, 0.34);
            const c2 = harmonize({ r: 206, g: 224, b: 244 }, 0.38, true);
            const veilR = Math.min(w, h) * 0.42;
            drawLightVeil(fctx, w * 0.95, h * 0.06, veilR, c1, (isLight ? 0.06 : 0.09) * intensityAlpha);
            drawLightVeil(fctx, w * 0.05, h * 0.92, veilR, c2, (isLight ? 0.06 : 0.09) * intensityAlpha);
        }
        // Pure Neo-Chinese Liquid-Glass corner/edge cultural motifs
        drawCornerMotif(fctx, festivalEffect, w, h, sweepC1, sweepC2, intensityAlpha, tSec, isLight);
        // Graceful 1.4s entrance light-sweep on activation / cycle
        if (entranceProgress < 1) {
            drawEntranceSweep(fctx, w, h, sweepC1, sweepC2, entranceProgress, isLight);
        }
        festRafId = requestAnimationFrame(drawFestival);
    };
    const scheduleFrame = () => {
        if (!rafId && enabled && !document.hidden) {
            rafId = requestAnimationFrame(draw);
        }
    };
    const scheduleFestFrame = () => {
        if (!festRafId && enabled && !document.hidden && festivalEffect && festivalIntensity !== "off" && !festLifecycleDone) {
            festRafId = requestAnimationFrame(drawFestival);
        }
    };
    document.addEventListener("visibilitychange", () => {
        if (!document.hidden && enabled) {
            scheduleFrame();
            scheduleFestFrame();
        }
    });
    scheduleFrame();
    scheduleFestFrame();
}
