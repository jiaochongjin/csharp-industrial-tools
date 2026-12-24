using System.Windows.Controls;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Pages;

public partial class TagsPage : Page
{
    public TagsPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
