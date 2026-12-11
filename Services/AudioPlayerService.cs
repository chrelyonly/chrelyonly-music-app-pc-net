using System.IO;
using System.Windows.Threading;
using NAudio.Wave;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using chrelyonly_music_app_pc_net.Data;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public enum PlaybackMode
{
    Sequential,
    RepeatAll,
    RepeatOne,
    Shuffle
}

public partial class AudioPlayerService : ObservableObject
{
    private IWavePlayer? _waveOut;
    private WaveStream? _audioReader;

    private readonly DispatcherTimer _timer = new();
    private readonly MusicApiService _apiService;
    private readonly DatabaseService _dbService;

    [ObservableProperty]
    private MusicTrack? _currentTrack;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private TimeSpan _currentPosition = TimeSpan.Zero;

    [ObservableProperty]
    private TimeSpan _totalDuration = TimeSpan.Zero;

    [ObservableProperty]
    private double _volume = 0.8;

    [ObservableProperty]
    private PlaybackMode _mode = PlaybackMode.RepeatAll;

    [ObservableProperty]
    private List<LyricLine> _currentLyrics = new();

    [ObservableProperty]
    private int _currentLyricIndex = -1;

    [ObservableProperty]
    private bool _isLoading;

    public List<MusicTrack> Playlist { get; set; } = new();

    public event Action<MusicTrack?>? TrackChanged;
    public event Action<bool>? PlaybackStateChanged;

    public AudioPlayerService(MusicApiService apiService, DatabaseService dbService)
    {
        _apiService = apiService;
        _dbService = dbService;

        _timer.Interval = TimeSpan.FromMilliseconds(200);
        _timer.Tick += OnTimerTick;

        LogService.Log("AudioPlayerService (NAudio) initialized.");
    }

    partial void OnVolumeChanged(double value)
    {
        if (_waveOut != null)
        {
            _waveOut.Volume = (float)Math.Clamp(value, 0.0, 1.0);
        }
    }

    public async Task PlayTrackAsync(MusicTrack track, List<MusicTrack>? playlist = null)
    {
        if (playlist != null && playlist.Count > 0)
        {
            Playlist = playlist.ToList();
        }

        if (CurrentTrack?.Id == track.Id && IsPlaying)
        {
            LogService.Log($"Track {track.Name} is already playing.");
            return;
        }

        IsLoading = true;
        CurrentTrack = track;
        TrackChanged?.Invoke(track);

        LogService.Log($"Preparing to play track: {track.Name} - {track.Artist} (ID: {track.Id})");

        // Record history & stats
        _ = _dbService.RecordPlayHistoryAsync(track.Id);
        _ = _apiService.RecordPlayCountAsync(track.Id);
        _ = _dbService.SaveLastPlayedStateAsync(track.Id, TimeSpan.Zero);

        // Parse lyrics
        CurrentLyrics = LyricParser.Parse(track.NameLyric);
        CurrentLyricIndex = -1;
        LogService.Log($"Parsed {CurrentLyrics.Count} lyric lines.");

        // Check or download audio
        string? audioPath = await _apiService.DownloadOrGetAudioAsync(track);

        string targetSource;
        if (!string.IsNullOrEmpty(audioPath) && File.Exists(audioPath))
        {
            targetSource = audioPath;
            LogService.Log($"Using downloaded local MP3 file: {audioPath}");
        }
        else
        {
            targetSource = track.FullAudioUrl;
            LogService.Log($"Using online streaming URL: {targetSource}");
        }

        // Cache cover in background
        _ = _apiService.CacheCoverImageAsync(track);

        StopPlayback();

        try
        {
            _waveOut = new WaveOutEvent();

            if (File.Exists(targetSource))
            {
                _audioReader = new AudioFileReader(targetSource);
            }
            else
            {
                _audioReader = new MediaFoundationReader(targetSource);
            }

            _waveOut.Init(_audioReader);
            _waveOut.Volume = (float)Math.Clamp(Volume, 0.0, 1.0);
            _waveOut.PlaybackStopped += OnPlaybackStopped;

            TotalDuration = _audioReader.TotalTime;
            _waveOut.Play();
            IsPlaying = true;
            _timer.Start();

            PlaybackStateChanged?.Invoke(true);
            LogService.Log($"Playback started successfully. Total duration: {TotalDuration:mm\\:ss}");
        }
        catch (Exception ex)
        {
            LogService.Log($"NAudio playback error on primary source: {ex.Message}");

            // Fallback: If streaming failed, force download to disk cache and attempt playing local file
            if (!File.Exists(targetSource))
            {
                LogService.Log("Attempting emergency download to local disk cache...");
                var cachedPath = await _apiService.DownloadOrGetAudioAsync(track);
                if (!string.IsNullOrEmpty(cachedPath) && File.Exists(cachedPath))
                {
                    try
                    {
                        StopPlayback();
                        _waveOut = new WaveOutEvent();
                        _audioReader = new AudioFileReader(cachedPath);
                        _waveOut.Init(_audioReader);
                        _waveOut.Volume = (float)Math.Clamp(Volume, 0.0, 1.0);
                        _waveOut.PlaybackStopped += OnPlaybackStopped;

                        TotalDuration = _audioReader.TotalTime;
                        _waveOut.Play();
                        IsPlaying = true;
                        _timer.Start();
                        PlaybackStateChanged?.Invoke(true);
                        LogService.Log($"Emergency downloaded file playback succeeded: {cachedPath}");
                    }
                    catch (Exception fallbackEx)
                    {
                        LogService.Log($"Fallback playback error: {fallbackEx.Message}");
                    }
                }
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void TogglePlay()
    {
        if (CurrentTrack == null) return;

        if (IsPlaying)
        {
            _waveOut?.Pause();
            IsPlaying = false;
            _timer.Stop();
            LogService.Log("Playback paused.");
        }
        else
        {
            if (_waveOut == null && CurrentTrack != null)
            {
                _ = PlayTrackAsync(CurrentTrack);
                return;
            }
            _waveOut?.Play();
            IsPlaying = true;
            _timer.Start();
            LogService.Log("Playback resumed.");
        }
        PlaybackStateChanged?.Invoke(IsPlaying);
    }

    public void Seek(TimeSpan position)
    {
        if (_audioReader != null && _audioReader.TotalTime > TimeSpan.Zero)
        {
            var clamped = position < TimeSpan.Zero ? TimeSpan.Zero : (position > _audioReader.TotalTime ? _audioReader.TotalTime : position);
            _audioReader.CurrentTime = clamped;
            CurrentPosition = clamped;
            UpdateLyricIndex(clamped);
            LogService.Log($"Seeked to: {clamped:mm\\:ss}");

            if (CurrentTrack != null)
            {
                _ = _dbService.SaveLastPlayedStateAsync(CurrentTrack.Id, CurrentPosition);
            }
        }
        else if (CurrentTrack != null)
        {
            CurrentPosition = position;
        }
    }

    [RelayCommand]
    public async Task PlayNextAsync()
    {
        if (Playlist.Count == 0 || CurrentTrack == null) return;

        int currentIndex = Playlist.FindIndex(t => t.Id == CurrentTrack.Id);
        int nextIndex = 0;

        switch (Mode)
        {
            case PlaybackMode.Shuffle:
                var rand = new Random();
                nextIndex = rand.Next(0, Playlist.Count);
                break;
            case PlaybackMode.RepeatOne:
                Seek(TimeSpan.Zero);
                _waveOut?.Play();
                IsPlaying = true;
                return;
            case PlaybackMode.Sequential:
            case PlaybackMode.RepeatAll:
            default:
                nextIndex = (currentIndex + 1) % Playlist.Count;
                break;
        }

        if (nextIndex >= 0 && nextIndex < Playlist.Count)
        {
            await PlayTrackAsync(Playlist[nextIndex]);
        }
    }

    [RelayCommand]
    public async Task PlayPreviousAsync()
    {
        if (Playlist.Count == 0 || CurrentTrack == null) return;

        int currentIndex = Playlist.FindIndex(t => t.Id == CurrentTrack.Id);
        int prevIndex = (currentIndex - 1 + Playlist.Count) % Playlist.Count;

        if (prevIndex >= 0 && prevIndex < Playlist.Count)
        {
            await PlayTrackAsync(Playlist[prevIndex]);
        }
    }

    private void StopPlayback()
    {
        _timer.Stop();
        if (_waveOut != null)
        {
            _waveOut.PlaybackStopped -= OnPlaybackStopped;
            _waveOut.Stop();
            _waveOut.Dispose();
            _waveOut = null;
        }
        if (_audioReader != null)
        {
            _audioReader.Dispose();
            _audioReader = null;
        }
    }

    private async void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            LogService.Log($"NAudio PlaybackStopped error: {e.Exception.Message}");
        }

        IsPlaying = false;
        _timer.Stop();

        if (Mode == PlaybackMode.RepeatOne && CurrentTrack != null)
        {
            Seek(TimeSpan.Zero);
            _waveOut?.Play();
            IsPlaying = true;
            _timer.Start();
        }
        else if (CurrentPosition >= TotalDuration - TimeSpan.FromSeconds(1))
        {
            LogService.Log("Track reached end. Playing next track...");
            await PlayNextAsync();
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_audioReader != null)
        {
            CurrentPosition = _audioReader.CurrentTime;
            TotalDuration = _audioReader.TotalTime;
            UpdateLyricIndex(CurrentPosition);

            if (CurrentTrack != null && Math.Abs((int)CurrentPosition.TotalSeconds % 5) == 0)
            {
                _ = _dbService.SaveLastPlayedStateAsync(CurrentTrack.Id, CurrentPosition);
            }
        }
    }

    private void UpdateLyricIndex(TimeSpan position)
    {
        if (CurrentLyrics == null || CurrentLyrics.Count == 0)
        {
            CurrentLyricIndex = -1;
            return;
        }

        int index = -1;
        for (int i = 0; i < CurrentLyrics.Count; i++)
        {
            if (position >= CurrentLyrics[i].TimeSpan)
            {
                index = i;
            }
            else
            {
                break;
            }
        }

        CurrentLyricIndex = index;
    }
}
