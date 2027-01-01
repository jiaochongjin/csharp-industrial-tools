using System.Windows;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Windows;

public partial class ModbusDataWindow : Window
{
    private static readonly Dictionary<ModbusViewModel, ModbusDataWindow> OpenWindows = new();

    private readonly ModbusViewModel _viewModel;

    private ModbusDataWindow(ModbusViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public static void ShowFor(ModbusViewModel viewModel)
    {
        if (OpenWindows.TryGetValue(viewModel, out var existing))
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        var window = new ModbusDataWindow(viewModel);
        var owner = Application.Current?.MainWindow;
        if (owner is not null && !ReferenceEquals(owner, window) && owner.IsLoaded) window.Owner = owner;
        OpenWindows[viewModel] = window;
        window.Closed += (_, _) => OpenWindows.Remove(viewModel);
        window.Show();
    }
}