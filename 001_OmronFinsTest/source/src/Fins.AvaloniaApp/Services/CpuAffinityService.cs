using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Fins.AvaloniaApp.Services;

/// <summary>
/// 基于 glibc sched_getaffinity / sched_setaffinity 的 Linux 进程级 CPU 核心绑定。
/// cpu_set_t 在 Linux 上固定为 128 字节（CPU_SETSIZE = 1024），使用字节掩码操作，避免 unsafe。
/// 注意 sched_setaffinity 是“每线程”属性：这里遍历 /proc/self/task 对进程内全部线程逐一设置，
/// 避免只改到调用线程（UI 线程），轮询 / 曲线 / 线程池线程仍跑在其他核心。
/// </summary>
public sealed class CpuAffinityService : ICpuAffinityService
{
    private const int MaskSize = 128; // cpu_set_t: 1024 bits
    private const int MaxCores = MaskSize * 8;
    private const int Esrch = 3; // No such process/thread（线程在遍历期间退出）

    private readonly List<int> _availableCores = new();
    private readonly byte[]? _initialMask;

    public CpuAffinityService()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        try
        {
            byte[]? mask = QueryMask(0);
            if (mask is null)
            {
                return;
            }

            _initialMask = mask;
            _availableCores.AddRange(CoresFromMask(mask));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            // 非 glibc 环境（如 musl）缺少对应符号时静默降级为不支持，界面不显示绑定设置
            _availableCores.Clear();
            _initialMask = null;
        }
    }

    public bool IsSupported => OperatingSystem.IsLinux() && _initialMask is not null && _availableCores.Count > 0;

    public IReadOnlyList<int> AvailableCores => _availableCores;

    public IReadOnlyList<int> GetCurrentCores()
    {
        if (!IsSupported)
        {
            return _availableCores;
        }

        byte[]? mask = QueryMask(0);
        return mask is null ? _availableCores : CoresFromMask(mask);
    }

    public bool TryBind(IReadOnlyList<int> cores, out string message)
    {
        if (!IsSupported || _initialMask is null)
        {
            message = "当前系统不支持 CPU 核心绑定（仅 Linux 提供）";
            return false;
        }

        int[] requested = cores?.Distinct().OrderBy(c => c).ToArray() ?? Array.Empty<int>();
        byte[] targetMask;
        if (requested.Length == 0)
        {
            // 空 = 不限制，恢复为进程启动时继承的全部可用核心
            targetMask = (byte[])_initialMask.Clone();
        }
        else
        {
            int[] invalid = requested.Where(c => c < 0 || c >= MaxCores || !_availableCores.Contains(c)).ToArray();
            if (invalid.Length > 0)
            {
                message = $"核心 {string.Join(",", invalid)} 不可用（本机可用核心：{FormatCoreRanges(_availableCores)}）";
                return false;
            }

            targetMask = new byte[MaskSize];
            foreach (int core in requested)
            {
                targetMask[core >> 3] |= (byte)(1 << (core & 7));
            }
        }

        string error = ApplyMaskToAllThreads(targetMask);
        if (error.Length > 0)
        {
            // 任一环节失败时尽量恢复进程启动时的亲和性，避免留下“部分线程绑定、部分未绑定”的中间状态
            ApplyMaskToAllThreads(_initialMask);
            message = error;
            return false;
        }

        List<int> actual = CoresFromMask(QueryMask(0) ?? Array.Empty<byte>());
        if (requested.Length > 0 && !requested.SequenceEqual(actual))
        {
            message = $"设置未完全生效，当前实际绑定核心：{FormatCores(actual)}";
            return false;
        }

        message = requested.Length == 0
            ? $"已取消绑定限制（当前可用核心：{FormatCoreRanges(actual)}）"
            : $"已绑定核心 {FormatCores(actual)}";
        return true;
    }

    /// <summary>格式化核心列表，按原样逗号分隔（如 2,3）。</summary>
    public static string FormatCores(IReadOnlyList<int> cores)
    {
        return cores.Count == 0 ? "—" : string.Join(",", cores);
    }

    /// <summary>格式化连续核心为范围形式，便于展示可用核心（如 0-7,16-23）。</summary>
    public static string FormatCoreRanges(IReadOnlyList<int> cores)
    {
        if (cores.Count == 0)
        {
            return "—";
        }

        var parts = new List<string>();
        int start = cores[0];
        int prev = cores[0];
        for (int i = 1; i <= cores.Count; i++)
        {
            int current = i < cores.Count ? cores[i] : int.MinValue;
            if (i < cores.Count && current == prev + 1)
            {
                prev = current;
                continue;
            }

            parts.Add(start == prev ? start.ToString() : $"{start}-{prev}");
            if (i < cores.Count)
            {
                start = current;
                prev = current;
            }
        }

        return string.Join(",", parts);
    }

    private static List<int> CoresFromMask(byte[] mask)
    {
        var cores = new List<int>();
        for (int i = 0; i < Math.Min(MaskSize, mask.Length); i++)
        {
            byte b = mask[i];
            if (b == 0)
            {
                continue;
            }

            for (int bit = 0; bit < 8; bit++)
            {
                if ((b & (1 << bit)) != 0)
                {
                    cores.Add(i * 8 + bit);
                }
            }
        }

        return cores;
    }

    /// <summary>读取指定线程（0 = 当前线程）的 CPU 亲和性掩码。</summary>
    private static byte[]? QueryMask(int tid)
    {
        var mask = new byte[MaskSize];
        if (sched_getaffinity(tid, (nuint)mask.Length, mask) != 0)
        {
            return null;
        }

        return mask;
    }

    private static List<int> ListThreadIds()
    {
        var tids = new List<int>();
        try
        {
            foreach (string dir in Directory.EnumerateDirectories("/proc/self/task"))
            {
                if (int.TryParse(Path.GetFileName(dir), out int tid))
                {
                    tids.Add(tid);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 极少数受限环境无法读取 /proc/self/task，退化为只设置当前线程
        }

        if (tids.Count == 0)
        {
            tids.Add(0);
        }

        return tids;
    }

    /// <summary>
    /// 对进程内全部线程（含遍历期间新创建的线程）设置掩码：
    /// 连续 3 轮遍历 /proc/self/task 逐线程设置，最后再逐线程读回校验是否全部等于目标掩码。
    /// </summary>
    private static string ApplyMaskToAllThreads(byte[] targetMask)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (int tid in ListThreadIds())
            {
                if (sched_setaffinity(tid, (nuint)targetMask.Length, targetMask) != 0)
                {
                    int errno = Marshal.GetLastPInvokeError();
                    if (errno == Esrch)
                    {
                        continue; // 线程已退出
                    }

                    return $"设置失败：{new Win32Exception(errno).Message}（errno {errno}）";
                }
            }
        }

        foreach (int tid in ListThreadIds())
        {
            byte[]? actual = QueryMask(tid);
            if (actual is null)
            {
                continue; // 线程已退出
            }

            if (!actual.AsSpan().SequenceEqual(targetMask))
            {
                return "设置未完全生效：仍有线程保持原 CPU 亲和性，请重试";
            }
        }

        return string.Empty;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_getaffinity(int tid, nuint cpusetsize, [Out] byte[] mask);

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_setaffinity(int tid, nuint cpusetsize, byte[] mask);
}