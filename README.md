<p align="center"><img src="public/Moment-logo.png" width="112" alt="映集 Logo"></p>

# 映集 · Moment

映集是一款基于 C# 和 WPF 的 Windows 桌面应用。你可以把同一项目的图片、视频、音乐和文档放进同一个文件夹，按项目整理素材，直接在库中预览。

[下载正式版](https://github.com/fobik6/ones_workflow/releases) · [获取 Windows 构建版](https://github.com/fobik6/ones_workflow/actions/workflows/build.yml)

如果还没有正式版，登录 GitHub，打开一次成功的构建，在 **Artifacts** 中下载 **Moment-Windows**。解压到可写目录，双击 `Moment.exe`。备份素材时请保留本地 `Library/` 目录。

## 核心功能

- **整理项目**　拖入素材，使用分类、文件夹和多选管理相关文件。
- **查看图片**　在无边框灯箱中按原始比例查看，用滚轮缩放、拖动平移。
- **播放音乐**　通过波形进度条定位片段，播放时显示旋转黑胶唱片。
- **个性化界面**　切换深浅主题与四季配色，按显卡能力调整动画和缩略图加载。

## 显卡自动适配

下表列出 NVIDIA 10–50 系列和 AMD Radeon（A 卡）的代表型号。帧率为前台与失焦时的上限，实际表现取决于硬件和负载。

| 档位 | NVIDIA 示例 | AMD 示例 | 前台 / 失焦 FPS | 缩略图并发 |
| --- | --- | --- | --- | --- |
| 节能 | GT 1030、GTX 1050、1060、1650 | RX 580、5500 XT、6500 XT | 30 / 8 | 2 |
| 均衡 | GTX 1070、1080、1660，RTX 2060、2080、3050、3060、4050 | RX 5700、6600、6750 XT、7600、7700 XT，Radeon 780M | 48 / 12 | 4 |
| 高画质 | RTX 3070–3090、4060–4090、5050–5090 | RX 6800、6950 XT、7800 XT、7900 XTX、9060、9070 XT | 60 / 20 | 6 |

自动模式下，WPF 渲染等级低于 Tier 2 或型号未匹配时使用节能档。双显卡选择与具体型号规则见 [GpuAdapter.cs](src/GpuAdapter.cs)。

## 本地编译与运行

在安装了 .NET Framework 4.x（含 WPF 和 64 位 C# 编译器）的 64 位 Windows 上，进入仓库根目录，用 PowerShell 执行以下命令。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
if ($LASTEXITCODE -eq 0) { Start-Process .\Moment.exe }
```

[构建脚本](build.ps1) 编译 `src/` 下的 C# 文件，默认输出到仓库根目录。可追加 `-OutputPath .\bin\Moment.exe` 指定位置。

推送到 main、提交拉取请求或手动运行 [工作流](.github/workflows/build.yml) 会生成 Windows 构建包。推送形如 `v1.0.0` 的标签还会创建 GitHub Release 并附上同一次构建的可执行文件。

## 部署静态官网

安装 Node.js LTS 和 npm，在仓库根目录运行以下命令。先用本地地址预览，按 Ctrl+C 停止预览后再登录并部署。

```sh
npx wrangler@4 dev
npx wrangler@4 login
npx wrangler@4 deploy
```

[wrangler.jsonc](wrangler.jsonc) 将 `public/` 作为静态资源目录，默认 Worker 名称为 `ones-workflow`。在自己的账户部署时可修改 `name`。官网只发布 [首页](public/index.html) 和静态资源，桌面程序由 GitHub 分发。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。