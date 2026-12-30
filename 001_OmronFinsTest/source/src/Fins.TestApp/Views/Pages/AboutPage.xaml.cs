using System.Windows.Controls;
using Fins.TestApp.ViewModels;
using Tools.Wpf.Common.Updates;

namespace Fins.TestApp.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel, UpdateManager updateManager)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.Manager = updateManager;
        UpdatePanel.ChangelogEntries = Fins.TestApp.ChangelogData.Entries;
    }
}
