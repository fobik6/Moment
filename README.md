<div align="center">
  <img src="Moment-logo.png" width="116" alt="映集标志">
  <h1>映集 · Moment</h1>
  <p><strong>把一场旅行的照片、配乐、短片和手记，收进同一个项目。</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Windows-0078D4?style=flat-square" alt="Windows">
    <img src="https://img.shields.io/badge/.NET_Framework-4.x_WPF-512BD4?style=flat-square" alt=".NET Framework 4.x WPF">
    <img src="https://img.shields.io/badge/Backend-Python_%2B_SQLite-3776AB?style=flat-square" alt="Python + SQLite">
    <a href="https://github.com/fobik6/Moment/releases/tag/v1.0.2"><img src="https://img.shields.io/badge/Release-v1.0.2-178465?style=flat-square" alt="v1.0.2 Release"></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License"></a>
  </p>
  <p>
    <a href="https://github.com/fobik6/Moment/releases/download/v1.0.2/Moment-Windows.zip"><strong>下载 v1.0.2 完整便携版</strong></a>　·　
    <a href="https://github.com/fobik6/Moment/releases/tag/v1.0.2">发布说明</a>　·　
    <a href="#快速开始">快速开始</a>　·　
    <a href="#核心特性">核心特性</a>　·　
    <a href="#开发指南">开发指南</a>
  </p>
</div>

## 界面实景

映集是一款采用 **C# (WPF) 桌面前端 + Python 图像与 AI 后端 + SQLite 本地媒体库** 构建的 Windows 素材管理工具。液态玻璃界面把颜色留给内容，用半透明面板区分导航、卡片与播放控件。点击截图可查看原图。

<table>
  <tr>
    <td width="50%" align="center">
      <strong>新版画廊 · 标签分组与时间筛选</strong><br/><br/>
      <img src="docs/screenshots/tags-overview.png" alt="标签分组与时间筛选" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>影像色彩卡 · EXIF 与修图入口</strong><br/><br/>
      <img src="docs/screenshots/photo-palette.png" alt="影像色彩卡与修图入口" width="100%" />
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <strong>双色球主题 · 弥散配色库</strong><br/><br/>
      <img src="docs/screenshots/themes.png" alt="主题色球与配色库" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>液态玻璃 · 8 种自定义材质</strong><br/><br/>
      <img src="docs/screenshots/material-3.png" alt="材质设置预览" width="100%" />
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <strong>音乐频道 · 3D 黑胶舞台</strong><br/><br/>
      <img src="docs/screenshots/music-light.png" alt="浅色音乐播放器" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>无边框毛玻璃 · 设置界面</strong><br/><br/>
      <img src="docs/screenshots/settings-light.png" alt="无边框毛玻璃设置页" width="100%" />
    </td>
  </tr>
  <tr>
    <td width="50%" align="center">
      <strong>四季画布 · 二十四节气</strong><br/><br/>
      <img src="docs/screenshots/solar-scenes.png" alt="节气场景预览" width="100%" />
    </td>
    <td width="50%" align="center">
      <strong>文档库 · Apple 风格卡片</strong><br/><br/>
      <img src="docs/screenshots/docs.png" alt="不同格式的文档卡片" width="100%" />
    </td>
  </tr>
</table>

## 快速开始

### 推荐：Windows 完整便携版（开箱即用，无需安装 Python）

1. 从 [v1.0.2 发布页](https://github.com/fobik6/Moment/releases/tag/v1.0.2) 下载 **Moment-Windows.zip**（约 70 MB）。
2. 将压缩包完整解压到有写入权限的独立目录（**请保留 `PhotoWorker/` 文件夹**），双击运行 **Moment.exe**。
3. 新建一个收纳盒，例如「海边三日」。把照片、视频、配乐和行程表拖入库中，右键素材，选择 **移入收纳盒 → 海边三日**。
4. 点击顶部工具栏的 **搜索与分析** 图标，即可进行本地名称/标签搜索、重复文件检测、相似人脸分组，或在配置模型 API 后启用语义搜索与智能分类。

> 迁移或备份时请保留本地 `Library/` 目录（内含 SQLite 数据库与 XML 兼容副本）。通过外部路径引用的文件也请单独备份。

## 核心特性

### 01　材质、配色与二十四节气画布

- **8 种液态玻璃材质** 与 **6 套双色弥散主题** 分开调节，支持复制、命名、导出与导入自定义配色。
- **本地二十四节气日历** 按日期自动切换四季画布，离线可用；独立预览器支持逐个翻看节气画面。
- 统一优化了左侧导航栏与 Logo 比例，并移除空状态页面的冗余双层玻璃叠层。

### 02　影像色彩卡、修图与老照片超分辨率

- **圆角斜向渐变色彩卡**：自动提取照片最多 5 种主色，默认 135° 渐变（3:1 比例），点击即可复制 HEX 色号，支持自定义配色并持久化保存（不改动原图）。
- **无边框灯箱与本地修图**：支持缩放、平移、参数调节、裁剪、**按住对比原图**、**多步撤销/重做（`Ctrl+Z` / `Ctrl+Y`）**与**自定义调色预设**持久化。
- **老照片修复**：内置本地 **FSRCNN 2× 超分辨率**模型（离线即可使用，保留透明通道，支持实时分块进度与随时取消），并支持接入大模型进行 AI 破损修复。
- **极速响应与大库流畅**：常见图片格式优先走 WPF 原生解码，`PhotoWorker` 采用常驻后台进程（空闲自动回收），千张级媒体库分批增量渲染不卡主线程。

### 03　Python AI 后端与多 Agent 智能分析

点击顶部「搜索与分析」图标即可呼出统一面板：

- **本地能力（无需 API）**：名称与标签实时搜索、**离线全文与语义检索**（SQLite **FTS5** 文档正文检索含命中片段、EXIF、年份/横竖屏、中英文同义词、标签与主色调匹配）、两级快速查重 + **dHash 视觉相似图检测**、改进的本地相似人脸分组（CLAHE + HOG + HSV 复合特征）、**媒体库健康体检**（死链/孤儿/损坏图检测与安全缓存压缩）以及**持久化后台增量索引队列**。
- **AI 能力（可自配兼容接口）**：多 Agent 意图识别与跨类型分类（图片、视频、文档、音频）、图片内容识别、视频抽帧分析、语音转文字、语义搜索。调用外部模型前会明确提示发送范围，并支持任务取消。

### 04　SQLite 媒体库与项目收纳

- **SQLite 主存储引擎**：媒体、标签、项目关系、音乐、色彩索引与回收站全面接入 SQLite，同时保留 XML 兼容副本以支持异常恢复。
- **按格式查找，按项目收纳**：左侧 7 个文档属性入口，识别 70+ 种扩展名（[DocumentHubBackend.cs](src/DocumentHubBackend.cs)）；右侧以 2×2 拼图预览项目收纳盒。
- **标签封面页与时间筛选**：「标签」以四宫格封面展示各分类及数量；原侧栏「最近 30 天」合并为「所有回忆」右上角的时间筛选（全部时间、今天、近 7 天、近 30 天、自定义日期范围）。

### 05　音乐频道与 3D 黑胶舞台

音乐频道用旋转的 3D 黑胶唱片展示播放状态，支持波形点击跳转、方向键微调，以及最小化至系统托盘后的快捷切歌与播放控制。

### 06　双显卡与轻薄笔记本专项优化

- **预览不掉帧**：修复打开应用内文件预览时主窗口失焦导致动态背景降帧的问题，预览期间保持前台流畅帧率。
- **自定义帧率**：在「设置 → 显示与互动 → 背景帧率」中，可保持自动适配，或手动设置 **10–60 FPS**（步进 1 FPS），重启后记忆生效。
- **轻薄本与双显卡自适应**：根据窗口所在显示器显卡、插拔电源与系统低电量状态自动调节目标帧率、粒子数量、模糊强度与缩略图缓存内存上限（32 MB / 64 MB 起），并在小屏高缩放比例下自动适配窗口尺寸。详细分档规则见 [GpuAdapter.cs](src/GpuAdapter.cs)。

### 07　最近删除与快速预览

「最近删除」入口整合至顶部工具栏（分析图标左侧）。移除素材后 5 秒内可通过「撤销」提示恢复，或在最近删除中完整还原原有标签、收纳盒与收藏状态；超过 30 天的记录会在启动时自动清理。

## 技术架构

| 层级 | 技术栈 | 职责 |
| --- | --- | --- |
| 桌面界面 | C# / .NET Framework 4.x / WPF | 液态玻璃材质、动态四季背景、媒体浏览、灯箱、3D 黑胶舞台、系统托盘 |
| 图像与 AI 后端 | Python / Pillow / OpenCV / PyInstaller | 照片解码与增强、色彩提取、FSRCNN 2× 超分辨率、重复检测、人脸分组、多 Agent AI 接口 |
| 本地存储 | SQLite + XML 兼容副本 | 媒体索引、色彩缓存、标签、项目收纳盒、音乐与回收站记录 |

## 操作速查

| 位置 | 操作 | 效果 |
| --- | --- | --- |
| 选中单个素材 | `Space` | 快速预览，再按 `Space` 或 `Esc` 关闭 |
| 媒体库 | `Ctrl+F` | 打开搜索与分析面板 |
| 选中素材 | `Delete` | 移入最近删除 |
| 媒体库 | `Ctrl+Z` | 撤销移除 |
| 照片灯箱 | 滚轮 / 拖动 | 缩放 / 平移 |
| 照片灯箱 | `←` / `→` | 上一张 / 下一张 |
| 灯箱、节气预览器 | `Esc` | 关闭当前预览 |
| 节气预览器 | `←` / `→` | 前后切换节气 |
| 音乐波形获得焦点时 | `←` / `→` | 后退 / 前进 5 秒 |
| 文件夹标签获得焦点时 | `F2` | 重命名文件夹 |
| 文件夹名称输入框 | `Enter` / `Esc` | 保存 / 取消 |
| 素材卡片 | 右键 → 移入收纳盒 | 归档到指定项目 |

## 开发指南

### 源码导航

| 模块 | 入口与职责 |
| --- | --- |
| 界面与浏览 | [Program.cs](src/Program.cs) 启动与测试分派，[AppLibraryView.cs](src/AppLibraryView.cs) 组织素材库，[BrowseTools.cs](src/BrowseTools.cs) 时间筛选与工具栏 |
| 媒体库引擎 | [Catalog.cs](src/Catalog.cs) SQLite 读写与迁移，[Categories.cs](src/Categories.cs) 与 [TagUI.cs](src/TagUI.cs) 标签封面分类 |
| 影像与分析 | [PhotoEditor.cs](src/PhotoEditor.cs) 修图与色彩卡，[LocalPhoto.cs](src/LocalPhoto.cs) 本地图像处理，[MediaAnalysis.cs](src/MediaAnalysis.cs) 与 [AiService.cs](src/AiService.cs) 分析与 AI 调用 |
| Python 后端 | [backend/photo.py](backend/photo.py) 入口与羽化超分，[backend/local_server.py](backend/local_server.py) 本地鉴权微服务，[backend/catalog_store.py](backend/catalog_store.py) 媒体/标签/项目 CRUD，[backend/trash_manager.py](backend/trash_manager.py) 回收站事务，[backend/doc_classifier.py](backend/doc_classifier.py) 70+ 文档归类，[backend/task_queue.py](backend/task_queue.py) 断点任务队列，[backend/feature_store.py](backend/feature_store.py) 增量特征库，[backend/doc_index.py](backend/doc_index.py) FTS5 全文检索，[backend/library_health.py](backend/library_health.py) 媒体库体检，[backend/media_ops.py](backend/media_ops.py) 与 [backend/ai_worker.py](backend/ai_worker.py) |
| 主题与动效 | [ThemeLibrary.cs](src/ThemeLibrary.cs) 配色，[MaterialStyle.cs](src/MaterialStyle.cs) 材质，[SolarCalendar.cs](src/SolarCalendar.cs) 二十四节气 |
| 文档与项目 | [DocumentBoxes.cs](src/DocumentBoxes.cs) 属性与收纳盒视图，[Projects.cs](src/Projects.cs) 项目归类 |
| 音乐与查看器 | [MusicChannel.cs](src/MusicChannel.cs)、[MusicStage.cs](src/MusicStage.cs)、[WaveformTrack.cs](src/WaveformTrack.cs)、[PhotoZoomSurface.cs](src/PhotoZoomSurface.cs) |
| 性能与硬件 | [GpuAdapter.cs](src/GpuAdapter.cs) 双显卡与轻薄本分档，[TrayUpdates.cs](src/TrayUpdates.cs) 托盘与版本更新检查 |
| 自动化测试 | [FolderVerification.cs](src/FolderVerification.cs)、[TagVerification.cs](src/TagVerification.cs)、[ProjectVerification.cs](src/ProjectVerification.cs)、[backend/test_media.py](backend/test_media.py) |

### 本地编译与运行

在安装了 .NET Framework 4.x（含 WPF 和 64 位 C# 编译器）的 64 位 Windows 上，进入仓库根目录执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
if ($LASTEXITCODE -eq 0) { Start-Process .\Moment.exe }
```

### 打包独立便携版（含 Python 后端）

在激活已安装 `backend/requirements.txt` 依赖的 Python 虚拟环境后执行：

```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r .\backend\requirements.txt
powershell -ExecutionPolicy Bypass -File .\backend\package.ps1
```

打包脚本会构建 `PhotoWorker`、编译 `Moment.exe`、在隔离环境中验证取色与增强能力，并生成 `Moment-Windows.zip`。

### 自动化测试

在 Windows 桌面会话中运行以下 PowerShell 脚本，依次验证程序自检、文件夹、照片、标签、项目收纳与回收站功能：

```powershell
$root = Join-Path $env:TEMP ("Moment-" + [guid]::NewGuid())
foreach ($test in '--self-test','--folder-test','--photo-test','--tags-test','--project-test','--trash-test') {
    $out = New-Item -ItemType Directory -Path (Join-Path $root $test.TrimStart('-'))
    $process = Start-Process .\Moment.exe -ArgumentList "$test `"$($out.FullName)`"" -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$test 失败，请检查 $out" }
}
Write-Output $root
```

## 更新日志与贡献

- 完整版本变更记录请查看 [CHANGELOG.md](CHANGELOG.md)。
- 欢迎提交 Issue 或 Pull Request，参与前请阅读 [CONTRIBUTING.md](CONTRIBUTING.md)。
- 第三方模型许可：内置的 FSRCNN 2× 超分辨率权重遵循 [backend/FSRCNN-LICENSE.txt](backend/FSRCNN-LICENSE.txt)（来源见 [backend/FSRCNN-source.txt](backend/FSRCNN-source.txt)）。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。
