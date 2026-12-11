using System.Globalization;
using System.Windows;
using System.Windows.Data;
using chrelyonly_music_app_pc_net.Models;
using chrelyonly_music_app_pc_net.Services;

namespace chrelyonly_music_app_pc_net.Converters;

public class TimeSpanToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is TimeSpan ts)
        {
            return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
        }
        return "00:00";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class DoubleToTimeSpanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is TimeSpan ts)
        {
            return ts.TotalSeconds;
        }
        return 0.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double sec)
        {
            return TimeSpan.FromSeconds(sec);
        }
        return TimeSpan.Zero;
    }
}

public class FavoriteIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isFav && isFav)
        {
            return "♥";
        }
        return "♡";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class FavoriteColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isFav && isFav)
        {
            return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 107, 129));
        }
        return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(178, 190, 195));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class ActiveLyricColorConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 3 && values[0] is int currentIndex && values[1] is LyricLine currentItem && values[2] is List<LyricLine> lyrics)
        {
            if (currentIndex >= 0 && currentIndex < lyrics.Count && lyrics[currentIndex] == currentItem)
            {
                return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 107, 129)); // Cute Pink Active Text
            }
        }
        return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(99, 110, 114)); // Muted text
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class ActiveLyricFontSizeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        return 18.0; // Fixed font size to ensure stable item height and prevent scrolling jumps
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class ActiveLyricFontWeightConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 3 && values[0] is int currentIndex && values[1] is LyricLine currentItem && values[2] is List<LyricLine> lyrics)
        {
            if (currentIndex >= 0 && currentIndex < lyrics.Count && lyrics[currentIndex] == currentItem)
            {
                return FontWeights.Bold;
            }
        }
        return FontWeights.Normal;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class PlayModeToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is PlaybackMode mode)
        {
            return mode switch
            {
                PlaybackMode.Sequential => "➔",
                PlaybackMode.RepeatAll => "🔁",
                PlaybackMode.RepeatOne => "🔂",
                PlaybackMode.Shuffle => "🔀",
                _ => "🔁"
            };
        }
        return "🔁";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class PlayModeToToolTipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is PlaybackMode mode)
        {
            return mode switch
            {
                PlaybackMode.Sequential => "顺序播放",
                PlaybackMode.RepeatAll => "列表循环",
                PlaybackMode.RepeatOne => "单曲循环",
                PlaybackMode.Shuffle => "随机播放",
                _ => "循环模式"
            };
        }
        return "循环模式";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class TrackToPlayingVisibilityConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is string trackId && values[1] is MusicTrack currentPlayingTrack)
        {
            if (!string.IsNullOrEmpty(trackId) && currentPlayingTrack != null && trackId == currentPlayingTrack.Id)
            {
                return Visibility.Visible;
            }
        }
        return Visibility.Collapsed;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class TrackToPlayingBackgroundConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is string trackId && values[1] is MusicTrack currentPlayingTrack)
        {
            if (!string.IsNullOrEmpty(trackId) && currentPlayingTrack != null && trackId == currentPlayingTrack.Id)
            {
                return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(64, 255, 107, 129));
            }
        }
        return System.Windows.Media.Brushes.Transparent;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
