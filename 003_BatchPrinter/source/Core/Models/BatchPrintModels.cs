namespace BatchPrinter.Core.Models;

/// <summary>批量打印进度快照：Completed 为已处理完成（成功或失败）的文档数。</summary>
/// <param name="Total">本次批量打印的文档总数。</param>
/// <param name="Completed">已处理完成的文档数。</param>
/// <param name="SuccessCount">成功数。</param>
/// <param name="FailedCount">失败数。</param>
/// <param name="CurrentIndex">正在打印的文档序号（从 0 开始）；无正在打印时为 null。</param>
/// <param name="CurrentFileName">正在打印的文档文件名；无则为 null。</param>
public sealed record BatchPrintProgress(
    int Total,
    int Completed,
    int SuccessCount,
    int FailedCount,
    int? CurrentIndex,
    string? CurrentFileName);

/// <summary>批量打印结果汇总。</summary>
public sealed record BatchPrintResult(int Total, int SuccessCount, int FailedCount, bool Cancelled);