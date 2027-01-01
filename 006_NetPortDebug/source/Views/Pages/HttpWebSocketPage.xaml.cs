using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class HttpWebSocketPage : Page
{
    public HttpWebSocketPage(HttpWebSocketHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}