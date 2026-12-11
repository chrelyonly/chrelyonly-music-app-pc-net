using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.ViewModels;

public enum NavigationPage
{
    Search,
    Library,
    Lyric
}

public partial class MainViewModel : ObservableObject
{
    public DatabaseService DbService { get; }
    public MusicApiService ApiService { get; }
    public AudioPlayerService Player { get; }

    public SearchViewModel SearchVM { get; }
    public LibraryViewModel LibraryVM { get; }

    [ObservableProperty]
    private NavigationPage _currentPage = NavigationPage.Search;

    [ObservableProperty]
    private bool _isLyricExpanded;

    [ObservableProperty]
    private bool _showPlaylist;

    [ObservableProperty]
    private bool _showVolumePopup;

    public MainViewModel()
    {
        DbService = new DatabaseService();
        ApiService = new MusicApiService(DbService);
        Player = new AudioPlayerService(ApiService, DbService);

        SearchVM = new SearchViewModel(ApiService, DbService, Player);
        LibraryVM = new LibraryViewModel(DbService, Player);

        _ = SearchVM.SearchAsync();
        _ = RestoreLastPlayedTrackAsync();
    }

    private async Task RestoreLastPlayedTrackAsync()
    {
        try
        {
            var (trackId, position) = await DbService.GetLastPlayedStateAsync();
            if (!string.IsNullOrEmpty(trackId))
            {
                var track = await DbService.GetTrackByIdAsync(trackId);
                if (track != null)
                {
                    Player.CurrentTrack = track;
                    Player.CurrentLyrics = LyricParser.Parse(track.NameLyric);
                    Player.CurrentPosition = position;
                    LogService.Log($"Restored last played track: {track.Name} - {track.Artist} at {position:mm\\:ss}");
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Log($"RestoreLastPlayedTrack error: {ex.Message}");
        }
    }

    [RelayCommand]
    public void Navigate(NavigationPage page)
    {
        CurrentPage = page;
        if (page == NavigationPage.Library)
        {
            _ = LibraryVM.RefreshLibraryAsync();
        }
    }

    [RelayCommand]
    public void ToggleLyricView()
    {
        IsLyricExpanded = !IsLyricExpanded;
    }

    [RelayCommand]
    public void TogglePlaylist()
    {
        ShowPlaylist = !ShowPlaylist;
    }

    [RelayCommand]
    public void ToggleVolumePopup()
    {
        ShowVolumePopup = !ShowVolumePopup;
    }

    [RelayCommand]
    public async Task PlayTrackFromPlaylistAsync(MusicTrack track)
    {
        await Player.PlayTrackAsync(track);
        ShowPlaylist = false;
    }

    [RelayCommand]
    public void RemoveFromPlaylist(MusicTrack track)
    {
        Player.Playlist.Remove(track);
        OnPropertyChanged(nameof(Player));
    }

    [RelayCommand]
    public void ClearPlaylist()
    {
        Player.Playlist.Clear();
        OnPropertyChanged(nameof(Player));
    }

    [RelayCommand]
    public void TogglePlayMode()
    {
        Player.Mode = Player.Mode switch
        {
            PlaybackMode.Sequential => PlaybackMode.RepeatAll,
            PlaybackMode.RepeatAll => PlaybackMode.RepeatOne,
            PlaybackMode.RepeatOne => PlaybackMode.Shuffle,
            PlaybackMode.Shuffle => PlaybackMode.Sequential,
            _ => PlaybackMode.RepeatAll
        };
    }

    [RelayCommand]
    public async Task ToggleFavoriteCurrentAsync()
    {
        if (Player.CurrentTrack == null) return;
        Player.CurrentTrack.IsFavorite = !Player.CurrentTrack.IsFavorite;
        await DbService.UpdateTrackFavoriteAsync(Player.CurrentTrack.Id, Player.CurrentTrack.IsFavorite);
        OnPropertyChanged(nameof(Player));
    }
}
