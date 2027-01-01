using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class FinsPage : Page
{
    public FinsPage(FinsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
