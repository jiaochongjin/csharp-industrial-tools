using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NetScan.Services;
using NetScan.ViewModels;
using NetScan.Views.Pages;
using Wpf.Ui.Controls;

namespace NetScan.Views;

public partial class MainWindow : FluentWindow
{
    /// <summary>侧边栏搜索项：页面、显示名与关键词（页面名称之外的别名，便于按功能搜索）。</summary>
    private sealed record NavSearchEntry(Type PageType, string Label, string[] Keywords)
    {
        public NavigationViewItem? Item { get; set; }

        public bool Matches(string query) =>
            Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            Keywords.Any(k => k.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly NavSearchEntry[] NavEntries =
    {
        new(typeof(DiscoveryPage), "设备发现", new[] { "网卡", "网段", "活跃", "主机", "ping", "arp", "设备", "ip", "mac" }),
        new(typeof(PortScanPage), "端口扫描", new[] { "端口", "tcp", "udp", "port", "服务", "扫描" }),
        new(typeof(LogPage), "运行日志", new[] { "日志", "log", "筛选", "级别", "关键字", "目录", "错误" }),
        new(typeof(AboutPage), "关于", new[] { "关于", "版本", "更新", "about", "version", "检查更新", "发布日期" })
    };

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _themeService = themeService;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        foreach (NavSearchEntry entry in NavEntries)
        {
            entry.Item = RootNavigation.MenuItems
                .OfType<NavigationViewItem>()
                .FirstOrDefault(item => item.TargetPageType == entry.PageType);
        }

        viewModel.NavigationRequested += OnNavigationRequested;
        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            ApplyNavSearchFilter();
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(DiscoveryPage));
            }

            // 勾选“自动检查”时，窗口出来后后台检查一次更新（不阻塞界面）
            _ = _viewModel.RunStartupAutoCheckAsync();
        };
        Closed += (_, _) =>
        {
            viewModel.NavigationRequested -= OnNavigationRequested;
            _themeService.DetachWindow();
        };
    }

    private void OnNavigationRequested(AppPage page)
    {
        Type pageType = page switch
        {
            AppPage.Discovery => typeof(DiscoveryPage),
            AppPage.PortScan => typeof(PortScanPage),
            AppPage.Logs => typeof(LogPage),
            _ => typeof(AboutPage)
        };

        RootNavigation.Navigate(pageType);
    }

    // ===== 侧边栏搜索 =====

    private void OnNavSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyNavSearchFilter();
    }

    private void OnNavSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(_viewModel.NavSearchText))
            {
                _viewModel.NavSearchText = string.Empty;
            }

            e.Handled = true;
            return;
        }

        if (e.Key != Key.Enter)
        {
            return;
        }

        NavSearchEntry? firstMatch = NavEntries.FirstOrDefault(entry => entry.Item is { Visibility: Visibility.Visible });
        if (firstMatch is null)
        {
            return;
        }

        RootNavigation.Navigate(firstMatch.PageType);
        if (firstMatch.Item is not null)
        {
            firstMatch.Item.IsActive = true;
        }

        e.Handled = true;
    }

    /// <summary>按搜索关键字过滤导航项：只保留匹配项，无匹配时显示提示。</summary>
    private void ApplyNavSearchFilter()
    {
        string query = (_viewModel.NavSearchText ?? string.Empty).Trim();
        int visibleCount = 0;

        foreach (NavSearchEntry entry in NavEntries)
        {
            if (entry.Item is null)
            {
                continue;
            }

            bool matched = query.Length == 0 || entry.Matches(query);
            entry.Item.Visibility = matched ? Visibility.Visible : Visibility.Collapsed;
            if (matched)
            {
                visibleCount++;
            }
        }

        NavSearchEmptyHint.Visibility = visibleCount == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}