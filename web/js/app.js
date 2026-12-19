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
import { initMomentLogoInteractions } from "./modules/logo.js";

async function boot() {
  initTheme(loadSettingsView);
  initGlassSelect();
  initMomentLogoInteractions();
  initWindowControls();
  initNav({ loadTags, loadGallery, loadMusicView, loadAIView, loadCloudView, loadTrashView, loadSettingsView });
  initModals();
  initSpotlight();
  initMotionEngine();
  await loadSettingsFromBackend();
  await fetchAmbiance();
  setInterval(fetchAmbiance, 10 * 60 * 1000);
  await refreshSummary();
  api.libraryStage("summary");
  const loaded = await loadCurrentView();
  api.libraryStage(loaded === false ? "failed" : "ready");
  refreshPerf();
  setInterval(refreshPerf, 8000);
}

boot().catch(error => {
  console.error(error);
  galleryAction("映集未能完成初始化", "请重新加载工作区。", "重新加载", () => location.reload());
  api.libraryStage("failed");
});
