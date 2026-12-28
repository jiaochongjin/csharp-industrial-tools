using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tools.Wpf.Common.Behaviors;

/// <summary>
/// 滚轮跟随鼠标下的可滚动控件：
/// 鼠标停在 ListBox / DataGrid / ScrollViewer 等控件上时，先滚动该控件自己的 ScrollViewer；
/// 滚到顶部或底部后不再拦截，让事件冒泡给外层继续滚动。
/// 通过全局 Style 统一挂载，不在单个页面零散写事件。
/// </summary>
public static class ScrollViewerHelper
{
    public static readonly DependencyProperty IsWheelScrollEnabledProperty = DependencyProperty.RegisterAttached(
        "IsWheelScrollEnabled",
        typeof(bool),
        typeof(ScrollViewerHelper),
        new PropertyMetadata(false, OnIsWheelScrollEnabledChanged));

    public static bool GetIsWheelScrollEnabled(DependencyObject obj)
    {
        return (bool)obj.GetValue(IsWheelScrollEnabledProperty);
    }

    public static void SetIsWheelScrollEnabled(DependencyObject obj, bool value)
    {
        obj.SetValue(IsWheelScrollEnabledProperty, value);
    }

    private static void OnIsWheelScrollEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        element.PreviewMouseWheel -= OnPreviewMouseWheel;
        if (e.NewValue is true)
        {
            element.PreviewMouseWheel += OnPreviewMouseWheel;
        }
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not UIElement element || e.Handled || e.Delta == 0)
        {
            return;
        }

        ScrollViewer? scrollViewer = FindScrollViewer(e.OriginalSource as DependencyObject, element);
        if (scrollViewer is null)
        {
            return;
        }

        int wheelLines = SystemParameters.WheelScrollLines;
        int lines = wheelLines > 0 ? wheelLines : 3;

        bool horizontal = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (horizontal)
        {
            if (scrollViewer.ScrollableWidth <= 0.5)
            {
                return;
            }

            double step = scrollViewer.CanContentScroll ? lines : lines * GetLineHeight(element);
            double target = scrollViewer.HorizontalOffset + (e.Delta > 0 ? -step : step);
            target = Math.Clamp(target, 0, scrollViewer.ScrollableWidth);
            if (Math.Abs(target - scrollViewer.HorizontalOffset) > 0.5)
            {
                scrollViewer.ScrollToHorizontalOffset(target);
                e.Handled = true;
            }

            return;
        }

        if (scrollViewer.ScrollableHeight <= 0.5)
        {
            return;
        }

        double verticalStep = scrollViewer.CanContentScroll ? lines : lines * GetLineHeight(element);
        double verticalTarget = scrollViewer.VerticalOffset + (e.Delta > 0 ? -verticalStep : verticalStep);
        verticalTarget = Math.Clamp(verticalTarget, 0, scrollViewer.ScrollableHeight);
        if (Math.Abs(verticalTarget - scrollViewer.VerticalOffset) > 0.5)
        {
            scrollViewer.ScrollToVerticalOffset(verticalTarget);
            e.Handled = true;
        }
    }

    private static double GetLineHeight(UIElement element)
    {
        double lineHeight = element switch
        {
            System.Windows.Controls.Control control when control.FontSize > 0 => control.FontSize * 1.8,
            _ => 13 * 1.8
        };

        return Math.Max(24, lineHeight);
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject? source, UIElement stopAt)
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is ScrollViewer scrollViewer)
            {
                return scrollViewer;
            }

            if (ReferenceEquals(current, stopAt))
            {
                break;
            }

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }
}
