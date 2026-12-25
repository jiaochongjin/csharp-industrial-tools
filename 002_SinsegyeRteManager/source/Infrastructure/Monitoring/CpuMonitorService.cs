using System.Globalization;
using System.IO;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.Services;

namespace SinsegyeRteManager.Infrastructure.Monitoring;

/// <summary>
/// 基于 SSH 的 Linux 性能采集：一次采样只执行一条轻量命令，读取 /proc/stat 与 /proc/meminfo 原始文本，
/// 在本地解析并计算两次采样间的 CPU / 各核心占用率，避免依赖 top、mpstat 等外部工具。
/// </summary>
public sealed class CpuMonitorService : ICpuMonitorService
{
    /// <summary>读取总核心数，优先 nproc --all，缺失时统计 /proc/cpuinfo 的 processor 行。</summary>
    public const string ReadCoreCountScript = "nproc --all 2>/dev/null || grep -c '^processor' /proc/cpuinfo";

    /// <summary>一次 SSH 命令同时取回 /proc/stat 与 /proc/meminfo。</summary>
    public const string ReadSampleScript = "echo '===STAT==='; cat /proc/stat; echo '===MEM==='; cat /proc/meminfo";

    private readonly ISshService _sshService;
    private readonly object _sync = new();
    private CpuStatSnapshot? _previousStat;

    public CpuMonitorService(ISshService sshService)
    {
        _sshService = sshService;
    }

    public async Task<int> ReadCoreCountAsync(CancellationToken cancellationToken = default)
    {
        SshCommandResult result = await _sshService.RunAsync(ReadCoreCountScript, null, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            string detail = string.IsNullOrWhiteSpace(result.Error)
                ? $"退出码 {result.ExitCode}"
                : result.Error.Trim();
            throw new InvalidOperationException($"读取 CPU 核心数失败：{detail}");
        }

        foreach (string line in result.OutputLines)
        {
            string text = line.Trim();
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count > 0)
            {
                return count;
            }
        }

        throw new InvalidOperationException("读取 CPU 核心数失败：控制器未返回有效的核心数量。");
    }

    public async Task<PerformanceSample> ReadSampleAsync(CancellationToken cancellationToken = default)
    {
        SshCommandResult result = await _sshService.RunAsync(ReadSampleScript, null, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            string detail = string.IsNullOrWhiteSpace(result.Error)
                ? $"退出码 {result.ExitCode}"
                : result.Error.Trim();
            throw new InvalidOperationException($"读取性能数据失败：{detail}");
        }

        CpuStatSnapshot current = ParseStat(result.Output);
        MemoryInfo memory = ParseMemInfo(result.Output);

        lock (_sync)
        {
            CpuStatSnapshot? previous = _previousStat;
            _previousStat = current;

            double? cpuUsage;
            var coreUsages = new List<double?>();
            int maxCoreIndex = current.Cores.Count > 0 ? current.Cores.Keys.Max() : -1;
            for (int i = 0; i <= maxCoreIndex; i++)
            {
                coreUsages.Add(null);
            }

            if (previous is not null)
            {
                cpuUsage = ComputeUsage(previous.Total, current.Total);
                foreach (KeyValuePair<int, CpuCounters> pair in current.Cores)
                {
                    if (previous.Cores.TryGetValue(pair.Key, out CpuCounters before))
                    {
                        coreUsages[pair.Key] = ComputeUsage(before, pair.Value);
                    }
                }
            }
            else
            {
                cpuUsage = null;
            }

            double usedBytes = Math.Max(0, memory.TotalBytes - memory.AvailableBytes);
            double memoryPercent = memory.TotalBytes > 0
                ? Math.Clamp(usedBytes / memory.TotalBytes * 100d, 0d, 100d)
                : 0d;

            return new PerformanceSample(
                DateTime.Now,
                cpuUsage,
                memoryPercent,
                usedBytes,
                memory.TotalBytes,
                coreUsages,
                result.Duration);
        }
    }

    public void ResetBaseline()
    {
        lock (_sync)
        {
            _previousStat = null;
        }
    }

    // ---------------- 解析 ----------------

    /// <summary>解析 /proc/stat 中的 cpu 汇总行与各 cpuN 行（忽略 intr、ctxt 等其它行）。</summary>
    public static CpuStatSnapshot ParseStat(string output)
    {
        CpuCounters? total = null;
        var cores = new SortedDictionary<int, CpuCounters>();

        foreach (string rawLine in EnumerateLines(output))
        {
            string line = rawLine.Trim();
            if (!line.StartsWith("cpu", StringComparison.Ordinal))
            {
                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 5)
            {
                continue;
            }

            CpuCounters counters = ParseCounters(parts);
            if (parts[0].Length == 3)
            {
                total = counters;
            }
            else if (int.TryParse(parts[0].AsSpan(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                     && index >= 0)
            {
                cores[index] = counters;
            }
        }

        if (total is null)
        {
            throw new InvalidOperationException("解析 /proc/stat 失败：未找到 cpu 汇总行。");
        }

        return new CpuStatSnapshot(total.Value, cores);
    }

    /// <summary>
    /// 解析 /proc/meminfo：MemTotal、MemAvailable（缺失时用 MemFree + Buffers + Cached + SReclaimable 估算）。
    /// </summary>
    public static MemoryInfo ParseMemInfo(string output)
    {
        double totalKb = 0;
        double availableKb = 0;
        double freeKb = 0;
        double buffersKb = 0;
        double cachedKb = 0;
        double reclaimableKb = 0;
        bool hasAvailable = false;

        foreach (string rawLine in EnumerateLines(output))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string key = line[..colon].Trim();
            string valueText = line[(colon + 1)..].Trim();
            string[] parts = valueText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double kb))
            {
                continue;
            }

            switch (key)
            {
                case "MemTotal":
                    totalKb = kb;
                    break;
                case "MemAvailable":
                    availableKb = kb;
                    hasAvailable = true;
                    break;
                case "MemFree":
                    freeKb = kb;
                    break;
                case "Buffers":
                    buffersKb = kb;
                    break;
                case "Cached":
                    cachedKb = kb;
                    break;
                case "SReclaimable":
                    reclaimableKb = kb;
                    break;
            }
        }

        if (!hasAvailable)
        {
            availableKb = freeKb + buffersKb + cachedKb + reclaimableKb;
        }

        if (totalKb <= 0)
        {
            throw new InvalidOperationException("解析 /proc/meminfo 失败：未找到 MemTotal。");
        }

        const double bytesPerKb = 1024d;
        return new MemoryInfo(
            Math.Max(0, availableKb) * bytesPerKb,
            totalKb * bytesPerKb);
    }

    /// <summary>按两次累计计数计算占用率：1 - idle（含 iowait）增量 / 总增量，结果限制在 0~100。</summary>
    public static double? ComputeUsage(CpuCounters before, CpuCounters after)
    {
        double totalDelta = after.Total - before.Total;
        double idleDelta = after.IdleAll - before.IdleAll;
        if (totalDelta <= 0 || idleDelta < 0)
        {
            return null;
        }

        double busy = totalDelta - idleDelta;
        if (busy < 0)
        {
            busy = 0;
        }
        else if (busy > totalDelta)
        {
            busy = totalDelta;
        }

        return Math.Clamp(busy / totalDelta * 100d, 0d, 100d);
    }

    private static CpuCounters ParseCounters(string[] parts)
    {
        static double Read(int index, string[] tokens)
        {
            if (index >= tokens.Length)
            {
                return 0;
            }

            return double.TryParse(tokens[index], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? value
                : 0;
        }

        // /proc/stat: cpu user nice system idle iowait irq softirq steal guest guest_nice
        return new CpuCounters(
            Read(1, parts),
            Read(2, parts),
            Read(3, parts),
            Read(4, parts),
            Read(5, parts),
            Read(6, parts),
            Read(7, parts),
            Read(8, parts));
    }

    private static IEnumerable<string> EnumerateLines(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            yield break;
        }

        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }
}

/// <summary>Linux /proc/stat 一次快照。</summary>
public sealed record CpuStatSnapshot(CpuCounters Total, IReadOnlyDictionary<int, CpuCounters> Cores);

/// <summary>/proc/stat 中一行的累计 CPU 时间（jiffies）。</summary>
public readonly record struct CpuCounters(
    double User,
    double Nice,
    double System,
    double Idle,
    double Iowait,
    double Irq,
    double SoftIrq,
    double Steal)
{
    public double IdleAll => Idle + Iowait;

    public double Total => User + Nice + System + Idle + Iowait + Irq + SoftIrq + Steal;
}

/// <summary>内存容量（字节）。</summary>
public readonly record struct MemoryInfo(double AvailableBytes, double TotalBytes);