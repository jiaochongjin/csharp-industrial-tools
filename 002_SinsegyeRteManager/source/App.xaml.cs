using System.Windows;
using SinsegyeRteManager.Infrastructure;
using SinsegyeRteManager.Infrastructure.Logging;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views;

namespace SinsegyeRteManager;

/// <summary>
/// 应用入口：在这里完成依赖组装（基础设施/服务 → ViewModel → 视图），并兜底记录未处理异常。
/// </summary>
public partial class App : Application
{
    private SshService? _sshService;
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

        _sshService = new SshService();
        var dialogService = new MessageBoxDialogService();
        var clipboardService = new ClipboardService();
        var folderPicker = new FolderPickerService();
        var viewModel = new MainViewModel(_sshService, dialogService, clipboardService, _logService, folderPicker);

        var window = new MainWindow(viewModel);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _sshService?.Dispose();
        _logService?.Dispose();
        _logService = null;
        base.OnExit(e);
    }
}
