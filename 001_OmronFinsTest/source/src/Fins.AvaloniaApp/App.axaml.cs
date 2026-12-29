using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Fins.AvaloniaApp.Infrastructure;
using Fins.AvaloniaApp.Infrastructure.Logging;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.Services;
using Fins.AvaloniaApp.ViewModels;
using Fins.AvaloniaApp.Views;
using Fins.AvaloniaApp.Views.Pages;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Microsoft.Extensions.DependencyInjection;

namespace Fins.AvaloniaApp;

public partial class App : Application
{
    private ServiceProvider? _services;
    private FileLogService? _logService;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _logService = new FileLogService("FinsTest");

            Dispatcher.UIThread.UnhandledException += (_, args) =>
            {
                _logService?.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                {
                    _logService?.Write(AppLogLevel.Error, "未处理的异常：" + ex);
                }
            };

            string configDirectory = Path.Combine(AppContext.BaseDirectory, "config");
            var catalog = TagCatalog.LoadOrCreate(Path.Combine(configDirectory, "tags.json"));

            var services = new ServiceCollection();
            services.AddSingleton<IFileLogService>(_ => _logService);
            services.AddSingleton<IFolderPickerService, FolderPickerService>();
            services.AddSingleton<IThemeService>(_ => new ThemeService(AppThemeMode.System));
            services.AddSingleton<ICpuAffinityService, CpuAffinityService>();
            services.AddSingleton<OmronPlcChannel>(_ => new OmronPlcChannel(catalog, new FinsOptions()));
            services.AddSingleton(sp => new MainViewModel(
                sp.GetRequiredService<OmronPlcChannel>(),
                configDirectory,
                sp.GetRequiredService<IFileLogService>(),
                sp.GetRequiredService<IFolderPickerService>(),
                sp.GetRequiredService<IThemeService>(),
                sp.GetRequiredService<ICpuAffinityService>()));
            services.AddTransient<AxisPage>();
            services.AddTransient<CurvePage>();
            services.AddTransient<TagsPage>();
            services.AddTransient<ProbePage>();
            services.AddTransient<SequencePage>();
            services.AddTransient<LogPage>();
            services.AddTransient<AboutPage>();
            services.AddSingleton<MainWindow>();

            _services = services.BuildServiceProvider();

            _services.GetRequiredService<IThemeService>().Initialize();
            var viewModel = _services.GetRequiredService<MainViewModel>();
            var window = _services.GetRequiredService<MainWindow>();
            window.DataContext = viewModel;
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            desktop.Exit += (_, _) =>
            {
                _services?.Dispose();
                _logService?.Dispose();
                _services = null;
                _logService = null;
            };
            window.Show();
        }

        base.OnFrameworkInitializationCompleted();
    }
}