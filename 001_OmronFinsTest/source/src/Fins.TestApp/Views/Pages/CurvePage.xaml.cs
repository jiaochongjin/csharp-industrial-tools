using System.Windows.Controls;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Pages;

public partial class CurvePage : Page
{
    public CurvePage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
