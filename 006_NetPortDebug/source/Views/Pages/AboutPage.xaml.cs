using System.Windows.Controls;
using NetPortDebug.ViewModels;
using Tools.Wpf.Common.Updates;

namespace NetPortDebug.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel, UpdateManager updateManager)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.Manager = updateManager;
        UpdatePanel.ChangelogEntries = ChangelogData.Entries;
    }
}
