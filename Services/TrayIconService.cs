using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using chrelyonly_music_app_pc_net.ViewModels;

namespace chrelyonly_music_app_pc_net.Services;

public class TrayIconService
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Window _mainWindow;
    private readonly MainViewModel _mainViewModel;
    private bool _isDisposed;

    public TrayIconService(Window mainWindow, MainViewModel mainViewModel)
    {
        _mainWindow = mainWindow;
        _mainViewModel = mainViewModel;

        System.Drawing.Icon icon = SystemIcons.Application;
        try
        {
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "64x64.ico");
            if (File.Exists(iconPath))
            {
                icon = new System.Drawing.Icon(iconPath);
            }
        }
        catch (Exception ex)
        {
            LogService.Log($"TrayIcon loading error: {ex.Message}");
        }

        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "莓莓音乐修仙版",
            Visible = true
        };

        _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();

        InitializeContextMenu();
    }

    private void InitializeContextMenu()
    {
        var contextMenu = new ContextMenuStrip();

        var headerItem = new ToolStripMenuItem("莓莓音乐修仙版") { Enabled = false };
        contextMenu.Items.Add(headerItem);
        contextMenu.Items.Add(new ToolStripSeparator());

        var showItem = new ToolStripMenuItem("显示主界面", null, (s, e) => ShowMainWindow());
        contextMenu.Items.Add(showItem);

        var playPauseItem = new ToolStripMenuItem("⏯ 播放 / 暂停", null, (s, e) =>
        {
            _mainViewModel.Player.TogglePlay();
        });
        contextMenu.Items.Add(playPauseItem);

        var nextItem = new ToolStripMenuItem("⏭ 下一首", null, async (s, e) =>
        {
            await _mainViewModel.Player.PlayNextAsync();
        });
        contextMenu.Items.Add(nextItem);

        contextMenu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("✕ 退出程序", null, (s, e) =>
        {
            // Closing the real window runs its asynchronous save-and-dispose exit flow.
            _mainWindow.Close();
        });
        contextMenu.Items.Add(exitItem);

        _notifyIcon.ContextMenuStrip = contextMenu;
    }

    public void ShowMainWindow()
    {
        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    public void MinimizeToTray()
    {
        _mainWindow.Hide();
        _notifyIcon.ShowBalloonTip(2000, "莓莓音乐修仙版", "已最小化至系统托盘，双击图标恢复界面。", ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        catch { }
    }
}
