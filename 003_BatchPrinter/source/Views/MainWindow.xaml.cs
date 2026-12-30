using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Shapes;
using System.Windows.Threading;
using BatchPrinter.Services;
using BatchPrinter.ViewModels;
using BatchPrinter.Views.Pages;
using Tools.Wpf.Common.Updates;
using Wpf.Ui.Controls;

namespace BatchPrinter.Views;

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
        new(typeof(TasksPage), "打印任务", new[] { "打印", "文档", "列表", "打印机", "属性", "设置", "报销", "分隔页", "pdf", "开始", "停止", "清空" }),
        new(typeof(LogPage), "运行日志", new[] { "日志", "log", "筛选", "级别", "关键字", "目录", "错误" }),
        new(typeof(AboutPage), "关于", new[] { "关于", "版本", "更新", "about", "version", "检查更新", "发布日期" })
    };

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;
    private readonly UpdateManager _updateManager;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService, UpdateManager updateManager)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _themeService = themeService;
        _updateManager = updateManager;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        foreach (NavSearchEntry entry in NavEntries)
        {
            entry.Item = RootNavigation.MenuItems
                .OfType<NavigationViewItem>()
                .FirstOrDefault(item => item.TargetPageType == entry.PageType);
        }

        PreviewKeyDown += OnWindowPreviewKeyDown;
        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            ApplyNavSearchFilter();
            UpdateAboutNavIndicator();
            _updateManager.PropertyChanged += OnUpdateManagerPropertyChanged;
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(TasksPage));
            }
        };
        Closed += (_, _) =>
        {
            _updateManager.PropertyChanged -= OnUpdateManagerPropertyChanged;
            _themeService.DetachWindow();
        };
    }

    /// <summary>桌面标准快捷键：Ctrl+F 聚焦页面搜索，Ctrl+1..3 切换三个功能页。</summary>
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

    private void OnNavSearchTextChanged(object sender, TextChangedEventArgs e) => ApplyNavSearchFilter();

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

    // ===== 关于页导航更新状态提示（全局 UpdateManager 驱动，跨页面保持） =====

    private void OnUpdateManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(UpdateManager.HasNewVersion)
            or nameof(UpdateManager.IsDownloadingUpdate)
            or nameof(UpdateManager.IsUpdateReadyToInstall)
            or nameof(UpdateManager.DownloadProgressPercent)
            or nameof(UpdateManager.UpdateNavStateText)
            or nameof(UpdateManager.HasUpdateNavIndicator))
        {
            UpdateAboutNavIndicator();
        }
    }

    private void UpdateAboutNavIndicator()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(UpdateAboutNavIndicator);
            return;
        }

        bool visible = _updateManager.HasUpdateNavIndicator;
        AboutUpdateIndicator.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        string stateText = _updateManager.UpdateNavStateText;
        if (!visible)
        {
            AboutNavItem.ToolTip = "关于（Ctrl+3）";
            AutomationProperties.SetName(AboutUpdateIndicator, "关于");
            AutomationProperties.SetHelpText(AboutNavItem, string.Empty);
            return;
        }

        // 已下载待安装用成功色；发现新版本 / 正在下载用强调色（均配 Tooltip 与无障碍文字，不只靠颜色表达）
        bool ready = _updateManager.IsUpdateReadyToInstall;
        AboutUpdateDot.SetResourceReference(Shape.FillProperty, ready ? "Brush.Ok" : "Brush.Accent");
        AboutUpdateIndicator.ToolTip = stateText;
        AutomationProperties.SetName(AboutUpdateIndicator, stateText);
        AutomationProperties.SetHelpText(AboutNavItem, stateText);
        AboutNavItem.ToolTip = $"关于（Ctrl+3） · {stateText}";
    }
}