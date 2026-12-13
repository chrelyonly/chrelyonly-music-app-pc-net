using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using NAudio.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public enum PlaybackMode { Sequential, RepeatAll, RepeatOne, Shuffle }

public partial class AudioPlayerService : ObservableObject, IDisposable
{
    private IWavePlayer? _waveOut;
    private WaveStream? _audioReader;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly MusicApiService _apiService;
    private readonly DatabaseService _dbService;
    private CancellationTokenSource? _loadCancellation;
    private int _version;
    private int _lastSavedSecond = -1;
    private bool _disposed;
    private Task _pendingPlaylistSave = Task.CompletedTask;
    private Task _pendingPositionSave = Task.CompletedTask;
    private bool _restoringPlaylist;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(TogglePlayCommand)),
     NotifyCanExecuteChangedFor(nameof(PlayNextCommand)), NotifyCanExecuteChangedFor(nameof(PlayPreviousCommand))]
    private MusicTrack? _currentTrack;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private TimeSpan _currentPosition;
    [ObservableProperty] private TimeSpan _totalDuration;
    [ObservableProperty] private double _volume = 0.8;
    [ObservableProperty] private PlaybackMode _mode = PlaybackMode.RepeatAll;
    [ObservableProperty] private List<LyricLine> _currentLyrics = new();
    [ObservableProperty] private int _currentLyricIndex = -1;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(TogglePlayCommand)), NotifyPropertyChangedFor(nameof(CanSeek))]
    private bool _isLoading;
    [ObservableProperty] private string _statusMessage = "准备好，听一首喜欢的歌";
    public bool CanSeek => !IsLoading && _audioReader != null;
    public bool IsScrubbing { get; set; }
    public ObservableCollection<MusicTrack> Playlist { get; } = new();
    public event Action<MusicTrack?>? TrackChanged;
    public event Action<bool>? PlaybackStateChanged;

    public AudioPlayerService(MusicApiService apiService, DatabaseService dbService)
    {
        _apiService = apiService;
        _dbService = dbService;
        _timer.Tick += OnTimerTick;
        Playlist.CollectionChanged += (_, _) =>
        {
            PlayNextCommand.NotifyCanExecuteChanged();
            PlayPreviousCommand.NotifyCanExecuteChanged();
            if (!_restoringPlaylist) _ = PersistPlaylistAsync();
        };
    }

    public void Notify(string message) => StatusMessage = message;
    partial void OnVolumeChanged(double value)
    {
        if (_waveOut != null) _waveOut.Volume = (float)Math.Clamp(value, 0, 1);
    }

    public async Task RestorePlaylistAsync()
    {
        if (Playlist.Count != 0) return;
        _restoringPlaylist = true;
        try
        {
            var tracks = await _dbService.GetPlaylistAsync();
            foreach (var track in tracks.Take(100)) Playlist.Add(track);
            if (CurrentTrack != null && Playlist.All(track => track.Id != CurrentTrack.Id) && Playlist.Count < 100)
                Playlist.Insert(0, CurrentTrack);
        }
        finally { _restoringPlaylist = false; }
    }

    private Task PersistPlaylistAsync()
    {
        var snapshot = Playlist.Take(100).ToList();
        var previousSave = _pendingPlaylistSave;
        _pendingPlaylistSave = Task.Run(async () =>
        {
            try
            {
                await previousSave.ConfigureAwait(false);
                await _dbService.SavePlaylistAsync(snapshot).ConfigureAwait(false);
            }
            catch (Exception ex) { LogService.Log($"Save playlist: {ex.Message}"); }
        });
        return _pendingPlaylistSave;
    }

    public void RestoreTrack(MusicTrack track, TimeSpan position)
    {
        if (_disposed || CurrentTrack != null || IsLoading) return;
        CurrentTrack = track;
        CurrentLyrics = LyricParser.Parse(track.NameLyric);
        CurrentPosition = position;
        UpdateLyricIndex(position);
        if (Playlist.All(item => item.Id != track.Id)) Playlist.Insert(0, track);
        StatusMessage = "已恢复上次歌曲，点击播放继续";
    }

    public async Task PlayTrackAsync(MusicTrack track, List<MusicTrack>? playlist = null, bool restart = false)
    {
        if (_disposed) return;
        if (playlist is not null)
        {
            Playlist.Clear();
            foreach (var item in playlist.Where(item => !string.IsNullOrWhiteSpace(item.Id)).DistinctBy(item => item.Id).Take(100))
                Playlist.Add(item);
        }
        else if (Playlist.All(item => item.Id != track.Id))
        {
            if (Playlist.Count >= 100) Playlist.RemoveAt(Playlist.Count - 1);
            Playlist.Insert(0, track);
        }
        if (!restart && CurrentTrack?.Id == track.Id && IsPlaying) return;
        var resume = !restart && CurrentTrack?.Id == track.Id ? CurrentPosition : TimeSpan.Zero;
        var version = ++_version;
        _loadCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;
        var token = cancellation.Token;
        StopPlayback();
        CurrentTrack = track;
        CurrentPosition = TimeSpan.Zero;
        TotalDuration = TimeSpan.Zero;
        CurrentLyrics = LyricParser.Parse(track.NameLyric);
        CurrentLyricIndex = -1;
        IsLoading = true;
        StatusMessage = $"正在加载 · {track.Name}";
        TrackChanged?.Invoke(track);
        try
        {
            var path = await _apiService.DownloadOrGetAudioAsync(track, cancellationToken: token);
            if (version != _version || token.IsCancellationRequested) return;
            if (string.IsNullOrEmpty(path)) throw new IOException("歌曲没有可用的音频地址");
            // Audio decoding / initialization can block; prepare off the UI thread, then publish only if still current.
            var reader = await Task.Run<WaveStream>(() => new AudioFileReader(path), token);
            if (version != _version || token.IsCancellationRequested) { reader.Dispose(); return; }
            _audioReader = reader;
            _waveOut = new WaveOutEvent();
            _waveOut.Init(reader);
            _waveOut.Volume = (float)Math.Clamp(Volume, 0, 1);
            _waveOut.PlaybackStopped += OnPlaybackStopped;
            TotalDuration = reader.TotalTime;
            if (resume < TotalDuration) reader.CurrentTime = resume;
            CurrentPosition = reader.CurrentTime;
            _waveOut.Play();
            SetPlaying(true);
            _lastSavedSecond = -1;
            StatusMessage = $"正在播放 · {track.Name}";
            await SavePlaybackAsync(track, version);
            if (version == _version) _ = _apiService.CacheCoverImageAsync(track);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (version != _version) return;
            StopPlayback();
            StatusMessage = "播放失败，请重试或检查网络 / 音频设备";
            LogService.Log($"PlayTrack: {ex}");
        }
        finally
        {
            if (version == _version) { IsLoading = false; OnPropertyChanged(nameof(CanSeek)); }
            if (ReferenceEquals(_loadCancellation, cancellation)) _loadCancellation = null;
            cancellation.Dispose();
        }
    }

    private async Task SavePlaybackAsync(MusicTrack track, int version)
    {
        try
        {
            if (version != _version) return;
            await _dbService.RecordPlayHistoryAsync(track.Id);
            if (version != _version || _disposed) return;
            await PersistPositionAsync();
            // Preserve existing production statistics endpoint; never used by offline verification.
            if (version == _version && !_disposed) _ = _apiService.RecordPlayCountAsync(track.Id);
        }
        catch (Exception ex) { LogService.Log($"Save playback state: {ex.Message}"); }
    }

    private bool CanTogglePlay() => !_disposed && CurrentTrack != null && !IsLoading;
    [RelayCommand(CanExecute = nameof(CanTogglePlay))]
    public void TogglePlay()
    {
        if (!CanTogglePlay()) return;
        try
        {
            if (_waveOut == null) { _ = PlayTrackAsync(CurrentTrack!); return; }
            if (IsPlaying) { _waveOut.Pause(); SetPlaying(false); StatusMessage = "已暂停"; }
            else
            {
                if (CurrentPosition >= TotalDuration) Seek(TimeSpan.Zero);
                _waveOut.Play(); SetPlaying(true); StatusMessage = $"正在播放 · {CurrentTrack!.Name}";
            }
        }
        catch (Exception ex) { StopPlayback(); Notify("播放失败，请检查音频设备后重试"); LogService.Log(ex.ToString()); }
    }

    public void Seek(TimeSpan position)
    {
        if (_disposed) return;
        try
        {
            if (_audioReader != null && !IsLoading)
            {
                var clamped = TimeSpan.FromSeconds(Math.Clamp(position.TotalSeconds, 0, _audioReader.TotalTime.TotalSeconds));
                _audioReader.CurrentTime = clamped;
                CurrentPosition = clamped;
                UpdateLyricIndex(clamped);
                _ = PersistPositionAsync();
            }
        }
        catch (Exception ex) { Notify("无法定位到此处，请稍后重试"); LogService.Log(ex.ToString()); }
    }

    private bool CanAdvance() => !_disposed && CurrentTrack != null && Playlist.Count > 0;

    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanAdvance))]
    public Task PlayNextAsync() => AdvanceAsync(false);
    private async Task AdvanceAsync(bool naturalEnd)
    {
        if (_disposed || Playlist.Count == 0 || CurrentTrack == null) return;
        int index = Playlist.ToList().FindIndex(t => t.Id == CurrentTrack.Id);
        if (naturalEnd && Mode == PlaybackMode.RepeatOne)
        {
            Seek(TimeSpan.Zero);
            TogglePlay();
            return;
        }
        if (naturalEnd && Mode == PlaybackMode.Sequential && index >= Playlist.Count - 1)
        { Notify("歌单已播放完毕"); return; }
        int next = (index + 1) % Playlist.Count;
        if (Mode == PlaybackMode.Shuffle && Playlist.Count > 1)
            next = (Math.Max(index, 0) + Random.Shared.Next(1, Playlist.Count)) % Playlist.Count;
        await PlayTrackAsync(Playlist[next], restart: true);
    }

    [RelayCommand(AllowConcurrentExecutions = true, CanExecute = nameof(CanAdvance))]
    public async Task PlayPreviousAsync()
    {
        if (_disposed || Playlist.Count == 0 || CurrentTrack == null) return;
        int index = Playlist.ToList().FindIndex(t => t.Id == CurrentTrack.Id);
        await PlayTrackAsync(Playlist[(index - 1 + Playlist.Count) % Playlist.Count], restart: true);
    }

    private void SetPlaying(bool playing)
    {
        IsPlaying = playing;
        if (playing) _timer.Start(); else _timer.Stop();
        PlaybackStateChanged?.Invoke(playing);
    }
    private void StopPlayback()
    {
        SetPlaying(false);
        if (_waveOut != null)
        {
            _waveOut.PlaybackStopped -= OnPlaybackStopped;
            _waveOut.Stop(); _waveOut.Dispose(); _waveOut = null;
        }
        _audioReader?.Dispose(); _audioReader = null;
        OnPropertyChanged(nameof(CanSeek));
    }
    private async void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        // NAudio callbacks may originate off the dispatcher. Ignore stale device callbacks after a switch.
        await _timer.Dispatcher.InvokeAsync(async () =>
        {
            if (!ReferenceEquals(sender, _waveOut) || _disposed) return;
            try
            {
                SetPlaying(false);
                if (e.Exception != null) { Notify("播放中断，请检查音频设备后重试"); LogService.Log(e.Exception.ToString()); return; }
                if (_audioReader != null) CurrentPosition = _audioReader.CurrentTime;
                if (TotalDuration > TimeSpan.Zero && CurrentPosition >= TotalDuration - TimeSpan.FromMilliseconds(500))
                    await AdvanceAsync(true);
            }
            catch (Exception ex) { Notify("自动切歌失败，请手动重试"); LogService.Log(ex.ToString()); }
        });
    }
    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_audioReader == null) return;
        var actualPosition = _audioReader.CurrentTime;
        if (!IsScrubbing) CurrentPosition = actualPosition;
        UpdateLyricIndex(actualPosition);
        int second = (int)actualPosition.TotalSeconds;
        if (second % 5 == 0 && second != _lastSavedSecond)
        { _lastSavedSecond = second; _ = PersistPositionAsync(); }
    }
    private Task PersistPositionAsync()
    {
        if (CurrentTrack == null) return _pendingPositionSave;
        // Snapshot on the dispatcher, serialize writes, and run SQLite work off the UI thread.
        var trackId = CurrentTrack.Id;
        var position = CurrentPosition;
        var previousSave = _pendingPositionSave;
        _pendingPositionSave = Task.Run(async () =>
        {
            try
            {
                await previousSave.ConfigureAwait(false);
                await _dbService.SaveLastPlayedStateAsync(trackId, position).ConfigureAwait(false);
            }
            catch (Exception ex) { LogService.Log($"Save position: {ex.Message}"); }
        });
        return _pendingPositionSave;
    }

    public Task FlushPositionAsync() => Task.WhenAll(_pendingPositionSave, _pendingPlaylistSave);
    private void UpdateLyricIndex(TimeSpan position)
    {
        int index = -1;
        for (int i = 0; i < CurrentLyrics.Count && position >= CurrentLyrics[i].TimeSpan; i++) index = i;
        CurrentLyricIndex = index;
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ++_version;
        _loadCancellation?.Cancel();
        if (_audioReader != null) CurrentPosition = _audioReader.CurrentTime;
        StopPlayback();
        _timer.Tick -= OnTimerTick;
        IsLoading = false;
        TogglePlayCommand.NotifyCanExecuteChanged();
        PlayNextCommand.NotifyCanExecuteChanged();
        PlayPreviousCommand.NotifyCanExecuteChanged();
        _ = PersistPositionAsync(); // The normal window exit awaits FlushPositionAsync before shutdown.
    }
}
