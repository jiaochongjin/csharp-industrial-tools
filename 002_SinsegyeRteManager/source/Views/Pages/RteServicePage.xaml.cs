using System.Windows.Controls;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class RteServicePage : Page
{
    public RteServicePage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}