using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.Data;

public class DatabaseService
{
    private readonly string _dbPath;
    private readonly string _connectionString;

    public DatabaseService(string? databasePath = null)
    {
        if (databasePath is null)
        {
            var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChrelyonlyMusicApp");
            Directory.CreateDirectory(appDataDir);
            _dbPath = Path.Combine(appDataDir, "music_library.db");
        }
        else
        {
            _dbPath = Path.GetFullPath(databasePath);
            Directory.CreateDirectory(Path.GetDirectoryName(_dbPath)!);
        }
        _connectionString = $"Data Source={_dbPath}";
        InitializeDatabase();
    }

    public string GetDataFolder()
    {
        var appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChrelyonlyMusicApp");
        var storageFolder = Path.Combine(appDataDir, "MediaCache");
        Directory.CreateDirectory(storageFolder);
        return storageFolder;
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        var tableCommand = @"
            CREATE TABLE IF NOT EXISTS tracks (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                artist TEXT,
                name_lyric TEXT,
                file_url TEXT,
                cover_url TEXT,
                hash TEXT,
                play_count INTEGER DEFAULT 0,
                des TEXT,
                local_audio_path TEXT,
                local_cover_path TEXT,
                is_favorite INTEGER DEFAULT 0,
                downloaded_at TEXT,
                last_played_at TEXT
            );

            CREATE TABLE IF NOT EXISTS play_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                track_id TEXT NOT NULL,
                played_at TEXT NOT NULL,
                FOREIGN KEY(track_id) REFERENCES tracks(id)
            );

            CREATE TABLE IF NOT EXISTS app_state (
                key TEXT PRIMARY KEY,
                value TEXT
            );
        ";

        using var command = new SqliteCommand(tableCommand, connection);
        command.ExecuteNonQuery();
    }

    public async Task SaveAppStateAsync(string key, string value)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = @"
            INSERT INTO app_state (key, value) VALUES (@key, @value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
        ";

        using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> GetAppStateAsync(string key)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var sql = "SELECT value FROM app_state WHERE key = @key";
        using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@key", key);

        var result = await cmd.ExecuteScalarAsync();
        return result?.ToString();
    }

    public async Task SavePlaylistAsync(IReadOnlyCollection<MusicTrack> tracks)
    {
        var json = JsonSerializer.Serialize(tracks.Take(100));
        await SaveAppStateAsync("playback_playlist_v1", json);
    }

    public async Task<List<MusicTrack>> GetPlaylistAsync()
    {
        var json = await GetAppStateAsync("playback_playlist_v1");
        if (string.IsNullOrWhiteSpace(json)) return new List<MusicTrack>();
        try
        {
            return (JsonSerializer.Deserialize<List<MusicTrack>>(json) ?? new List<MusicTrack>())
                .Where(track => !string.IsNullOrWhiteSpace(track.Id))
                .Take(100)
                .ToList();
        }
        catch (JsonException ex)
        {
            LogService.Log($"Restore playlist: {ex.Message}");
            return new List<MusicTrack>();
        }
    }

    public async Task SaveLastPlayedStateAsync(string trackId, TimeSpan position)
    {
        await SaveAppStateAsync("last_track_id", trackId);
        await SaveAppStateAsync("last_position_seconds", position.TotalSeconds.ToString());
    }

    public async Task<(string? trackId, TimeSpan position)> GetLastPlayedStateAsync()
    {
        var trackId = await GetAppStateAsync("last_track_id");
        var posStr = await GetAppStateAsync("last_position_seconds");

        TimeSpan position = TimeSpan.Zero;
        if (double.TryParse(posStr, out double sec))
        {
            position = TimeSpan.FromSeconds(sec);
        }

        return (trackId, position);
    }

    public async Task SaveTrackAsync(MusicTrack track)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var query = @"
            INSERT INTO tracks (id, name, artist, name_lyric, file_url, cover_url, hash, play_count, des, local_audio_path, local_cover_path, is_favorite, downloaded_at, last_played_at)
            VALUES (@id, @name, @artist, @nameLyric, @fileUrl, @coverUrl, @hash, @playCount, @des, @localAudioPath, @localCoverPath, @isFavorite, @downloadedAt, @lastPlayedAt)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                artist = excluded.artist,
                name_lyric = COALESCE(NULLIF(excluded.name_lyric, ''), tracks.name_lyric),
                file_url = excluded.file_url,
                cover_url = excluded.cover_url,
                hash = excluded.hash,
                play_count = MAX(tracks.play_count, excluded.play_count),
                local_audio_path = COALESCE(excluded.local_audio_path, tracks.local_audio_path),
                local_cover_path = COALESCE(excluded.local_cover_path, tracks.local_cover_path),
                is_favorite = COALESCE(excluded.is_favorite, tracks.is_favorite),
                downloaded_at = COALESCE(excluded.downloaded_at, tracks.downloaded_at),
                last_played_at = COALESCE(excluded.last_played_at, tracks.last_played_at);
        ";

        using var cmd = new SqliteCommand(query, connection);
        cmd.Parameters.AddWithValue("@id", track.Id);
        cmd.Parameters.AddWithValue("@name", track.Name ?? string.Empty);
        cmd.Parameters.AddWithValue("@artist", track.Artist ?? string.Empty);
        cmd.Parameters.AddWithValue("@nameLyric", track.NameLyric ?? string.Empty);
        cmd.Parameters.AddWithValue("@fileUrl", track.FileUrl ?? string.Empty);
        cmd.Parameters.AddWithValue("@coverUrl", track.CoverUrl ?? string.Empty);
        cmd.Parameters.AddWithValue("@hash", track.Hash ?? string.Empty);
        cmd.Parameters.AddWithValue("@playCount", track.PlayCount);
        cmd.Parameters.AddWithValue("@des", track.Des ?? string.Empty);
        cmd.Parameters.AddWithValue("@localAudioPath", (object?)track.LocalAudioPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@localCoverPath", (object?)track.LocalCoverPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@isFavorite", track.IsFavorite ? 1 : 0);
        cmd.Parameters.AddWithValue("@downloadedAt", track.DownloadedAt?.ToString("o") ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@lastPlayedAt", track.LastPlayedAt?.ToString("o") ?? (object)DBNull.Value);

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task UpdateTrackFavoriteAsync(string trackId, bool isFavorite)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        var query = "UPDATE tracks SET is_favorite = @isFavorite WHERE id = @id";
        using var cmd = new SqliteCommand(query, connection);
        cmd.Parameters.AddWithValue("@id", trackId);
        cmd.Parameters.AddWithValue("@isFavorite", isFavorite ? 1 : 0);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task RecordPlayHistoryAsync(string trackId)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var now = DateTime.Now.ToString("o");
        var queryTrack = "UPDATE tracks SET last_played_at = @now, play_count = play_count + 1 WHERE id = @id";
        using (var cmd = new SqliteCommand(queryTrack, connection))
        {
            cmd.Parameters.AddWithValue("@id", trackId);
            cmd.Parameters.AddWithValue("@now", now);
            await cmd.ExecuteNonQueryAsync();
        }

        var queryHistory = "INSERT INTO play_history (track_id, played_at) VALUES (@trackId, @now)";
        using (var cmd = new SqliteCommand(queryHistory, connection))
        {
            cmd.Parameters.AddWithValue("@trackId", trackId);
            cmd.Parameters.AddWithValue("@now", now);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    public async Task<List<MusicTrack>> GetFavoriteTracksAsync()
    {
        return await QueryTracksAsync("SELECT * FROM tracks WHERE is_favorite = 1 ORDER BY name ASC");
    }

    public async Task<List<MusicTrack>> GetDownloadedTracksAsync()
    {
        return await QueryTracksAsync("SELECT * FROM tracks WHERE local_audio_path IS NOT NULL AND local_audio_path != '' ORDER BY downloaded_at DESC");
    }

    public async Task<List<MusicTrack>> GetPlayHistoryAsync(int limit = 50)
    {
        return await QueryTracksAsync($@"
            SELECT t.* FROM tracks t
            INNER JOIN (
                SELECT track_id, MAX(played_at) as last_play
                FROM play_history
                GROUP BY track_id
                ORDER BY last_play DESC
                LIMIT {limit}
            ) h ON t.id = h.track_id
            ORDER BY h.last_play DESC
        ");
    }

    public async Task<MusicTrack?> GetTrackByIdAsync(string id)
    {
        var list = await QueryTracksAsync("SELECT * FROM tracks WHERE id = @id", new SqliteParameter("@id", id));
        return list.FirstOrDefault();
    }

    private async Task<List<MusicTrack>> QueryTracksAsync(string sql, params SqliteParameter[] parameters)
    {
        var result = new List<MusicTrack>();
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var cmd = new SqliteCommand(sql, connection);
        if (parameters != null)
        {
            cmd.Parameters.AddRange(parameters);
        }

        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var track = new MusicTrack
            {
                Id = reader.GetString(reader.GetOrdinal("id")),
                Name = reader.GetString(reader.GetOrdinal("name")),
                Artist = reader.IsDBNull(reader.GetOrdinal("artist")) ? string.Empty : reader.GetString(reader.GetOrdinal("artist")),
                NameLyric = reader.IsDBNull(reader.GetOrdinal("name_lyric")) ? string.Empty : reader.GetString(reader.GetOrdinal("name_lyric")),
                FileUrl = reader.IsDBNull(reader.GetOrdinal("file_url")) ? string.Empty : reader.GetString(reader.GetOrdinal("file_url")),
                CoverUrl = reader.IsDBNull(reader.GetOrdinal("cover_url")) ? string.Empty : reader.GetString(reader.GetOrdinal("cover_url")),
                Hash = reader.IsDBNull(reader.GetOrdinal("hash")) ? string.Empty : reader.GetString(reader.GetOrdinal("hash")),
                PlayCount = reader.IsDBNull(reader.GetOrdinal("play_count")) ? 0 : reader.GetInt32(reader.GetOrdinal("play_count")),
                Des = reader.IsDBNull(reader.GetOrdinal("des")) ? string.Empty : reader.GetString(reader.GetOrdinal("des")),
                LocalAudioPath = reader.IsDBNull(reader.GetOrdinal("local_audio_path")) ? null : reader.GetString(reader.GetOrdinal("local_audio_path")),
                LocalCoverPath = reader.IsDBNull(reader.GetOrdinal("local_cover_path")) ? null : reader.GetString(reader.GetOrdinal("local_cover_path")),
                IsFavorite = !reader.IsDBNull(reader.GetOrdinal("is_favorite")) && reader.GetInt32(reader.GetOrdinal("is_favorite")) == 1,
                DownloadedAt = reader.IsDBNull(reader.GetOrdinal("downloaded_at")) ? null : DateTime.TryParse(reader.GetString(reader.GetOrdinal("downloaded_at")), out var dt) ? dt : null,
                LastPlayedAt = reader.IsDBNull(reader.GetOrdinal("last_played_at")) ? null : DateTime.TryParse(reader.GetString(reader.GetOrdinal("last_played_at")), out var dt2) ? dt2 : null
            };
            result.Add(track);
        }

        return result;
    }
}
