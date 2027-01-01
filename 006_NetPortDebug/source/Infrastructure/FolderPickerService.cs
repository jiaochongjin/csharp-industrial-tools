using System.IO;
using System.Windows;
using Microsoft.Win32;
using NetPortDebug.Services;

namespace NetPortDebug.Infrastructure;

/// <summary>基于 WPF OpenFolderDialog 的文件夹选择器（.NET 8+ 内置）。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FolderName : null;
    }
}