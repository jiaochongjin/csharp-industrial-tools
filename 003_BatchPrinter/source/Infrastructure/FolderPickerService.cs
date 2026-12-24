namespace BatchPrinter.Infrastructure;

/// <summary>文件夹选择服务接口（由基础设施实现，ViewModel 不直接弹窗）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);
    IReadOnlyList<string> PickFolders(string title, string? initialDirectory, bool multiselect = false);
}

/// <summary>使用 .NET WPF 自带的 OpenFolderDialog 选择文件夹（支持多选）。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    public string? PickFolder(string title, string? initialDirectory)
        => PickFolders(title, initialDirectory, multiselect: false).FirstOrDefault();

    public string? PickFolder(string title, string? initialDirectory, bool multiselect)
        => PickFolders(title, initialDirectory, multiselect).FirstOrDefault();

    public IReadOnlyList<string> PickFolders(string title, string? initialDirectory, bool multiselect = false)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = title,
            Multiselect = multiselect
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && System.IO.Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FolderNames : Array.Empty<string>();
    }
}