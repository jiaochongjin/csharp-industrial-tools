using System.Windows.Controls;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        UpdatePanel.ChangelogEntries = SinsegyeRteManager.ChangelogData.Entries;
    }
}