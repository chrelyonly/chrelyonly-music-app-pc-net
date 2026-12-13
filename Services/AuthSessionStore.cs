using System.IO;
using System.Text;
using System.Text.Json;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public interface IAuthSessionStore
{
    Task<AuthSession?> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AuthSession session, CancellationToken cancellationToken = default);
    Task ClearAsync(CancellationToken cancellationToken = default);
}

public sealed class AuthSessionStoreException() : IOException("保存的登录无法读取。请重新登录；若问题持续，请检查应用数据库权限。");

/// <summary>Stores one plaintext JSON session in app_state. SQLite work runs off the UI thread.</summary>
public sealed class SqliteAuthSessionStore : IAuthSessionStore
{
    public const string SessionKey = "strawberry_auth_session_v2";
    private const int MaxJsonBytes = 128 * 1024;
    private readonly Func<string, Task<string?>> _read;
    private readonly Func<string, string, Task> _write;
    private readonly SemaphoreSlim _io = new(1, 1);

    public SqliteAuthSessionStore(DatabaseService database)
        : this(database.GetAppStateAsync, database.SaveAppStateAsync) { }

    // Allows deterministic fault/cancellation tests while the production constructor uses SQLite.
    public SqliteAuthSessionStore(Func<string, Task<string?>> read, Func<string, string, Task> write)
    {
        _read = read;
        _write = write;
    }

    public Task<AuthSession?> LoadAsync(CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var json = await _read(SessionKey).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(json)) return null;
            if (json.Length > MaxJsonBytes || Encoding.UTF8.GetByteCount(json) > MaxJsonBytes)
                throw new JsonException();
            return JsonSerializer.Deserialize<AuthSession>(json) ?? throw new JsonException();
        }
        catch (OperationCanceledException) { throw; }
        catch { throw new AuthSessionStoreException(); }
        finally { _io.Release(); }
    }, cancellationToken);

    public Task SaveAsync(AuthSession session, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        ArgumentNullException.ThrowIfNull(session);
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var json = JsonSerializer.Serialize(session);
            if (json.Length > MaxJsonBytes || Encoding.UTF8.GetByteCount(json) > MaxJsonBytes)
                throw new AuthSessionStoreException();
            cancellationToken.ThrowIfCancellationRequested();
            // All profile/expiry/token fields commit in a single atomic app_state UPSERT.
            await _write(SessionKey, json).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                // Clear a commit cancelled in flight under the same I/O gate. A failure is
                // propagated so the VM retries cleanup and exposes its retry UI honestly.
                await _write(SessionKey, string.Empty).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        finally { _io.Release(); }
    }, cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _write(SessionKey, string.Empty).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally { _io.Release(); }
    }, cancellationToken);
}
