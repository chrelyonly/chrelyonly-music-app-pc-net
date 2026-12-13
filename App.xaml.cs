using System.IO;
using System.Windows;

namespace chrelyonly_music_app_pc_net;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ChrelyonlyMusicApp", "startup-error.log");
            var details = "";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
                File.AppendAllText(logPath, $"{DateTime.Now:O}{Environment.NewLine}{ex}{Environment.NewLine}");
                details = $"\n错误日志：{logPath}";
            }
            catch { /* The error dialog must still appear if the log directory is unavailable. */ }
            System.Windows.MessageBox.Show($"程序启动失败，请检查运行环境或联系开发者。{details}\n\n{ex.GetBaseException().Message}",
                "莓莓音乐启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
