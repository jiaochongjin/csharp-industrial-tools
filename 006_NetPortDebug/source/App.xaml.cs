using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using NetPortDebug.Infrastructure;
using NetPortDebug.Infrastructure.Logging;
using NetPortDebug.Infrastructure.Settings;
using NetPortDebug.Infrastructure.Theme;
using NetPortDebug.Services;
using NetPortDebug.ViewModels;
using NetPortDebug.Views;
using NetPortDebug.Views.Pages;
using Tools.Wpf.Common.Logging;
using Tools.Wpf.Common.Updates;

namespace NetPortDebug;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IAppLogService? _logService;
    private IAppSettingsService? _settings;
    private MainViewModel? _viewModel;
    private UpdateManager? _updateManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        _settings = settings;
        var logService = new AppLogService("NetPortDebug", settings.Current.LogDirectory);
        _logService = logService;

        var updateManager = UpdateManager.GetShared(new UpdateAppOptions
        {
            AppName = "NetPortDebug",
            DisplayName = "网口调试工具",
            TagPrefix = "NetPortDebug",
            AssetFileName = "NetPortDebug.exe"
        });
        _updateManager = updateManager;

        DispatcherUnhandledException += (_, args) =>
        {
            logService.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        var services = new ServiceCollection();
        services.AddSingleton(updateManager);
        services.AddSingleton<IAppSettingsService>(settings);
        services.AddSingleton<IAppLogService>(logService);
        services.AddSingleton<IFrameLogService, FrameLogService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IProtocolServiceFactory, ProtocolServiceFactory>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        // 多会话：协议 ViewModel 不再注册为 DI 单例，由各协议页的会话宿主（单例）按会话创建，
        // 同一协议页可同时新建/关闭/切换多个互不干扰的调试实例；页面本身按需解析，会话跨页面切换保留。
        services.AddSingleton<GenericDebugHostViewModel>();
        services.AddSingleton<ModbusHostViewModel>();
        services.AddSingleton<S7HostViewModel>();
        services.AddSingleton<FinsHostViewModel>();
        services.AddSingleton<McHostViewModel>();
        services.AddSingleton<OpcUaHostViewModel>();
        services.AddSingleton<MqttHostViewModel>();
        services.AddSingleton<EtherNetIpHostViewModel>();
        services.AddSingleton<AdsHostViewModel>();
        services.AddSingleton<BacnetHostViewModel>();
        services.AddSingleton<SnmpHostViewModel>();
        services.AddSingleton<HttpWebSocketHostViewModel>();
        services.AddSingleton<FrameMonitorViewModel>();
        services.AddTransient<GenericDebugPage>();
        services.AddTransient<ModbusPage>();
        services.AddTransient<S7Page>();
        services.AddTransient<FinsPage>();
        services.AddTransient<McPage>();
        services.AddTransient<OpcUaPage>();
        services.AddTransient<MqttPage>();
        services.AddTransient<EtherNetIpPage>();
        services.AddTransient<AdsPage>();
        services.AddTransient<BacnetPage>();
        services.AddTransient<SnmpPage>();
        services.AddTransient<HttpWebSocketPage>();
        services.AddSingleton<FrameMonitorPage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();
        _serviceProvider = services.BuildServiceProvider();

        IThemeService themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.Initialize();

        var window = _serviceProvider.GetRequiredService<MainWindow>();
        MainViewModel viewModel = _serviceProvider.GetRequiredService<MainViewModel>();
        _viewModel = viewModel;
        UpdateLogHub.Sink = viewModel.AppendExternalLog;
        MainWindow = window;
        window.Show();
        _ = updateManager.RunStartupAutoCheckAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Shutdown();
        _settings?.Save();
        _settings = null;
        UpdateManager.DisposeShared();
        _updateManager = null;
        _serviceProvider?.Dispose();
        _logService?.Dispose();
        _logService = null;
        _serviceProvider = null;
        base.OnExit(e);
    }
}
