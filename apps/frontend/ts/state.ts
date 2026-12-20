import type { AudioTrack, Settings, MediaItem, CloudProvider, CloudFile, CloudTransfer, DocSummaryResponse, DocPod, AmbianceResponse } from "./types.js"

type Saved = { [K in keyof Settings]?: Partial<Settings[K]> } & Partial<Settings["appearance"] & Settings["gallery"] & Settings["audio"]>

export const api = window.MomentAPI;
export const DEFAULT_SETTINGS: Settings = {
  appearance: {
    mode: "dark",
    preset: "ocean",
    custom_primary: "#38bdf8",
    custom_secondary: "#6366f1",
    glass: "balanced",
    motion: true,
    nav_flip_motion: true,
    nav_invert_style: "invert-flip",
    auto_season: true,
    festival_celebration: true,
    festival_duration_sec: 12
  },
  gallery: {
    card_min: 216,
    sort: "newest",
    timeline_group: true
  },
  audio: {
    default_volume: 0.85,
    loop: false
  },
  privacy: {
    confirm_delete: true,
    auto_index: true
  },
  ai: {
    enabled: true,
    inference_provider: "python-local",
    python_device: "auto",
    auto_index: true,
    api_base: "",
    api_model: "",
    has_api_key: false
  }
};

export function normalizeHex(val: unknown, fallback: string) {
  if (typeof val === "string") {
    const m = val.trim().match(/^#([0-9a-fA-F]{6})$/);
    if (m) return "#" + m[1].toLowerCase();
  }
  return fallback;
}

export function mergeSettings(raw: Saved & { settings?: Saved }): Settings {
  const src = (raw && typeof raw === "object") ? (raw.settings && typeof raw.settings === "object" ? raw.settings : raw) : {};
  const appSrc = src.appearance || {};
  const galSrc = src.gallery || {};
  const audSrc = src.audio || {};
  const prvSrc = src.privacy || {};
  let preset = appSrc.preset || src.preset || DEFAULT_SETTINGS.appearance.preset;
  if (preset === "forest" || preset === "pine") preset = "grove";
  if (preset === "aurora") preset = "iris";
  if (preset === "amber") preset = "ember";
  if (!["classic", "rose", "grove", "ocean", "ember", "iris", "custom"].includes(preset)) {
    preset = DEFAULT_SETTINGS.appearance.preset;
  }
  const custom_primary = normalizeHex(
    appSrc.custom_primary || src.custom_primary,
    DEFAULT_SETTINGS.appearance.custom_primary
  );
  const custom_secondary = normalizeHex(
    appSrc.custom_secondary || src.custom_secondary,
    DEFAULT_SETTINGS.appearance.custom_secondary
  );
  const mode = (appSrc.mode || src.mode) === "light" ? "light" : "dark";
  const glassRaw = appSrc.glass || src.glass || DEFAULT_SETTINGS.appearance.glass;
  const glass = ["clear", "balanced", "frosted"].includes(glassRaw) ? glassRaw : "balanced";
  const motion = appSrc.motion !== undefined ? Boolean(appSrc.motion) : (src.motion !== undefined ? Boolean(src.motion) : DEFAULT_SETTINGS.appearance.motion);
  const nav_flip_motion = appSrc.nav_flip_motion !== undefined ? Boolean(appSrc.nav_flip_motion) : (src.nav_flip_motion !== undefined ? Boolean(src.nav_flip_motion) : DEFAULT_SETTINGS.appearance.nav_flip_motion);
  const navStyleRaw = appSrc.nav_invert_style || src.nav_invert_style || DEFAULT_SETTINGS.appearance.nav_invert_style;
  const nav_invert_style = ["invert-flip", "flip", "subtle"].includes(navStyleRaw) ? navStyleRaw : "invert-flip";
  const auto_season = appSrc.auto_season !== undefined ? Boolean(appSrc.auto_season) : (src.auto_season !== undefined ? Boolean(src.auto_season) : DEFAULT_SETTINGS.appearance.auto_season);
  const festival_celebration = appSrc.festival_celebration !== undefined ? Boolean(appSrc.festival_celebration) : (src.festival_celebration !== undefined ? Boolean(src.festival_celebration) : DEFAULT_SETTINGS.appearance.festival_celebration);
  const festDurRaw = Number(appSrc.festival_duration_sec ?? src.festival_duration_sec ?? DEFAULT_SETTINGS.appearance.festival_duration_sec);
  const festival_duration_sec = Number.isFinite(festDurRaw) ? Math.max(0, Math.min(120, Math.round(festDurRaw))) : 12;
  const cardMinRaw = Number(galSrc.card_min ?? src.card_min ?? DEFAULT_SETTINGS.gallery.card_min);
  const card_min = Math.max(168, Math.min(280, Number.isFinite(cardMinRaw) ? Math.round(cardMinRaw) : 216));
  const sortRaw = galSrc.sort || src.sort || DEFAULT_SETTINGS.gallery.sort;
  const sort = ["newest", "oldest", "name"].includes(sortRaw) ? sortRaw : "newest";
  const timeline_group = galSrc.timeline_group !== undefined ? Boolean(galSrc.timeline_group) : DEFAULT_SETTINGS.gallery.timeline_group;
  const volRaw = Number(audSrc.default_volume ?? src.default_volume ?? DEFAULT_SETTINGS.audio.default_volume);
  const default_volume = Math.max(0, Math.min(1, Number.isFinite(volRaw) ? volRaw : 0.85));
  const loop = audSrc.loop !== undefined ? Boolean(audSrc.loop) : DEFAULT_SETTINGS.audio.loop;
  const confirm_delete = prvSrc.confirm_delete !== undefined ? Boolean(prvSrc.confirm_delete) : DEFAULT_SETTINGS.privacy.confirm_delete;
  const auto_index = prvSrc.auto_index !== undefined ? Boolean(prvSrc.auto_index) : DEFAULT_SETTINGS.privacy.auto_index;
  const aiSrc = src.ai || {};
  const ai_enabled = aiSrc.enabled !== undefined ? Boolean(aiSrc.enabled) : DEFAULT_SETTINGS.ai.enabled;
  const provRaw = aiSrc.inference_provider || DEFAULT_SETTINGS.ai.inference_provider;
  const inference_provider = ["python-local", "openai-compatible", "hybrid"].includes(provRaw) ? provRaw : "python-local";
  const devRaw = aiSrc.python_device || DEFAULT_SETTINGS.ai.python_device;
  const python_device = ["auto", "cpu", "gpu"].includes(devRaw) ? devRaw : "auto";
  const ai_auto_index = aiSrc.auto_index !== undefined ? Boolean(aiSrc.auto_index) : DEFAULT_SETTINGS.ai.auto_index;
  const api_base = typeof aiSrc.api_base === "string" ? aiSrc.api_base.trim() : "";
  const api_model = typeof aiSrc.api_model === "string" ? aiSrc.api_model.trim() : "";
  const has_api_key = Boolean(aiSrc.has_api_key);
  return {
    appearance: { mode, preset, custom_primary, custom_secondary, glass, motion, nav_flip_motion, nav_invert_style, auto_season, festival_celebration, festival_duration_sec },
    gallery: { card_min, sort, timeline_group },
    audio: { default_volume, loop },
    privacy: { confirm_delete, auto_index },
    ai: { enabled: ai_enabled, inference_provider, python_device, auto_index: ai_auto_index, api_base, api_model, has_api_key }
  };
}

function loadLocalSettings() {
  try {
    const saved = localStorage.getItem("moment_settings_v1");
    if (saved) return mergeSettings(JSON.parse(saved));
  } catch (_) {
  }
  return mergeSettings({
    appearance: {
      mode: localStorage.getItem("moment_mode") || "dark",
      preset: localStorage.getItem("moment_preset") || "ocean",
      custom_primary: localStorage.getItem("moment_custom_primary") || "#38bdf8",
      custom_secondary: localStorage.getItem("moment_custom_secondary") || "#6366f1",
      glass: localStorage.getItem("moment_glass") || "balanced",
      motion: localStorage.getItem("moment_motion") !== "off",
      nav_flip_motion: localStorage.getItem("moment_nav_flip_motion") !== "off",
      nav_invert_style: localStorage.getItem("moment_nav_invert_style") || "invert-flip",
      auto_season: localStorage.getItem("moment_auto_season") !== "off",
      festival_celebration: localStorage.getItem("moment_festival_celebration") !== "off"
    },
    gallery: {
      card_min: parseInt(localStorage.getItem("moment_card_min") || "216", 10) || 216,
      sort: "newest",
      timeline_group: true
    }
  });
}

export function saveLocalSettings(settings: Settings) {
  try {
    localStorage.setItem("moment_settings_v1", JSON.stringify(settings));
    localStorage.setItem("moment_mode", settings.appearance.mode);
    localStorage.setItem("moment_preset", settings.appearance.preset);
    localStorage.setItem("moment_custom_primary", settings.appearance.custom_primary);
    localStorage.setItem("moment_custom_secondary", settings.appearance.custom_secondary);
    localStorage.setItem("moment_glass", settings.appearance.glass);
    localStorage.setItem("moment_motion", settings.appearance.motion ? "on" : "off");
    localStorage.setItem("moment_nav_flip_motion", settings.appearance.nav_flip_motion ? "on" : "off");
    localStorage.setItem("moment_nav_invert_style", settings.appearance.nav_invert_style || "invert-flip");
    localStorage.setItem("moment_auto_season", settings.appearance.auto_season ? "on" : "off");
    localStorage.setItem("moment_festival_celebration", settings.appearance.festival_celebration ? "on" : "off");
    localStorage.setItem("moment_card_min", String(settings.gallery.card_min));
  } catch (_) {
  }
}

const initialSettings = loadLocalSettings();

export const state = {
  view: "all",
  query: "",
  sort: initialSettings.gallery.sort,
  tagId: null as string | null,
  docFormatFilter: "",
  docCustomCategoryFilter: "",
  docSummary: null as DocSummaryResponse|null,
  docLibraryPods: null as DocPod[]|null,
  docSelectedIds: [] as MediaItem["id"][],
  items: [] as MediaItem[],
  tags: [] as {id: string; name: string; color: string; count: number}[],
  music: [] as MediaItem[],
  trash: [] as MediaItem[],
  currentTrack: null as MediaItem | null,
  audioTracks: [] as AudioTrack[],
  audioMode: "mix",
  aiOutput: "",
  lastPerf: null,
  summaryCounts: {} as Record<string,number>,
  settingsTab: "appearance",
  settings: initialSettings,
  cardMin: initialSettings.gallery.card_min,
  lightboxItem: null as MediaItem | null,
  inspectorOpen: false,
  spotlightIndex: 0,
  spotlightFlat: [],
  ambiance: null as AmbianceResponse|null,
  festivalDismissedKey: null as string | null,
  festivalPreview: false,
  festivalPreviewIndex: 0,
  viewSwitchSeq: 0,
  viewCache: Object.create(null),
  lastSummaryAt: 0,
  lastTagsAt: 0,
  cloudProviders: [] as CloudProvider[],
  cloudSelectedProvider: "baidu",
  cloudFiles: [] as CloudFile[],
  cloudSelectedFiles: [] as string[],
  cloudTransfers: [] as CloudTransfer[]
};

export function invalidateViewCache() {
  state.viewCache = Object.create(null);
  state.lastTagsAt = 0;
}

export const VIEW_TITLES = {
  all: "所有回忆",
  image: "图片",
  video: "视频",
  document: "文档",
  favorite: "收藏",
  music: "音乐频道",
  ai: "智能分析与健康中心",
  cloud: "云空间",
  trash: "最近删除",
  settings: "设置"
};

export const $ = <T extends HTMLElement = HTMLElement>(id: string) => document.getElementById(id) as T | null;
