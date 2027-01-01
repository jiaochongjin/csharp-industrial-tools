using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class EtherNetIpPage : Page
{
    public EtherNetIpPage(EtherNetIpHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}