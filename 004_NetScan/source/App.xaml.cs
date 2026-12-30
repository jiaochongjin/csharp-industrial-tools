using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using NetScan.Infrastructure;
using Tools.Wpf.Common.Logging;
using NetScan.Infrastructure.Network;
using NetScan.Infrastructure.Settings;
using NetScan.Infrastructure.Theme;
using NetScan.Services;
using Tools.Wpf.Common.Updates;
using NetScan.ViewModels;
using NetScan.Views;
using NetScan.Views.Pages;

namespace NetScan;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IFileLogService? _logService;
    private IAppSettingsService? _settings;
    private MainViewModel? _viewModel;
    private UpdateManager? _updateManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        _settings = settings;
        var logService = new FileLogService("NetScan", settings.Current.LogDirectory);
        _logService = logService;
        UpdateLogHub.Sink = logService.Write;

        // 全局共享更新管理器：启动后按“自动检查”开关只检查一次；检查结果、下载任务与进度跨页面保持。
        var updateManager = UpdateManager.GetShared(new UpdateAppOptions
        {
            AppName = "NetScan",
            DisplayName = "局域网扫描工具",
            TagPrefix = "NetScan",
            AssetFileName = "NetScan.exe"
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
        services.AddSingleton<IFileLogService>(logService);
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<INetworkAdapterService, NetworkAdapterService>();
        services.AddSingleton<IHostScanService, HostScanService>();
        services.AddSingleton<IPortScanService, PortScanService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<DiscoveryPage>();
        services.AddTransient<PortScanPage>();
        // 远程桌面页保持单实例，切换页面后 VNC 连接与画面继续保留。
        services.AddSingleton<RemoteDesktopPage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();
        _serviceProvider = services.BuildServiceProvider();

        IThemeService themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.Initialize();

        var window = _serviceProvider.GetRequiredService<MainWindow>();
        MainViewModel viewModel = _serviceProvider.GetRequiredService<MainViewModel>();
        _viewModel = viewModel;
        // 更新日志同时落文件并进入运行日志页界面列表（启动自动检查在窗口显示后开始，此时 VM 已就绪）。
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