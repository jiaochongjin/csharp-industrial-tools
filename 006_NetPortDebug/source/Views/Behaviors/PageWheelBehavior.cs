using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NetPortDebug.Views.Behaviors;

/// <summary>
/// 协议页滚动体验行为（对齐 000_Shared ScrollViewerHelper 的「先内层、到边界交给外层」思路）：
/// 1) 鼠标滚轮悬停在任意内层可滚动控件（DataGrid / ListBox / 多行 TextBox / 内嵌 ScrollViewer）上时，
///    优先滚动鼠标下最内层可滚动控件；到达顶部或底部后，同一次滚轮事件继续交还给外层页面滚动，避免被内层吞掉；
/// 2) 页面（ScrollViewer）首次加载时复位到顶部，避免焦点/内容切换导致标题被滚动裁切。
/// </summary>
public static class PageWheelBehavior
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(PageWheelBehavior),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.PreviewMouseWheel -= OnPreviewMouseWheel;
        element.Loaded -= OnLoaded;
        if (e.NewValue is true)
        {
            element.PreviewMouseWheel += OnPreviewMouseWheel;
            element.Loaded += OnLoaded;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ScrollViewer scrollViewer)
        {
            return;
        }

        // 首次加载以及后续布局/焦点回填完成后都回到顶部，保证大标题完整可见。
        scrollViewer.Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(() =>
            {
                if (scrollViewer.VerticalOffset > 0.5)
                {
                    scrollViewer.ScrollToVerticalOffset(0);
                }
            }));
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || e.Delta == 0 || sender is not DependencyObject root)
        {
            return;
        }

        // 从事件源向上收集所有 ScrollViewer（由内到外），直到承载该行为的页面 ScrollViewer 为止。
        var scrollViewers = new List<ScrollViewer>();
        DependencyObject? current = e.OriginalSource as DependencyObject;
        while (current is not null)
        {
            if (current is ScrollViewer sv)
            {
                scrollViewers.Add(sv);
                if (ReferenceEquals(sv, root))
                {
                    break;
                }
            }

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        if (scrollViewers.Count == 0)
        {
            return;
        }

        int wheelLines = SystemParameters.WheelScrollLines;
        int lines = wheelLines > 0 ? wheelLines : 3;
        bool horizontal = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        foreach (ScrollViewer sv in scrollViewers)
        {
            if (horizontal)
            {
                if (sv.ScrollableWidth <= 0.5)
                {
                    continue;
                }

                double step = GetStep(sv, lines, e.OriginalSource as DependencyObject);
                double target = Math.Clamp(sv.HorizontalOffset + (e.Delta > 0 ? -step : step), 0, sv.ScrollableWidth);
                if (Math.Abs(target - sv.HorizontalOffset) > 0.5)
                {
                    sv.ScrollToHorizontalOffset(target);
                    e.Handled = true;
                    return;
                }
            }
            else
            {
                if (sv.ScrollableHeight <= 0.5)
                {
                    continue;
                }

                double step = GetStep(sv, lines, e.OriginalSource as DependencyObject);
                double target = Math.Clamp(sv.VerticalOffset + (e.Delta > 0 ? -step : step), 0, sv.ScrollableHeight);
                if (Math.Abs(target - sv.VerticalOffset) > 0.5)
                {
                    sv.ScrollToVerticalOffset(target);
                    e.Handled = true;
                    return;
                }
            }
        }
    }

    private static double GetStep(ScrollViewer scrollViewer, int lines, DependencyObject? source)
    {
        if (scrollViewer.CanContentScroll)
        {
            return lines;
        }

        double fontSize = 13;
        DependencyObject? current = source;
        int guard = 0;
        while (current is not null && guard++ < 16)
        {
            if (current is Control control && control.FontSize > 0)
            {
                fontSize = control.FontSize;
                break;
            }

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return lines * Math.Max(24, fontSize * 1.8);
    }
}