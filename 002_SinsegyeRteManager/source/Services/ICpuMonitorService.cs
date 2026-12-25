using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 控制器性能数据采集服务：通过 SSH 读取 CPU 核心数、/proc/stat、/proc/meminfo 与
/// /proc/xenomai/sched/stat，汇总 CPU / 内存总览与 Xenomai 实时域各核心占用率。
/// </summary>
public interface ICpuMonitorService
{
    /// <summary>读取 CPU 核心数量（nproc --all，失败时回退 /proc/cpuinfo）。</summary>
    Task<int> ReadCoreCountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 读取一次性能采样；CPU 总占用率首次调用返回基准（null），
    /// 各核心占用率优先来自 /proc/xenomai/sched/stat，不可用时回退 /proc/stat。
    /// </summary>
    /// <param name="sudoPassword">读取 /proc/xenomai/sched/stat 需要 sudo 时使用的密码；可为 null。</param>
    Task<PerformanceSample> ReadSampleAsync(string? sudoPassword, CancellationToken cancellationToken = default);

    /// <summary>清除采样基准与 Xenomai 访问方式缓存（停止 / 开始监控或断开连接时调用）。</summary>
    void ResetBaseline();
}