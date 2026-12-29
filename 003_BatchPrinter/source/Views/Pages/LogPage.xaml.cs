using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Threading;
using BatchPrinter.ViewModels;

namespace BatchPrinter.Views.Pages;

public partial class LogPage : Page
{
    private readonly MainViewModel _viewModel;
    private INotifyCollectionChanged? _observedLogs;
    private bool _attached;

    public LogPage(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_observedLogs is null)
        {
            _observedLogs = _viewModel.VisibleLogs;
            _observedLogs.CollectionChanged += OnVisibleLogsChanged;
            _attached = true;
        }

        ScrollToEnd();
    }

    private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_observedLogs is not null)
        {
            _observedLogs.CollectionChanged -= OnVisibleLogsChanged;
            _observedLogs = null;
            _attached = false;
        }
    }

    private void OnVisibleLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_attached && e.Action == NotifyCollectionChangedAction.Add)
        {
            ScrollToEnd();
        }
    }

    /// <summary>日志最新在底部：加载完成或新增日志时滚动到最后一条。</summary>
    private void ScrollToEnd()
    {
        if (!IsLoaded)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            int count = LogList.Items.Count;
            if (count > 0)
            {
                LogList.ScrollIntoView(LogList.Items[count - 1]);
            }
        });
    }
}