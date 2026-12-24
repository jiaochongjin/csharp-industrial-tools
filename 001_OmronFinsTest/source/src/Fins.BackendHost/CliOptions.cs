using Fins.Core.Fins;

namespace Fins.BackendHost;

/// <summary>命令行参数。</summary>
internal sealed class CliOptions
{
    public string Host { get; private set; } = "192.168.2.203";

    public int Port { get; private set; } = 9600;

    public FinsTransport Transport { get; private set; } = FinsTransport.Tcp;

    public byte Node { get; private set; } = 1;

    public byte SourceNode { get; private set; }

    public int TimeoutMs { get; private set; } = 2000;

    public string TagsPath { get; private set; } =
        Path.Combine(AppContext.BaseDirectory, "config", "tags.json");

    public string? ScriptPath { get; private set; }

    public bool Loop { get; private set; }

    /// <summary>覆盖脚本里的 repeat：1=单次，0=无限，N=N 轮；未指定则用脚本自身设置。</summary>
    public int? Repeat { get; private set; }

    public int IntervalMs { get; private set; } = 1000;

    public bool ShowHelp { get; private set; }

    public static CliOptions Parse(string[] args)
    {
        var options = new CliOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i].Trim();
            string? Next() => i + 1 < args.Length ? args[++i] : null;

            switch (key.ToLowerInvariant())
            {
                case "-h":
                case "--help":
                    options.ShowHelp = true;
                    break;
                case "--host":
                    options.Host = Next() ?? options.Host;
                    break;
                case "--port":
                    options.Port = int.TryParse(Next(), out int port) ? port : options.Port;
                    break;
                case "--protocol":
                    options.Transport = (Next() ?? "tcp").Equals("udp", StringComparison.OrdinalIgnoreCase)
                        ? FinsTransport.Udp
                        : FinsTransport.Tcp;
                    break;
                case "--node":
                    options.Node = byte.TryParse(Next(), out byte node) ? node : options.Node;
                    break;
                case "--source-node":
                    options.SourceNode = byte.TryParse(Next(), out byte source) ? source : options.SourceNode;
                    break;
                case "--timeout":
                    options.TimeoutMs = int.TryParse(Next(), out int timeout) ? timeout : options.TimeoutMs;
                    break;
                case "--tags":
                    options.TagsPath = Next() ?? options.TagsPath;
                    break;
                case "--script":
                    options.ScriptPath = Next();
                    break;
                case "--loop":
                    options.Loop = true;
                    break;
                case "--repeat":
                    options.Repeat = int.TryParse(Next(), out int repeat) ? repeat : options.Repeat;
                    break;
                case "--interval":
                    options.IntervalMs = int.TryParse(Next(), out int interval) ? interval : options.IntervalMs;
                    break;
                default:
                    Console.WriteLine($"忽略未知参数：{key}");
                    break;
            }
        }

        return options;
    }

    public static void PrintUsage()
    {
        Console.WriteLine("欧姆龙 FINS 后台控制程序（Fins.BackendHost）");
        Console.WriteLine();
        Console.WriteLine("用法一（跑测试序列）：");
        Console.WriteLine("  Fins.BackendHost --host 192.168.2.203 --node 1 --script config/test-sequence.json [--loop --interval 2000]");
        Console.WriteLine();
        Console.WriteLine("用法二（交互命令行）：");
        Console.WriteLine("  Fins.BackendHost --host 192.168.2.203 --node 1");
        Console.WriteLine();
        Console.WriteLine("参数：");
        Console.WriteLine("  --host <IP>           PLC 地址，默认 192.168.2.203");
        Console.WriteLine("  --port <PORT>         FINS 端口，默认 9600");
        Console.WriteLine("  --protocol tcp|udp    传输方式，默认 tcp");
        Console.WriteLine("  --node <N>            目标节点号（DA1），一般取 IP 末位");
        Console.WriteLine("  --source-node <N>     本机节点号，0 表示自动分配");
        Console.WriteLine("  --timeout <MS>        单帧超时，默认 2000 ms");
        Console.WriteLine("  --tags <PATH>         变量表 JSON，默认 config/tags.json");
        Console.WriteLine("  --script <PATH>       测试序列 JSON");
        Console.WriteLine("  --repeat <N>          覆盖脚本 repeat：1=单次，0=无限循环，N=N 轮");
        Console.WriteLine("  --loop                等价于 --repeat 0（无限循环，Ctrl+C 停止）");
        Console.WriteLine("  --interval <MS>       循环间隔，默认 1000 ms");
        Console.WriteLine();
        Console.WriteLine("交互命令：tags / read <变量> / readall / write <变量> <值> / pulse <变量> [ms]");
        Console.WriteLine("          axis <A|B> power|stop|reset|setpos|move|gear");
        Console.WriteLine("          axis <A|B> target <位置> <速度>");
        Console.WriteLine("          raw <区域> <字地址> <字数> / raww <区域> <字地址> <HEX>");
        Console.WriteLine("          probe（协议自检：自动试出能通的目标节点/源节点/区域）");
        Console.WriteLine("          watch <ms> / watch off / run [脚本] / exit");
    }
}
