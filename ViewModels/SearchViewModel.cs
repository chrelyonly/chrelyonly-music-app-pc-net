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
    public AudioPlayerService Player { get; }
    [ObservableProperty] private string _searchKeyword = string.Empty;
    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private string _searchStatus = "输入歌名或歌手，发现喜欢的音乐";
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private ObservableCollection<MusicTrack> _searchResults = new();
    [ObservableProperty] private MusicTrack? _selectedTrack;
    public SearchViewModel(MusicApiService apiService, DatabaseService dbService, AudioPlayerService playerService)
    { _apiService = apiService; _dbService = dbService; Player = playerService; }

    [RelayCommand]
    public async Task SearchAsync(string? keyword = null)
    {
        if (IsSearching) return;
        if (!string.IsNullOrWhiteSpace(keyword)) SearchKeyword = keyword;
        if (string.IsNullOrWhiteSpace(SearchKeyword)) { SearchStatus = "请输入歌名或歌手"; return; }
        IsSearching = true; HasError = false; SearchResults.Clear(); SearchStatus = "正在寻找好音乐…";
        try
        {
            var tracks = await _apiService.SearchMusicAsync(SearchKeyword.Trim());
            foreach (var track in tracks) SearchResults.Add(track);
            SearchStatus = tracks.Count == 0 ? "没有找到相关歌曲，试试其他关键词" : $"找到 {tracks.Count} 首歌曲";
        }
        catch (Exception ex)
        { HasError = true; SearchStatus = "搜索失败，请检查网络后重试"; LogService.Log(ex.ToString()); }
        finally { IsSearching = false; }
    }
    [RelayCommand] private void ClearSearch()
    {
        if (IsSearching) return;
        SearchKeyword = string.Empty; SearchResults.Clear(); HasError = false;
        SearchStatus = "输入歌名或歌手，发现喜欢的音乐";
    }
    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task PlayTrackAsync(MusicTrack? track)
    {
        if (track == null) return;
        SelectedTrack = track;
        await Player.PlayTrackAsync(track, SearchResults.ToList());
    }
    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task ToggleFavoriteAsync(MusicTrack? track)
    {
        if (track == null || track.IsFavoriteBusy) return;
        track.IsFavoriteBusy = true;
        try
        {
            bool favorite = !track.IsFavorite;
            await _dbService.UpdateTrackFavoriteAsync(track.Id, favorite);
            track.IsFavorite = favorite;
            if (Player.CurrentTrack?.Id == track.Id) Player.CurrentTrack.IsFavorite = favorite;
            Player.Notify(favorite ? "已加入收藏" : "已取消收藏");
        }
        catch (Exception ex) { Player.Notify("收藏保存失败，请重试"); LogService.Log(ex.ToString()); }
        finally { track.IsFavoriteBusy = false; }
    }
    [RelayCommand(AllowConcurrentExecutions = true)]
    public async Task DownloadTrackAsync(MusicTrack? track)
    {
        if (track == null || track.IsDownloading) return;
        track.IsDownloading = true; track.DownloadProgress = 0;
        Player.Notify($"正在缓存 · {track.Name}");
        try
        {
            await _apiService.DownloadOrGetAudioAsync(track, new Progress<double>(p => track.DownloadProgress = p));
            await _apiService.CacheCoverImageAsync(track);
            Player.Notify($"已保存到本地缓存 · {track.Name}");
        }
        catch (Exception ex) { Player.Notify("缓存失败，请检查网络或磁盘空间后重试"); LogService.Log(ex.ToString()); }
        finally { track.IsDownloading = false; }
    }
}
