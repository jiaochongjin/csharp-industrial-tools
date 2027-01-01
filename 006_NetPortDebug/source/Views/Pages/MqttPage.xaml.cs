using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class MqttPage : Page
{
    public MqttPage(MqttHostViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}