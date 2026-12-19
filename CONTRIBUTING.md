# 参与贡献指南

感谢你对 **映集 · Moment** 的关注！欢迎通过提交 Issue 或 Pull Request 来帮助改进项目。

## 环境要求

- **操作系统**：64 位 Windows 10 / 11（已安装 WebView2 Runtime）
- **Python 后端**：Python 3.10+ 及 `backend/requirements.txt` 中的依赖
- **前端 TypeScript**：Node.js 18+（用于编译 `web/ts/` 下的 TypeScript 源码）

## 本地开发流程

1. Fork 本仓库并克隆到本地：
   ```powershell
   git clone https://github.com/fobik6/Moment.git
   cd Moment
   ```
2. 安装 Python 后端依赖：
   ```powershell
   pip install -r backend/requirements.txt
   ```
3. 编译桌面宿主（生成 `MomentNext.exe`）：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
4. 如修改了 `web/ts/` 下的 TypeScript 代码，请先编译生成 `web/js/modules/` 产物：
   ```powershell
   cd web
   npm install
   npx tsc -p tsconfig.json
   ```
5. 运行后端自动化测试（测试均在临时目录中进行，不会影响个人媒体库）：
   ```powershell
   python .\backend\test_library.py
   python .\backend\test_studio.py
   python .\backend\test_perf.py
   python .\backend\test_web_api.py
   python .\backend\test_cloud.py
   python .\backend\test_media.py
   ```

## 提交规范与注意事项

- **严禁提交隐私与本地数据**：请勿将 `Library/`、`PhotoWorker/`、`MomentNext.exe`、`library-path.txt`、API 密钥、网盘凭证、个人照片或编译产物提交到仓库。
- **保持变更聚焦**：单个 PR 尽量只解决一个问题或实现一项完整功能，并在说明中附上测试结果。
- **兼容性优先**：涉及媒体库结构调整时，请确保兼容旧版 SQLite/XML 数据并保留可恢复路径。
