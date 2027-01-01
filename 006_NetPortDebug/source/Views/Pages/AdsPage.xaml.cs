using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class AdsPage : Page
{
    public AdsPage(AdsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
