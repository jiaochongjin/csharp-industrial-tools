using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class McPage : Page
{
    public McPage(McViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
