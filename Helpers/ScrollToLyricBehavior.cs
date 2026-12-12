using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ListBox = System.Windows.Controls.ListBox;
using ScrollViewer = System.Windows.Controls.ScrollViewer;
using FrameworkElement = System.Windows.FrameworkElement;
using DependencyObject = System.Windows.DependencyObject;
using Point = System.Windows.Point;
using Thickness = System.Windows.Thickness;

namespace chrelyonly_music_app_pc_net.Helpers;

public static class ScrollToLyricBehavior
{
    public static readonly DependencyProperty ActiveIndexProperty = DependencyProperty.RegisterAttached(
        "ActiveIndex", typeof(int), typeof(ScrollToLyricBehavior), new PropertyMetadata(-1, OnActiveIndexChanged));

    public static int GetActiveIndex(DependencyObject obj) => (int)obj.GetValue(ActiveIndexProperty);
    public static void SetActiveIndex(DependencyObject obj, int value) => obj.SetValue(ActiveIndexProperty, value);

    private static readonly DependencyProperty IsHookedProperty = DependencyProperty.RegisterAttached(
        "IsHooked", typeof(bool), typeof(ScrollToLyricBehavior), new PropertyMetadata(false));

    private static void OnActiveIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list) return;
        if (!(bool)list.GetValue(IsHookedProperty))
        {
            list.SetValue(IsHookedProperty, true);
            list.Loaded += (_, _) => Schedule(list);
            list.SizeChanged += (_, _) => Schedule(list);
            list.ItemContainerGenerator.StatusChanged += (_, _) => Schedule(list);
            list.PreviewMouseWheel += (_, _) => StopAnimation(list);
        }
        Schedule(list);
    }

    private static void Schedule(ListBox list) => list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => CenterActive(list)));

    private static void CenterActive(ListBox list)
    {
        int index = GetActiveIndex(list);
        if (!list.IsLoaded || index < 0 || index >= list.Items.Count) return;
        var scroll = FindScrollViewer(list);
        if (scroll == null || scroll.ViewportHeight <= 0) return;
        scroll.CanContentScroll = false;
        list.Padding = new Thickness(0, scroll.ViewportHeight / 2, 0, scroll.ViewportHeight / 2);
        var item = list.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement;
        if (item == null)
        {
            list.ScrollIntoView(list.Items[index]);
            list.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => CenterActive(list)));
            return;
        }
        try
        {
            double top = scroll.VerticalOffset + item.TransformToVisual(scroll).Transform(new Point(0, 0)).Y;
            double target = Math.Clamp(top + item.ActualHeight / 2 - scroll.ViewportHeight / 2, 0, scroll.ScrollableHeight);
            Animate(scroll, target);
        }
        catch (InvalidOperationException) { }
    }

    private static void Animate(ScrollViewer scroll, double target)
    {
        StopAnimation(scroll);
        var animation = new DoubleAnimation(scroll.VerticalOffset, target, TimeSpan.FromMilliseconds(220))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        animation.Completed += (_, _) => scroll.ScrollToVerticalOffset(target);
        scroll.BeginAnimation(ScrollViewerBehavior.VerticalOffsetProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private static void StopAnimation(ListBox list)
    {
        var scroll = FindScrollViewer(list);
        if (scroll != null) StopAnimation(scroll);
    }

    private static void StopAnimation(ScrollViewer scroll) => scroll.BeginAnimation(ScrollViewerBehavior.VerticalOffsetProperty, null);

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer viewer) return viewer;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(root, i)) is { } result) return result;
        return null;
    }

    private static class ScrollViewerBehavior
    {
        public static readonly DependencyProperty VerticalOffsetProperty = DependencyProperty.RegisterAttached(
            "VerticalOffset", typeof(double), typeof(ScrollViewerBehavior), new PropertyMetadata(0d, (d, e) =>
            {
                if (d is ScrollViewer viewer) viewer.ScrollToVerticalOffset((double)e.NewValue);
            }));
    }
}
