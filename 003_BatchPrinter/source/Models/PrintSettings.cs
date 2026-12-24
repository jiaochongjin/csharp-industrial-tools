using BatchPrinter.Mvvm;

namespace BatchPrinter.Models;

public sealed class PrintSettings : ObservableObject
{
    private int _copies = 1;
    private string _paperSize = "A4";
    private bool _landscape;
    private string _duplex = "单面";
    private bool _directPdf = true;

    public IReadOnlyList<string> PaperSizes { get; } = new[] { "A4", "A3", "A5", "B5", "Letter" };
    public IReadOnlyList<string> DuplexOptions { get; } = new[] { "单面", "双面（长边翻转）", "双面（短边翻转）" };

    /// <summary>打印份数 1~99。</summary>
    public int Copies
    {
        get => _copies;
        set
        {
            var v = Math.Clamp(value, 1, 99);
            SetProperty(ref _copies, v);
        }
    }

    public string PaperSize
    {
        get => _paperSize;
        set => SetProperty(ref _paperSize, value);
    }

    public bool Landscape
    {
        get => _landscape;
        set
        {
            if (SetProperty(ref _landscape, value)) OnPropertyChanged(nameof(OrientationText));
        }
    }

    public string OrientationText => Landscape ? "横向" : "纵向";

    public string Duplex
    {
        get => _duplex;
        set => SetProperty(ref _duplex, value);
    }

    /// <summary>true：PDF 原始文件直接发送到打印机（不转图片，需打印机支持 PDF）；false：PDFium 渲染后打印。</summary>
    public bool DirectPdf
    {
        get => _directPdf;
        set => SetProperty(ref _directPdf, value);
    }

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