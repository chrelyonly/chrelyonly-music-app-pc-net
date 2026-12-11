using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using chrelyonly_music_app_pc_net.Services;
using chrelyonly_music_app_pc_net.ViewModels;

namespace chrelyonly_music_app_pc_net;

public partial class MainWindow : Window
{
    private TrayIconService? _trayIconService;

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
        _trayIconService?.Dispose();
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
        _trayIconService?.MinimizeToTray();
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
        ViewSearch.Visibility = Visibility.Visible;
        ViewLibrary.Visibility = Visibility.Collapsed;
        ViewLyric.Visibility = Visibility.Collapsed;

        if (DataContext is MainViewModel vm)
        {
            vm.Navigate(NavigationPage.Search);
        }
    }

    private void NavLibrary_Click(object sender, RoutedEventArgs e)
    {
        ViewSearch.Visibility = Visibility.Collapsed;
        ViewLibrary.Visibility = Visibility.Visible;
        ViewLyric.Visibility = Visibility.Collapsed;

        if (DataContext is MainViewModel vm)
        {
            vm.Navigate(NavigationPage.Library);
        }
    }

    private void NavLyric_Click(object sender, RoutedEventArgs e)
    {
        ViewSearch.Visibility = Visibility.Collapsed;
        ViewLibrary.Visibility = Visibility.Collapsed;
        ViewLyric.Visibility = Visibility.Visible;

        if (DataContext is MainViewModel vm)
        {
            vm.Navigate(NavigationPage.Lyric);
        }
    }

    private void TrackInfo_MouseDown(object sender, MouseButtonEventArgs e)
    {
        ViewSearch.Visibility = Visibility.Collapsed;
        ViewLibrary.Visibility = Visibility.Collapsed;
        ViewLyric.Visibility = Visibility.Visible;

        if (DataContext is MainViewModel vm)
        {
            vm.Navigate(NavigationPage.Lyric);
        }
    }

    private void BtnLyricToggle_Click(object sender, RoutedEventArgs e)
    {
        if (ViewLyric.Visibility == Visibility.Visible)
        {
            ViewSearch.Visibility = Visibility.Visible;
            ViewLyric.Visibility = Visibility.Collapsed;
        }
        else
        {
            ViewSearch.Visibility = Visibility.Collapsed;
            ViewLibrary.Visibility = Visibility.Collapsed;
            ViewLyric.Visibility = Visibility.Visible;
        }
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
