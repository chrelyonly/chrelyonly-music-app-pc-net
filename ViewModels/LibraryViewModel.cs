using System.Collections.ObjectModel;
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
    private int _selectedTabIndex = 0; // 0: Favorites, 1: Downloaded, 2: History

    public LibraryViewModel(DatabaseService dbService, AudioPlayerService playerService)
    {
        _dbService = dbService;
        _playerService = playerService;
        _ = RefreshLibraryAsync();
    }

    public async Task RefreshLibraryAsync()
    {
        var favorites = await _dbService.GetFavoriteTracksAsync();
        FavoriteTracks = new ObservableCollection<MusicTrack>(favorites);

        var downloads = await _dbService.GetDownloadedTracksAsync();
        DownloadedTracks = new ObservableCollection<MusicTrack>(downloads);

        var history = await _dbService.GetPlayHistoryAsync();
        HistoryTracks = new ObservableCollection<MusicTrack>(history);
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
        if (track == null) return;
        track.IsFavorite = !track.IsFavorite;
        await _dbService.UpdateTrackFavoriteAsync(track.Id, track.IsFavorite);
        await RefreshLibraryAsync();
    }
}
