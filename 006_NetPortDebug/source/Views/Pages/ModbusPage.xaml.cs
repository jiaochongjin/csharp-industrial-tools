using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class ModbusPage : Page
{
    public ModbusPage(ModbusHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}