namespace SinsegyeRteManager.Models;

/// <summary>控制器硬件信息（通过 SSH 读取 lscpu、/proc/cpuinfo、/etc/os-release 等汇总）。</summary>
public sealed record ControllerHardwareInfo
{
    public string CpuModel { get; init; } = "—";

    public string Architecture { get; init; } = "—";

    public string Vendor { get; init; } = "—";

    /// <summary>核心 / 线程汇总，如“4 核 4 线程（1 路 × 4 核）”。</summary>
    public string CoreSummary { get; init; } = "—";

    public string Frequency { get; init; } = "—";

    /// <summary>各级缓存汇总，如“L1d 128 KiB · L1i 128 KiB · L2 1.5 MiB · L3 4 MiB”。</summary>
    public string Cache { get; init; } = "—";

    public string OperatingSystem { get; init; } = "—";

    public string Kernel { get; init; } = "—";

    public string MemoryTotal { get; init; } = "—";
}