using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.ViewModels;

public partial class SearchViewModel : ObservableObject
{
    private readonly MusicApiService _apiService;
    private readonly DatabaseService _dbService;
    private readonly AudioPlayerService _playerService;

    [ObservableProperty]
    private string _searchKeyword = "勾指起誓";

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private ObservableCollection<MusicTrack> _searchResults = new();

    [ObservableProperty]
    private MusicTrack? _selectedTrack;

    public SearchViewModel(MusicApiService apiService, DatabaseService dbService, AudioPlayerService playerService)
    {
        _apiService = apiService;
        _dbService = dbService;
        _playerService = playerService;
    }

    [RelayCommand]
    public async Task SearchAsync(string? keyword = null)
    {
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            SearchKeyword = keyword;
        }

        if (string.IsNullOrWhiteSpace(SearchKeyword)) return;

        IsSearching = true;
        try
        {
            var tracks = await _apiService.SearchMusicAsync(SearchKeyword);
            SearchResults.Clear();
            foreach (var t in tracks)
            {
                SearchResults.Add(t);
            }
        }
        finally
        {
            IsSearching = false;
        }
    }

    [RelayCommand]
    public async Task PlayTrackAsync(MusicTrack? track)
    {
        if (track == null) return;
        SelectedTrack = track;
        await _playerService.PlayTrackAsync(track, SearchResults.ToList());
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(MusicTrack? track)
    {
        if (track == null) return;
        track.IsFavorite = !track.IsFavorite;
        await _dbService.UpdateTrackFavoriteAsync(track.Id, track.IsFavorite);
        OnPropertyChanged(nameof(SearchResults));
    }

    [RelayCommand]
    public async Task DownloadTrackAsync(MusicTrack? track)
    {
        if (track == null) return;
        await _apiService.DownloadOrGetAudioAsync(track);
        await _apiService.CacheCoverImageAsync(track);
        OnPropertyChanged(nameof(SearchResults));
    }
}
