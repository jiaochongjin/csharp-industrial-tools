using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Tools.Wpf.Common.Logging;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 后台下载新版本安装包（公共实现）：
/// 1. 默认下载到 %LOCALAPPDATA%\{AppName}\updates\v版本\；用户在更新选项中选择了下载目录时，直接保存到所选目录；
/// 2. 优先用 HTTP Range 多线程分段下载到临时分段文件；
/// 3. GitHub 直连失败或明显过慢时，按顺序回退到备用镜像；
/// 4. 合并后校验 GitHub Release 资产 digest 中的 SHA256，校验通过才改名为正式安装包；
/// 5. 失败或取消时保留已完成分段，再次下载时从已有字节继续（服务端不支持 Range 时自动回退单流下载）。
/// </summary>
public sealed class UpdateDownloader : IUpdateDownloader
{
    private const int ChunkSize = 4 * 1024 * 1024;
    private const int MaxParallelChunks = 6;
    private const int StreamBufferSize = 131072;
    private const int StallTimeoutMs = 15000;
    private const int HeaderTimeoutMs = 15000;
    private const int DirectSpeedCheckDelayMs = 10000;
    private const long DirectMinSpeedBytesPerSecond = 512 * 1024;
    private const long SegmentedThresholdBytes = 1024 * 1024;

    /// <summary>GitHub 直连不可用/过慢时按顺序尝试的备用镜像前缀（已实测支持 Range 206）。</summary>
    private static readonly string[] DefaultMirrorPrefixes =
    {
        "https://gh-proxy.org/",
        "https://gh-proxy.com/",
        "https://ghproxy.net/"
    };

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    private readonly string _appName;
    private readonly IReadOnlyList<string> _mirrorPrefixes;

    /// <param name="appName">软件英文名，作为默认更新目录 %LOCALAPPDATA%\{appName}\updates 的目录名。</param>
    /// <param name="mirrorPrefixes">可选的自定义镜像前缀；为 null 时使用内置镜像列表，传空数组可禁用镜像回退。</param>
    public UpdateDownloader(string appName, IEnumerable<string>? mirrorPrefixes = null)
    {
        _appName = appName;
        _mirrorPrefixes = (mirrorPrefixes ?? DefaultMirrorPrefixes)
            .Where(prefix => !string.IsNullOrWhiteSpace(prefix))
            .Select(prefix => prefix.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// 未选择自定义目录时保持原默认位置：%LOCALAPPDATA%\{AppName}\updates\v版本\；
    /// 用户选择了下载目录时，直接保存到所选目录并确认目录可写。
    /// </summary>
    private string ResolveUpdateDirectory(string version, string? customDirectory)
    {
        string directory;
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            directory = customDirectory.Trim();
        }
        else
        {
            directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                _appName,
                "updates",
                "v" + version);
        }

        Directory.CreateDirectory(directory);
        string probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllBytes(probe, Array.Empty<byte>());
        }
        finally
        {
            try { if (File.Exists(probe)) File.Delete(probe); } catch { /* 忽略测试文件删除异常 */ }
        }

        return directory;
    }

    public async Task<UpdateDownloadResult> DownloadAsync(
        string version,
        string assetName,
        string downloadUrl,
        IProgress<double>? progress,
        CancellationToken cancellationToken,
        string? expectedSha256 = null,
        string? downloadDirectory = null)
    {
        try
        {
            string safeName = Path.GetFileName(assetName);
            if (string.IsNullOrWhiteSpace(safeName))
            {
                return UpdateDownloadResult.Fail("发布资产文件名为空，无法自动下载。");
            }

            string directory = ResolveUpdateDirectory(version, downloadDirectory);
            UpdateLogHub.Write(AppLogLevel.Info, $"更新包下载目录：{directory}");

            string targetPath = Path.Combine(directory, safeName);
            string partPath = targetPath + ".part";
            string metaPath = partPath + ".meta.json";

            string? expectedHash = UpdateIntegrity.NormalizeSha256(expectedSha256);
            if (!string.IsNullOrWhiteSpace(expectedSha256) && expectedHash is null)
            {
                UpdateLogHub.Write(AppLogLevel.Warn, $"提供的 SHA256 摘要格式无效（{expectedSha256}），本次下载无法进行校验");
            }
            else if (expectedHash is not null)
            {
                UpdateLogHub.Write(AppLogLevel.Info, $"更新包 SHA256：{expectedHash}");
            }
            else
            {
                UpdateLogHub.Write(AppLogLevel.Warn, "GitHub 发布未提供资产 SHA256 摘要，本次下载仅计算哈希，不做比对");
            }

            List<DownloadSource> sources = BuildSources(downloadUrl);
            List<string> errors = new();

            foreach (DownloadSource source in sources)
            {
                string? sourceError = null;
                // 镜像已下载出较多分段后偶发某一连接卡死时，优先重试当前镜像一次（分段会续传）；
                // 直连受测速限制，不原地重试，避免在慢直连上多耗一个观察窗口。
                int maxAttempts = source.UseSpeedLimit ? 1 : 2;
                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (attempt == 1)
                    {
                        UpdateLogHub.Write(AppLogLevel.Info, $"开始下载更新包（{source.Label}，{(source.UseSpeedLimit ? "直连失败或过慢时切换备用镜像" : "当前下载源")}）");
                    }
                    else
                    {
                        UpdateLogHub.Write(AppLogLevel.Info, $"重试当前下载源（{source.Label}，从已下载分段继续）");
                    }

                    var tracker = new ProgressTracker();
                    using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    Task watchdogTask = RunWatchdogAsync(tracker, source.UseSpeedLimit, attemptCts);

                    try
                    {
                        SourceOutcome outcome = await TryDownloadFromSourceAsync(
                            source,
                            version,
                            targetPath,
                            partPath,
                            metaPath,
                            expectedHash,
                            tracker,
                            progress,
                            attemptCts.Token).ConfigureAwait(false);

                        if (outcome.Success)
                        {
                            UpdateLogHub.Write(AppLogLevel.Info, $"更新包下载完成（{source.Label}）");
                            return UpdateDownloadResult.Ok(targetPath, restartedFromScratch: false, resumedFromBytes: tracker.InitialResumedBytes);
                        }

                        sourceError = outcome.Error;
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        return UpdateDownloadResult.Fail("下载已取消。");
                    }
                    catch (OperationCanceledException)
                    {
                        sourceError = tracker.AbortReason ?? "连接或下载超时";
                    }
                    catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TimeoutException)
                    {
                        sourceError = ex.Message;
                    }
                    finally
                    {
                        attemptCts.Cancel();
                        try
                        {
                            await watchdogTask.ConfigureAwait(false);
                        }
                        catch
                        {
                            // 看门狗任务已内部吞掉取消异常
                        }
                    }

                    if (attempt < maxAttempts &&
                        tracker.SessionBytes >= 4 * 1024 * 1024 &&
                        !cancellationToken.IsCancellationRequested)
                    {
                        UpdateLogHub.Write(
                            AppLogLevel.Warn,
                            $"{source.Label} 下载中断（{sourceError ?? "未知错误"}），已下载 {tracker.SessionBytes / 1024 / 1024} MB，将重试当前源");
                        continue;
                    }

                    break;
                }

                sourceError ??= "未知错误";
                errors.Add($"{source.Label}：{sourceError}");
                UpdateLogHub.Write(AppLogLevel.Warn, $"{source.Label} 下载失败：{sourceError}");

                if (cancellationToken.IsCancellationRequested)
                {
                    return UpdateDownloadResult.Fail("下载已取消。");
                }
            }

            return UpdateDownloadResult.Fail("所有下载源均失败：" + string.Join("；", errors));
        }
        catch (OperationCanceledException)
        {
            return UpdateDownloadResult.Fail("下载已取消。");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TimeoutException)
        {
            return UpdateDownloadResult.Fail("下载失败：" + ex.Message);
        }
    }

    private async Task<SourceOutcome> TryDownloadFromSourceAsync(
        DownloadSource source,
        string version,
        string targetPath,
        string partPath,
        string metaPath,
        string? expectedSha256,
        ProgressTracker tracker,
        IProgress<double>? progress,
        CancellationToken token)
    {
        bool supportsRange = false;
        long totalSize = 0;

        try
        {
            using var request = CreateRequest(source.Url, version);
            request.Headers.Range = new RangeHeaderValue(0, 0);
            using HttpResponseMessage response = await SendWithHeaderTimeoutAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.PartialContent)
            {
                supportsRange = true;
                totalSize = response.Content.Headers.ContentRange?.Length ?? 0;
                if (totalSize <= 0)
                {
                    supportsRange = false;
                }
            }
            else if (response.StatusCode == HttpStatusCode.OK)
            {
                supportsRange = false;
                totalSize = response.Content.Headers.ContentLength ?? 0;
                string? mediaType = response.Content.Headers.ContentType?.MediaType;
                if (string.Equals(mediaType, "text/html", StringComparison.OrdinalIgnoreCase))
                {
                    return SourceOutcome.Fail("下载源返回了 HTML 页面而非更新包");
                }
            }
            else
            {
                return SourceOutcome.Fail($"服务器返回 HTTP {(int)response.StatusCode}");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or TimeoutException)
        {
            return SourceOutcome.Fail(ex.Message);
        }

        tracker.MarkActivity();

        if (!supportsRange || totalSize < SegmentedThresholdBytes)
        {
            return await DownloadSingleStreamAsync(
                source.Url,
                version,
                targetPath,
                partPath,
                metaPath,
                supportsRange,
                totalSize,
                expectedSha256,
                tracker,
                progress,
                token).ConfigureAwait(false);
        }

        return await DownloadSegmentedAsync(
            source.Url,
            version,
            targetPath,
            partPath,
            metaPath,
            totalSize,
            expectedSha256,
            tracker,
            progress,
            token).ConfigureAwait(false);
    }

    private async Task<SourceOutcome> DownloadSegmentedAsync(
        string url,
        string version,
        string targetPath,
        string partPath,
        string metaPath,
        long totalSize,
        string? expectedSha256,
        ProgressTracker tracker,
        IProgress<double>? progress,
        CancellationToken token)
    {
        int chunkCount = (int)((totalSize + ChunkSize - 1) / ChunkSize);
        var meta = new ChunkMeta
        {
            TotalSize = totalSize,
            Sha256 = expectedSha256 ?? string.Empty,
            ChunkSize = ChunkSize
        };

        bool metaValid = false;
        if (File.Exists(metaPath))
        {
            try
            {
                ChunkMeta? existing = JsonSerializer.Deserialize<ChunkMeta>(File.ReadAllText(metaPath));
                metaValid = existing is not null &&
                            existing.TotalSize == totalSize &&
                            existing.ChunkSize == ChunkSize &&
                            string.Equals(existing.Sha256 ?? string.Empty, meta.Sha256, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                metaValid = false;
            }
        }

        if (!metaValid)
        {
            CleanupArtifacts(partPath, metaPath);
            try
            {
                File.WriteAllText(metaPath, JsonSerializer.Serialize(meta));
            }
            catch
            {
                // 元数据写失败不影响本次下载，仅失去跨进程续传能力
            }
        }
        else
        {
            TryDelete(partPath);
        }

        long resumedBytes = 0;
        var pendingChunks = new List<int>();
        for (int index = 0; index < chunkCount; index++)
        {
            long expectedLength = GetChunkLength(totalSize, index);
            string chunkPath = GetChunkPath(partPath, index);
            long existingLength = 0;
            if (File.Exists(chunkPath))
            {
                existingLength = new FileInfo(chunkPath).Length;
                if (existingLength > expectedLength)
                {
                    TryDelete(chunkPath);
                    existingLength = 0;
                }
            }

            resumedBytes += existingLength;
            if (existingLength < expectedLength)
            {
                pendingChunks.Add(index);
            }
        }

        tracker.SetTotal(totalSize);
        tracker.ResetProgress(resumedBytes);
        ReportProgress(tracker, progress, force: true);

        await Parallel.ForEachAsync(
            pendingChunks,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Min(MaxParallelChunks, Math.Max(1, chunkCount)),
                CancellationToken = token
            },
            async (index, ct) =>
            {
                await DownloadChunkAsync(url, version, partPath, index, totalSize, tracker, progress, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);

        for (int index = 0; index < chunkCount; index++)
        {
            long expectedLength = GetChunkLength(totalSize, index);
            string chunkPath = GetChunkPath(partPath, index);
            long actualLength = File.Exists(chunkPath) ? new FileInfo(chunkPath).Length : 0;
            if (actualLength != expectedLength)
            {
                return SourceOutcome.Fail($"分段 {index + 1}/{chunkCount} 未下载完整（{actualLength}/{expectedLength} 字节）");
            }
        }

        TryDelete(partPath);
        using IncrementalHash sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        await using (var output = new FileStream(
            partPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            StreamBufferSize,
            useAsync: true))
        {
            byte[] buffer = new byte[StreamBufferSize];
            for (int index = 0; index < chunkCount; index++)
            {
                await using var input = new FileStream(
                    GetChunkPath(partPath, index),
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    StreamBufferSize,
                    useAsync: true);
                int read;
                while ((read = await input.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                    sha.AppendData(buffer, 0, read);
                }
            }
        }

        long assembledLength = new FileInfo(partPath).Length;
        if (assembledLength != totalSize)
        {
            TryDelete(partPath);
            return SourceOutcome.Fail($"合并后文件长度不符（{assembledLength}/{totalSize} 字节）");
        }

        string actualHash = Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
        if (expectedSha256 is not null && !string.Equals(actualHash, expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            UpdateLogHub.Write(AppLogLevel.Warn, $"SHA256 校验失败：期望 {expectedSha256}，实际 {actualHash}");
            CleanupArtifacts(partPath, metaPath);
            return SourceOutcome.Fail($"SHA256 校验失败（期望 {expectedSha256[..12]}…，实际 {actualHash[..12]}…）");
        }

        LogVerified(expectedSha256, actualHash);
        File.Move(partPath, targetPath, overwrite: true);
        CleanupChunkFiles(partPath, metaPath);
        progress?.Report(100);
        return SourceOutcome.Ok();
    }

    private async Task DownloadChunkAsync(
        string url,
        string version,
        string partPath,
        int index,
        long totalSize,
        ProgressTracker tracker,
        IProgress<double>? progress,
        CancellationToken token)
    {
        long chunkStart = (long)index * ChunkSize;
        long chunkEnd = Math.Min(totalSize - 1, chunkStart + ChunkSize - 1);
        long expectedLength = chunkEnd - chunkStart + 1;
        string chunkPath = GetChunkPath(partPath, index);

        long have = File.Exists(chunkPath) ? new FileInfo(chunkPath).Length : 0;
        if (have > expectedLength)
        {
            TryDelete(chunkPath);
            have = 0;
        }

        if (have == expectedLength)
        {
            return;
        }

        using var request = CreateRequest(url, version);
        request.Headers.Range = new RangeHeaderValue(chunkStart + have, chunkEnd);
        using HttpResponseMessage response = await SendWithHeaderTimeoutAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            token).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.PartialContent)
        {
            throw new HttpRequestException($"分段下载失败：服务器返回 HTTP {(int)response.StatusCode}（需要 206）");
        }

        ContentRangeHeaderValue? range = response.Content.Headers.ContentRange;
        if (range?.From != chunkStart + have || range.To != chunkEnd)
        {
            throw new HttpRequestException(
                $"分段下载失败：返回区间不符（请求 {chunkStart + have}-{chunkEnd}，实际 {range?.From}-{range?.To}）");
        }

        await using (Stream remote = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
        await using (var local = new FileStream(
            chunkPath,
            have > 0 ? FileMode.Append : FileMode.Create,
            FileAccess.Write,
            FileShare.Read,
            StreamBufferSize,
            useAsync: true))
        {
            byte[] buffer = new byte[StreamBufferSize];
            int read;
            while ((read = await remote.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
            {
                await local.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                tracker.AddSessionBytes(read);
                ReportProgress(tracker, progress);
            }
        }

        long finalLength = new FileInfo(chunkPath).Length;
        if (finalLength != expectedLength)
        {
            throw new IOException($"分段 {index + 1} 未下载完整（{finalLength}/{expectedLength} 字节）");
        }
    }

    private async Task<SourceOutcome> DownloadSingleStreamAsync(
        string url,
        string version,
        string targetPath,
        string partPath,
        string metaPath,
        bool supportsRange,
        long probedTotal,
        string? expectedSha256,
        ProgressTracker tracker,
        IProgress<double>? progress,
        CancellationToken token)
    {
        CleanupChunkFiles(partPath, metaPath);

        long existingBytes = supportsRange && File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
        if (probedTotal > 0 && existingBytes > probedTotal)
        {
            TryDelete(partPath);
            existingBytes = 0;
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var request = CreateRequest(url, version);
            if (existingBytes > 0)
            {
                request.Headers.Range = new RangeHeaderValue(existingBytes, null);
            }

            using HttpResponseMessage response = await SendWithHeaderTimeoutAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                token).ConfigureAwait(false);

            if (existingBytes > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                TryDelete(partPath);
                existingBytes = 0;
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                return SourceOutcome.Fail($"服务器返回 HTTP {(int)response.StatusCode}");
            }

            bool resumed = existingBytes > 0 && response.StatusCode == HttpStatusCode.PartialContent;
            long startOffset = resumed ? existingBytes : 0;
            long? totalBytes = response.Content.Headers.ContentLength;
            if (resumed)
            {
                totalBytes = response.Content.Headers.ContentRange?.Length
                    ?? (totalBytes.HasValue ? startOffset + totalBytes.Value : null);
            }

            tracker.SetTotal(totalBytes is > 0 ? totalBytes.Value : 0);
            tracker.ResetProgress(startOffset);
            ReportProgress(tracker, progress, force: true);

            await using (Stream remote = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
            await using (var local = new FileStream(
                partPath,
                resumed ? FileMode.Append : FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                StreamBufferSize,
                useAsync: true))
            {
                byte[] buffer = new byte[StreamBufferSize];
                int read;
                while ((read = await remote.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
                {
                    await local.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                    tracker.AddSessionBytes(read);
                    ReportProgress(tracker, progress);
                }
            }

            long actualLength = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
            if (tracker.TotalBytes > 0 && actualLength != tracker.TotalBytes)
            {
                return SourceOutcome.Fail($"下载长度不完整（{actualLength}/{tracker.TotalBytes} 字节）");
            }

            string actualHash = await ComputeFileSha256Async(partPath, token).ConfigureAwait(false);
            if (expectedSha256 is not null && !string.Equals(actualHash, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                UpdateLogHub.Write(AppLogLevel.Warn, $"SHA256 校验失败：期望 {expectedSha256}，实际 {actualHash}");
                TryDelete(partPath);
                return SourceOutcome.Fail($"SHA256 校验失败（期望 {expectedSha256[..12]}…，实际 {actualHash[..12]}…）");
            }

            LogVerified(expectedSha256, actualHash);
            File.Move(partPath, targetPath, overwrite: true);
            progress?.Report(100);
            return SourceOutcome.Ok();
        }

        return SourceOutcome.Fail("服务器不支持断点续传且临时文件无法继续使用。");
    }

    private List<DownloadSource> BuildSources(string downloadUrl)
    {
        var sources = new List<DownloadSource>
        {
            new("直连", downloadUrl, false)
        };

        if (IsGitHubHost(downloadUrl))
        {
            foreach (string prefix in _mirrorPrefixes)
            {
                string mirrorUrl = BuildMirrorUrl(prefix, downloadUrl);
                if (!string.Equals(mirrorUrl, downloadUrl, StringComparison.OrdinalIgnoreCase))
                {
                    sources.Add(new DownloadSource("备用镜像 " + prefix.TrimEnd('/'), mirrorUrl, false));
                }
            }
        }

        if (sources.Count > 1)
        {
            sources[0] = sources[0] with { UseSpeedLimit = true };
            // 所有备用镜像也不可用时，最后再回退到不限速的 GitHub 直连，避免“明明直连能下却整体失败”。
            sources.Add(new DownloadSource("直连（不限速回退）", downloadUrl, false));
        }

        return sources;
    }

    private static bool IsGitHubHost(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        return string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
               uri.Host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildMirrorUrl(string prefix, string downloadUrl)
    {
        string trimmed = prefix.Trim();
        if (trimmed.EndsWith("/", StringComparison.Ordinal))
        {
            return trimmed + downloadUrl;
        }

        return trimmed + "/" + downloadUrl;
    }

    private HttpRequestMessage CreateRequest(string url, string version)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd($"{_appName}/{version}");
        return request;
    }

    private static async Task<HttpResponseMessage> SendWithHeaderTimeoutAsync(
        HttpRequestMessage request,
        HttpCompletionOption completionOption,
        CancellationToken token)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeoutCts.CancelAfter(HeaderTimeoutMs);
        try
        {
            return await Http.SendAsync(request, completionOption, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"等待响应超时（{HeaderTimeoutMs / 1000} 秒）");
        }
    }

    private static async Task RunWatchdogAsync(ProgressTracker tracker, bool useSpeedLimit, CancellationTokenSource attemptCts)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            while (await timer.WaitForNextTickAsync(attemptCts.Token).ConfigureAwait(false))
            {
                long now = Environment.TickCount64;

                if (now - tracker.LastActivityTicks >= StallTimeoutMs)
                {
                    tracker.SetAbortReason($"连续 {StallTimeoutMs / 1000} 秒无下载进度");
                    attemptCts.Cancel();
                    return;
                }

                if (useSpeedLimit)
                {
                    long elapsed = now - tracker.StartTicks;
                    if (elapsed >= DirectSpeedCheckDelayMs)
                    {
                        long speed = tracker.SessionBytes * 1000 / elapsed;
                        if (speed < DirectMinSpeedBytesPerSecond)
                        {
                            tracker.SetAbortReason($"直连平均速度过慢（{speed / 1024} KB/s），切换备用镜像");
                            attemptCts.Cancel();
                            return;
                        }
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 下载完成或取消时正常退出
        }
        catch
        {
            // 看门狗本身异常不能影响下载结果
        }
    }

    private static void ReportProgress(ProgressTracker tracker, IProgress<double>? progress, bool force = false)
    {
        if (progress is null)
        {
            return;
        }

        if (tracker.TotalBytes <= 0)
        {
            if (force)
            {
                progress.Report(-1);
            }

            return;
        }

        long downloaded = tracker.DownloadedBytes;
        long now = Environment.TickCount64;
        int permille = (int)Math.Min(999, downloaded * 1000 / tracker.TotalBytes);

        if (!force)
        {
            long lastTicks = Interlocked.Read(ref tracker.LastReportTicks);
            if (now - lastTicks < 150)
            {
                return;
            }
        }

        Interlocked.Exchange(ref tracker.LastReportTicks, now);
        Interlocked.Exchange(ref tracker.LastReportedPermille, permille);
        progress.Report(Math.Min(99.0, downloaded * 100.0 / tracker.TotalBytes));
    }

    private static async Task<string> ComputeFileSha256Async(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, StreamBufferSize, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void LogVerified(string? expectedSha256, string actualHash)
    {
        if (expectedSha256 is not null)
        {
            UpdateLogHub.Write(AppLogLevel.Info, $"SHA256 校验通过：{actualHash}");
        }
        else
        {
            UpdateLogHub.Write(AppLogLevel.Warn, $"下载完成，SHA256={actualHash}（发布未提供摘要，未比对）");
        }
    }

    private static long GetChunkLength(long totalSize, int index)
    {
        long start = (long)index * ChunkSize;
        return Math.Min(ChunkSize, totalSize - start);
    }

    private static string GetChunkPath(string partPath, int index) => $"{partPath}.chunk{index:D4}";

    private static void CleanupChunkFiles(string partPath, string metaPath)
    {
        TryDelete(metaPath);
        try
        {
            string? directory = Path.GetDirectoryName(partPath);
            string name = Path.GetFileName(partPath);
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(name) || !Directory.Exists(directory))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(directory, name + ".chunk*"))
            {
                TryDelete(file);
            }
        }
        catch
        {
            // 清理失败不阻塞后续下载
        }
    }

    private static void CleanupArtifacts(string partPath, string metaPath)
    {
        TryDelete(partPath);
        CleanupChunkFiles(partPath, metaPath);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 清理失败不阻塞后续下载
        }
    }

    private readonly record struct DownloadSource(string Label, string Url, bool UseSpeedLimit);

    private readonly record struct SourceOutcome(bool Success, string? Error)
    {
        public static SourceOutcome Ok() => new(true, null);

        public static SourceOutcome Fail(string error) => new(false, error);
    }

    private sealed class ChunkMeta
    {
        public long TotalSize { get; set; }

        public string Sha256 { get; set; } = string.Empty;

        public int ChunkSize { get; set; }
    }

    private sealed class ProgressTracker
    {
        private long _downloadedBytes;
        private long _sessionBytes;
        private long _lastActivityTicks = Environment.TickCount64;
        private long _startTicks = Environment.TickCount64;
        private string? _abortReason;

        public long TotalBytes { get; private set; }

        public long InitialResumedBytes { get; private set; }

        public long DownloadedBytes => Interlocked.Read(ref _downloadedBytes);

        public long SessionBytes => Interlocked.Read(ref _sessionBytes);

        public long LastActivityTicks => Interlocked.Read(ref _lastActivityTicks);

        public long StartTicks => Interlocked.Read(ref _startTicks);

        public string? AbortReason => Volatile.Read(ref _abortReason);

        internal long LastReportTicks;

        internal long LastReportedPermille = -1;

        public void SetTotal(long totalBytes) => TotalBytes = totalBytes;

        public void ResetProgress(long initialBytes)
        {
            InitialResumedBytes = initialBytes;
            Interlocked.Exchange(ref _downloadedBytes, initialBytes);
            Interlocked.Exchange(ref _sessionBytes, 0);
            Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);
            Interlocked.Exchange(ref _startTicks, Environment.TickCount64);
            Interlocked.Exchange(ref LastReportTicks, 0);
            Interlocked.Exchange(ref LastReportedPermille, -1);
        }

        public void AddSessionBytes(long bytes)
        {
            Interlocked.Add(ref _downloadedBytes, bytes);
            Interlocked.Add(ref _sessionBytes, bytes);
            Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);
        }

        public void MarkActivity() => Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);

        public void SetAbortReason(string reason) => Volatile.Write(ref _abortReason, reason);
    }
}