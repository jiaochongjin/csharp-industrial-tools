using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class BacnetPage : Page
{
    public BacnetPage(BacnetViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
