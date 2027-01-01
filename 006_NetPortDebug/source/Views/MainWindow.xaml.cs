using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using NetPortDebug.Core.Models;
using NetPortDebug.Services;
using NetPortDebug.ViewModels;
using NetPortDebug.Views.Pages;
using Tools.Wpf.Common.Behaviors;
using Tools.Wpf.Common.Updates;
using Wpf.Ui.Controls;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace NetPortDebug.Views;

public partial class MainWindow : FluentWindow
{
    private const string AboutDefaultToolTip = "关于";

    private sealed record NavSearchEntry(Type PageType, string Label, string[] Keywords)
    {
        public NavigationViewItem? Item { get; set; }
    }

    private static readonly NavSearchEntry[] NavEntries =
    {
        new(typeof(GenericDebugPage), "通用 TCP/UDP", new[] { "tcp", "udp", "socket", "客户端", "服务器", "串口", "调试", "通用" }),
        new(typeof(ModbusPage), "Modbus TCP", new[] { "modbus", "线圈", "寄存器", "保持", "输入", "从站", "主站", "502" }),
        new(typeof(S7Page), "西门子 S7", new[] { "s7", "siemens", "西门子", "plc", "db", "rack", "slot", "102" }),
        new(typeof(FinsPage), "欧姆龙 FINS", new[] { "fins", "omron", "欧姆龙", "cio", "dm", "9600" }),
        new(typeof(McPage), "三菱 MC", new[] { "mc", "mitsubishi", "三菱", "melsec", "5000", "3e", "4e" }),
        new(typeof(OpcUaPage), "OPC UA", new[] { "opc", "ua", "opcua", "节点", "订阅", "4840", "浏览" }),
        new(typeof(MqttPage), "MQTT", new[] { "mqtt", "broker", "发布", "订阅", "topic", "1883", "8883" }),
        new(typeof(EtherNetIpPage), "EtherNet/IP", new[] { "ethernet", "enip", "cip", "allen", "bradley", "logix", "欧姆龙", "nj", "nx", "标签" }),
        new(typeof(AdsPage), "TwinCAT ADS", new[] { "ads", "twincat", "beckhoff", "倍福", "ams", "851", "plc" }),
        new(typeof(BacnetPage), "BACnet/IP", new[] { "bacnet", "whois", "对象", "属性", "47808", "楼控" }),
        new(typeof(SnmpPage), "SNMP", new[] { "snmp", "oid", "walk", "get", "community", "161" }),
        new(typeof(HttpWebSocketPage), "HTTP / WebSocket", new[] { "http", "websocket", "ws", "rest", "api", "请求" }),
        new(typeof(FrameMonitorPage), "帧抓包", new[] { "抓包", "帧", "frame", "监视", "hex", "报文", "监控" }),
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
        AttachInstanceMenus(serviceProvider);

        foreach (NavSearchEntry entry in NavEntries)
        {
            entry.Item = RootNavigation.MenuItems
                .OfType<NavigationViewItem>()
                .FirstOrDefault(item => item.TargetPageType == entry.PageType);
        }

        NavSearchHelper.Attach(
            RootNavigation,
            NavSearchBox,
            NavSearchEmptyHint,
            NavEntries.ToDictionary(entry => entry.Label, entry => entry.Keywords));

        viewModel.NavigationRequested += OnNavigationRequested;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            UpdateAboutNavIndicator();
            _updateManager.PropertyChanged += OnUpdateManagerPropertyChanged;
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(GenericDebugPage));
            }
        };
        Closed += (_, _) =>
        {
            viewModel.NavigationRequested -= OnNavigationRequested;
            _updateManager.PropertyChanged -= OnUpdateManagerPropertyChanged;
            _themeService.DetachWindow();
        };
    }

    /// <summary>为左侧导航栏的每个协议项挂载右键菜单：新建实例 / 切换实例（列出该协议已创建的实例）。</summary>
    private void AttachInstanceMenus(IServiceProvider serviceProvider)
    {
        var hostByPage = new Dictionary<Type, ISessionHost>
        {
            [typeof(GenericDebugPage)] = serviceProvider.GetRequiredService<GenericDebugHostViewModel>(),
            [typeof(ModbusPage)] = serviceProvider.GetRequiredService<ModbusHostViewModel>(),
            [typeof(S7Page)] = serviceProvider.GetRequiredService<S7HostViewModel>(),
            [typeof(FinsPage)] = serviceProvider.GetRequiredService<FinsHostViewModel>(),
            [typeof(McPage)] = serviceProvider.GetRequiredService<McHostViewModel>(),
            [typeof(OpcUaPage)] = serviceProvider.GetRequiredService<OpcUaHostViewModel>(),
            [typeof(MqttPage)] = serviceProvider.GetRequiredService<MqttHostViewModel>(),
            [typeof(EtherNetIpPage)] = serviceProvider.GetRequiredService<EtherNetIpHostViewModel>(),
            [typeof(AdsPage)] = serviceProvider.GetRequiredService<AdsHostViewModel>(),
            [typeof(BacnetPage)] = serviceProvider.GetRequiredService<BacnetHostViewModel>(),
            [typeof(SnmpPage)] = serviceProvider.GetRequiredService<SnmpHostViewModel>(),
            [typeof(HttpWebSocketPage)] = serviceProvider.GetRequiredService<HttpWebSocketHostViewModel>()
        };

        foreach (NavigationViewItem navItem in RootNavigation.MenuItems.OfType<NavigationViewItem>())
        {
            Type? pageType = navItem.TargetPageType;
            if (pageType is null || !hostByPage.TryGetValue(pageType, out ISessionHost? host))
            {
                continue;
            }

            Type capturedPage = pageType;
            var menu = new ContextMenu();
            var newInstanceItem = new MenuItem { Header = "新建实例" };
            newInstanceItem.Click += (_, _) => CreateInstanceAndNavigate(host, capturedPage);
            menu.Items.Add(newInstanceItem);
            menu.Items.Add(new System.Windows.Controls.Separator());
            var switchMenu = new MenuItem { Header = "切换实例" };
            menu.Items.Add(switchMenu);
            menu.Opened += (_, _) => RebuildInstanceMenu(switchMenu, host, capturedPage);
            navItem.ContextMenu = menu;
        }
    }

    private void CreateInstanceAndNavigate(ISessionHost host, Type pageType)
    {
        host.CreateAndActivate();
        NavigateToPage(pageType);
    }

    private void RebuildInstanceMenu(MenuItem switchMenu, ISessionHost host, Type pageType)
    {
        switchMenu.Items.Clear();
        foreach (SessionDescriptor session in host.DescribeSessions())
        {
            string tag = session.Tag;
            string header = $"{(session.IsActive ? "● " : "　　")}{session.Title}（{tag}）";
            var item = new MenuItem { Header = header };
            item.Click += (_, _) =>
            {
                host.ActivateByTag(tag);
                NavigateToPage(pageType);
            };
            switchMenu.Items.Add(item);
        }
    }

    private void NavigateToPage(Type pageType)
    {
        RootNavigation.Navigate(pageType);
        NavSearchEntry? entry = NavEntries.FirstOrDefault(e => e.PageType == pageType);
        if (entry?.Item is not null)
        {
            entry.Item.IsActive = true;
        }
    }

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

    private void NavigateTo(NavSearchEntry entry)
    {
        RootNavigation.Navigate(entry.PageType);
        if (entry.Item is not null)
        {
            entry.Item.IsActive = true;
        }
    }

    private void OnNavigationRequested(AppPage page)
    {
        Type pageType = page switch
        {
            AppPage.Modbus => typeof(ModbusPage),
            AppPage.S7 => typeof(S7Page),
            AppPage.Omron => typeof(FinsPage),
            AppPage.Mc => typeof(McPage),
            AppPage.OpcUa => typeof(OpcUaPage),
            AppPage.Mqtt => typeof(MqttPage),
            AppPage.EtherNetIp => typeof(EtherNetIpPage),
            AppPage.Ads => typeof(AdsPage),
            AppPage.Bacnet => typeof(BacnetPage),
            AppPage.Snmp => typeof(SnmpPage),
            AppPage.HttpWebSocket => typeof(HttpWebSocketPage),
            AppPage.Logs => typeof(LogPage),
            AppPage.About => typeof(AboutPage),
            AppPage.FrameMonitor => typeof(FrameMonitorPage),
            _ => typeof(GenericDebugPage)
        };
        RootNavigation.Navigate(pageType);
    }

    private void OnNavSearchCompactClick(object sender, RoutedEventArgs e) => ExpandPaneAndFocusSearch();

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

        bool ready = _updateManager.IsUpdateReadyToInstall;
        AboutUpdateDot.SetResourceReference(Shape.FillProperty, ready ? "Brush.Ok" : "Brush.Accent");
        AboutUpdateIndicator.ToolTip = stateText;
        AutomationProperties.SetName(AboutUpdateIndicator, stateText);
        AutomationProperties.SetHelpText(AboutNavItem, stateText);
        AboutNavItem.ToolTip = $"{AboutDefaultToolTip} · {stateText}";
    }
}
