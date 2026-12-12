using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WpfListBox = System.Windows.Controls.ListBox;
using Point = System.Windows.Point;

namespace chrelyonly_music_app_pc_net.Helpers;

/// <summary>Centers the active lyric using its measured position in the scroll content.</summary>
public static class ScrollToLyricBehavior
{
    private static readonly DependencyProperty AnimatedVerticalOffsetProperty = DependencyProperty.RegisterAttached(
        "AnimatedVerticalOffset", typeof(double), typeof(ScrollToLyricBehavior),
        new PropertyMetadata(0d, (d, e) =>
        {
            if (d is ScrollViewer viewer) viewer.ScrollToVerticalOffset((double)e.NewValue);
        }));

    public static readonly DependencyProperty ActiveIndexProperty = DependencyProperty.RegisterAttached(
        "ActiveIndex", typeof(int), typeof(ScrollToLyricBehavior), new PropertyMetadata(-1, OnActiveIndexChanged));
    private static readonly DependencyProperty IsHookedProperty = DependencyProperty.RegisterAttached(
        "IsHooked", typeof(bool), typeof(ScrollToLyricBehavior), new PropertyMetadata(false));
    private static readonly DependencyProperty PendingOperationProperty = DependencyProperty.RegisterAttached(
        "PendingOperation", typeof(DispatcherOperation), typeof(ScrollToLyricBehavior));

    public static int GetActiveIndex(DependencyObject element) => (int)element.GetValue(ActiveIndexProperty);
    public static void SetActiveIndex(DependencyObject element, int value) => element.SetValue(ActiveIndexProperty, value);

    private static void OnActiveIndexChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not WpfListBox list) return;
        if (!(bool)list.GetValue(IsHookedProperty))
        {
            list.SetValue(IsHookedProperty, true);
            list.Loaded += (_, _) => ScheduleCenter(list);
            list.Unloaded += (_, _) => { CancelPending(list); StopScrollAnimation(list); };
            list.SizeChanged += (_, _) => ScheduleCenter(list);
            list.IsVisibleChanged += (_, e) =>
            {
                if (list.IsVisible) ScheduleCenter(list);
                else { CancelPending(list); StopScrollAnimation(list); }
            };
            list.ItemContainerGenerator.ItemsChanged += (_, _) => ScheduleCenter(list);
            list.PreviewMouseWheel += (_, _) => { CancelPending(list); StopScrollAnimation(list); };
        }
        ScheduleCenter(list);
    }

    private static void ScheduleCenter(WpfListBox list)
    {
        if (!list.IsLoaded || !list.IsVisible) return;
        CancelPending(list);
        var operation = list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => CenterActiveLine(list)));
        list.SetValue(PendingOperationProperty, operation);
    }

    private static void CancelPending(WpfListBox list)
    {
        if (list.GetValue(PendingOperationProperty) is DispatcherOperation operation &&
            operation.Status == DispatcherOperationStatus.Pending)
            operation.Abort();
        list.ClearValue(PendingOperationProperty);
    }

    private static void CenterActiveLine(WpfListBox list)
    {
        list.ClearValue(PendingOperationProperty);
        var index = GetActiveIndex(list);
        if (!list.IsLoaded || !list.IsVisible || index < 0 || index >= list.Items.Count) return;
        var scroll = FindVisualChild<ScrollViewer>(list);
        var host = FindItemsHost(list);
        if (scroll is null || host is null || scroll.ViewportHeight <= 0) return;

        // Keep the full viewport; WPF forwards ListBox.Padding into its default template.
        var spacer = scroll.ViewportHeight / 2;
        var margin = host.Margin;
        if (Math.Abs(margin.Top - spacer) > 0.5 || Math.Abs(margin.Bottom - spacer) > 0.5)
        {
            host.Margin = new Thickness(margin.Left, spacer, margin.Right, spacer);
            list.UpdateLayout();
        }

        if (list.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem item) return;
        var position = item.TransformToAncestor(host).Transform(new Point(0, 0)).Y + host.Margin.Top;
        var targetOffset = Math.Clamp(position + item.ActualHeight / 2 - scroll.ViewportHeight / 2,
            0, scroll.ScrollableHeight);
        AnimateScrollTo(scroll, targetOffset);
    }

    private static void AnimateScrollTo(ScrollViewer scroll, double target)
    {
        StopScrollAnimation(scroll);
        var current = scroll.VerticalOffset;
        scroll.SetValue(AnimatedVerticalOffsetProperty, current);
        var animation = new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        animation.Completed += (_, _) =>
        {
            scroll.BeginAnimation(AnimatedVerticalOffsetProperty, null);
            scroll.SetValue(AnimatedVerticalOffsetProperty, target);
            scroll.ScrollToVerticalOffset(target);
        };
        scroll.BeginAnimation(AnimatedVerticalOffsetProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private static void StopScrollAnimation(WpfListBox list)
    {
        if (FindVisualChild<ScrollViewer>(list) is { } scroll) StopScrollAnimation(scroll);
    }

    private static void StopScrollAnimation(ScrollViewer scroll)
    {
        var current = scroll.VerticalOffset;
        scroll.BeginAnimation(AnimatedVerticalOffsetProperty, null);
        scroll.SetValue(AnimatedVerticalOffsetProperty, current);
        scroll.ScrollToVerticalOffset(current);
    }

    private static StackPanel? FindItemsHost(DependencyObject root)
    {
        if (root is StackPanel panel && panel.IsItemsHost) return panel;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindItemsHost(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindVisualChild<T>(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }
}
