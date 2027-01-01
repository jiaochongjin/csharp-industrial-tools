using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class OpcUaPage : Page
{
    public OpcUaPage(OpcUaHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}