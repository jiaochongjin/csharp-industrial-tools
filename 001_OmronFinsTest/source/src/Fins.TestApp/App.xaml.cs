using System.IO;
using System.Windows;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Tags;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views;

namespace Fins.TestApp;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "未处理的异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        string configDirectory = Path.Combine(AppContext.BaseDirectory, "config");
        var catalog = TagCatalog.LoadOrCreate(Path.Combine(configDirectory, "tags.json"));
        var channel = new OmronPlcChannel(catalog, new FinsOptions());
        var viewModel = new MainViewModel(channel, configDirectory);

        var window = new MainWindow { DataContext = viewModel };
        window.Closing += (_, _) => viewModel.Shutdown();
        MainWindow = window;
        window.Show();
    }
}
