using System.Windows;
using System.Windows.Controls;

namespace chrelyonly_music_app_pc_net.Views;

public partial class LibraryView : System.Windows.Controls.UserControl
{
    public LibraryView()
    {
        InitializeComponent();
    }

    private void TabFavorites_Click(object sender, RoutedEventArgs e)
    {
        FavoritesContainer.Visibility = Visibility.Visible;
        DownloadedContainer.Visibility = Visibility.Collapsed;
        HistoryContainer.Visibility = Visibility.Collapsed;
    }

    private void TabDownloaded_Click(object sender, RoutedEventArgs e)
    {
        FavoritesContainer.Visibility = Visibility.Collapsed;
        DownloadedContainer.Visibility = Visibility.Visible;
        HistoryContainer.Visibility = Visibility.Collapsed;
    }

    private void TabHistory_Click(object sender, RoutedEventArgs e)
    {
        FavoritesContainer.Visibility = Visibility.Collapsed;
        DownloadedContainer.Visibility = Visibility.Collapsed;
        HistoryContainer.Visibility = Visibility.Visible;
    }
}
