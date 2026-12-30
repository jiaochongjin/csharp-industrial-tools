using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 通过 GitHub Releases 接口查询本软件的最新发布版本（公共实现，各软件共用）。
/// 仓库为公开库，匿名访问即可读取（每小时 60 次限额，无需令牌）；
/// 仓库内多款软件共用，按发布标签前缀（如 NetScan）过滤出本软件的版本。
/// </summary>
public sealed class GitHubUpdateChecker : IUpdateChecker
{
    private readonly string _owner;
    private readonly string _repository;
    private readonly string _tagPrefix;
    private readonly string _appName;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    /// <param name="owner">GitHub 账号 / 组织。</param>
    /// <param name="repository">仓库名。</param>
    /// <param name="tagPrefix">本软件的 tag 前缀，如 NetScan。</param>
    /// <param name="appName">软件英文名，用于 User-Agent。</param>
    public GitHubUpdateChecker(string owner, string repository, string tagPrefix, string appName)
    {
        _owner = owner;
        _repository = repository;
        _tagPrefix = tagPrefix;
        _appName = appName;
    }

    public string RepositoryText => $"{_owner}/{_repository}";

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken)
    {
        string url = $"https://api.github.com/repos/{_owner}/{_repository}/releases?per_page=50";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd($"{_appName}/{currentVersion}");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

            using HttpResponseMessage response = await Http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                bool rateLimited = response.Headers.TryGetValues("X-RateLimit-Remaining", out IEnumerable<string>? remaining) &&
                                   string.Equals(remaining.FirstOrDefault(), "0", StringComparison.Ordinal);
                if (rateLimited)
                {
                    return UpdateCheckResult.Fail(
                        "GitHub 接口的匿名访问次数已达上限（每小时 60 次），请稍后再试。");
                }

                return UpdateCheckResult.Fail(
                    $"GitHub 接口拒绝了请求（HTTP {(int)response.StatusCode}），请确认仓库为公开仓库并设为可访问后重试。");
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return UpdateCheckResult.Fail(
                    "无法访问发布列表（HTTP 404）：仓库不存在或未设为公开，请确认仓库已公开后重试。");
            }

            if (!response.IsSuccessStatusCode)
            {
                return UpdateCheckResult.Fail($"GitHub 接口返回 HTTP {(int)response.StatusCode}，请稍后重试。");
            }

            return ParseReleases(body, currentVersion);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return UpdateCheckResult.Fail("已取消检查更新。");
        }
        catch (TaskCanceledException)
        {
            return UpdateCheckResult.Fail("检查更新超时（20 秒），请确认网络可访问 api.github.com 后重试。");
        }
        catch (HttpRequestException ex)
        {
            return UpdateCheckResult.Fail("网络请求失败：" + ex.Message);
        }
        catch (JsonException ex)
        {
            return UpdateCheckResult.Fail("发布信息解析失败：" + ex.Message);
        }
    }

    private UpdateCheckResult ParseReleases(string json, string currentVersion)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return UpdateCheckResult.Fail("发布信息格式不正确（不是发布列表）。");
        }

        Version? current = ParseVersion(currentVersion);
        Version? newest = null;
        DateTimeOffset? newestPublishedAt = null;
        string? newestUrl = null;
        string? newestNotes = null;
        string? newestVersionText = null;
        string? newestAssetName = null;
        string? newestAssetUrl = null;
        string? newestAssetSha256 = null;

        foreach (JsonElement release in document.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out JsonElement draftElement) && draftElement.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            string? tag = release.TryGetProperty("tag_name", out JsonElement tagElement) ? tagElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(tag))
            {
                continue;
            }

            string trimmedTag = tag.Trim();
            if (!trimmedTag.StartsWith(_tagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string versionPart = trimmedTag[_tagPrefix.Length..].Trim(' ', '-', '_', 'v', 'V');
            Version? version = ParseVersion(versionPart);
            if (version is null)
            {
                continue;
            }

            if (newest is not null && version <= newest)
            {
                continue;
            }

            newest = version;
            newestVersionText = versionPart;
            newestUrl = release.TryGetProperty("html_url", out JsonElement urlElement) ? urlElement.GetString() : null;
            newestNotes = release.TryGetProperty("body", out JsonElement bodyElement) ? bodyElement.GetString() : null;
            newestPublishedAt = null;
            if (release.TryGetProperty("published_at", out JsonElement publishedElement) &&
                publishedElement.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(publishedElement.GetString(), out DateTimeOffset published))
            {
                newestPublishedAt = published;
            }

            (newestAssetName, newestAssetUrl, newestAssetSha256) = PickAsset(release);
        }

        if (newest is null || newestVersionText is null)
        {
            return UpdateCheckResult.Fail($"仓库中还没有 {_tagPrefix}-v* 形式的发布版本，暂时无法联网获取最新版本。");
        }

        bool hasUpdate = current is null ? true : newest > current;
        return UpdateCheckResult.Ok(
            newestVersionText,
            newestPublishedAt,
            newestUrl,
            newestNotes,
            hasUpdate,
            newestAssetName,
            newestAssetUrl,
            newestAssetSha256);
    }

    /// <summary>
    /// 从发布的资产里挑一个可直接下载的文件：优先本软件配置的安装包，其次本软件的 exe / zip，再次任意 exe / zip。
    /// 发布里没有上传资产时返回 null（此时只能打开发布页面手动下载）。
    /// </summary>
    private (string? Name, string? DownloadUrl, string? Sha256) PickAsset(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return (null, null, null);
        }

        string? bestName = null;
        string? bestUrl = null;
        string? bestSha256 = null;
        int bestScore = 0;

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = asset.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : null;
            string? url = asset.TryGetProperty("browser_download_url", out JsonElement urlElement) ? urlElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            string? digest = asset.TryGetProperty("digest", out JsonElement digestElement) &&
                             digestElement.ValueKind == JsonValueKind.String
                ? digestElement.GetString()
                : null;
            string? sha256 = UpdateIntegrity.NormalizeSha256(digest);

            bool isPreferred = !string.IsNullOrWhiteSpace(_tagPrefix) &&
                               name.Contains(_tagPrefix, StringComparison.OrdinalIgnoreCase) ||
                               (name.Contains(_appName, StringComparison.OrdinalIgnoreCase));
            bool isExe = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            bool isZip = name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

            int score = 0;
            if (isPreferred && isExe) score = 5;
            else if (isPreferred && isZip) score = 3;
            else if (isExe) score = 2;
            else if (isZip) score = 1;

            if (score > bestScore)
            {
                bestScore = score;
                bestName = name;
                bestUrl = url;
                bestSha256 = sha256;
            }
        }

        return (bestName, bestUrl, bestSha256);
    }

    private static Version? ParseVersion(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string value = text.Trim().TrimStart('v', 'V');
        return Version.TryParse(value, out Version? version) ? version : null;
    }
}