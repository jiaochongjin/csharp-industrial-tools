using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views.Pages;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Views;

/// <summary>
/// 主窗口：只负责界面行为（导航、快捷键、侧边栏搜索、终端自动滚动与按键等），业务都在 MainViewModel 里。
/// </summary>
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
        new(typeof(RteServicePage), "RTE 服务操作", new[] { "服务", "rte", "systemctl", "重启", "停止", "删除", "application", "app" }),
        new(typeof(DebInstallPage), "安装 DEB 包", new[] { "deb", "dpkg", "安装", "包", "上传", "文件" }),
        new(typeof(AssetInfoPage), "资产信息写入", new[] { "资产", "sn", "型号", "产品", "dmi", "bios", "写入" }),
        new(typeof(CpuAllocationPage), "CPU 分配（GRUB）", new[] { "cpu", "grub", "实时核", "隔离", "isolcpus", "核心", "分配", "内核" }),
        new(typeof(PerformanceMonitorPage), "性能监控", new[] { "性能", "监控", "曲线", "cpu", "内存", "硬件", "核心", "占用", "刷新" }),
        new(typeof(LogPage), "运行日志", new[] { "日志", "log", "筛选", "级别", "关键字", "目录", "错误" }),
        new(typeof(AboutPage), "关于", new[] { "关于", "版本", "更新", "about", "version", "检查更新", "发布日期" })
    };

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;
    private bool _scrollPending;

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

        viewModel.Logs.CollectionChanged += OnLogsChanged;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            ApplyNavSearchFilter();
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(RteServicePage));
            }
        };
        Closed += (_, _) =>
        {
            viewModel.Logs.CollectionChanged -= OnLogsChanged;
            _themeService.DetachWindow();
        };
    }

    // ===== 终端日志自动滚底 =====

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || _scrollPending)
        {
            return;
        }

        // 集合变更事件里直接 ScrollIntoView 会触发容器生成器重入，连续追加日志时可能抛
        // “ItemsControl 与它的项源不一致”，所以推迟到 UI 线程空闲时再滚动到底部。
        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(ScrollTerminalToEnd));
    }

    private void ScrollTerminalToEnd()
    {
        _scrollPending = false;
        var count = TerminalLogList.Items.Count;
        if (count > 0)
        {
            TerminalLogList.ScrollIntoView(TerminalLogList.Items[count - 1]);
        }
    }

    // ===== 连接设置输入框 / 终端输入框按键 =====

    /// <summary>连接设置输入框敲回车直接触发对应操作（Tag 指定动作）。</summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e) => FieldEnterHelper.Handle(sender, e);

    /// <summary>终端输入框：回车执行命令，↑/↓ 翻历史命令。</summary>
    private void OnCommandBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (vm.SubmitCommandInputCommand.CanExecute(null))
                {
                    vm.SubmitCommandInputCommand.Execute(null);
                }

                e.Handled = true;
                break;

            case Key.Up:
                vm.HistoryPrevious();
                CommandBox.CaretIndex = CommandBox.Text.Length;
                e.Handled = true;
                break;

            case Key.Down:
                vm.HistoryNext();
                CommandBox.CaretIndex = CommandBox.Text.Length;
                e.Handled = true;
                break;
        }
    }

    // ===== 桌面标准快捷键 =====

    /// <summary>Ctrl+F 聚焦页面搜索，Ctrl+1..7 切换功能页。</summary>
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        if (e.Key == Key.F)
        {
            ExpandPaneAndFocusSearch();
            e.Handled = true;
            return;
        }

        int index = e.Key switch
        {
            Key.D1 or Key.NumPad1 => 0,
            Key.D2 or Key.NumPad2 => 1,
            Key.D3 or Key.NumPad3 => 2,
            Key.D4 or Key.NumPad4 => 3,
            Key.D5 or Key.NumPad5 => 4,
            Key.D6 or Key.NumPad6 => 5,
            Key.D7 or Key.NumPad7 => 6,
            _ => -1
        };

        if (index >= 0 && index < NavEntries.Length)
        {
            NavigateTo(NavEntries[index]);
            e.Handled = true;
        }
    }

    private void NavigateTo(NavSearchEntry entry)
    {
        RootNavigation.Navigate(entry.PageType);
        if (entry.Item is not null)
        {
            entry.Item.IsActive = true;
        }
    }

    // ===== 侧边栏搜索 =====

    /// <summary>点击折叠状态下的搜索图标：展开侧边栏并把焦点放到搜索框。</summary>
    private void OnNavSearchCompactClick(object sender, RoutedEventArgs e)
    {
        ExpandPaneAndFocusSearch();
    }

    /// <summary>展开侧边栏并聚焦搜索框；侧边栏处于折叠状态时先展开，等布局更新后再聚焦。</summary>
    private void ExpandPaneAndFocusSearch()
    {
        if (!RootNavigation.IsPaneOpen)
        {
            RootNavigation.IsPaneOpen = true;
        }

        Dispatcher.BeginInvoke(() =>
        {
            NavSearchBox.Focus();
            NavSearchBox.SelectAll();
        }, DispatcherPriority.Input);
    }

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

        NavigateTo(firstMatch);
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