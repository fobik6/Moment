# 映集云空间接入说明

## 个人用户

- 已有网盘客户端时，在其中启用同步并选取一个专用子目录，再在映集选择本地同步目录。映集只确认本地文件复制结果，云端状态由网盘客户端确认。
- 连接坚果云等 WebDAV 服务时，在服务商网页安全设置中创建应用专用密码。填写服务商提供的 HTTPS WebDAV 目录地址、账号和应用密码。高级 Bearer Token 仅适用于明确支持它的 WebDAV 端点。不要填写网站 Cookie 或在地址中附带密码。
- 先浏览目录，需要时再开启同步。映集运行期间每 5 分钟下载远程根目录新增文件，跳过已有同名文件，不联动删除。退出应用后同步停止。
- 远程跨盘仅复制。先下载到本机，再上传并读回校验，会产生额外流量。中转缓存上限 5 GiB。最多 3 个任务并发，运行与等待共 35 个。重启后在传输中心继续任务。下载续传依赖 ETag 和 Range，上传重传当前文件。清理缓存会丢弃未完成的下载片段。
- 本机凭证在 Windows 当前用户下经 DPAPI 加密，存入 %LOCALAPPDATA%/Moment/cloud。断开后清除本机凭证。服务端撤销请在网盘账号管理中操作。

## 发行方配置

当前浏览器流程要求服务支持公开客户端、PKCE S256、随机端口回环回调和接受 Bearer 的 WebDAV。百度、阿里等专有 API 需要单独驱动和应用注册，不能用网页登录地址代替。未配置时不开放浏览器授权。

在启动进程环境配置以下参数，其他兼容服务用对应驱动 ID 的大写形式替换 WEBDAV。

| 变量 | 用途 |
| --- | --- |
| MOMENT_WEBDAV_CLIENT_ID | 公开客户端 ID |
| MOMENT_WEBDAV_AUTHORIZE | HTTPS 授权端点 |
| MOMENT_WEBDAV_TOKEN | HTTPS 令牌端点 |
| MOMENT_WEBDAV_DAV | HTTPS WebDAV 目录 |
| MOMENT_WEBDAV_SCOPE | 授权范围 |

回调为 http://127.0.0.1:{随机端口}/callback，有效期 180 秒。参考 [RFC 8252](https://www.rfc-editor.org/rfc/rfc8252) 和 [RFC 4918](https://www.rfc-editor.org/rfc/rfc4918)。
