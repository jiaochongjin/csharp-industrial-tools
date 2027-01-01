using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class EtherNetIpPage : Page
{
    public EtherNetIpPage(EtherNetIpViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
