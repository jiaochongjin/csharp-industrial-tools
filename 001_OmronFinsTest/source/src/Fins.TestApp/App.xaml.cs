using Tools.Wpf.Common.Updates;
using System.IO;
using System.Windows;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Fins.TestApp.Infrastructure;
using Tools.Wpf.Common.Logging;
using Fins.TestApp.Infrastructure.Theme;
using Fins.TestApp.Services;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views;
using Fins.TestApp.Views.Pages;
using Microsoft.Extensions.DependencyInjection;

namespace Fins.TestApp;

public partial class App : Application
{
    private ServiceProvider? _services;
    private FileLogService? _logService;
    private UpdateManager? _updateManager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logService = new FileLogService("FinsTest");
        UpdateLogHub.Sink = _logService.Write;

        // 全局共享更新管理器：启动后按“自动检查”开关只检查一次；检查结果、下载任务与进度跨页面保持。
        var updateManager = UpdateManager.GetShared(new UpdateAppOptions
        {
            AppName = "OmronFinsTest",
            DisplayName = "欧姆龙 FINS 变量测试台",
            TagPrefix = "OmronFinsTest",
            AssetFileName = "OmronFinsTest.exe"
        });
        _updateManager = updateManager;

        DispatcherUnhandledException += (_, args) =>
        {
            _logService?.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        string configDirectory = Path.Combine(AppContext.BaseDirectory, "config");
        var catalog = TagCatalog.LoadOrCreate(Path.Combine(configDirectory, "tags.json"));

        var services = new ServiceCollection();
        services.AddSingleton(updateManager);
        services.AddSingleton<IFileLogService>(_ => _logService);
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService>(_ => new ThemeService(AppThemeMode.System));
        services.AddSingleton<OmronPlcChannel>(_ => new OmronPlcChannel(catalog, new FinsOptions()));
        services.AddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<OmronPlcChannel>(),
            configDirectory,
            sp.GetRequiredService<IFileLogService>(),
            sp.GetRequiredService<IFolderPickerService>(),
            sp.GetRequiredService<IThemeService>()));
        services.AddTransient<AxisPage>();
        services.AddTransient<CurvePage>();
        services.AddTransient<TagsPage>();
        services.AddTransient<ProbePage>();
        services.AddTransient<SequencePage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();
        services.AddSingleton<MainWindow>();

        _services = services.BuildServiceProvider();

        var viewModel = _services.GetRequiredService<MainViewModel>();
        var window = _services.GetRequiredService<MainWindow>();
        window.DataContext = viewModel;
        window.Closing += (_, _) => viewModel.Shutdown();
        // 更新日志同时落文件并进入运行日志页界面列表（启动自动检查在窗口显示后开始，此时 VM 已就绪）。
        UpdateLogHub.Sink = viewModel.AppendExternalLog;
        MainWindow = window;
        window.Show();
        _ = updateManager.RunStartupAutoCheckAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        UpdateManager.DisposeShared();
        _updateManager = null;
        _services?.Dispose();
        _logService?.Dispose();
        _logService = null;
        base.OnExit(e);
    }
}
