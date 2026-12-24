using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views;

/// <summary>输入框回车触发对应操作的共用处理（Tag 指定动作：Connect / InstallDeb / WriteSerialNumber / WriteProductModel）。</summary>
internal static class FieldEnterHelper
{
    public static void Handle(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if ((sender as FrameworkElement)?.DataContext is not MainViewModel vm)
        {
            return;
        }

        e.Handled = true;

        // 端口框等为 LostFocus 绑定，回车不会失焦，这里先强制把文本写回数据源
        if (sender is TextBox textBox)
        {
            textBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        }

        ICommand? command = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "Connect" => vm.ConnectCommand,
            "InstallDeb" => vm.InstallDebCommand,
            "WriteSerialNumber" => vm.WriteSerialNumberCommand,
            "WriteProductModel" => vm.WriteProductModelCommand,
            _ => null
        };

        if (command is not null && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}