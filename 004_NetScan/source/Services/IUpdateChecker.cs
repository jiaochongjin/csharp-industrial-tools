namespace NetScan.Services;

/// <summary>联网检查最新发布版本的结果。</summary>
/// <param name="Succeeded">是否成功拿到了发布信息（网络、鉴权、解析都正常）。</param>
/// <param name="ErrorMessage">失败原因，成功时为 null。</param>
/// <param name="LatestVersion">最新版本号，形如 1.1.4.0。</param>
/// <param name="PublishedAt">最新版本的发布时间。</param>
/// <param name="ReleaseUrl">发布页面地址，用于“下载新版本”。</param>
/// <param name="Notes">发布说明正文。</param>
/// <param name="HasUpdate">最新版本是否高于当前版本。</param>
/// <param name="AssetName">可下载资产的文件名（发布里附带的 exe / zip），没有则为 null。</param>
/// <param name="AssetDownloadUrl">可下载资产的下载地址，没有则为 null。</param>
public sealed record UpdateCheckResult(
    bool Succeeded,
    string? ErrorMessage,
    string? LatestVersion,
    DateTimeOffset? PublishedAt,
    string? ReleaseUrl,
    string? Notes,
    bool HasUpdate,
    string? AssetName = null,
    string? AssetDownloadUrl = null)
{
    public static UpdateCheckResult Fail(string message) => new(false, message, null, null, null, null, false);

    public static UpdateCheckResult Ok(
        string latestVersion,
        DateTimeOffset? publishedAt,
        string? releaseUrl,
        string? notes,
        bool hasUpdate,
        string? assetName = null,
        string? assetDownloadUrl = null) =>
        new(true, null, latestVersion, publishedAt, releaseUrl, notes, hasUpdate, assetName, assetDownloadUrl);
}

/// <summary>联网查询本软件的最新发布版本。</summary>
public interface IUpdateChecker
{
    /// <summary>更新源描述，例如 owner/repo。</summary>
    string RepositoryText { get; }

    /// <summary>查询最新版本（公开仓库匿名访问，无需令牌）；网络异常不抛异常，统一以 <see cref="UpdateCheckResult"/> 返回。</summary>
    Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken);
}