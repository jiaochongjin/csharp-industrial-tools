namespace NetScan.Core.Models;

/// <summary>端口扫描发现的开放 TCP 端口。</summary>
public sealed class PortScanResult
{
    public int Port { get; init; }

    public string Service { get; init; } = "未知服务";

    public string Protocol { get; init; } = "TCP";

    public string State { get; init; } = "开放";

    public long ConnectMs { get; init; }

    public string ConnectTimeText => ConnectMs < 1 ? "<1 ms" : $"{ConnectMs} ms";
}