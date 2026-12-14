using System.IO;
using System.Net.Http;
using System.Text.Json;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public class MusicApiService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly DatabaseService _dbService;
    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
        // Do not dispose _downloadLock while cancelled/in-flight downloads can still release it.
    }

    public MusicApiService(DatabaseService dbService)
    {
        _dbService = dbService;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ChrelyonlyMusicApp/1.0");
    }

    public async Task<List<MusicTrack>> SearchMusicAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return new List<MusicTrack>();
        }

        var url = $"https://api.chrelyonly.cn/api/music-api/musicMmList?musicName={Uri.EscapeDataString(keyword)}";
        try
        {
            using var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            List<MusicTrack> tracks = new();

            if (root.TryGetProperty("data", out var dataElement) &&
                dataElement.TryGetProperty("data", out var innerDataElement) &&
                innerDataElement.TryGetProperty("records", out var recordsElement) &&
                recordsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var record in recordsElement.EnumerateArray())
                {
                    var track = JsonSerializer.Deserialize<MusicTrack>(record.GetRawText());
                    if (track != null && !string.IsNullOrEmpty(track.Id))
                    {
                        // Check if existing track in local DB has local files or favorite status
                        var localTrack = await _dbService.GetTrackByIdAsync(track.Id);
                        if (localTrack != null)
                        {
                            track.LocalAudioPath = localTrack.LocalAudioPath;
                            track.LocalCoverPath = localTrack.LocalCoverPath;
                            track.IsFavorite = localTrack.IsFavorite;
                            track.DownloadedAt = localTrack.DownloadedAt;
                            track.LastPlayedAt = localTrack.LastPlayedAt;
                            if (string.IsNullOrEmpty(track.NameLyric) && !string.IsNullOrEmpty(localTrack.NameLyric))
                            {
                                track.NameLyric = localTrack.NameLyric;
                            }
                        }

                        // Save/sync track metadata into SQLite
                        await _dbService.SaveTrackAsync(track);
                        tracks.Add(track);
                    }
                }
            }
            else throw new InvalidDataException("搜索返回的数据格式不正确");

            return tracks;
        }
        catch (Exception ex)
        {
            LogService.Log($"SearchMusicAsync: {ex}");
            throw;
        }
    }

    public async Task RecordPlayCountAsync(string id)
    {
        try
        {
            var url = "https://music-app.chrelyonly.cn/api/music-app/song/play";
            using var content = new StringContent(JsonSerializer.Serialize(new { id }), System.Text.Encoding.UTF8, "application/json");
            using var response = await _httpClient.PostAsync(url, content);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RecordPlayCountAsync Error: {ex.Message}");
        }
    }

    private readonly SemaphoreSlim _downloadLock = new(1, 1);

    public async Task<string?> DownloadOrGetAudioAsync(MusicTrack track, IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        await _downloadLock.WaitAsync(cancellationToken);
        string? temporaryPath = null;
        try
        {
            if (track.IsDownloaded) { progress?.Report(100); return track.ResolvedLocalAudioPath; }
            if (string.IsNullOrWhiteSpace(track.FullAudioUrl)) throw new IOException("没有可用的音频地址");
            var fileName = string.Concat($"{track.Id}_{track.Hash}".Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var targetPath = Path.Combine(_dbService.GetDataFolder(), fileName + ".mp3");
            if (!File.Exists(targetPath) || new FileInfo(targetPath).Length == 0)
            {
                temporaryPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".part";
                using var response = await _httpClient.GetAsync(track.FullAudioUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                var totalBytes = response.Content.Headers.ContentLength;
                await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var destination = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    long totalRead = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
                    {
                        await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        totalRead += read;
                        if (totalBytes > 0) progress?.Report(100.0 * totalRead / totalBytes.Value);
                    }
                    if (totalRead == 0 || (totalBytes.HasValue && totalRead != totalBytes.Value))
                        throw new IOException("下载不完整，请重试");
                    await destination.FlushAsync(cancellationToken);
                }
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, targetPath, true);
                temporaryPath = null;
            }
            track.LocalAudioPath = Path.Combine("MediaCache", fileName + ".mp3");
            track.DownloadedAt = DateTime.Now;
            await _dbService.SaveTrackAsync(track);
            progress?.Report(100);
            return targetPath;
        }
        finally
        {
            if (temporaryPath != null)
            {
                try { File.Delete(temporaryPath); }
                catch (IOException ex) { LogService.Log($"Clean temporary audio: {ex.Message}"); }
            }
            _downloadLock.Release();
        }
    }

    public async Task<string?> CacheCoverImageAsync(MusicTrack track)
    {
        if (!string.IsNullOrEmpty(track.ResolvedLocalCoverPath) && File.Exists(track.ResolvedLocalCoverPath))
        {
            return track.ResolvedLocalCoverPath;
        }

        var fullUrl = track.FullCoverUrl;
        if (string.IsNullOrEmpty(fullUrl)) return null;

        try
        {
            var folder = _dbService.GetDataFolder();
            var fileName = string.Concat($"{track.Id}_{track.Hash}".Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".jpg";
            var targetPath = Path.Combine(folder, fileName);

            if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
            {
                track.LocalCoverPath = Path.Combine("MediaCache", fileName);
                await _dbService.SaveTrackAsync(track);
                return targetPath;
            }

            var bytes = await _httpClient.GetByteArrayAsync(fullUrl);
            await File.WriteAllBytesAsync(targetPath, bytes);

            track.LocalCoverPath = Path.Combine("MediaCache", fileName);
            await _dbService.SaveTrackAsync(track);

            return targetPath;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"CacheCoverImageAsync Error: {ex.Message}");
            return null;
        }
    }
}
