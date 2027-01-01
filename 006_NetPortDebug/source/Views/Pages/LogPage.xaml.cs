using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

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
            _viewModel.VisibleLogs.CollectionChanged -= OnLogsChanged;
            _viewModel.VisibleLogs.CollectionChanged += OnLogsChanged;
        }

        ScheduleScrollToEnd();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.VisibleLogs.CollectionChanged -= OnLogsChanged;
        }
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            ScheduleScrollToEnd();
        }
        else if (e.Action == NotifyCollectionChangedAction.Reset)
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
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _scrollPending = false;
            if (LogList.Items.Count > 0)
            {
                LogList.ScrollIntoView(LogList.Items[LogList.Items.Count - 1]);
            }
        }));
    }
}