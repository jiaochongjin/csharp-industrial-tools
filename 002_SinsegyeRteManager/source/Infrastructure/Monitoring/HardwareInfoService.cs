using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.Services;

namespace SinsegyeRteManager.Infrastructure.Monitoring;

/// <summary>
/// 基于 SSH 的控制器硬件信息采集：一次只读命令取回英文 lscpu、/proc/cpuinfo、
/// /etc/os-release、内核版本、架构与 MemTotal，再解析为界面展示字段。
/// </summary>
public sealed partial class HardwareInfoService : IHardwareInfoService
{
    private const string LscpuSection = "LSCPU";
    private const string CpuInfoSection = "CPUINFO";
    private const string OsReleaseSection = "OSRELEASE";
    private const string KernelSection = "KERNEL";
    private const string ArchSection = "ARCH";
    private const string MemInfoSection = "MEMINFO";

    /// <summary>一次 SSH 命令取回全部硬件信息来源；LC_ALL=C 保证 lscpu 字段为英文。</summary>
    public const string ReadHardwareScript =
        "echo '===LSCPU==='; LC_ALL=C lscpu 2>/dev/null; " +
        "echo '===CPUINFO==='; cat /proc/cpuinfo 2>/dev/null; " +
        "echo '===OSRELEASE==='; cat /etc/os-release 2>/dev/null; " +
        "echo '===KERNEL==='; uname -r 2>/dev/null; " +
        "echo '===ARCH==='; uname -m 2>/dev/null; " +
        "echo '===MEMINFO==='; grep '^MemTotal' /proc/meminfo 2>/dev/null";

    private readonly ISshService _sshService;

    public HardwareInfoService(ISshService sshService)
    {
        _sshService = sshService;
    }

    public async Task<ControllerHardwareInfo> ReadAsync(CancellationToken cancellationToken = default)
    {
        SshCommandResult result = await _sshService.RunAsync(ReadHardwareScript, null, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success)
        {
            string detail = string.IsNullOrWhiteSpace(result.Error)
                ? $"退出码 {result.ExitCode}"
                : result.Error.Trim();
            throw new InvalidOperationException($"读取控制器硬件信息失败：{detail}");
        }

        ControllerHardwareInfo info = Parse(result.Output);
        if (info.CpuModel == "—" && info.Architecture == "—" && info.OperatingSystem == "—" && info.Kernel == "—")
        {
            throw new InvalidOperationException("解析控制器硬件信息失败：控制器未返回有效的硬件信息。");
        }

        return info;
    }

    /// <summary>解析 ReadHardwareScript 的输出；lscpu 字段缺失时自动回退 /proc/cpuinfo 等来源。</summary>
    public static ControllerHardwareInfo Parse(string output)
    {
        Dictionary<string, List<string>> sections = SplitSections(output);

        Dictionary<string, string> lscpu = ParseKeyValues(GetLines(sections, LscpuSection, trim: true));
        Dictionary<string, string> cpuInfo = ParseCpuInfo(GetLines(sections, CpuInfoSection, trim: true));

        string architecture = FirstValue(lscpu, "Architecture");
        if (architecture.Length == 0)
        {
            architecture = FirstNonEmptyLine(sections, ArchSection);
        }

        string vendor = FirstValue(lscpu, "Vendor ID");
        if (vendor.Length == 0)
        {
            vendor = CpuInfoValue(cpuInfo, "vendor_id");
        }

        string model = FirstValue(lscpu, "Model name");
        if (model.Length == 0)
        {
            model = CpuInfoValue(cpuInfo, "model name", "Model", "Hardware", "Processor");
        }

        int cpuCount = ParsePositiveInt(FirstValue(lscpu, "CPU(s)"));
        int threadsPerCore = ParsePositiveInt(FirstValue(lscpu, "Thread(s) per core"));
        int coresPerSocket = ParsePositiveInt(FirstValue(lscpu, "Core(s) per socket"));
        int sockets = ParsePositiveInt(FirstValue(lscpu, "Socket(s)"));

        if (cpuCount <= 0)
        {
            cpuCount = ParsePositiveInt(CpuInfoValue(cpuInfo, "processor_count"));
        }

        if (coresPerSocket <= 0 && int.TryParse(CpuInfoValue(cpuInfo, "cpu cores"), out int cpuInfoCores))
        {
            coresPerSocket = cpuInfoCores;
        }

        if (sockets <= 0 && cpuCount > 0 && coresPerSocket > 0)
        {
            int cores = coresPerSocket;
            if (cores > 0 && cpuCount % cores == 0 && cpuCount >= cores)
            {
                sockets = Math.Max(1, cpuCount / Math.Max(1, cores * Math.Max(1, threadsPerCore)));
            }
        }

        string frequency = ParseFrequency(lscpu, model);
        string cache = ParseCache(lscpu);
        string osName = ParseOsRelease(GetLines(sections, OsReleaseSection, trim: false));
        string kernel = FirstNonEmptyLine(sections, KernelSection);
        string memory = ParseMemoryTotal(GetLines(sections, MemInfoSection, trim: true));

        return new ControllerHardwareInfo
        {
            CpuModel = model.Length > 0 ? model : "—",
            Architecture = architecture.Length > 0 ? architecture : "—",
            Vendor = vendor.Length > 0 ? vendor : "—",
            CoreSummary = BuildCoreSummary(cpuCount, threadsPerCore, coresPerSocket, sockets),
            Frequency = frequency,
            Cache = cache,
            OperatingSystem = osName.Length > 0 ? osName : "—",
            Kernel = kernel.Length > 0 ? kernel : "—",
            MemoryTotal = memory
        };
    }

    // ---------------- 解析辅助 ----------------

    private static Dictionary<string, List<string>> SplitSections(string output)
    {
        var sections = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string? current = null;

        foreach (string rawLine in EnumerateLines(output))
        {
            string line = rawLine.TrimEnd();
            string trimmed = line.Trim();
            if (trimmed.StartsWith("===", StringComparison.Ordinal) && trimmed.EndsWith("===", StringComparison.Ordinal) && trimmed.Length > 6)
            {
                current = trimmed[3..^3];
                if (!sections.ContainsKey(current))
                {
                    sections[current] = [];
                }

                continue;
            }

            if (current is not null)
            {
                sections[current].Add(line);
            }
        }

        return sections;
    }

    private static IReadOnlyList<string> GetLines(Dictionary<string, List<string>> sections, string section, bool trim)
    {
        if (!sections.TryGetValue(section, out List<string>? lines))
        {
            return [];
        }

        return trim ? lines.Select(l => l.Trim()).Where(l => l.Length > 0).ToList() : lines;
    }

    private static Dictionary<string, string> ParseKeyValues(IReadOnlyList<string> lines)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();
            if (key.Length > 0 && value.Length > 0 && !result.ContainsKey(key))
            {
                result[key] = value;
            }
        }

        return result;
    }

    private static Dictionary<string, string> ParseCpuInfo(IReadOnlyList<string> lines)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int processorCount = 0;

        foreach (string line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();
            if (key.Equals("processor", StringComparison.OrdinalIgnoreCase))
            {
                processorCount++;
            }
            else if (value.Length > 0 && !result.ContainsKey(key))
            {
                result[key] = value;
            }
        }

        if (processorCount > 0)
        {
            result["processor_count"] = processorCount.ToString(CultureInfo.InvariantCulture);
        }

        return result;
    }

    private static string FirstValue(Dictionary<string, string> values, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return string.Empty;
    }

    private static string CpuInfoValue(Dictionary<string, string> cpuInfo, params string[] keys) => FirstValue(cpuInfo, keys);

    private static string FirstNonEmptyLine(Dictionary<string, List<string>> sections, string section)
    {
        if (!sections.TryGetValue(section, out List<string>? lines))
        {
            return string.Empty;
        }

        return lines.Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? string.Empty;
    }

    private static int ParsePositiveInt(string text)
    {
        string digits = new(text.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0
            ? value
            : 0;
    }

    private static string BuildCoreSummary(int cpuCount, int threadsPerCore, int coresPerSocket, int sockets)
    {
        if (cpuCount <= 0 && coresPerSocket <= 0)
        {
            return "—";
        }

        int logicalThreads = cpuCount > 0
            ? cpuCount
            : coresPerSocket * Math.Max(1, sockets) * Math.Max(1, threadsPerCore);

        int physicalCores = coresPerSocket > 0
            ? coresPerSocket * Math.Max(1, sockets)
            : FallbackCores(logicalThreads, threadsPerCore);

        var text = new StringBuilder($"{physicalCores} 核 {logicalThreads} 线程");
        if (coresPerSocket > 0 && sockets > 0)
        {
            text.Append($"（{sockets} 路 × {coresPerSocket} 核");
            if (threadsPerCore > 0)
            {
                text.Append($" · 每核 {threadsPerCore} 线程");
            }

            text.Append('）');
        }
        else if (threadsPerCore > 1)
        {
            text.Append($"（每核 {threadsPerCore} 线程）");
        }

        return text.ToString();

        static int FallbackCores(int logical, int threadsPerCore) =>
            threadsPerCore > 1 ? Math.Max(1, logical / threadsPerCore) : logical;
    }

    private static string ParseFrequency(Dictionary<string, string> lscpu, string model)
    {
        string maxMhz = FirstValue(lscpu, "CPU max MHz", "CPU MHz");
        if (double.TryParse(maxMhz, NumberStyles.Float, CultureInfo.InvariantCulture, out double mhz) && mhz > 0)
        {
            return mhz >= 1000
                ? (mhz / 1000d).ToString("0.00", CultureInfo.InvariantCulture) + " GHz"
                : mhz.ToString("0", CultureInfo.InvariantCulture) + " MHz";
        }

        Match match = FrequencyRegex().Match(model);
        if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
        {
            bool isGhz = match.Groups[2].Value.Equals("G", StringComparison.OrdinalIgnoreCase);
            if (!isGhz)
            {
                value /= 1000d;
            }

            return value.ToString("0.00", CultureInfo.InvariantCulture) + " GHz";
        }

        return "—";
    }

    private static string ParseCache(Dictionary<string, string> lscpu)
    {
        string[] keys = ["L1d cache", "L1i cache", "L2 cache", "L3 cache"];
        var parts = new List<string>();
        foreach (string key in keys)
        {
            string value = FirstValue(lscpu, key);
            if (value.Length == 0)
            {
                continue;
            }

            value = InstanceSuffixRegex().Replace(value, string.Empty).Trim();
            parts.Add($"{key[..key.IndexOf(' ')]} {value}");
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : "—";
    }

    private static string ParseOsRelease(IReadOnlyList<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim().Trim('"');
            values[key] = value;
        }

        if (values.TryGetValue("PRETTY_NAME", out string? pretty) && pretty.Length > 0)
        {
            return pretty;
        }

        string name = values.TryGetValue("NAME", out string? n) ? n : string.Empty;
        string version = values.TryGetValue("VERSION", out string? v) ? v : string.Empty;
        if (name.Length > 0 && version.Length > 0)
        {
            return $"{name} {version}";
        }

        return name.Length > 0 ? name : string.Empty;
    }

    private static string ParseMemoryTotal(IReadOnlyList<string> lines)
    {
        foreach (string line in lines)
        {
            Match match = MemTotalRegex().Match(line);
            if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double kb) || kb <= 0)
            {
                continue;
            }

            double gib = kb / 1024d / 1024d;
            return gib >= 1d
                ? gib.ToString("0.0", CultureInfo.InvariantCulture) + " GiB"
                : (kb / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";
        }

        return "—";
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

    [GeneratedRegex(@"@\s*([0-9]+(?:\.[0-9]+)?)\s*([GM])Hz", RegexOptions.IgnoreCase)]
    private static partial Regex FrequencyRegex();

    [GeneratedRegex(@"\s*\([^)]*\)\s*$")]
    private static partial Regex InstanceSuffixRegex();

    [GeneratedRegex(@"^MemTotal:\s*([0-9]+)", RegexOptions.IgnoreCase)]
    private static partial Regex MemTotalRegex();
}