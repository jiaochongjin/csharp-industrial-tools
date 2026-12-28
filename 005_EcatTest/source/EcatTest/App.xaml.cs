using Tools.Wpf.Common.Updates;
using System.IO;
using System.Windows;
using EcatTest.Core;
using EcatTest.Infrastructure;
using EcatTest.Infrastructure.Ecat;
using EcatTest.Infrastructure.Logging;
using EcatTest.Infrastructure.Settings;
using EcatTest.Infrastructure.Theme;
using EcatTest.Services;
using EcatTest.ViewModels;
using EcatTest.Views;
using EcatTest.Views.Pages;
using Microsoft.Extensions.DependencyInjection;
using Tools.Wpf.Common.Logging;

namespace EcatTest;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private IFileLogService? _logService;
    private ILogFeedService? _logFeed;
    private IEcatMasterService? _master;
    private IFrameCaptureService? _capture;

    protected override void OnStartup(StartupEventArgs e)
    {
        EnsureBaseDirectoryBesideExecutable();
        base.OnStartup(e);

        var settings = new AppSettingsService();
        var logService = new FileLogService("EcatTest", settings.Current.LogDirectory);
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
        services.AddSingleton<ILogFeedService, LogFeedService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IEcatSessionService, EcatSessionService>();
        services.AddSingleton<IEcatMasterService, EcatMasterService>();
        services.AddSingleton<IEsiCatalogService, EsiCatalogService>();
        services.AddSingleton<IFrameCaptureService, FrameCaptureService>();
        services.AddSingleton<IThemeService, ThemeService>();

        services.AddSingleton<LogViewModel>();
        services.AddSingleton<AdapterScanViewModel>();
        services.AddSingleton<SlaveSdoViewModel>();
        services.AddSingleton<ProcessDataViewModel>();
        services.AddSingleton<FrameMonitorViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<AdapterScanPage>();
        services.AddTransient<SlaveSdoPage>();
        services.AddTransient<ProcessDataPage>();
        services.AddTransient<FrameMonitorPage>();
        services.AddTransient<LogPage>();
        services.AddTransient<AboutPage>();
        _serviceProvider = services.BuildServiceProvider();

        ILogFeedService feed = _serviceProvider.GetRequiredService<ILogFeedService>();
        _logFeed = feed;
        feed.Append(AppLogLevel.Info, $"应用启动：{AppInfo.Title} v{AppInfo.Version}（发布日期 {AppInfo.ReleaseDate}）");
        feed.Append(AppLogLevel.Info, $"日志目录：{logService.Directory}（默认：{logService.DefaultDirectory}）");

        IEcatMasterService master = _serviceProvider.GetRequiredService<IEcatMasterService>();
        _master = master;
        if (master.IsNativeLoaded)
        {
            feed.Append(AppLogLevel.Info, "SOEM 原生桥接已加载：" + master.NativeVersionText);
        }
        else
        {
            feed.Append(AppLogLevel.Error, "SOEM 原生桥接未加载：" + master.NativeVersionText);
        }

        IEsiCatalogService esi = _serviceProvider.GetRequiredService<IEsiCatalogService>();
        feed.Append(AppLogLevel.Info, $"ESI 目录：{esi.EsiDirectory}，已载入 {esi.Devices.Count} 个设备" + (esi.LoadErrors.Count > 0 ? $"（{esi.LoadErrors.Count} 项解析错误）" : ""));

        IFrameCaptureService capture = _serviceProvider.GetRequiredService<IFrameCaptureService>();
        _capture = capture;
        capture.Start();
        capture.SetMonitoring(true);
        feed.Append(AppLogLevel.Info, "报文监控服务已启动（默认开始监控 TX/RX 报文，可在“报文监控”页暂停）");

        IThemeService themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.Initialize();

        var window = _serviceProvider.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    /// <summary>
    /// 单文件发布启用 IncludeAllContentForSelfExtract 时，运行时会解压到临时目录并把
    /// AppContext.BaseDirectory 指向解压目录；这里将其改回 exe 所在目录，保证配置、日志、
    /// ESI 目录始终落在软件目录。普通构建 / 通过 dotnet 运行时不做改动。
    /// </summary>
    private static void EnsureBaseDirectoryBesideExecutable()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath)
                || !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetFileName(exePath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string? exeDir = Path.GetDirectoryName(exePath);
            if (string.IsNullOrWhiteSpace(exeDir) || !Directory.Exists(exeDir))
            {
                return;
            }

            string current = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string target = exeDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", target + Path.DirectorySeparatorChar);
        }
        catch
        {
            // 获取 exe 路径失败时保持运行时默认目录，不影响启动。
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _capture?.SetMonitoring(false);
            _capture?.Stop();
            if (_master is { IsCyclicRunning: true })
            {
                _master.StopCyclic();
            }

            _master?.CloseMaster();
            _logFeed?.Append(AppLogLevel.Info, $"应用退出：{AppInfo.Title} v{AppInfo.Version}");
        }
        catch (Exception ex)
        {
            _logService?.Write(AppLogLevel.Warn, "退出清理时发生异常：" + ex.Message);
        }

        _serviceProvider?.Dispose();
        _logService?.Dispose();
        _logService = null;
        _logFeed = null;
        _master = null;
        _capture = null;
        _serviceProvider = null;
        base.OnExit(e);
    }
}