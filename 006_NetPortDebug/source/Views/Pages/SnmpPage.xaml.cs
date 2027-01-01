using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class SnmpPage : Page
{
    public SnmpPage(SnmpViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
