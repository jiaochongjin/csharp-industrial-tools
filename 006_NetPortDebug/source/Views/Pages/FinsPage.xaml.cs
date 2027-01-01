using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class FinsPage : Page
{
    public FinsPage(FinsHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}