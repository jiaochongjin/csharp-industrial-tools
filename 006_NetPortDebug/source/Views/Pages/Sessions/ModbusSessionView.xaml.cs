using System.Windows;
using System.Windows.Controls;
using NetPortDebug.ViewModels;
using NetPortDebug.Views.Windows;

namespace NetPortDebug.Views.Pages.Sessions;

public partial class ModbusSessionView : UserControl
{
    public ModbusSessionView()
    {
        InitializeComponent();
    }

    private void OnOpenSlaveDataClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ModbusViewModel viewModel)
        {
            ModbusDataWindow.ShowFor(viewModel);
        }
    }
}