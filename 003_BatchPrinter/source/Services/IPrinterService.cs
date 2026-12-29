namespace BatchPrinter.Services;

/// <summary>Windows 打印机枚举与打印机驱动属性。</summary>
public interface IPrinterService
{
    /// <summary>枚举本机与已连接的打印机；defaultPrinter 返回系统默认打印机（无则为 null）。</summary>
    IReadOnlyList<string> GetPrinters(out string? defaultPrinter);

    /// <summary>打开 Windows 打印机驱动属性窗口。</summary>
    void OpenPrinterProperties(string printerName);
}