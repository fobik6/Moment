const SYNTH_PRESETS = [
    { type: "ambient_chord", label: "氛围和弦", sub: "ambient_chord", defaultFreq: 220, defaultDuration: 8 },
    { type: "pad", label: "温暖垫音", sub: "pad", defaultFreq: 261.63, defaultDuration: 8 },
    { type: "lo_fi_beat", label: "Lo-Fi 节拍", sub: "lo_fi_beat", defaultFreq: 110, defaultDuration: 8 },
    { type: "sine", label: "正弦纯音", sub: "sine", defaultFreq: 440, defaultDuration: 4 },
    { type: "triangle", label: "三角波旋律", sub: "triangle", defaultFreq: 329.63, defaultDuration: 6 }
];
const SVG = {
    back: `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><polyline points="15 18 9 12 15 6"/></svg>`,
    play: `<svg width="15" height="15" viewBox="0 0 24 24" fill="currentColor"><polygon points="6 4 20 12 6 20 6 4"/></svg>`,
    pause: `<svg width="15" height="15" viewBox="0 0 24 24" fill="currentColor"><rect x="6" y="4" width="4" height="16" rx="1"/><rect x="14" y="4" width="4" height="16" rx="1"/></svg>`,
    stop: `<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor"><rect x="5" y="5" width="14" height="14" rx="2"/></svg>`,
    save: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M19 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11l5 5v11a2 2 0 0 1-2 2z"/><polyline points="17 21 17 13 7 13 7 21"/><polyline points="7 3 7 8 15 8"/></svg>`,
    export: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/></svg>`,
    split: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><line x1="12" y1="3" x2="12" y2="21"/><polyline points="8 7 4 12 8 17"/><polyline points="16 7 20 12 16 17"/></svg>`,
    trash: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6"/><path d="M14 11v6"/><path d="M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/></svg>`,
    wave: `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12h2"/><path d="M6 8v8"/><path d="M10 5v14"/><path d="M14 9v6"/><path d="M18 7v10"/><path d="M22 12h-2"/></svg>`,
    synth: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12c2-6 4-6 6 0s4 6 6 0 4-6 6 0"/></svg>`,
    music: `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M9 18V5l12-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="18" cy="16" r="3"/></svg>`
};
function uid(prefix) {
    return `${prefix}_${Date.now().toString(36)}_${Math.random().toString(36).slice(2, 7)}`;
}
function clamp(val, min, max) {
    return Math.max(min, Math.min(max, val));
}
function round2(val) {
    return Math.round(val * 100) / 100;
}
function escHtml(text) {
    return String(text ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;");
}
function formatTimecode(sec) {
    const s = Math.max(0, Number.isFinite(sec) ? sec : 0);
    const mins = Math.floor(s / 60);
    const rem = s % 60;
    const whole = Math.floor(rem);
    const cs = Math.floor((rem - whole) * 100);
    return `${String(mins).padStart(2, "0")}:${String(whole).padStart(2, "0")}.${String(cs).padStart(2, "0")}`;
}
function itemName(item) {
    return item.name || item.title || item.filename || (item.rel_path || item.path || "未命名音频").split(/[\\/]/).pop() || "未命名音频";
}
function itemPath(item) {
    return item.path || item.full_path || "";
}
function itemRel(item) {
    return item.rel_path || item.file || item.path || "";
}
function clipDuration(clip) {
    if (clip.kind === "file") {
        return Math.max(0.2, clip.out_sec - clip.in_sec);
    }
    return Math.max(0.2, clip.duration_sec);
}
function createDefaultProject() {
    return {
        id: uid("aproj"),
        title: "未命名多轨音频工程",
        bpm: 110,
        sample_rate: 44100,
        tracks: [
            { id: "A1", name: "A1 主音频轨", kind: "audio", muted: false, solo: false, volume: 1.0, pan: 0, clips: [] },
            { id: "A2", name: "A2 伴奏混音轨", kind: "audio", muted: false, solo: false, volume: 0.85, pan: 0, clips: [] },
            { id: "S1", name: "S1 合成器轨", kind: "synth", muted: false, solo: false, volume: 0.75, pan: 0, clips: [] }
        ]
    };
}
function normalizeProject(raw) {
    const base = createDefaultProject();
    const trackMap = new Map();
    for (const t of base.tracks)
        trackMap.set(t.id, t);
    if (Array.isArray(raw.tracks)) {
        for (const incoming of raw.tracks) {
            if (!incoming || !trackMap.has(incoming.id))
                continue;
            const target = trackMap.get(incoming.id);
            target.muted = Boolean(incoming.muted);
            target.solo = Boolean(incoming.solo);
            target.volume = Number.isFinite(Number(incoming.volume)) ? clamp(Number(incoming.volume), 0, 1.5) : target.volume;
            target.pan = Number.isFinite(Number(incoming.pan)) ? clamp(Number(incoming.pan), -1, 1) : 0;
            target.clips = Array.isArray(incoming.clips) ? incoming.clips.map((c) => ({ ...c })) : [];
        }
    }
    return {
        id: raw.id || base.id,
        title: raw.title || base.title,
        bpm: Number.isFinite(Number(raw.bpm)) ? clamp(Number(raw.bpm), 40, 240) : 110,
        sample_rate: Number.isFinite(Number(raw.sample_rate)) ? Number(raw.sample_rate) : 44100,
        tracks: [trackMap.get("A1"), trackMap.get("A2"), trackMap.get("S1")],
        updated_at: raw.updated_at
    };
}
function buildClipWaveformSvg(seedStr, isSynth) {
    let seed = 0;
    for (let i = 0; i < seedStr.length; i++) {
        seed = (seed * 31 + seedStr.charCodeAt(i)) >>> 0;
    }
    const bars = 28;
    const rects = [];
    for (let i = 0; i < bars; i++) {
        seed = (seed * 1664525 + 1013904223) >>> 0;
        const rnd = (seed & 0xffff) / 0xffff;
        const env = isSynth
            ? 0.35 + 0.55 * Math.abs(Math.sin((i / bars) * Math.PI * 2.5 + rnd))
            : 0.2 + 0.75 * rnd;
        const h = Math.max(4, Math.round(env * 22));
        const y = Math.round((24 - h) / 2);
        const x = i * 4 + 1;
        rects.push(`<rect x="${x}" y="${y}" width="2" height="${h}" rx="1"/>`);
    }
    return `<svg class="amt-clip-wave" viewBox="0 0 ${bars * 4} 24" preserveAspectRatio="none" aria-hidden="true">${rects.join("")}</svg>`;
}
class AudioMultiTrackStudio {
    constructor(container, host) {
        this.project = createDefaultProject();
        this.savedProjects = [];
        this.selectedClipId = null;
        this.exportFormat = "wav";
        this.pxPerSec = 44;
        this.playheadSec = 0;
        this.playing = false;
        this.rafId = 0;
        this.playStartWall = 0;
        this.playStartOffset = 0;
        this.destroyed = false;
        this.audioCtx = null;
        this.activeNodes = [];
        this.bufferCache = new Map();
        this.loadingBuffers = new Map();
        this.container = container;
        this.host = host;
        this.boundKeyDown = (e) => this.onKeyDown(e);
        this.renderShell();
        this.bindEvents();
        this.renderTimeline();
        this.renderInspector();
        this.updateTimecode();
        this.loadSavedProjects();
        window.addEventListener("keydown", this.boundKeyDown);
    }
    getProject() {
        return this.project;
    }
    destroy() {
        if (this.destroyed)
            return;
        this.destroyed = true;
        this.stopPlayback(false);
        window.removeEventListener("keydown", this.boundKeyDown);
        if (this.audioCtx) {
            this.audioCtx.close().catch(() => { });
            this.audioCtx = null;
        }
        this.container.innerHTML = "";
    }
    getProjectDuration() {
        let maxEnd = 0;
        for (const track of this.project.tracks) {
            for (const clip of track.clips) {
                const end = clip.start_sec + clipDuration(clip);
                if (end > maxEnd)
                    maxEnd = end;
            }
        }
        return Math.max(16, round2(maxEnd + 2));
    }
    getContentEnd() {
        let maxEnd = 0;
        for (const track of this.project.tracks) {
            for (const clip of track.clips) {
                const end = clip.start_sec + clipDuration(clip);
                if (end > maxEnd)
                    maxEnd = end;
            }
        }
        return round2(maxEnd);
    }
    renderShell() {
        const libraryRows = this.host.musicItems.length
            ? this.host.musicItems
                .map((item, idx) => {
                const name = itemName(item);
                return `
              <div class="amt-bin-item" data-lib-idx="${idx}">
                <div class="amt-bin-item-info">
                  <span class="amt-bin-icon">${SVG.music}</span>
                  <span class="amt-bin-name" title="${escHtml(name)}">${escHtml(name)}</span>
                </div>
                <div class="amt-bin-actions">
                  <button type="button" class="amt-chip-btn amt-add-a1" data-lib-idx="${idx}">+ A1</button>
                  <button type="button" class="amt-chip-btn amt-add-a2" data-lib-idx="${idx}">+ A2</button>
                </div>
              </div>
            `;
            })
                .join("")
            : `<div class="amt-bin-empty">暂无媒体库音频，请先在音乐频道导入音频。</div>`;
        const synthRows = SYNTH_PRESETS.map((p) => `
        <button type="button" class="amt-synth-btn" data-synth="${p.type}">
          <span class="amt-synth-icon">${SVG.synth}</span>
          <span class="amt-synth-meta">
            <strong>${escHtml(p.label)}</strong>
            <small>${escHtml(p.sub)}</small>
          </span>
          <span class="amt-synth-badge">+ S1</span>
        </button>
      `).join("");
        this.container.innerHTML = `
      <div class="amt-studio">
        <header class="amt-topbar glass-panel">
          <div class="amt-topbar-left">
            <button type="button" class="btn amt-back-btn" id="amtBackBtn">${SVG.back}<span>返回音乐频道</span></button>
            <input type="text" class="amt-title-input" id="amtTitleInput" value="${escHtml(this.project.title)}" placeholder="工程名称" />
            <select class="amt-select" id="amtProjectSelect" title="已保存工程">
              <option value="">新建/当前工程</option>
            </select>
            <label class="amt-bpm-box" title="工程节拍 (BPM)">
              <span>BPM</span>
              <input type="number" id="amtBpmInput" min="40" max="240" step="1" value="${this.project.bpm}" />
            </label>
          </div>
          <div class="amt-topbar-center">
            <button type="button" class="btn btn-primary amt-transport-btn" id="amtPlayBtn" title="播放/暂停 (Space)">${SVG.play}</button>
            <button type="button" class="btn amt-transport-btn" id="amtStopBtn" title="停止并归零">${SVG.stop}</button>
            <div class="amt-timecode" id="amtTimecode">00:00.00 / 00:00.00</div>
          </div>
          <div class="amt-topbar-right">
            <select class="amt-select amt-format-select" id="amtFormatSelect" title="导出格式">
              <option value="wav">WAV</option>
              <option value="mp3">MP3</option>
            </select>
            <button type="button" class="btn" id="amtSaveBtn">${SVG.save}<span>保存工程</span></button>
            <button type="button" class="btn btn-primary" id="amtRenderBtn">${SVG.export}<span>合成导出</span></button>
          </div>
        </header>

        <div class="amt-workspace">
          <aside class="amt-bin glass-panel">
            <section class="amt-bin-section">
              <div class="amt-section-head">
                <span class="amt-section-title">${SVG.wave}<span>媒体库音频</span></span>
                <span class="amt-section-count">${this.host.musicItems.length}</span>
              </div>
              <div class="amt-bin-list" id="amtLibraryList">${libraryRows}</div>
            </section>
            <section class="amt-bin-section">
              <div class="amt-section-head">
                <span class="amt-section-title">${SVG.synth}<span>合成器音源</span></span>
                <span class="amt-section-count">S1</span>
              </div>
              <div class="amt-synth-list" id="amtSynthList">${synthRows}</div>
            </section>
          </aside>

          <main class="amt-timeline-panel glass-panel">
            <div class="amt-timeline-bar">
              <div class="amt-timeline-status" id="amtStatus">就绪 · 空格播放/暂停 · 拖动片段调整位置与边缘裁剪</div>
              <div class="amt-zoom-wrap">
                <span>缩放</span>
                <input type="range" id="amtZoomSlider" min="16" max="120" step="2" value="${this.pxPerSec}" />
                <span class="amt-zoom-val" id="amtZoomVal">${this.pxPerSec}px/s</span>
              </div>
            </div>

            <div class="amt-timeline-body">
              <div class="amt-track-headers" id="amtTrackHeaders"></div>
              <div class="amt-timeline-scroll" id="amtTimelineScroll">
                <div class="amt-ruler" id="amtRuler"></div>
                <div class="amt-tracks-lanes" id="amtTracksLanes"></div>
                <div class="amt-playhead" id="amtPlayhead">
                  <div class="amt-playhead-head"></div>
                  <div class="amt-playhead-line"></div>
                </div>
              </div>
            </div>
          </main>

          <aside class="amt-inspector glass-panel" id="amtInspector"></aside>
        </div>
      </div>
    `;
        this.titleInput = this.container.querySelector("#amtTitleInput");
        this.projectSelect = this.container.querySelector("#amtProjectSelect");
        this.bpmInput = this.container.querySelector("#amtBpmInput");
        this.playBtn = this.container.querySelector("#amtPlayBtn");
        this.timecodeEl = this.container.querySelector("#amtTimecode");
        this.formatSelect = this.container.querySelector("#amtFormatSelect");
        this.zoomSlider = this.container.querySelector("#amtZoomSlider");
        this.zoomValEl = this.container.querySelector("#amtZoomVal");
        this.rulerEl = this.container.querySelector("#amtRuler");
        this.tracksHostEl = this.container.querySelector("#amtTracksLanes");
        this.timelineScrollEl = this.container.querySelector("#amtTimelineScroll");
        this.playheadEl = this.container.querySelector("#amtPlayhead");
        this.inspectorEl = this.container.querySelector("#amtInspector");
        this.statusEl = this.container.querySelector("#amtStatus");
    }
    bindEvents() {
        const backBtn = this.container.querySelector("#amtBackBtn");
        const stopBtn = this.container.querySelector("#amtStopBtn");
        const saveBtn = this.container.querySelector("#amtSaveBtn");
        const renderBtn = this.container.querySelector("#amtRenderBtn");
        backBtn.onclick = () => {
            this.destroy();
            this.host.onExit();
        };
        this.titleInput.oninput = () => {
            this.project.title = this.titleInput.value.trim() || "未命名多轨音频工程";
        };
        this.bpmInput.onchange = () => {
            const v = clamp(Math.round(Number(this.bpmInput.value) || 110), 40, 240);
            this.project.bpm = v;
            this.bpmInput.value = String(v);
        };
        this.projectSelect.onchange = () => {
            const id = this.projectSelect.value;
            if (!id)
                return;
            const found = this.savedProjects.find((p) => p.id === id);
            if (found) {
                this.stopPlayback(true);
                this.project = normalizeProject(found);
                this.titleInput.value = this.project.title;
                this.bpmInput.value = String(this.project.bpm);
                this.selectedClipId = null;
                this.renderTimeline();
                this.renderInspector();
                this.updateTimecode();
                this.host.toast(`已载入工程: ${this.project.title}`);
            }
        };
        this.formatSelect.onchange = () => {
            this.exportFormat = this.formatSelect.value === "mp3" ? "mp3" : "wav";
        };
        this.playBtn.onclick = () => this.togglePlay();
        stopBtn.onclick = () => this.stopPlayback(true);
        saveBtn.onclick = () => this.saveProject();
        renderBtn.onclick = () => this.renderProject();
        this.zoomSlider.oninput = () => {
            this.pxPerSec = Number(this.zoomSlider.value) || 44;
            this.zoomValEl.textContent = `${this.pxPerSec}px/s`;
            this.renderTimeline();
        };
        // Library add buttons
        this.container.querySelectorAll(".amt-add-a1").forEach((btn) => {
            btn.onclick = () => {
                const idx = Number(btn.dataset.libIdx);
                const item = this.host.musicItems[idx];
                if (item)
                    this.addLibraryClip(item, "A1");
            };
        });
        this.container.querySelectorAll(".amt-add-a2").forEach((btn) => {
            btn.onclick = () => {
                const idx = Number(btn.dataset.libIdx);
                const item = this.host.musicItems[idx];
                if (item)
                    this.addLibraryClip(item, "A2");
            };
        });
        // Synth preset buttons
        this.container.querySelectorAll(".amt-synth-btn").forEach((btn) => {
            btn.onclick = () => {
                const type = btn.dataset.synth;
                const preset = SYNTH_PRESETS.find((p) => p.type === type);
                if (preset)
                    this.addSynthClip(preset);
            };
        });
        // Ruler scrub
        const seekFromPointer = (clientX) => {
            const rect = this.rulerEl.getBoundingClientRect();
            const x = Math.max(0, clientX - rect.left);
            const sec = round2(x / this.pxPerSec);
            this.seekTo(sec);
        };
        this.rulerEl.onmousedown = (e) => {
            e.preventDefault();
            seekFromPointer(e.clientX);
            const onMove = (mv) => seekFromPointer(mv.clientX);
            const onUp = () => {
                window.removeEventListener("mousemove", onMove);
                window.removeEventListener("mouseup", onUp);
            };
            window.addEventListener("mousemove", onMove);
            window.addEventListener("mouseup", onUp);
        };
    }
    onKeyDown(e) {
        const tag = e.target?.tagName || "";
        if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT")
            return;
        if (e.code === "Space") {
            e.preventDefault();
            this.togglePlay();
        }
        else if ((e.code === "Delete" || e.code === "Backspace") && this.selectedClipId) {
            e.preventDefault();
            this.deleteSelectedClip();
        }
    }
    findTrack(trackId) {
        return this.project.tracks.find((t) => t.id === trackId) || this.project.tracks[0];
    }
    findClipById(clipId) {
        if (!clipId)
            return null;
        for (const track of this.project.tracks) {
            const clip = track.clips.find((c) => c.id === clipId);
            if (clip)
                return { track, clip };
        }
        return null;
    }
    getTrackEndSec(track) {
        let max = 0;
        for (const c of track.clips) {
            const end = c.start_sec + clipDuration(c);
            if (end > max)
                max = end;
        }
        return round2(max);
    }
    async addLibraryClip(item, trackId) {
        const track = this.findTrack(trackId);
        const rel = itemRel(item);
        const path = itemPath(item);
        const name = itemName(item);
        let dur = Number(item.duration);
        if (!Number.isFinite(dur) || dur <= 0) {
            dur = 20;
        }
        const clip = {
            id: uid("clip"),
            track_id: trackId,
            kind: "file",
            name,
            path,
            rel_path: rel,
            start_sec: this.getTrackEndSec(track),
            in_sec: 0,
            out_sec: round2(dur),
            source_duration: round2(dur),
            volume: 1.0,
            fade_in_sec: 0,
            fade_out_sec: 0
        };
        track.clips.push(clip);
        this.selectedClipId = clip.id;
        this.renderTimeline();
        this.renderInspector();
        this.updateTimecode();
        // Decode audio buffer asynchronously to get exact duration & warm cache
        const buf = await this.loadAudioBuffer(rel);
        if (buf && !this.destroyed) {
            const exactDur = round2(buf.duration);
            clip.source_duration = exactDur;
            if (clip.out_sec === round2(dur)) {
                clip.out_sec = exactDur;
            }
            else {
                clip.out_sec = Math.min(clip.out_sec, exactDur);
            }
            this.renderTimeline();
            this.renderInspector();
            this.updateTimecode();
        }
    }
    addSynthClip(preset) {
        const track = this.findTrack("S1");
        const clip = {
            id: uid("synth"),
            track_id: "S1",
            kind: "synth",
            name: preset.label,
            synth_type: preset.type,
            start_sec: this.getTrackEndSec(track),
            duration_sec: preset.defaultDuration,
            freq_hz: preset.defaultFreq,
            bpm: this.project.bpm,
            volume: 0.8,
            fade_in_sec: 0.25,
            fade_out_sec: 0.4
        };
        track.clips.push(clip);
        this.selectedClipId = clip.id;
        this.renderTimeline();
        this.renderInspector();
        this.updateTimecode();
    }
    renderTimeline() {
        const totalSec = this.getProjectDuration();
        const widthPx = Math.max(720, Math.ceil(totalSec * this.pxPerSec));
        // Render track headers
        const headersEl = this.container.querySelector("#amtTrackHeaders");
        headersEl.innerHTML = `<div class="amt-header-corner">音轨控制</div>` + this.project.tracks
            .map((track) => {
            const panLabel = track.pan === 0 ? "C" : track.pan < 0 ? `L${Math.round(Math.abs(track.pan) * 100)}` : `R${Math.round(track.pan * 100)}`;
            return `
          <div class="amt-track-header amt-track-${track.id.toLowerCase()}" data-track="${track.id}">
            <div class="amt-th-top">
              <span class="amt-th-name">${escHtml(track.name)}</span>
              <div class="amt-th-ms">
                <button type="button" class="amt-ms-btn amt-mute-btn ${track.muted ? "is-active" : ""}" data-track="${track.id}" title="静音 (Mute)">M</button>
                <button type="button" class="amt-ms-btn amt-solo-btn ${track.solo ? "is-active" : ""}" data-track="${track.id}" title="独奏 (Solo)">S</button>
              </div>
            </div>
            <div class="amt-th-sliders">
              <label class="amt-mini-slider" title="轨道音量">
                <span>VOL</span>
                <input type="range" class="amt-track-vol" data-track="${track.id}" min="0" max="1.5" step="0.05" value="${track.volume}" />
              </label>
              <label class="amt-mini-slider" title="声像平衡 (Pan)">
                <span>${panLabel}</span>
                <input type="range" class="amt-track-pan" data-track="${track.id}" min="-1" max="1" step="0.05" value="${track.pan}" />
              </label>
            </div>
          </div>
        `;
        })
            .join("");
        // Bind track header controls
        headersEl.querySelectorAll(".amt-mute-btn").forEach((btn) => {
            btn.onclick = () => {
                const t = this.findTrack(btn.dataset.track);
                t.muted = !t.muted;
                this.renderTimeline();
                if (this.playing)
                    this.restartPlaybackFromCurrent();
            };
        });
        headersEl.querySelectorAll(".amt-solo-btn").forEach((btn) => {
            btn.onclick = () => {
                const t = this.findTrack(btn.dataset.track);
                t.solo = !t.solo;
                this.renderTimeline();
                if (this.playing)
                    this.restartPlaybackFromCurrent();
            };
        });
        headersEl.querySelectorAll(".amt-track-vol").forEach((inp) => {
            inp.oninput = () => {
                const t = this.findTrack(inp.dataset.track);
                t.volume = clamp(Number(inp.value) || 0, 0, 1.5);
            };
            inp.onchange = () => {
                if (this.playing)
                    this.restartPlaybackFromCurrent();
            };
        });
        headersEl.querySelectorAll(".amt-track-pan").forEach((inp) => {
            inp.oninput = () => {
                const t = this.findTrack(inp.dataset.track);
                t.pan = clamp(Number(inp.value) || 0, -1, 1);
                const span = inp.previousElementSibling;
                if (span) {
                    span.textContent = t.pan === 0 ? "C" : t.pan < 0 ? `L${Math.round(Math.abs(t.pan) * 100)}` : `R${Math.round(t.pan * 100)}`;
                }
            };
            inp.onchange = () => {
                if (this.playing)
                    this.restartPlaybackFromCurrent();
            };
        });
        // Render ruler ticks
        this.rulerEl.style.width = `${widthPx}px`;
        const stepSec = this.pxPerSec >= 70 ? 1 : this.pxPerSec >= 34 ? 2 : 5;
        let ticksHtml = "";
        for (let s = 0; s <= totalSec; s += stepSec) {
            const left = Math.round(s * this.pxPerSec);
            ticksHtml += `<div class="amt-ruler-tick" style="left:${left}px;"><span>${s}s</span></div>`;
        }
        this.rulerEl.innerHTML = ticksHtml;
        // Render track lanes & clips
        this.tracksHostEl.style.width = `${widthPx}px`;
        this.tracksHostEl.innerHTML = this.project.tracks
            .map((track) => {
            const clipsHtml = track.clips
                .map((clip) => {
                const dur = clipDuration(clip);
                const left = Math.round(clip.start_sec * this.pxPerSec);
                const w = Math.max(24, Math.round(dur * this.pxPerSec));
                const selected = clip.id === this.selectedClipId ? "is-selected" : "";
                const cls = `amt-clip amt-clip-${track.id.toLowerCase()} ${selected}`;
                const waveSvg = buildClipWaveformSvg(clip.id + clip.name, clip.kind === "synth");
                return `
              <div class="${cls}" data-clip-id="${clip.id}" data-track-id="${track.id}" style="left:${left}px;width:${w}px;">
                ${waveSvg}
                <div class="amt-clip-content">
                  <span class="amt-clip-label">${escHtml(clip.name)}</span>
                  <span class="amt-clip-dur">${dur.toFixed(1)}s</span>
                </div>
                <div class="amt-clip-handle amt-handle-left" data-edge="left"></div>
                <div class="amt-clip-handle amt-handle-right" data-edge="right"></div>
              </div>
            `;
            })
                .join("");
            return `<div class="amt-lane ${track.muted ? "is-muted" : ""}" data-track="${track.id}">${clipsHtml}</div>`;
        })
            .join("");
        // Bind clip interactions (select, drag, trim)
        this.tracksHostEl.querySelectorAll(".amt-clip").forEach((el) => {
            el.onmousedown = (e) => {
                e.stopPropagation();
                const clipId = el.dataset.clipId || "";
                const found = this.findClipById(clipId);
                if (!found)
                    return;
                this.selectedClipId = clipId;
                this.renderInspector();
                this.tracksHostEl.querySelectorAll(".amt-clip").forEach((c) => c.classList.remove("is-selected"));
                el.classList.add("is-selected");
                const target = e.target;
                const edge = target.dataset.edge;
                const startX = e.clientX;
                const clip = found.clip;
                const origStart = clip.start_sec;
                const origDur = clipDuration(clip);
                const origIn = clip.kind === "file" ? clip.in_sec : 0;
                const origOut = clip.kind === "file" ? clip.out_sec : clip.duration_sec;
                const onMove = (mv) => {
                    const dxSec = (mv.clientX - startX) / this.pxPerSec;
                    if (!edge) {
                        clip.start_sec = round2(Math.max(0, origStart + dxSec));
                    }
                    else if (edge === "right") {
                        if (clip.kind === "file") {
                            clip.out_sec = round2(clamp(origOut + dxSec, clip.in_sec + 0.25, clip.source_duration));
                        }
                        else {
                            clip.duration_sec = round2(clamp(origDur + dxSec, 0.25, 120));
                        }
                    }
                    else if (edge === "left") {
                        if (clip.kind === "file") {
                            const delta = clamp(dxSec, -origIn, origOut - origIn - 0.25);
                            clip.start_sec = round2(Math.max(0, origStart + delta));
                            clip.in_sec = round2(origIn + delta);
                        }
                        else {
                            const maxShrink = origDur - 0.25;
                            const delta = clamp(dxSec, -origStart, maxShrink);
                            clip.start_sec = round2(Math.max(0, origStart + delta));
                            clip.duration_sec = round2(origDur - delta);
                        }
                    }
                    el.style.left = `${Math.round(clip.start_sec * this.pxPerSec)}px`;
                    el.style.width = `${Math.max(24, Math.round(clipDuration(clip) * this.pxPerSec))}px`;
                    const durEl = el.querySelector(".amt-clip-dur");
                    if (durEl)
                        durEl.textContent = `${clipDuration(clip).toFixed(1)}s`;
                    this.renderInspector();
                    this.updateTimecode();
                };
                const onUp = () => {
                    window.removeEventListener("mousemove", onMove);
                    window.removeEventListener("mouseup", onUp);
                    this.renderTimeline();
                    if (this.playing)
                        this.restartPlaybackFromCurrent();
                };
                window.addEventListener("mousemove", onMove);
                window.addEventListener("mouseup", onUp);
            };
        });
        this.updatePlayheadPosition();
    }
    renderInspector() {
        const found = this.findClipById(this.selectedClipId);
        if (!found) {
            this.inspectorEl.innerHTML = `
        <div class="amt-section-head">
          <span class="amt-section-title">片段检查器</span>
        </div>
        <div class="amt-inspector-empty">
          点击时间轴上的任意音频或合成器片段，即可精调起止时间、音量、淡入淡出、频率与分割。
        </div>
      `;
            return;
        }
        const { track, clip } = found;
        const isSynth = clip.kind === "synth";
        const synthOptions = SYNTH_PRESETS.map((p) => `<option value="${p.type}" ${isSynth && clip.synth_type === p.type ? "selected" : ""}>${escHtml(p.label)} (${p.type})</option>`).join("");
        this.inspectorEl.innerHTML = `
      <div class="amt-section-head">
        <span class="amt-section-title">片段检查器</span>
        <span class="amt-section-count">${track.id}</span>
      </div>
      <div class="amt-insp-body">
        <div class="amt-insp-name" title="${escHtml(clip.name)}">${escHtml(clip.name)}</div>

        <div class="amt-insp-grid">
          <label class="amt-field">
            <span>起始时间 (s)</span>
            <input type="number" id="amtInspStart" step="0.1" min="0" value="${clip.start_sec}" />
          </label>
          ${clip.kind === "file"
            ? `
            <label class="amt-field">
              <span>入点 in_sec (s)</span>
              <input type="number" id="amtInspIn" step="0.1" min="0" max="${clip.source_duration}" value="${clip.in_sec}" />
            </label>
            <label class="amt-field">
              <span>出点 out_sec (s)</span>
              <input type="number" id="amtInspOut" step="0.1" min="0.2" max="${clip.source_duration}" value="${clip.out_sec}" />
            </label>
          `
            : `
            <label class="amt-field">
              <span>持续时长 (s)</span>
              <input type="number" id="amtInspDur" step="0.1" min="0.2" max="120" value="${clip.duration_sec}" />
            </label>
          `}
          <label class="amt-field">
            <span>片段音量 (0-2)</span>
            <input type="number" id="amtInspVol" step="0.05" min="0" max="2" value="${clip.volume}" />
          </label>
          <label class="amt-field">
            <span>淡入 fade_in (s)</span>
            <input type="number" id="amtInspFadeIn" step="0.1" min="0" max="30" value="${clip.fade_in_sec}" />
          </label>
          <label class="amt-field">
            <span>淡出 fade_out (s)</span>
            <input type="number" id="amtInspFadeOut" step="0.1" min="0" max="30" value="${clip.fade_out_sec}" />
          </label>
        </div>

        ${clip.kind === "synth"
            ? `
          <div class="amt-insp-divider">合成器参数</div>
          <div class="amt-insp-grid">
            <label class="amt-field amt-field-full">
              <span>音源类型 (synth_type)</span>
              <select id="amtInspSynthType">${synthOptions}</select>
            </label>
            <label class="amt-field">
              <span>基频 freq_hz (Hz)</span>
              <input type="number" id="amtInspFreq" step="1" min="40" max="2000" value="${clip.freq_hz}" />
            </label>
            <label class="amt-field">
              <span>节拍 bpm</span>
              <input type="number" id="amtInspBpm" step="1" min="40" max="240" value="${clip.bpm}" />
            </label>
          </div>
        `
            : ""}

        <div class="amt-insp-actions">
          <button type="button" class="btn amt-insp-btn" id="amtSplitBtn">${SVG.split}<span>播放头分割</span></button>
          <button type="button" class="btn amt-insp-btn amt-danger-btn" id="amtDeleteBtn">${SVG.trash}<span>删除片段</span></button>
        </div>
      </div>
    `;
        const bindNum = (id, apply) => {
            const el = this.inspectorEl.querySelector(`#${id}`);
            if (!el)
                return;
            el.onchange = () => {
                const val = Number(el.value);
                if (!Number.isFinite(val))
                    return;
                apply(val);
                this.renderTimeline();
                this.updateTimecode();
                if (this.playing)
                    this.restartPlaybackFromCurrent();
            };
        };
        bindNum("amtInspStart", (v) => {
            clip.start_sec = round2(Math.max(0, v));
        });
        if (clip.kind === "file") {
            bindNum("amtInspIn", (v) => {
                clip.in_sec = round2(clamp(v, 0, Math.max(0, clip.out_sec - 0.2)));
            });
            bindNum("amtInspOut", (v) => {
                clip.out_sec = round2(clamp(v, clip.in_sec + 0.2, clip.source_duration));
            });
        }
        else {
            bindNum("amtInspDur", (v) => {
                clip.duration_sec = round2(clamp(v, 0.2, 120));
            });
            const synthSel = this.inspectorEl.querySelector("#amtInspSynthType");
            if (synthSel) {
                synthSel.onchange = () => {
                    clip.synth_type = synthSel.value;
                    const preset = SYNTH_PRESETS.find((p) => p.type === clip.synth_type);
                    if (preset)
                        clip.name = preset.label;
                    this.renderTimeline();
                    this.renderInspector();
                };
            }
            bindNum("amtInspFreq", (v) => {
                clip.freq_hz = round2(clamp(v, 40, 2000));
            });
            bindNum("amtInspBpm", (v) => {
                clip.bpm = Math.round(clamp(v, 40, 240));
            });
        }
        bindNum("amtInspVol", (v) => {
            clip.volume = round2(clamp(v, 0, 2));
        });
        bindNum("amtInspFadeIn", (v) => {
            clip.fade_in_sec = round2(clamp(v, 0, 30));
        });
        bindNum("amtInspFadeOut", (v) => {
            clip.fade_out_sec = round2(clamp(v, 0, 30));
        });
        const splitBtn = this.inspectorEl.querySelector("#amtSplitBtn");
        if (splitBtn)
            splitBtn.onclick = () => this.splitSelectedClip();
        const delBtn = this.inspectorEl.querySelector("#amtDeleteBtn");
        if (delBtn)
            delBtn.onclick = () => this.deleteSelectedClip();
    }
    splitSelectedClip() {
        const found = this.findClipById(this.selectedClipId);
        if (!found)
            return;
        const { track, clip } = found;
        const dur = clipDuration(clip);
        const relOffset = round2(this.playheadSec - clip.start_sec);
        if (relOffset <= 0.15 || relOffset >= dur - 0.15) {
            this.host.toast("请先将播放头移动到片段内部再执行分割");
            return;
        }
        if (clip.kind === "file") {
            const splitPoint = round2(clip.in_sec + relOffset);
            const rightClip = {
                ...clip,
                id: uid("clip"),
                start_sec: round2(this.playheadSec),
                in_sec: splitPoint,
                out_sec: clip.out_sec
            };
            clip.out_sec = splitPoint;
            track.clips.push(rightClip);
            this.selectedClipId = rightClip.id;
        }
        else {
            const rightClip = {
                ...clip,
                id: uid("synth"),
                start_sec: round2(this.playheadSec),
                duration_sec: round2(dur - relOffset)
            };
            clip.duration_sec = relOffset;
            track.clips.push(rightClip);
            this.selectedClipId = rightClip.id;
        }
        this.renderTimeline();
        this.renderInspector();
        this.host.toast("已在播放头处分割片段");
    }
    deleteSelectedClip() {
        const found = this.findClipById(this.selectedClipId);
        if (!found)
            return;
        const { track, clip } = found;
        track.clips = track.clips.filter((c) => c.id !== clip.id);
        this.selectedClipId = null;
        this.renderTimeline();
        this.renderInspector();
        this.updateTimecode();
        if (this.playing)
            this.restartPlaybackFromCurrent();
    }
    ensureAudioContext() {
        if (!this.audioCtx) {
            const Ctx = window.AudioContext || window.webkitAudioContext;
            this.audioCtx = new Ctx();
        }
        if (this.audioCtx.state === "suspended") {
            this.audioCtx.resume().catch(() => { });
        }
        return this.audioCtx;
    }
    async loadAudioBuffer(relPath) {
        if (!relPath)
            return null;
        if (this.bufferCache.has(relPath))
            return this.bufferCache.get(relPath);
        if (this.loadingBuffers.has(relPath))
            return this.loadingBuffers.get(relPath);
        const promise = (async () => {
            try {
                const url = this.host.api.fileUrl(relPath);
                const resp = await fetch(url);
                if (!resp.ok)
                    return null;
                const arr = await resp.arrayBuffer();
                const ctx = this.ensureAudioContext();
                const decoded = await ctx.decodeAudioData(arr.slice(0));
                this.bufferCache.set(relPath, decoded);
                return decoded;
            }
            catch {
                return null;
            }
            finally {
                this.loadingBuffers.delete(relPath);
            }
        })();
        this.loadingBuffers.set(relPath, promise);
        return promise;
    }
    stopActiveAudioNodes() {
        for (const node of this.activeNodes) {
            try {
                if ("stop" in node && typeof node.stop === "function") {
                    node.stop();
                }
                node.disconnect();
            }
            catch {
                // ignore already stopped nodes
            }
        }
        this.activeNodes = [];
    }
    isTrackAudible(track) {
        const anySolo = this.project.tracks.some((t) => t.solo);
        if (anySolo)
            return track.solo && !track.muted;
        return !track.muted;
    }
    async startPlayback() {
        const contentEnd = this.getContentEnd();
        if (contentEnd <= 0) {
            this.host.toast("时间轴为空，请先从左侧添加音频或合成器片段");
            return;
        }
        if (this.playheadSec >= contentEnd) {
            this.playheadSec = 0;
        }
        const ctx = this.ensureAudioContext();
        this.stopActiveAudioNodes();
        // Preload any needed file buffers
        const needed = new Set();
        for (const track of this.project.tracks) {
            if (!this.isTrackAudible(track))
                continue;
            for (const clip of track.clips) {
                if (clip.kind === "file" && clip.rel_path && !this.bufferCache.has(clip.rel_path)) {
                    needed.add(clip.rel_path);
                }
            }
        }
        if (needed.size > 0) {
            this.statusEl.textContent = "正在解码音频缓冲...";
            await Promise.all(Array.from(needed).map((r) => this.loadAudioBuffer(r)));
            if (this.destroyed)
                return;
            this.statusEl.textContent = "正在实时混音预览...";
        }
        const now = ctx.currentTime + 0.04;
        const startOffset = this.playheadSec;
        for (const track of this.project.tracks) {
            if (!this.isTrackAudible(track))
                continue;
            const trackGain = ctx.createGain();
            trackGain.gain.setValueAtTime(clamp(track.volume, 0, 1.5), now);
            const panner = ctx.createStereoPanner();
            panner.pan.setValueAtTime(clamp(track.pan, -1, 1), now);
            trackGain.connect(panner);
            panner.connect(ctx.destination);
            this.activeNodes.push(trackGain, panner);
            for (const clip of track.clips) {
                const dur = clipDuration(clip);
                const clipEnd = clip.start_sec + dur;
                if (clipEnd <= startOffset)
                    continue;
                const playDelay = Math.max(0, clip.start_sec - startOffset);
                const trimIntoClip = Math.max(0, startOffset - clip.start_sec);
                const remaining = dur - trimIntoClip;
                if (remaining <= 0.02)
                    continue;
                const clipGain = ctx.createGain();
                const peakVol = clamp(clip.volume, 0, 2);
                const t0 = now + playDelay;
                const tEnd = t0 + remaining;
                // Apply fade-in & fade-out envelope
                const fi = Math.min(clip.fade_in_sec, dur * 0.5);
                const fo = Math.min(clip.fade_out_sec, dur * 0.5);
                if (fi > 0 && trimIntoClip < fi) {
                    const startRatio = trimIntoClip / fi;
                    clipGain.gain.setValueAtTime(Math.max(0.0001, peakVol * startRatio), t0);
                    clipGain.gain.linearRampToValueAtTime(peakVol, t0 + (fi - trimIntoClip));
                }
                else {
                    clipGain.gain.setValueAtTime(peakVol, t0);
                }
                if (fo > 0) {
                    const fadeStart = Math.max(t0, tEnd - fo);
                    clipGain.gain.setValueAtTime(peakVol, fadeStart);
                    clipGain.gain.linearRampToValueAtTime(0.0001, tEnd);
                }
                clipGain.connect(trackGain);
                this.activeNodes.push(clipGain);
                if (clip.kind === "file") {
                    const buf = this.bufferCache.get(clip.rel_path);
                    if (!buf)
                        continue;
                    const src = ctx.createBufferSource();
                    src.buffer = buf;
                    src.connect(clipGain);
                    const bufOffset = clamp(clip.in_sec + trimIntoClip, 0, Math.max(0, buf.duration - 0.05));
                    src.start(t0, bufOffset, remaining);
                    this.activeNodes.push(src);
                }
                else {
                    this.scheduleSynthClip(ctx, clipGain, clip, t0, remaining, trimIntoClip);
                }
            }
        }
        this.playing = true;
        this.playStartWall = performance.now();
        this.playStartOffset = startOffset;
        this.playBtn.innerHTML = SVG.pause;
        this.statusEl.textContent = "正在实时混音预览...";
        this.tickPlayhead();
    }
    scheduleSynthClip(ctx, dest, clip, t0, remaining, trimIntoClip) {
        const tEnd = t0 + remaining;
        const baseFreq = clamp(clip.freq_hz || 220, 40, 2000);
        if (clip.synth_type === "sine" || clip.synth_type === "triangle") {
            const osc = ctx.createOscillator();
            osc.type = clip.synth_type;
            osc.frequency.setValueAtTime(baseFreq, t0);
            if (clip.synth_type === "triangle") {
                // Gentle pentatonic arpeggio movement
                const ratios = [1, 1.125, 1.25, 1.5, 1.25, 1.125];
                const step = 60 / Math.max(40, clip.bpm || this.project.bpm) / 2;
                for (let t = 0; t < remaining; t += step) {
                    const idx = Math.floor((trimIntoClip + t) / step) % ratios.length;
                    osc.frequency.setValueAtTime(baseFreq * ratios[idx], t0 + t);
                }
            }
            const g = ctx.createGain();
            g.gain.setValueAtTime(0.35, t0);
            osc.connect(g);
            g.connect(dest);
            osc.start(t0);
            osc.stop(tEnd);
            this.activeNodes.push(osc, g);
            return;
        }
        if (clip.synth_type === "ambient_chord" || clip.synth_type === "pad") {
            const ratios = clip.synth_type === "ambient_chord" ? [1, 1.25, 1.5, 1.875] : [1, 1.5, 2];
            const filter = ctx.createBiquadFilter();
            filter.type = "lowpass";
            filter.frequency.setValueAtTime(clip.synth_type === "pad" ? 900 : 1400, t0);
            filter.connect(dest);
            this.activeNodes.push(filter);
            ratios.forEach((r, idx) => {
                const osc = ctx.createOscillator();
                osc.type = clip.synth_type === "pad" ? "sawtooth" : "sine";
                osc.frequency.setValueAtTime(baseFreq * r, t0);
                osc.detune.setValueAtTime((idx - 1.5) * 6, t0);
                const g = ctx.createGain();
                g.gain.setValueAtTime(0.14 / ratios.length * 2.2, t0);
                osc.connect(g);
                g.connect(filter);
                osc.start(t0);
                osc.stop(tEnd);
                this.activeNodes.push(osc, g);
            });
            return;
        }
        if (clip.synth_type === "lo_fi_beat") {
            const bpm = clamp(clip.bpm || this.project.bpm || 90, 40, 240);
            const beatSec = 60 / bpm;
            const halfBeat = beatSec / 2;
            let stepIdx = Math.ceil(trimIntoClip / halfBeat);
            while (true) {
                const relTime = stepIdx * halfBeat - trimIntoClip;
                if (relTime >= remaining)
                    break;
                const hitTime = t0 + Math.max(0, relTime);
                const pos = stepIdx % 8;
                if (pos === 0 || pos === 4) {
                    // Kick
                    const osc = ctx.createOscillator();
                    const g = ctx.createGain();
                    osc.type = "sine";
                    osc.frequency.setValueAtTime(135, hitTime);
                    osc.frequency.exponentialRampToValueAtTime(42, hitTime + 0.14);
                    g.gain.setValueAtTime(0.65, hitTime);
                    g.gain.exponentialRampToValueAtTime(0.001, hitTime + 0.18);
                    osc.connect(g);
                    g.connect(dest);
                    osc.start(hitTime);
                    osc.stop(hitTime + 0.2);
                    this.activeNodes.push(osc, g);
                }
                else if (pos === 2 || pos === 6) {
                    // Soft snare/hat pulse
                    const osc = ctx.createOscillator();
                    const g = ctx.createGain();
                    osc.type = "triangle";
                    osc.frequency.setValueAtTime(baseFreq * 2.4, hitTime);
                    g.gain.setValueAtTime(0.22, hitTime);
                    g.gain.exponentialRampToValueAtTime(0.001, hitTime + 0.09);
                    osc.connect(g);
                    g.connect(dest);
                    osc.start(hitTime);
                    osc.stop(hitTime + 0.1);
                    this.activeNodes.push(osc, g);
                }
                stepIdx++;
            }
        }
    }
    tickPlayhead() {
        if (!this.playing || this.destroyed)
            return;
        const elapsed = (performance.now() - this.playStartWall) / 1000;
        this.playheadSec = round2(this.playStartOffset + elapsed);
        const contentEnd = this.getContentEnd();
        if (this.playheadSec >= contentEnd && contentEnd > 0) {
            this.playheadSec = contentEnd;
            this.stopPlayback(false);
            return;
        }
        this.updatePlayheadPosition();
        this.updateTimecode();
        this.rafId = requestAnimationFrame(() => this.tickPlayhead());
    }
    togglePlay() {
        if (this.playing) {
            this.stopPlayback(false);
        }
        else {
            this.startPlayback();
        }
    }
    restartPlaybackFromCurrent() {
        if (!this.playing)
            return;
        this.stopPlayback(false);
        this.startPlayback();
    }
    stopPlayback(resetToZero) {
        this.playing = false;
        if (this.rafId) {
            cancelAnimationFrame(this.rafId);
            this.rafId = 0;
        }
        this.stopActiveAudioNodes();
        if (resetToZero) {
            this.playheadSec = 0;
        }
        if (this.playBtn)
            this.playBtn.innerHTML = SVG.play;
        if (this.statusEl)
            this.statusEl.textContent = "就绪 · 空格播放/暂停 · 拖动片段调整位置与边缘裁剪";
        this.updatePlayheadPosition();
        this.updateTimecode();
    }
    seekTo(sec) {
        this.playheadSec = round2(Math.max(0, sec));
        this.updatePlayheadPosition();
        this.updateTimecode();
        if (this.playing) {
            this.restartPlaybackFromCurrent();
        }
    }
    updatePlayheadPosition() {
        if (!this.playheadEl)
            return;
        const x = Math.round(this.playheadSec * this.pxPerSec);
        this.playheadEl.style.left = `${x}px`;
    }
    updateTimecode() {
        if (!this.timecodeEl)
            return;
        const total = this.getContentEnd();
        this.timecodeEl.textContent = `${formatTimecode(this.playheadSec)} / ${formatTimecode(total)}`;
    }
    async loadSavedProjects() {
        try {
            const res = await this.host.api.post("/studio/audio-multitrack/list", {
                root: this.host.api.root
            });
            this.savedProjects = Array.isArray(res?.projects) ? res.projects : [];
            this.refreshProjectSelect();
        }
        catch {
            // Backend list optional on initial load
        }
    }
    refreshProjectSelect() {
        if (!this.projectSelect)
            return;
        const opts = [`<option value="">已保存工程 (${this.savedProjects.length})</option>`];
        for (const p of this.savedProjects) {
            const selected = p.id === this.project.id ? "selected" : "";
            opts.push(`<option value="${escHtml(p.id)}" ${selected}>${escHtml(p.title || p.id)}</option>`);
        }
        this.projectSelect.innerHTML = opts.join("");
    }
    async saveProject() {
        try {
            this.statusEl.textContent = "正在保存工程...";
            const res = await this.host.api.post("/studio/audio-multitrack/save", {
                root: this.host.api.root,
                project: this.project
            });
            if (res?.id)
                this.project.id = res.id;
            this.host.toast("多轨音频工程已保存");
            this.statusEl.textContent = "工程保存成功";
            await this.loadSavedProjects();
        }
        catch (err) {
            const msg = err instanceof Error ? err.message : String(err);
            this.host.toast(`保存失败: ${msg}`);
            this.statusEl.textContent = "保存失败";
        }
    }
    async renderProject() {
        if (this.getContentEnd() <= 0) {
            this.host.toast("请先在时间轴中添加至少一个片段");
            return;
        }
        try {
            this.statusEl.textContent = `正在合成导出 ${this.exportFormat.toUpperCase()}...`;
            this.host.toast(`正在合成导出 ${this.exportFormat.toUpperCase()}，请稍候...`);
            const res = await this.host.api.post("/studio/audio-multitrack/render", {
                root: this.host.api.root,
                project: this.project,
                format: this.exportFormat
            });
            this.statusEl.textContent = `导出完成: ${res.filename || "已入库"}`;
            this.host.toast(`合成导出成功: ${res.filename || this.exportFormat.toUpperCase()}`);
            if (this.host.onExportDone) {
                this.host.onExportDone(res);
            }
        }
        catch (err) {
            const msg = err instanceof Error ? err.message : String(err);
            this.host.toast(`合成导出失败: ${msg}`);
            this.statusEl.textContent = "合成导出失败";
        }
    }
}
export function mountAudioMultiTrack(container, host) {
    return new AudioMultiTrackStudio(container, host);
}
window.MomentAudioMultiTrack = { mountAudioMultiTrack };
