using System.Collections.ObjectModel;
using System.IO;

namespace chrelyonly_music_app_pc_net.Services;

public static class LogService
{
    public static ObservableCollection<string> Logs { get; } = new();

    private static readonly string LogFilePath;

    static LogService()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChrelyonlyMusicApp");
        Directory.CreateDirectory(dir);
        LogFilePath = Path.Combine(dir, "debug.log");
        Log("===== LogService Initialized =====");
    }

    public static void Log(string message)
    {
        var timeStr = DateTime.Now.ToString("HH:mm:ss.fff");
        var logLine = $"[{timeStr}] {message}";

        System.Diagnostics.Debug.WriteLine(logLine);

        try
        {
            var app = System.Windows.Application.Current;
            if (app != null && app.Dispatcher != null)
            {
                app.Dispatcher.InvokeAsync(() =>
                {
                    Logs.Add(logLine);
                    if (Logs.Count > 200) Logs.RemoveAt(0);
                });
            }
            File.AppendAllText(LogFilePath, logLine + Environment.NewLine);
        }
        catch
        {
            // Ignore file logging exceptions
        }
    }
}
