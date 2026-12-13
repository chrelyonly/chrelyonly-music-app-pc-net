using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public sealed class AuthFlowException(string message) : InvalidOperationException(message);

public sealed class StrawberryAuthService : IDisposable
{
    private static readonly Uri TokenExchangeEndpoint = new("https://music-app.chrelyonly.cn/api/music-app/oauth2/getStrawberryUserInfo");
    private const int MaxOAuthKeyLength = 4096;
    private const int MaxQueryLength = 8192;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsClient;
    private readonly Action<Uri> _launchBrowser;
    private readonly TimeSpan _loginDeadline;
    private readonly TimeSpan _apiDeadline;
    private readonly object _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private bool _disposed;

    public StrawberryAuthService(HttpClient? httpClient = null, Action<Uri>? launchBrowser = null,
        TimeSpan? loginDeadline = null, TimeSpan? apiDeadline = null)
    {
        _loginDeadline = ValidateDeadline(loginDeadline ?? TimeSpan.FromMinutes(3), nameof(loginDeadline));
        _apiDeadline = ValidateDeadline(apiDeadline ?? TimeSpan.FromSeconds(20), nameof(apiDeadline));
        // Never forward the exchange ticket to an unconfirmed redirect target.
        _httpClient = httpClient ?? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        _ownsClient = httpClient is null;
        _launchBrowser = launchBrowser ?? LaunchBrowser;
    }

    public async Task<UserProfile> LoginAsync(Action<string>? status, CancellationToken cancellationToken)
    {
        CancellationTokenSource linked;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);
        }
        using var deadline = linked;
        deadline.CancelAfter(_loginDeadline);
        var token = deadline.Token;
        using var listener = new HttpListener { IgnoreWriteExceptions = true };
        var callbackPath = "/callback/" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant() + "/";
        var callbackUri = await StartListenerAsync(listener, callbackPath, token);
        try
        {
            var loginUri = BuildLoginUri(callbackUri);
            status?.Invoke("正在打开浏览器，请完成莓莓账号授权…");
            try { _launchBrowser(loginUri); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            { throw new AuthFlowException("无法打开默认浏览器，请检查 Windows 浏览器设置后重试。"); }
            status?.Invoke("等待浏览器授权回调…");
            var oauthKey = await WaitForOAuthKeyAsync(listener, callbackUri, token);
            token.ThrowIfCancellationRequested();
            status?.Invoke("正在安全验证账号…");
            return await ExchangeOAuthKeyAsync(oauthKey, token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || _disposed)
        { throw; }
        catch (OperationCanceledException)
        { throw new TimeoutException("登录超时，请检查网络后重试。授权等待时间已结束。"); }
        finally
        {
            if (listener.IsListening) listener.Stop();
        }
    }

    public static Uri BuildLoginUri(Uri callbackUri) => new(
        "https://oauth2.chrelyonly.cn/strawberry?type=straberry-music&redirectUri=" +
        Uri.EscapeDataString(callbackUri.AbsoluteUri) + "&origin=" + Uri.EscapeDataString("https://music-app.chrelyonly.cn"));

    public static UserProfile ParseProfileResponse(string json, string? secretToRedact = null)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw InvalidFormat();
        // The endpoint's confirmed contract is a user-profile object in data. Do not infer a JWT schema.
        if (!root.TryGetProperty("code", out _) && !root.TryGetProperty("success", out _)) throw InvalidFormat();
        if (root.TryGetProperty("success", out var success) && success.ValueKind != JsonValueKind.True)
            throw InvalidResponse(json, secretToRedact);
        if (root.TryGetProperty("code", out var codeElement))
        {
            var code = Scalar(codeElement);
            if (code is not ("0" or "200")) throw InvalidResponse(json, secretToRedact);
        }
        if (!root.TryGetProperty("data", out var data)) throw InvalidFormat();
        if (data.ValueKind == JsonValueKind.String)
            throw new AuthFlowException("账号验证成功，但用户资料格式无法识别，请联系支持。");
        if (data.ValueKind != JsonValueKind.Object) throw InvalidFormat();
        return ParseProfileObject(data);
    }

    public static string? ExtractOAuthKey(Uri requestUrl, string expectedPath)
    {
        if (requestUrl.AbsolutePath != expectedPath || requestUrl.Query.Length > MaxQueryLength) return null;
        var found = new List<string>();
        foreach (var pair in requestUrl.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = pair.IndexOf('=');
            var name = WebUtility.UrlDecode(i < 0 ? pair : pair[..i]);
            if (name != "oauthKey") continue;
            found.Add(WebUtility.UrlDecode(i < 0 ? string.Empty : pair[(i + 1)..]));
            if (found.Count > 1) return null;
        }
        var key = found.SingleOrDefault();
        return string.IsNullOrWhiteSpace(key) || key.Length > MaxOAuthKeyLength ? null : key;
    }

    private static Task<Uri> StartListenerAsync(HttpListener listener, string path, CancellationToken token)
    {
        // A port can be claimed between selecting an ephemeral port and HttpListener binding it.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var port = ReserveLoopbackPort();
            var callback = new UriBuilder("http", "127.0.0.1", port, path).Uri;
            listener.Prefixes.Clear();
            listener.Prefixes.Add(callback.AbsoluteUri);
            try { listener.Start(); return Task.FromResult(callback); }
            catch (HttpListenerException) { }
        }
        throw new AuthFlowException("无法启动本机授权回调端口。请关闭占用本机端口的软件后重试。");
    }

    private static async Task<string> WaitForOAuthKeyAsync(HttpListener listener, Uri callbackUri, CancellationToken token)
    {
        using var stopOnCancel = token.Register(() => { try { listener.Stop(); } catch (ObjectDisposedException) { } });
        for (var requestCount = 0; requestCount < 5; requestCount++)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); }
            catch (Exception ex) when (token.IsCancellationRequested && ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            { throw new OperationCanceledException(token); }
            using (context.Response)
            {
                var request = context.Request;
                var host = request.Url?.Host;
                if (!string.Equals(request.HttpMethod, "GET", StringComparison.Ordinal) ||
                    request.Url is null || request.Url.AbsolutePath != callbackUri.AbsolutePath ||
                    !request.IsLocal || host != callbackUri.Host ||
                    !string.Equals(request.Headers["Host"], callbackUri.Authority, StringComparison.Ordinal) ||
                    request.Url.Port != callbackUri.Port || request.HasEntityBody)
                {
                    await WriteResponseAsync(context.Response, 400, "本机授权请求无效，请返回应用重试。");
                    continue;
                }
                var oauthKey = ExtractOAuthKey(request.Url, callbackUri.AbsolutePath);
                if (oauthKey is null)
                {
                    await WriteResponseAsync(context.Response, 400, "授权信息缺失或无效，请返回应用重试。");
                    continue;
                }
                await WriteResponseAsync(context.Response, 200, "授权已收到，请返回莓莓音乐应用。此窗口可以关闭。");
                return oauthKey;
            }
        }
        throw new AuthFlowException("收到过多无效的本机授权请求，请重新登录。");
    }

    private async Task<UserProfile> ExchangeOAuthKeyAsync(string oauthKey, CancellationToken loginToken)
    {
        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(loginToken);
        requestTimeout.CancelAfter(_apiDeadline);
        try
        {
            var requestUri = new UriBuilder(TokenExchangeEndpoint)
            {
                Query = "oauthKey=" + Uri.EscapeDataString(oauthKey)
            }.Uri;
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, requestTimeout.Token);
            await response.Content.LoadIntoBufferAsync(64 * 1024, requestTimeout.Token);
            var body = await response.Content.ReadAsStringAsync(requestTimeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                var detail = ExtractSafeErrorMessage(body, oauthKey);
                var suffix = string.IsNullOrWhiteSpace(detail) ? string.Empty : $"：{detail}";
                throw new AuthFlowException($"账号验证服务暂时不可用（HTTP {(int)response.StatusCode}）{suffix}");
            }
            try { return ParseProfileResponse(body, oauthKey); }
            catch (JsonException) { throw InvalidFormat(); }
        }
        catch (OperationCanceledException) when (loginToken.IsCancellationRequested) { throw; }
        catch (OperationCanceledException)
        { throw new TimeoutException("账号验证请求超时（包括响应内容读取），请检查网络后重试。"); }
    }

    private static int ReserveLoopbackPort()
    {
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        return ((IPEndPoint)tcp.LocalEndpoint).Port;
    }

    private static async Task WriteResponseAsync(HttpListenerResponse response, int statusCode, string message)
    {
        var html = "<!doctype html><html lang=\"zh-CN\"><meta charset=\"utf-8\"><meta name=\"referrer\" content=\"no-referrer\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>莓莓音乐</title><body style=\"font:16px sans-serif;background:#fff8f7;color:#343;padding:48px;text-align:center\"><h2>" + WebUtility.HtmlEncode(message) + "</h2></body></html>";
        var bytes = Encoding.UTF8.GetBytes(html);
        response.StatusCode = statusCode;
        response.ContentType = "text/html; charset=utf-8";
        response.ContentLength64 = bytes.Length;
        response.Headers[HttpResponseHeader.CacheControl] = "no-store, no-cache, must-revalidate";
        response.Headers[HttpResponseHeader.Pragma] = "no-cache";
        response.Headers[HttpResponseHeader.Expires] = "0";
        response.Headers["Referrer-Policy"] = "no-referrer";
        try { await response.OutputStream.WriteAsync(bytes); } catch (HttpListenerException) { }
    }

    private static UserProfile ParseProfileObject(JsonElement data)
    {
        var userId = GetString(data, "userId") ?? GetString(data, "id") ?? string.Empty;
        var nickname = NonBlank(data, "nickname") ?? NonBlank(data, "username") ?? string.Empty;
        var userAccount = NonBlank(data, "userAccount") ?? NonBlank(data, "username") ?? string.Empty;
        var profile = new UserProfile
        {
            Id = GetString(data, "id") ?? string.Empty,
            UserId = userId,
            Nickname = nickname,
            Sign = GetString(data, "sign") ?? string.Empty,
            StrawberryId = GetString(data, "strawberryId") ?? string.Empty,
            UserAccount = userAccount,
            Avatar = SafeAvatar(GetString(data, "avatar")),
            TokenExpiresAt = ParseUnixExpiry(data),
            AccessToken = GetString(data, "accessToken") ?? string.Empty,
            RefreshToken = GetString(data, "refreshToken") ?? string.Empty
        };
        if (string.IsNullOrWhiteSpace(profile.UserId) ||
            (string.IsNullOrWhiteSpace(profile.Nickname) && string.IsNullOrWhiteSpace(profile.UserAccount)))
            throw new AuthFlowException("账号验证响应缺少必要的用户资料，请更新应用或联系支持。");
        return profile;
    }

    private static DateTimeOffset? ParseUnixExpiry(JsonElement data)
    {
        if (!data.TryGetProperty("exp", out var exp)) return null;
        try
        {
            var value = exp.ValueKind == JsonValueKind.Number && exp.TryGetInt64(out var number)
                ? number
                : exp.ValueKind == JsonValueKind.String && long.TryParse(exp.GetString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                    ? parsed : 0;
            if (value <= 0) return null;
            // Confirmed endpoint contract: exp is Unix milliseconds, not a decoded JWT claim.
            return DateTimeOffset.FromUnixTimeMilliseconds(value);
        }
        catch (ArgumentOutOfRangeException) { return null; }
        catch (FormatException) { return null; }
    }

    private static AuthFlowException InvalidResponse(string json, string? oauthKey = null)
    {
        var detail = ExtractSafeErrorMessage(json, oauthKey ?? string.Empty);
        return new AuthFlowException(string.IsNullOrWhiteSpace(detail)
            ? "账号验证未通过，请重新登录。"
            : $"账号验证未通过：{detail}");
    }

    private static string? ExtractSafeErrorMessage(string body, string oauthKey)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var candidates = new List<string?>
            {
                GetString(root, "msg"), GetString(root, "message"), GetString(root, "error_description"),
                GetString(root, "error"), GetString(root, "errMsg")
            };
            if (root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            {
                candidates.Insert(0, GetString(data, "msg"));
                candidates.Insert(1, GetString(data, "message"));
                candidates.Insert(2, GetString(data, "error"));
            }

            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                var safe = candidate;
                if (!string.IsNullOrEmpty(oauthKey))
                {
                    safe = safe.Replace(oauthKey, "[已隐藏]", StringComparison.Ordinal)
                        .Replace(Uri.EscapeDataString(oauthKey), "[已隐藏]", StringComparison.OrdinalIgnoreCase);
                }
                safe = System.Text.RegularExpressions.Regex.Replace(safe,
                    @"(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{16,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}(?![A-Za-z0-9_-])", "[已隐藏]");
                safe = new string(safe.Where(c => !char.IsControl(c) || c == '\t').Take(240).ToArray()).Trim();
                if (!string.IsNullOrWhiteSpace(safe)) return safe;
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static string? NonBlank(JsonElement element, string property)
    {
        var value = GetString(element, property);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
    private static string? GetString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) ? Scalar(value) : null;
    private static string? Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(), JsonValueKind.Number => value.GetRawText(), _ => null
    };
    private static AuthFlowException InvalidFormat() =>
        new("账号服务响应格式无法识别；当前接口未提供可验证的用户资料格式，请联系支持。");
    private static TimeSpan ValidateDeadline(TimeSpan value, string name) =>
        value <= TimeSpan.Zero || value > TimeSpan.FromMinutes(10) ? throw new ArgumentOutOfRangeException(name) : value;
    private static void LaunchBrowser(Uri uri) => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    private static string SafeAvatar(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.IsLoopback || Uri.CheckHostName(uri.Host) != UriHostNameType.Dns)
            return string.Empty;
        if (uri.Scheme == Uri.UriSchemeHttps) return uri.AbsoluteUri;
        return uri.Scheme == Uri.UriSchemeHttp &&
               string.Equals(uri.Host, "thirdqq.qlogo.cn", StringComparison.OrdinalIgnoreCase)
            ? new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.AbsoluteUri
            : string.Empty;
    }
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _shutdown.Cancel();
            _shutdown.Dispose();
            if (_ownsClient) _httpClient.Dispose();
        }
    }
}
