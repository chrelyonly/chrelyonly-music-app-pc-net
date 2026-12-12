using System.Windows;

namespace chrelyonly_music_app_pc_net.Views;

public partial class LibraryView : System.Windows.Controls.UserControl
{
    public LibraryView()
    {
        InitializeComponent();
    }

    private void TabFavorites_Click(object sender, RoutedEventArgs e) { if (DataContext is ViewModels.LibraryViewModel vm) vm.SelectedTabIndex = 0; }
    private void TabDownloaded_Click(object sender, RoutedEventArgs e) { if (DataContext is ViewModels.LibraryViewModel vm) vm.SelectedTabIndex = 1; }
    private void TabHistory_Click(object sender, RoutedEventArgs e) { if (DataContext is ViewModels.LibraryViewModel vm) vm.SelectedTabIndex = 2; }
}
