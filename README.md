<div align="center">
  <img src="public/Moment-logo.png" width="116" alt="映集标志">
  <h1>映集 · Moment</h1>
  <p><strong>把一场旅行的照片、配乐、短片和手记，收进同一个项目。</strong></p>
  <p>
    <img src="https://img.shields.io/badge/Windows-0078D4?style=flat-square" alt="Windows">
    <img src="https://img.shields.io/badge/.NET_Framework-4.0-512BD4?style=flat-square" alt=".NET Framework 4.0">
    <img src="https://img.shields.io/badge/UI-WPF-725AC1?style=flat-square" alt="WPF">
    <a href="https://github.com/fobik6/ones_workflow/releases/tag/v1.0.0"><img src="https://img.shields.io/badge/Release-v1.0.0-178465?style=flat-square" alt="v1.0.0 Release"></a>
    <img src="https://img.shields.io/badge/Cloudflare-Workers-F38020?style=flat-square" alt="Cloudflare Workers">
  </p>
  <p><a href="https://github.com/fobik6/ones_workflow/releases/download/v1.0.0/Moment.exe"><strong>下载 v1.0.0</strong></a>　·　<a href="#快速开始">快速开始</a>　·　<a href="#核心特性">核心特性</a>　·　<a href="#开发指南">开发指南</a></p>
</div>

## 界面实景

映集是一款用 C# 和 WPF 编写的 Windows 本地素材库。2026 版的液态玻璃界面把颜色留给内容，用半透明面板区分导航、卡片与播放控件。点击截图可查看原图。

<table>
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

1. 从 [v1.0.0 发布页](https://github.com/fobik6/ones_workflow/releases/tag/v1.0.0) 下载 **Moment.exe**，放进有写入权限的独立目录，在 Windows 上双击运行。
2. 新建一个收纳盒，例如「海边三日」。把照片、视频、配乐和行程表拖入库中，右键素材，选择 **移入收纳盒 → 海边三日**。
3. 打开照片检查细节，切到音乐频道试听配乐。要找行程表时，在文档属性中选择 **表格与数据**。

> 迁移或备份时请保留本地 `Library/` 目录。通过外部路径引用的文件也请单独备份。

## 核心特性

### 01　材质与配色分开调整

从 **8 种材质风格**中选择面板质感，再用 **6 套双色弥散主题**搭配背景。两个色球展示同一主题的配色。想保留原方案时，先复制主题，再修改颜色并命名。自定义主题可导出，也可在另一台电脑上导入。

### 02　跟随二十四节气的四季画布

本地节气日历按日期切换场景，离线也能随季节更新。独立预览器可以逐个翻看节气，无需修改系统日期就能比较春分与秋分的画面。

### 03　按格式查找，按项目收纳

- **左侧有 7 个属性入口**，包括全部属性、办公文档、PDF 与电子书、表格与数据、演示汇报、笔记与代码、其他文档。
- **右侧以 2×2 拼图预览项目**。一个收纳盒可以同时放入图片、视频、音乐和文档，四格只用于预览，不限制文件数量。
- **识别 70+ 种扩展名**，覆盖 DOCX、EPUB、CSV、Keynote、Markdown、PSD、DWG 等。[格式映射表](src/DocumentHubBackend.cs)决定文件如何归类，打开专业格式可能需要系统关联应用。

### 04　从灯箱到黑胶唱机

无边框灯箱把切图、缩放和平移放在同一视图中，方便连续比较照片。音乐频道用旋转的 3D 黑胶唱片显示播放状态，点击波形即可跳到目标片段，再用方向键微调。

### 05　让频繁操作保持流畅

[项目官网](public/index.html)列出的深浅色切换参考耗时为 **24.7 ms**，实际表现随设备和内容变化。移除素材时，界面以 **180 ms** 的轻量动画提供反馈，后台异步处理移除任务。缩略图缓存减少重复解码，搜索框则在输入停顿 **180 ms** 后再筛选，避免每次按键都刷新列表。

### 06　根据显卡调整渲染负载

下表列出 NVIDIA 10–50 系列和 AMD Radeon（A 卡）的代表型号。帧率为前台与失焦时的上限，实际表现取决于硬件和负载。

| 档位 | NVIDIA 示例 | AMD 示例 | 前台 / 失焦 FPS | 缩略图并发 |
| --- | --- | --- | --- | --- |
| 节能 | GT 1030、GTX 1050、1060、1650 | RX 580、5500 XT、6500 XT | 30 / 8 | 2 |
| 均衡 | GTX 1070、1080、1660，RTX 2060、2080、3050、3060、4050 | RX 5700、6600、6750 XT、7600、7700 XT，Radeon 780M | 48 / 12 | 4 |
| 高画质 | RTX 3070–3090、4060–4090、5050–5090 | RX 6800、6950 XT、7800 XT、7900 XTX、9060、9070 XT | 60 / 20 | 6 |

自动模式下，WPF 渲染等级低于 Tier 2 或型号未匹配时使用节能档。双显卡选择与具体型号规则见 [GpuAdapter.cs](src/GpuAdapter.cs)。


## 操作速查

| 位置 | 操作 | 效果 |
| --- | --- | --- |
| 照片灯箱 | 滚轮 / 拖动 | 缩放 / 平移 |
| 照片灯箱 | ← / → | 上一张 / 下一张 |
| 灯箱、节气预览器 | `Esc` | 关闭当前预览 |
| 节气预览器 | ← / → | 前后切换节气 |
| 音乐波形获得焦点时 | ← / → | 后退 / 前进 5 秒 |
| 文件夹标签获得焦点时 | `F2` | 重命名文件夹 |
| 文件夹名称输入框 | `Enter` / `Esc` | 保存 / 取消 |
| 素材卡片 | 右键 → 移入收纳盒 | 归档到指定项目 |

## 开发指南

### 源码导航

| 模块 | 入口与职责 |
| --- | --- |
| 界面 | [Program.cs](src/Program.cs) 启动应用并分派测试参数，[AppLibraryView.cs](src/AppLibraryView.cs) 组织素材库与搜索 |
| 主题 | [ThemeLibrary.cs](src/ThemeLibrary.cs) 管理配色，[MaterialStyle.cs](src/MaterialStyle.cs) 定义材质，[SolarCalendar.cs](src/SolarCalendar.cs) 计算节气 |
| 文档与项目 | [DocumentBoxes.cs](src/DocumentBoxes.cs) 构建属性与收纳盒视图，[Projects.cs](src/Projects.cs) 处理项目归类 |
| 音乐 | [MusicChannel.cs](src/MusicChannel.cs) 管理频道，[MusicStage.cs](src/MusicStage.cs) 绘制唱片，[WaveformTrack.cs](src/WaveformTrack.cs) 处理定位 |
| 查看器 | [PhotoZoomSurface.cs](src/PhotoZoomSurface.cs) 处理缩放与切图，[PhotoInspector.cs](src/PhotoInspector.cs) 显示照片信息 |
| 性能 | [GpuAdapter.cs](src/GpuAdapter.cs) 选择渲染档位，[RemovalEffect.cs](src/RemovalEffect.cs) 控制移除动画 |
| 测试 | [FolderVerification.cs](src/FolderVerification.cs)、[TagVerification.cs](src/TagVerification.cs)、[ProjectVerification.cs](src/ProjectVerification.cs) 验证文件夹、标签与项目行为 |

### 本地编译与运行

在安装了 .NET Framework 4.x（含 WPF 和 64 位 C# 编译器）的 64 位 Windows 上，进入仓库根目录，用 PowerShell 执行以下命令。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
if ($LASTEXITCODE -eq 0) { Start-Process .\Moment.exe }
```

[构建脚本](build.ps1) 编译 `src/` 下的 C# 文件，默认输出到仓库根目录。可追加 `-OutputPath .\bin\Moment.exe` 指定位置。

推送到 main、提交拉取请求或手动运行 [工作流](.github/workflows/build.yml) 会生成 Windows 构建包。推送形如 `v1.0.0` 的标签还会创建 GitHub Release 并附上同一次构建的可执行文件。


### 自动化测试

在 Windows 桌面会话中运行。每个参数后都要提供独立的测试目录，用于保存样本、截图或错误报告。以下 PowerShell 脚本依次检查应用整体、文件夹、照片信息、标签和项目收纳。

```powershell
$root = Join-Path $env:TEMP ("Moment-" + [guid]::NewGuid())
foreach ($test in '--self-test','--folder-test','--photo-test','--tags-test','--project-test') {
    $out = New-Item -ItemType Directory -Path (Join-Path $root $test.TrimStart('-'))
    $process = Start-Process .\Moment.exe -ArgumentList "$test `"$($out.FullName)`"" -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$test 失败，请检查 $out" }
}
Write-Output $root
```

### 使用 Cloudflare Workers 部署官网

安装 Node.js LTS 和 npm，在仓库根目录运行以下命令。先用本地地址预览，按 Ctrl+C 停止预览后再登录并部署。

```sh
npx wrangler@4 dev
npx wrangler@4 login
npx wrangler@4 deploy
```

[wrangler.jsonc](wrangler.jsonc) 将 `public/` 作为静态资源目录，默认 Worker 名称为 `ones-workflow`。在自己的账户部署时可修改 `name`。官网只发布 [首页](public/index.html) 和静态资源，桌面程序由 GitHub 分发。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。