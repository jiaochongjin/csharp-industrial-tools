using System.IO;
using System.Windows;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Fins.TestApp.Infrastructure;
using Fins.TestApp.Infrastructure.Logging;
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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logService = new FileLogService();

        DispatcherUnhandledException += (_, args) =>
        {
            _logService?.Write(AppLogLevel.Error, "未处理的异常：" + args.Exception);
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        string configDirectory = Path.Combine(AppContext.BaseDirectory, "config");
        var catalog = TagCatalog.LoadOrCreate(Path.Combine(configDirectory, "tags.json"));

        var services = new ServiceCollection();
        services.AddSingleton<IFileLogService>(_ => _logService);
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<IThemeService>(_ => new ThemeService(AppThemeMode.Dark));
        services.AddSingleton<OmronPlcChannel>(_ => new OmronPlcChannel(catalog, new FinsOptions()));
        services.AddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<OmronPlcChannel>(),
            configDirectory,
            sp.GetRequiredService<IFileLogService>(),
            sp.GetRequiredService<IFolderPickerService>(),
            sp.GetRequiredService<IThemeService>()));
        services.AddSingleton<AxisPage>();
        services.AddSingleton<CurvePage>();
        services.AddSingleton<TagsPage>();
        services.AddSingleton<ProbePage>();
        services.AddSingleton<SequencePage>();
        services.AddSingleton<LogPage>();
        services.AddSingleton<AboutPage>();
        services.AddSingleton<MainWindow>();

        _services = services.BuildServiceProvider();

        var viewModel = _services.GetRequiredService<MainViewModel>();
        var window = _services.GetRequiredService<MainWindow>();
        window.DataContext = viewModel;
        window.Closing += (_, _) => viewModel.Shutdown();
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
