export type TrackId = "V2" | "V1" | "A1" | "T1";
export type TrackKind = "video" | "audio" | "text";
export type FilterPreset = "none" | "cinematic" | "bw" | "warm" | "vivid";

export interface MomentApiClient {
  root: string;
  token?: string;
  get<T = unknown>(path: string): Promise<T>;
  post<T = unknown>(path: string, body?: unknown): Promise<T>;
  fileUrl(file: string): string;
  thumbUrl(file: string, width?: number): string;
}

export interface LibraryMediaItem {
  id?: string | number;
  name?: string;
  title?: string;
  filename?: string;
  path?: string;
  full_path?: string;
  rel_path?: string;
  file?: string;
  kind?: string;
  duration?: number;
  width?: number;
  height?: number;
}

export interface BaseClip {
  id: string;
  track_id: TrackId;
  name: string;
  start_sec: number;
  in_sec: number;
  out_sec: number;
}

export interface VideoClip extends BaseClip {
  kind: "video";
  path: string;
  rel_path: string;
  source_duration: number;
  volume: number;
  opacity: number;
  filter: FilterPreset;
}

export interface AudioClip extends BaseClip {
  kind: "audio";
  path: string;
  rel_path: string;
  source_duration: number;
  volume: number;
}

export interface TextClip extends BaseClip {
  kind: "text";
  text: string;
  font_size: number;
  color: string;
}

export type TimelineClip = VideoClip | AudioClip | TextClip;

export interface TimelineTrack {
  id: TrackId;
  name: string;
  kind: TrackKind;
  muted: boolean;
  clips: TimelineClip[];
}

export interface TimelineProject {
  id: string;
  title: string;
  fps: number;
  width: number;
  height: number;
  tracks: TimelineTrack[];
  updated_at?: string;
}

export interface ProbeResponse {
  ok: boolean;
  duration?: number;
  width?: number;
  height?: number;
  fps?: number;
  has_audio?: boolean;
}

export interface SaveProjectResponse {
  ok: boolean;
  id?: string;
  saved_at?: string;
}

export interface ListProjectsResponse {
  ok: boolean;
  projects?: TimelineProject[];
}

export interface RenderProjectResponse {
  ok: boolean;
  output_path?: string;
  filename?: string;
  duration?: number;
}

export interface MultiTrackHost {
  api: MomentApiClient;
  items: LibraryMediaItem[];
  musicItems: LibraryMediaItem[];
  toast: (message: string) => void;
  onExportDone?: (result: RenderProjectResponse) => void;
  onExit: () => void;
}

export interface MultiTrackInstance {
  destroy(): void;
  getProject(): TimelineProject;
}

declare global {
  interface Window {
    MomentMultiTrack?: {
      mount(container: HTMLElement, host: MultiTrackHost): MultiTrackInstance;
    };
  }
}

const FILTER_CSS: Record<FilterPreset, string> = {
  none: "none",
  cinematic: "contrast(1.12) saturate(0.88) sepia(0.12)",
  bw: "grayscale(1) contrast(1.15)",
  warm: "sepia(0.28) saturate(1.18) brightness(1.03)",
  vivid: "saturate(1.38) contrast(1.08)"
};

const FILTER_LABELS: Record<FilterPreset, string> = {
  none: "原片",
  cinematic: "电影",
  bw: "黑白",
  warm: "暖调",
  vivid: "鲜明"
};

function uid(prefix: string): string {
  return `${prefix}_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 7)}`;
}

function clamp(val: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, val));
}

function round2(val: number): number {
  return Math.round(val * 100) / 100;
}

function formatTimecode(sec: number): string {
  const s = Math.max(0, Number.isFinite(sec) ? sec : 0);
  const mins = Math.floor(s / 60);
  const rem = s - mins * 60;
  const whole = Math.floor(rem);
  const hundredths = Math.floor((rem - whole) * 100);
  return `${String(mins).padStart(2, "0")}:${String(whole).padStart(2, "0")}.${String(hundredths).padStart(2, "0")}`;
}

function esc(str: string): string {
  return String(str)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function itemPath(item: LibraryMediaItem): string {
  return item.path || item.full_path || item.rel_path || item.file || "";
}

function itemRel(item: LibraryMediaItem): string {
  return item.rel_path || item.file || item.path || "";
}

function itemName(item: LibraryMediaItem): string {
  if (item.title) return item.title;
  if (item.name) return item.name;
  if (item.filename) return item.filename;
  const p = itemPath(item);
  const parts = p.split(/[\\/]/);
  return parts[parts.length - 1] || "未命名素材";
}

function svg(paths: string, size = 15): string {
  return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`;
}

const MT_ICONS = {
  back: () => svg('<polyline points="15 18 9 12 15 6"/><line x1="9" y1="12" x2="21" y2="12"/>', 15),
  save: () => svg('<path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z"/><polyline points="17 21 17 13 7 13 7 21"/><polyline points="7 3 7 8 15 8"/>', 15),
  exportFilm: () => svg('<path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/>', 15),
  play: () => '<svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polygon points="6 4 20 12 6 20 6 4"/></svg>',
  pause: () => svg('<rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/>', 16),
  stop: () => '<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><rect x="5" y="5" width="14" height="14" rx="2"/></svg>',
  scissors: () => svg('<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><line x1="20" y1="4" x2="8.12" y2="15.88"/><line x1="14.47" y1="14.48" x2="20" y2="20"/><line x1="8.12" y1="8.12" x2="12" y2="12"/>', 14),
  trash: () => svg('<polyline points="3 6 5 6 21 6"/><path d="M8 6V4a1.5 1.5 0 0 1 1.5-1.5h5A1.5 1.5 0 0 1 16 4v2"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/>', 14),
  volumeOn: () => svg('<polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><path d="M15.54 8.46a5 5 0 0 1 0 7.07"/><path d="M19.07 4.93a10 10 0 0 1 0 14.14"/>', 14),
  volumeOff: () => svg('<polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><line x1="23" y1="9" x2="17" y2="15"/><line x1="17" y1="9" x2="23" y2="15"/>', 14),
  type: () => svg('<polyline points="4 7 4 4 20 4 20 7"/><line x1="9" y1="20" x2="15" y2="20"/><line x1="12" y1="4" x2="12" y2="20"/>', 14),
  film: () => svg('<rect x="2" y="4" width="20" height="16" rx="2.5"/><line x1="7" y1="4" x2="7" y2="20"/><line x1="17" y1="4" x2="17" y2="20"/><line x1="2" y1="12" x2="22" y2="12"/>', 14),
  music: () => svg('<path d="M9 18V5l12-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="18" cy="16" r="3"/>', 14),
  folder: () => svg('<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/>', 14)
};

function createDefaultProject(): TimelineProject {
  return {
    id: uid("proj"),
    title: "未命名多轨工程",
    fps: 30,
    width: 1920,
    height: 1080,
    tracks: [
      { id: "V2", name: "V2 画中画", kind: "video", muted: false, clips: [] },
      { id: "V1", name: "V1 主视频", kind: "video", muted: false, clips: [] },
      { id: "A1", name: "A1 音频", kind: "audio", muted: false, clips: [] },
      { id: "T1", name: "T1 字幕", kind: "text", muted: false, clips: [] }
    ]
  };
}

class MultiTrackEditor implements MultiTrackInstance {
  private container: HTMLElement;
  private host: MultiTrackHost;
  private project: TimelineProject;
  private selectedClipId: string | null = null;
  private playhead = 0;
  private pxPerSec = 56;
  private isPlaying = false;
  private isRendering = false;
  private rafId: number | null = null;
  private lastTickTs = 0;
  private savedProjects: TimelineProject[] = [];

  private rootEl: HTMLElement;
  private videoV1El!: HTMLVideoElement;
  private videoV2El!: HTMLVideoElement;
  private audioA1El!: HTMLAudioElement;
  private subtitleOverlayEl!: HTMLElement;
  private timecodeEl!: HTMLElement;
  private playBtnEl!: HTMLButtonElement;
  private exportBtnEl!: HTMLButtonElement;
  private inspectorBodyEl!: HTMLElement;
  private timelineScrollEl!: HTMLElement;
  private rulerCanvasEl!: HTMLElement;
  private tracksBodyEl!: HTMLElement;
  private playheadLineEl!: HTMLElement;
  private titleInputEl!: HTMLInputElement;
  private projectSelectEl!: HTMLSelectElement;

  private activeV1Src = "";
  private activeV2Src = "";
  private activeA1Src = "";

  private dragState: {
    mode: "move" | "resize-left" | "resize-right" | "scrub";
    clipId?: string;
    startX: number;
    origStart: number;
    origIn: number;
    origOut: number;
    sourceDur: number;
  } | null = null;

  constructor(container: HTMLElement, host: MultiTrackHost) {
    this.container = container;
    this.host = host;
    this.project = createDefaultProject();
    this.rootEl = document.createElement("div");
    this.rootEl.className = "mt-editor";

    this.buildLayout();
    this.container.innerHTML = "";
    this.container.appendChild(this.rootEl);

    this.bindGlobalEvents();
    this.renderMediaBin();
    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(0, true);
    void this.loadSavedProjects();
  }

  public getProject(): TimelineProject {
    return this.project;
  }

  public destroy(): void {
    this.pause();
    document.removeEventListener("keydown", this.onKeyDown);
    window.removeEventListener("pointermove", this.onPointerMove);
    window.removeEventListener("pointerup", this.onPointerUp);
    this.videoV1El.pause();
    this.videoV2El.pause();
    this.audioA1El.pause();
    this.videoV1El.removeAttribute("src");
    this.videoV2El.removeAttribute("src");
    this.audioA1El.removeAttribute("src");
  }

  private getTrack(id: TrackId): TimelineTrack {
    const found = this.project.tracks.find((t) => t.id === id);
    if (!found) {
      throw new Error(`Track ${id} not found`);
    }
    return found;
  }

  private getTotalDuration(): number {
    let maxEnd = 10;
    for (const track of this.project.tracks) {
      for (const clip of track.clips) {
        const end = clip.start_sec + Math.max(0.2, clip.out_sec - clip.in_sec);
        if (end > maxEnd) maxEnd = end;
      }
    }
    return round2(maxEnd);
  }

  private getClipById(id: string | null): { track: TimelineTrack; clip: TimelineClip } | null {
    if (!id) return null;
    for (const track of this.project.tracks) {
      const clip = track.clips.find((c) => c.id === id);
      if (clip) return { track, clip };
    }
    return null;
  }

  private buildLayout(): void {
    this.rootEl.innerHTML = `
      <header class="mt-header">
        <div class="mt-header-left">
          <button type="button" class="btn mt-btn-back" data-action="exit">
            ${MT_ICONS.back()}
            <span>返回视频库</span>
          </button>
          <input type="text" class="mt-title-input" value="${esc(this.project.title)}" placeholder="输入工程名称" aria-label="工程名称" />
          <select class="mt-project-select" title="加载已保存工程" aria-label="已保存工程">
            <option value="">新建工程</option>
          </select>
        </div>
        <div class="mt-header-right">
          <button type="button" class="btn" data-action="save">
            ${MT_ICONS.save()}
            <span>保存工程</span>
          </button>
          <button type="button" class="btn btn-primary" data-action="export">
            ${MT_ICONS.exportFilm()}
            <span>导出成片</span>
          </button>
        </div>
      </header>

      <section class="mt-upper">
        <aside class="mt-panel mt-bin" aria-label="素材池">
          <div class="mt-panel-head">
            <span class="mt-panel-title">素材池</span>
            <button type="button" class="btn btn-sm" data-action="add-text">
              ${MT_ICONS.type()}
              <span>+ 添加字幕 (T1)</span>
            </button>
          </div>
          <div class="mt-bin-list" data-role="bin-list"></div>
        </aside>

        <div class="mt-panel mt-monitor" aria-label="实时预览">
          <div class="mt-stage">
            <video class="mt-video-v1" playsinline preload="auto"></video>
            <video class="mt-video-v2" playsinline preload="auto"></video>
            <audio class="mt-audio-a1" preload="auto"></audio>
            <div class="mt-subtitle-overlay" data-role="subtitle"></div>
          </div>
          <div class="mt-transport">
            <div class="mt-transport-btns">
              <button type="button" class="btn btn-icon mt-play-btn" data-action="toggle-play" title="播放/暂停 (Space)" aria-label="播放/暂停">
                ${MT_ICONS.play()}
              </button>
              <button type="button" class="btn btn-icon" data-action="stop" title="回到开头" aria-label="回到开头">
                ${MT_ICONS.stop()}
              </button>
            </div>
            <div class="mt-timecode" data-role="timecode">00:00.00 / 00:10.00</div>
            <div class="mt-transport-hint">Space 播放/暂停</div>
          </div>
        </div>

        <aside class="mt-panel mt-inspector" aria-label="片段检查器">
          <div class="mt-panel-head">
            <span class="mt-panel-title">片段属性</span>
          </div>
          <div class="mt-inspector-body" data-role="inspector"></div>
        </aside>
      </section>

      <section class="mt-timeline-panel" aria-label="多轨时间线">
        <div class="mt-timeline-bar">
          <div class="mt-timeline-bar-left">
            <span class="mt-panel-title">多轨时间线</span>
            <button type="button" class="btn btn-sm" data-action="split">
              ${MT_ICONS.scissors()}
              <span>分割</span>
            </button>
            <button type="button" class="btn btn-sm mt-btn-danger" data-action="delete">
              ${MT_ICONS.trash()}
              <span>删除片段</span>
            </button>
          </div>
          <div class="mt-zoom-control">
            <label for="mtZoomSlider">缩放</label>
            <input id="mtZoomSlider" type="range" min="24" max="160" step="4" value="${this.pxPerSec}" />
            <span class="mt-zoom-val" data-role="zoom-val">${this.pxPerSec} px/s</span>
          </div>
        </div>

        <div class="mt-timeline-grid">
          <div class="mt-track-headers" data-role="track-headers"></div>
          <div class="mt-timeline-scroll" data-role="timeline-scroll">
            <div class="mt-ruler" data-role="ruler"></div>
            <div class="mt-tracks-body" data-role="tracks-body"></div>
            <div class="mt-playhead" data-role="playhead">
              <div class="mt-playhead-head"></div>
              <div class="mt-playhead-line"></div>
            </div>
          </div>
        </div>
      </section>
    `;

    this.videoV1El = this.rootEl.querySelector(".mt-video-v1") as HTMLVideoElement;
    this.videoV2El = this.rootEl.querySelector(".mt-video-v2") as HTMLVideoElement;
    this.audioA1El = this.rootEl.querySelector(".mt-audio-a1") as HTMLAudioElement;
    this.subtitleOverlayEl = this.rootEl.querySelector('[data-role="subtitle"]') as HTMLElement;
    this.timecodeEl = this.rootEl.querySelector('[data-role="timecode"]') as HTMLElement;
    this.playBtnEl = this.rootEl.querySelector('[data-action="toggle-play"]') as HTMLButtonElement;
    this.exportBtnEl = this.rootEl.querySelector('[data-action="export"]') as HTMLButtonElement;
    this.inspectorBodyEl = this.rootEl.querySelector('[data-role="inspector"]') as HTMLElement;
    this.timelineScrollEl = this.rootEl.querySelector('[data-role="timeline-scroll"]') as HTMLElement;
    this.rulerCanvasEl = this.rootEl.querySelector('[data-role="ruler"]') as HTMLElement;
    this.tracksBodyEl = this.rootEl.querySelector('[data-role="tracks-body"]') as HTMLElement;
    this.playheadLineEl = this.rootEl.querySelector('[data-role="playhead"]') as HTMLElement;
    this.titleInputEl = this.rootEl.querySelector(".mt-title-input") as HTMLInputElement;
    this.projectSelectEl = this.rootEl.querySelector(".mt-project-select") as HTMLSelectElement;

    this.rootEl.querySelector('[data-action="exit"]')?.addEventListener("click", () => {
      this.destroy();
      this.host.onExit();
    });

    this.titleInputEl.addEventListener("input", () => {
      this.project.title = this.titleInputEl.value.trim() || "未命名多轨工程";
    });

    this.projectSelectEl.addEventListener("change", () => {
      const id = this.projectSelectEl.value;
      if (!id) {
        this.project = createDefaultProject();
      } else {
        const found = this.savedProjects.find((p) => p.id === id);
        if (found) {
          this.project = JSON.parse(JSON.stringify(found)) as TimelineProject;
        }
      }
      this.selectedClipId = null;
      this.playhead = 0;
      this.titleInputEl.value = this.project.title;
      this.renderTimeline();
      this.renderInspector();
      this.syncPreviewAt(0, true);
    });

    this.rootEl.querySelector('[data-action="save"]')?.addEventListener("click", () => {
      void this.saveProject();
    });

    this.exportBtnEl.addEventListener("click", () => {
      void this.renderProject();
    });

    this.rootEl.querySelector('[data-action="add-text"]')?.addEventListener("click", () => {
      this.addTextClip();
    });

    this.playBtnEl.addEventListener("click", () => {
      this.togglePlay();
    });

    this.rootEl.querySelector('[data-action="stop"]')?.addEventListener("click", () => {
      this.pause();
      this.seekTo(0);
    });

    this.rootEl.querySelector('[data-action="split"]')?.addEventListener("click", () => {
      this.splitSelectedClip();
    });

    this.rootEl.querySelector('[data-action="delete"]')?.addEventListener("click", () => {
      this.deleteSelectedClip();
    });

    const zoomSlider = this.rootEl.querySelector("#mtZoomSlider") as HTMLInputElement;
    const zoomVal = this.rootEl.querySelector('[data-role="zoom-val"]') as HTMLElement;
    zoomSlider.addEventListener("input", () => {
      this.pxPerSec = Number(zoomSlider.value) || 56;
      zoomVal.textContent = `${this.pxPerSec} px/s`;
      this.renderTimeline();
    });

    this.rulerCanvasEl.addEventListener("pointerdown", (e: PointerEvent) => {
      this.scrubFromPointer(e);
      this.dragState = {
        mode: "scrub",
        startX: e.clientX,
        origStart: this.playhead,
        origIn: 0,
        origOut: 0,
        sourceDur: 0
      };
    });
  }

  private bindGlobalEvents(): void {
    document.addEventListener("keydown", this.onKeyDown);
    window.addEventListener("pointermove", this.onPointerMove);
    window.addEventListener("pointerup", this.onPointerUp);
  }

  private onKeyDown = (e: KeyboardEvent): void => {
    const target = e.target as HTMLElement | null;
    if (target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.tagName === "SELECT")) {
      return;
    }
    if (e.code === "Space") {
      e.preventDefault();
      this.togglePlay();
    } else if (e.key === "Delete" || e.key === "Backspace") {
      if (this.selectedClipId) {
        e.preventDefault();
        this.deleteSelectedClip();
      }
    }
  };

  private onPointerMove = (e: PointerEvent): void => {
    if (!this.dragState) return;
    if (this.dragState.mode === "scrub") {
      this.scrubFromPointer(e);
      return;
    }
    const found = this.getClipById(this.dragState.clipId ?? null);
    if (!found) return;
    const dxSec = (e.clientX - this.dragState.startX) / this.pxPerSec;
    const { clip } = found;

    if (this.dragState.mode === "move") {
      clip.start_sec = round2(Math.max(0, this.dragState.origStart + dxSec));
    } else if (this.dragState.mode === "resize-right") {
      const minOut = clip.in_sec + 0.3;
      const maxOut = clip.kind === "text" ? 600 : this.dragState.sourceDur;
      clip.out_sec = round2(clamp(this.dragState.origOut + dxSec, minOut, maxOut));
    } else if (this.dragState.mode === "resize-left") {
      const maxDelta = this.dragState.origOut - this.dragState.origIn - 0.3;
      const minDelta = Math.max(-this.dragState.origStart, -this.dragState.origIn);
      const applied = clamp(dxSec, minDelta, maxDelta);
      clip.start_sec = round2(this.dragState.origStart + applied);
      clip.in_sec = round2(this.dragState.origIn + applied);
    }

    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(this.playhead, false);
  };

  private onPointerUp = (): void => {
    this.dragState = null;
  };

  private scrubFromPointer(e: PointerEvent): void {
    const rect = this.rulerCanvasEl.getBoundingClientRect();
    const x = Math.max(0, e.clientX - rect.left);
    this.seekTo(round2(x / this.pxPerSec));
  }

  private renderMediaBin(): void {
    const binList = this.rootEl.querySelector('[data-role="bin-list"]') as HTMLElement;
    const videos = (this.host.items || []).filter((item) => {
      const k = (item.kind || "").toLowerCase();
      if (k === "video") return true;
      return /\.(mp4|mov|mkv|avi|webm|m4v)$/i.test(itemPath(item));
    });
    const audios = this.host.musicItems || [];

    const parts: string[] = [];

    parts.push(`<div class="mt-bin-group-title">${MT_ICONS.film()}<span>视频素材 (${videos.length})</span></div>`);
    if (!videos.length) {
      parts.push(`<div class="mt-bin-empty">暂无视频素材，请先在媒体库导入视频</div>`);
    } else {
      videos.forEach((item, idx) => {
        const name = itemName(item);
        const rel = itemRel(item);
        const thumb = this.host.api.thumbUrl(rel, 160);
        parts.push(`
          <div class="mt-bin-item">
            <img class="mt-bin-thumb" src="${esc(thumb)}" alt="" loading="lazy" />
            <div class="mt-bin-info">
              <div class="mt-bin-name" title="${esc(name)}">${esc(name)}</div>
              <div class="mt-bin-actions">
                <button type="button" class="btn btn-xs" data-add-video="${idx}" data-track="V1">+ V1</button>
                <button type="button" class="btn btn-xs" data-add-video="${idx}" data-track="V2">+ V2</button>
              </div>
            </div>
          </div>
        `);
      });
    }

    parts.push(`<div class="mt-bin-group-title">${MT_ICONS.music()}<span>音频素材 (${audios.length})</span></div>`);
    if (!audios.length) {
      parts.push(`<div class="mt-bin-empty">暂无音频素材，可在音乐频道导入</div>`);
    } else {
      audios.forEach((item, idx) => {
        const name = itemName(item);
        parts.push(`
          <div class="mt-bin-item mt-bin-audio">
            <div class="mt-bin-audio-icon">${MT_ICONS.music()}</div>
            <div class="mt-bin-info">
              <div class="mt-bin-name" title="${esc(name)}">${esc(name)}</div>
              <div class="mt-bin-actions">
                <button type="button" class="btn btn-xs" data-add-audio="${idx}">+ A1</button>
              </div>
            </div>
          </div>
        `);
      });
    }

    binList.innerHTML = parts.join("");

    binList.querySelectorAll<HTMLButtonElement>("[data-add-video]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.dataset.addVideo);
        const trackId = (btn.dataset.track === "V2" ? "V2" : "V1") as "V1" | "V2";
        const item = videos[idx];
        if (item) void this.addVideoClip(item, trackId);
      });
    });

    binList.querySelectorAll<HTMLButtonElement>("[data-add-audio]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.dataset.addAudio);
        const item = audios[idx];
        if (item) void this.addAudioClip(item);
      });
    });
  }

  private getTrackEndSec(trackId: TrackId): number {
    const track = this.getTrack(trackId);
    let end = 0;
    for (const c of track.clips) {
      const ce = c.start_sec + Math.max(0.2, c.out_sec - c.in_sec);
      if (ce > end) end = ce;
    }
    return round2(end);
  }

  private async probeDuration(path: string, fallback: number): Promise<number> {
    try {
      const res = await this.host.api.post<ProbeResponse>("/studio/multitrack/probe", {
        root: this.host.api.root,
        path
      });
      if (res && res.ok && typeof res.duration === "number" && res.duration > 0.2) {
        return round2(res.duration);
      }
    } catch {
      // Fallback to metadata duration if probe endpoint is unavailable
    }
    return round2(fallback > 0.2 ? fallback : 8);
  }

  private async addVideoClip(item: LibraryMediaItem, trackId: "V1" | "V2"): Promise<void> {
    const path = itemPath(item);
    const rel = itemRel(item);
    const duration = await this.probeDuration(path, Number(item.duration) || 8);
    const clip: VideoClip = {
      id: uid("vc"),
      track_id: trackId,
      kind: "video",
      name: itemName(item),
      path,
      rel_path: rel,
      source_duration: duration,
      start_sec: this.getTrackEndSec(trackId),
      in_sec: 0,
      out_sec: duration,
      volume: 1,
      opacity: trackId === "V2" ? 0.9 : 1,
      filter: "none"
    };
    this.getTrack(trackId).clips.push(clip);
    this.selectedClipId = clip.id;
    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(this.playhead, true);
    this.host.toast(`已添加到 ${trackId}`);
  }

  private async addAudioClip(item: LibraryMediaItem): Promise<void> {
    const path = itemPath(item);
    const rel = itemRel(item);
    const duration = await this.probeDuration(path, Number(item.duration) || 15);
    const clip: AudioClip = {
      id: uid("ac"),
      track_id: "A1",
      kind: "audio",
      name: itemName(item),
      path,
      rel_path: rel,
      source_duration: duration,
      start_sec: this.getTrackEndSec("A1"),
      in_sec: 0,
      out_sec: duration,
      volume: 0.85
    };
    this.getTrack("A1").clips.push(clip);
    this.selectedClipId = clip.id;
    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(this.playhead, true);
    this.host.toast("已添加到 A1 音频轨");
  }

  private addTextClip(): void {
    const clip: TextClip = {
      id: uid("tc"),
      track_id: "T1",
      kind: "text",
      name: "字幕片段",
      start_sec: round2(this.playhead),
      in_sec: 0,
      out_sec: 4,
      text: "在此输入字幕内容",
      font_size: 32,
      color: "#ffffff"
    };
    this.getTrack("T1").clips.push(clip);
    this.selectedClipId = clip.id;
    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(this.playhead, true);
  }

  private splitSelectedClip(): void {
    const found = this.getClipById(this.selectedClipId);
    if (!found) {
      this.host.toast("请先选择一个片段");
      return;
    }
    const { track, clip } = found;
    const dur = clip.out_sec - clip.in_sec;
    if (dur < 0.6) {
      this.host.toast("片段过短，无法分割");
      return;
    }
    const clipEnd = clip.start_sec + dur;
    let splitPoint = this.playhead;
    if (splitPoint <= clip.start_sec + 0.25 || splitPoint >= clipEnd - 0.25) {
      splitPoint = round2(clip.start_sec + dur / 2);
    }
    const offset = round2(splitPoint - clip.start_sec);

    const rightClip: TimelineClip = {
      ...clip,
      id: uid(clip.kind.slice(0, 2)),
      start_sec: round2(splitPoint),
      in_sec: round2(clip.in_sec + offset),
      out_sec: clip.out_sec
    };
    clip.out_sec = round2(clip.in_sec + offset);
    track.clips.push(rightClip);
    this.selectedClipId = rightClip.id;
    this.renderTimeline();
    this.renderInspector();
    this.host.toast("已分割片段");
  }

  private deleteSelectedClip(): void {
    const found = this.getClipById(this.selectedClipId);
    if (!found) return;
    const { track, clip } = found;
    track.clips = track.clips.filter((c) => c.id !== clip.id);
    this.selectedClipId = null;
    this.renderTimeline();
    this.renderInspector();
    this.syncPreviewAt(this.playhead, true);
    this.host.toast("已删除片段");
  }

  private renderTimeline(): void {
    const totalDur = Math.max(this.getTotalDuration() + 4, 20);
    const totalWidth = Math.max(760, Math.ceil(totalDur * this.pxPerSec));

    const headersEl = this.rootEl.querySelector('[data-role="track-headers"]') as HTMLElement;
    headersEl.innerHTML = `<div class="mt-track-header-spacer">轨道</div>` + this.project.tracks.map((track) => `
      <div class="mt-track-header" data-track-id="${track.id}">
        <span class="mt-track-badge mt-badge-${track.id.toLowerCase()}">${track.id}</span>
        <span class="mt-track-name">${esc(track.name.replace(/^[A-Z0-9]+\s*/, ""))}</span>
        <button type="button" class="btn btn-icon mt-mute-btn ${track.muted ? "is-muted" : ""}" data-mute-track="${track.id}" title="${track.muted ? "取消静音" : "静音"}" aria-label="${track.muted ? "取消静音" : "静音"}">
          ${track.muted ? MT_ICONS.volumeOff() : MT_ICONS.volumeOn()}
        </button>
      </div>
    `).join("");

    headersEl.querySelectorAll<HTMLButtonElement>("[data-mute-track]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const id = btn.dataset.muteTrack as TrackId;
        const track = this.getTrack(id);
        track.muted = !track.muted;
        this.renderTimeline();
        this.syncPreviewAt(this.playhead, false);
      });
    });

    this.rulerCanvasEl.style.width = `${totalWidth}px`;
    const step = this.pxPerSec >= 90 ? 1 : this.pxPerSec >= 48 ? 2 : 5;
    const ticks: string[] = [];
    for (let s = 0; s <= totalDur; s += step) {
      const left = Math.round(s * this.pxPerSec);
      ticks.push(`<div class="mt-ruler-tick" style="left:${left}px"><span>${formatTimecode(s).slice(0, 5)}</span></div>`);
    }
    this.rulerCanvasEl.innerHTML = ticks.join("");

    this.tracksBodyEl.style.width = `${totalWidth}px`;
    this.tracksBodyEl.innerHTML = this.project.tracks.map((track) => {
      const clipsHtml = track.clips.map((clip) => {
        const dur = Math.max(0.2, clip.out_sec - clip.in_sec);
        const left = Math.round(clip.start_sec * this.pxPerSec);
        const width = Math.max(24, Math.round(dur * this.pxPerSec));
        const selected = clip.id === this.selectedClipId ? "is-selected" : "";
        const label = clip.kind === "text" ? clip.text : clip.name;
        return `
          <div class="mt-clip mt-clip-${track.id.toLowerCase()} ${selected}" data-clip-id="${clip.id}" style="left:${left}px;width:${width}px;">
            <div class="mt-clip-handle mt-handle-left" data-handle="left"></div>
            <div class="mt-clip-label">${esc(label)}</div>
            <div class="mt-clip-dur">${dur.toFixed(1)}s</div>
            <div class="mt-clip-handle mt-handle-right" data-handle="right"></div>
          </div>
        `;
      }).join("");
      return `<div class="mt-track-lane ${track.muted ? "is-muted" : ""}" data-lane="${track.id}">${clipsHtml}</div>`;
    }).join("");

    this.tracksBodyEl.querySelectorAll<HTMLElement>(".mt-clip").forEach((el) => {
      el.addEventListener("pointerdown", (e: PointerEvent) => {
        e.stopPropagation();
        const clipId = el.dataset.clipId || "";
        const found = this.getClipById(clipId);
        if (!found) return;
        this.selectedClipId = clipId;
        this.renderTimeline();
        this.renderInspector();

        const handle = (e.target as HTMLElement).dataset.handle;
        const mode = handle === "left" ? "resize-left" : handle === "right" ? "resize-right" : "move";
        const { clip } = found;
        const sourceDur = clip.kind === "text" ? 600 : clip.source_duration;
        this.dragState = {
          mode,
          clipId,
          startX: e.clientX,
          origStart: clip.start_sec,
          origIn: clip.in_sec,
          origOut: clip.out_sec,
          sourceDur
        };
      });
    });

    this.updatePlayheadVisual();
  }

  private updatePlayheadVisual(): void {
    const x = Math.round(this.playhead * this.pxPerSec);
    this.playheadLineEl.style.transform = `translateX(${x}px)`;
    this.timecodeEl.textContent = `${formatTimecode(this.playhead)} / ${formatTimecode(this.getTotalDuration())}`;
  }

  private renderInspector(): void {
    const found = this.getClipById(this.selectedClipId);
    if (!found) {
      this.inspectorBodyEl.innerHTML = `
        <div class="mt-inspector-empty">
          <p>在时间线上点击任意片段，即可在此调节时间、音量、不透明度、滤镜或字幕样式。</p>
        </div>
      `;
      return;
    }

    const { clip } = found;
    let extraFields = "";

    if (clip.kind === "video") {
      const filterOpts = (Object.keys(FILTER_LABELS) as FilterPreset[])
        .map((k) => `<option value="${k}" ${clip.filter === k ? "selected" : ""}>${FILTER_LABELS[k]}</option>`)
        .join("");
      extraFields = `
        <div class="mt-field">
          <label>音量 <span>${Math.round(clip.volume * 100)}%</span></label>
          <input type="range" min="0" max="1" step="0.05" value="${clip.volume}" data-prop="volume" />
        </div>
        <div class="mt-field">
          <label>不透明度 <span>${Math.round(clip.opacity * 100)}%</span></label>
          <input type="range" min="0" max="1" step="0.05" value="${clip.opacity}" data-prop="opacity" />
        </div>
        <div class="mt-field">
          <label>滤镜预设</label>
          <select data-prop="filter">${filterOpts}</select>
        </div>
      `;
    } else if (clip.kind === "audio") {
      extraFields = `
        <div class="mt-field">
          <label>音量 <span>${Math.round(clip.volume * 100)}%</span></label>
          <input type="range" min="0" max="1" step="0.05" value="${clip.volume}" data-prop="volume" />
        </div>
      `;
    } else if (clip.kind === "text") {
      extraFields = `
        <div class="mt-field">
          <label>字幕内容</label>
          <textarea rows="2" data-prop="text">${esc(clip.text)}</textarea>
        </div>
        <div class="mt-field-row">
          <div class="mt-field">
            <label>字号 (px)</label>
            <input type="number" min="14" max="96" value="${clip.font_size}" data-prop="font_size" />
          </div>
          <div class="mt-field">
            <label>颜色</label>
            <input type="color" value="${esc(clip.color)}" data-prop="color" />
          </div>
        </div>
      `;
    }

    this.inspectorBodyEl.innerHTML = `
      <div class="mt-inspector-clip-name">${esc(clip.name)}</div>
      <div class="mt-field-row">
        <div class="mt-field">
          <label>开始 (s)</label>
          <input type="number" min="0" step="0.1" value="${clip.start_sec}" data-prop="start_sec" />
        </div>
        <div class="mt-field">
          <label>入点 (s)</label>
          <input type="number" min="0" step="0.1" value="${clip.in_sec}" data-prop="in_sec" />
        </div>
        <div class="mt-field">
          <label>出点 (s)</label>
          <input type="number" min="0.2" step="0.1" value="${clip.out_sec}" data-prop="out_sec" />
        </div>
      </div>
      ${extraFields}
      <div class="mt-inspector-actions">
        <button type="button" class="btn btn-sm" data-insp-action="split">
          ${MT_ICONS.scissors()}
          <span>分割</span>
        </button>
        <button type="button" class="btn btn-sm mt-btn-danger" data-insp-action="delete">
          ${MT_ICONS.trash()}
          <span>删除片段</span>
        </button>
      </div>
    `;

    this.inspectorBodyEl.querySelectorAll<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>("[data-prop]").forEach((input) => {
      input.addEventListener("input", () => {
        const prop = input.dataset.prop || "";
        if (prop === "start_sec") {
          clip.start_sec = round2(Math.max(0, Number(input.value) || 0));
        } else if (prop === "in_sec") {
          clip.in_sec = round2(clamp(Number(input.value) || 0, 0, Math.max(0, clip.out_sec - 0.2)));
        } else if (prop === "out_sec") {
          const maxOut = clip.kind === "text" ? 600 : clip.source_duration;
          clip.out_sec = round2(clamp(Number(input.value) || 0.5, clip.in_sec + 0.2, maxOut));
        } else if (prop === "volume" && (clip.kind === "video" || clip.kind === "audio")) {
          clip.volume = clamp(Number(input.value) || 0, 0, 1);
          const span = input.parentElement?.querySelector("label span");
          if (span) span.textContent = `${Math.round(clip.volume * 100)}%`;
        } else if (prop === "opacity" && clip.kind === "video") {
          clip.opacity = clamp(Number(input.value) || 0, 0, 1);
          const span = input.parentElement?.querySelector("label span");
          if (span) span.textContent = `${Math.round(clip.opacity * 100)}%`;
        } else if (prop === "filter" && clip.kind === "video") {
          clip.filter = input.value as FilterPreset;
        } else if (prop === "text" && clip.kind === "text") {
          clip.text = input.value;
        } else if (prop === "font_size" && clip.kind === "text") {
          clip.font_size = clamp(Number(input.value) || 28, 14, 96);
        } else if (prop === "color" && clip.kind === "text") {
          clip.color = input.value;
        }
        this.renderTimeline();
        this.syncPreviewAt(this.playhead, false);
      });
    });

    this.inspectorBodyEl.querySelector('[data-insp-action="split"]')?.addEventListener("click", () => {
      this.splitSelectedClip();
    });
    this.inspectorBodyEl.querySelector('[data-insp-action="delete"]')?.addEventListener("click", () => {
      this.deleteSelectedClip();
    });
  }

  private findActiveClip<T extends TimelineClip>(trackId: TrackId, t: number): T | null {
    const track = this.getTrack(trackId);
    if (track.muted) return null;
    for (const c of track.clips) {
      const end = c.start_sec + Math.max(0.2, c.out_sec - c.in_sec);
      if (t >= c.start_sec && t < end) {
        return c as T;
      }
    }
    return null;
  }

  private syncMediaElement(
    el: HTMLMediaElement,
    clip: VideoClip | AudioClip | null,
    currentSrc: string,
    t: number,
    forceSeek: boolean
  ): string {
    if (!clip) {
      if (!el.paused) el.pause();
      if (el instanceof HTMLVideoElement) {
        el.style.opacity = "0";
      }
      return currentSrc;
    }

    const url = this.host.api.fileUrl(clip.rel_path || clip.path);
    if (currentSrc !== url) {
      el.src = url;
      currentSrc = url;
      forceSeek = true;
    }

    el.volume = clamp(clip.volume, 0, 1);
    if (el instanceof HTMLVideoElement && clip.kind === "video") {
      el.style.opacity = String(clamp(clip.opacity, 0, 1));
      el.style.filter = FILTER_CSS[clip.filter] || "none";
    }

    const desiredTime = clamp(clip.in_sec + (t - clip.start_sec), 0, clip.source_duration);
    if (forceSeek || Math.abs(el.currentTime - desiredTime) > 0.28) {
      try {
        el.currentTime = desiredTime;
      } catch {
        // Ignore seek errors before metadata is loaded
      }
    }

    if (this.isPlaying && el.paused) {
      void el.play().catch(() => {});
    } else if (!this.isPlaying && !el.paused) {
      el.pause();
    }
    return currentSrc;
  }

  private syncPreviewAt(t: number, forceSeek: boolean): void {
    const v1 = this.findActiveClip<VideoClip>("V1", t);
    const v2 = this.findActiveClip<VideoClip>("V2", t);
    const a1 = this.findActiveClip<AudioClip>("A1", t);
    const t1 = this.findActiveClip<TextClip>("T1", t);

    this.activeV1Src = this.syncMediaElement(this.videoV1El, v1, this.activeV1Src, t, forceSeek);
    this.activeV2Src = this.syncMediaElement(this.videoV2El, v2, this.activeV2Src, t, forceSeek);
    this.activeA1Src = this.syncMediaElement(this.audioA1El, a1, this.activeA1Src, t, forceSeek);

    if (t1) {
      this.subtitleOverlayEl.textContent = t1.text;
      this.subtitleOverlayEl.style.fontSize = `${t1.font_size}px`;
      this.subtitleOverlayEl.style.color = t1.color;
      this.subtitleOverlayEl.style.display = "block";
    } else {
      this.subtitleOverlayEl.style.display = "none";
    }

    this.updatePlayheadVisual();
  }

  private seekTo(sec: number): void {
    this.playhead = round2(clamp(sec, 0, this.getTotalDuration()));
    this.syncPreviewAt(this.playhead, true);
  }

  private togglePlay(): void {
    if (this.isPlaying) {
      this.pause();
    } else {
      this.play();
    }
  }

  private play(): void {
    if (this.isPlaying) return;
    if (this.playhead >= this.getTotalDuration() - 0.05) {
      this.playhead = 0;
    }
    this.isPlaying = true;
    this.playBtnEl.innerHTML = MT_ICONS.pause();
    this.lastTickTs = performance.now();
    this.syncPreviewAt(this.playhead, true);
    this.rafId = requestAnimationFrame(this.tick);
  }

  private pause(): void {
    this.isPlaying = false;
    this.playBtnEl.innerHTML = MT_ICONS.play();
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
    this.videoV1El.pause();
    this.videoV2El.pause();
    this.audioA1El.pause();
  }

  private tick = (now: number): void => {
    if (!this.isPlaying) return;
    const dt = (now - this.lastTickTs) / 1000;
    this.lastTickTs = now;
    const total = this.getTotalDuration();
    this.playhead = round2(this.playhead + dt);
    if (this.playhead >= total) {
      this.playhead = total;
      this.pause();
      this.syncPreviewAt(this.playhead, false);
      return;
    }
    this.syncPreviewAt(this.playhead, false);
    this.rafId = requestAnimationFrame(this.tick);
  };

  private async loadSavedProjects(): Promise<void> {
    try {
      const res = await this.host.api.post<ListProjectsResponse>("/studio/multitrack/list", {
        root: this.host.api.root
      });
      if (res && res.ok && Array.isArray(res.projects)) {
        this.savedProjects = res.projects;
        this.projectSelectEl.innerHTML = `<option value="">新建工程</option>` + this.savedProjects.map((p) => (
          `<option value="${esc(p.id)}" ${p.id === this.project.id ? "selected" : ""}>${esc(p.title || p.id)}</option>`
        )).join("");
      }
    } catch {
      // Ignore if backend has no saved projects yet
    }
  }

  private async saveProject(): Promise<void> {
    try {
      const res = await this.host.api.post<SaveProjectResponse>("/studio/multitrack/save", {
        root: this.host.api.root,
        project: this.project
      });
      if (res && res.ok) {
        if (res.id) this.project.id = res.id;
        this.host.toast("工程已保存");
        await this.loadSavedProjects();
      } else {
        this.host.toast("保存失败");
      }
    } catch (err) {
      const msg = err instanceof Error ? err.message : String(err);
      this.host.toast(`保存失败: ${msg}`);
    }
  }

  private async renderProject(): Promise<void> {
    if (this.isRendering) return;
    const hasClips = this.project.tracks.some((t) => t.clips.length > 0);
    if (!hasClips) {
      this.host.toast("请先向时间线添加至少一个素材片段");
      return;
    }
    this.isRendering = true;
    this.exportBtnEl.disabled = true;
    this.exportBtnEl.innerHTML = `${MT_ICONS.exportFilm()}<span>正在导出…</span>`;
    this.host.toast("正在合成多轨成片，请稍候…");

    try {
      const res = await this.host.api.post<RenderProjectResponse>("/studio/multitrack/render", {
        root: this.host.api.root,
        project: this.project
      });
      if (res && res.ok) {
        this.host.toast(`导出成功: ${res.filename || "成片已加入媒体库"}`);
        if (this.host.onExportDone) {
          this.host.onExportDone(res);
        }
      } else {
        this.host.toast("导出失败");
      }
    } catch (err) {
      const msg = err instanceof Error ? err.message : String(err);
      this.host.toast(`导出失败: ${msg}`);
    } finally {
      this.isRendering = false;
      this.exportBtnEl.disabled = false;
      this.exportBtnEl.innerHTML = `${MT_ICONS.exportFilm()}<span>导出成片</span>`;
    }
  }
}

export function mount(container: HTMLElement, host: MultiTrackHost): MultiTrackInstance {
  return new MultiTrackEditor(container, host);
}

window.MomentMultiTrack = { mount };
