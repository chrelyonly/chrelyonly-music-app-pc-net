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
    private System.Drawing.Icon? _ownedIcon;

    public TrayIconService(Window mainWindow, MainViewModel mainViewModel)
    {
        _mainWindow = mainWindow;
        _mainViewModel = mainViewModel;

        System.Drawing.Icon icon = SystemIcons.Application;
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/64x64.ico", UriKind.Absolute));
            if (resource != null)
            {
                using var stream = resource.Stream;
                using var embeddedIcon = new System.Drawing.Icon(stream);
                _ownedIcon = (System.Drawing.Icon)embeddedIcon.Clone();
                icon = _ownedIcon;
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
        var contextMenu = new ContextMenuStrip
        {
            Renderer = new StrawberryMenuRenderer(),
            ShowImageMargin = true,
            ShowCheckMargin = false,
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Padding(5),
            BackColor = Color.FromArgb(255, 255, 253, 251),
            ForeColor = Color.FromArgb(255, 54, 47, 50)
        };
        var headerItem = new ToolStripMenuItem("莓莓音乐修仙版") { Enabled = false, Font = new Font("Segoe UI Semibold", 10f) };
        contextMenu.Items.Add(headerItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(new ToolStripMenuItem("显示主界面", null, (_, _) => ShowMainWindow()) { Image = CreateMenuGlyph("▣") });
        var playPauseItem = new ToolStripMenuItem("播放", null, (_, _) => _mainViewModel.Player.TogglePlay()) { Image = CreateMenuGlyph("▶") };
        var previousItem = new ToolStripMenuItem("上一首", null, async (_, _) => await _mainViewModel.Player.PlayPreviousAsync()) { Image = CreateMenuGlyph("◀") };
        var nextItem = new ToolStripMenuItem("下一首", null, async (_, _) => await _mainViewModel.Player.PlayNextAsync()) { Image = CreateMenuGlyph("▶") };
        contextMenu.Items.Add(playPauseItem);
        contextMenu.Items.Add(previousItem);
        contextMenu.Items.Add(nextItem);
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(new ToolStripMenuItem("退出程序", null, (_, _) => _mainWindow.Close()) { Image = CreateMenuGlyph("×") });
        contextMenu.Opening += (_, _) =>
        {
            playPauseItem.Text = _mainViewModel.Player.IsPlaying ? "暂停" : "播放";
            previousItem.Enabled = _mainViewModel.Player.CurrentTrack != null && !_mainViewModel.Player.IsLoading;
            nextItem.Enabled = _mainViewModel.Player.CurrentTrack != null && !_mainViewModel.Player.IsLoading;
        };
        _notifyIcon.ContextMenuStrip = contextMenu;
    }

    private static Bitmap CreateMenuGlyph(string glyph)
    {
        var bitmap = new Bitmap(18, 18);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        using var font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(Color.FromArgb(255, 232, 91, 118));
        graphics.DrawString(glyph, font, brush, 1, 1);
        return bitmap;
    }

    private sealed class StrawberryMenuRenderer : ToolStripProfessionalRenderer
    {
        public StrawberryMenuRenderer() : base(new StrawberryColorTable()) { RoundedEdges = true; }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Color.FromArgb(255, 239, 224, 224));
            e.Graphics.DrawRectangle(pen, new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1));
        }
    }

    private sealed class StrawberryColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(255, 255, 253, 251);
        public override Color MenuBorder => Color.FromArgb(255, 239, 224, 224);
        public override Color MenuItemSelected => Color.FromArgb(255, 255, 236, 239);
        public override Color MenuItemBorder => Color.FromArgb(255, 255, 236, 239);
        public override Color SeparatorDark => Color.FromArgb(255, 239, 224, 224);
        public override Color SeparatorLight => Color.FromArgb(255, 255, 255, 255);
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
            _ownedIcon?.Dispose();
            _ownedIcon = null;
        }
        catch { }
    }
}
