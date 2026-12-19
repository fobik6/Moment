const SIZE_MAP = {
    sm: 38,
    md: 54,
    lg: 76,
};
let logoUid = 0;
export function renderMomentLogo(size = "sm", extraClass = "") {
    const px = SIZE_MAP[size] ?? 38;
    const uid = `mlg_${++logoUid}`;
    const cls = `moment-logo moment-logo--${size}${extraClass ? ` ${extraClass}` : ""}`;
    return `
    <span class="${cls}" style="width:${px}px;height:${px}px;" data-moment-logo="1" role="img" aria-label="映集 Moment 动态标志">
      <span class="moment-logo-orbit" aria-hidden="true"></span>
      <span class="moment-logo-glow" aria-hidden="true"></span>
      <svg class="moment-logo-svg" viewBox="0 0 64 64" width="${px}" height="${px}" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
        <defs>
          <linearGradient id="${uid}_bg" x1="6" y1="4" x2="58" y2="60" gradientUnits="userSpaceOnUse">
            <stop offset="0%" stop-color="#0EA5E9" />
            <stop offset="42%" stop-color="#3B82F6" />
            <stop offset="76%" stop-color="#6366F1" />
            <stop offset="100%" stop-color="#8B5CF6" />
          </linearGradient>
          <radialGradient id="${uid}_sheen" cx="0.22" cy="0.16" r="0.72">
            <stop offset="0%" stop-color="#FFFFFF" stop-opacity="0.5" />
            <stop offset="100%" stop-color="#FFFFFF" stop-opacity="0" />
          </radialGradient>
          <linearGradient id="${uid}_sweep" x1="0" y1="0" x2="1" y2="0">
            <stop offset="0%" stop-color="#FFFFFF" stop-opacity="0" />
            <stop offset="50%" stop-color="#FFFFFF" stop-opacity="0.65" />
            <stop offset="100%" stop-color="#FFFFFF" stop-opacity="0" />
          </linearGradient>
          <clipPath id="${uid}_clip">
            <rect x="2.5" y="2.5" width="59" height="59" rx="15" />
          </clipPath>
        </defs>

        <!-- Squircle liquid glass base -->
        <rect x="2.5" y="2.5" width="59" height="59" rx="15" fill="url(#${uid}_bg)" />
        <rect x="2.5" y="2.5" width="59" height="59" rx="15" fill="url(#${uid}_sheen)" />

        <!-- Animated light sweep -->
        <g clip-path="url(#${uid}_clip)">
          <rect class="moment-logo-sweep" x="-36" y="-14" width="28" height="92" rx="10" fill="url(#${uid}_sweep)" />
        </g>

        <!-- Inner glass rim -->
        <rect x="3.5" y="3.5" width="57" height="57" rx="14" stroke="#FFFFFF" stroke-opacity="0.44" stroke-width="1.3" />

        <!-- Back tilted memory frame (Photo & Document) -->
        <g class="moment-logo-frame-back">
          <rect x="15" y="15" width="34" height="34" rx="7.5" fill="#FFFFFF" fill-opacity="0.18" stroke="#FFFFFF" stroke-opacity="0.58" stroke-width="1.35" />
        </g>

        <!-- Front crisp glass frame (Gallery) -->
        <g class="moment-logo-frame-front">
          <rect x="15" y="15" width="34" height="34" rx="7.5" fill="#FFFFFF" fill-opacity="0.24" stroke="#FFFFFF" stroke-opacity="0.92" stroke-width="1.55" />
        </g>

        <!-- Rotating aperture light arc -->
        <g class="moment-logo-arc">
          <circle cx="32" cy="32" r="11.2" stroke="#FFFFFF" stroke-opacity="0.34" stroke-width="1.4" />
          <circle cx="32" cy="32" r="11.2" stroke="#FFFFFF" stroke-opacity="0.96" stroke-width="1.8" stroke-linecap="round" stroke-dasharray="22 50" />
        </g>

        <!-- Center play prism (Video & Music) -->
        <g class="moment-logo-core">
          <path d="M29.2 26.8C29.2 25.95 30.12 25.43 30.85 25.86L38.35 30.31C39.06 30.73 39.06 31.77 38.35 32.19L30.85 36.64C30.12 37.07 29.2 36.55 29.2 35.7V26.8Z" fill="#FFFFFF" fill-opacity="0.98" />
        </g>

        <!-- Top-right inspiration spark -->
        <g class="moment-logo-spark">
          <path d="M48.5 10.6L49.9 14.1L53.4 15.5L49.9 16.9L48.5 20.4L47.1 16.9L43.6 15.5L47.1 14.1L48.5 10.6Z" fill="#FFFFFF" />
        </g>
      </svg>
    </span>
  `;
}
export function initMomentLogoInteractions() {
    if (document.documentElement.dataset.momentLogoBound === "1")
        return;
    document.documentElement.dataset.momentLogoBound = "1";
    document.addEventListener("click", (event) => {
        const target = event.target;
        const logo = target?.closest("[data-moment-logo='1']");
        if (!logo)
            return;
        logo.classList.remove("is-pulsing");
        void logo.offsetWidth;
        logo.classList.add("is-pulsing");
        window.setTimeout(() => logo.classList.remove("is-pulsing"), 720);
    });
}
let bootTargetProgress = 0;
let bootDisplayProgress = 0;
let bootStartTime = 0;
let bootRafId = 0;
let bootReadyToFinish = false;
let bootFinished = false;
let bootLatestLabel = "正在唤醒光影空间…";
// Golden-ratio pacing: 1150ms minimum reveal so fast local boots still showcase
// the white-dot -> full-logo morph without feeling sluggish.
const BOOT_MIN_DURATION_MS = 1150;
const BOOT_HOLD_AFTER_FULL_MS = 260;
function applyBootVisual(percent) {
    const el = document.getElementById("bootSplash");
    if (!el)
        return;
    const clamped = Math.max(0, Math.min(100, percent));
    const p = clamped / 100;
    el.style.setProperty("--boot-p", p.toFixed(4));
    const bar = el.querySelector(".boot-progress-fill");
    if (bar)
        bar.style.width = `${clamped.toFixed(1)}%`;
    const txt = el.querySelector(".boot-status");
    if (txt && bootLatestLabel)
        txt.textContent = bootLatestLabel;
    // Golden ratio stage thresholds: φ^-3 (23.6%), φ^-2 (38.2%), φ^-1 (61.8%)
    el.classList.toggle("stage-base", clamped >= 23.6);
    el.classList.toggle("stage-frames", clamped >= 38.2);
    el.classList.toggle("stage-complete", clamped >= 61.8);
}
function tickBootSplash(now) {
    if (bootFinished)
        return;
    if (!bootStartTime)
        bootStartTime = now;
    const elapsed = now - bootStartTime;
    // Ease-out golden curve for visual time budget (0 -> 100 over BOOT_MIN_DURATION_MS)
    const t = Math.min(1, elapsed / BOOT_MIN_DURATION_MS);
    const timeBudget = (1 - Math.pow(1 - t, 2.2)) * 100;
    // Effective ceiling: follow real progress, capped by timeBudget until ready
    const ceiling = bootReadyToFinish
        ? Math.min(100, timeBudget)
        : Math.min(92, Math.max(bootTargetProgress, Math.min(bootTargetProgress + 6, timeBudget)));
    // Smooth exponential lerp toward ceiling
    bootDisplayProgress += (ceiling - bootDisplayProgress) * 0.16;
    if (Math.abs(ceiling - bootDisplayProgress) < 0.25) {
        bootDisplayProgress = ceiling;
    }
    applyBootVisual(bootDisplayProgress);
    if (bootReadyToFinish && bootDisplayProgress >= 99.6 && elapsed >= BOOT_MIN_DURATION_MS) {
        bootFinished = true;
        applyBootVisual(100);
        const el = document.getElementById("bootSplash");
        if (el) {
            window.setTimeout(() => {
                el.classList.add("is-done");
                window.setTimeout(() => el.remove(), 460);
            }, BOOT_HOLD_AFTER_FULL_MS);
        }
        return;
    }
    bootRafId = window.requestAnimationFrame(tickBootSplash);
}
function ensureBootLoop() {
    if (!bootRafId && !bootFinished) {
        bootRafId = window.requestAnimationFrame(tickBootSplash);
    }
}
export function updateBootSplash(percent, label) {
    const el = document.getElementById("bootSplash");
    if (!el || bootFinished)
        return;
    bootTargetProgress = Math.max(bootTargetProgress, Math.min(100, percent));
    if (label)
        bootLatestLabel = label;
    ensureBootLoop();
}
export function finishBootSplash() {
    const el = document.getElementById("bootSplash");
    if (!el || bootFinished)
        return;
    bootTargetProgress = 100;
    bootLatestLabel = "映集已就绪";
    bootReadyToFinish = true;
    ensureBootLoop();
}
