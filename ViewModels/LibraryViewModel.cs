using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.ViewModels;

public partial class LibraryViewModel : ObservableObject
{
    private readonly DatabaseService _dbService;
    private readonly AudioPlayerService _playerService;

    [ObservableProperty]
    private ObservableCollection<MusicTrack> _favoriteTracks = new();

    [ObservableProperty]
    private ObservableCollection<MusicTrack> _downloadedTracks = new();

    [ObservableProperty]
    private ObservableCollection<MusicTrack> _historyTracks = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentTrackCount))]
    [NotifyPropertyChangedFor(nameof(EmptyStateMessage))]
    private int _selectedTabIndex = 0; // 0: Favorites, 1: Downloaded, 2: History

    public int CurrentTrackCount => SelectedTabIndex switch
    {
        1 => DownloadedTracks.Count,
        2 => HistoryTracks.Count,
        _ => FavoriteTracks.Count
    };

    public string EmptyStateMessage => SelectedTabIndex switch
    {
        1 => "还没有本地缓存，在搜索页下载喜欢的歌曲吧",
        2 => "还没有播放历史，先听一首喜欢的歌吧",
        _ => "还没有收藏，点击歌曲旁的爱心加入收藏"
    };

    private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(CurrentTrackCount));
    }

    private void ObserveTracks(ObservableCollection<MusicTrack>? oldValue, ObservableCollection<MusicTrack> newValue)
    {
        if (oldValue != null) oldValue.CollectionChanged -= OnTracksChanged;
        newValue.CollectionChanged += OnTracksChanged;
        OnPropertyChanged(nameof(CurrentTrackCount));
    }

    partial void OnFavoriteTracksChanged(ObservableCollection<MusicTrack>? oldValue, ObservableCollection<MusicTrack> newValue)
        => ObserveTracks(oldValue, newValue);

    partial void OnDownloadedTracksChanged(ObservableCollection<MusicTrack>? oldValue, ObservableCollection<MusicTrack> newValue)
        => ObserveTracks(oldValue, newValue);

    partial void OnHistoryTracksChanged(ObservableCollection<MusicTrack>? oldValue, ObservableCollection<MusicTrack> newValue)
        => ObserveTracks(oldValue, newValue);

    public LibraryViewModel(DatabaseService dbService, AudioPlayerService playerService)
    {
        _dbService = dbService;
        _playerService = playerService;
        FavoriteTracks.CollectionChanged += OnTracksChanged;
        DownloadedTracks.CollectionChanged += OnTracksChanged;
        HistoryTracks.CollectionChanged += OnTracksChanged;
        _ = RefreshLibraryAsync();
    }

    public async Task RefreshLibraryAsync()
    {
        try
        {
            var favorites = await _dbService.GetFavoriteTracksAsync();
            FavoriteTracks = new ObservableCollection<MusicTrack>(favorites);
            var downloads = await _dbService.GetDownloadedTracksAsync();
            DownloadedTracks = new ObservableCollection<MusicTrack>(downloads.Where(t => t.IsDownloaded));
            var history = await _dbService.GetPlayHistoryAsync();
            HistoryTracks = new ObservableCollection<MusicTrack>(history);
        }
        catch (Exception ex) { _playerService.Notify("音乐库读取失败，请稍后重新进入"); LogService.Log(ex.ToString()); }
    }

    [RelayCommand]
    public async Task PlayFavoriteAsync(MusicTrack? track)
    {
        if (track == null) return;
        await _playerService.PlayTrackAsync(track, FavoriteTracks.ToList());
    }

    [RelayCommand]
    public async Task PlayDownloadedAsync(MusicTrack? track)
    {
        if (track == null) return;
        await _playerService.PlayTrackAsync(track, DownloadedTracks.ToList());
    }

    [RelayCommand]
    public async Task PlayHistoryAsync(MusicTrack? track)
    {
        if (track == null) return;
        await _playerService.PlayTrackAsync(track, HistoryTracks.ToList());
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(MusicTrack? track)
    {
        if (track == null || track.IsFavoriteBusy) return;
        track.IsFavoriteBusy = true;
        try
        {
            var favorite = !track.IsFavorite;
            await _dbService.UpdateTrackFavoriteAsync(track.Id, favorite);
            track.IsFavorite = favorite;
            if (_playerService.CurrentTrack?.Id == track.Id) _playerService.CurrentTrack.IsFavorite = favorite;
            _playerService.Notify(favorite ? "已加入收藏" : "已取消收藏");
            await RefreshLibraryAsync();
        }
        catch (Exception ex) { _playerService.Notify("收藏保存失败，请重试"); LogService.Log(ex.ToString()); }
        finally { track.IsFavoriteBusy = false; }
    }
}
