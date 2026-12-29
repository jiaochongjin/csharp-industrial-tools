using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Fins.AvaloniaApp.Infrastructure;

/// <summary>文件夹选择服务接口（跨平台，ViewModel 不直接碰窗口）。</summary>
public interface IFolderPickerService
{
    Task<string?> PickFolderAsync(string title, string? initialDirectory);
}

/// <summary>使用 Avalonia StorageProvider 选择文件夹，Windows / Linux 通用。</summary>
public sealed class FolderPickerService : IFolderPickerService
{
    private TopLevel? _topLevel;

    public void Attach(TopLevel topLevel) => _topLevel = topLevel;

    public async Task<string?> PickFolderAsync(string title, string? initialDirectory)
    {
        if (_topLevel?.StorageProvider is not { CanPickFolder: true } provider)
        {
            return null;
        }

        IStorageFolder? start = null;
        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            try
            {
                start = await provider.TryGetFolderFromPathAsync(initialDirectory);
            }
            catch
            {
                start = null;
            }
        }

        var folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = start
        });

        if (folders.Count == 0)
        {
            return null;
        }

        return folders[0].TryGetLocalPath() ?? folders[0].Path.LocalPath;
    }
}