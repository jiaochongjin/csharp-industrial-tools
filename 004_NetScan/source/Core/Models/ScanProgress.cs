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

/// <summary>TCP / UDP 端口扫描参数。</summary>
public sealed class PortScanOptions
{
    public int TimeoutMs { get; init; } = 300;

    public int Concurrency { get; init; } = 128;

    public PortScanProtocol Protocol { get; init; } = PortScanProtocol.Tcp;

    /// <summary>UDP 扫描时是否把“开放或过滤”端口加入结果列表（默认不加入，仅统计数量，避免全端口扫描产生海量行）。</summary>
    public bool ShowOpenOrFiltered { get; init; }

    /// <summary>UDP “开放或过滤”结果最多返回的条数，防止 1-65535 全端口扫描撑爆界面。</summary>
    public int MaxOpenOrFilteredResults { get; init; } = 2000;
}

/// <summary>
/// 端口扫描进度；OpenCount 为已确认开放的数量，FilteredCount 为 UDP “开放或过滤”数量。
/// NewOpenPort 仅用于扫描过程中实时报告可确认开放的端口。
/// </summary>
public sealed record PortScanProgress(int Scanned, int Total, int OpenCount, int FilteredCount, PortScanResult? NewOpenPort);

/// <summary>端口扫描汇总：Results 为界面需要展示的结果，各计数为全部探测端口的统计。</summary>
public sealed record PortScanReport(
    IReadOnlyList<PortScanResult> Results,
    int Total,
    int OpenCount,
    int FilteredCount,
    int ClosedCount);