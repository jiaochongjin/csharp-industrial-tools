namespace SinsegyeRteManager.Models;

/// <summary>各核心占用率的数据来源。</summary>
public enum CoreUsageSource
{
    None,
    /// <summary>Xenomai 实时域调度统计：100% − [ROOT/n] 的 %CPU（或其余实时线程 %CPU 之和）。</summary>
    Xenomai,
    /// <summary>回退：Linux /proc/stat 各 cpuN 行两次采样差值。</summary>
    LinuxProcStat
}

/// <summary>一次远程性能采样结果。</summary>
/// <param name="Timestamp">采样完成时间。</param>
/// <param name="CpuUsagePercent">CPU 总占用率（0~100）；首次采样只有基准值，为 null。</param>
/// <param name="MemoryUsagePercent">内存占用率（0~100）。</param>
/// <param name="MemoryUsedBytes">已用内存（字节）。</param>
/// <param name="MemoryTotalBytes">内存总量（字节）。</param>
/// <param name="CoreUsagePercents">各核心占用率（索引对应 cpu0、cpu1…）；Xenomai 来源首次采样即可有值，回退 /proc/stat 时首次为 null。</param>
/// <param name="CommandDuration">本次采样 SSH 命令总耗时。</param>
/// <param name="CoreUsageSource">各核心占用率实际使用的数据来源。</param>
public sealed record PerformanceSample(
    DateTime Timestamp,
    double? CpuUsagePercent,
    double MemoryUsagePercent,
    double MemoryUsedBytes,
    double MemoryTotalBytes,
    IReadOnlyList<double?> CoreUsagePercents,
    TimeSpan CommandDuration,
    CoreUsageSource CoreUsageSource);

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