using System.IO;
using System.Text;
using UglyToad.PdfPig;

namespace BatchPrinter.Infrastructure.Printing;

/// <summary>用 PdfPig 提取 PDF 文本（默认取前几页），用于按票据内容识别报销类型。</summary>
public static class PdfTextExtractor
{
    public static string ExtractText(string pdfPath, int maxPages = 3)
    {
        using var document = PdfDocument.Open(pdfPath);
        var sb = new StringBuilder();
        var pageNo = 0;
        foreach (var page in document.GetPages())
        {
            if (pageNo++ >= maxPages) break;
            sb.AppendLine(page.Text);
        }
        return sb.ToString();
    }
}