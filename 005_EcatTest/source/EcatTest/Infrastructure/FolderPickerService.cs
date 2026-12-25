using System.Windows;
using EcatTest.Services;
using Microsoft.Win32;

namespace EcatTest.Infrastructure;

public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory = null)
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

        bool? result = Application.Current?.MainWindow is { IsVisible: true } owner
            ? dialog.ShowDialog(owner)
            : dialog.ShowDialog();

        return result == true ? dialog.FolderName : null;
    }
}