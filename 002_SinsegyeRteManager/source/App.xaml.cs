using System.Windows;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views;

namespace SinsegyeRteManager;

/// <summary>
/// 应用入口：在这里完成最简单的依赖组装（服务 → ViewModel → 视图）。
/// </summary>
public partial class App : Application
{
    private SshService? _sshService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _sshService = new SshService();
        var dialogService = new MessageBoxDialogService();
        var clipboardService = new ClipboardService();
        var viewModel = new MainViewModel(_sshService, dialogService, clipboardService);

        var window = new MainWindow(viewModel);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _sshService?.Dispose();
        base.OnExit(e);
    }
}
