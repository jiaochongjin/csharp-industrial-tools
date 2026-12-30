using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views.Pages;
using Tools.Wpf.Common.Updates;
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
        new(typeof(RemoteDesktopPage), "远程桌面", new[] { "远程", "桌面", "vnc", "rdp", "5900", "rfb", "viewer", "文件", "sftp", "上传", "传输" }),
        new(typeof(TerminalPage), "命令行终端", new[] { "终端", "命令", "cmd", "shell", "ssh", "日志", "terminal", "console", "执行" }),
        new(typeof(LogPage), "运行日志", new[] { "日志", "log", "筛选", "级别", "关键字", "目录", "错误" }),
        new(typeof(AboutPage), "关于", new[] { "关于", "版本", "更新", "about", "version", "检查更新", "发布日期" })
    };

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;
    private readonly UpdateManager _updateManager;
    private bool _isRemoteFullscreen;
    private WindowStyle _previousWindowStyle;
    private WindowState _previousWindowState;
    private ResizeMode _previousResizeMode;
    private GridLength _previousRow0Height;
    private GridLength _previousRow1Height;
    private GridLength _previousRow3Height;
    private GridLength _previousRow4Height;
    private bool _previousIsPaneOpen;
    private bool _previousIsPaneVisible;
    private double _previousCompactPaneLength;
    private double _previousOpenPaneLength;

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
                RootNavigation.Navigate(typeof(RteServicePage));
            }
        };
        Closed += (_, _) =>
        {
            _updateManager.PropertyChanged -= OnUpdateManagerPropertyChanged;
            _themeService.DetachWindow();
        };
    }

    // ===== 连接设置输入框按键 =====

    /// <summary>连接设置输入框敲回车直接触发对应操作（Tag 指定动作）。</summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e) => FieldEnterHelper.Handle(sender, e);

    // ===== 远程桌面全屏 =====

    /// <summary>切换远程桌面全屏：隐藏标题栏、SSH 连接卡、状态栏与侧边栏，并去掉窗口边框；退出时恢复原状态。</summary>
    public void SetRemoteFullscreen(bool enabled)
    {
        if (enabled == _isRemoteFullscreen)
        {
            return;
        }

        _isRemoteFullscreen = enabled;
        if (enabled)
        {
            _previousWindowStyle = WindowStyle;
            _previousWindowState = WindowState;
            _previousResizeMode = ResizeMode;
            if (Content is Grid root && root.RowDefinitions.Count >= 5)
            {
                _previousRow0Height = root.RowDefinitions[0].Height;
                _previousRow1Height = root.RowDefinitions[1].Height;
                _previousRow3Height = root.RowDefinitions[3].Height;
                _previousRow4Height = root.RowDefinitions[4].Height;
                root.RowDefinitions[0].Height = new GridLength(0);
                root.RowDefinitions[1].Height = new GridLength(0);
                root.RowDefinitions[3].Height = new GridLength(0);
                root.RowDefinitions[4].Height = new GridLength(0);
            }

            WindowTitleBar.Visibility = Visibility.Collapsed;
            SshConnectionCard.Visibility = Visibility.Collapsed;
            StatusBarBorder.Visibility = Visibility.Collapsed;
            _previousIsPaneOpen = RootNavigation.IsPaneOpen;
            _previousIsPaneVisible = RootNavigation.IsPaneVisible;
            _previousCompactPaneLength = RootNavigation.CompactPaneLength;
            _previousOpenPaneLength = RootNavigation.OpenPaneLength;
            RootNavigation.IsPaneVisible = false;
            RootNavigation.IsPaneOpen = false;
            RootNavigation.CompactPaneLength = 0;
            RootNavigation.OpenPaneLength = 0;

            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal;
            WindowStyle = _previousWindowStyle;
            ResizeMode = _previousResizeMode;
            WindowState = _previousWindowState;

            if (Content is Grid root && root.RowDefinitions.Count >= 5)
            {
                root.RowDefinitions[0].Height = _previousRow0Height.Equals(default) ? GridLength.Auto : _previousRow0Height;
                root.RowDefinitions[1].Height = _previousRow1Height.Equals(default) ? GridLength.Auto : _previousRow1Height;
                root.RowDefinitions[3].Height = _previousRow3Height.Equals(default) ? GridLength.Auto : _previousRow3Height;
                root.RowDefinitions[4].Height = _previousRow4Height.Equals(default) ? GridLength.Auto : _previousRow4Height;
            }

            WindowTitleBar.Visibility = Visibility.Visible;
            SshConnectionCard.Visibility = Visibility.Visible;
            StatusBarBorder.Visibility = Visibility.Visible;
            RootNavigation.CompactPaneLength = _previousCompactPaneLength;
            RootNavigation.OpenPaneLength = _previousOpenPaneLength;
            RootNavigation.IsPaneVisible = _previousIsPaneVisible;
            RootNavigation.IsPaneOpen = _previousIsPaneOpen;
        }
    }

    // ===== 桌面标准快捷键 =====

    /// <summary>Ctrl+F 聚焦页面搜索，Ctrl+1..9 切换功能页，Ctrl+` 进入命令行终端；远程桌面输入时全部让给远端。</summary>
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || IsRemoteViewerInputFocused())
        {
            return;
        }

        if (e.Key == Key.F)
        {
            ExpandPaneAndFocusSearch();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Oem3)
        {
            NavSearchEntry? terminalEntry = NavEntries.FirstOrDefault(entry => entry.PageType == typeof(TerminalPage));
            if (terminalEntry is not null)
            {
                NavigateTo(terminalEntry);
            }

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
            Key.D8 or Key.NumPad8 => 7,
            Key.D9 or Key.NumPad9 => 8,
            _ => -1
        };

        if (index >= 0 && index < NavEntries.Length)
        {
            NavigateTo(NavEntries[index]);
            e.Handled = true;
        }
    }

    private static bool IsRemoteViewerInputFocused()
    {
        DependencyObject? current = Keyboard.FocusedElement as DependencyObject;
        while (current is not null)
        {
            if (current is RemoteDesktopPage page)
            {
                return page.IsViewerFocused;
            }

            current = current is Visual or Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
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
            AboutNavItem.ToolTip = "关于（Ctrl+9）";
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
        AboutNavItem.ToolTip = $"关于（Ctrl+9） · {stateText}";
    }
}