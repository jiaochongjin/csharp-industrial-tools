namespace BatchPrinter.Services;

/// <summary>文件夹选择服务接口（由基础设施实现，ViewModel 不直接弹窗）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);

    IReadOnlyList<string> PickFolders(string title, string? initialDirectory, bool multiselect = false);
}