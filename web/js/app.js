import { api } from "./modules/state.js";
import { initWindowControls, refreshSummary, refreshPerf } from "./modules/ui.js";
import { loadSettingsFromBackend, initTheme, fetchAmbiance, initMotionEngine } from "./modules/theme.js";
import { initNav, loadCurrentView, initModals } from "./modules/navigation.js";
import { loadSettingsView } from "./modules/settings.js";
import { loadTags, galleryAction, loadGallery } from "./modules/gallery.js";
import { loadMusicView } from "./modules/music.js";
import { loadAIView, loadTrashView } from "./modules/library.js";
import { loadCloudView } from "./modules/cloud.js";
import { initSpotlight } from "./modules/spotlight.js";
import { initGlassSelect } from "./modules/glass_select.js";
import { initMomentLogoInteractions, updateBootSplash, finishBootSplash } from "./modules/logo.js";

async function boot() {
  updateBootSplash(12, "正在初始化液态玻璃主题…");
  initTheme(loadSettingsView);
  initGlassSelect();
  initMomentLogoInteractions();
  initWindowControls();
  initNav({ loadTags, loadGallery, loadMusicView, loadAIView, loadCloudView, loadTrashView, loadSettingsView });
  initModals();
  initSpotlight();
  initMotionEngine();
  updateBootSplash(36, "正在加载个性设置…");
  await loadSettingsFromBackend();
  updateBootSplash(58, "正在同步氛围与光影…");
  await fetchAmbiance();
  setInterval(fetchAmbiance, 10 * 60 * 1000);
  updateBootSplash(78, "正在整理标签与时间线…");
  await refreshSummary();
  api.libraryStage("summary");
  updateBootSplash(92, "正在呈现媒体库…");
  const loaded = await loadCurrentView();
  api.libraryStage(loaded === false ? "failed" : "ready");
  finishBootSplash();
  refreshPerf();
  setInterval(refreshPerf, 8000);
}

boot().catch(error => {
  console.error(error);
  finishBootSplash();
  galleryAction("映集未能完成初始化", "请重新加载工作区。", "重新加载", () => location.reload());
  api.libraryStage("failed");
});
