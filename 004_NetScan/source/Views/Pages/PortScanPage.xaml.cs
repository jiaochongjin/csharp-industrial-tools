using System.Windows.Controls;
using NetScan.ViewModels;

namespace NetScan.Views.Pages;

public partial class PortScanPage : Page
{
    public PortScanPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}