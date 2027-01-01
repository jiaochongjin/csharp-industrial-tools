using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class ModbusPage : Page
{
    public ModbusPage(ModbusViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
