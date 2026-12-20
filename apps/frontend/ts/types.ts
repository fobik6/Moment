export interface Settings {
  appearance: {
    mode: string,
    preset: string,
    custom_primary: string,
    custom_secondary: string,
    glass: string,
    motion: boolean,
    nav_flip_motion: boolean,
    nav_invert_style: string,
    auto_season: boolean,
    festival_celebration: boolean,
    festival_duration_sec: number
  },
  gallery: {
    card_min: number,
    sort: string,
    timeline_group: boolean
  },
  audio: {
    default_volume: number,
    loop: boolean
  },
  privacy: {
    confirm_delete: boolean,
    auto_index: boolean
  },
  ai: {
    enabled: boolean,
    inference_provider: string,
    python_device: string,
    auto_index: boolean,
    api_base: string,
    api_model: string,
    has_api_key?: boolean,
    api_key?: string,
    clear_api_key?: boolean
  }
}

export interface MediaItem { id: string | number; kind: string; title?: string; doc_category?: string; category?: string; format_category?: string
  created_at?: string; added_at?: string; tag_ids?: Id[]; tags?: {id: Id; name: string; color?: string}[]
  favorite?: boolean; is_favorite?: boolean; size_bytes?: number; width?: number; height?: number; exif?: object; name?: string; media_id?: string; bytes?: number; filename?: string; path?: string; size?: number; mtime?: string | number }
export interface SummaryResponse { counts: Record<string, number> }
interface Category { id: string; name: string; count: number; color?: string }
export interface DocSummaryResponse { total: number; formats: DocFormat[]; customCategories: Category[] }
export interface DocPod { kind: string; label: string; count: number; filterValue: string; color?: string; items: MediaItem[] }
export interface AmbianceResponse { local_date: string; region?: string; season?: { label: string; id?: string; preset?: string; palette?: string[] }; festival?: Festival | null }
export interface Festival { custom_summary?: string; next_date?: string | null; custom_label?: string | null; custom_ritual?: string | null; effect?: string | null; custom_effect?: string | null; palette?: string[] | null; next_id?: string | null;  id?: string | null; name?: string | null; active?: boolean; preheat?: boolean; greeting?: string | null; next_name?: string | null; days_until?: number | null }
export interface LyricsResponse { source_label?: string; source?: string; rawLrc?: string; lrc?: string;  raw_lrc?: string; lines?: { time?: number; text?: string; time_sec?: number; t?: number; line?: string }[] }

export interface CloudOAuthTemplate {
  authorizeUrl?: string; tokenUrl?: string; davUrl?: string; scope?: string
  authorize_url?: string; token_url?: string; dav_url?: string
  clientId?: string; client_id?: string
}
export interface CloudProvider {
  id: string; name: string; color: string; icon: string; desc: string
  connected: boolean; account: string; mode: string; auth_mode: string; sync_dir: string
  webdav_url: string; file_count: number; used_bytes: number; total_bytes: number
  oauth_available: boolean; oauth_configured?: boolean; oauthConfigured?: boolean
  oauth_template?: CloudOAuthTemplate; oauthTemplate?: CloudOAuthTemplate
  default_sync_dir?: string; defaultSyncDir?: string
  officialUrl?: string; official_url?: string
  consoleUrl?: string; console_url?: string
  last_sync: string; paused: boolean
  nickname: string; avatar: string; remote: boolean; experimental?: boolean
}
export interface CloudOAuthState {
  provider: string; status: string; error: string
}
export interface CloudNetworkState {
  mode: "system" | "manual" | "direct"; url: string
}
export interface CloudCacheState {
  bytes: number; limit: number; free: number
}
export interface CloudFile {
  name: string; rel_path: string; size: number; mtime: string; ext: string; kind: string
}
export interface CloudTransfer {
  id: string; source_provider: string; target_provider: string; mode: string
  files: string[]; status: string; progress: number; completed_files: number
  total_files: number; error: string; created_at: string
  phase: string; speed: number; eta: number; bytes_total: number; bytes_done: number
}
type ListResponse<T, K extends string> = T[] | Partial<Record<K | "items", T[]>>
type Provider = Partial<CloudProvider> & Partial<Record<"provider_id" | "description" | "account_label" | "user" | "local_path", string> & Record<"count" | "size", number>>
export type CloudProvidersResponse = Provider[] | {
  providers?: Provider[]; items?: Provider[]; drives?: Provider[]
  oauth?: Partial<CloudOAuthState> | null
  network?: Partial<CloudNetworkState> | null
  cache?: Partial<CloudCacheState> | null
}
type FileEntry = Partial<CloudFile> & { filename?: string; file_name?: string; bytes?: number; modified_at?: string; updated_at?: string }
type Transfer = Partial<CloudTransfer> & { task_id?: string; source?: string; target?: string; file_names?: string[]; percent?: number; message?: string }
type Id = MediaItem["id"]
export interface MomentAPI {
  root: string
  token: string
  setRoot(root: string): void
  get<T = unknown>(path: string): Promise<T>
  post(path: "/library/root/set", body: object): Promise<{root: string}>
  post(path: "/library/list", body: object): Promise<{items?: MediaItem[]; media?: MediaItem[]}>
  post<T = unknown>(path: string, body?: unknown, signal?: AbortSignal): Promise<T>
  importUpload(root: string, files: unknown[], options?: object): Promise<{ imported?: number | unknown[]; imported_count?: number; count?: number; error?: string }>
  docsAssign(root: string, mediaIds: Id[], categoryId: Id): Promise<unknown>
  docsAutoClassify(root: string): Promise<unknown>
  createCategory(root: string, name: string, color: string): Promise<unknown>
  renameCategory(root: string, id: Id, name: string, color: string): Promise<unknown>
  deleteCategory(root: string, id: Id): Promise<unknown>
  musicDelete(root: string, id: Id): Promise<unknown>
  libraryStage(stage: string): void
  winMin(): void
  winMax(): void
  winClose(): void
  winDrag(): void
  pickFiles(filter?: string, multi?: boolean): Promise<string[]>
  saveFile(filter?: string, defaultName?: string): Promise<unknown>
  openPath(path: string): void
  docsSummary(root: string): Promise<DocSummaryResponse>
  docsLibraryView(root: string): Promise<{pods: DocPod[]}>
  musicLyrics(root: string, id: Id, regenerate?: boolean): Promise<LyricsResponse>
  musicLyricsSave(root: string, id: Id, rawLrc: string): Promise<LyricsResponse>
  cloudProviders(root: string): Promise<CloudProvidersResponse>
  cloudOAuth(root: string, provider: string): Promise<{ ok?: boolean; url?: string; error?: string }>
  cloudOAuthConfig?(payload: Record<string, unknown>): Promise<{ ok?: boolean; error?: string }>
  cloudOpenOfficial(provider: string, target?: "official" | "console"): Promise<{ ok?: boolean; url?: string; error?: string }>
  cloudFiles(root: string, provider: string): Promise<ListResponse<FileEntry, "files">>
  cloudTransfersList(root: string): Promise<ListResponse<Transfer, "tasks" | "transfers">>
  cloudConnect(payload: Record<string, unknown>): Promise<unknown>
  cloudDisconnect(root: string, provider: string): Promise<unknown>
  cloudSettings(payload: Record<string, unknown>): Promise<unknown>
  cloudNetwork(payload: Record<string, unknown>): Promise<{ ok?: boolean; reachable?: boolean; latency_ms?: number; message?: string; error?: string }>
  cloudCacheClear(root: string): Promise<{ ok?: boolean; freed_bytes?: number }>
  cloudSync(root: string, provider: string): Promise<unknown>
  cloudControl(root: string, taskId: string, command: "pause" | "resume" | "retry"): Promise<unknown>
  cloudUploadFromLibrary(root: string, provider: string, ids: Id[]): Promise<unknown>
  cloudDownloadToLibrary(root: string, provider: string, names: string[]): Promise<unknown>
  cloudTransfer(payload: Record<string, unknown>): Promise<unknown>
  cloudTransfersClear(root: string): Promise<unknown>
  pickFolder(title?: string): Promise<string>
  openInShell(path: string): void
  fileUrl(path: string): string
  thumbUrl(path: string, width?: number): string
}
declare global {
  interface Window { __momentGlobalDropGuard?: boolean; MomentAPI: MomentAPI; chrome?: { webview?: { postMessage(message: unknown): void } } }
}

export interface LyricLine { time: number; text: string }
export interface AudioTrack {
  path: string; name?: string; volume: number; fade_in: number; fade_out: number
  trim_start: number; trim_end: number; waveform: number[]
}
export interface RGB { r: number; g: number; b: number }

export interface AmbianceEffect {
  seasonId: string; festivalEffect: string | null; festivalIntensity: string
  festivalPalette?: string[] | null; festivalDurationSec: number; showcaseNonce: number
}

export interface DocFormat { id: string; label: string; count: number; color: string }
export interface MediaList { total?: number; items?: MediaItem[]; media?: MediaItem[]; tracks?: MediaItem[] }
export interface Waveform { peaks?: number[]; buckets?: number[]; waveform?: number[]; duration_sec?: number }
export interface MediaDetails extends Partial<MediaItem> {
  ext?: string; modified_at?: string; full_path?: string; palette?: string[]; colors?: string[]
  item?: MediaDetails; meta?: MediaDetails
}
