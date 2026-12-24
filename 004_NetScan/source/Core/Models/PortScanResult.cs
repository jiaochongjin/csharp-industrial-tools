namespace NetScan.Core.Models;

/// <summary>端口扫描发现的结果（TCP 仅开放；UDP 含开放与开放或过滤）。</summary>
public sealed class PortScanResult
{
    public int Port { get; init; }

    public string Service { get; init; } = "未知服务";

    public string Protocol { get; init; } = "TCP";

    public string State { get; init; } = "开放";

    /// <summary>结果说明（展示在“说明”列）。</summary>
    public string Description { get; init; } = string.Empty;

    public long ConnectMs { get; init; }

    public string ConnectTimeText => ConnectMs < 1 ? "<1 ms" : $"{ConnectMs} ms";
}