using System.IO;
using System.Windows;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Fins.TestApp.Infrastructure;
using Fins.TestApp.Infrastructure.Logging;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views;

namespace Fins.TestApp;

public partial class App : Application
{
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
        var channel = new OmronPlcChannel(catalog, new FinsOptions());
        var folderPicker = new FolderPickerService();
        var viewModel = new MainViewModel(channel, configDirectory, _logService, folderPicker);

        var window = new MainWindow { DataContext = viewModel };
        window.Closing += (_, _) => viewModel.Shutdown();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logService?.Dispose();
        _logService = null;
        base.OnExit(e);
    }
}
