<div align="center">
  <img src="Moment-logo.png" width="116" alt="映集标志">
  <h1>映集 · Moment</h1>
  <p><strong>把一场旅行的照片、配乐、短片和手记，收进同一个项目。</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Windows-0078D4?style=flat-square" alt="Windows">
    <img src="https://img.shields.io/badge/Frontend-TypeScript_%2B_WebView2-3178C6?style=flat-square" alt="TypeScript + WebView2">
    <img src="https://img.shields.io/badge/Backend-Python_%2B_SQLite-3776AB?style=flat-square" alt="Python + SQLite">
    <a href="https://github.com/fobik6/Moment/releases/tag/v1.0.2"><img src="https://img.shields.io/badge/Version-v1.0.2-178465?style=flat-square" alt="v1.0.2"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License"></a>
  </p>
  <p>
    <a href="https://github.com/fobik6/Moment/releases"><strong>前往 Releases 下载</strong></a>　·　
    <a href="#快速开始">快速开始</a>　·　
    <a href="#核心特性">核心特性</a>　·　
    <a href="#项目结构">项目结构</a>　·　
    <a href="#开发与测试">开发与测试</a>
  </p>
</div>

## 项目简介

**映集（Moment）** 是一款面向个人创作者与普通用户的 Windows 本地数字资产管理桌面应用，采用 **TypeScript 零打包液态玻璃前端（WebView2 轻量宿主） + Python 本地回环微服务 + SQLite 原生媒体库** 架构，将照片、视频、音乐、文档与云空间统一收纳于流畅的无边框一体化界面中。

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

### 01　无边框一体化液态玻璃界面
- **无边框通透布局**：顶栏、左侧导航与主内容区无缝融合，搭配黄金比例同心圆角层级（`20px / 16px / 12px / 8px`），深浅色模式同步适配。
- **材质、双色主题与二十四节气画布**：支持多套液态玻璃材质与双色弥散主题，内置本地二十四节气日历与四季动态画布。

### 02　大容量媒体库与 SQLite 原生引擎
- **SQLite 增量读写与原生分页**：收藏、重命名、标签修改均为单条增量更新；列表首屏加载 60 项、滚动自动追加，万级素材首屏查询仅需约 14 ms；同时保留 XML 兼容备份与异常自动恢复。
- **高效缩略图调度**：并发请求自动合并去重、磁盘缓存容量可控（默认 512 MB 自动清理），电池供电时自动降低并发与索引频率，兼顾轻薄本续航与温控。
- **多维度收纳与文档库**：支持 70+ 文档扩展名自动归类、项目收纳盒、标签四宫格封面、时间筛选与 30 天回收站完整还原。

### 03　影像工作室、音乐舞台与多轨剪辑
- **影像色彩卡与本地修图**：自动提取照片主色渐变卡，支持无边框灯箱、调色预设、多步撤销/重做及本地 **FSRCNN 2× 老照片超分辨率**。
- **音乐频道与 3D 黑胶舞台**：支持黑胶旋转播放、波形定位、动态歌词解析与白噪音环境音引擎。
- **音视频多轨工作台**：内置轻量级多轨视频与音频剪辑引擎（基于 FFmpeg，带分辨率/帧率上限与超时保护）。

### 04　云空间与本地安全凭证
- **面向 ToC 的极简云空间**：突出常用网盘入口，支持系统浏览器回环授权（PKCE）与 WebDAV 真实文件传输，高级选项（Token / 自定义地址）折叠收纳。
- **本机安全存储**：凭证通过 **Windows DPAPI** 加密保存，绝不以明文写入配置文件或前端存储。
- **本地中转跨盘传输**：支持并发限制、进度与速率显示、暂停/继续、失败重试、重启恢复、代理设置与本地缓存一键清理。详见 [backend/CLOUD.md](backend/CLOUD.md)。

### 05　离线智能分析与持久化任务队列
- **离线检索与体检**：内置 SQLite **FTS5** 文档全文检索、两级查重 + dHash 视觉相似图检测、本地相似人脸分组与媒体库健康体检。
- **可靠后台队列**：支持全量/增量索引、失败文件记录与一键重试、断点续传；也可按需配置兼容大模型 API 启用语义搜索与智能分类。

## 快速开始

### 方式一：下载便携版（推荐）
1. 前往 [Releases](https://github.com/fobik6/Moment/releases) 下载 `Moment-Windows.zip`。
2. 解压至具有写入权限的独立目录，双击运行 `MomentNext.exe` 即可开始使用。

### 方式二：从源码运行
1. 安装 **Python 3.10+** 及依赖：
   ```powershell
   pip install -r backend/requirements.txt
   ```
2. 编译 WebView2 轻量桌面宿主：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
3. 运行生成的可执行文件 `MomentNext.exe`（修改 `web/` 前端代码后，在应用内按 **F5** 即可热刷新）。

> 迁移或备份数据时请保留本地 `Library/` 目录（内含 SQLite 数据库与 XML 兼容副本）。

## 项目结构

```text
Moment/
├── backend/              # Python 本地回环微服务、SQLite 媒体库、AI/媒体引擎与云空间后端
│   ├── local_server.py   # 本地 HTTP 微服务（127.0.0.1 随机端口 + Token 鉴权）
│   ├── web_api.py        # 前端业务 API、缩略图调度与缓存管理
│   ├── catalog_store.py  # SQLite 原生分页、增量读写与 XML 恢复
│   ├── cloud_*.py        # 云空间 OAuth/PKCE、WebDAV、DPAPI 凭证与传输队列
│   ├── multitrack_*.py   # 多轨音视频剪辑引擎
│   ├── task_queue.py     # 持久化后台任务队列与失败重试
│   └── test_*.py         # 后端自动化测试套件
├── web/                  # 零打包液态玻璃前端
│   ├── ts/               # TypeScript 严格类型源码（types/state/gallery/music/theme/cloud/settings 等）
│   ├── js/               # 编译输出的原生 ES Modules（浏览器/WebView2 直接加载）
│   ├── styles/           # 无边框液态玻璃主题与样式
│   └── index.html        # 应用入口
├── shell/                # Windows WebView2 轻量桌面宿主构建脚本
├── build.ps1             # 一键构建入口
└── .github/workflows/    # GitHub Actions 自动构建、测试与便携包发布流水线
```

## 开发与测试

### 前端 TypeScript 编译
```powershell
cd web
npm install
npx tsc -p tsconfig.json
```

### 后端自动化测试
```powershell
python .\backend\test_library.py
python .\backend\test_studio.py
python .\backend\test_perf.py
python .\backend\test_web_api.py
python .\backend\test_cloud.py
python .\backend\test_media.py
```

### 构建 Windows 完整便携包
```powershell
powershell -ExecutionPolicy Bypass -File .\backend\package.ps1 -OutputZip .\Moment-Windows.zip
```

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
