using Tools.Wpf.Common.Updates;
using System.Windows;
using BatchPrinter.Infrastructure;
using Tools.Wpf.Common.Logging;
using BatchPrinter.Infrastructure.Settings;
using BatchPrinter.Services;
using BatchPrinter.ViewModels;
using BatchPrinter.Views;
using BatchPrinter.Views.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace BatchPrinter;

/// <summary>
/// 应用入口：在这里完成依赖组装（基础设施/服务 → ViewModel → 视图/页面），并兜底记录未处理异常。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IFileLogService? _logService;
    private MainViewModel? _viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        var logService = new FileLogService("BatchPrinter");
        _logService = logService;
        UpdateLogHub.Sink = logService.Write;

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
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<TasksPage>();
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
        _viewModel = null;
        base.OnExit(e);
    }
}