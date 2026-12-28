using System.Windows.Controls;

namespace SinsegyeRteManager.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        UpdatePanel.ChangelogEntries = SinsegyeRteManager.ChangelogData.Entries;
    }
}