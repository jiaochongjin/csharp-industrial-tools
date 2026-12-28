using System.Windows.Controls;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.ChangelogEntries = Fins.TestApp.ChangelogData.Entries;
    }
}
