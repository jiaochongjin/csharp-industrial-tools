using Tools.Wpf.Common.Logging;

namespace BatchPrinter.Services;

/// <summary>添加文件夹时扫描结果的条目（文件路径 + 所属文件夹）。</summary>
public sealed record ScannedDocument(string FilePath, string SourceFolder);

/// <summary>文件夹递归扫描服务：在后台线程枚举支持的文档，不阻塞界面。</summary>
public interface IDocumentScanService
{
    Task<IReadOnlyList<ScannedDocument>> ScanAsync(
        IReadOnlyList<string> folders,
        Action<AppLogLevel, string> log,
        CancellationToken ct);
}