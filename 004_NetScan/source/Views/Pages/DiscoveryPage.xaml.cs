using System.Windows.Controls;
using NetScan.ViewModels;

namespace NetScan.Views.Pages;

public partial class DiscoveryPage : Page
{
    public DiscoveryPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}