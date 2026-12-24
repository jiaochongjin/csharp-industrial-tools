namespace SinsegyeRteManager.Infrastructure;

/// <summary>文件夹选择服务接口（由基础设施实现，ViewModel 不直接弹窗）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);
}

/// <summary>使用 .NET WPF 自带的 OpenFolderDialog 选择文件夹。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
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