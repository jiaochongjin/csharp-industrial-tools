using System.Windows.Controls;
using System.Windows.Input;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class AssetInfoPage : Page
{
    public AssetInfoPage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>SN / 产品型号输入框回车直接写入。</summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e) => FieldEnterHelper.Handle(sender, e);
}