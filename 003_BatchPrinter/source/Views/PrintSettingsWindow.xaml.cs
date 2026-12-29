using System.Windows.Input;
using BatchPrinter.ViewModels;
using Wpf.Ui.Controls;

namespace BatchPrinter.Views;

public partial class PrintSettingsWindow : FluentWindow
{
    public PrintSettingsWindow()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not PrintSettingsViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            vm.CancelCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            vm.ConfirmCommand.Execute(null);
            e.Handled = true;
        }
    }
}