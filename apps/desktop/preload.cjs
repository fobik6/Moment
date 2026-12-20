const { contextBridge, ipcRenderer } = require("electron");

contextBridge.exposeInMainWorld("momentElectron", {
  postMessage({ type }) {
    if (["win:min", "win:max", "win:toggle-max", "win:close"].includes(type)) {
      ipcRenderer.send(type);
    }
  },
  pickFolder: title => ipcRenderer.invoke("pick-folder", title),
  openExternal: url => ipcRenderer.invoke("open-external", url)
});

window.addEventListener("DOMContentLoaded", () => {
  for (const el of document.querySelectorAll(".titlebar-drag, .titlebar-center")) {
    el.style.webkitAppRegion = "drag";
  }
});
