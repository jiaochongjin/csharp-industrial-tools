using System.IO;
using BatchPrinter.Services;

namespace BatchPrinter.Infrastructure;

/// <summary>使用 .NET WPF 自带的 OpenFolderDialog 选择文件夹（支持多选）。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory)
        => PickFolders(title, initialDirectory, multiselect: false).FirstOrDefault();

    public IReadOnlyList<string> PickFolders(string title, string? initialDirectory, bool multiselect = false)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = title,
            Multiselect = multiselect
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FolderNames : Array.Empty<string>();
    }
}