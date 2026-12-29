using System.Windows.Controls;
using BatchPrinter.ViewModels;

namespace BatchPrinter.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.ChangelogEntries = BatchPrinter.ChangelogData.Entries;
    }
}