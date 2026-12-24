using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SinsegyeRteManager.Infrastructure;
using SinsegyeRteManager.Infrastructure.Logging;
using SinsegyeRteManager.Infrastructure.Theme;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views;

namespace SinsegyeRteManager;

/// <summary>
/// 应用入口：在这里完成依赖组装（基础设施/服务 → ViewModel → 视图），并兜底记录未处理异常。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private FileLogService? _logService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logService = new FileLogService("SinsegyeRte");
        DispatcherUnhandledException += (_, args) =>
        {
            _logService.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        var services = new ServiceCollection();
        services.AddSingleton<IFileLogService>(_ => _logService);
        services.AddSingleton<ISshService, SshService>();
        services.AddSingleton<IDialogService, MessageBoxDialogService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService>(_ => new ThemeService(AppThemeMode.Dark));
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        _services = services.BuildServiceProvider();

        var viewModel = _services.GetRequiredService<MainViewModel>();
        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _logService?.Dispose();
        _logService = null;
        base.OnExit(e);
    }
}
