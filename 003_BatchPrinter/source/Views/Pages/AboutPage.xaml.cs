using System.Windows.Controls;
using BatchPrinter.ViewModels;
using Tools.Wpf.Common.Updates;

namespace BatchPrinter.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel, UpdateManager updateManager)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.Manager = updateManager;
        UpdatePanel.ChangelogEntries = BatchPrinter.ChangelogData.Entries;
    }
}