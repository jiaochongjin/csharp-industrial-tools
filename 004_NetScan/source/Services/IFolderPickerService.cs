namespace NetScan.Services;

/// <summary>选择本地文件夹（日志存储目录）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);
}