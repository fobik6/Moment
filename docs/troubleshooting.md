# 常见问题排查 (Troubleshooting)

本文档汇总 **映集 · Moment（v0.0.2）** 在安装、启动与使用过程中的常见问题及处理方法。

---

## 1. 安装与首次启动

### Windows 提示「Windows 已保护你的电脑」（SmartScreen）
- **原因**：`v0.0.2` 发行包尚未购买商业代码签名证书。
- **处理**：
  1. 先使用 Releases 页面提供的 `SHA256SUMS.txt` 核对安装包哈希值，确认文件未被篡改。
  2. 在 SmartScreen 弹窗中点击「更多信息」→「仍要运行」。

### macOS 提示「已损坏，无法打开」或「无法验证开发者」
- **原因**：`v0.0.2` 的 `.dmg` 尚未进行 Apple Developer 签名与公证（Notarization）。
- **处理**：
  1. 先核对 `SHA256SUMS.txt` 校验和。
  2. 可在「系统设置 → 隐私与安全性」中点击「仍要打开」；若系统因隔离属性（quarantine）拦截，可在确认文件来源可信后于终端执行：
     ```bash
     xattr -dr com.apple.quarantine /Applications/Moment.app
     ```

### Linux `.AppImage` 无法启动
- 确认已赋予可执行权限：
  ```bash
  chmod +x Moment-v0.0.2-Linux-*.AppImage
  ```
- 若系统缺少 FUSE（如部分新版 Ubuntu 未预装 `libfuse2`），可尝试解压运行参数：
  ```bash
  ./Moment-v0.0.2-Linux-*.AppImage --appimage-extract-and-run
  ```

---

## 2. 凭证与安全存储

### Linux 提示无法保存 API Key 或云空间凭据
- **原因**：映集在 Linux 上依赖 **Freedesktop Secret Service**（如 GNOME Keyring、KWallet）加密持久化凭据。若当前系统未运行 Secret Service，应用会**主动拒绝持久化保存**，而不会降级为明文写入磁盘。
- **处理**：
  - 安装并启动桌面环境的密钥环服务（例如 `gnome-keyring` 或 `kwallet`），确保当前登录会话已解锁密钥环后重试。
  - 若处于无桌面密钥环的极简环境，仍可正常使用本地媒体库等无需凭据持久化的功能。

---

## 3. 源码开发与 Python 高级引擎

### 源码运行提示 `node:sqlite` 不存在或报错
- **原因**：核心后端 `apps/desktop/backend/server.cjs` 使用了 Node.js 内置 `node:sqlite` 模块。
- **处理**：请升级至 **Node.js 24+**，并确认终端 `node -v` 输出版本符合要求。

### 源码模式下 AI 推理、2× 超分、多轨剪辑或云空间不可用
- **原因**：源码模式默认仅启动零依赖 Node.js 核心后端；高级能力需要 Python 3.12 及对应依赖。
- **处理**：在仓库根目录执行：
  ```bash
  python -m pip install -r services/python-worker/requirements.txt
  ```
  安装完成后重启应用即可。发行包已内置独立 `MomentWorker`，无需手动安装 Python。

### 修改了前端 `apps/frontend/ts/` 但界面未生效
- **原因**：应用运行时加载的是编译输出目录 `apps/frontend/js/`。
- **处理**：在仓库根目录执行前端编译后重启应用：
  ```bash
  npm ci --prefix apps/frontend
  npm --prefix apps/frontend run build
  ```

---

## 4. 媒体库与云空间

### 找不到或想迁移个人媒体库
- 媒体库路径记录在应用数据目录的 `library-path.txt` 中（各平台路径见 [安装与运行指南](installation.md#5-默认数据与媒体库目录)）。
- 迁移时请完整复制媒体库目录（包含 `moment.sqlite` 数据库、媒体文件与 XML 兼容备份），再在应用设置中重新指定该目录。

### 云空间 WebDAV 或 OAuth 连接失败
- 请确认服务商地址为 **HTTPS**，且 URL 中未包含密码、查询参数或空格。
- 坚果云等 WebDAV 服务需在服务商网页安全设置中生成**应用专用密码**，而非直接填写网页登录密码或 Cookie。
- 更多云空间配置与限制说明，请参阅 [services/python-worker/CLOUD.md](../services/python-worker/CLOUD.md)。

---

## 5. 反馈问题

若以上方法未能解决你的问题，欢迎前往 [GitHub Issues](https://github.com/fobik6/Moment/issues) 提交 Bug 报告，并附上操作系统版本、应用版本及复现步骤（提交前请移除任何个人路径、API Key 或网盘凭据）。
