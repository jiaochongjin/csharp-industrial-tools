using System.Windows.Controls;

namespace BatchPrinter.Views.Pages;

public partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        UpdatePanel.ChangelogEntries = BatchPrinter.ChangelogData.Entries;
    }
}