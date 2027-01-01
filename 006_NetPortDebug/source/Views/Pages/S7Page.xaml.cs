using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class S7Page : Page
{
    public S7Page(S7HostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}