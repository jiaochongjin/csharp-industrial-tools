using Tools.Wpf.Common.Behaviors;
using Tools.Wpf.Common.Updates;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using Fins.TestApp.Services;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views.Pages;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Views;

public partial class MainWindow : FluentWindow
{
    private const string AboutDefaultToolTip = "关于";

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;
    private readonly UpdateManager _updateManager;
    private bool _sequenceFullscreen;

    /// <summary>当前是否处于「测试序列编辑器」全屏模式（隐藏软件内连接设置、侧边栏与状态栏，不改变软件窗口状态和标题栏）。</summary>
    public bool IsSequenceFullscreen => _sequenceFullscreen;

    public event Action<bool>? SequenceFullscreenChanged;

    public void ToggleSequenceFullscreen() => SetSequenceFullscreen(!_sequenceFullscreen);

    /// <summary>进入 / 退出测试序列编辑器全屏：软件窗口与标题栏保持不变，仅隐藏连接设置、侧边栏和状态栏，把软件内容区让给测试序列编辑器。</summary>
    public void SetSequenceFullscreen(bool fullscreen)
    {
        if (_sequenceFullscreen == fullscreen)
        {
            return;
        }

        _sequenceFullscreen = fullscreen;
        if (fullscreen)
        {
            ConnectionCard.Visibility = Visibility.Collapsed;
            StatusBar.Visibility = Visibility.Collapsed;
            SetNavigationPaneVisible(false);
        }
        else
        {
            ConnectionCard.Visibility = Visibility.Visible;
            StatusBar.Visibility = Visibility.Visible;
            SetNavigationPaneVisible(true);
        }

        _viewModel.IsSequenceFullscreen = _sequenceFullscreen;
        SequenceFullscreenChanged?.Invoke(_sequenceFullscreen);
    }

    /// <summary>编辑器全屏时隐藏 / 恢复 WPF-UI 导航侧栏（含左侧图标轨道），让页面占满窗口内容区。</summary>
    private void SetNavigationPaneVisible(bool visible)
    {
        RootNavigation.IsPaneVisible = visible;
        RootNavigation.IsPaneOpen = visible;
        RootNavigation.IsPaneToggleVisible = visible;
        RootNavigation.ApplyTemplate();
        FrameworkElement? paneBorder = RootNavigation.Template.FindName("PaneBorder", RootNavigation) as FrameworkElement
            ?? FindNamedDescendant(RootNavigation, "PaneBorder");
        if (paneBorder is not null)
        {
            paneBorder.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static FrameworkElement? FindNamedDescendant(DependencyObject root, string name)
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe && string.Equals(fe.Name, name, StringComparison.Ordinal))
            {
                return fe;
            }

            if (FindNamedDescendant(child, name) is FrameworkElement found)
            {
                return found;
            }
        }

        return null;
    }

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService, UpdateManager updateManager)
    {
        InitializeComponent();
        NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);

        _viewModel = viewModel;
        _themeService = themeService;
        _updateManager = updateManager;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            UpdateAboutNavIndicator();
            _updateManager.PropertyChanged += OnUpdateManagerPropertyChanged;
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(AxisPage));
            }
        };
        Closed += (_, _) =>
        {
            _updateManager.PropertyChanged -= OnUpdateManagerPropertyChanged;
            _themeService.DetachWindow();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _sequenceFullscreen)
            {
                SetSequenceFullscreen(false);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) != 0 && !_sequenceFullscreen)
            {
                ExpandPaneAndFocusSearch();
                e.Handled = true;
                return;
            }

            if (e.Key == Key.F11)
            {
                if (_sequenceFullscreen)
                {
                    SetSequenceFullscreen(false);
                }
                else
                {
                    WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                }

                e.Handled = true;
            }
        };
    }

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
            AboutNavItem.ToolTip = AboutDefaultToolTip;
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
        AboutNavItem.ToolTip = $"{AboutDefaultToolTip} · {stateText}";
    }
}
