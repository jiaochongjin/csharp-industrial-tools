namespace SinsegyeRteManager.Models;

/// <summary>一次远程性能采样结果。</summary>
/// <param name="Timestamp">采样完成时间。</param>
/// <param name="CpuUsagePercent">CPU 总占用率（0~100）；首次采样只有基准值，为 null。</param>
/// <param name="MemoryUsagePercent">内存占用率（0~100）。</param>
/// <param name="MemoryUsedBytes">已用内存（字节）。</param>
/// <param name="MemoryTotalBytes">内存总量（字节）。</param>
/// <param name="CoreUsagePercents">各核心占用率（索引对应 cpu0、cpu1…）；首次采样为 null。</param>
/// <param name="CommandDuration">本次 SSH 命令耗时。</param>
public sealed record PerformanceSample(
    DateTime Timestamp,
    double? CpuUsagePercent,
    double MemoryUsagePercent,
    double MemoryUsedBytes,
    double MemoryTotalBytes,
    IReadOnlyList<double?> CoreUsagePercents,
    TimeSpan CommandDuration);

/// <summary>曲线上的一个点：X 为监控开始后的相对秒数，Y 为占用率百分比。</summary>
public readonly record struct TimeValuePoint(double TimeSeconds, double Value);

/// <summary>总体 CPU / 内存曲线的可视区快照（最近一个窗口）。</summary>
public sealed record OverviewSeriesSnapshot(
    IReadOnlyList<TimeValuePoint> CpuPoints,
    IReadOnlyList<TimeValuePoint> MemoryPoints,
    double Left,
    double Right);

/// <summary>单个核心曲线的可视区快照（最近一个窗口）。</summary>
public sealed record TimeSeriesSnapshot(
    IReadOnlyList<TimeValuePoint> Points,
    double Left,
    double Right);