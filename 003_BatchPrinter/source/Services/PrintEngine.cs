using System.Diagnostics;
using System.IO;
using System.Printing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BatchPrinter.Models;
using PDFtoImage;
using SkiaSharp;

namespace BatchPrinter.Services;

/// <summary>
/// 打印引擎：PDF 优先使用 PDFtoPrinter（NuGet）把 PDF 原始文件直接送打印机，不转图片；失败时回退 PDFium 渲染后经 XPS 输出；
/// 图片用 WPF 解码后经 XPS 输出；其他 Office 等格式调用系统关联程序的 printto 动词。
/// </summary>
public sealed class PrintEngine
{
    public const string SupportedFilter =
        "支持的文档|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.txt|" +
        "PDF 文档|*.pdf|图片|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|Office 文档|*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx|所有文件|*.*";

    public static readonly string[] SupportedExtensions =
    {
        ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff",
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt"
    };

    public static bool IsSupported(string path)
        => SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static bool IsPdf(string path)
        => Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    public static bool IsImage(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";

    public async Task PrintAsync(string path, string printerName, PrintSettings settings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (IsPdf(path))
        {
            // 默认用成熟库 PDFtoPrinter 直接打印原始 PDF（不转图片）；失败时回退到 PDFium 渲染打印
            if (settings.DirectPdf)
            {
                try
                {
                    await PrintDirectPdfAsync(path, printerName, settings, ct).ConfigureAwait(false);
                    return;
                }
                catch (OperationCanceledException) { throw; }
                catch { /* 直发失败（打印机不支持或助手异常）→ 回退渲染打印 */ }
            }
            await RenderAndPrintPdfAsync(path, printerName, settings, ct).ConfigureAwait(false);
            return;
        }
        if (IsImage(path)) { await RenderAndPrintImageAsync(path, printerName, settings, ct).ConfigureAwait(false); return; }
        await PrintViaShellAsync(path, printerName, ct).ConfigureAwait(false);
    }

    /// <summary>通过 PDFtoPrinter 库（内置 PDFtoPrinter_m.exe）直接打印 PDF 原始文件，不转图片；打印前临时应用单双面/纸张/方向设置，结束后恢复。</summary>
    private static async Task PrintDirectPdfAsync(string path, string printerName, PrintSettings settings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var printer = new PDFtoPrinter.PDFtoPrinterPrinter();
        var options = new PDFtoPrinter.PrintingOptions(printerName, path)
        {
            Copies = (uint)Math.Clamp(settings.Copies, 1, 99)
        };

        PrintTicket? originalTicket = null;
        PrintQueue? queue = null;
        try
        {
            try
            {
                using var server = new LocalPrintServer();
                queue = server.GetPrintQueue(printerName);
                queue.Refresh();
                originalTicket = queue.UserPrintTicket;
                var ticket = BuildTicket(queue, originalTicket, settings, singleSided: false);
                queue.UserPrintTicket = ticket;
            }
            catch { /* 打印票设置失败不阻止直打 */ }

            await printer.Print(options, TimeSpan.FromSeconds(120)).ConfigureAwait(false);
        }
        finally
        {
            if (queue is not null && originalTicket is not null)
            {
                try { queue.UserPrintTicket = originalTicket; } catch { }
            }
            queue?.Dispose();
        }
        ct.ThrowIfCancellationRequested();
    }

    /// <summary>在当前文件夹与下一个文件夹之间插入一张空白纸（单面、1 份），按当前纸张/方向输出。</summary>
    public Task PrintBlankSeparatorAsync(string printerName, PrintSettings settings, CancellationToken ct)
        => RunStaAsync(() =>
        {
            ct.ThrowIfCancellationRequested();
            var blankSettings = settings.Clone();
            blankSettings.Copies = 1;
            blankSettings.Duplex = "单面";
            WritePages(printerName, blankSettings, Array.Empty<BitmapSource>(), "空白分隔页", blankPage: true);
        });

    private static Task RenderAndPrintPdfAsync(string path, string printerName, PrintSettings settings, CancellationToken ct)
        => RunStaAsync(() =>
        {
            var pages = new List<BitmapSource>();
            // PDFtoImage 调用后会关闭传入的流，因此每次调用都用新的 MemoryStream，避免 "Cannot access a closed file"
            var bytes = File.ReadAllBytes(path);
            int count;
            using (var header = new MemoryStream(bytes, writable: false))
            {
                count = Conversion.GetPageCount(header);
            }
            if (count <= 0) throw new InvalidOperationException("PDF 文件没有可打印的页面。");
            for (var i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();
                using var pdf = new MemoryStream(bytes, writable: false);
                using var bitmap = Conversion.ToImage(pdf, page: i, options: new PDFtoImage.RenderOptions(Dpi: 300));
                pages.Add(ToBitmapSource(bitmap));
            }

            WritePages(printerName, settings, pages, path);
        });

    private static Task RenderAndPrintImageAsync(string path, string printerName, PrintSettings settings, CancellationToken ct)
        => RunStaAsync(() =>
        {
            ct.ThrowIfCancellationRequested();
            var decoder = BitmapDecoder.Create(new Uri(path, UriKind.Absolute), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var pages = new List<BitmapSource>();
            foreach (var frame in decoder.Frames)
            {
                var src = frame.Clone();
                src.Freeze();
                pages.Add(src);
            }
            if (pages.Count == 0) throw new InvalidOperationException("图片没有可打印的内容。");
            WritePages(printerName, settings, pages, path);
        });

    private static Task PrintViaShellAsync(string path, string printerName, CancellationToken ct)
        => Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            var psi = new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "printto",
                Arguments = $"\"{path}\" \"{printerName}\""
            };
            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("无法启动关联的打印程序。");
            if (!proc.WaitForExit(60000))
            {
                // 部分 Office 程序会拉起子进程立即退出，超时不强制判失败
                try { if (!proc.HasExited) proc.Kill(); } catch { }
            }
            else if (proc.ExitCode != 0)
            {
                throw new InvalidOperationException($"系统打印程序返回错误码 {proc.ExitCode}，请确认已安装该格式的阅读器（如 Office/WPS）。");
            }
        }, ct);

    private static BitmapSource ToBitmapSource(SKBitmap bitmap)
    {
        using var ms = new MemoryStream();
        using (var data = SKImage.FromBitmap(bitmap))
        using (var encoded = data.Encode(SKEncodedImageFormat.Png, 100))
        {
            encoded.SaveTo(ms);
        }
        ms.Position = 0;
        var img = new BitmapImage();
        img.BeginInit();
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.StreamSource = ms;
        img.EndInit();
        img.Freeze();
        return img;
    }

    /// <summary>根据纸张/方向生成 FixedDocument 并通过 XPS 打印管线发送到指定打印机；blankPage=true 时输出一张空白页。</summary>
    private static void WritePages(string printerName, PrintSettings settings, IReadOnlyList<BitmapSource> pages, string path, bool blankPage = false)
    {
        var (paperW, paperH, mediaName) = GetPaper(settings.PaperSize);
        var copies = blankPage ? 1 : Math.Clamp(settings.Copies, 1, 99);
        var pageW = settings.Landscape ? paperH : paperW;
        var pageH = settings.Landscape ? paperW : paperH;

        var doc = new FixedDocument();
        doc.DocumentPaginator.PageSize = new Size(pageW, pageH);

        if (blankPage)
        {
            var blank = new FixedPage { Width = pageW, Height = pageH, Background = Brushes.White };
            var blankSize = new Size(pageW, pageH);
            blank.Measure(blankSize);
            blank.Arrange(new Rect(blankSize));
            blank.UpdateLayout();
            var blankContent = new PageContent();
            ((IAddChild)blankContent).AddChild(blank);
            doc.Pages.Add(blankContent);
        }

        const double margin = 18;
        foreach (var source in Enumerable.Repeat(pages, copies).SelectMany(p => p))
        {
            var page = new FixedPage
            {
                Width = pageW,
                Height = pageH,
                Background = Brushes.White
            };
            var image = new Image
            {
                Source = source,
                Stretch = Stretch.Uniform,
                Width = Math.Max(1, pageW - margin * 2),
                Height = Math.Max(1, pageH - margin * 2)
            };
            FixedPage.SetLeft(image, margin);
            FixedPage.SetTop(image, margin);
            page.Children.Add(image);

            var size = new Size(pageW, pageH);
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();

            var content = new PageContent();
            ((IAddChild)content).AddChild(page);
            doc.Pages.Add(content);
        }

        using var server = new LocalPrintServer();
        var queue = server.GetPrintQueue(printerName);
        queue.Refresh();

        var originalTicket = queue.UserPrintTicket;
        var validatedTicket = BuildTicket(queue, originalTicket, settings, singleSided: blankPage);
        try
        {
            queue.UserPrintTicket = validatedTicket;
            queue.CurrentJobSettings.Description = blankPage ? "批量打印 - 空白分隔页" : $"批量打印 - {Path.GetFileName(path)}";
            var writer = PrintQueue.CreateXpsDocumentWriter(queue);
            writer.Write(doc);
        }
        finally
        {
            // 打印完成后恢复打印机原本的默认设置，避免把单面等设置永久写进打印机属性
            if (originalTicket is not null)
            {
                try { queue.UserPrintTicket = originalTicket; } catch { }
            }
        }
    }

    /// <summary>根据界面设置构造打印票并校验，默认单面（除非用户选了双面）。</summary>
    private static PrintTicket BuildTicket(PrintQueue queue, PrintTicket? baseTicketIn, PrintSettings settings, bool singleSided)
    {
        var (paperW, paperH, mediaName) = GetPaper(settings.PaperSize);
        var baseTicket = baseTicketIn ?? queue.DefaultPrintTicket;
        var delta = baseTicket.Clone();
        delta.PageOrientation = settings.Landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
        delta.PageMediaSize = new PageMediaSize(mediaName, paperW, paperH);
        delta.Duplexing = singleSided
            ? Duplexing.OneSided
            : settings.Duplex switch
            {
                "双面（长边翻转）" => Duplexing.TwoSidedLongEdge,
                "双面（短边翻转）" => Duplexing.TwoSidedShortEdge,
                _ => Duplexing.OneSided
            };
        return queue.MergeAndValidatePrintTicket(baseTicket, delta).ValidatedPrintTicket;
    }

    private static (double Width, double Height, PageMediaSizeName Name) GetPaper(string paper) => paper switch
    {
        "A3" => (1122.5, 1587.4, PageMediaSizeName.ISOA3),
        "A5" => (559.4, 793.7, PageMediaSizeName.ISOA5),
        "B5" => (692.9, 984.3, PageMediaSizeName.JISB5),
        "Letter" => (816, 1056, PageMediaSizeName.NorthAmericaLetter),
        _ => (793.7, 1122.5, PageMediaSizeName.ISOA4)
    };

    private static Task RunStaAsync(Action action)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                tcs.TrySetResult();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }
}