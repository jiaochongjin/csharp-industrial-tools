using System.IO;
using Microsoft.Win32;

namespace Fins.TestApp.Infrastructure;

/// <summary>文件夹选择服务接口（由 View 层基础设施实现，ViewModel 不直接弹窗）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);
}

/// <summary>使用 .NET WPF 自带的 OpenFolderDialog 选择日志目录。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }
}