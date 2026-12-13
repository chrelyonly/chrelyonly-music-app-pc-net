using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;
using System.Windows.Threading;

namespace chrelyonly_music_app_pc_net.ViewModels;

public partial class UserViewModel : ObservableObject, IDisposable
{
    private readonly StrawberryAuthService _authService;
    private readonly IAuthSessionStore _store;
    private readonly Task<bool> _legacyCleanup;
    private readonly SemaphoreSlim _sessionGate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly CancellationTokenSource _restoreCts = new();
    private CancellationTokenSource? _loginCts;
    private bool _disposed;
    private int _pendingClear;
    private long _generation;
    private readonly DispatcherTimer _expiryTimer = new(DispatcherPriority.Normal);

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLoggedIn))] private UserProfile? profile;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool isRestoring;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PersistenceMessage))] private bool isPersisted;
    [ObservableProperty] private bool hasSavedSessionCleanupError;
    [ObservableProperty] private string statusMessage = "登录莓莓账号，享受个性化音乐体验。";
    [ObservableProperty] private bool hasError;
    public bool IsLoggedIn => Profile is not null;
    public Task Restoration { get; }
    public string PersistenceMessage => IsPersisted
        ? "登录状态已保存到本地数据库；在有效期内重启可自动恢复。退出登录会清空已保存凭据。"
        : "登录凭据以明文存入本地数据库；一次性授权码不会保存。";

    public UserViewModel(DatabaseService database, StrawberryAuthService authService)
        : this(authService, new SqliteAuthSessionStore(database), () => Task.Run(async () =>
        {
            await database.SaveAppStateAsync("strawberry_user_profile_v1", string.Empty).ConfigureAwait(false);
            await database.SaveAppStateAsync("strawberry_oauth_key_dpapi_v1", string.Empty).ConfigureAwait(false);
        })) { }

    // Injectable store keeps offline tests isolated from the user's app database and credentials.
    public UserViewModel(StrawberryAuthService authService, IAuthSessionStore store, Func<Task>? clearLegacyCredentials = null)
    {
        _authService = authService;
        _store = store;
        _expiryTimer.Interval = TimeSpan.FromSeconds(1);
        _expiryTimer.Tick += OnExpiryTimerTick;
        _legacyCleanup = ClearLegacyCredentialsAsync(clearLegacyCredentials ?? (() => Task.CompletedTask));
        Restoration = RestoreSessionAsync();
    }

    private bool IsCurrent(long generation) => !_disposed && generation == Interlocked.Read(ref _generation);
    private bool IsCurrent(long generation, CancellationToken token) => IsCurrent(generation) && !token.IsCancellationRequested;
    private void UpdateBusy() => IsBusy = IsRestoring || _loginCts is not null || _pendingClear > 0;
    private static bool HasProfile(UserProfile? profile) => profile is not null &&
        !string.IsNullOrWhiteSpace(profile.UserId) &&
        (!string.IsNullOrWhiteSpace(profile.Nickname) || !string.IsNullOrWhiteSpace(profile.UserAccount));
    private static bool IsExpired(UserProfile profile) => profile.TokenExpiresAt is { } expiry && expiry <= DateTimeOffset.UtcNow;

    private async Task RestoreSessionAsync()
    {
        IsRestoring = true;
        UpdateBusy();
        var generation = Interlocked.Read(ref _generation);
        var entered = false;
        try
        {
            if (!await _legacyCleanup.WaitAsync(_restoreCts.Token))
                throw new AuthFlowException("无法清理旧的登录缓存，暂时不能恢复或登录。请检查应用数据库权限并重启后重试。");
            await _sessionGate.WaitAsync(_restoreCts.Token);
            entered = true;
            var session = await _store.LoadAsync(_restoreCts.Token);
            if (!IsCurrent(generation, _restoreCts.Token) || session is null) return;
            var profile = session.Profile;
            if (!HasProfile(profile) || string.IsNullOrWhiteSpace(session.AccessToken) ||
                profile!.TokenExpiresAt is null || IsExpired(profile))
            {
                await _store.ClearAsync();
                if (!IsCurrent(generation)) return;
                HasError = true;
                StatusMessage = profile is not null && IsExpired(profile)
                    ? "保存的登录已过期，请重新登录。"
                    : "保存的登录缺少必要资料、访问凭据或有效期，已清理，请重新登录。";
                return;
            }
            if (!IsCurrent(generation, _restoreCts.Token) || IsExpired(profile)) return;
            profile.AccessToken = session.AccessToken;
            profile.RefreshToken = session.RefreshToken;
            Profile = profile;
            IsPersisted = true;
            HasError = false;
            HasSavedSessionCleanupError = false;
            StatusMessage = "已恢复登录状态。此为本地数据库缓存，服务器将在后续请求时验证凭据。";
        }
        catch (OperationCanceledException) when (_restoreCts.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (IsCurrent(generation))
            {
                var cleanupFailed = false;
                try { await _store.ClearAsync(); } catch { cleanupFailed = true; }
                if (IsCurrent(generation))
                {
                    HasSavedSessionCleanupError = cleanupFailed;
                    HasError = true;
                    StatusMessage = cleanupFailed
                        ? "无法读取或删除已保存登录；请重试清理，并检查应用数据库权限。"
                        : ex is AuthFlowException ? ex.Message : "无法读取保存的登录；请重新登录。已清理损坏的数据库缓存。";
                    LogService.Log($"Auth session restore failed: {ex.GetType().Name}");
                }
            }
        }
        finally
        {
            if (entered) _sessionGate.Release();
            if (!_disposed)
            {
                IsRestoring = false;
                UpdateBusy();
            }
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (_disposed || IsLoggedIn || _loginCts is not null || _pendingClear > 0 || HasSavedSessionCleanupError) return;
        var generation = Interlocked.Read(ref _generation);
        var cts = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        _loginCts = cts;
        UpdateBusy();
        try
        {
            await Restoration.WaitAsync(cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (!IsCurrent(generation) || IsLoggedIn) return;
            if (!await _legacyCleanup)
                throw new AuthFlowException("无法清理旧的登录缓存，暂时不能登录。请检查应用数据库权限并重启后重试。");
            HasError = false;
            var user = await _authService.LoginAsync(message =>
            {
                if (IsCurrent(generation, cts.Token)) StatusMessage = message;
            }, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (!IsCurrent(generation)) return;
            if (!HasProfile(user)) throw new AuthFlowException("账号验证响应缺少必要的用户资料，请重新登录。");
            if (IsExpired(user)) throw new AuthFlowException("登录凭据已过期，请重新通过浏览器登录。");

            await _sessionGate.WaitAsync(cts.Token);
            try
            {
                cts.Token.ThrowIfCancellationRequested();
                if (!IsCurrent(generation)) return;
                var canPersist = user.TokenExpiresAt is not null && !string.IsNullOrWhiteSpace(user.AccessToken);
                if (canPersist)
                {
                    try
                    {
                        await _store.SaveAsync(new AuthSession
                        {
                            Profile = user,
                            AccessToken = user.AccessToken,
                            RefreshToken = user.RefreshToken
                        }, cts.Token);
                        cts.Token.ThrowIfCancellationRequested();
                        if (!IsCurrent(generation)) throw new OperationCanceledException(cts.Token);
                        if (IsExpired(user)) throw new AuthFlowException("登录凭据已过期，请重新通过浏览器登录。");
                    }
                    catch
                    {
                        try { await _store.ClearAsync(); }
                        catch
                        {
                            if (!_disposed)
                            {
                                HasSavedSessionCleanupError = true;
                                throw new AuthFlowException("登录未完成，但无法删除可能已保存的凭据；请重试清理，成功后再关闭应用。");
                            }
                        }
                        throw;
                    }
                }
                else
                {
                    await _store.ClearAsync(cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    if (!IsCurrent(generation)) return;
                    if (IsExpired(user)) throw new AuthFlowException("登录凭据已过期，请重新通过浏览器登录。");
                }

                if (!IsCurrent(generation, cts.Token) || IsExpired(user))
                {
                    if (canPersist) await _store.ClearAsync();
                    return;
                }
                Profile = user;
                IsPersisted = canPersist;
                HasSavedSessionCleanupError = false;
                HasError = false;
                StatusMessage = canPersist
                    ? "登录成功！登录状态已保存到本地数据库，可在有效期内重启后恢复。"
                    : "登录成功；服务未提供可持久恢复的访问凭据或有效期，本次运行有效，关闭后需重新登录。";
            }
            finally { _sessionGate.Release(); }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested || !IsCurrent(generation))
        {
            if (IsCurrent(generation)) { StatusMessage = "登录已取消。可以重新尝试。"; HasError = false; }
        }
        catch (TimeoutException ex) { if (IsCurrent(generation)) { StatusMessage = ex.Message; HasError = true; } }
        catch (AuthFlowException ex) { if (IsCurrent(generation)) { StatusMessage = ex.Message; HasError = true; } }
        catch (Exception ex)
        {
            if (IsCurrent(generation))
            {
                StatusMessage = "登录或凭据保存失败，未完成登录；请检查网络和应用数据库权限后重试。";
                HasError = true;
                LogService.Log($"Account login/session save failed: {ex.GetType().Name}");
            }
        }
        finally
        {
            if (ReferenceEquals(_loginCts, cts)) _loginCts = null;
            cts.Dispose();
            if (!_disposed) UpdateBusy();
        }
    }

    [RelayCommand]
    private void CancelLogin()
    {
        if (_disposed || !IsBusy) return;
        StatusMessage = "正在取消登录…";
        _loginCts?.Cancel();
        if (IsRestoring)
        {
            _restoreCts.Cancel();
            StatusMessage = "已取消恢复登录，可以重新登录。";
        }
    }

    [RelayCommand]
    private Task LogoutAsync() => ClearSessionAsync(expired: false);

    private async Task ClearSessionAsync(bool expired)
    {
        if (_disposed) return;
        var generation = Interlocked.Increment(ref _generation);
        _loginCts?.Cancel();
        _restoreCts.Cancel();
        Profile = null;
        IsPersisted = false;
        _expiryTimer.Stop();
        _pendingClear++;
        UpdateBusy();
        var entered = false;
        try
        {
            await _sessionGate.WaitAsync();
            entered = true;
            await _store.ClearAsync();
            var legacyCleared = await _legacyCleanup;
            if (!IsCurrent(generation)) return;
            HasSavedSessionCleanupError = !legacyCleared;
            HasError = expired || !legacyCleared;
            StatusMessage = !legacyCleared
                ? "已清空保存的凭据，但旧的登录缓存清理失败；请检查数据库权限并重启后重试。"
                : expired ? "登录已过期，保存的凭据已删除，请重新登录。" : "已退出登录，保存的凭据已删除。";
        }
        catch (Exception ex)
        {
            if (IsCurrent(generation))
            {
                HasSavedSessionCleanupError = true;
                HasError = true;
                StatusMessage = "当前登录已退出，但无法清空数据库中已保存的凭据；下次启动可能恢复。请点击退出登录重试清理，成功后再关闭应用。";
                LogService.Log($"Auth session cleanup failed: {ex.GetType().Name}");
            }
        }
        finally
        {
            if (entered) _sessionGate.Release();
            _pendingClear--;
            if (!_disposed) UpdateBusy();
        }
    }

    partial void OnProfileChanged(UserProfile? value)
    {
        if (!_disposed && value?.TokenExpiresAt is not null) _expiryTimer.Start();
        else _expiryTimer.Stop();
    }

    private async void OnExpiryTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || Profile?.TokenExpiresAt is not { } expiry || expiry > DateTimeOffset.UtcNow) return;
        _expiryTimer.Stop();
        await ClearSessionAsync(expired: true);
    }

    private static async Task<bool> ClearLegacyCredentialsAsync(Func<Task> clear)
    {
        try { await clear(); return true; }
        catch (Exception ex) { LogService.Log($"Legacy account-state cleanup failed: {ex.GetType().Name}"); return false; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _expiryTimer.Stop();
        _expiryTimer.Tick -= OnExpiryTimerTick;
        _shutdown.Cancel();
        _restoreCts.Cancel();
        _loginCts?.Cancel();
        _authService.Dispose();
        // Closing the application preserves a valid session in SQLite.
    }
}
