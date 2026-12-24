using System.Windows.Controls;
using System.Windows.Input;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class DebInstallPage : Page
{
    public DebInstallPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>DEB 路径框回车直接上传并安装。</summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e) => FieldEnterHelper.Handle(sender, e);
}