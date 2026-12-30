using System.Windows.Controls;
using NetScan.ViewModels;
using Tools.Wpf.Common.Updates;

namespace NetScan.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel, UpdateManager updateManager)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.Manager = updateManager;
        UpdatePanel.ChangelogEntries = NetScan.ChangelogData.Entries;
    }
}