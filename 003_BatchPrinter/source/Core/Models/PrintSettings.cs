using CommunityToolkit.Mvvm.ComponentModel;

namespace BatchPrinter.Core.Models;

/// <summary>打印设置（份数、纸张、方向、单双面、PDF 发送方式）。</summary>
public sealed partial class PrintSettings : ObservableObject
{
    public IReadOnlyList<string> PaperSizes { get; } = new[] { "A4", "A3", "A5", "B5", "Letter" };
    public IReadOnlyList<string> DuplexOptions { get; } = new[] { "单面", "双面（长边翻转）", "双面（短边翻转）" };

    /// <summary>打印份数 1~99。</summary>
    [ObservableProperty]
    private int _copies = 1;

    [ObservableProperty]
    private string _paperSize = "A4";

    [ObservableProperty]
    private bool _landscape;

    [ObservableProperty]
    private string _duplex = "单面";

    /// <summary>true：PDF 原始文件直接发送到打印机（不转图片，需打印机支持 PDF）；false：PDFium 渲染后打印。</summary>
    [ObservableProperty]
    private bool _directPdf = true;

    public string OrientationText => Landscape ? "横向" : "纵向";

    partial void OnCopiesChanged(int value)
    {
        // 界面输入越界时归一到 1~99
        int clamped = Math.Clamp(value, 1, 99);
        if (clamped != value)
        {
            Copies = clamped;
        }
    }

    partial void OnLandscapeChanged(bool value) => OnPropertyChanged(nameof(OrientationText));

    public PrintSettings Clone() => new()
    {
        Copies = Copies,
        PaperSize = PaperSize,
        Landscape = Landscape,
        Duplex = Duplex,
        DirectPdf = DirectPdf
    };

    public void CopyFrom(PrintSettings other)
    {
        Copies = other.Copies;
        PaperSize = other.PaperSize;
        Landscape = other.Landscape;
        Duplex = other.Duplex;
        DirectPdf = other.DirectPdf;
    }
}