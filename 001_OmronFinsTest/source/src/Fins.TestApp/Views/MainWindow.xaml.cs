using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Fins.TestApp.ViewModels;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Views;

public partial class MainWindow : FluentWindow
{
    private bool _scrollPending;

    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => ScrollAllToEnd();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel oldVm)
        {
            oldVm.Logs.CollectionChanged -= OnLogsChanged;
            oldVm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        if (e.NewValue is MainViewModel newVm)
        {
            newVm.Logs.CollectionChanged += OnLogsChanged;
            newVm.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsLogVisible) && sender is MainViewModel { IsLogVisible: true })
        {
            ScheduleScroll();
        }
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            ScheduleScroll();
        }
    }

    private void ScheduleScroll()
    {
        if (_scrollPending)
        {
            return;
        }

        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            _scrollPending = false;
            ScrollAllToEnd();
        }));
    }

    private void ScrollAllToEnd()
    {
        ScrollListToEnd(LogListTab);
        ScrollListToEnd(LogListPanel);
    }

    private static void ScrollListToEnd(ListBox list)
    {
        var count = list.Items.Count;
        if (count > 0)
        {
            list.ScrollIntoView(list.Items[count - 1]);
        }
    }

    /// <summary>切换到“运行日志”页签或底部日志面板重新显示时，滚动到最底部显示最新日志。</summary>
    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source is not TabControl || e.AddedItems.Count == 0)
        {
            return;
        }

        if (e.AddedItems[0] is TabItem { Header: "运行日志" })
        {
            ScheduleScroll();
        }
    }
}