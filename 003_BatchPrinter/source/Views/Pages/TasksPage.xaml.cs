using System.Windows.Controls;
using BatchPrinter.ViewModels;

namespace BatchPrinter.Views.Pages;

public partial class TasksPage : Page
{
    public TasksPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}