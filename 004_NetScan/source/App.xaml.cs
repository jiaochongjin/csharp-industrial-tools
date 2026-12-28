using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using NetScan.Infrastructure;
using Tools.Wpf.Common.Logging;
using NetScan.Infrastructure.Network;
using NetScan.Infrastructure.Notifications;
using NetScan.Infrastructure.Settings;
using NetScan.Infrastructure.Theme;
using NetScan.Infrastructure.Update;
using NetScan.Services;
using NetScan.ViewModels;
using NetScan.Views;
using NetScan.Views.Pages;

namespace NetScan;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IFileLogService? _logService;
    private MainViewModel? _viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        var logService = new FileLogService("NetScan", settings.Current.LogDirectory);
        _logService = logService;

        DispatcherUnhandledException += (_, args) =>
        {
            logService.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        var services = new ServiceCollection();
        services.AddSingleton<IAppSettingsService>(settings);
        services.AddSingleton<IFileLogService>(logService);
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<INetworkAdapterService, NetworkAdapterService>();
        services.AddSingleton<IHostScanService, HostScanService>();
        services.AddSingleton<IPortScanService, PortScanService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IUpdateChecker, GitHubUpdateChecker>();
        services.AddSingleton<IUpdateDownloader, UpdateDownloader>();
        services.AddSingleton<INotificationService, TrayNotificationService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<DiscoveryPage>();
        services.AddTransient<PortScanPage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();
        _serviceProvider = services.BuildServiceProvider();

        IThemeService themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.Initialize();

        var window = _serviceProvider.GetRequiredService<MainWindow>();
        _viewModel = _serviceProvider.GetRequiredService<MainViewModel>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Shutdown();
        _serviceProvider?.Dispose();
        _logService?.Dispose();
        _logService = null;
        _serviceProvider = null;
        base.OnExit(e);
    }
}