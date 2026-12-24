using System.Windows.Controls;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Pages;

public partial class ProbePage : Page
{
    public ProbePage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
