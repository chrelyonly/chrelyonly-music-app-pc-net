using System.Text.Json.Serialization;

namespace chrelyonly_music_app_pc_net.Models;

public class MusicTrack
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("artist")]
    public string Artist { get; set; } = string.Empty;

    [JsonPropertyName("nameLyric")]
    public string NameLyric { get; set; } = string.Empty;

    [JsonPropertyName("fileUrl")]
    public string FileUrl { get; set; } = string.Empty;

    [JsonPropertyName("coverUrl")]
    public string CoverUrl { get; set; } = string.Empty;

    [JsonPropertyName("hash")]
    public string Hash { get; set; } = string.Empty;

    [JsonPropertyName("playCount")]
    public int PlayCount { get; set; }

    [JsonPropertyName("des")]
    public string Des { get; set; } = string.Empty;

    public string FullAudioUrl
    {
        get
        {
            if (string.IsNullOrEmpty(FileUrl)) return string.Empty;
            string rawUrl = FileUrl.StartsWith("http://") || FileUrl.StartsWith("https://")
                ? FileUrl
                : $"https://music-app.chrelyonly.cn{FileUrl}";

            try
            {
                return new Uri(rawUrl).AbsoluteUri;
            }
            catch
            {
                return rawUrl;
            }
        }
    }

    public string FullCoverUrl
    {
        get
        {
            if (string.IsNullOrEmpty(CoverUrl)) return string.Empty;
            string rawUrl = CoverUrl.StartsWith("http://") || CoverUrl.StartsWith("https://")
                ? CoverUrl
                : $"https://music-app.chrelyonly.cn{CoverUrl}";

            try
            {
                return new Uri(rawUrl).AbsoluteUri;
            }
            catch
            {
                return rawUrl;
            }
        }
    }

    public string? LocalAudioPath { get; set; }
    public string? LocalCoverPath { get; set; }
    public bool IsDownloaded => !string.IsNullOrEmpty(LocalAudioPath) && System.IO.File.Exists(LocalAudioPath);
    public bool IsFavorite { get; set; }
    public DateTime? DownloadedAt { get; set; }
    public DateTime? LastPlayedAt { get; set; }
}

public class LyricLine
{
    public TimeSpan TimeSpan { get; set; }
    public string Text { get; set; } = string.Empty;
}
