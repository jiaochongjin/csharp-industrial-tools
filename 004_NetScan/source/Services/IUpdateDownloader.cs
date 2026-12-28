namespace NetScan.Services;

/// <summary>后台下载新版本安装包的结果。</summary>
/// <param name="Succeeded">是否下载完成。</param>
/// <param name="ErrorMessage">失败原因，成功时为 null。</param>
/// <param name="FilePath">下载后的本地文件路径，失败时为 null。</param>
public sealed record UpdateDownloadResult(bool Succeeded, string? ErrorMessage, string? FilePath)
{
    public static UpdateDownloadResult Fail(string message) => new(false, message, null);

    public static UpdateDownloadResult Ok(string filePath) => new(true, null, filePath);
}

/// <summary>后台下载新版本安装包（流式写入本地，支持进度与取消）。</summary>
public interface IUpdateDownloader
{
    /// <summary>把公开仓库发布里附带的更新资产下载到本机更新目录。</summary>
    Task<UpdateDownloadResult> DownloadAsync(
        string version,
        string assetName,
        string downloadUrl,
        IProgress<double>? progress,
        CancellationToken cancellationToken);
}

/// <summary>系统通知（Windows 托盘气泡通知）。</summary>
public interface INotificationService
{
    /// <summary>弹出系统通知；用户点击通知时执行 <paramref name="onClick"/>。</summary>
    void Notify(string title, string message, Action? onClick = null);
}