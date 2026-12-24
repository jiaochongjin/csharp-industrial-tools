using System.Windows;
using Microsoft.Win32;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 对话框服务：让 ViewModel 不直接依赖 WPF 控件。
/// </summary>
public interface IDialogService
{
    bool Confirm(string message, string title = "确认");

    /// <summary>选择本地文件，取消时返回 null。</summary>
    string? PickOpenFile(string title, string filter);
}

public sealed class MessageBoxDialogService : IDialogService
{
    public bool Confirm(string message, string title = "确认")
    {
        return MessageBox.Show(
                   message,
                   title,
                   MessageBoxButton.OKCancel,
                   MessageBoxImage.Warning,
                   MessageBoxResult.Cancel) == MessageBoxResult.OK;
    }

    public string? PickOpenFile(string title, string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            CheckFileExists = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}