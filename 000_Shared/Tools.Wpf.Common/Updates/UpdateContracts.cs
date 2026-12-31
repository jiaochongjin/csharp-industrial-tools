using Tools.Wpf.Common.Logging;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 联网更新的公共日志出口：各软件在启动时把 UpdateLogHub.Sink 指到自己的 IFileLogService.Write，
/// 之后公共更新模块的每条检查 / 下载 / 通知日志都会写入该软件的运行日志。
/// </summary>
public static class UpdateLogHub
{
    /// <summary>日志落点；未设置时静默丢弃（不抛异常）。</summary>
    public static Action<AppLogLevel, string>? Sink { get; set; }

    public static void Write(AppLogLevel level, string message)
    {
        try
        {
            Sink?.Invoke(level, message);
        }
        catch
        {
            // 写日志失败不能影响更新流程
        }
    }
}

/// <summary>联网检查最新发布版本的结果。</summary>
public sealed record UpdateCheckResult(
    bool Succeeded,
    string? ErrorMessage,
    string? LatestVersion,
    DateTimeOffset? PublishedAt,
    string? ReleaseUrl,
    string? Notes,
    bool HasUpdate,
    string? AssetName = null,
    string? AssetDownloadUrl = null,
    string? AssetSha256 = null)
{
    public static UpdateCheckResult Fail(string message) => new(false, message, null, null, null, null, false);

    public static UpdateCheckResult Ok(
        string latestVersion,
        DateTimeOffset? publishedAt,
        string? releaseUrl,
        string? notes,
        bool hasUpdate,
        string? assetName = null,
        string? assetDownloadUrl = null,
        string? assetSha256 = null) =>
        new(true, null, latestVersion, publishedAt, releaseUrl, notes, hasUpdate, assetName, assetDownloadUrl, assetSha256);
}

/// <summary>联网查询本软件的最新发布版本。</summary>
public interface IUpdateChecker
{
    /// <summary>更新源描述，例如 owner/repo。</summary>
    string RepositoryText { get; }

    /// <summary>查询最新版本（公开仓库匿名访问，无需令牌）；网络异常不抛异常，统一以 <see cref="UpdateCheckResult"/> 返回。</summary>
    Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken);
}

/// <summary>后台下载新版本安装包的结果。</summary>
public sealed record UpdateDownloadResult(
    bool Succeeded,
    string? ErrorMessage,
    string? FilePath,
    bool RestartedFromScratch = false,
    long ResumedFromBytes = 0)
{
    public static UpdateDownloadResult Fail(string message) => new(false, message, null);

    public static UpdateDownloadResult Ok(string filePath, bool restartedFromScratch = false, long resumedFromBytes = 0) =>
        new(true, null, filePath, restartedFromScratch, resumedFromBytes);
}

/// <summary>后台下载新版本安装包（流式写入本地，支持进度与取消）。</summary>
public interface IUpdateDownloader
{
    /// <summary>把公开仓库发布里附带的更新资产下载到本机更新目录。</summary>
    /// <param name="expectedSha256">GitHub Release 资产 digest 中的 SHA256（可带 sha256: 前缀）；提供时必须校验通过才交付文件。</param>
    /// <param name="downloadDirectory">用户选择的下载目录；为空时使用默认的 %LOCALAPPDATA%\{AppName}\updates\v版本\。</param>
    Task<UpdateDownloadResult> DownloadAsync(
        string version,
        string assetName,
        string downloadUrl,
        IProgress<double>? progress,
        CancellationToken cancellationToken,
        string? expectedSha256 = null,
        string? downloadDirectory = null);
}

/// <summary>系统通知（Windows 托盘气泡通知）。</summary>
public interface INotificationService
{
    /// <summary>弹出系统通知；用户点击通知时执行 <paramref name="onClick"/>。</summary>
    void Notify(string title, string message, Action? onClick = null);
}

/// <summary>公共更新模块的软件配置：各软件在关于页的 UpdatePanel 上填写即可。</summary>
public sealed class UpdateAppOptions
{
    /// <summary>软件英文名 / exe 名（不含扩展名），如 NetScan、SinsegyeRteManager；用于 User-Agent 与下载目录。</summary>
    public required string AppName { get; init; }

    /// <summary>软件中文显示名，如“局域网扫描工具”。</summary>
    public required string DisplayName { get; init; }

    /// <summary>GitHub 发布 tag 前缀，如 NetScan（对应 tag：NetScan-v1.1.4.1）。</summary>
    public required string TagPrefix { get; init; }

    /// <summary>发布里首选的安装包资产文件名，如 NetScan.exe；留空时按 exe / zip 自动挑选。</summary>
    public string? AssetFileName { get; init; }

    public string Owner { get; init; } = "jiaochongjin";

    public string Repository { get; init; } = "csharp-industrial-tools";

    /// <summary>当前版本号；留空时读取程序集 InformationalVersion。</summary>
    public string? CurrentVersion { get; init; }
}