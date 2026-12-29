namespace BatchPrinter.Services;

/// <summary>报销票据识别：识别火车票 / 飞机票 / 专票，未命中返回 null。</summary>
public interface IReimburseDetector
{
    /// <summary>优先扫描 PDF 文本内容识别，非 PDF 或文本未命中时回退文件名关键字；返回如“专票（PDF内容）”“火车票”“飞机票”。</summary>
    Task<string?> DetectAsync(string filePath, CancellationToken ct);
}