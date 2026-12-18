# 参与贡献指南

感谢你对 **映集 · Moment** 的关注！欢迎通过提交 Issue 或 Pull Request 来帮助改进项目。

## 环境要求

- **操作系统**：64 位 Windows 10 / 11
- **桌面端编译**：.NET Framework 4.x（系统自带 `csc.exe` 与 WPF 程序集）
- **Python 后端开发（可选）**：Python 3.10+ 及 `backend/requirements.txt` 中的依赖

## 本地开发流程

1. Fork 本仓库并克隆到本地：
   ```powershell
   git clone https://github.com/fobik6/ones_workflow.git
   cd ones_workflow
   ```
2. 编译桌面客户端：
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1
   ```
3. 运行自动化测试（请使用临时目录，避免影响个人媒体库）：
   ```powershell
   $root = Join-Path $env:TEMP ("Moment-" + [guid]::NewGuid())
   foreach ($test in '--self-test','--folder-test','--photo-test','--tags-test','--project-test','--trash-test') {
       $out = New-Item -ItemType Directory -Path (Join-Path $root $test.TrimStart('-'))
       $p = Start-Process .\Moment.exe -ArgumentList "$test `"$($out.FullName)`"" -Wait -PassThru
       if ($p.ExitCode -ne 0) { throw "$test 失败：$out" }
   }
   ```
4. 如修改了 `backend/` 下的 Python 代码，可运行后端单元测试：
   ```powershell
   python .\backend\test_media.py
   ```

## 提交规范与注意事项

- **严禁提交隐私与本地数据**：请勿将 `Library/`、`PhotoWorker/`、`library-path.txt`、API 密钥、个人照片或编译产物提交到仓库。
- **保持变更聚焦**：单个 PR 尽量只解决一个问题或实现一项完整功能，并在说明中附上测试结果或界面截图。
- **兼容性优先**：涉及媒体库结构调整时，请确保兼容旧版数据并保留可恢复路径。
