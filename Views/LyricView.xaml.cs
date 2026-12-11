using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.ViewModels;

namespace chrelyonly_music_app_pc_net.Views;

public partial class LyricView : System.Windows.Controls.UserControl
{
    public LyricView()
    {
        InitializeComponent();
    }

    private void LyricListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var dep = (DependencyObject)e.OriginalSource;
        while (dep != null && dep != LyricListBox && dep is not ListBoxItem)
        {
            dep = System.Windows.Media.VisualTreeHelper.GetParent(dep);
        }

        if (dep is ListBoxItem item && item.DataContext is LyricLine line)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.Player.Seek(line.TimeSpan);
            }
        }
    }
}
