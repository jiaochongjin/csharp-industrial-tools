using System.Windows;
using BatchPrinter.Infrastructure;
using BatchPrinter.Infrastructure.Printing;
using BatchPrinter.Infrastructure.Settings;
using BatchPrinter.Infrastructure.Theme;
using BatchPrinter.Services;
using BatchPrinter.ViewModels;
using BatchPrinter.Views;
using BatchPrinter.Views.Pages;
using Microsoft.Extensions.DependencyInjection;
using Tools.Wpf.Common.Logging;
using Tools.Wpf.Common.Updates;

namespace BatchPrinter;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IFileLogService? _logService;
    private MainViewModel? _viewModel;
    private UpdateManager? _updateManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        var logService = new FileLogService("BatchPrinter", settings.Current.LogDirectory);
        _logService = logService;
        UpdateLogHub.Sink = logService.Write;

        DispatcherUnhandledException += (_, args) =>
        {
            logService.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        // 全局共享更新管理器：启动后按“自动检查”开关检查一次；检查结果、下载任务与进度跨页面保持
        var updateManager = UpdateManager.GetShared(new UpdateAppOptions
        {
            AppName = "BatchPrinter",
            DisplayName = "批量打印工具",
            TagPrefix = "BatchPrinter",
            AssetFileName = "BatchPrinter.exe"
        });
        _updateManager = updateManager;

        var services = new ServiceCollection();
        services.AddSingleton(updateManager);
        services.AddSingleton<IAppSettingsService>(settings);
        services.AddSingleton<IFileLogService>(logService);
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IPrintEngine, PrintEngine>();
        services.AddSingleton<IPrinterService, PrinterService>();
        services.AddSingleton<IReimburseDetector, ReimburseDetector>();
        services.AddSingleton<IBatchPrintService, BatchPrintService>();
        services.AddSingleton<IDocumentScanService, DocumentScanService>();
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
        _ = updateManager.RunStartupAutoCheckAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.Shutdown();
        UpdateManager.DisposeShared();
        _updateManager = null;
        _serviceProvider?.Dispose();
        _logService?.Dispose();
        _logService = null;
        _serviceProvider = null;
        base.OnExit(e);
    }
}