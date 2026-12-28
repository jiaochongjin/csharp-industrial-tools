using System.Windows.Controls;
using NetScan.ViewModels;

namespace NetScan.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.ChangelogEntries = NetScan.ChangelogData.Entries;
    }
}