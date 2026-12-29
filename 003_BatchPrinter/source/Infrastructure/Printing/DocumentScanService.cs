using System.IO;
using BatchPrinter.Core.Printing;
using BatchPrinter.Services;
using Tools.Wpf.Common.Logging;

namespace BatchPrinter.Infrastructure.Printing;

/// <summary>文件夹递归扫描：在后台线程枚举支持格式的文档并按路径排序，不阻塞界面。</summary>
public sealed class DocumentScanService : IDocumentScanService
{
    public async Task<IReadOnlyList<ScannedDocument>> ScanAsync(
        IReadOnlyList<string> folders,
        Action<AppLogLevel, string> log,
        CancellationToken ct)
    {
        return await Task.Run<IReadOnlyList<ScannedDocument>>(() =>
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                ReturnSpecialDirectories = false
            };

            var all = new List<ScannedDocument>();
            foreach (string folder in folders)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    List<string> files = Directory.EnumerateFiles(folder, "*", options)
                        .Where(DocumentFormat.IsSupported)
                        .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                        .ToList();
                    all.AddRange(files.Select(f => new ScannedDocument(f, folder)));
                    log(AppLogLevel.Info, $"扫描文件夹“{folder}”（含子文件夹）：找到 {files.Count} 个支持文档");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log(AppLogLevel.Error, $"扫描文件夹“{folder}”失败：{ex.Message}");
                }
            }

            return all;
        }, ct);
    }
}