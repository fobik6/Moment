<div align="center">
  <img src="assets/icon.png" width="116" alt="映集标志">
  <h1>映集 · Moment</h1>
  <p><strong>把一场旅行的照片、配乐、短片和手记，收进同一个项目。</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Platform-Windows%20%7C%20macOS%20%7C%20Linux-0078D4?style=flat-square" alt="Windows | macOS | Linux">
    <img src="https://img.shields.io/badge/Desktop-Electron_%2B_TypeScript-47848F?style=flat-square" alt="Electron + TypeScript">
    <img src="https://img.shields.io/badge/Backend-Node.js_%2B_Python_%2B_SQLite-3776AB?style=flat-square" alt="Node.js + Python + SQLite">
    <a href="https://github.com/fobik6/Moment/releases/tag/v0.0.2"><img src="https://img.shields.io/badge/Version-v0.0.2-178465?style=flat-square" alt="v0.0.2"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License"></a>
  </p>
  <p>
    <a href="https://github.com/fobik6/Moment/releases"><strong>前往 Releases 下载</strong></a>　·　
    <a href="docs/installation.md">安装指南</a>　·　
    <a href="docs/architecture.md">系统架构</a>　·　
    <a href="docs/privacy.md">隐私说明</a>　·　
    <a href="docs/troubleshooting.md">故障排查</a>　·　
    <a href="licenses/THIRD-PARTY-NOTICES.md">第三方许可</a>
  </p>
</div>

## 项目简介

**映集（Moment）** 是一款面向个人创作者与普通用户的跨平台本地数字资产管理桌面应用（支持 **Windows / macOS / Linux**），采用 **Electron 跨平台桌面外壳 + 原生 Node.js 零依赖核心后端（`node:sqlite`） + 可选 Python AI/多轨引擎 + TypeScript 零打包液态玻璃前端** 架构，将照片、视频、音乐、文档与云空间统一收纳于流畅的无边框一体化界面中。

## 界面预览

<table>
  <tr>
    <td width="50%" align="center">
      <strong>无边框液态玻璃 · 画廊主页</strong><br/><br/>
      <img src="docs/screenshots/gallery-dark.png" alt="无边框液态玻璃画廊主页" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>音乐频道 · 3D 黑胶舞台</strong><br/><br/>
      <img src="docs/screenshots/music.png" alt="音乐频道 3D 黑胶舞台" width="100%" />
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <strong>云空间 · 极简多云盘中心</strong><br/><br/>
      <img src="docs/screenshots/cloud.png" alt="云空间极简多云盘中心" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>浅色模式 · 材质与主题设置</strong><br/><br/>
      <img src="docs/screenshots/settings-light.png" alt="浅色模式设置界面" width="100%" />
    </td>
  </tr>
</table>

## 核心特性

### 01　跨平台 Electron 外壳与零黑屏冷启动
- **三端统一体验**：基于 Electron 打造无边框一体化液态玻璃主窗口，原生支持 Windows / macOS / Linux 三端打包与运行。
- **0ms 独立开屏与丝滑切换**：冷启动瞬间弹出本地无边框开屏动画（旋转圆角流光环 + 纯白种子光点演化为动态 Logo），主窗口后台全速预渲染并在首帧就绪后无缝淡出切换，零白屏、零黑屏。

### 02　零 Python 依赖核心后端 + 可选 Python 高级引擎
- **原生 Node.js 核心服务（`apps/desktop/backend/`）**：基于 Node.js 内置 `node:sqlite` 与 `node:http`，零外部依赖即可独立运行媒体库分页、音视频 Range 流式播放、缩略图、音乐、回收站、设置与氛围动效，彻底摆脱对本机 Python 环境的强依赖。
- **Python 高级引擎透明代理（`services/python-worker/`）**：发行包内置独立的 Python Worker，按需处理 AI 离线推理（FTS5 全文检索、人脸聚类、2× 超分）、多轨音视频剪辑与云空间服务；源码开发模式需另行安装 Python 依赖。

### 03　AI 与推理中心
- **灵活推理模式**：在「设置 → AI 与推理」中支持自由切换 **Python 本地推理**、**混合模式** 或 **外部 OpenAI 兼容 API**。
- **本地设备调度与密钥安全**：支持自动 / 优先 GPU / 仅 CPU 调度、导入后自动离线索引与一键连通性检测；API Key 与云空间凭据通过各平台原生安全存储（Windows DPAPI / macOS Keychain / Linux Secret Service）加密保存，绝不以明文写入配置文件（Linux 缺少 Secret Service 时将拒绝持久化，不再降级为明文）。

### 04　大容量媒体库、影像工作室与多轨剪辑
- **SQLite 增量读写与原生分页**：收藏、重命名、标签修改均为单条增量更新；列表首屏加载 60 项、滚动自动追加；同时保留 XML 兼容备份与异常自动恢复。
- **影像工作室与 3D 黑胶音乐舞台**：支持主色渐变卡、调色预设、多步撤销/重做、本地 **FSRCNN 2× 老照片超分辨率**、黑胶旋转播放、波形定位、动态歌词与白噪音环境音引擎。
- **多维度收纳与 30 天回收站**：支持 70+ 文档扩展名自动归类、项目收纳盒、标签四宫格封面、时间筛选与回收站完整还原。

### 05　极简云空间与跨盘中转
- 支持系统浏览器回环授权（PKCE）与 WebDAV 真实文件传输，具备并发控制、进度/速率显示、暂停继续、失败重试、重启恢复与代理设置。详见 [services/python-worker/CLOUD.md](services/python-worker/CLOUD.md)。

## 快速开始

### 方式一：下载安装包 / 便携版（推荐）
1. 前往 [Releases](https://github.com/fobik6/Moment/releases) 下载对应平台版本：
   - **Windows**：安装版（NSIS）或便携版（Portable）
   - **macOS**：`.dmg`
   - **Linux**：`.AppImage`
2. 安装或解压后直接运行 **Moment** 即可开始使用（发行包已内置独立 Python Worker，无需提前安装 Python）。
3. 详细安装步骤、校验和（`SHA256SUMS.txt`）核对、未签名提示处理及 Linux Secret Service 说明，请参阅 [安装与运行指南](docs/installation.md)。

### 方式二：从源码运行与打包
1. 安装 **Node.js 24+**，从仓库根目录安装依赖并启动：
   ```bash
   npm ci --prefix apps/desktop
   npm --prefix apps/desktop start
   ```
2. （可选）如需启用 Python 本地 AI 推理、多轨剪辑与云空间高级能力，安装 **Python 3.12** 及依赖：
   ```bash
   pip install -r services/python-worker/requirements.txt
   ```
3. 制作包含 Python Worker 的安装包，请按文末「构建发行包」操作。

> 迁移或备份时请保留设置中指定的个人媒体库目录（内含 `moment.sqlite` 数据库与 XML 兼容副本）。

## 项目结构

```text
Moment/
├── apps/desktop/                 # Electron 跨平台桌面外壳与原生 Node.js 核心后端
│   ├── main.cjs              # 主进程：无边框窗口、无缝冷启动开屏、IPC 与生命周期管理
│   ├── splash.html           # 0ms 冷启动独立开屏动画
│   ├── preload.cjs           # 安全渲染进程桥接
│   ├── backend/server.cjs    # 零外部依赖 Node.js 核心后端（node:sqlite + HTTP + 透明代理）
│   └── package.json          # Electron 与 electron-builder 三端打包配置
├── apps/frontend/                      # 零打包液态玻璃前端
│   ├── ts/                   # TypeScript 严格类型源码（gallery/music/theme/cloud/settings 等）
│   ├── js/                   # 编译输出的原生 ES Modules
│   ├── styles/               # 无边框液态玻璃主题与样式
│   └── index.html            # 应用入口
├── services/python-worker/                  # 可选 Python 高级引擎（跨平台适配、AI 推理、多轨剪辑、云空间）
│   ├── platform_support.py   # Windows / macOS / Linux 凭证加密、电池与系统能力适配
│   ├── local_server.py       # 本地 HTTP 微服务
│   ├── web_api.py            # 业务 API、AI 设置与缩略图调度
│   ├── catalog_store.py      # SQLite 原生分页、增量读写与 XML 恢复
│   ├── cloud_*.py            # 云空间 OAuth/PKCE、WebDAV 与传输队列
│   ├── multitrack_*.py       # 多轨音视频剪辑引擎
│   └── tests/test_*.py             # 后端自动化测试套件
├── assets/                   # 应用图标
├── scripts/build_worker.py   # 构建独立 Python 引擎
└── .github/workflows/        # GitHub Actions 跨平台自动化测试、打包与发布流水线
```

## 开发与测试

### 前端 TypeScript 编译
```bash
cd apps/frontend
npx tsc -p tsconfig.json
```

### Node.js 核心后端测试
```bash
node apps/desktop/backend/test_server.cjs
```

### Python 后端自动化测试
```bash
python -m unittest discover -s services/python-worker/tests -t services/python-worker -p "test_*.py"
```

## 文档导航

- [安装与运行指南](docs/installation.md)：下载校验、未签名提示说明、Linux Secret Service 前置条件与源码构建
- [系统架构说明](docs/architecture.md)：Electron 外壳、Node.js 核心后端、Python Worker 与安全边界
- [隐私与数据说明](docs/privacy.md)：本地优先原则、网络请求边界与凭据加密存储机制
- [常见问题排查](docs/troubleshooting.md)：SmartScreen / Gatekeeper / AppImage / Secret Service 等问题处理
- [云空间接入说明](services/python-worker/CLOUD.md)：WebDAV、OAuth/PKCE 与跨盘中转配置
- [安全策略](SECURITY.md) · [参与贡献](CONTRIBUTING.md) · [行为准则](CODE_OF_CONDUCT.md) · [更新日志](CHANGELOG.md)

## 开源协议

本项目本体代码基于 [MIT License](LICENSE) 开源。第三方开源组件与内置预训练模型（含 Apache-2.0 许可的 FSRCNN 2× 模型）的许可声明见 [licenses/THIRD-PARTY-NOTICES.md](licenses/THIRD-PARTY-NOTICES.md)。

### 构建发行包

从仓库根目录开始，在已激活的 Python 3.12 虚拟环境中执行以下命令。每个平台须在对应系统构建。Windows 目录版可将最后一行换成 `npm --prefix apps/desktop run pack`。

```sh
python -m pip install -r services/python-worker/requirements.txt
npm ci --prefix apps/frontend
npm --prefix apps/frontend run build
npm ci --prefix apps/desktop
npm --prefix apps/desktop run dist
```
