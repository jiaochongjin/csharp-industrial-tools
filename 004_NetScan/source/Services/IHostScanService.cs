using NetScan.Core.Models;

namespace NetScan.Services;

/// <summary>按指定目标地址范围并发探测活跃 IP（可为本机网卡网段或自定义网段/范围）。</summary>
public interface IHostScanService
{
    Task<IReadOnlyList<ActiveDevice>> ScanAsync(
        NetworkAdapterInfo adapter,
        ScanTargetInfo target,
        HostScanOptions options,
        IProgress<HostScanProgress>? progress,
        CancellationToken cancellationToken);
}