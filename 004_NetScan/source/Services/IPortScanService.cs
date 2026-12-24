using NetScan.Core.Models;

namespace NetScan.Services;

/// <summary>对指定 IP 的 TCP 端口进行连接探测（connect scan），仅返回开放端口。</summary>
public interface IPortScanService
{
    Task<IReadOnlyList<PortScanResult>> ScanAsync(
        string targetIp,
        IReadOnlyList<int> ports,
        PortScanOptions options,
        IProgress<PortScanProgress>? progress,
        CancellationToken cancellationToken);
}