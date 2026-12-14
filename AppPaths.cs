using System.IO;

namespace chrelyonly_music_app_pc_net;

/// <summary>Portable locations rooted at the directory containing the executable.</summary>
public static class AppPaths
{
    public static string BaseDirectory { get; } = AppContext.BaseDirectory;
    public static string DataDirectory => Path.Combine(BaseDirectory, "Data");
    public static string DatabasePath => Path.Combine(DataDirectory, "music_library.db");
    public static string MediaCacheDirectory => Path.Combine(DataDirectory, "MediaCache");
    public static string LogsDirectory => Path.Combine(DataDirectory, "Logs");
    public static string DebugLogPath => Path.Combine(LogsDirectory, "debug.log");
    public static string StartupErrorLogPath => Path.Combine(LogsDirectory, "startup-error.log");

    public static string GetMediaCacheDirectory(string? databasePath = null)
    {
        var directory = databasePath is null
            ? MediaCacheDirectory
            : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "MediaCache");
        Directory.CreateDirectory(directory);
        return directory;
    }

    /// <summary>Stores managed cache assets as portable paths, never as machine-specific absolute paths.</summary>
    public static string? ToStoredMediaPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var normalized = path.Replace('\\', '/');
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var cacheIndex = Array.FindLastIndex(parts, part =>
            string.Equals(part, "MediaCache", StringComparison.OrdinalIgnoreCase));
        if (cacheIndex < 0 || cacheIndex + 2 != parts.Length) return null;
        var fileName = parts[^1];
        return Path.Combine("MediaCache", fileName);
    }


    /// <summary>Resolves portable paths and remaps legacy absolute MediaCache paths into the current folder.</summary>
    public static string? ResolveMediaPath(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return null;
        var normalized = storedPath.Replace('\\', '/');
        var parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var cacheIndex = Array.FindLastIndex(parts, p => string.Equals(p, "MediaCache", StringComparison.OrdinalIgnoreCase));
        if (!Path.IsPathRooted(storedPath) && cacheIndex == 0 && parts.Length == 2)
            return Path.Combine(MediaCacheDirectory, parts[1]);
        if (Path.IsPathRooted(storedPath) && cacheIndex >= 0 && cacheIndex + 2 == parts.Length)
            return Path.Combine(MediaCacheDirectory, parts[^1]);
        return null; // Never fall back to external or stale absolute cache locations.
    }
}
