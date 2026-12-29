using System.Diagnostics;
using System.Printing;
using BatchPrinter.Services;

namespace BatchPrinter.Infrastructure.Printing;

/// <summary>Windows 打印机枚举（本机与已连接）与打印机驱动属性窗口。</summary>
public sealed class PrinterService : IPrinterService
{
    /// <summary>枚举本机与已连接的打印机。</summary>
    public IReadOnlyList<string> GetPrinters(out string? defaultPrinter)
    {
        var list = new List<string>();
        defaultPrinter = null;
        try
        {
            using var server = new LocalPrintServer();
            defaultPrinter = server.DefaultPrintQueue?.FullName;
            foreach (var q in server.GetPrintQueues(new[] { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections }))
            {
                if (!string.IsNullOrWhiteSpace(q.FullName)) list.Add(q.FullName);
            }
        }
        catch
        {
            // 打印后台服务未启动等情况返回空列表
        }

        return list;
    }

    /// <summary>打开 Windows 打印机驱动属性窗口。</summary>
    public void OpenPrinterProperties(string printerName)
    {
        Process.Start(new ProcessStartInfo("rundll32.exe", $"printui.dll,PrintUIEntry /p /n \"{printerName}\"")
        {
            UseShellExecute = true
        });
    }
}