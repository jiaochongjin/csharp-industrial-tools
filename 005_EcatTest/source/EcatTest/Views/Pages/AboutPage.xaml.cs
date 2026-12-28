using System.Windows.Controls;
using EcatTest.ViewModels;

namespace EcatTest.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(AboutViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.ChangelogEntries = EcatTest.ChangelogData.Entries;
    }
}