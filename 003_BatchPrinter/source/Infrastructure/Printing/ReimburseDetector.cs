using System.IO;
using System.Text.RegularExpressions;
using BatchPrinter.Core.Printing;
using BatchPrinter.Services;

namespace BatchPrinter.Infrastructure.Printing;

/// <summary>
/// 报销票据识别：优先扫描 PDF 文本内容（PdfPig），命中 增值税专用发票/铁路电子客票/航空运输电子客票行程单 等；
/// 非 PDF 或文本未命中时回退文件名关键字。
/// </summary>
public sealed class ReimburseDetector : IReimburseDetector
{
    private static readonly string[] TrainKeywords = { "火车票", "铁路", "12306", "车票" };
    private static readonly string[] FlightKeywords = { "飞机票", "机票", "航空", "航班", "电子客票" };
    private static readonly string[] SpecialInvoiceKeywords = { "专票", "增值税专用发票", "专用发票" };

    private static readonly string[] InvoiceTextKeywords = { "增值税专用发票", "专用发票", "专票" };
    private static readonly string[] TrainTextKeywords = { "铁路电子客票", "火车票", "12306", "中国铁路", "铁路客票" };
    private static readonly string[] FlightTextKeywords = { "航空运输电子客票行程单", "电子客票", "民航", "机票", "飞机票", "航班" };

    public async Task<string?> DetectAsync(string filePath, CancellationToken ct)
    {
        if (DocumentFormat.IsPdf(filePath))
        {
            try
            {
                string text = await Task.Run(() => PdfTextExtractor.ExtractText(filePath), ct).ConfigureAwait(false);
                string? byText = DetectByText(text);
                if (byText is not null)
                {
                    return byText + "（PDF内容）";
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // PDF 文本提取失败时回退文件名判断
            }
        }

        return DetectByFileName(Path.GetFileName(filePath));
    }

    /// <summary>根据文件名识别报销票据类型，返回 火车票 / 飞机票 / 专票，未命中返回 null。</summary>
    private static string? DetectByFileName(string fileName)
    {
        if (TrainKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "火车票";
        if (FlightKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "飞机票";
        if (SpecialInvoiceKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "专票";
        return null;
    }

    private static string? DetectByText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        // 去掉所有空白，兼容 PDF 提取出的字符间带空格/换行的情况
        string compact = Regex.Replace(text, @"\s+", string.Empty);
        if (InvoiceTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "专票";
        if (TrainTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "火车票";
        if (FlightTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "飞机票";
        return null;
    }
}