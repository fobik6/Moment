# 系统架构说明

**映集 · Moment** 采用「**Electron 桌面外壳 + 零依赖 Node.js 核心后端 + 可选 Python 高级引擎 + 零打包 TypeScript 前端**」的四层本地架构，所有核心媒体管理能力均在本地回环网络中运行。

---

## 1. 整体架构图

```mermaid
flowchart LR
    subgraph Desktop["apps/desktop (Electron)"]
        Main["main.cjs\n主进程 / 窗口与生命周期"]
        Splash["splash.html\n0ms 独立开屏"]
        Preload["preload.cjs\n受控 IPC 桥接"]
        NodeCore["backend/server.cjs\nNode.js 核心后端 (node:sqlite + node:http)"]
    end

    subgraph Frontend["apps/frontend (渲染进程)"]
        UI["index.html + styles/ + js/\n(由 ts/ 编译为原生 ES Modules)"]
    end

    subgraph Worker["services/python-worker (可选高级引擎)"]
        PyServer["local_server.py + web_api.py\nAI 推理 / FSRCNN 2x / 多轨剪辑 / 云空间"]
    end

    subgraph Storage["本地存储与系统安全存储"]
        DB["moment.sqlite + XML 备份"]
        Vault["DPAPI / Keychain / Secret Service"]
    end

    Main --> Splash
    Main --> Preload --> UI
    Main --> NodeCore
    UI -- "HTTP + 256-bit Token\n(127.0.0.1 随机端口)" --> NodeCore
    NodeCore --> DB
    NodeCore -- "按需透明代理" --> PyServer
    PyServer --> DB
    PyServer --> Vault
```

---

## 2. 模块职责

### 2.1 桌面外壳与核心后端（`apps/desktop/`）

- **`main.cjs`**：Electron 主进程，负责：
  - 冷启动时立即显示本地 `splash.html` 开屏窗口，后台启动核心后端与主窗口预渲染，首帧就绪后平滑切换。
  - 生成每次启动唯一的 256-bit 随机鉴权 Token，启动本地核心 HTTP 服务。
  - 注册受信任来源校验（`trusted(event)`）的 IPC 通道（窗口最小化/最大化/关闭、目录选择、外部 HTTP/HTTPS 链接打开）。
  - 在应用退出时关闭本地服务与所有连接。
- **`preload.cjs`**：在 `contextIsolation: true`、`sandbox: true`、`nodeIntegration: false` 模式下向渲染进程暴露最小化桥接 API。
- **`backend/server.cjs`**：零第三方依赖的 Node.js 核心后端（基于内置 `node:sqlite`、`node:http`、`node:crypto`、`node:fs`）：
  - 独立承担媒体库原生分页、增删改查、音视频 Range 流式播放、缩略图生成、音乐播放、30 天回收站、设置与氛围动效。
  - 当检测到已打包的 `MomentWorker` 或本机可用的 Python 环境时，将 AI 推理、多轨音视频剪辑与云空间等高级接口透明代理至 Python Worker。

### 2.2 零打包前端（`apps/frontend/`）

- 源码位于 `apps/frontend/ts/`，通过 `tsc -p tsconfig.json` 编译为原生浏览器 ES Modules 输出至 `apps/frontend/js/`，运行时不依赖前端打包器或第三方 UI 框架。
- 样式位于 `apps/frontend/styles/`，实现无边框液态玻璃布局、深浅色与多主题切换、自定义下拉选择器等视觉组件。

### 2.3 Python 高级引擎（`services/python-worker/`）

- **服务入口**：`local_server.py`、`web_api.py` 提供本地回环 HTTP 微服务。
- **数据与索引**：`catalog_store.py`（SQLite 增量读写与 XML 恢复）、`doc_classifier.py` / `doc_index.py`（70+ 文档类型归类与索引）、`feature_store.py`。
- **AI 与影像处理**：`ai_service.py`、`ai_worker.py`、`photo.py`、`media_ops.py`、`media_studio.py`，内置未修改的 `FSRCNN_x2.pb` 模型用于本地 2× 超分辨率。
- **音视频多轨与音乐**：`multitrack_engine.py`、`audio_multitrack_engine.py`、`lyrics_engine.py`、`ambiance_engine.py`。
- **云空间**：`cloud_hub.py`、`cloud_auth.py`、`cloud_dav.py`、`cloud_jobs.py`（OAuth/PKCE 回环授权、WebDAV 传输、并发队列与断点续传，详见 [CLOUD.md](../services/python-worker/CLOUD.md)）。
- **跨平台适配**：`platform_support.py` 统一处理 Windows / macOS / Linux 的数据目录、文件定位打开与系统能力适配。

### 2.4 构建与打包脚本（`scripts/`）

- **`scripts/build_worker.py`**：调用 PyInstaller（`--onedir`）将 `services/python-worker/local_server.py` 及 `FSRCNN_x2.pb` 打包为独立目录 `apps/desktop/worker/MomentWorker`。
- **`apps/desktop/package.json`**：通过 `electron-builder` 将桌面外壳、前端编译产物、`MomentWorker`、图标及许可文件组装为各平台发行包（许可文件自动收集至 `resources/licenses/`）。

---

## 3. 安全边界设计

1. **本地回环隔离**：Node.js 核心后端与 Python Worker 均仅绑定 `127.0.0.1` 随机空闲端口，不向局域网或公网监听。
2. **单次会话鉴权**：每次启动生成独立随机 256-bit Token，拦截未授权的本地请求。
3. **渲染进程沙箱**：主窗口与开屏窗口均启用 `sandbox: true`、`contextIsolation: true`、`nodeIntegration: false`；所有 IPC 调用均校验 `event.senderFrame` 来源。
4. **敏感凭据保护**：AI API Key 与云盘凭据通过操作系统原生安全存储加密保存（Windows DPAPI / macOS Keychain / Linux Secret Service）；Linux 缺少 Secret Service 时拒绝持久化，不降级为明文。
