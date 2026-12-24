using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BatchPrinter.ViewModels;

namespace BatchPrinter.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        viewModel.Logs.CollectionChanged += OnLogsChanged;
        viewModel.PropertyChanged += OnVmPropertyChanged;
        Loaded += (_, _) => Dispatcher.BeginInvoke(ScrollLogsToEnd, DispatcherPriority.Background);
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(ScrollLogsToEnd, DispatcherPriority.Background);
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsLogVisible))
        {
            Dispatcher.BeginInvoke(ScrollLogsToEnd, DispatcherPriority.Background);
        }
    }

    /// <summary>日志最新一条始终显示在列表最底部。</summary>
    private void ScrollLogsToEnd()
    {
        if (!LogList.IsVisible || LogList.Items.Count == 0) return;
        LogList.ScrollIntoView(LogList.Items[LogList.Items.Count - 1]);
    }
}