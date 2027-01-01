using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class FrameMonitorPage : Page
{
    public FrameMonitorPage(FrameMonitorViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
