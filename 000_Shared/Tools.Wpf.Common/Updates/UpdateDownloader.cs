using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 后台下载新版本安装包（公共实现）：流式读取到 %LOCALAPPDATA%\{AppName}\updates\v版本\ 下，
/// 先写 .part 临时文件，下载完整后再改名，避免留下半截文件被当作安装包。
/// 下载失败或切换页面时保留 .part 文件；再次下载时通过 Range 请求尝试断点续传，
/// 服务端不支持 Range（返回 200）时自动提示并从头开始下载。
/// </summary>
public sealed class UpdateDownloader : IUpdateDownloader
{
    private readonly string _appName;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    /// <param name="appName">软件英文名，作为 %LOCALAPPDATA% 下的更新目录名，如 NetScan。</param>
    public UpdateDownloader(string appName)
    {
        _appName = appName;
    }

    public async Task<UpdateDownloadResult> DownloadAsync(
        string version,
        string assetName,
        string downloadUrl,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            string safeName = Path.GetFileName(assetName);
            if (string.IsNullOrWhiteSpace(safeName))
            {
                return UpdateDownloadResult.Fail("发布资产文件名为空，无法自动下载。");
            }

            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                _appName,
                "updates",
                "v" + version);
            Directory.CreateDirectory(directory);

            string targetPath = Path.Combine(directory, safeName);
            string partPath = targetPath + ".part";

            // 最多两轮：已有 .part 但服务端返回 416（临时文件损坏/长度不符）时删除临时文件后从头再下一次
            long existingBytes = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
                request.Headers.UserAgent.ParseAdd($"{_appName}/{version}");
                if (existingBytes > 0)
                {
                    request.Headers.Range = new RangeHeaderValue(existingBytes, null);
                }

                using HttpResponseMessage response = await Http
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);

                if (existingBytes > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
                {
                    TryDelete(partPath);
                    existingBytes = 0;
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    return UpdateDownloadResult.Fail($"下载失败：服务器返回 HTTP {(int)response.StatusCode}。");
                }

                bool resumed = existingBytes > 0 && response.StatusCode == HttpStatusCode.PartialContent;
                bool restartedFromScratch = existingBytes > 0 && !resumed;
                long receivedBytes = resumed ? existingBytes : 0;
                long? totalBytes = response.Content.Headers.ContentLength;
                if (resumed)
                {
                    totalBytes = response.Content.Headers.ContentRange?.Length
                        ?? (totalBytes.HasValue ? receivedBytes + totalBytes.Value : null);
                }

                if (progress is not null)
                {
                    progress.Report(totalBytes is > 0 ? Math.Min(100, receivedBytes * 100.0 / totalBytes.Value) : (resumed ? -1 : 0));
                }

                await using (Stream remote = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
                await using (var local = new FileStream(
                    partPath,
                    resumed ? FileMode.Append : FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true))
                {
                    byte[] buffer = new byte[81920];
                    int read;
                    while ((read = await remote.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                    {
                        await local.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        receivedBytes += read;

                        if (progress is not null)
                        {
                            double percent = totalBytes is > 0
                                ? Math.Min(100, receivedBytes * 100.0 / totalBytes.Value)
                                : -1;
                            progress.Report(percent);
                        }
                    }
                }

                File.Move(partPath, targetPath, overwrite: true);
                return UpdateDownloadResult.Ok(targetPath, restartedFromScratch, resumed ? existingBytes : 0);
            }

            return UpdateDownloadResult.Fail("下载失败：服务器不支持断点续传且临时文件无法继续使用。");
        }
        catch (OperationCanceledException)
        {
            return UpdateDownloadResult.Fail("下载已取消。");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            return UpdateDownloadResult.Fail("下载失败：" + ex.Message);
        }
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
}