using BatchPrinter.Core.Models;
using Tools.Wpf.Common.Logging;

namespace BatchPrinter.Services;

/// <summary>批量打印业务编排：按列表顺序逐项打印、报销识别加倍、文件夹之间插空白分隔页。</summary>
public interface IBatchPrintService
{
    /// <summary>打印给定文档列表；进度经 progress 回报，日志经 log 回调输出。</summary>
    Task<BatchPrintResult> PrintAsync(
        IReadOnlyList<PrintJobItem> jobs,
        string printerName,
        PrintSettings settings,
        bool reimbursePrint,
        IProgress<BatchPrintProgress>? progress,
        Action<AppLogLevel, string> log,
        CancellationToken ct);
}