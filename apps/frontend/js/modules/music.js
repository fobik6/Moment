import { api, state, $, invalidateViewCache } from "./state.js";
import { ICONS, toast, escHtml, mediaPath, mediaRel, mediaName, fileExt, formatSize, refreshSummary, setNavBadge, showConfirmDialog } from "./ui.js";
import { mountAudioMultiTrack } from "./audio_multitrack.js";
import { renderChannelEmptyState } from "./gallery.js";
let audioMultiTrackInstance = null;
const MUSIC_ICONS = {
    immersive: (s = 15) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><path d="M3 18v-6a9 9 0 0 1 18 0v6"/><path d="M21 19a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3zM3 19a2 2 0 0 0 2 2h1a2 2 0 0 0 2-2v-3a2 2 0 0 0-2-2H3z"/></svg>`,
    lyrics: (s = 15) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><line x1="4" y1="7" x2="16" y2="7"/><line x1="4" y1="12" x2="20" y2="12"/><line x1="4" y1="17" x2="13" y2="17"/><circle cx="18.5" cy="17.5" r="2.5"/></svg>`,
    floating: (s = 15) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><rect x="2" y="5" width="20" height="14" rx="3"/><line x1="6" y1="13" x2="12" y2="13"/><line x1="15" y1="13" x2="18" y2="13"/><line x1="6" y1="16" x2="18" y2="16"/></svg>`,
    repeat: (s = 15) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><polyline points="17 1 21 5 17 9"/><path d="M3 11V9a4 4 0 0 1 4-4h14"/><polyline points="7 23 3 19 7 15"/><path d="M21 13v2a4 4 0 0 1-4 4H3"/></svg>`,
    volume: (s = 15) => `<svg width="${s}" height="${s}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><path d="M15.54 8.46a5 5 0 0 1 0 7.07"/><path d="M19.07 4.93a10 10 0 0 1 0 14.14"/></svg>`
};
const lyricsState = {
    trackId: null,
    lines: [],
    rawLrc: "",
    source: "",
    activeIdx: -1,
    loading: false,
    floatingEnabled: true,
    immersiveOpen: false,
    editorOpen: false,
    userScrollUntil: 0,
    rafId: 0
};
let activeAudioCtx = {
    audio: null,
    playTrack: null,
    playPrev: null,
    playNext: null,
    toggleLoop: null,
    fmtClock: (sec) => {
        const s = Number(sec);
        if (!Number.isFinite(s) || s < 0)
            return "00:00";
        const m = Math.floor(s / 60);
        const r = Math.floor(s % 60);
        return String(m).padStart(2, "0") + ":" + String(r).padStart(2, "0");
    }
};
let immersiveKeyBound = false;
function formatLrcTimestamp(sec) {
    const s = Math.max(0, Number(sec) || 0);
    const m = Math.floor(s / 60);
    const rem = s % 60;
    const whole = Math.floor(rem);
    const cs = Math.floor((rem - whole) * 100);
    return `[${String(m).padStart(2, "0")}:${String(whole).padStart(2, "0")}.${String(cs).padStart(2, "0")}]`;
}
function parseLrcText(raw) {
    if (!raw || typeof raw !== "string")
        return [];
    const out = [];
    const timeRe = /\[(\d{1,2}):(\d{2})(?:[.:](\d{1,3}))?\]/g;
    for (const rawLine of raw.split(/\r?\n/)) {
        const line = rawLine.trim();
        if (!line)
            continue;
        const times = [];
        let match;
        timeRe.lastIndex = 0;
        while ((match = timeRe.exec(line)) !== null) {
            const mins = parseInt(match[1], 10) || 0;
            const secs = parseInt(match[2], 10) || 0;
            const fracStr = match[3] || "0";
            const frac = fracStr.length === 3 ? parseInt(fracStr, 10) / 1000 : parseInt(fracStr, 10) / 100;
            times.push(mins * 60 + secs + frac);
        }
        const text = line.replace(timeRe, "").trim();
        if (!times.length || !text)
            continue;
        for (const t of times) {
            out.push({ time: Number(t.toFixed(3)), text });
        }
    }
    out.sort((a, b) => a.time - b.time);
    return out;
}
function normalizeLyricsLines(res) {
    if (res && Array.isArray(res.lines) && res.lines.length) {
        return res.lines
            .map((item) => {
            const time = Number(item.time != null ? item.time : (item.time_sec != null ? item.time_sec : item.t));
            const text = String(item.text != null ? item.text : (item.line || "")).trim();
            return Number.isFinite(time) && text ? { time, text } : null;
        })
            .filter(Boolean)
            .sort((a, b) => a.time - b.time);
    }
    const raw = (res && (res.raw_lrc || res.rawLrc || res.lrc)) || "";
    return parseLrcText(raw);
}
function formatLinesToLrc(lines) {
    if (!Array.isArray(lines) || !lines.length)
        return "";
    return lines.map((l) => `${formatLrcTimestamp(l.time)} ${l.text}`).join("\n");
}
function mapLyricsSourceLabel(source) {
    const s = String(source || "").toLowerCase().trim();
    if (!s)
        return "";
    if (["doc", "sidecar", "lrc", "file", "parsed", "document"].includes(s))
        return "已解析文档";
    if (["embedded", "id3", "tag", "metadata"].includes(s))
        return "内嵌歌词";
    if (["saved", "custom", "manual", "user"].includes(s))
        return "已保存";
    if (["generated", "ai", "auto", "smart", "fallback"].includes(s))
        return "智能生成";
    return source;
}
function buildBouncingCharsHtml(text) {
    const chars = Array.from(String(text || ""));
    if (!chars.length)
        return "";
    // Cap per-character spans for very long lines to stay ultra-smooth at 60fps
    if (chars.length > 48) {
        return `<span class="lyric-char" style="--char-i:0">${escHtml(text)}</span>`;
    }
    return chars
        .map((ch, idx) => {
        const display = ch === " " ? "&nbsp;" : escHtml(ch);
        return `<span class="lyric-char" style="--char-i:${idx}">${display}</span>`;
    })
        .join("");
}
function findActiveLyricIndex(lines, currentTime) {
    if (!Array.isArray(lines) || !lines.length)
        return -1;
    const t = Number(currentTime) || 0;
    let idx = -1;
    for (let i = 0; i < lines.length; i++) {
        if (lines[i].time <= t + 0.08) {
            idx = i;
        }
        else {
            break;
        }
    }
    return idx;
}
function ensureFloatingLyricsBar() {
    let bar = $("floatingLyricsBar");
    if (bar)
        return bar;
    bar = document.createElement("div");
    bar.id = "floatingLyricsBar";
    bar.className = "floating-lyrics-bar";
    bar.setAttribute("aria-live", "polite");
    bar.innerHTML = `
    <div class="floating-lyrics-pill">
      <span class="floating-lyrics-eq" aria-hidden="true"><i></i><i></i><i></i></span>
      <span class="floating-lyrics-text" id="floatingLyricsText"></span>
    </div>
  `;
    document.body.appendChild(bar);
    return bar;
}
function updateFloatingLyricsBar() {
    const bar = ensureFloatingLyricsBar();
    const textEl = $("floatingLyricsText");
    const audio = activeAudioCtx.audio;
    const isPlaying = Boolean(audio && !audio.paused && !audio.ended);
    const activeLine = lyricsState.activeIdx >= 0 ? lyricsState.lines[lyricsState.activeIdx] : null;
    const shouldShow = Boolean(lyricsState.floatingEnabled &&
        !lyricsState.immersiveOpen &&
        state.currentTrack &&
        activeLine &&
        activeLine.text &&
        isPlaying);
    bar.classList.toggle("is-visible", shouldShow);
    bar.classList.toggle("is-playing", isPlaying);
    if (shouldShow && textEl) {
        const key = `${lyricsState.trackId}:${lyricsState.activeIdx}:${activeLine.text}`;
        if (textEl.dataset.lyricKey !== key) {
            textEl.dataset.lyricKey = key;
            textEl.innerHTML = buildBouncingCharsHtml(activeLine.text);
            textEl.classList.remove("is-bouncing");
            void textEl.offsetWidth;
            textEl.classList.add("is-bouncing");
        }
    }
}
function updateMiniCardLyric() {
    const miniEl = $("musicMiniLyric");
    if (!miniEl)
        return;
    if (lyricsState.loading) {
        miniEl.textContent = "正在解析同步歌词...";
        return;
    }
    const activeLine = lyricsState.activeIdx >= 0 ? lyricsState.lines[lyricsState.activeIdx] : null;
    if (activeLine && activeLine.text) {
        miniEl.textContent = activeLine.text;
    }
    else if (lyricsState.lines.length) {
        miniEl.textContent = lyricsState.lines[0].text;
    }
    else if (state.currentTrack) {
        miniEl.textContent = "点击「沉浸听歌」或「解析歌词」开启同步歌词";
    }
    else {
        miniEl.textContent = "支持同步跳动歌词 · 点击沉浸听歌进入全屏舞台";
    }
}
function ensureImmersiveOverlay() {
    let overlay = $("immersiveMusicOverlay");
    if (overlay)
        return overlay;
    overlay = document.createElement("div");
    overlay.id = "immersiveMusicOverlay";
    overlay.className = "imm-overlay";
    overlay.setAttribute("role", "dialog");
    overlay.setAttribute("aria-modal", "true");
    overlay.setAttribute("aria-label", "沉浸式听歌");
    overlay.innerHTML = `
    <div class="imm-backdrop" aria-hidden="true">
      <div class="imm-orb imm-orb-1"></div>
      <div class="imm-orb imm-orb-2"></div>
      <div class="imm-orb imm-orb-3"></div>
      <div class="imm-backdrop-scrim"></div>
    </div>

    <div class="imm-shell">
      <header class="imm-topbar">
        <div class="imm-topbar-left">
          <div class="imm-track-heading">
            <span class="imm-title" id="immTrackTitle">未选择曲目</span>
            <span class="imm-source-badge" id="immSourceBadge">等待解析</span>
          </div>
        </div>
        <div class="imm-topbar-actions">
          <button type="button" class="btn imm-top-btn" id="immRegenBtn" title="重新生成歌词">
            ${ICONS.sparkles(14)}<span>重新生成歌词</span>
          </button>
          <button type="button" class="btn imm-top-btn" id="immEditBtn" title="编辑 LRC 歌词">
            ${ICONS.pencil(14)}<span>编辑歌词</span>
          </button>
          <button type="button" class="btn imm-top-btn" id="immFloatToggleBtn" title="开关桌面跳动歌词">
            ${MUSIC_ICONS.floating(14)}<span>桌面跳动歌词</span>
          </button>
          <button type="button" class="btn imm-top-btn imm-exit-btn" id="immExitBtn" title="退出沉浸 (Esc)">
            ${ICONS.x(14)}<span>退出沉浸</span>
          </button>
        </div>
      </header>

      <div class="imm-stage-grid">
        <section class="imm-left-stage">
          <div class="imm-vinyl-stage">
            <div class="imm-eq-ring imm-eq-ring-1" aria-hidden="true"></div>
            <div class="imm-eq-ring imm-eq-ring-2" aria-hidden="true"></div>
            <div class="imm-eq-ring imm-eq-ring-3" aria-hidden="true"></div>
            <div class="imm-vinyl-disc" id="immVinylDisc">
              <div class="imm-vinyl-core">
                <div class="imm-vinyl-spindle"></div>
              </div>
            </div>
          </div>

          <div class="imm-meta-block">
            <div class="imm-meta-name" id="immMetaName">选择一首曲目开始沉浸聆听</div>
            <div class="imm-meta-sub" id="immMetaSub">Hi-Fi 无损液态玻璃舞台 · 空格键播放/暂停</div>
          </div>

          <div class="imm-progress-wrap">
            <div class="imm-progress-track" id="immProgressTrack" role="slider" aria-label="播放进度">
              <div class="imm-progress-fill" id="immProgressFill"></div>
              <div class="imm-progress-thumb" id="immProgressThumb"></div>
            </div>
            <div class="imm-time-row">
              <span id="immCurTime">00:00</span>
              <span id="immDurTime">00:00</span>
            </div>
          </div>

          <div class="imm-controls-row">
            <button type="button" class="btn btn-icon imm-ctrl-btn" id="immLoopBtn" title="单曲循环">
              ${MUSIC_ICONS.repeat(16)}
            </button>
            <div class="imm-transport">
              <button type="button" class="btn btn-icon imm-ctrl-btn" id="immPrevBtn" title="上一首">
                ${ICONS.prev(18)}
              </button>
              <button type="button" class="btn btn-primary imm-play-btn" id="immPlayBtn" title="播放/暂停 (Space)">
                ${ICONS.play(20)}
              </button>
              <button type="button" class="btn btn-icon imm-ctrl-btn" id="immNextBtn" title="下一首">
                ${ICONS.next(18)}
              </button>
            </div>
            <div class="imm-vol-wrap">
              ${MUSIC_ICONS.volume(16)}
              <input class="imm-vol-slider" id="immVolSlider" type="range" min="0" max="1" step="0.02" value="0.85" title="音量" />
            </div>
          </div>
        </section>

        <section class="imm-right-stage">
          <div class="imm-lyrics-viewport" id="immLyricsViewport">
            <div class="imm-lyrics-list" id="immLyricsList"></div>
          </div>
        </section>
      </div>
    </div>

    <div class="imm-editor-drawer" id="immEditorDrawer" aria-hidden="true">
      <div class="imm-editor-card">
        <div class="imm-editor-header">
          <div>
            <div class="imm-editor-title">编辑 LRC 同步歌词</div>
            <div class="imm-editor-sub">支持标准 [mm:ss.xx] 时间轴格式，保存后立即同步生效</div>
          </div>
          <button type="button" class="btn btn-icon imm-ctrl-btn" id="immEditorCloseBtn" title="关闭编辑器">
            ${ICONS.x(15)}
          </button>
        </div>
        <textarea class="imm-editor-textarea" id="immEditorTextarea" spellcheck="false" placeholder="[00:00.00] 在此输入或调整歌词时间轴..."></textarea>
        <div class="imm-editor-footer">
          <button type="button" class="btn" id="immEditorCancelBtn">取消</button>
          <button type="button" class="btn btn-primary" id="immEditorSaveBtn">保存歌词</button>
        </div>
      </div>
    </div>
  `;
    document.body.appendChild(overlay);
    // Bind overlay controls once
    const viewport = $("immLyricsViewport");
    viewport.addEventListener("wheel", () => {
        lyricsState.userScrollUntil = Date.now() + 3500;
    }, { passive: true });
    viewport.addEventListener("touchstart", () => {
        lyricsState.userScrollUntil = Date.now() + 3500;
    }, { passive: true });
    $("immExitBtn").onclick = () => closeImmersiveListening();
    $("immFloatToggleBtn").onclick = () => {
        lyricsState.floatingEnabled = !lyricsState.floatingEnabled;
        $("immFloatToggleBtn").classList.toggle("is-active", lyricsState.floatingEnabled);
        updateFloatingLyricsBar();
        toast(lyricsState.floatingEnabled ? "已开启桌面跳动歌词" : "已关闭桌面跳动歌词");
    };
    $("immFloatToggleBtn").classList.toggle("is-active", lyricsState.floatingEnabled);
    $("immRegenBtn").onclick = () => {
        if (!state.currentTrack) {
            toast("请先选择一首曲目");
            return;
        }
        fetchTrackLyrics(state.currentTrack, true);
    };
    $("immEditBtn").onclick = () => {
        if (!state.currentTrack) {
            toast("请先选择一首曲目");
            return;
        }
        openLyricsEditor();
    };
    $("immEditorCloseBtn").onclick = () => closeLyricsEditor();
    $("immEditorCancelBtn").onclick = () => closeLyricsEditor();
    $("immEditorSaveBtn").onclick = async () => {
        if (!state.currentTrack)
            return;
        const rawLrc = $("immEditorTextarea").value || "";
        const saveBtn = $("immEditorSaveBtn");
        saveBtn.disabled = true;
        saveBtn.textContent = "保存中...";
        try {
            const res = await api.musicLyricsSave(api.root, state.currentTrack.id, rawLrc);
            const parsed = normalizeLyricsLines(res && res.lines ? res : { raw_lrc: rawLrc });
            lyricsState.lines = parsed;
            lyricsState.rawLrc = (res && (res.raw_lrc || res.rawLrc)) || rawLrc;
            lyricsState.source = mapLyricsSourceLabel((res && res.source) || "saved");
            lyricsState.activeIdx = -1;
            renderImmersiveLyricsList();
            syncLyricsToAudio(true);
            closeLyricsEditor();
            toast("歌词已保存");
        }
        catch (err) {
            toast("保存歌词失败: " + err.message);
        }
        finally {
            saveBtn.disabled = false;
            saveBtn.textContent = "保存歌词";
        }
    };
    $("immPlayBtn").onclick = () => {
        const audio = activeAudioCtx.audio;
        if (!audio)
            return;
        if (!audio.src && state.music.length && activeAudioCtx.playTrack) {
            activeAudioCtx.playTrack(state.music[0]);
        }
        else if (audio.paused) {
            audio.play().catch(() => { });
        }
        else {
            audio.pause();
        }
    };
    $("immPrevBtn").onclick = () => {
        if (activeAudioCtx.playPrev)
            activeAudioCtx.playPrev();
    };
    $("immNextBtn").onclick = () => {
        if (activeAudioCtx.playNext)
            activeAudioCtx.playNext();
    };
    $("immLoopBtn").onclick = () => {
        if (activeAudioCtx.toggleLoop)
            activeAudioCtx.toggleLoop();
    };
    $("immVolSlider").addEventListener("input", (e) => {
        const val = parseFloat(e.target.value);
        if (activeAudioCtx.audio && Number.isFinite(val)) {
            activeAudioCtx.audio.volume = val;
        }
        const cardSlider = $("musicVolSlider");
        if (cardSlider)
            cardSlider.value = String(val);
    });
    // Progress bar scrub
    const progressTrack = $("immProgressTrack");
    let scrubbing = false;
    const scrubToClientX = (clientX) => {
        const audio = activeAudioCtx.audio;
        if (!audio || !audio.duration || !Number.isFinite(audio.duration))
            return;
        const rect = progressTrack.getBoundingClientRect();
        const ratio = Math.max(0, Math.min(1, (clientX - rect.left) / Math.max(1, rect.width)));
        audio.currentTime = ratio * audio.duration;
        syncImmersiveProgress();
        syncLyricsToAudio(true);
    };
    progressTrack.addEventListener("mousedown", (e) => {
        scrubbing = true;
        scrubToClientX(e.clientX);
    });
    window.addEventListener("mousemove", (e) => {
        if (scrubbing)
            scrubToClientX(e.clientX);
    });
    window.addEventListener("mouseup", () => {
        scrubbing = false;
    });
    if (!immersiveKeyBound) {
        immersiveKeyBound = true;
        window.addEventListener("keydown", (e) => {
            if (!lyricsState.immersiveOpen)
                return;
            const tag = (e.target && e.target.tagName) ? e.target.tagName.toUpperCase() : "";
            if (e.key === "Escape") {
                e.preventDefault();
                if (lyricsState.editorOpen) {
                    closeLyricsEditor();
                }
                else {
                    closeImmersiveListening();
                }
                return;
            }
            if (e.code === "Space" && tag !== "TEXTAREA" && tag !== "INPUT") {
                e.preventDefault();
                const playBtn = $("immPlayBtn");
                if (playBtn)
                    playBtn.click();
            }
        });
    }
    return overlay;
}
function openLyricsEditor() {
    const drawer = $("immEditorDrawer");
    const ta = $("immEditorTextarea");
    if (!drawer || !ta)
        return;
    ta.value = lyricsState.rawLrc || formatLinesToLrc(lyricsState.lines);
    lyricsState.editorOpen = true;
    drawer.classList.add("open");
    drawer.setAttribute("aria-hidden", "false");
    setTimeout(() => ta.focus(), 60);
}
function closeLyricsEditor() {
    const drawer = $("immEditorDrawer");
    if (!drawer)
        return;
    lyricsState.editorOpen = false;
    drawer.classList.remove("open");
    drawer.setAttribute("aria-hidden", "true");
}
function updateImmersiveHeaderAndMeta() {
    const track = state.currentTrack;
    const titleEl = $("immTrackTitle");
    const metaNameEl = $("immMetaName");
    const metaSubEl = $("immMetaSub");
    const badgeEl = $("immSourceBadge");
    if (titleEl)
        titleEl.textContent = track ? mediaName(track) : "未选择曲目";
    if (metaNameEl)
        metaNameEl.textContent = track ? mediaName(track) : "选择一首曲目开始沉浸聆听";
    if (metaSubEl) {
        metaSubEl.textContent = track
            ? `${fileExt(track) || "AUDIO"} · 点击任意歌词即可精准跳转`
            : "Hi-Fi 无损液态玻璃舞台 · 空格键播放/暂停";
    }
    if (badgeEl) {
        if (lyricsState.loading) {
            badgeEl.textContent = "解析中...";
            badgeEl.className = "imm-source-badge is-loading";
        }
        else if (lyricsState.source) {
            badgeEl.textContent = lyricsState.source;
            badgeEl.className = "imm-source-badge is-ready";
        }
        else {
            badgeEl.textContent = "暂无歌词";
            badgeEl.className = "imm-source-badge";
        }
    }
}
function renderImmersiveLyricsList() {
    const listEl = $("immLyricsList");
    if (!listEl)
        return;
    updateImmersiveHeaderAndMeta();
    if (lyricsState.loading) {
        listEl.innerHTML = `<div class="imm-lyrics-empty">正在解析同步歌词...</div>`;
        updateMiniCardLyric();
        return;
    }
    if (!lyricsState.lines.length) {
        listEl.innerHTML = `<div class="imm-lyrics-empty">暂无同步歌词，可点击上方「重新生成歌词」或「编辑歌词」</div>`;
        updateMiniCardLyric();
        updateFloatingLyricsBar();
        return;
    }
    listEl.innerHTML = "";
    lyricsState.lines.forEach((line, idx) => {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "imm-lyric-line is-upcoming";
        btn.dataset.idx = String(idx);
        btn.dataset.time = String(line.time);
        btn.innerHTML = `<span class="imm-lyric-text">${escHtml(line.text)}</span>`;
        btn.onclick = () => {
            const audio = activeAudioCtx.audio;
            if (!audio)
                return;
            audio.currentTime = Math.max(0, line.time);
            if (audio.paused)
                audio.play().catch(() => { });
            lyricsState.userScrollUntil = 0;
            syncImmersiveProgress();
            syncLyricsToAudio(true);
        };
        listEl.appendChild(btn);
    });
    updateMiniCardLyric();
}
function syncImmersivePlaybackState() {
    const overlay = $("immersiveMusicOverlay");
    const audio = activeAudioCtx.audio;
    const playing = Boolean(audio && !audio.paused && !audio.ended);
    if (overlay) {
        overlay.classList.toggle("is-playing", playing);
        const disc = $("immVinylDisc");
        if (disc)
            disc.classList.toggle("playing", playing);
        const playBtn = $("immPlayBtn");
        if (playBtn)
            playBtn.innerHTML = playing ? ICONS.pause(20) : ICONS.play(20);
        const loopBtn = $("immLoopBtn");
        if (loopBtn && audio)
            loopBtn.classList.toggle("is-active", Boolean(audio.loop));
        const volSlider = $("immVolSlider");
        if (volSlider && audio)
            volSlider.value = String(audio.volume);
    }
    updateFloatingLyricsBar();
}
function syncImmersiveProgress() {
    const audio = activeAudioCtx.audio;
    if (!audio)
        return;
    const cur = Number(audio.currentTime) || 0;
    const dur = Number(audio.duration) || 0;
    const ratio = dur > 0 ? Math.max(0, Math.min(1, cur / dur)) : 0;
    const pct = (ratio * 100).toFixed(3) + "%";
    const fillEl = $("immProgressFill");
    const thumbEl = $("immProgressThumb");
    const curEl = $("immCurTime");
    const durEl = $("immDurTime");
    if (fillEl)
        fillEl.style.width = pct;
    if (thumbEl)
        thumbEl.style.left = pct;
    if (curEl)
        curEl.textContent = activeAudioCtx.fmtClock(cur);
    if (durEl && dur > 0)
        durEl.textContent = activeAudioCtx.fmtClock(dur);
}
function syncLyricsToAudio(forceScroll = false) {
    const audio = activeAudioCtx.audio;
    if (!audio)
        return;
    const nextIdx = findActiveLyricIndex(lyricsState.lines, audio.currentTime);
    const changed = nextIdx !== lyricsState.activeIdx;
    if (changed) {
        lyricsState.activeIdx = nextIdx;
    }
    const listEl = $("immLyricsList");
    if (listEl && lyricsState.lines.length) {
        const items = listEl.querySelectorAll(".imm-lyric-line");
        items.forEach((el, i) => {
            const isAct = i === lyricsState.activeIdx;
            const isPast = lyricsState.activeIdx >= 0 && i < lyricsState.activeIdx;
            const isUp = lyricsState.activeIdx < 0 || i > lyricsState.activeIdx;
            el.classList.toggle("is-active", isAct);
            el.classList.toggle("is-past", isPast);
            el.classList.toggle("is-upcoming", isUp);
            const textSpan = el.querySelector(".imm-lyric-text");
            if (textSpan) {
                if (isAct && (changed || !textSpan.dataset.bounced)) {
                    textSpan.dataset.bounced = "1";
                    textSpan.innerHTML = buildBouncingCharsHtml(lyricsState.lines[i].text);
                    el.classList.remove("is-pop");
                    void el.offsetWidth;
                    el.classList.add("is-pop");
                }
                else if (!isAct && textSpan.dataset.bounced) {
                    delete textSpan.dataset.bounced;
                    textSpan.textContent = lyricsState.lines[i].text;
                    el.classList.remove("is-pop");
                }
            }
        });
        if ((changed || forceScroll) && lyricsState.immersiveOpen && lyricsState.activeIdx >= 0 && Date.now() >= lyricsState.userScrollUntil) {
            const activeEl = items[lyricsState.activeIdx];
            const viewport = $("immLyricsViewport");
            if (activeEl && viewport) {
                const targetTop = activeEl.offsetTop - (viewport.clientHeight / 2) + (activeEl.clientHeight / 2);
                viewport.scrollTo({ top: Math.max(0, targetTop), behavior: forceScroll ? "auto" : "smooth" });
            }
        }
    }
    if (changed || forceScroll) {
        updateMiniCardLyric();
        updateFloatingLyricsBar();
    }
}
function startLyricsSyncLoop() {
    if (lyricsState.rafId)
        return;
    const tick = () => {
        lyricsState.rafId = 0;
        const audio = activeAudioCtx.audio;
        if (!audio || audio.paused || audio.ended)
            return;
        if (lyricsState.immersiveOpen) {
            syncImmersiveProgress();
        }
        syncLyricsToAudio(false);
        lyricsState.rafId = requestAnimationFrame(tick);
    };
    lyricsState.rafId = requestAnimationFrame(tick);
}
function stopLyricsSyncLoop() {
    if (lyricsState.rafId) {
        cancelAnimationFrame(lyricsState.rafId);
        lyricsState.rafId = 0;
    }
}
async function fetchTrackLyrics(track, regenerate = false) {
    if (!track || !track.id)
        return;
    lyricsState.trackId = track.id;
    lyricsState.loading = true;
    lyricsState.activeIdx = -1;
    if (regenerate) {
        lyricsState.lines = [];
    }
    updateImmersiveHeaderAndMeta();
    renderImmersiveLyricsList();
    try {
        const res = await api.musicLyrics(api.root, track.id, regenerate);
        if (lyricsState.trackId !== track.id)
            return;
        const lines = normalizeLyricsLines(res);
        lyricsState.lines = lines;
        lyricsState.rawLrc = (res && (res.raw_lrc || res.rawLrc || res.lrc)) || formatLinesToLrc(lines);
        lyricsState.source = mapLyricsSourceLabel((res && (res.source_label || res.source)) || (lines.length ? "generated" : ""));
        lyricsState.loading = false;
        renderImmersiveLyricsList();
        syncLyricsToAudio(true);
        if (regenerate) {
            toast(lines.length ? "已重新生成同步歌词" : "未能生成歌词");
        }
    }
    catch (err) {
        if (lyricsState.trackId !== track.id)
            return;
        lyricsState.loading = false;
        lyricsState.lines = [];
        lyricsState.rawLrc = "";
        lyricsState.source = "";
        renderImmersiveLyricsList();
        if (regenerate) {
            toast("解析歌词失败: " + err.message);
        }
    }
}
function openImmersiveListening() {
    if (!state.currentTrack && state.music.length && activeAudioCtx.playTrack) {
        activeAudioCtx.playTrack(state.music[0]);
    }
    const overlay = ensureImmersiveOverlay();
    lyricsState.immersiveOpen = true;
    overlay.classList.add("open");
    updateImmersiveHeaderAndMeta();
    syncImmersivePlaybackState();
    syncImmersiveProgress();
    if (state.currentTrack && lyricsState.trackId !== state.currentTrack.id) {
        fetchTrackLyrics(state.currentTrack, false);
    }
    else {
        renderImmersiveLyricsList();
        syncLyricsToAudio(true);
    }
    updateFloatingLyricsBar();
}
function closeImmersiveListening() {
    const overlay = $("immersiveMusicOverlay");
    closeLyricsEditor();
    lyricsState.immersiveOpen = false;
    if (overlay)
        overlay.classList.remove("open");
    updateFloatingLyricsBar();
}
function closeAudioMultiTrackStudio() {
    if (audioMultiTrackInstance) {
        try {
            audioMultiTrackInstance.destroy();
        }
        catch (_) {
        }
        audioMultiTrackInstance = null;
    }
}
export async function openAudioMultiTrackStudio() {
    closeAudioMultiTrackStudio();
    const actions = $("toolbarActions");
    if (actions)
        actions.innerHTML = "";
    const prevAudio = $("musicAudio");
    const currentStillExists = Boolean(state.currentTrack && state.music.some(t => t.id === state.currentTrack.id));
    if (!currentStillExists) {
        if (prevAudio) {
            prevAudio.pause();
            prevAudio.removeAttribute("src");
            prevAudio.load();
        }
        state.currentTrack = null;
        lyricsState.trackId = null;
        lyricsState.lines = [];
        lyricsState.activeIdx = -1;
        stopLyricsSyncLoop();
    }
    const area = $("contentArea");
    if (!area)
        return;
    if (!Array.isArray(state.music) || !state.music.length) {
        try {
            const res = await api.post("/library/music/list", { root: api.root });
            state.music = res.items || res.tracks || (Array.isArray(res) ? res : []);
        }
        catch (_) {
            state.music = [];
        }
    }
    audioMultiTrackInstance = mountAudioMultiTrack(area, {
        api,
        musicItems: state.music,
        toast,
        onExportDone: async () => {
            await refreshSummary();
            try {
                const res = await api.post("/library/music/list", { root: api.root });
                state.music = res.items || res.tracks || (Array.isArray(res) ? res : []);
                setNavBadge("cntMusic", state.music.length);
            }
            catch (_) {
            }
        },
        onExit: async () => {
            closeAudioMultiTrackStudio();
            const tb = $("toolbarActions");
            if (tb)
                tb.innerHTML = "";
            await loadMusicView();
        }
    });
}
// Music Channel + Audio Studio
export async function loadMusicView() {
    closeAudioMultiTrackStudio();
    const actions = $("toolbarActions");
    actions.innerHTML = "";
    const importMusicBtn = document.createElement("button");
    importMusicBtn.type = "button";
    importMusicBtn.className = "btn";
    importMusicBtn.innerHTML = `${ICONS.plus(14)}<span>导入音乐</span>`;
    importMusicBtn.onclick = async () => {
        const paths = await api.pickFiles("Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.ogg|All Files (*.*)|*.*", true);
        if (!paths || !paths.length)
            return;
        try {
            await api.post("/library/music/import", { root: api.root, paths });
            toast("已导入 " + paths.length + " 首音乐");
            await refreshSummary();
            await loadMusicView();
        }
        catch (err) {
            toast("导入失败: " + err.message);
        }
    };
    const immersiveBtn = document.createElement("button");
    immersiveBtn.type = "button";
    immersiveBtn.className = "btn btn-primary music-immersive-trigger";
    immersiveBtn.innerHTML = `${MUSIC_ICONS.immersive(14)}<span>沉浸听歌</span>`;
    immersiveBtn.onclick = () => openImmersiveListening();
    const parseLyricsBtn = document.createElement("button");
    parseLyricsBtn.type = "button";
    parseLyricsBtn.className = "btn";
    parseLyricsBtn.innerHTML = `${MUSIC_ICONS.lyrics(14)}<span>解析歌词</span>`;
    parseLyricsBtn.onclick = async () => {
        const target = state.currentTrack || state.music[0];
        if (!target) {
            toast("请先导入或选择一首曲目");
            return;
        }
        if (!state.currentTrack) {
            playTrack(target);
        }
        await fetchTrackLyrics(target, false);
        openImmersiveListening();
    };
    const multiTrackBtn = document.createElement("button");
    multiTrackBtn.type = "button";
    multiTrackBtn.className = "btn";
    multiTrackBtn.innerHTML = `<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12h2"/><path d="M6 8v8"/><path d="M10 5v14"/><path d="M14 9v6"/><path d="M18 7v10"/><path d="M22 12h-2"/></svg><span>多轨音频工坊</span>`;
    multiTrackBtn.onclick = () => openAudioMultiTrackStudio();
    const studioBtn = document.createElement("button");
    studioBtn.type = "button";
    studioBtn.className = "btn";
    studioBtn.innerHTML = `${ICONS.sliders(14)}<span>快速混音</span>`;
    studioBtn.onclick = () => openAudioStudio();
    actions.appendChild(immersiveBtn);
    actions.appendChild(parseLyricsBtn);
    actions.appendChild(importMusicBtn);
    actions.appendChild(multiTrackBtn);
    actions.appendChild(studioBtn);
    try {
        const res = await api.post("/library/music/list", { root: api.root });
        state.music = res.items || res.tracks || (Array.isArray(res) ? res : []);
    }
    catch (err) {
        state.music = [];
        toast("加载音乐失败: " + err.message);
    }
    $("viewCount").textContent = state.music.length + " 首";
    setNavBadge("cntMusic", state.music.length);
    const area = $("contentArea");
    const fmtClock = (sec) => {
        const s = Number(sec);
        if (!Number.isFinite(s) || s < 0)
            return "00:00";
        const m = Math.floor(s / 60);
        const r = Math.floor(s % 60);
        return String(m).padStart(2, "0") + ":" + String(r).padStart(2, "0");
    };
    const repeatSvg = `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><polyline points="17 1 21 5 17 9"/><path d="M3 11V9a4 4 0 0 1 4-4h14"/><polyline points="7 23 3 19 7 15"/><path d="M21 13v2a4 4 0 0 1-4 4H3"/></svg>`;
    const volSvg = `<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><polygon points="11 5 6 9 2 9 2 15 6 15 11 19 11 5"/><path d="M15.54 8.46a5 5 0 0 1 0 7.07"/><path d="M19.07 4.93a10 10 0 0 1 0 14.14"/></svg>`;
    area.innerHTML = `
    <div class="music-layout">
      <div class="glass-panel music-player-panel" id="musicPlayerPanel">
        <div class="music-stage-aura" aria-hidden="true"></div>
        <div class="vinyl-stage turntable-stage">
          <div class="turntable-deck">
            <div class="turntable-screws" aria-hidden="true"><span></span><span></span><span></span><span></span></div>
            <div class="turntable-platter">
              <div class="vinyl-ring-glow" aria-hidden="true"></div>
              <div class="vinyl-disc" id="vinylDisc">
                <div class="vinyl-sheen" aria-hidden="true"></div>
                <div class="vinyl-core"><div class="vinyl-spindle"></div></div>
              </div>
            </div>
            <div class="turntable-tonearm" aria-hidden="true">
              <div class="tonearm-pivot"></div>
              <div class="tonearm-arm">
                <div class="tonearm-rod"></div>
                <div class="tonearm-head"></div>
              </div>
            </div>
            <div class="turntable-controls-deco" aria-hidden="true">
              <span class="turntable-led"></span>
              <span class="turntable-speed">33⅓ RPM</span>
              <span class="turntable-knob"></span>
            </div>
          </div>
        </div>

        <div class="music-now-meta">
          <div class="music-now-title" id="nowPlayingTitle">${state.currentTrack ? escHtml(mediaName(state.currentTrack)) : "选择一首曲目开始播放"}</div>
          <div class="music-now-sub" id="nowPlayingSub">${state.currentTrack ? "点击波浪轨道可任意跳转" : "支持 MP3 · WAV · FLAC · M4A"}</div>
        </div>

        <div class="music-wave-box">
          <canvas class="music-wave-canvas" id="musicWaveCanvas" width="340" height="68"></canvas>
          <div class="music-time-row">
            <span id="musicCurTime">00:00</span>
            <span id="musicDurTime">00:00</span>
          </div>
        </div>

        <div class="music-controls-row">
          <button class="btn btn-icon music-ctrl-btn" id="musicLoopBtn" type="button" title="单曲循环">${repeatSvg}</button>
          <div class="music-transport">
            <button class="btn btn-icon music-ctrl-btn" id="musicPrevBtn" type="button" title="上一首">${ICONS.prev(16)}</button>
            <button class="btn btn-primary music-play-btn" id="musicPlayBtn" type="button" title="播放/暂停">${ICONS.play(18)}</button>
            <button class="btn btn-icon music-ctrl-btn" id="musicNextBtn" type="button" title="下一首">${ICONS.next(16)}</button>
          </div>
          <div class="music-vol-wrap">
            ${volSvg}
            <input class="music-vol-slider" id="musicVolSlider" type="range" min="0" max="1" step="0.02" value="0.85" title="音量" />
          </div>
        </div>

        <div class="music-mini-lyric" id="musicMiniLyric" title="点击进入沉浸听歌">支持同步跳动歌词 · 点击沉浸听歌进入全屏舞台</div>

        <div class="music-card-actions">
          <button class="btn btn-primary music-card-imm-btn" id="musicCardImmersiveBtn" type="button">${MUSIC_ICONS.immersive(14)}<span>沉浸听歌</span></button>
          <button class="btn music-card-lyrics-btn" id="musicCardLyricsBtn" type="button">${MUSIC_ICONS.lyrics(14)}<span>解析歌词</span></button>
        </div>
        <audio id="musicAudio" preload="metadata" style="display:none;"></audio>
      </div>

      <div class="glass-panel">
        <div class="music-list-header">
          <span class="music-list-title">播放列表</span>
          <span class="music-list-hint">${state.music.length} 首曲目</span>
        </div>
        <div class="track-list" id="musicTrackList"></div>
      </div>
    </div>
  `;
    const panel = $("musicPlayerPanel");
    const audio = $("musicAudio");
    const disc = $("vinylDisc");
    const playBtn = $("musicPlayBtn");
    const loopBtn = $("musicLoopBtn");
    const volSlider = $("musicVolSlider");
    const waveCanvas = $("musicWaveCanvas");
    const curTimeEl = $("musicCurTime");
    const durTimeEl = $("musicDurTime");
    const subEl = $("nowPlayingSub");
    const defaultVol = Math.max(0, Math.min(1, Number(state.settings.audio.default_volume ?? 0.85)));
    volSlider.value = String(defaultVol);
    audio.volume = defaultVol;
    audio.loop = Boolean(state.settings.audio.loop);
    loopBtn.classList.toggle("is-active", audio.loop);
    // Interactive Waveform Track Engine (波浪轨道)
    const BARS = 76;
    const makeIdleWave = () => Array.from({ length: BARS }, (_, i) => {
        const t = i / (BARS - 1);
        return 0.16 + 0.34 * Math.abs(Math.sin(t * Math.PI * 3.2)) + 0.12 * Math.abs(Math.cos(t * Math.PI * 7.5));
    });
    let wavePeaks = makeIdleWave();
    let hoverRatio = -1;
    let wavePhase = 0;
    let waveRaf = 0;
    const drawWave = () => {
        waveRaf = 0;
        if (!document.body.contains(waveCanvas))
            return;
        const dpr = Math.min(window.devicePixelRatio || 1, 2);
        const cw = waveCanvas.clientWidth || 340;
        const ch = waveCanvas.clientHeight || 68;
        if (waveCanvas.width !== Math.floor(cw * dpr) || waveCanvas.height !== Math.floor(ch * dpr)) {
            waveCanvas.width = Math.floor(cw * dpr);
            waveCanvas.height = Math.floor(ch * dpr);
        }
        const ctx = waveCanvas.getContext("2d");
        if (!ctx)
            return;
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        ctx.clearRect(0, 0, cw, ch);
        const cs = getComputedStyle(document.documentElement);
        const accent = (cs.getPropertyValue("--accent") || "#38bdf8").trim();
        const accent2 = (cs.getPropertyValue("--accent-2") || "#6366f1").trim();
        const isLight = document.documentElement.getAttribute("data-mode") === "light";
        const idleFill = isLight ? "rgba(15, 23, 42, 0.16)" : "rgba(226, 232, 240, 0.18)";
        const hoverFill = isLight ? "rgba(15, 23, 42, 0.30)" : "rgba(226, 232, 240, 0.34)";
        const grad = ctx.createLinearGradient(0, 0, cw, 0);
        grad.addColorStop(0, accent);
        grad.addColorStop(1, accent2);
        const progress = audio.duration > 0 ? Math.max(0, Math.min(1, audio.currentTime / audio.duration)) : 0;
        const playing = !audio.paused && !audio.ended;
        if (playing)
            wavePhase += 0.08;
        const count = wavePeaks.length || BARS;
        const gap = 2.4;
        const barW = Math.max(2, (cw - gap * (count - 1)) / count);
        const midY = ch / 2;
        for (let i = 0; i < count; i++) {
            const ratio = i / count;
            let amp = Math.max(0.08, Math.min(1, Number(wavePeaks[i]) || 0.15));
            if (playing) {
                amp = Math.max(0.1, Math.min(1, amp * (0.86 + 0.18 * Math.sin(wavePhase + i * 0.42))));
            }
            const barH = Math.max(5, amp * (ch - 12));
            const x = i * (barW + gap);
            const y = midY - barH / 2;
            const r = Math.min(barW / 2, barH / 2);
            if (ratio <= progress) {
                ctx.fillStyle = grad;
            }
            else if (hoverRatio >= 0 && ratio <= hoverRatio) {
                ctx.fillStyle = hoverFill;
            }
            else {
                ctx.fillStyle = idleFill;
            }
            ctx.beginPath();
            ctx.roundRect(x, y, barW, barH, r);
            ctx.fill();
        }
        // Subtle playhead glow line
        if (audio.duration > 0) {
            const px = progress * cw;
            ctx.fillStyle = "#ffffff";
            ctx.globalAlpha = isLight ? 0.65 : 0.85;
            ctx.fillRect(Math.max(0, px - 1), 6, 2, ch - 12);
            ctx.globalAlpha = 1;
        }
        if (playing) {
            waveRaf = requestAnimationFrame(drawWave);
        }
    };
    const seekByClientX = (clientX) => {
        if (!audio.duration || !Number.isFinite(audio.duration))
            return;
        const rect = waveCanvas.getBoundingClientRect();
        const ratio = Math.max(0, Math.min(1, (clientX - rect.left) / Math.max(1, rect.width)));
        audio.currentTime = ratio * audio.duration;
        curTimeEl.textContent = fmtClock(audio.currentTime);
        drawWave();
    };
    let draggingWave = false;
    waveCanvas.addEventListener("mousedown", (e) => {
        draggingWave = true;
        seekByClientX(e.clientX);
    });
    window.addEventListener("mouseup", () => { draggingWave = false; });
    waveCanvas.addEventListener("mousemove", (e) => {
        const rect = waveCanvas.getBoundingClientRect();
        hoverRatio = Math.max(0, Math.min(1, (e.clientX - rect.left) / Math.max(1, rect.width)));
        if (draggingWave)
            seekByClientX(e.clientX);
        else if (audio.paused)
            drawWave();
    });
    waveCanvas.addEventListener("mouseleave", () => {
        hoverRatio = -1;
        if (audio.paused)
            drawWave();
    });
    const loadTrackWaveform = async (track) => {
        wavePeaks = makeIdleWave();
        drawWave();
        try {
            const res = await api.post("/media/audio/waveform", {
                root: api.root,
                path: mediaPath(track) || mediaRel(track),
                buckets: BARS
            });
            if (res && Array.isArray(res.peaks) && res.peaks.length) {
                wavePeaks = res.peaks;
                if (res.duration_sec && !audio.duration) {
                    durTimeEl.textContent = fmtClock(res.duration_sec);
                }
                drawWave();
            }
        }
        catch (_) {
            // Keep clean procedural wave fallback
        }
    };
    const renderTrackList = () => {
        const listEl = $("musicTrackList");
        if (!listEl)
            return;
        if (!state.music.length) {
            listEl.innerHTML = "";
            listEl.appendChild(renderChannelEmptyState("music", {
                compact: true,
                onAction: () => importMusicBtn.click(),
                onImported: async () => {
                    await loadMusicView();
                }
            }));
            return;
        }
        listEl.innerHTML = "";
        state.music.forEach((track, idx) => {
            const isActive = Boolean(state.currentTrack && state.currentTrack.id === track.id);
            const isPlaying = isActive && !audio.paused && !audio.ended;
            const ext = fileExt(track) || "AUDIO";
            const row = document.createElement("div");
            row.dataset.id = String(track.id);
            row.className = "track-row" + (isActive ? " active" : "");
            row.innerHTML = `
        <div class="track-row-left">
          ${isPlaying
                ? `<span class="track-eq" aria-hidden="true"><i></i><i></i><i></i></span>`
                : `<span class="track-idx">${idx + 1}</span>`}
          <span class="track-name">${escHtml(mediaName(track))}</span>
        </div>
        <div class="track-row-right">
          <span class="track-ext-pill">${escHtml(ext)}</span>
          <span style="font-size:11.5px;color:var(--muted);font-variant-numeric:tabular-nums;">${escHtml(formatSize(track.size_bytes != null ? track.size_bytes : track.size))}</span>
          <button type="button" class="track-delete-btn" title="删除曲目" aria-label="删除曲目">${ICONS.trash(14)}</button>
        </div>
      `;
            row.onclick = () => playTrack(track);
            const delBtn = row.querySelector(".track-delete-btn");
            if (delBtn) {
                delBtn.onclick = async (e) => {
                    e.stopPropagation();
                    const confirmed = await showConfirmDialog({
                        title: "删除曲目",
                        message: `确定从音乐频道删除「${track.title || track.name || mediaName(track)}」吗？`,
                        confirmText: "删除",
                        cancelText: "取消",
                        danger: true
                    });
                    if (!confirmed)
                        return;
                    try {
                        const wasCurrent = Boolean(state.currentTrack && state.currentTrack.id === track.id);
                        if (wasCurrent) {
                            audio.pause();
                            audio.removeAttribute("src");
                            audio.load();
                        }
                        await api.musicDelete(api.root, track.id);
                        if (wasCurrent) {
                            state.currentTrack = null;
                            lyricsState.trackId = null;
                            lyricsState.lines = [];
                            lyricsState.activeIdx = -1;
                            stopLyricsSyncLoop();
                            updateMiniCardLyric();
                            syncImmersivePlaybackState();
                            panel.classList.remove("is-playing");
                            disc.classList.remove("playing");
                            playBtn.innerHTML = ICONS.play(18);
                            $("nowPlayingTitle").textContent = "选择一首曲目开始播放";
                            subEl.textContent = "支持 MP3 · WAV · FLAC · M4A";
                            curTimeEl.textContent = "00:00";
                            durTimeEl.textContent = "00:00";
                            wavePeaks = makeIdleWave();
                            drawWave();
                        }
                        invalidateViewCache();
                        await refreshSummary({ force: true });
                        await loadMusicView();
                        toast("已删除曲目");
                    }
                    catch (err) {
                        toast("删除失败: " + err.message);
                    }
                };
            }
            listEl.appendChild(row);
        });
    };
    const playTrack = (track) => {
        if (!track)
            return;
        state.currentTrack = track;
        $("nowPlayingTitle").textContent = mediaName(track);
        subEl.textContent = (fileExt(track) || "音频") + " · 点击波浪轨道可任意跳转";
        audio.src = api.fileUrl(mediaRel(track));
        audio.play().catch(() => { });
        loadTrackWaveform(track);
        renderTrackList();
        updateImmersiveHeaderAndMeta();
        fetchTrackLyrics(track, false);
    };
    const playPrevTrack = () => {
        if (!state.music.length)
            return;
        const idx = state.music.findIndex((t) => state.currentTrack && t.id === state.currentTrack.id);
        const nextIdx = idx <= 0 ? state.music.length - 1 : idx - 1;
        playTrack(state.music[nextIdx]);
    };
    const playNextTrack = () => {
        if (!state.music.length)
            return;
        const idx = state.music.findIndex((t) => state.currentTrack && t.id === state.currentTrack.id);
        const nextIdx = idx < 0 || idx >= state.music.length - 1 ? 0 : idx + 1;
        playTrack(state.music[nextIdx]);
    };
    const toggleLoopMode = () => {
        audio.loop = !audio.loop;
        loopBtn.classList.toggle("is-active", audio.loop);
        syncImmersivePlaybackState();
        toast(audio.loop ? "已开启单曲循环" : "已关闭单曲循环");
    };
    activeAudioCtx = {
        audio,
        playTrack,
        playPrev: playPrevTrack,
        playNext: playNextTrack,
        toggleLoop: toggleLoopMode,
        fmtClock
    };
    $("musicCardImmersiveBtn").onclick = () => openImmersiveListening();
    $("musicMiniLyric").onclick = () => openImmersiveListening();
    $("musicCardLyricsBtn").onclick = async () => {
        const target = state.currentTrack || state.music[0];
        if (!target) {
            toast("请先导入或选择一首曲目");
            return;
        }
        if (!state.currentTrack) {
            playTrack(target);
        }
        await fetchTrackLyrics(target, false);
        openImmersiveListening();
    };
    audio.addEventListener("loadedmetadata", () => {
        durTimeEl.textContent = fmtClock(audio.duration);
        drawWave();
        syncImmersiveProgress();
    });
    audio.addEventListener("timeupdate", () => {
        curTimeEl.textContent = fmtClock(audio.currentTime);
        if (!waveRaf)
            drawWave();
        if (lyricsState.immersiveOpen)
            syncImmersiveProgress();
        syncLyricsToAudio(false);
    });
    audio.addEventListener("play", () => {
        panel.classList.add("is-playing");
        disc.classList.add("playing");
        playBtn.innerHTML = ICONS.pause(18);
        renderTrackList();
        if (!waveRaf)
            waveRaf = requestAnimationFrame(drawWave);
        syncImmersivePlaybackState();
        startLyricsSyncLoop();
    });
    audio.addEventListener("pause", () => {
        panel.classList.remove("is-playing");
        disc.classList.remove("playing");
        playBtn.innerHTML = ICONS.play(18);
        renderTrackList();
        drawWave();
        stopLyricsSyncLoop();
        syncImmersivePlaybackState();
    });
    audio.addEventListener("ended", () => {
        if (audio.loop)
            return;
        panel.classList.remove("is-playing");
        disc.classList.remove("playing");
        playBtn.innerHTML = ICONS.play(18);
        renderTrackList();
        drawWave();
        stopLyricsSyncLoop();
        syncImmersivePlaybackState();
    });
    playBtn.onclick = () => {
        if (!state.music.length) {
            audio.pause();
            audio.removeAttribute("src");
            audio.load();
            state.currentTrack = null;
            panel.classList.remove("is-playing");
            disc.classList.remove("playing");
            playBtn.innerHTML = ICONS.play(18);
            toast("播放列表为空，请先导入音乐");
            return;
        }
        if (!state.currentTrack || !audio.getAttribute("src")) {
            playTrack(state.music[0]);
        }
        else if (audio.paused) {
            audio.play().catch(() => { });
        }
        else {
            audio.pause();
        }
    };
    loopBtn.onclick = () => toggleLoopMode();
    volSlider.addEventListener("input", () => {
        audio.volume = parseFloat(volSlider.value);
        const immVol = $("immVolSlider");
        if (immVol)
            immVol.value = String(audio.volume);
    });
    $("musicPrevBtn").onclick = () => playPrevTrack();
    $("musicNextBtn").onclick = () => playNextTrack();
    ensureFloatingLyricsBar();
    updateMiniCardLyric();
    renderTrackList();
    drawWave();
}
export function openAudioStudio() {
    const modal = $("audioStudioModal");
    renderAudioStudioBody();
    modal.classList.add("open");
}
function renderAudioStudioBody() {
    const body = $("audioStudioBody");
    body.innerHTML = `
    <div style="display:flex;gap:8px;margin-bottom:14px;flex-wrap:wrap;align-items:center;">
      <button class="btn" id="asAddLocalBtn" type="button">${ICONS.plus(14)}<span>添加本地音轨</span></button>
      <select id="asModeSelect" class="sort-select">
        <option value="mix" ${state.audioMode === "mix" ? "selected" : ""}>混音模式 (Mix)</option>
        <option value="concat" ${state.audioMode === "concat" ? "selected" : ""}>拼接模式 (Concat)</option>
      </select>
      <button class="btn btn-primary" id="asExportBtn" type="button" style="margin-left:auto;">导出 .wav 并入库</button>
    </div>
    <div id="asTrackContainer" style="display:flex;flex-direction:column;gap:12px;"></div>
  `;
    $("asModeSelect").onchange = (e) => {
        state.audioMode = e.target.value;
    };
    $("asAddLocalBtn").onclick = async () => {
        const paths = await api.pickFiles("Audio Files|*.mp3;*.wav;*.flac;*.m4a;*.ogg|All Files (*.*)|*.*", true);
        if (!paths || !paths.length)
            return;
        for (const p of paths) {
            const entry = {
                path: p,
                name: p.split(/[\\/]/).pop(),
                volume: 1.0,
                fade_in: 0,
                fade_out: 0,
                trim_start: 0,
                trim_end: 0,
                waveform: []
            };
            state.audioTracks.push(entry);
            try {
                const wf = await api.post("/media/audio/waveform", { path: p, buckets: 64 });
                entry.waveform = wf.buckets || wf.waveform || [];
            }
            catch (_) {
            }
        }
        renderAudioStudioBody();
    };
    $("asExportBtn").onclick = async () => {
        if (!state.audioTracks.length) {
            toast("请先添加至少一条音轨");
            return;
        }
        const outPath = await api.saveFile("WAV Audio (*.wav)|*.wav", "moment-mix.wav");
        if (!outPath)
            return;
        try {
            toast("正在合成音频...");
            await api.post("/media/audio/synthesize", {
                tracks: state.audioTracks.map((t) => ({
                    path: t.path,
                    volume: Number(t.volume) || 1.0,
                    fade_in: Number(t.fade_in) || 0,
                    fade_out: Number(t.fade_out) || 0,
                    start: Number(t.trim_start) || 0,
                    end: Number(t.trim_end) || 0
                })),
                mode: state.audioMode,
                output_path: outPath,
                sample_rate: 44100,
                normalize: true
            });
            await api.post("/library/music/import", { root: api.root, paths: [outPath] });
            toast("导出成功并已自动导入音乐频道");
            $("audioStudioModal").classList.remove("open");
            await loadMusicView();
        }
        catch (err) {
            toast("合成失败: " + err.message);
        }
    };
    const container = $("asTrackContainer");
    if (!state.audioTracks.length) {
        container.innerHTML = `<div class="empty-state"><p>点击「添加本地音轨」开始多轨波形预览与混音拼接。</p></div>`;
        return;
    }
    state.audioTracks.forEach((t, idx) => {
        const card = document.createElement("div");
        card.className = "glass-panel";
        card.innerHTML = `
      <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:8px;">
        <strong>${escHtml(t.name)}</strong>
        <button class="mini-btn danger as-del" type="button">移除</button>
      </div>
      <canvas class="waveform-canvas" width="640" height="76"></canvas>
      <div class="form-grid" style="margin-top:10px;margin-bottom:0;">
        <label class="field">音量 (0-2)<input type="number" step="0.1" min="0" max="2" value="${t.volume}" class="in-vol" /></label>
        <label class="field">淡入 (秒)<input type="number" step="0.5" min="0" value="${t.fade_in}" class="in-fi" /></label>
        <label class="field">淡出 (秒)<input type="number" step="0.5" min="0" value="${t.fade_out}" class="in-fo" /></label>
        <label class="field">起始裁剪 (秒)<input type="number" step="0.5" min="0" value="${t.trim_start}" class="in-ts" /></label>
      </div>
    `;
        card.querySelector(".as-del").onclick = () => {
            state.audioTracks.splice(idx, 1);
            renderAudioStudioBody();
        };
        card.querySelector(".in-vol").onchange = (e) => { t.volume = parseFloat(e.target.value) || 1; };
        card.querySelector(".in-fi").onchange = (e) => { t.fade_in = parseFloat(e.target.value) || 0; };
        card.querySelector(".in-fo").onchange = (e) => { t.fade_out = parseFloat(e.target.value) || 0; };
        card.querySelector(".in-ts").onchange = (e) => { t.trim_start = parseFloat(e.target.value) || 0; };
        const canvas = card.querySelector("canvas");
        drawWaveform(canvas, t.waveform);
        container.appendChild(card);
    });
}
function drawWaveform(canvas, buckets) {
    const ctx = canvas.getContext("2d");
    const w = canvas.width;
    const h = canvas.height;
    ctx.clearRect(0, 0, w, h);
    const data = buckets && buckets.length
        ? buckets
        : Array.from({ length: 64 }, (_, i) => 0.25 + 0.5 * Math.abs(Math.sin(i * 0.35)));
    const barW = w / data.length;
    ctx.fillStyle = getComputedStyle(document.documentElement).getPropertyValue("--accent").trim() || "#38bdf8";
    data.forEach((v, i) => {
        const amp = Math.max(0.08, Math.min(1, Number(v) || 0));
        const bh = amp * (h - 12);
        ctx.fillRect(i * barW + 1, (h - bh) / 2, Math.max(2, barW - 2), bh);
    });
}
