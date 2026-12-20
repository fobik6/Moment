# 参与贡献指南

感谢你对 **映集 · Moment（v0.0.2）** 的关注！欢迎通过提交 Issue 或 Pull Request 来帮助改进项目。参与本项目前，请阅读并遵守 [行为准则](CODE_OF_CONDUCT.md)，并可参考 [系统架构说明](docs/architecture.md) 与 [安装与运行指南](docs/installation.md) 了解项目结构。

## 环境要求

- **操作系统**：Windows 10/11、macOS 12+ 或 Linux（Ubuntu 22.04+）
- **桌面外壳与核心后端**：Node.js 24+（内置 `node:sqlite`）
- **可选 Python 高级引擎**：Python 3.12 及 `services/python-worker/requirements.txt` 中的依赖

## 本地开发流程

1. Fork 本仓库并克隆到本地：
   ```bash
   git clone https://github.com/fobik6/Moment.git
   cd Moment
   ```
2. 安装 Electron 依赖并启动应用：
   ```bash
   cd apps/desktop
   npm ci
   npm start
   ```
3. （可选）安装 Python 高级引擎依赖：
   ```bash
   pip install -r services/python-worker/requirements.txt
   ```
4. 如修改了 `apps/frontend/ts/` 下的 TypeScript 代码，请先编译生成 `apps/frontend/js/modules/` 产物：
   ```bash
   cd apps/frontend
   npm ci
   npx tsc -p tsconfig.json
   ```
5. 运行自动化测试（测试均在临时目录中进行，不会影响个人媒体库）：
   ```bash
   node apps/desktop/backend/test_server.cjs
   python -m unittest discover -s services/python-worker/tests -t services/python-worker -p "test_*.py" -v
   ```

## 提交规范与注意事项

- **严禁提交隐私与本地数据**：请勿将 `Library/`、`apps/desktop/dist/`、`apps/desktop/node_modules/`、`library-path.txt`、API 密钥、网盘凭证或个人媒体文件提交到仓库。
- **第三方依赖与模型合规**：如引入新的第三方依赖或预训练模型，请保留其原始许可文件（模型许可保留在 `services/python-worker/`，打包时会自动收集至 `resources/licenses/`），并同步更新 [licenses/THIRD-PARTY-NOTICES.md](licenses/THIRD-PARTY-NOTICES.md)。
- **保持变更聚焦**：单个 PR 尽量只解决一个问题或实现一项完整功能，并在说明中附上测试结果。
- **兼容性优先**：涉及媒体库结构调整时，请确保兼容旧版 SQLite/XML 数据并保留可恢复路径。

### 构建发行包

从仓库根目录开始，在已激活的 Python 3.12 虚拟环境中执行以下命令。每个平台须在对应系统构建。Windows 目录版可将最后一行换成 `npm --prefix apps/desktop run pack`。

```sh
python -m pip install -r services/python-worker/requirements.txt
npm ci --prefix apps/frontend
npm --prefix apps/frontend run build
npm ci --prefix apps/desktop
npm --prefix apps/desktop run dist
```
