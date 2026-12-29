using BatchPrinter.Core.Models;
using BatchPrinter.Services;
using Tools.Wpf.Common.Logging;

namespace BatchPrinter.Infrastructure.Printing;

/// <summary>
/// 批量打印编排（原 MainViewModel 中的打印流程下沉到服务层）：
/// 按列表顺序逐项打印 → 开启“报销打印”时先识别票据并自动打印 2 份 → 一个文件夹的文档打印完且下一项属于另一个文件夹时插入 1 张空白分隔页。
/// 方法内不加 ConfigureAwait(false)，进度与文档状态在 UI 线程回调。
/// </summary>
public sealed class BatchPrintService : IBatchPrintService
{
    private readonly IPrintEngine _engine;
    private readonly IReimburseDetector _reimburseDetector;

    public BatchPrintService(IPrintEngine engine, IReimburseDetector reimburseDetector)
    {
        _engine = engine;
        _reimburseDetector = reimburseDetector;
    }

    public async Task<BatchPrintResult> PrintAsync(
        IReadOnlyList<PrintJobItem> jobs,
        string printerName,
        PrintSettings settings,
        bool reimbursePrint,
        IProgress<BatchPrintProgress>? progress,
        Action<AppLogLevel, string> log,
        CancellationToken ct)
    {
        int total = jobs.Count;
        int success = 0;
        int failed = 0;

        foreach (PrintJobItem job in jobs)
        {
            job.Status = PrintStatus.Pending;
            job.Message = null;
        }

        for (int i = 0; i < total; i++)
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            PrintJobItem item = jobs[i];
            progress?.Report(new BatchPrintProgress(total, i, success, failed, i, item.FileName));
            item.Status = PrintStatus.Printing;

            try
            {
                PrintSettings itemSettings = settings;
                if (reimbursePrint)
                {
                    string? reimburseType = await _reimburseDetector.DetectAsync(item.FilePath, ct);
                    if (reimburseType is not null)
                    {
                        PrintSettings twoCopies = settings.Clone();
                        twoCopies.Copies = 2;
                        itemSettings = twoCopies;
                        log(AppLogLevel.Info, $"报销打印：{item.FileName} 识别为{reimburseType}，打印 2 份");
                    }
                }

                await _engine.PrintAsync(item.FilePath, printerName, itemSettings, ct);
                item.Status = PrintStatus.Printed;
                success++;
                log(AppLogLevel.Info, $"打印成功：{item.FileName}");
            }
            catch (OperationCanceledException)
            {
                item.Status = PrintStatus.Pending;
                break;
            }
            catch (Exception ex)
            {
                item.Status = PrintStatus.Failed;
                item.Message = ex.Message;
                failed++;
                log(AppLogLevel.Error, $"打印失败：{item.FileName}，原因：{ex.Message}");
            }

            progress?.Report(new BatchPrintProgress(total, i + 1, success, failed, null, null));

            // 分组插入空白分隔页：属于某个文件夹的文档打印完、且下一个待打印文档属于另一个文件夹时，插入一张空白纸
            if (!ct.IsCancellationRequested && i < total - 1)
            {
                PrintJobItem next = jobs[i + 1];
                string? curFolder = item.SourceFolder;
                string? nextFolder = next.SourceFolder;
                bool folderChanged = !string.Equals(curFolder, nextFolder, StringComparison.OrdinalIgnoreCase);
                if (folderChanged && !string.IsNullOrEmpty(curFolder))
                {
                    try
                    {
                        await _engine.PrintBlankSeparatorAsync(printerName, settings, ct);
                        log(AppLogLevel.Info, $"文件夹“{curFolder}”打印完成，已插入 1 张空白分隔页");
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        log(AppLogLevel.Error, $"插入空白分隔页失败：{ex.Message}");
                    }
                }
            }
        }

        return new BatchPrintResult(total, success, failed, ct.IsCancellationRequested);
    }
}