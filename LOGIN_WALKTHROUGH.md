# 莓莓账号登录：SQLite 会话持久化

- 固定授权交换接口为 GET `https://music-app.chrelyonly.cn/api/music-app/oauth2/getStrawberryUserInfo?oauthKey=Uri.EscapeDataString(key)`；oauthKey 仅作一次性交换，不会保存。
- 仅在 profile、accessToken 和未来 exp 齐备时持久化；exp 按接口 Unix 毫秒字段比较。没有访问令牌或有效期时仅本次运行登录。不解析 JWT，也不臆测 refresh endpoint。
- 登录会话（profile、expiry、accessToken、refreshToken）作为单个 JSON 值以明文保存到现有 SQLite `app_state` 表，键为 `strawberry_auth_session_v2`，由一次 UPSERT 原子提交。**这不是加密存储；本机可读取数据库的用户/程序也可读取令牌。**
- 启动异步恢复；旧版 SQLite 登录缓存会清空，但不触碰 v2 会话键。退出、过期或损坏/无效缓存时清空 v2 值；有效会话随关闭应用保留。数据库操作在后台线程执行。不会创建单独的凭据文件。
- 恢复只表示本地缓存可用。没有 `/me` 验证或已确认的 refresh API，故不声称启动时服务端实时确认；服务端将在后续请求验证凭据，过期后需重新登录。

## 验证记录

离线 harness 在 repo 外 `.artifacts/.../scratch/auth-flow-test`，使用合成凭据、临时 SQLite 和注入 HTTP handler，不启动真实浏览器/API、MainWindow 或真实用户数据库。运行下面的测试后将实际计数及异常记录于此；未运行之前不宣称通过。

- `dotnet run --project <scratch>/AuthFlowTest.csproj`：31 passed, 0 failed。包含临时 SQLite 明文 roundtrip、假 callback login 后 VM 重启恢复、logout 新 VM 不恢复、过期/未知 expiry/缺 token/损坏/超大/空 JSON 清理、取消写入回滚、logout 清理失败可重试、restore/logout race，以及 STA WPF 有效会话运行超过一秒仍存活并在真正到期后清理。
- `dotnet build .\\chrelyonly-music-app-pc-net.csproj --no-restore`：成功，0 warning、0 error。
- `git diff --check`：成功；Git 提示 `.idea/workspace.xml` 的 LF 将被转换为 CRLF（非 diff-check 错误）。

尚未真实 OAuth 联调或服务端启动验证。
