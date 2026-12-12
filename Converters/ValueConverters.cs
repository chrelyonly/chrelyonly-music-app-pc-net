using System.Globalization;
using System.Windows;
using System.Windows.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.Converters;

public class NullVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => System.Windows.Data.Binding.DoNothing;
}

public class NotNullVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => System.Windows.Data.Binding.DoNothing;
}

public class PageEqualsConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => v?.ToString() == p?.ToString();

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => System.Windows.Data.Binding.DoNothing;
}

public class CountToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
        => value is int n && n > 0 ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class IndexEqualsConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => int.TryParse(p?.ToString(), out var i) && v is int n && n == i;

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => System.Windows.Data.Binding.DoNothing;
}

public class IndexToVisibilityConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => int.TryParse(p?.ToString(), out var i) && v is int n && n == i
            ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => System.Windows.Data.Binding.DoNothing;
}

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c) => v is not true;

    public object ConvertBack(object v, Type t, object p, CultureInfo c) => v is not true;
}

public class TimeSpanToStringConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => v is TimeSpan ts ? $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}" : "00:00";

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class DoubleToTimeSpanConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => v is TimeSpan ts ? ts.TotalSeconds : 0.0;

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => v is double sec ? TimeSpan.FromSeconds(sec) : TimeSpan.Zero;
}

public class FavoriteIconConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c) => v is true ? "♥" : "♡";

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class FavoriteColorConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => new System.Windows.Media.SolidColorBrush(v is true
            ? System.Windows.Media.Color.FromRgb(255, 107, 129)
            : System.Windows.Media.Color.FromRgb(178, 190, 195));

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class ActiveLyricColorConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length >= 3 && v[0] is int i && v[1] is LyricLine line
            && v[2] is List<LyricLine> lyrics && i >= 0 && i < lyrics.Count && lyrics[i] == line
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 107, 129))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(99, 110, 114));

    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class ActiveLyricFontSizeConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c) => 18.0;

    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class ActiveLyricFontWeightConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length >= 3 && v[0] is int i && v[1] is LyricLine line
            && v[2] is List<LyricLine> lyrics && i >= 0 && i < lyrics.Count && lyrics[i] == line
            ? FontWeights.Bold : FontWeights.Normal;

    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class PlayModeToIconConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => v is PlaybackMode m ? m switch
        {
            PlaybackMode.Sequential => "➔",
            PlaybackMode.RepeatAll => "↻",
            PlaybackMode.RepeatOne => "1↻",
            PlaybackMode.Shuffle => "⤨",
            _ => "↻"
        } : "↻";

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class PlayModeToToolTipConverter : IValueConverter
{
    public object Convert(object v, Type t, object p, CultureInfo c)
        => v is PlaybackMode m ? m switch
        {
            PlaybackMode.Sequential => "顺序播放",
            PlaybackMode.RepeatAll => "列表循环",
            PlaybackMode.RepeatOne => "单曲循环",
            PlaybackMode.Shuffle => "随机播放",
            _ => "循环模式"
        } : "循环模式";

    public object ConvertBack(object v, Type t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class TrackToPlayingVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length >= 2 && v[0] is string id && v[1] is MusicTrack cur && id == cur.Id
            ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c)
        => throw new NotImplementedException();
}

public class TrackToPlayingBackgroundConverter : IMultiValueConverter
{
    public object Convert(object[] v, Type t, object p, CultureInfo c)
        => v.Length >= 2 && v[0] is string id && v[1] is MusicTrack cur && id == cur.Id
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 255, 107, 129))
            : System.Windows.Media.Brushes.Transparent;

    public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c)
        => throw new NotImplementedException();
}
