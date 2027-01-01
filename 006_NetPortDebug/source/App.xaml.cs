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
        UpdateLogHub.Sink = logService.Write;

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
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        // 协议页与其 ViewModel 保持单实例：切换页面后连接与收发状态继续保留。
        services.AddSingleton<GenericDebugViewModel>();
        services.AddSingleton<ModbusViewModel>();
        services.AddSingleton<S7ViewModel>();
        services.AddSingleton<FinsViewModel>();
        services.AddSingleton<McViewModel>();
        services.AddSingleton<OpcUaViewModel>();
        services.AddSingleton<MqttViewModel>();
        services.AddSingleton<EtherNetIpViewModel>();
        services.AddSingleton<AdsViewModel>();
        services.AddSingleton<BacnetViewModel>();
        services.AddSingleton<SnmpViewModel>();
        services.AddSingleton<HttpWebSocketViewModel>();
        services.AddSingleton<FrameMonitorViewModel>();
        services.AddSingleton<GenericDebugPage>();
        services.AddSingleton<ModbusPage>();
        services.AddSingleton<S7Page>();
        services.AddSingleton<FinsPage>();
        services.AddSingleton<McPage>();
        services.AddSingleton<OpcUaPage>();
        services.AddSingleton<MqttPage>();
        services.AddSingleton<EtherNetIpPage>();
        services.AddSingleton<AdsPage>();
        services.AddSingleton<BacnetPage>();
        services.AddSingleton<SnmpPage>();
        services.AddSingleton<HttpWebSocketPage>();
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
