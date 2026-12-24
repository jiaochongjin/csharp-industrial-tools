using System.Windows.Controls;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class CpuAllocationPage : Page
{
    public CpuAllocationPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}