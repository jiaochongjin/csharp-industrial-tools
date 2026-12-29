namespace Fins.AvaloniaApp.Services;

/// <summary>
/// CPU 核心绑定服务（Linux 通过 sched_setaffinity 设置进程及全部线程的 CPU 亲和性）。
/// Windows 等平台不支持时所有方法安全降级，不改变进程亲和性。
/// </summary>
public interface ICpuAffinityService
{
    /// <summary>当前系统是否支持 CPU 核心绑定（仅 Linux）。</summary>
    bool IsSupported { get; }

    /// <summary>当前进程可用（继承/允许）的物理核心编号，按升序排列。</summary>
    IReadOnlyList<int> AvailableCores { get; }

    /// <summary>当前进程实际绑定的核心编号。</summary>
    IReadOnlyList<int> GetCurrentCores();

    /// <summary>
    /// 绑定到指定核心集合；空集合表示恢复为启动时的全部可用核心（不限制）。
    /// 返回是否生效，message 为可读结果/失败原因。
    /// </summary>
    bool TryBind(IReadOnlyList<int> cores, out string message);
}