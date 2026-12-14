using System.Collections.ObjectModel;
using System.IO;

namespace chrelyonly_music_app_pc_net.Services;

public static class LogService
{
    public static ObservableCollection<string> Logs { get; } = new();

    static LogService() => Log("===== LogService Initialized =====");

    public static void Log(string message)
    {
        var timeStr = DateTime.Now.ToString("HH:mm:ss.fff");
        var logLine = $"[{timeStr}] {message}";
        System.Diagnostics.Debug.WriteLine(logLine);

        try
        {
            var app = System.Windows.Application.Current;
            if (app?.Dispatcher is { } dispatcher)
            {
                dispatcher.InvokeAsync(() =>
                {
                    Logs.Add(logLine);
                    if (Logs.Count > 200) Logs.RemoveAt(0);
                });
            }
        }
        catch { /* Diagnostic UI must never break logging. */ }

        try
        {
            Directory.CreateDirectory(AppPaths.LogsDirectory);
            File.AppendAllText(AppPaths.DebugLogPath, logLine + Environment.NewLine);
        }
        catch { /* Portable folder may be read-only; logging is best effort. */ }
    }
}
