using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class LogPage : Page
{
    private MainViewModel? _viewModel;
    private bool _scrollPending;

    public LogPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _viewModel = viewModel;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.LogsView.CollectionChanged -= OnLogsChanged;
            _viewModel.LogsView.CollectionChanged += OnLogsChanged;
        }

        ScheduleScrollToEnd();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.LogsView.CollectionChanged -= OnLogsChanged;
        }
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add || e.Action == NotifyCollectionChangedAction.Reset)
        {
            ScheduleScrollToEnd();
        }
    }

    private void ScheduleScrollToEnd()
    {
        if (_scrollPending)
        {
            return;
        }

        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            _scrollPending = false;
            var count = LogList.Items.Count;
            if (count > 0)
            {
                LogList.ScrollIntoView(LogList.Items[count - 1]);
            }
        }));
    }
}