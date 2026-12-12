using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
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

    private void WindowHeader_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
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
        if (sender is System.Windows.Controls.Slider slider && slider.ActualWidth > 0)
        {
            var point = e.GetPosition(slider);
            var ratio = Math.Clamp(point.X / slider.ActualWidth, 0.0, 1.0);
            var newValue = ratio * slider.Maximum;
            slider.Value = newValue;

            if (DataContext is MainViewModel vm)
            {
                vm.Player.Seek(TimeSpan.FromSeconds(newValue));
            }
        }
    }

    private void ProgressSlider_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (sender is System.Windows.Controls.Slider slider)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.Player.Seek(TimeSpan.FromSeconds(slider.Value));
            }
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
