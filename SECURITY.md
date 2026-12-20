# 安全策略 (Security Policy)

## 支持的版本

| 版本 | 安全更新支持 |
| --- | --- |
| `v0.0.2` (Electron 跨平台版) | 支持 |
| `< v0.0.2` | 不再维护 |

## 安全设计原则

- **本地回环隔离**：本地 Node.js 核心服务与 Python 高级引擎仅监听 `127.0.0.1` 随机端口，并通过每次启动生成的随机 256-bit Token 进行鉴权。
- **渲染进程沙箱**：Electron 主窗口与开屏窗口均启用 `contextIsolation: true`、`nodeIntegration: false`、`sandbox: true`，并严格校验 IPC 来源。
- **本机密钥加密**：AI API Key 与云盘 OAuth / WebDAV 凭据通过各平台原生安全存储（Windows DPAPI / macOS Keychain / Linux Secret Service）加密保存，绝不以明文写入 `settings.json` 或前端存储。当 Linux 环境中缺少可用的 Secret Service 时，应用将**拒绝持久化保存凭据**，不会降级为明文存储。
- **隐私与网络边界**：更多关于本地存储与网络请求边界的说明，请参阅 [隐私与数据说明](docs/privacy.md)。

## 报告安全漏洞

如发现任何安全隐患或漏洞，请勿直接公开提交 Issue，请优先通过本仓库的 **GitHub Private Vulnerability Reporting** 私下提交报告，以便维护者及时核查并发布修复版本。
