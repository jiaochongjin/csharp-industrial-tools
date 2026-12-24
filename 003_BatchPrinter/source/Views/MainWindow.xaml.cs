using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using BatchPrinter.Services;
using BatchPrinter.ViewModels;
using Wpf.Ui.Controls;

namespace BatchPrinter.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel, IThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.Logs.CollectionChanged += OnLogsChanged;
        viewModel.PropertyChanged += OnVmPropertyChanged;
        Loaded += (_, _) => Dispatcher.BeginInvoke(ScrollLogsToEnd, DispatcherPriority.Background);

        SourceInitialized += (_, _) => themeService.AttachWindow(this);
        Closed += (_, _) =>
        {
            viewModel.Logs.CollectionChanged -= OnLogsChanged;
            viewModel.PropertyChanged -= OnVmPropertyChanged;
            themeService.DetachWindow();
        };
    }

    /// <summary>左侧导航切换：按选中项索引显示对应功能页。</summary>
    private void OnNavigationSelectionChanged(NavigationView sender, RoutedEventArgs e)
    {
        if (sender.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        var pages = new[] { PageTasks, PageAbout };
        var index = sender.MenuItems.IndexOf(item);
        for (var i = 0; i < pages.Length; i++)
        {
            pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }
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
