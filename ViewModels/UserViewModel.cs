using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.ViewModels;

public partial class UserViewModel : ObservableObject, IDisposable
{
    private readonly StrawberryAuthService _authService;
    private readonly Task<bool> _legacyCleanup;
    private CancellationTokenSource? _loginCts;
    private bool _disposed;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLoggedIn))] private UserProfile? profile;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string statusMessage = "登录莓莓账号，享受个性化音乐体验。";
    [ObservableProperty] private bool hasError;
    public bool IsLoggedIn => Profile is not null;

    public UserViewModel(DatabaseService database, StrawberryAuthService authService)
        : this(authService, async () =>
        {
            // Old builds incorrectly treated this one-time ticket as a reusable session.
            // Preserve schema and all unrelated app_state, tracks, and history.
            await database.SaveAppStateAsync("strawberry_user_profile_v1", string.Empty);
            await database.SaveAppStateAsync("strawberry_oauth_key_dpapi_v1", string.Empty);
        }) { }

    // An injectable cleanup operation lets offline tests avoid touching the user's database.
    public UserViewModel(StrawberryAuthService authService, Func<Task> clearLegacyCredentials)
    {
        _authService = authService;
        _legacyCleanup = ClearLegacyCredentialsAsync(clearLegacyCredentials);
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (_disposed || IsBusy || IsLoggedIn) return;
        IsBusy = true;
        HasError = false;
        var loginCts = new CancellationTokenSource();
        _loginCts = loginCts;
        try
        {
            if (!await _legacyCleanup.WaitAsync(loginCts.Token))
                throw new AuthFlowException("无法清理旧的登录状态，暂时不能安全登录。请重启应用后重试。");
            loginCts.Token.ThrowIfCancellationRequested();
            var user = await _authService.LoginAsync(message => { if (!_disposed) StatusMessage = message; }, loginCts.Token);
            if (_disposed || loginCts.IsCancellationRequested) return;
            Profile = user;
            StatusMessage = "登录成功！本次应用会话有效，不保存授权码。";
        }
        catch (OperationCanceledException) when (loginCts.IsCancellationRequested)
        {
            if (_disposed) return;
            StatusMessage = "登录已取消。可以重新尝试。";
            HasError = false;
        }
        catch (TimeoutException ex)
        {
            if (_disposed) return;
            StatusMessage = ex.Message;
            HasError = true;
        }
        catch (AuthFlowException ex)
        {
            if (_disposed) return;
            StatusMessage = ex.Message;
            HasError = true;
        }
        catch (Exception ex)
        {
            if (_disposed) return;
            StatusMessage = "登录失败，请检查网络或稍后重试。";
            HasError = true;
            LogService.Log($"Account login failed: {ex.GetType().Name}");
        }
        finally
        {
            if (ReferenceEquals(_loginCts, loginCts)) _loginCts = null;
            loginCts.Dispose();
            if (!_disposed) IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelLogin()
    {
        if (_disposed || !IsBusy) return;
        StatusMessage = "正在取消登录…";
        _loginCts?.Cancel();
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (_disposed) return;
        _loginCts?.Cancel();
        Profile = null;
        HasError = false;
        StatusMessage = "已退出本次登录。";
        // Cleanup never faults; logout has no persistence write or unhandled async exception.
        if (!await _legacyCleanup && !_disposed)
        {
            HasError = true;
            StatusMessage = "已退出；旧的登录缓存清理失败，请重启应用后重试。";
        }
    }

    private static async Task<bool> ClearLegacyCredentialsAsync(Func<Task> clear)
    {
        try { await clear(); return true; }
        catch (Exception ex)
        {
            LogService.Log($"Legacy account-state cleanup failed: {ex.GetType().Name}");
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _loginCts?.Cancel();
        Profile = null;
        _authService.Dispose();
    }
}
