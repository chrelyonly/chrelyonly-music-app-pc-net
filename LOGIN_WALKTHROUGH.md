# 莓莓账号登录（仅本次会话）

- “我的” → “登录莓莓账号”：在默认浏览器打开固定授权页面，保留 `type=straberry-music`；使用 `127.0.0.1` 随机端口和随机路径接收 GET 回调。
- 校验精确路径、Host、端口、GET、无请求体；拒绝缺失/重复/超长 oauthKey 和超长查询；最多处理 5 次无效请求。端口绑定冲突最多重选 5 次。回调响应禁止缓存并使用 no-referrer。
- 固定 GET `https://music-app.chrelyonly.cn/api/music-app/oauth2/getStrawberryUserInfo?oauthKey=...`，`oauthKey` 使用 URL query 编码，不发送请求体。生产客户端不自动跟随重定向。默认总期限 3 分钟、API 期限 20 秒（包含响应体读取），响应体上限 64 KiB。HTTP 非成功时只从 JSON 中提取限长的 `msg` / `message` / `error` 字段，并过滤控制字符及授权码；非 JSON 响应仅展示 HTTP 状态码。
- 只接受成功 R wrapper 中对象类型的 `data` 及必要用户身份字段。没有 JWT 验证/会话凭据契约，`data` 为 JWT 字符串时明确提示格式不支持，不解码为可信身份。
- 不保存或复用授权码，不持久化/恢复用户资料；初始化仅清空旧版两个账号 app_state 值，保留数据库 schema 和其他数据。初始化失败禁止登录。退出登录仅清除内存资料。
- 页面支持取消/重试、忙碌旋转动画、成功淡入、错误提示、小窗口滚动；头像限制为无用户信息的非 loopback DNS HTTPS URL，失败时保留默认“莓”背景。

## 已执行离线验证

临时 harness 在 repo 外的 artifact `scratch/auth-flow-test/`，引用实际应用项目。所有 browser launch 均注入替身，交换 HTTP 使用假 HttpMessageHandler；实际本机回调 HTTP 禁用代理。没有访问真实 OAuth API、没有启动真实浏览器、没有读写真实用户数据库。

`dotnet run --project .\AuthFlowTest.csproj` 最终结果：`RESULT: 19 passed, 0 failed`。
覆盖真实回调→交换成功/错误、精确 POST/URL/JSON、无效查询、方法/路径/Host、用户取消、等待/API 响应体超时、取消后重试及旧 listener 可重新绑定、服务释放、VM 重入/初始化竞态/清理失败/退出，以及 STA WPF 小窗口滚动、busy 动画停止/卸载、错误视觉和成功淡入。

未进行真实线上 OAuth 联调、真实账号登录、完整主窗口人工视觉验收或端口争抢压力测试。HTTPS DNS 头像并非域名 allowlist；远程头像加载仍受服务器可用性与用户网络环境影响。
