# 安装与运行指南

本文档说明如何安装、校验与从源码运行 **映集 · Moment（v0.0.2）**。

---

## 1. 下载发行包（推荐）

前往 [GitHub Releases](https://github.com/fobik6/Moment/releases) 下载对应平台的构建产物：

| 平台 | 发行包格式 | 说明 |
| --- | --- | --- |
| Windows | `Moment-v0.0.2-Windows-<arch>-Setup.exe` / `Moment-v0.0.2-Windows-<arch>-Portable.exe` | NSIS 安装版或便携版，内置独立 Python Worker，无需本机预装 Python |
| macOS | `Moment-v0.0.2-macOS-<arch>.dmg` | 磁盘镜像包，拖入「应用程序」目录后运行 |
| Linux | `Moment-v0.0.2-Linux-<arch>.AppImage` | 赋予可执行权限后直接运行（`chmod +x Moment-*.AppImage`） |

> **构建与签名说明**：
> - `v0.0.2` 发行包由 GitHub Actions 在 Windows / macOS / Linux 环境中自动构建并附带 `SHA256SUMS.txt` 校验文件；自动化测试套件当前在 `windows-latest` 运行，尚未完成三端全量实机手工回归测试。
> - 当前版本**未进行商业代码签名或 Apple 公证（Notarization）**。首次运行时，Windows SmartScreen 或 macOS Gatekeeper 可能会弹出未知发布者提示；建议先核对 `SHA256SUMS.txt` 校验和后再决定是否放行。具体操作见 [常见问题排查](troubleshooting.md)。

### 校验安装包完整性

下载 `SHA256SUMS.txt` 与对应安装包后，可在终端核对哈希值：

```powershell
# Windows (PowerShell)
Get-FileHash .\Moment-v0.0.2-Windows-x64-Setup.exe -Algorithm SHA256
```

```bash
# macOS / Linux
sha256sum -c SHA256SUMS.txt --ignore-missing
# macOS 若无 sha256sum，可使用：
shasum -a 256 Moment-v0.0.2-macOS-*.dmg
```

---

## 2. Linux 环境前置要求（凭证安全存储）

如果你需要在 Linux 上持久化保存 **外部 AI API Key** 或 **云空间 OAuth / WebDAV 凭据**，系统需要运行兼容 **Freedesktop Secret Service** 的密钥环服务（如 GNOME Keyring 或 KWallet）。

- 若当前桌面环境缺少可用的 Secret Service，映集将**拒绝持久化保存敏感凭据**，不会降级为明文写入磁盘。
- 不使用外部 AI API 或云空间凭证持久化时，本地媒体库核心功能仍可正常使用。

---

## 3. 从源码运行（开发者）

### 环境要求

- **Node.js 24+**（核心后端依赖内置 `node:sqlite`）
- **Python 3.12**（可选，仅在需要本地 AI 推理、FSRCNN 2× 超分、多轨剪辑或云空间服务时安装）

### 启动步骤

1. 克隆仓库并安装桌面端依赖：
   ```bash
   git clone https://github.com/fobik6/Moment.git
   cd Moment
   npm ci --prefix apps/desktop
   ```
2. 启动应用（仅使用 Node.js 核心后端即可运行画廊、音乐、回收站、设置等基础功能）：
   ```bash
   npm --prefix apps/desktop start
   ```
3. （可选）启用 Python 高级引擎：
   ```bash
   python -m pip install -r services/python-worker/requirements.txt
   ```
4. （可选）若修改了 `apps/frontend/ts/` 下的 TypeScript 源码，需先编译前端：
   ```bash
   npm ci --prefix apps/frontend
   npm --prefix apps/frontend run build
   ```

---

## 4. 本地构建发行包

从仓库根目录开始，在已激活的 Python 3.12 虚拟环境中执行（各平台需在对应操作系统上构建）：

```bash
python -m pip install -r services/python-worker/requirements.txt
npm ci --prefix apps/frontend
npm --prefix apps/frontend run build
npm ci --prefix apps/desktop
npm --prefix apps/desktop run dist
```

- `npm --prefix apps/desktop run dist` 会先通过 `predist` 钩子执行 `scripts/build_worker.py` 打包 `MomentWorker`，再调用 `electron-builder` 生成安装包。
- 如仅需在 Windows 上生成未打包目录版（`win-unpacked`），可将最后一行替换为 `npm --prefix apps/desktop run pack`。

---

## 5. 默认数据与媒体库目录

| 平台 | 应用数据目录（含 `library-path.txt`、云空间加密凭据） | 默认媒体库目录（可在应用内修改） |
| --- | --- | --- |
| Windows | `%LOCALAPPDATA%\Moment` | `%USERPROFILE%\Documents\Moment` |
| macOS | `~/Library/Application Support/Moment` | `~/Library/Application Support/Moment/Library` |
| Linux | `${XDG_DATA_HOME:-~/.local/share}/moment` | `${XDG_DATA_HOME:-~/.local/share}/moment/Library` |

> 迁移或备份时，请保留你在设置中指定的媒体库目录（内含 `moment.sqlite` 数据库与 XML 兼容备份）。
