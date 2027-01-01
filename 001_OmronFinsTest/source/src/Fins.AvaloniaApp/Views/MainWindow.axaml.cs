using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Fins.AvaloniaApp.Infrastructure;
using Fins.AvaloniaApp.Infrastructure.Logging;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.ViewModels;
using Fins.AvaloniaApp.Views.Pages;

namespace Fins.AvaloniaApp.Views;

public partial class MainWindow : Window
{
    private sealed class NavItem
    {
        public required string Key { get; init; }
        public required string Title { get; init; }
        public required string Icon { get; init; }
        public required string[] Keywords { get; init; }
        public required Func<Control> Factory { get; init; }
        public Button? Button { get; set; }
    }

    private static readonly Dictionary<string, string[]> DefaultKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["日志"] = ["log", "筛选", "级别", "关键字", "目录", "错误"],
        ["关于"] = ["about", "版本", "更新", "检查更新", "发布日期", "新版本"]
    };

    private readonly List<NavItem> _navItems;
    private readonly Dictionary<string, Control> _pages = new();
    private readonly IFolderPickerService _folderPicker;
    private MainViewModel? _viewModel;
    private string _currentKey = "axis";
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
            ConnectionCard.IsVisible = false;
            SidebarBorder.IsVisible = false;
            StatusBar.IsVisible = false;
            Grid.SetColumn(PageHost, 0);
            Grid.SetColumnSpan(PageHost, 2);
            PageHost.Margin = new Thickness(0);
        }
        else
        {
            ConnectionCard.IsVisible = true;
            SidebarBorder.IsVisible = true;
            StatusBar.IsVisible = true;
            Grid.SetColumn(PageHost, 1);
            Grid.SetColumnSpan(PageHost, 1);
            PageHost.Margin = new Thickness(14, 0, 28, 0);
        }

        if (_viewModel is not null)
        {
            _viewModel.IsSequenceFullscreen = _sequenceFullscreen;
        }

        SequenceFullscreenChanged?.Invoke(_sequenceFullscreen);
    }

    /// <summary>供 Avalonia XAML 运行时加载器/设计器使用的无参构造。</summary>
    public MainWindow() : this(new FolderPickerService())
    {
    }

    public MainWindow(IFolderPickerService folderPicker)
    {
        _folderPicker = folderPicker;
        InitializeComponent();

        _navItems =
        [
            new NavItem { Key = "axis", Title = "轴控制", Icon = "◉", Keywords = [], Factory = () => new AxisPage() },
            new NavItem { Key = "curve", Title = "实时曲线", Icon = "≈", Keywords = [], Factory = () => new CurvePage() },
            new NavItem { Key = "tags", Title = "变量监视", Icon = "☰", Keywords = [], Factory = () => new TagsPage() },
            new NavItem { Key = "probe", Title = "地址诊断", Icon = "⌕", Keywords = [], Factory = () => new ProbePage() },
            new NavItem { Key = "sequence", Title = "测试序列", Icon = "▶", Keywords = [], Factory = () => new SequencePage() },
            new NavItem { Key = "log", Title = "运行日志", Icon = "▤", Keywords = [], Factory = () => new LogPage() },
            new NavItem { Key = "about", Title = "关于", Icon = "ⓘ", Keywords = [], Factory = () => new AboutPage() }
        ];

        if (folderPicker is FolderPickerService service)
        {
            service.Attach(this);
        }

        DataContextChanged += (_, _) => OnViewModelChanged();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _sequenceFullscreen)
            {
                SetSequenceFullscreen(false);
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
        ThemeManager.ThemeChanged += OnThemeChanged;
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            _viewModel?.Shutdown();
        };
    }

    private void OnViewModelChanged()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        BuildNav();
        UpdateLatestLogColor();
        if (PageHost.Content is null)
        {
            Navigate(_currentKey);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.LatestLogLevel) || e.PropertyName == nameof(MainViewModel.LatestLogText))
        {
            UpdateLatestLogColor();
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        RenderNav();
        UpdateLatestLogColor();
    }

    private void UpdateLatestLogColor()
    {
        if (_viewModel is null)
        {
            return;
        }

        string key = _viewModel.LatestLogLevel switch
        {
            AppLogLevel.Debug => "Brush.LogDebug",
            AppLogLevel.Info => "Brush.LogInfo",
            AppLogLevel.Warn => "Brush.LogWarn",
            AppLogLevel.Error => "Brush.LogError",
            _ => "Brush.LogInfo"
        };
        LatestLogTextBlock.Foreground = ThemeManager.GetBrush(key);
    }

    private void BuildNav()
    {
        if (_viewModel is null)
        {
            return;
        }

        NavPanel.Children.Clear();
        foreach (NavItem item in _navItems)
        {
            string key = item.Key;
            var button = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(10, 7),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Tag = item
            };
            button.Click += (_, _) => Navigate(key);
            item.Button = button;
            NavPanel.Children.Add(button);
        }

        RenderNav();
    }

    private void RenderNav()
    {
        string query = (NavSearchBox.Text ?? string.Empty).Trim();
        int visible = 0;
        foreach (NavItem item in _navItems)
        {
            if (item.Button is null)
            {
                continue;
            }

            bool matched = query.Length == 0 ||
                           item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                           MatchesKeywords(item.Title, query);
            item.Button.IsVisible = matched;
            if (!matched)
            {
                continue;
            }

            visible++;
            bool selected = item.Key == _currentKey;
            item.Button.Background = selected ? ThemeManager.GetBrush("Brush.TabSelected") : Brushes.Transparent;

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(new TextBlock
            {
                Text = item.Icon,
                FontSize = 14,
                Width = 18,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = selected ? ThemeManager.GetBrush("Brush.Accent") : ThemeManager.GetBrush("Brush.Sub")
            });
            panel.Children.Add(BuildHighlightText(item.Title, query, selected));
            item.Button.Content = panel;
        }

        NavSearchEmptyHint.IsVisible = visible == 0;
    }

    private static Control BuildHighlightText(string title, string query, bool selected)
    {
        IBrush foreground = ThemeManager.GetBrush(selected ? "Brush.TabSelectedText" : "Brush.Text");
        var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (query.Length == 0)
        {
            panel.Children.Add(new TextBlock { Text = title, FontSize = 13, Foreground = foreground, VerticalAlignment = VerticalAlignment.Center });
            return panel;
        }

        // 侧边栏搜索命中使用独立于日志搜索高亮的青蓝配色，避免与日志页黄色高亮混淆。
        IBrush highlightBg = ThemeManager.GetBrush("Brush.NavSearchHighlightBg");
        IBrush highlightFg = ThemeManager.GetBrush("Brush.NavSearchHighlightFg");
        int index = 0;
        while (index < title.Length)
        {
            int found = title.IndexOf(query, index, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                panel.Children.Add(Segment(title[index..], foreground, null));
                break;
            }

            if (found > index)
            {
                panel.Children.Add(Segment(title[index..found], foreground, null));
            }

            panel.Children.Add(Segment(title.Substring(found, query.Length), highlightFg, highlightBg));
            index = found + query.Length;
        }

        return panel;
    }

    private static TextBlock Segment(string text, IBrush foreground, IBrush? background) => new()
    {
        Text = text,
        FontSize = 13,
        Foreground = foreground,
        Background = background,
        VerticalAlignment = VerticalAlignment.Center
    };

    private static bool MatchesKeywords(string label, string query)
    {
        IEnumerable<string> keywords = DefaultKeywords
            .Where(pair => label.Contains(pair.Key, StringComparison.OrdinalIgnoreCase))
            .SelectMany(pair => pair.Value);
        return keywords.Any(keyword => keyword.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void Navigate(string key)
    {
        NavItem? item = _navItems.FirstOrDefault(x => x.Key == key);
        if (item is null || _viewModel is null)
        {
            return;
        }

        _currentKey = key;
        if (!_pages.TryGetValue(key, out Control? page))
        {
            page = item.Factory();
            page.DataContext = _viewModel;
            _pages[key] = page;
        }

        PageHost.Content = page;
        RenderNav();
    }

    private void OnNavSearchTextChanged(object? sender, TextChangedEventArgs e) => RenderNav();

    private void OnNavSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            NavSearchBox.Text = string.Empty;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            NavItem? first = _navItems.FirstOrDefault(x => x.Button?.IsVisible == true);
            if (first is not null)
            {
                Navigate(first.Key);
            }

            e.Handled = true;
        }
    }
}