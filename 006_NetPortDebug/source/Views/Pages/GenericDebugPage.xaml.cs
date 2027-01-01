using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class GenericDebugPage : Page
{
    public GenericDebugPage(GenericDebugHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}