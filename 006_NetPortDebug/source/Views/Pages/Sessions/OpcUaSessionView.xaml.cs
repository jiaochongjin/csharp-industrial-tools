using System.Windows;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages.Sessions;

public partial class OpcUaSessionView : UserControl
{
    public OpcUaSessionView()
    {
        InitializeComponent();
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is OpcUaViewModel viewModel)
        {
            viewModel.Password = ((PasswordBox)sender).Password;
        }
    }

    private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is OpcUaViewModel viewModel)
        {
            viewModel.SelectedNode = e.NewValue as UaNodeItem;
        }
    }
}