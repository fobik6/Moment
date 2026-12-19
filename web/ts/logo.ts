export type MomentLogoSize = "sm" | "md" | "lg";

const SIZE_MAP: Record<MomentLogoSize, number> = {
  sm: 38,
  md: 54,
  lg: 76,
};

let logoUid = 0;

export function renderMomentLogo(size: MomentLogoSize = "sm", extraClass = ""): string {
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

export function initMomentLogoInteractions(): void {
  if (document.documentElement.dataset.momentLogoBound === "1") return;
  document.documentElement.dataset.momentLogoBound = "1";

  document.addEventListener("click", (event) => {
    const target = event.target as HTMLElement | null;
    const logo = target?.closest("[data-moment-logo='1']") as HTMLElement | null;
    if (!logo) return;
    logo.classList.remove("is-pulsing");
    void logo.offsetWidth;
    logo.classList.add("is-pulsing");
    window.setTimeout(() => logo.classList.remove("is-pulsing"), 720);
  });
}

let bootSplashCurrent = 0;

export function updateBootSplash(percent: number, label?: string): void {
  const el = document.getElementById("bootSplash");
  if (!el) return;
  const clamped = Math.max(bootSplashCurrent, Math.min(100, Math.round(percent)));
  bootSplashCurrent = clamped;
  const p = clamped / 100;
  el.style.setProperty("--boot-p", p.toFixed(3));

  const bar = el.querySelector<HTMLElement>(".boot-progress-fill");
  if (bar) bar.style.width = `${clamped}%`;

  const txt = el.querySelector<HTMLElement>(".boot-status");
  if (txt && label) txt.textContent = label;

  el.classList.toggle("stage-base", clamped >= 22);
  el.classList.toggle("stage-frames", clamped >= 52);
  el.classList.toggle("stage-complete", clamped >= 84);
}

export function finishBootSplash(): void {
  const el = document.getElementById("bootSplash");
  if (!el) return;
  updateBootSplash(100, "映集已就绪");
  window.setTimeout(() => {
    el.classList.add("is-done");
    window.setTimeout(() => {
      el.remove();
    }, 460);
  }, 360);
}
