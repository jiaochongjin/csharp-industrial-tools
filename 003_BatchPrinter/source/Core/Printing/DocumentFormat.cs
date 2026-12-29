using System.IO;

namespace BatchPrinter.Core.Printing;

/// <summary>文档类型（列表图标与说明用）。</summary>
public enum DocumentKind
{
    Document,
    Pdf,
    Image
}

/// <summary>支持的打印文档格式与判断（唯一定义，界面、扫描服务、打印引擎共用）。</summary>
public static class DocumentFormat
{
    public const string SupportedFilter =
        "支持的文档|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.txt|" +
        "PDF 文档|*.pdf|图片|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Office 文档|*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx|所有文件|*.*";

    public static readonly string[] SupportedExtensions =
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff",
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt"
    };

    /// <summary>界面提示用的可读格式说明。</summary>
    public const string SupportedSummary = "PDF、图片（png / jpg / jpeg / bmp / tif / tiff）、Office（doc / docx / xls / xlsx / ppt / pptx）、txt";

    public static bool IsSupported(string path)
        => SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static bool IsPdf(string path)
        => Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    public static bool IsImage(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";

    public static DocumentKind GetKind(string path)
        => IsPdf(path) ? DocumentKind.Pdf : IsImage(path) ? DocumentKind.Image : DocumentKind.Document;
}