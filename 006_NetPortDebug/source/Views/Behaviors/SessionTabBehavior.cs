using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Behaviors;

/// <summary>
/// 会话标签交互行为：
/// 1) SelectOnClick（标签根 Border）：左键单击标签切换为当前会话（点击关闭按钮时不触发）；
/// 2) EditOnVisible（重命名 TextBox）：变为可见时自动聚焦并全选，回车/失焦提交，Esc 取消。
/// </summary>
public static class SessionTabBehavior
{
    public static readonly DependencyProperty SelectOnClickProperty = DependencyProperty.RegisterAttached(
        "SelectOnClick",
        typeof(bool),
        typeof(SessionTabBehavior),
        new PropertyMetadata(false, OnSelectOnClickChanged));

    public static void SetSelectOnClick(DependencyObject element, bool value) => element.SetValue(SelectOnClickProperty, value);

    public static bool GetSelectOnClick(DependencyObject element) => (bool)element.GetValue(SelectOnClickProperty);

    public static readonly DependencyProperty EditOnVisibleProperty = DependencyProperty.RegisterAttached(
        "EditOnVisible",
        typeof(bool),
        typeof(SessionTabBehavior),
        new PropertyMetadata(false, OnEditOnVisibleChanged));

    public static void SetEditOnVisible(DependencyObject element, bool value) => element.SetValue(EditOnVisibleProperty, value);

    public static bool GetEditOnVisible(DependencyObject element) => (bool)element.GetValue(EditOnVisibleProperty);

    public static readonly DependencyProperty EnterCommitsProperty = DependencyProperty.RegisterAttached(
        "EnterCommits",
        typeof(bool),
        typeof(SessionTabBehavior),
        new PropertyMetadata(false, OnEnterCommitsChanged));

    public static void SetEnterCommits(DependencyObject element, bool value) => element.SetValue(EnterCommitsProperty, value);

    public static bool GetEnterCommits(DependencyObject element) => (bool)element.GetValue(EnterCommitsProperty);

    private static void OnEnterCommitsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box)
        {
            return;
        }

        box.KeyDown -= OnCommitBoxKeyDown;
        if (e.NewValue is true)
        {
            box.KeyDown += OnCommitBoxKeyDown;
        }
    }

    private static void OnCommitBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || e.Key != Key.Enter)
        {
            return;
        }

        // 回车立即把输入文本写回绑定源（表格“修改值”列失焦或回车生效）
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        box.SelectAll();
        e.Handled = true;
    }

    private static void OnSelectOnClickChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.PreviewMouseLeftButtonDown -= OnTabPreviewMouseLeftButtonDown;
        if (e.NewValue is true)
        {
            element.PreviewMouseLeftButtonDown += OnTabPreviewMouseLeftButtonDown;
        }
    }

    private static void OnTabPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        // 关闭按钮自行处理点击，不触发切换
        if (FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject) is not null)
        {
            return;
        }

        if (element.DataContext is ISessionItemView item && !item.IsEditing)
        {
            item.Select();
        }
    }

    private static void OnEditOnVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox box)
        {
            return;
        }

        box.IsVisibleChanged -= OnEditBoxVisibleChanged;
        box.KeyDown -= OnEditBoxKeyDown;
        box.LostFocus -= OnEditBoxLostFocus;
        if (e.NewValue is true)
        {
            box.IsVisibleChanged += OnEditBoxVisibleChanged;
            box.KeyDown += OnEditBoxKeyDown;
            box.LostFocus += OnEditBoxLostFocus;
        }
    }

    private static void OnEditBoxVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !box.IsVisible)
        {
            return;
        }

        box.Dispatcher.BeginInvoke(() =>
        {
            box.Focus();
            box.SelectAll();
        }, DispatcherPriority.Input);
    }

    private static void OnEditBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox box || box.DataContext is not ISessionItemView item)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            item.CommitEdit();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            item.CancelEdit();
            e.Handled = true;
        }
    }

    private static void OnEditBoxLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box && box.DataContext is ISessionItemView item && item.IsEditing)
        {
            item.CommitEdit();
        }
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = current is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                ? System.Windows.Media.VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }
}
