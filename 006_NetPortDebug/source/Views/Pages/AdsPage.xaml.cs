using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class AdsPage : Page
{
    public AdsPage(AdsHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}