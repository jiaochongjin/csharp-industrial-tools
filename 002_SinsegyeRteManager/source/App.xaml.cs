using Tools.Wpf.Common.Updates;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SinsegyeRteManager.Infrastructure;
using SinsegyeRteManager.Infrastructure.Monitoring;
using Tools.Wpf.Common.Logging;
using SinsegyeRteManager.Infrastructure.Settings;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views;
using SinsegyeRteManager.Views.Pages;

namespace SinsegyeRteManager;

/// <summary>
/// 应用入口：在这里完成依赖组装（基础设施/服务 → ViewModel → 视图/页面），并兜底记录未处理异常。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private FileLogService? _logService;
    private MainViewModel? _viewModel;
    private PerformanceMonitorViewModel? _monitorViewModel;
    private UpdateManager? _updateManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settings = new AppSettingsService();
        _logService = new FileLogService("SinsegyeRte");
        UpdateLogHub.Sink = _logService.Write;
        DispatcherUnhandledException += (_, args) =>
        {
            _logService.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        // 全局共享更新管理器：启动后按“自动检查”开关检查一次；检查结果、下载任务与进度跨页面保持
        var updateManager = UpdateManager.GetShared(new UpdateAppOptions
        {
            AppName = "SinsegyeRteManager",
            DisplayName = "Sinsegye RTE 控制器管理工具",
            TagPrefix = "SinsegyeRteManager",
            AssetFileName = "SinsegyeRteManager.exe"
        });
        _updateManager = updateManager;

        var services = new ServiceCollection();
        services.AddSingleton(updateManager);
        services.AddSingleton<IAppSettingsService>(settings);
        services.AddSingleton<IFileLogService>(_ => _logService);
        services.AddSingleton<ISshService, SshService>();
        services.AddSingleton<IDialogService, MessageBoxDialogService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ICpuMonitorService, CpuMonitorService>();
        services.AddSingleton<IHardwareInfoService, HardwareInfoService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<PerformanceMonitorViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<RteServicePage>();
        services.AddTransient<DebInstallPage>();
        services.AddTransient<AssetInfoPage>();
        services.AddTransient<CpuAllocationPage>();
        services.AddTransient<PerformanceMonitorPage>();
        // 远程桌面页保持单实例，切换页面后 VNC 连接与画面继续保留。
        services.AddSingleton<RemoteDesktopPage>();
        services.AddTransient<TerminalPage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();

        _services = services.BuildServiceProvider();

        IThemeService themeService = _services.GetRequiredService<IThemeService>();
        themeService.Initialize();

        _viewModel = _services.GetRequiredService<MainViewModel>();
        _monitorViewModel = _services.GetRequiredService<PerformanceMonitorViewModel>();
        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
        _ = updateManager.RunStartupAutoCheckAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _monitorViewModel?.Shutdown();
        _viewModel?.Shutdown();
        UpdateManager.DisposeShared();
        _updateManager = null;
        _services?.Dispose();
        _logService?.Dispose();
        _logService = null;
        _services = null;
        _monitorViewModel = null;
        _viewModel = null;
        base.OnExit(e);
    }
}