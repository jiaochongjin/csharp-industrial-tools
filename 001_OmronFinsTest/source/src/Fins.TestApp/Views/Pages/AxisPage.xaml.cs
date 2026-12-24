using System.Windows.Controls;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Pages;

public partial class AxisPage : Page
{
    public AxisPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
