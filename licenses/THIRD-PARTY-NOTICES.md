# 第三方开源组件与模型许可声明 (Third-Party Notices)

**映集 · Moment** 本体代码采用 [MIT License](../LICENSE) 开源。在源码构建与桌面发行包中，本项目使用或分发了以下第三方开源软件、运行时及预训练模型。各组件仍受其各自原始许可证约束。

> **声明说明**：本文件列出本项目直接声明的主要依赖与内置模型，不构成法律意见，亦不替代各组件原始许可证文本。传递依赖（如 npm/pip 子依赖、预编译 wheel 内嵌的原生库以及 Electron 内置的 Chromium/Node.js 组件）均适用其各自包内附带的原始许可证。

---

## 1. 内置预训练模型

| 资产 | 来源 | 许可证 | 原始许可与说明文件 |
| --- | --- | --- | --- |
| `FSRCNN_x2.pb`（2× 图像超分辨率模型，未修改） | [Saafke/FSRCNN_Tensorflow](https://github.com/Saafke/FSRCNN_Tensorflow) | Apache-2.0 | [services/python-worker/FSRCNN-LICENSE.txt](../services/python-worker/FSRCNN-LICENSE.txt)<br>[services/python-worker/FSRCNN-source.txt](../services/python-worker/FSRCNN-source.txt) |

- 上述原始模型许可与来源声明保留在 `services/python-worker/` 目录中。
- 在桌面发行包构建阶段，打包流程会将相关许可声明自动收集至应用资源目录 `resources/licenses/` 中随安装包一并分发。

---

## 2. 桌面外壳与前端依赖

### 2.1 运行时依赖（`apps/desktop/package.json`）

| 组件 | 版本 | 许可证 | 用途说明 |
| --- | --- | --- | --- |
| [Electron](https://www.electronjs.org/) | `44.4.5` | MIT（并包含 Chromium、Node.js、V8 等组件，分别适用 BSD / MIT / Apache-2.0 等许可） | 跨平台桌面窗口外壳、渲染引擎与内置 Node.js 运行时 |

- Electron 发行包根目录随附 `LICENSE.electron.txt` 与 `LICENSES.chromium.html`，包含 Chromium 及相关第三方库的完整许可清单。
- `apps/desktop/backend/server.cjs` 仅使用 Node.js 内置模块（如 `node:http`、`node:sqlite`、`node:crypto`、`node:fs`），无额外第三方 npm 运行时依赖。
- `apps/frontend/` 编译产物为原生 ES Modules，运行时不依赖第三方前端框架或打包运行时。

### 2.2 构建期工具依赖（不作为应用运行时代码分发）

| 组件 | 声明版本 | 许可证 | 所在位置 |
| --- | --- | --- | --- |
| [electron-builder](https://www.electron.build/) | `^26.0.0` | MIT | `apps/desktop/package.json` |
| [TypeScript](https://www.typescriptlang.org/) | `^7.1.2` | Apache-2.0 | `apps/frontend/package.json` |

---

## 3. Python 高级引擎依赖（`services/python-worker/requirements.txt`）

在发行包中，Python 高级引擎由 `scripts/build_worker.py` 打包为独立的 `MomentWorker` 目录随应用分发；在源码开发模式下，用户按需通过 `pip install -r services/python-worker/requirements.txt` 安装。

### 3.1 运行时与核心库

| 组件 | 版本 | 许可证 | 用途说明 |
| --- | --- | --- | --- |
| [Python](https://www.python.org/) | `3.12` | PSF-2.0 | Python Worker 运行时 |
| [Pillow](https://python-pillow.org/) | `12.3.0` | MIT-CMU | 图像处理、EXIF 解析与缩略图生成 |
| [NumPy](https://numpy.org/) | `2.4.6` | BSD-3-Clause | 图像与音频数组计算 |
| [opencv-contrib-python-headless](https://github.com/opencv/opencv-python) | `4.13.0.92` | Apache-2.0（OpenCV 主体为 Apache-2.0，contrib 及预编译 wheel 内含若干第三方库，具体以包内 `LICENSE.txt` / `LICENSE-3RD-PARTY.txt` 为准） | 本地图像分析、人脸检测与 FSRCNN 2× 超分辨率推理 |
| [requests](https://requests.readthedocs.io/) | `2.34.2` | Apache-2.0 | WebDAV、OAuth/PKCE 及外部 OpenAI 兼容 API 的 HTTP 客户端（其传递依赖包括 `urllib3`、`certifi`、`charset-normalizer`、`idna` 等） |
| [defusedxml](https://github.com/tiran/defusedxml) | `0.7.1` | PSF-2.0 | 安全的 XML / WebDAV 响应解析 |

### 3.2 打包工具

| 组件 | 版本 | 许可证 | 用途说明 |
| --- | --- | --- | --- |
| [PyInstaller](https://pyinstaller.org/) | `6.22.3` | GPL-2.0-or-later with Bootloader Exception | 将 `services/python-worker` 打包为独立可执行目录 `MomentWorker`；根据其 Bootloader Exception，使用 PyInstaller 打包不要求被打包的应用程序采用 GPL 许可 |

---

## 4. 获取完整许可证文本

1. **源码仓库**：
   - 项目本体许可证：[LICENSE](../LICENSE)
   - FSRCNN 模型许可证：[services/python-worker/FSRCNN-LICENSE.txt](../services/python-worker/FSRCNN-LICENSE.txt)
2. **已安装的发行包**：
   - 应用资源目录中的 `resources/licenses/`（打包阶段自动收集的第三方与模型许可文件）
   - Electron 根目录中的 `LICENSE.electron.txt` 与 `LICENSES.chromium.html`
3. **本地开发环境**：
   - 可通过 `npm ls` / `node_modules/<pkg>/LICENSE*` 与 `pip show <pkg>` / Python `site-packages/*.dist-info/` 查看全部直接与传递依赖的完整许可文本。
