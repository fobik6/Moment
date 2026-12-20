export const ICONS: Record<string, (size?: number) => string>;
export const toast: (...args: unknown[]) => unknown;
export const escHtml: (value: unknown) => string;
export const refreshSummary: (...args: unknown[]) => unknown;
export const formatPerfChip: (...args: unknown[]) => unknown;
export const refreshPerf: (...args: unknown[]) => unknown;
export const showConfirmDialog: (...args: unknown[]) => unknown;
export const showPromptDialog: (...args: unknown[]) => Promise<string | null>;
export function formatSize(bytes?: number): string
export function formatShortDate(item: import("./types.js").CloudFile | import("./types.js").MediaItem): string
export function mediaName(item: import("./types.js").MediaItem): string

export function mediaPath(item: unknown): string
export function mediaRel(item: unknown): string
export function mediaKind(item: unknown): string
export function fileExt(item: unknown): string
export function docCategoryMeta(item: unknown): { tint: string; color: string; label: string; icon: string }
export function formatTimelineDate(item: unknown): string
export function setNavBadge(view: string, count: number): void
