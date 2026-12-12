using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using chrelyonly_music_app_pc_net.Services;
using chrelyonly_music_app_pc_net.ViewModels;

namespace chrelyonly_music_app_pc_net;

public partial class MainWindow : Window
{
    private TrayIconService? _trayIconService;
    private bool _exitStarted;
    private bool _exitReady;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            _trayIconService = new TrayIconService(this, vm);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_exitReady)
        {
            _trayIconService?.Dispose();
            return;
        }

        // Keep the dispatcher alive while saving; repeated close requests share this exit.
        e.Cancel = true;
        if (_exitStarted) return;
        _exitStarted = true;
        IsEnabled = false;
        if (DataContext is MainViewModel vm) vm.Player.Dispose(); // Stop audio synchronously.
        Dispatcher.BeginInvoke(new Action(async () => await FinishExitAsync()));
    }

    private async Task FinishExitAsync()
    {
        try
        {
            if (DataContext is MainViewModel vm)
            {
                vm.UserVM.Dispose();
                vm.ApiService.Dispose();
                await vm.Player.FlushPositionAsync();
            }
        }
        catch (Exception ex)
        {
            LogService.Log($"Exit cleanup: {ex}");
        }
        finally
        {
            _exitReady = true;
            _trayIconService?.Dispose();
            Close();
            System.Windows.Application.Current.Shutdown();
        }
    }

    private bool _isScrubbing;

    private void WindowFrame_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var maximized = WindowState == WindowState.Maximized;
        WindowFrame.CornerRadius = maximized ? new CornerRadius(0) : new CornerRadius(24);
        if (WindowFrame.Child is FrameworkElement root) root.Clip = maximized ? null : new RectangleGeometry(new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight), 24, 24);
        MaximizeGlyph.Data = Geometry.Parse(maximized ? "M5,3 H13 V11 H5 Z M3,5 V13 H11" : "M3,3 H13 V13 H3 Z");
        MaximizeButton.ToolTip = maximized ? "还原" : "最大化";
        MaximizeButton.SetValue(AutomationProperties.NameProperty, maximized ? "还原" : "最大化");
        UpdateDwmCorners();
    }

    private void UpdateDwmCorners()
    {
        try
        {
            int preference = WindowState == WindowState.Maximized ? 1 : 2;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref preference, sizeof(int));
        }
        catch { /* DWM corner preferences are optional on older Windows versions. */ }
    }

    [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    private void WindowHeader_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
        {
            BtnMaximize_Click(sender, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left && e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void BtnMaximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        _trayIconService?.MinimizeToTray();
    }

    private void NavSearch_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Navigate(NavigationPage.Search);
    }

    private void NavLibrary_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Navigate(NavigationPage.Library);
    }

    private void NavLyric_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Navigate(NavigationPage.Lyric);
    }

    private void NavUser_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Navigate(NavigationPage.User);
    }

    private void TrackInfo_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel vm) vm.Navigate(NavigationPage.Lyric);
    }

    private void BtnLyricToggle_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.Navigate(vm.CurrentPage == NavigationPage.Lyric ? NavigationPage.Search : NavigationPage.Lyric);
    }

    private void ProgressSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Slider slider || slider.ActualWidth <= 0) return;
        _isScrubbing = true;
        if (DataContext is MainViewModel vm) vm.Player.IsScrubbing = true;
        var point = e.GetPosition(slider);
        slider.Value = Math.Clamp(point.X / slider.ActualWidth, 0.0, 1.0) * slider.Maximum;
    }

    private void ProgressSlider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Slider slider && _isScrubbing && Mouse.Captured is not Thumb)
        {
            _isScrubbing = false;
            if (DataContext is MainViewModel vm)
            {
                vm.Player.Seek(TimeSpan.FromSeconds(slider.Value));
                vm.Player.IsScrubbing = false;
            }
        }
    }

    private void ProgressSlider_DragStarted(object sender, DragStartedEventArgs e)
    {
        _isScrubbing = true;
        if (DataContext is MainViewModel vm) vm.Player.IsScrubbing = true;
    }

    private void ProgressSlider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isScrubbing = false;
        if (DataContext is MainViewModel vm && sender is Slider slider)
        {
            vm.Player.Seek(TimeSpan.FromSeconds(slider.Value));
            vm.Player.IsScrubbing = false;
        }
    }

    private void VolumeSlider_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.Slider slider && slider.ActualHeight > 0)
        {
            var point = e.GetPosition(slider);
            var ratio = 1.0 - Math.Clamp(point.Y / slider.ActualHeight, 0.0, 1.0);
            var newValue = ratio * (slider.Maximum - slider.Minimum) + slider.Minimum;
            slider.Value = newValue;

            if (DataContext is MainViewModel vm)
            {
                vm.Player.Volume = newValue;
            }
        }
    }
}
