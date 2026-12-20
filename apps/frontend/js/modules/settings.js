import { api, normalizeHex, state, $ } from "./state.js";
import { ICONS, toast, escHtml, refreshSummary, formatPerfChip, refreshPerf, showConfirmDialog, showPromptDialog } from "./ui.js";
import { loadSettingsFromBackend, updateSettings, resetSettings, applyPreset, computeLocalAmbianceFallback, applyAmbiance, cycleFestivalPreview } from "./theme.js";
import { switchView } from "./navigation.js";
import { openAudioStudio } from "./music.js";
import { renderMomentLogo } from "./logo.js";
// Apple iPadOS / macOS iOS 26/27 Liquid-Glass Split-Pane Categorized Settings
export async function loadSettingsView() {
    $("viewCount").textContent = "偏好与系统";
    const area = $("contentArea");
    const s = state.settings;
    const tab = state.settingsTab || "appearance";
    const categories = [
        { id: "appearance", label: "外观与显示", icon: ICONS.palette(15), sub: "深浅外观、极光配色、液态玻璃与氛围动效" },
        { id: "gallery", label: "相册与浏览", icon: ICONS.image(15), sub: "卡片尺寸、默认排序与按日时间线分组" },
        { id: "audio", label: "音频与创作", icon: ICONS.music(15), sub: "默认播放音量、循环偏好与音频创作工坊" },
        { id: "storage", label: "媒体库与存储", icon: ICONS.hardDrive(15), sub: "本地目录、分类统计与后端引擎缓存维护" },
        { id: "ai", label: "AI 与推理", icon: ICONS.sparkles(15), sub: "AI 推理服务（Python）、计算设备与外部模型配置" },
        { id: "privacy", label: "隐私与安全", icon: ICONS.shield(15), sub: "删除保护、后台自动增量索引与重置选项" },
        { id: "about", label: "快捷键与关于", icon: ICONS.info(15), sub: "品牌信息、引擎状态与全局快捷键速查" }
    ];
    const activeCat = categories.find((c) => c.id === tab) || categories[0];
    const presets = [
        {
            id: "classic",
            name: "映集经典",
            light: { bg: "#eef0f9", accent: "#4f46e5", accent2: "#7c3aed" },
            dark: { bg: "#080912", accent: "#818cf8", accent2: "#c084fc" },
            lightBg: "radial-gradient(circle at 28% 26%, #ffffff 0%, #e0e7ff 46%, #c7d2fe 78%, #a5b4fc 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #6366f1 0%, #312e81 42%, #14152b 76%, #080912 100%)"
        },
        {
            id: "rose",
            name: "玫瑰粉",
            light: { bg: "#f9eff4", accent: "#db2777", accent2: "#e11d48" },
            dark: { bg: "#12080e", accent: "#f472b6", accent2: "#fb7185" },
            lightBg: "radial-gradient(circle at 28% 26%, #fff5f8 0%, #fce7f3 44%, #fbcfe8 76%, #f472b6 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #db2777 0%, #701a45 42%, #2a0d1c 76%, #12080e 100%)"
        },
        {
            id: "grove",
            name: "松林青",
            light: { bg: "#edf5f1", accent: "#0d9488", accent2: "#059669" },
            dark: { bg: "#07110e", accent: "#2dd4bf", accent2: "#10b981" },
            lightBg: "radial-gradient(circle at 28% 26%, #f5fcf9 0%, #d1fae5 45%, #99f6e4 78%, #34d399 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #10b981 0%, #115e59 42%, #0a221c 76%, #07110e 100%)"
        },
        {
            id: "ocean",
            name: "深海蓝",
            light: { bg: "#ecf2f8", accent: "#0284c7", accent2: "#4f46e5" },
            dark: { bg: "#070b14", accent: "#38bdf8", accent2: "#6366f1" },
            lightBg: "radial-gradient(circle at 28% 26%, #f5fbff 0%, #dbeafe 44%, #bae6fd 76%, #60a5fa 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #0ea5e9 0%, #1e3a8a 44%, #0c172e 78%, #070b14 100%)"
        },
        {
            id: "ember",
            name: "琥珀暖",
            light: { bg: "#f8f1eb", accent: "#ea580c", accent2: "#e11d48" },
            dark: { bg: "#120c08", accent: "#fb923c", accent2: "#f43f5e" },
            lightBg: "radial-gradient(circle at 28% 26%, #fffaf5 0%, #ffedd5 45%, #fed7aa 76%, #fb923c 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #ea580c 0%, #7c2d12 44%, #29150b 78%, #120c08 100%)"
        },
        {
            id: "iris",
            name: "极光紫",
            light: { bg: "#f3eff9", accent: "#9333ea", accent2: "#db2777" },
            dark: { bg: "#0c0814", accent: "#a855f7", accent2: "#ec4899" },
            lightBg: "radial-gradient(circle at 28% 26%, #fcfaff 0%, #f3e8ff 44%, #e9d5ff 76%, #c084fc 100%)",
            darkBg: "radial-gradient(circle at 30% 26%, #a855f7 0%, #581c87 44%, #1e1033 78%, #0c0814 100%)"
        }
    ];
    const c = state.summaryCounts || {};
    const statTotal = c.total ?? c.all ?? 0;
    const statPhotos = c.photos ?? c.image ?? c.images ?? 0;
    const statVideos = c.videos ?? c.video ?? 0;
    const statDocs = c.documents ?? c.document ?? 0;
    const statMusic = c.music ?? 0;
    const statFav = c.favorites ?? c.favorite ?? 0;
    let detailHtml = "";
    if (activeCat.id === "appearance") {
        const { mode, preset, custom_primary, custom_secondary, glass, motion, nav_flip_motion, nav_invert_style, auto_season, festival_celebration } = s.appearance;
        const amb = state.ambiance || computeLocalAmbianceFallback();
        const seasonLabel = (amb.season && amb.season.label) ? amb.season.label : "冬 · 霜雪";
        const regionCode = amb.region || "CN";
        const fest = amb.festival || {};
        let festivalSub = `区域：${regionCode}`;
        if (fest.active && fest.name) {
            festivalSub = `正在庆典：${fest.name}${fest.greeting ? ` · ${fest.greeting}` : ""}`;
        }
        else if (fest.next_name && Number.isFinite(Number(fest.days_until))) {
            festivalSub = `区域：${regionCode} · 距离 ${fest.next_name} 还有 ${fest.days_until} 天`;
        }
        else if (fest.next_name) {
            festivalSub = `区域：${regionCode} · 即将迎来 ${fest.next_name}`;
        }
        else {
            festivalSub = `区域：${regionCode} · 在传统佳节自动点亮专属氛围`;
        }
        const c1 = normalizeHex(custom_primary, "#38bdf8");
        const c2 = normalizeHex(custom_secondary, "#6366f1");
        const isCustom = preset === "custom";
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">外观与液态玻璃</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">外观模式</span>
              <span class="ios-row-sub">在深色与浅色液态玻璃之间切换</span>
            </div>
            <div class="ios-row-ctrl">
              <div class="ios-seg" id="setModeSeg">
                <button class="ios-seg-btn ${mode === "dark" ? "active" : ""}" data-mode="dark" type="button">深色</button>
                <button class="ios-seg-btn ${mode === "light" ? "active" : ""}" data-mode="light" type="button">浅色</button>
              </div>
            </div>
          </div>

          <div class="ios-row ios-row-theme-grid">
            <div class="ios-row-info">
              <span class="ios-row-title">主题配色</span>
              <span class="ios-row-sub">点击每张卡片的浅色或深色光球，一键切换主题与明暗模式</span>
            </div>
            <div class="theme-orb-grid" id="setThemeOrbGrid">
              ${presets.map((p) => {
            const isLightActive = preset === p.id && mode === "light";
            const isDarkActive = preset === p.id && mode === "dark";
            const isThemeActive = preset === p.id;
            return `
                  <div class="theme-orb-card ${isThemeActive ? "is-active-theme" : ""}" data-theme-card="${p.id}">
                    <div class="theme-orb-pair">
                      <button
                        class="theme-orb-btn is-light-orb ${isLightActive ? "active" : ""}"
                        data-preset="${p.id}"
                        data-mode="light"
                        type="button"
                        style="--orb-bg:${p.lightBg};"
                        title="${p.name} · 浅色"
                        aria-label="${p.name} 浅色模式"
                        aria-pressed="${isLightActive ? "true" : "false"}"
                      >
                        ${isLightActive ? `<span class="theme-orb-mode-badge" aria-hidden="true">${ICONS.sun(11)}</span>` : ""}
                      </button>
                      <button
                        class="theme-orb-btn is-dark-orb ${isDarkActive ? "active" : ""}"
                        data-preset="${p.id}"
                        data-mode="dark"
                        type="button"
                        style="--orb-bg:${p.darkBg};"
                        title="${p.name} · 深色"
                        aria-label="${p.name} 深色模式"
                        aria-pressed="${isDarkActive ? "true" : "false"}"
                      >
                        ${isDarkActive ? `<span class="theme-orb-mode-badge" aria-hidden="true">${ICONS.moon(11)}</span>` : ""}
                      </button>
                    </div>
                    <div class="theme-orb-footer">
                      <span class="theme-orb-name">${p.name}</span>
                      <button
                        class="theme-orb-copy"
                        data-copy-preset="${p.id}"
                        type="button"
                        title="复制主题配色"
                        aria-label="复制${p.name}主题配色"
                      >${ICONS.copy(14)}</button>
                    </div>
                  </div>
                `;
        }).join("")}
            </div>
          </div>

          <div class="ios-row ios-row-custom-orbs ${isCustom ? "is-custom-active" : ""}" id="setCustomOrbRow">
            <div class="ios-row-info">
              <span class="ios-row-title">
                自定义双色球
                <span class="custom-orb-badge ${isCustom ? "visible" : ""}" id="setCustomOrbBadge">已启用</span>
              </span>
              <span class="ios-row-sub">点击主色球或辅色球实时调色，自动融合全局极光与强调色</span>
            </div>
            <div class="ios-row-ctrl">
              <div class="dual-orb-studio">
                <label class="glass-orb-item" for="setCustomPrimary">
                  <span class="glass-orb-shell" id="setCustomPrimaryOrb" style="--orb-c:${c1};">
                    <input type="color" id="setCustomPrimary" class="glass-orb-input" value="${c1}" aria-label="主色球" />
                  </span>
                  <span class="glass-orb-meta">
                    <span class="glass-orb-name">主色球</span>
                    <span class="glass-orb-hex" id="setCustomPrimaryHex">${c1.toUpperCase()}</span>
                  </span>
                </label>

                <label class="glass-orb-item" for="setCustomSecondary">
                  <span class="glass-orb-shell" id="setCustomSecondaryOrb" style="--orb-c:${c2};">
                    <input type="color" id="setCustomSecondary" class="glass-orb-input" value="${c2}" aria-label="辅色球" />
                  </span>
                  <span class="glass-orb-meta">
                    <span class="glass-orb-name">辅色球</span>
                    <span class="glass-orb-hex" id="setCustomSecondaryHex">${c2.toUpperCase()}</span>
                  </span>
                </label>

                <span class="dual-orb-divider" aria-hidden="true"></span>

                <div class="glass-orb-item glass-orb-preview-item">
                  <span class="glass-orb-blend" id="setCustomBlendOrb" style="--orb-c1:${c1};--orb-c2:${c2};" aria-hidden="true"></span>
                  <span class="glass-orb-meta">
                    <span class="glass-orb-name">融合预览</span>
                    <span class="glass-orb-hex">LIVE</span>
                  </span>
                </div>
              </div>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">液态玻璃通透度</span>
              <span class="ios-row-sub">调节悬浮栏与卡片的毛玻璃折射强度</span>
            </div>
            <div class="ios-row-ctrl">
              <div class="ios-seg" id="setGlassSeg">
                <button class="ios-seg-btn ${glass === "clear" ? "active" : ""}" data-glass="clear" type="button">高透</button>
                <button class="ios-seg-btn ${glass === "balanced" ? "active" : ""}" data-glass="balanced" type="button">标准</button>
                <button class="ios-seg-btn ${glass === "frosted" ? "active" : ""}" data-glass="frosted" type="button">柔雾</button>
              </div>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">氛围动效与四季粒子</span>
              <span class="ios-row-sub">开启流动极光、四季粒子与卡片扫光（窗口隐藏时自动休眠）</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${motion ? "on" : ""}" id="setMotionSwitch" type="button" role="switch" aria-checked="${motion}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">导航栏反转动态效果</span>
              <span class="ios-row-sub">左侧导航图标悬停与切换时的 3D 翻转、液态扫光与磁吸涟漪</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${nav_flip_motion ? "on" : ""}" id="setNavFlipMotionSwitch" type="button" role="switch" aria-checked="${nav_flip_motion}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">导航栏动效风格</span>
              <span class="ios-row-sub">选择导航图标选中与翻转的视觉反馈风格</span>
            </div>
            <div class="ios-row-ctrl">
              <div class="ios-seg" id="setNavInvertStyleSeg">
                <button class="ios-seg-btn ${nav_invert_style === "invert-flip" ? "active" : ""}" data-nav-style="invert-flip" type="button">反转光效</button>
                <button class="ios-seg-btn ${nav_invert_style === "flip" ? "active" : ""}" data-nav-style="flip" type="button">纯3D翻转</button>
                <button class="ios-seg-btn ${nav_invert_style === "subtle" ? "active" : ""}" data-nav-style="subtle" type="button">柔和微动</button>
              </div>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">随电脑时间自动切换四季风格</span>
              <span class="ios-row-sub">当前时令：${escHtml(seasonLabel)}</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${auto_season ? "on" : ""}" id="setAutoSeasonSwitch" type="button" role="switch" aria-checked="${auto_season}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">本地传统节日庆典氛围</span>
              <span class="ios-row-sub">${escHtml(festivalSub)}</span>
            </div>
            <div class="ios-row-ctrl">
              <div class="ios-row-ctrl-group">
                ${state.festivalPreview ? `<button class="festival-preview-btn" id="setFestivalCycleBtn" type="button" title="切换下一个本地传统习俗"><span>切换习俗</span></button>` : ""}
                <button class="festival-preview-btn ${state.festivalPreview ? "active" : ""}" id="setFestivalPreviewBtn" type="button">
                  <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                    <path d="M12 3l1.6 4.4L18 9l-4.4 1.6L12 15l-1.6-4.4L6 9l4.4-1.6L12 3z" />
                  </svg>
                  <span>${state.festivalPreview ? "退出预览" : "预览庆典效果"}</span>
                </button>
                <button class="ios-switch ${festival_celebration ? "on" : ""}" id="setFestivalSwitch" type="button" role="switch" aria-checked="${festival_celebration}"></button>
              </div>
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else if (activeCat.id === "gallery") {
        const { card_min, sort, timeline_group } = s.gallery;
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">画廊布局与排序</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">默认卡片尺寸</span>
              <span class="ios-row-sub" id="setCardMinLabel">${card_min} px（范围 168–280 px）</span>
            </div>
            <div class="ios-row-ctrl">
              <input type="range" class="ios-slider" id="setCardMinSlider" min="168" max="280" step="8" value="${card_min}" />
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">默认排序方式</span>
              <span class="ios-row-sub">控制画廊时间线与列表的默认排列顺序</span>
            </div>
            <div class="ios-row-ctrl">
              <select class="sort-select" id="setSortSelect">
                <option value="newest" ${sort === "newest" ? "selected" : ""}>最新优先</option>
                <option value="oldest" ${sort === "oldest" ? "selected" : ""}>最早优先</option>
                <option value="name" ${sort === "name" ? "selected" : ""}>按名称</option>
              </select>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">按日时间线分组</span>
              <span class="ios-row-sub">在最新/最早排序下按日期自动归组展示回忆</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${timeline_group ? "on" : ""}" id="setTimelineSwitch" type="button" role="switch" aria-checked="${timeline_group}"></button>
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else if (activeCat.id === "audio") {
        const volPct = Math.round((s.audio.default_volume ?? 0.85) * 100);
        const loopOn = Boolean(s.audio.loop);
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">播放偏好</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">默认播放音量</span>
              <span class="ios-row-sub" id="setVolLabel">${volPct}%</span>
            </div>
            <div class="ios-row-ctrl">
              <input type="range" class="ios-slider" id="setVolSlider" min="0" max="100" step="1" value="${volPct}" />
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">默认单曲循环</span>
              <span class="ios-row-sub">进入音乐频道时自动启用单曲循环模式</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${loopOn ? "on" : ""}" id="setLoopSwitch" type="button" role="switch" aria-checked="${loopOn}"></button>
            </div>
          </div>
        </div>
      </section>

      <section class="ios-group">
        <div class="ios-group-title">音频创作</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">音频创作工坊</span>
              <span class="ios-row-sub">多轨混音、拼接与音量调节，一键导出新音轨</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn btn-primary" id="setOpenAudioStudioBtn" type="button">${ICONS.sliders(14)} <span>打开音频创作工坊</span></button>
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else if (activeCat.id === "storage") {
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">本地媒体库</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">媒体库目录</span>
              <span class="ios-row-sub" title="${escHtml(api.root)}">${escHtml(api.root || "未配置")}</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn" id="setOpenLibBtn" type="button">打开文件夹</button>
              <button class="btn btn-primary" id="setChangeLibBtn" type="button">更改目录</button>
            </div>
          </div>
          <div class="ios-stat-grid">
            <div class="ios-stat-tile"><span class="ios-stat-val">${statTotal}</span><span class="ios-stat-lbl">全部项目</span></div>
            <div class="ios-stat-tile"><span class="ios-stat-val">${statPhotos}</span><span class="ios-stat-lbl">图片</span></div>
            <div class="ios-stat-tile"><span class="ios-stat-val">${statVideos}</span><span class="ios-stat-lbl">视频</span></div>
            <div class="ios-stat-tile"><span class="ios-stat-val">${statDocs}</span><span class="ios-stat-lbl">文档</span></div>
            <div class="ios-stat-tile"><span class="ios-stat-val">${statMusic}</span><span class="ios-stat-lbl">音乐</span></div>
            <div class="ios-stat-tile"><span class="ios-stat-val">${statFav}</span><span class="ios-stat-lbl">收藏</span></div>
          </div>
        </div>
      </section>

      <section class="ios-group">
        <div class="ios-group-title">性能与健康维护</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">后端引擎内存缓存</span>
              <span class="ios-row-sub">${state.lastPerf ? escHtml(formatPerfChip(state.lastPerf)) : "本地 Python 引擎运行中"}</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn" id="setTrimMemBtn" type="button">释放内存</button>
            </div>
          </div>
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">智能分析与健康体检</span>
              <span class="ios-row-sub">检测重复文件、损坏索引与存储优化建议</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn btn-primary" id="setGoHealthBtn" type="button">直达健康体检</button>
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else if (activeCat.id === "privacy") {
        const { confirm_delete, auto_index } = s.privacy;
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">数据保护与索引</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">删除前确认提示</span>
              <span class="ios-row-sub">将媒体移至「最近删除」前弹出二次确认对话框</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${confirm_delete ? "on" : ""}" id="setConfirmDelSwitch" type="button" role="switch" aria-checked="${confirm_delete}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">后台自动增量索引</span>
              <span class="ios-row-sub">本地引擎静默扫描新增文件并保持检索索引最新</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${auto_index ? "on" : ""}" id="setAutoIndexSwitch" type="button" role="switch" aria-checked="${auto_index}"></button>
            </div>
          </div>
        </div>
      </section>

      <section class="ios-group">
        <div class="ios-group-title">重置偏好</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">恢复默认设置</span>
              <span class="ios-row-sub">将外观、相册、音频与隐私选项全部还原为出厂默认值</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn ios-btn-danger" id="setResetBtn" type="button">恢复默认设置</button>
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else if (tab === "ai") {
        const aiCfg = s.ai || {
            enabled: true,
            inference_provider: "python-local",
            python_device: "auto",
            auto_index: true,
            api_base: "",
            api_model: "",
            has_api_key: false
        };
        const showApi = aiCfg.inference_provider !== "python-local";
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">AI 推理服务</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">启用 AI 智能引擎</span>
              <span class="ios-row-sub">驱动全文语义检索、重复检测、人脸聚类与画质增强</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${aiCfg.enabled ? "on" : ""}" id="setAiEnabledSwitch" type="button" role="switch" aria-checked="${aiCfg.enabled}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">推理服务模式</span>
              <span class="ios-row-sub">默认使用本地 Python 离线推理，可选接入外部 OpenAI 兼容模型</span>
            </div>
            <div class="ios-row-ctrl">
              <select class="sort-select" id="setAiProviderSelect">
                <option value="python-local" ${aiCfg.inference_provider === "python-local" ? "selected" : ""}>Python 本地推理（推荐）</option>
                <option value="hybrid" ${aiCfg.inference_provider === "hybrid" ? "selected" : ""}>混合模式（本地 + 云端）</option>
                <option value="openai-compatible" ${aiCfg.inference_provider === "openai-compatible" ? "selected" : ""}>外部 OpenAI 兼容 API</option>
              </select>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">本地推理计算设备</span>
              <span class="ios-row-sub">优先使用 GPU 加速，无可用显卡时自动回退 CPU</span>
            </div>
            <div class="ios-row-ctrl">
              <select class="sort-select" id="setAiDeviceSelect">
                <option value="auto" ${aiCfg.python_device === "auto" ? "selected" : ""}>自动选择</option>
                <option value="gpu" ${aiCfg.python_device === "gpu" ? "selected" : ""}>优先 GPU</option>
                <option value="cpu" ${aiCfg.python_device === "cpu" ? "selected" : ""}>仅 CPU（省电）</option>
              </select>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">导入后自动离线索引</span>
              <span class="ios-row-sub">新增照片或文档时自动提取特征并更新检索索引</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="ios-switch ${aiCfg.auto_index ? "on" : ""}" id="setAiAutoIndexSwitch" type="button" role="switch" aria-checked="${aiCfg.auto_index}"></button>
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">推理服务状态</span>
              <span class="ios-row-sub" id="setAiStatusText">正在检测 Python AI 推理环境…</span>
            </div>
            <div class="ios-row-ctrl">
              <button class="btn" id="setAiTestBtn" type="button">检测连通性</button>
            </div>
          </div>
        </div>
      </section>

      <section class="ios-group" style="${showApi ? "" : "opacity:0.78;"}">
        <div class="ios-group-title">外部大模型 API（可选）</div>
        <div class="ios-card">
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">API Base URL</span>
              <span class="ios-row-sub">支持 OpenAI 兼容接口地址，如 https://api.openai.com/v1</span>
            </div>
            <div class="ios-row-ctrl">
              <input id="setAiApiBaseInput" type="url" value="${escHtml(aiCfg.api_base || "")}" placeholder="https://api.openai.com/v1" style="width:230px;height:34px;border-radius:10px;border:1px solid var(--border);background:var(--surface);color:var(--text);padding:0 10px;outline:none;" />
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">模型名称</span>
              <span class="ios-row-sub">例如 gpt-4o-mini、deepseek-chat 等</span>
            </div>
            <div class="ios-row-ctrl">
              <input id="setAiApiModelInput" type="text" value="${escHtml(aiCfg.api_model || "")}" placeholder="gpt-4o-mini" style="width:230px;height:34px;border-radius:10px;border:1px solid var(--border);background:var(--surface);color:var(--text);padding:0 10px;outline:none;" />
            </div>
          </div>

          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">API Key（本机加密存储）</span>
              <span class="ios-row-sub">${aiCfg.has_api_key ? "已安全加密保存，留空不修改" : "仅加密保存在本机，不会明文写入配置文件"}</span>
            </div>
            <div class="ios-row-ctrl" style="display:flex;gap:6px;align-items:center;">
              <input id="setAiApiKeyInput" type="password" value="" placeholder="${aiCfg.has_api_key ? "••••••••（已保存）" : "输入 API Key"}" style="width:170px;height:34px;border-radius:10px;border:1px solid var(--border);background:var(--surface);color:var(--text);padding:0 10px;outline:none;" />
              <button class="btn btn-primary" id="setAiSaveApiBtn" type="button">保存</button>
              ${aiCfg.has_api_key ? `<button class="btn" id="setAiClearKeyBtn" type="button">清除</button>` : ""}
            </div>
          </div>
        </div>
      </section>
    `;
    }
    else {
        detailHtml = `
      <section class="ios-group">
        <div class="ios-group-title">关于映集</div>
        <div class="ios-card">
          <div class="ios-about-head">
            ${renderMomentLogo("md")}
            <div class="ios-row-info">
              <span class="ios-row-title" style="font-size:16px;font-weight:600;">映集 Moment</span>
              <span class="ios-row-sub">Liquid Glass 私人影像与创作空间 · 本地隐私优先</span>
            </div>
          </div>
          <div class="ios-row">
            <div class="ios-row-info">
              <span class="ios-row-title">本地引擎状态</span>
              <span class="ios-row-sub">${state.lastPerf ? escHtml(formatPerfChip(state.lastPerf)) : "本地 Python 引擎已就绪"}</span>
            </div>
            <div class="ios-row-ctrl">
              <span class="ios-row-sub" style="font-weight:600;color:var(--accent-text);">本地离线运行</span>
            </div>
          </div>
        </div>
      </section>

      <section class="ios-group">
        <div class="ios-group-title">全局快捷键速查表</div>
        <div class="ios-card">
          <div class="ios-kbd-grid">
            <div class="ios-kbd-item"><span>全局 Spotlight 检索</span><kbd>Ctrl + K</kbd></div>
            <div class="ios-kbd-item"><span>切换频道 1–8</span><kbd>Ctrl + 1..8</kbd></div>
            <div class="ios-kbd-item"><span>打开设置</span><kbd>Ctrl + ,</kbd></div>
            <div class="ios-kbd-item"><span>关闭弹窗/灯箱</span><kbd>Esc</kbd></div>
          </div>
        </div>
      </section>
    `;
    }
    area.innerHTML = `
    <div class="ios-settings-split">
      <nav class="ios-settings-rail" aria-label="设置分类">
        <div class="ios-rail-heading">系统设置</div>
        ${categories.map((cat) => `
          <button class="ios-rail-item ${cat.id === activeCat.id ? "active" : ""}" data-tab="${cat.id}" type="button">
            <span class="ios-rail-icon">${cat.icon}</span>
            <span>${cat.label}</span>
          </button>
        `).join("")}
      </nav>
      <div class="ios-settings-detail">
        <div class="ios-pane-header">
          <h2 class="ios-pane-title">${activeCat.label}</h2>
          <span class="ios-pane-sub">${activeCat.sub}</span>
        </div>
        <div class="ios-settings">${detailHtml}</div>
      </div>
    </div>
  `;
    area.querySelectorAll(".ios-rail-item").forEach((btn) => {
        btn.onclick = () => {
            const nextTab = btn.dataset.tab;
            if (nextTab && nextTab !== state.settingsTab) {
                state.settingsTab = nextTab;
                loadSettingsView();
            }
        };
    });
    if (activeCat.id === "appearance") {
        $("setModeSeg").querySelectorAll(".ios-seg-btn").forEach((btn) => {
            btn.onclick = () => {
                updateSettings({ appearance: { mode: btn.dataset.mode } });
                loadSettingsView();
            };
        });
        $("setThemeOrbGrid").querySelectorAll(".theme-orb-btn").forEach((btn) => {
            btn.onclick = () => {
                updateSettings({ appearance: { mode: btn.dataset.mode, preset: btn.dataset.preset, auto_season: false } });
                loadSettingsView();
            };
        });
        $("setThemeOrbGrid").querySelectorAll(".theme-orb-copy").forEach((btn) => {
            btn.onclick = async () => {
                const item = presets.find((p) => p.id === btn.dataset.copyPreset);
                if (!item)
                    return;
                const payload = JSON.stringify({ id: item.id, name: item.name, light: item.light, dark: item.dark }, null, 2);
                try {
                    if (navigator.clipboard && navigator.clipboard.writeText) {
                        await navigator.clipboard.writeText(payload);
                    }
                    else {
                        const ta = document.createElement("textarea");
                        ta.value = payload;
                        ta.style.position = "fixed";
                        ta.style.opacity = "0";
                        document.body.appendChild(ta);
                        ta.select();
                        document.execCommand("copy");
                        document.body.removeChild(ta);
                    }
                    toast("已复制主题配色");
                }
                catch (_) {
                    toast("复制失败");
                }
            };
        });
        const primaryInput = $("setCustomPrimary");
        const secondaryInput = $("setCustomSecondary");
        const primaryOrb = $("setCustomPrimaryOrb");
        const secondaryOrb = $("setCustomSecondaryOrb");
        const blendOrb = $("setCustomBlendOrb");
        const primaryHexEl = $("setCustomPrimaryHex");
        const secondaryHexEl = $("setCustomSecondaryHex");
        const customRow = $("setCustomOrbRow");
        const customBadge = $("setCustomOrbBadge");
        let customPersistTimer = null;
        const handleCustomOrbInput = (immediate) => {
            const nextPrimary = normalizeHex(primaryInput.value, "#38bdf8");
            const nextSecondary = normalizeHex(secondaryInput.value, "#6366f1");
            primaryOrb.style.setProperty("--orb-c", nextPrimary);
            secondaryOrb.style.setProperty("--orb-c", nextSecondary);
            blendOrb.style.setProperty("--orb-c1", nextPrimary);
            blendOrb.style.setProperty("--orb-c2", nextSecondary);
            primaryHexEl.textContent = nextPrimary.toUpperCase();
            secondaryHexEl.textContent = nextSecondary.toUpperCase();
            $("setThemeOrbGrid").querySelectorAll(".theme-orb-btn").forEach((b) => {
                b.classList.remove("active");
                b.setAttribute("aria-pressed", "false");
                const badge = b.querySelector(".theme-orb-mode-badge");
                if (badge)
                    badge.remove();
            });
            $("setThemeOrbGrid").querySelectorAll(".theme-orb-card").forEach((card) => {
                card.classList.remove("is-active-theme");
            });
            if (customRow)
                customRow.classList.add("is-custom-active");
            if (customBadge)
                customBadge.classList.add("visible");
            state.settings.appearance.preset = "custom";
            state.settings.appearance.auto_season = false;
            state.settings.appearance.custom_primary = nextPrimary;
            state.settings.appearance.custom_secondary = nextSecondary;
            applyPreset("custom");
            clearTimeout(customPersistTimer);
            if (immediate) {
                updateSettings({
                    appearance: {
                        preset: "custom",
                        auto_season: false,
                        custom_primary: nextPrimary,
                        custom_secondary: nextSecondary
                    }
                });
            }
            else {
                customPersistTimer = setTimeout(() => {
                    updateSettings({
                        appearance: {
                            preset: "custom",
                            auto_season: false,
                            custom_primary: nextPrimary,
                            custom_secondary: nextSecondary
                        }
                    });
                }, 120);
            }
        };
        primaryInput.oninput = () => handleCustomOrbInput(false);
        secondaryInput.oninput = () => handleCustomOrbInput(false);
        primaryInput.onchange = () => handleCustomOrbInput(true);
        secondaryInput.onchange = () => handleCustomOrbInput(true);
        $("setGlassSeg").querySelectorAll(".ios-seg-btn").forEach((btn) => {
            btn.onclick = () => {
                updateSettings({ appearance: { glass: btn.dataset.glass } });
                loadSettingsView();
            };
        });
        $("setMotionSwitch").onclick = () => {
            updateSettings({ appearance: { motion: !state.settings.appearance.motion } });
            loadSettingsView();
        };
        const navFlipBtn = $("setNavFlipMotionSwitch");
        if (navFlipBtn) {
            navFlipBtn.onclick = () => {
                updateSettings({ appearance: { nav_flip_motion: !state.settings.appearance.nav_flip_motion } });
                loadSettingsView();
            };
        }
        const navStyleSeg = $("setNavInvertStyleSeg");
        if (navStyleSeg) {
            navStyleSeg.querySelectorAll(".ios-seg-btn").forEach((btn) => {
                btn.onclick = () => {
                    updateSettings({ appearance: { nav_invert_style: btn.dataset.navStyle } });
                    loadSettingsView();
                };
            });
        }
        const autoSeasonBtn = $("setAutoSeasonSwitch");
        if (autoSeasonBtn) {
            autoSeasonBtn.onclick = () => {
                const nextVal = !state.settings.appearance.auto_season;
                updateSettings({ appearance: { auto_season: nextVal } });
                loadSettingsView();
            };
        }
        const festSwitchBtn = $("setFestivalSwitch");
        if (festSwitchBtn) {
            festSwitchBtn.onclick = () => {
                const nextVal = !state.settings.appearance.festival_celebration;
                if (!nextVal)
                    state.festivalPreview = false;
                updateSettings({ appearance: { festival_celebration: nextVal } });
                loadSettingsView();
            };
        }
        const festPreviewBtn = $("setFestivalPreviewBtn");
        if (festPreviewBtn) {
            festPreviewBtn.onclick = () => {
                state.festivalPreview = !state.festivalPreview;
                if (state.festivalPreview) {
                    state.festivalPreviewIndex = 0;
                    if (!state.settings.appearance.motion) {
                        toast("已开启庆典预览（请开启「氛围动效」以查看动态特效）");
                    }
                }
                applyAmbiance();
                loadSettingsView();
            };
        }
        const festCycleBtn = $("setFestivalCycleBtn");
        if (festCycleBtn) {
            festCycleBtn.onclick = () => {
                cycleFestivalPreview();
            };
        }
    }
    else if (activeCat.id === "gallery") {
        const slider = $("setCardMinSlider");
        slider.oninput = (e) => {
            const v = parseInt(e.target.value, 10) || 216;
            state.cardMin = v;
            document.documentElement.style.setProperty("--card-min", v + "px");
            $("setCardMinLabel").textContent = `${v} px（范围 168–280 px）`;
        };
        slider.onchange = (e) => {
            const v = parseInt(e.target.value, 10) || 216;
            updateSettings({ gallery: { card_min: v } });
        };
        $("setSortSelect").onchange = (e) => {
            updateSettings({ gallery: { sort: e.target.value } });
            toast("默认排序已更新");
        };
        $("setTimelineSwitch").onclick = () => {
            updateSettings({ gallery: { timeline_group: !state.settings.gallery.timeline_group } });
            loadSettingsView();
        };
    }
    else if (activeCat.id === "audio") {
        const volSlider = $("setVolSlider");
        volSlider.oninput = (e) => {
            const pct = Math.max(0, Math.min(100, parseInt(e.target.value, 10) || 0));
            $("setVolLabel").textContent = `${pct}%`;
        };
        volSlider.onchange = (e) => {
            const pct = Math.max(0, Math.min(100, parseInt(e.target.value, 10) || 0));
            updateSettings({ audio: { default_volume: Number((pct / 100).toFixed(2)) } });
        };
        $("setLoopSwitch").onclick = () => {
            updateSettings({ audio: { loop: !state.settings.audio.loop } });
            loadSettingsView();
        };
        $("setOpenAudioStudioBtn").onclick = () => openAudioStudio();
    }
    else if (activeCat.id === "storage") {
        $("setOpenLibBtn").onclick = () => {
            if (api.root)
                api.openInShell(api.root);
        };
        $("setChangeLibBtn").onclick = async () => {
            const hasNative = Boolean("momentElectron" in window || window.chrome && window.chrome.webview && window.chrome.webview.postMessage);
            const pickedRaw = hasNative
                ? await api.pickFolder("选择新的媒体库目录")
                : await showPromptDialog({
                    title: "切换媒体库目录",
                    message: "请输入新的媒体库绝对路径",
                    placeholder: "例如 D:\\MediaLibrary",
                    defaultValue: api.root || "",
                    confirmText: "切换"
                });
            const picked = pickedRaw ? String(pickedRaw).trim() : "";
            if (!picked || picked === (api.root || "").trim())
                return;
            try {
                const res = await api.post("/library/root/set", { path: picked, create_if_missing: true });
                api.setRoot((res && res.root) || picked);
                await loadSettingsFromBackend();
                await refreshSummary();
                loadSettingsView();
                toast("已切换媒体库目录");
            }
            catch (err) {
                toast("切换目录失败: " + err.message);
            }
        };
        $("setTrimMemBtn").onclick = async () => {
            try {
                await api.post("/system/trim-memory", {});
                await refreshPerf();
                toast("已释放后端内存缓存");
                loadSettingsView();
            }
            catch (err) {
                toast("释放失败: " + err.message);
            }
        };
        $("setGoHealthBtn").onclick = () => switchView("ai");
    }
    else if (activeCat.id === "privacy") {
        $("setConfirmDelSwitch").onclick = () => {
            updateSettings({ privacy: { confirm_delete: !state.settings.privacy.confirm_delete } });
            loadSettingsView();
        };
        $("setAutoIndexSwitch").onclick = () => {
            updateSettings({ privacy: { auto_index: !state.settings.privacy.auto_index } });
            loadSettingsView();
        };
        $("setResetBtn").onclick = async () => {
            if (!(await showConfirmDialog({
                title: "恢复默认设置",
                message: "确定将所有偏好设置恢复为默认值？",
                confirmText: "恢复默认",
                danger: true
            })))
                return;
            await resetSettings();
        };
    }
    else if (activeCat.id === "ai") {
        const statusEl = $("setAiStatusText");
        api.get("/ai/status").then((raw) => {
            if (!statusEl)
                return;
            const res = (raw || {});
            const pyVer = res.python_version ? `Python ${res.python_version}` : "本地引擎";
            const caps = (res.capabilities || {});
            const capList = [
                caps.fts5 ? "FTS5" : "",
                caps.pillow ? "Pillow" : "",
                caps.opencv ? "OpenCV" : "",
                caps.fsrcnn ? "2×超分" : ""
            ].filter(Boolean).join(" · ");
            statusEl.textContent = `${pyVer} 已就绪${capList ? "（" + capList + "）" : ""}`;
        }).catch(() => {
            if (statusEl)
                statusEl.textContent = "本地 Python 推理服务未响应";
        });
        $("setAiEnabledSwitch").onclick = () => {
            updateSettings({ ai: { enabled: !state.settings.ai.enabled } });
            loadSettingsView();
        };
        $("setAiProviderSelect").onchange = (e) => {
            const val = e.target.value;
            updateSettings({ ai: { inference_provider: val } });
            loadSettingsView();
        };
        $("setAiDeviceSelect").onchange = (e) => {
            const val = e.target.value;
            updateSettings({ ai: { python_device: val } });
        };
        $("setAiAutoIndexSwitch").onclick = () => {
            updateSettings({ ai: { auto_index: !state.settings.ai.auto_index } });
            loadSettingsView();
        };
        $("setAiSaveApiBtn").onclick = async () => {
            const apiBase = ($("setAiApiBaseInput")?.value || "").trim();
            const apiModel = ($("setAiApiModelInput")?.value || "").trim();
            const apiKey = ($("setAiApiKeyInput")?.value || "").trim();
            const patch = { api_base: apiBase, api_model: apiModel };
            if (apiKey)
                patch.api_key = apiKey;
            await updateSettings({ ai: patch });
            toast("AI 模型配置已保存");
            loadSettingsView();
        };
        const clearKeyBtn = $("setAiClearKeyBtn");
        if (clearKeyBtn) {
            clearKeyBtn.onclick = async () => {
                await updateSettings({ ai: { clear_api_key: true } });
                toast("已清除本机加密保存的 API Key");
                loadSettingsView();
            };
        }
        $("setAiTestBtn").onclick = async () => {
            if (statusEl)
                statusEl.textContent = "正在测试 AI 推理服务连通性…";
            try {
                const res = await api.post("/ai/test", {});
                const msg = res.message || (res.ok ? "AI 推理服务连接正常" : "检测未通过");
                const suffix = typeof res.latency_ms === "number" ? `（${res.latency_ms} ms）` : "";
                if (statusEl)
                    statusEl.textContent = msg + suffix;
                toast(msg + suffix);
            }
            catch (err) {
                const msg = "检测失败: " + err.message;
                if (statusEl)
                    statusEl.textContent = msg;
                toast(msg);
            }
        };
    }
}
