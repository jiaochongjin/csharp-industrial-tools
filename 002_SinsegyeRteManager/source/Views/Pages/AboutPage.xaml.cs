using System.Windows.Controls;
using SinsegyeRteManager.ViewModels;
using Tools.Wpf.Common.Updates;

namespace SinsegyeRteManager.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel, UpdateManager updateManager)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.Manager = updateManager;
        UpdatePanel.ChangelogEntries = SinsegyeRteManager.ChangelogData.Entries;
    }
}