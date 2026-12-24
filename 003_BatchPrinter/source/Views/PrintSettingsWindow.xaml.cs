using System.Windows;
using System.Windows.Input;

namespace BatchPrinter.Views;

public partial class PrintSettingsWindow : Window
{
    public PrintSettingsWindow()
    {
        InitializeComponent();
    }

    private void OnCopiesPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !e.Text.All(char.IsDigit);
    }
}