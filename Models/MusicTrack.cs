using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace chrelyonly_music_app_pc_net.Models;

public partial class MusicTrack : ObservableObject
{
    [ObservableProperty]
    [property: JsonPropertyName("id")]
    private string _id = string.Empty;
    [ObservableProperty]
    [property: JsonPropertyName("name")]
    private string _name = string.Empty;
    [ObservableProperty]
    [property: JsonPropertyName("artist")]
    private string _artist = string.Empty;
    [ObservableProperty]
    [property: JsonPropertyName("nameLyric")]
    private string _nameLyric = string.Empty;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(FullAudioUrl))]
    [property: JsonPropertyName("fileUrl")]
    private string _fileUrl = string.Empty;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(FullCoverUrl)), NotifyPropertyChangedFor(nameof(CoverSource))]
    [property: JsonPropertyName("coverUrl")]
    private string _coverUrl = string.Empty;
    [ObservableProperty]
    [property: JsonPropertyName("hash")]
    private string _hash = string.Empty;
    [ObservableProperty]
    [property: JsonPropertyName("playCount")]
    private int _playCount;
    [ObservableProperty]
    [property: JsonPropertyName("des")]
    private string _des = string.Empty;

    public string FullAudioUrl => ExpandUrl(FileUrl);
    public string FullCoverUrl => ExpandUrl(CoverUrl);
    [JsonIgnore]
    public string? ResolvedLocalAudioPath => AppPaths.ResolveMediaPath(LocalAudioPath);
    [JsonIgnore]
    public string? ResolvedLocalCoverPath => AppPaths.ResolveMediaPath(LocalCoverPath);
    [JsonIgnore]
    public string CoverSource => System.IO.File.Exists(ResolvedLocalCoverPath) ? ResolvedLocalCoverPath! :
        string.IsNullOrWhiteSpace(FullCoverUrl) ? "/Assets/logo.jpg" : FullCoverUrl;

    private static string ExpandUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var raw = value.StartsWith("http://") || value.StartsWith("https://")
            ? value : $"https://music-app.chrelyonly.cn{value}";
        return Uri.TryCreate(raw, UriKind.Absolute, out var uri) ? uri.AbsoluteUri : raw;
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDownloaded)), NotifyPropertyChangedFor(nameof(ResolvedLocalAudioPath))]
    private string? _localAudioPath;
    partial void OnLocalAudioPathChanged(string? value) => _localAudioPath = AppPaths.ToStoredMediaPath(value);

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CoverSource)), NotifyPropertyChangedFor(nameof(ResolvedLocalCoverPath))]
    private string? _localCoverPath;
    partial void OnLocalCoverPathChanged(string? value) => _localCoverPath = AppPaths.ToStoredMediaPath(value);

    [JsonIgnore]
    public bool IsDownloaded => !string.IsNullOrEmpty(ResolvedLocalAudioPath) && System.IO.File.Exists(ResolvedLocalAudioPath);

    [ObservableProperty]
    private bool _isFavorite;
    [ObservableProperty]
    private DateTime? _downloadedAt;
    [ObservableProperty]
    private DateTime? _lastPlayedAt;
    [ObservableProperty]
    [property: JsonIgnore]
    private bool _isDownloading;
    [ObservableProperty]
    [property: JsonIgnore]
    private double _downloadProgress;
    [ObservableProperty]
    [property: JsonIgnore]
    private bool _isFavoriteBusy;
}

public class LyricLine
{
    public TimeSpan TimeSpan { get; set; }
    public string Text { get; set; } = string.Empty;
}
