using System.IO;
using System.Net.Http;
using System.Text.Json;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public class MusicApiService
{
    private readonly HttpClient _httpClient;
    private readonly DatabaseService _dbService;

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
            var response = await _httpClient.GetAsync(url);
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

            return tracks;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SearchMusicAsync Error: {ex.Message}");
            return new List<MusicTrack>();
        }
    }

    public async Task RecordPlayCountAsync(string id)
    {
        try
        {
            var url = "https://music-app.chrelyonly.cn/api/music-app/song/play";
            var content = new StringContent(JsonSerializer.Serialize(new { id }), System.Text.Encoding.UTF8, "application/json");
            await _httpClient.PostAsync(url, content);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RecordPlayCountAsync Error: {ex.Message}");
        }
    }

    public async Task<string?> DownloadOrGetAudioAsync(MusicTrack track, IProgress<double>? progress = null)
    {
        if (track.IsDownloaded && !string.IsNullOrEmpty(track.LocalAudioPath) && File.Exists(track.LocalAudioPath))
        {
            return track.LocalAudioPath;
        }

        var fullUrl = track.FullAudioUrl;
        if (string.IsNullOrEmpty(fullUrl)) return null;

        try
        {
            var folder = _dbService.GetDataFolder();
            var fileName = $"{track.Id}_{track.Hash}.mp3";
            var targetPath = Path.Combine(folder, fileName);

            if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
            {
                track.LocalAudioPath = targetPath;
                track.DownloadedAt = DateTime.Now;
                await _dbService.SaveTrackAsync(track);
                return targetPath;
            }

            using var response = await _httpClient.GetAsync(fullUrl, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            using var stream = await response.Content.ReadAsStreamAsync();
            using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

            var buffer = new byte[8192];
            long totalRead = 0;
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await fileStream.WriteAsync(buffer, 0, bytesRead);
                totalRead += bytesRead;
                if (totalBytes > 0 && progress != null)
                {
                    progress.Report((double)totalRead / totalBytes * 100);
                }
            }

            track.LocalAudioPath = targetPath;
            track.DownloadedAt = DateTime.Now;
            await _dbService.SaveTrackAsync(track);

            return targetPath;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"DownloadOrGetAudioAsync Error: {ex.Message}");
            return null;
        }
    }

    public async Task<string?> CacheCoverImageAsync(MusicTrack track)
    {
        if (!string.IsNullOrEmpty(track.LocalCoverPath) && File.Exists(track.LocalCoverPath))
        {
            return track.LocalCoverPath;
        }

        var fullUrl = track.FullCoverUrl;
        if (string.IsNullOrEmpty(fullUrl)) return null;

        try
        {
            var folder = _dbService.GetDataFolder();
            var fileName = $"{track.Id}_{track.Hash}.jpg";
            var targetPath = Path.Combine(folder, fileName);

            if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
            {
                track.LocalCoverPath = targetPath;
                await _dbService.SaveTrackAsync(track);
                return targetPath;
            }

            var bytes = await _httpClient.GetByteArrayAsync(fullUrl);
            await File.WriteAllBytesAsync(targetPath, bytes);

            track.LocalCoverPath = targetPath;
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
