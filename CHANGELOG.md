# 更新日志 (Changelog)

本项目遵循 [语义化版本](https://semver.org/lang/zh-CN/) 规范。

## [v0.0.2] - 2026-12-20

### 跨平台 Electron 架构与零依赖核心后端
- **全新 Electron 跨平台桌面外壳（Windows / macOS / Linux）**：完整替代旧版 Windows WebView2 外壳（已移除 `shell/`、`build.ps1`、`MomentNext.exe`），支持无边框液态玻璃窗口、自定义应用图标与三端自动打包。
- **原生 Node.js 零外部依赖核心后端（`apps/desktop/backend/server.cjs`）**：基于 `node:sqlite` + `node:http` 实现媒体库分页、音视频 Range 流式播放、缩略图、音乐、回收站、设置与氛围动效，彻底解除对本机 Python 的强依赖；存在 Python Worker 时自动透明代理 AI / 多轨 / 云空间等高级接口。
- **0ms 独立冷启动开屏与无缝过渡**：新增 `apps/desktop/splash.html` 本地开屏动画，关闭后台渲染节流并等待主窗口首帧提交 GPU 后以透明淡出方式平滑切换，消除冷启动卡顿与黑屏闪烁。
- **「AI 与推理」设置面板与安全凭据存储**：新增推理模式切换（Python 本地 / 混合 / 外部 OpenAI 兼容 API）、本地计算设备调度、连通性检测，以及基于各平台原生安全存储（Windows DPAPI / macOS Keychain / Linux Secret Service）的 API Key 加密保存；Linux 缺少 Secret Service 时将拒绝持久化，不再降级为明文。
- **Python 后端全跨平台解耦**：新增 `services/python-worker/platform_support.py`，统一适配 Windows / macOS / Linux 的数据目录与系统文件打开能力，并由 `scripts/build_worker.py` 打包为独立 `MomentWorker`。
- **发布文档与合规完善**：新增 [第三方开源组件与模型许可声明](licenses/THIRD-PARTY-NOTICES.md)、[安装与运行指南](docs/installation.md)、[系统架构说明](docs/architecture.md)、[隐私与数据说明](docs/privacy.md)、[常见问题排查](docs/troubleshooting.md) 与 [行为准则](CODE_OF_CONDUCT.md)，并统一更新仓库文档导航。

## [v0.0.1] - 2026-12-19

### 初始公开版本
- **TypeScript + WebView2 + Python + SQLite 架构**：采用零打包原生 ES Modules 前端（`web/ts/` 编译输出至 `web/js/modules/`）+ 轻量桌面宿主 + Python 本地回环微服务与 SQLite 原生媒体库，并配置 `.gitattributes` 呈现真实源码语言占比。
- **全新品牌视觉与动态 Logo**：推出「映光之帧 · Moment Prism」液态玻璃动态标志（6 组联动微动 + 悬停加速 + 点击波纹），支持「纯白光点 → 完整动态 Logo」黄金比例（$\phi$）开机演化动画，并同步配备 512×512 高清 `Moment-logo.png` 与多尺寸 `Moment.ico`。
- **全站液态玻璃自定义下拉选择器**：自动接管全站静态与动态 `<select>` 控件，统一毛玻璃浮层与主题强调色选中态，完整适配深浅色与全部主题配色。
- **无边框一体化液态玻璃界面**：100% 满屏通透画布、黄金比例圆角层级、多轨音视频剪辑工作台、3D 黑胶音乐舞台、文档分类与四季/节日氛围动效。
- **SQLite 原生分页与大容量媒体库优化**：收藏/重命名/标签单条增量更新、首屏 60 项原生分页与滚动加载、缩略图并发合并与 512 MB 磁盘缓存淘汰、电池供电自适应降频、后台任务失败重试与断点恢复。
- **ToC 极简云空间**：支持系统浏览器回环授权（PKCE）、应用内 DPAPI 加密保存 OAuth 凭据、连接账号时自动打开对应网盘官网、真实 WebDAV 传输、跨盘中转队列与代理设置。
