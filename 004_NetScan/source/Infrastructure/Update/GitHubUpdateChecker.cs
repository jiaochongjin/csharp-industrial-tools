using System.Net;
using System.Net.Http;
using System.Text.Json;
using NetScan.Services;

namespace NetScan.Infrastructure.Update;

/// <summary>
/// 通过 GitHub Releases 接口查询本软件的最新发布版本。
/// 仓库为公开库，匿名访问即可读取（每小时 60 次限额，无需令牌）；
/// 仓库内多款软件共用，按发布标签前缀（NetScan）过滤出本软件的版本。
/// </summary>
public sealed class GitHubUpdateChecker : IUpdateChecker
{
    private const string Owner = "jiaochongjin";
    private const string Repository = "csharp-industrial-tools";
    private const string ReleaseTagPrefix = "NetScan";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public string RepositoryText => $"{Owner}/{Repository}";

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, CancellationToken cancellationToken)
    {
        string url = $"https://api.github.com/repos/{Owner}/{Repository}/releases?per_page=50";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd($"NetScan/{currentVersion}");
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

    private static UpdateCheckResult ParseReleases(string json, string currentVersion)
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

        foreach (JsonElement release in document.RootElement.EnumerateArray())
        {
            string? tag = release.TryGetProperty("tag_name", out JsonElement tagElement) ? tagElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(tag))
            {
                continue;
            }

            string trimmedTag = tag.Trim();
            if (!trimmedTag.StartsWith(ReleaseTagPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string versionPart = trimmedTag[ReleaseTagPrefix.Length..].Trim(' ', '-', '_', 'v', 'V');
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
            if (release.TryGetProperty("published_at", out JsonElement publishedElement) &&
                publishedElement.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(publishedElement.GetString(), out DateTimeOffset published))
            {
                newestPublishedAt = published;
            }

            (newestAssetName, newestAssetUrl) = PickAsset(release);
        }

        if (newest is null || newestVersionText is null)
        {
            return UpdateCheckResult.Fail($"仓库中还没有 {ReleaseTagPrefix}-v* 形式的发布版本，暂时无法联网获取最新版本。");
        }

        bool hasUpdate = current is null ? true : newest > current;
        return UpdateCheckResult.Ok(newestVersionText, newestPublishedAt, newestUrl, newestNotes, hasUpdate, newestAssetName, newestAssetUrl);
    }

    /// <summary>
    /// 从发布的资产里挑一个可直接下载的文件：优先 NetScan 的 exe，其次本软件的 zip，再次任意 exe。
    /// 发布里没有上传资产时返回 null（此时只能打开发布页面手动下载）。
    /// </summary>
    private static (string? Name, string? DownloadUrl) PickAsset(JsonElement release)
    {
        if (!release.TryGetProperty("assets", out JsonElement assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return (null, null);
        }

        string? bestName = null;
        string? bestUrl = null;
        int bestScore = 0;

        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = asset.TryGetProperty("name", out JsonElement nameElement) ? nameElement.GetString() : null;
            string? url = asset.TryGetProperty("browser_download_url", out JsonElement urlElement) ? urlElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            bool isNetScan = name.Contains(ReleaseTagPrefix, StringComparison.OrdinalIgnoreCase);
            bool isExe = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            bool isZip = name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

            int score = 0;
            if (isNetScan && isExe) score = 4;
            else if (isNetScan && isZip) score = 3;
            else if (isExe) score = 2;
            else if (isZip) score = 1;

            if (score > bestScore)
            {
                bestScore = score;
                bestName = name;
                bestUrl = url;
            }
        }

        return (bestName, bestUrl);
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
