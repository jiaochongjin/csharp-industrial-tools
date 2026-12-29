using BatchPrinter.Core.Models;

namespace BatchPrinter.Services;

/// <summary>单文档打印引擎接口：按格式选择 PDF 直打 / PDFium 渲染 / 图片经 XPS / Office 走系统关联程序。</summary>
public interface IPrintEngine
{
    /// <summary>打印一个文档到指定打印机。</summary>
    Task PrintAsync(string path, string printerName, PrintSettings settings, CancellationToken ct);

    /// <summary>在当前文件夹与下一个文件夹之间插入一张空白纸（单面、1 份），按当前纸张/方向输出。</summary>
    Task PrintBlankSeparatorAsync(string printerName, PrintSettings settings, CancellationToken ct);
}