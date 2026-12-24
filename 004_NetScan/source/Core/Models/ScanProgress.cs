namespace NetScan.Core.Models;

/// <summary>活跃 IP 扫描参数。</summary>
public sealed class HostScanOptions
{
    public int PingTimeoutMs { get; init; } = 300;

    public int Concurrency { get; init; } = 128;

    public bool UseArpFallback { get; init; } = true;

    public bool ResolveHostName { get; init; } = true;

    public int HostNameTimeoutMs { get; init; } = 500;
}

/// <summary>
/// 活跃 IP 扫描进度。
/// Scanned/Total 用于总体进度条；PhaseScanned/PhaseTotal 是当前阶段（ICMP / ARP / RESOLVE）的计数；
/// 发现新设备时 NewDevice 非空。
/// </summary>
public sealed record HostScanProgress(
    int Scanned,
    int Total,
    string Phase,
    int PhaseScanned,
    int PhaseTotal,
    int ActiveCount,
    ActiveDevice? NewDevice);

/// <summary>TCP 端口扫描参数。</summary>
public sealed class PortScanOptions
{
    public int TimeoutMs { get; init; } = 300;

    public int Concurrency { get; init; } = 128;
}

/// <summary>端口扫描进度；发现新开放端口时 NewOpenPort 非空。</summary>
public sealed record PortScanProgress(int Scanned, int Total, int OpenCount, PortScanResult? NewOpenPort);