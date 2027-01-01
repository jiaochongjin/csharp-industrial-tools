using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class McPage : Page
{
    public McPage(McHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}