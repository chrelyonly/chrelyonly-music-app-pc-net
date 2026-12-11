using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace chrelyonly_music_app_pc_net.Helpers;

public static class ScrollToLyricBehavior
{
    public static readonly DependencyProperty ActiveIndexProperty =
        DependencyProperty.RegisterAttached(
            "ActiveIndex",
            typeof(int),
            typeof(ScrollToLyricBehavior),
            new PropertyMetadata(-1, OnActiveIndexChanged));

    public static int GetActiveIndex(DependencyObject obj)
    {
        return (int)obj.GetValue(ActiveIndexProperty);
    }

    public static void SetActiveIndex(DependencyObject obj, int value)
    {
        obj.SetValue(ActiveIndexProperty, value);
    }

    private static void OnActiveIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is System.Windows.Controls.ListBox listBox && e.NewValue is int index && index >= 0 && index < listBox.Items.Count)
        {
            listBox.Dispatcher.BeginInvoke(() =>
            {
                var scrollViewer = GetScrollViewer(listBox);
                if (scrollViewer == null) return;

                var container = listBox.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement;
                if (container != null)
                {
                    try
                    {
                        var transform = container.TransformToVisual(scrollViewer);
                        var positionInScrollViewer = transform.Transform(new System.Windows.Point(0, 0));
                        var currentScrollOffset = scrollViewer.VerticalOffset;

                        var itemTopInContent = currentScrollOffset + positionInScrollViewer.Y;
                        var itemHeight = container.ActualHeight;
                        var viewportHeight = scrollViewer.ViewportHeight;

                        var targetOffset = itemTopInContent - (viewportHeight / 2.0) + (itemHeight / 2.0);
                        targetOffset = Math.Clamp(targetOffset, 0, scrollViewer.ScrollableHeight);

                        SmoothScrollToOffset(scrollViewer, targetOffset);
                    }
                    catch
                    {
                        listBox.ScrollIntoView(listBox.Items[index]);
                    }
                }
                else
                {
                    listBox.ScrollIntoView(listBox.Items[index]);
                }
            });
        }
    }

    private static int _animationToken = 0;

    private static async void SmoothScrollToOffset(ScrollViewer scrollViewer, double targetOffset)
    {
        int currentToken = ++_animationToken;
        double startOffset = scrollViewer.VerticalOffset;
        if (Math.Abs(startOffset - targetOffset) < 0.5)
        {
            scrollViewer.ScrollToVerticalOffset(targetOffset);
            return;
        }

        int durationMs = 250;
        int frameDelay = 15;
        int steps = Math.Max(1, durationMs / frameDelay);

        for (int i = 1; i <= steps; i++)
        {
            if (currentToken != _animationToken) return;

            double t = (double)i / steps;
            double easeT = 1.0 - Math.Pow(1.0 - t, 3); // Cubic Ease Out
            double current = startOffset + (targetOffset - startOffset) * easeT;

            scrollViewer.ScrollToVerticalOffset(current);
            await Task.Delay(frameDelay);
        }

        if (currentToken == _animationToken)
        {
            scrollViewer.ScrollToVerticalOffset(targetOffset);
        }
    }

    private static ScrollViewer? GetScrollViewer(DependencyObject dep)
    {
        if (dep is ScrollViewer sv) return sv;

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(dep); i++)
        {
            var child = VisualTreeHelper.GetChild(dep, i);
            var result = GetScrollViewer(child);
            if (result != null) return result;
        }

        return null;
    }
}
