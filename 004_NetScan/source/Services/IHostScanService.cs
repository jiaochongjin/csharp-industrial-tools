using NetScan.Core.Models;

namespace NetScan.Services;

/// <summary>在指定网卡的 IPv4 网段内并发探测活跃 IP。</summary>
public interface IHostScanService
{
    Task<IReadOnlyList<ActiveDevice>> ScanAsync(
        NetworkAdapterInfo adapter,
        HostScanOptions options,
        IProgress<HostScanProgress>? progress,
        CancellationToken cancellationToken);
}