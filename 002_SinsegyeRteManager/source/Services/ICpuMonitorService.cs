using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 控制器性能数据采集服务：通过 SSH 读取 CPU 核心数、/proc/stat 与 /proc/meminfo，
/// 由服务内部保存上一次 /proc/stat 计数，差值得出 CPU 与各核心占用率。
/// </summary>
public interface ICpuMonitorService
{
    /// <summary>读取 CPU 核心数量（nproc --all，失败时回退 /proc/cpuinfo）。</summary>
    Task<int> ReadCoreCountAsync(CancellationToken cancellationToken = default);

    /// <summary>读取一次性能采样；首次调用返回基准计数（CPU 字段为 null）。</summary>
    Task<PerformanceSample> ReadSampleAsync(CancellationToken cancellationToken = default);

    /// <summary>清除上一次 /proc/stat 基准（停止 / 开始监控或重新读取核心数时调用）。</summary>
    void ResetBaseline();
}