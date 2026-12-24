using System.Diagnostics;
using System.Text;
using Fins.Core.Control;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Sequencing;
using Fins.Core.Tags;

namespace Fins.BackendHost;

/// <summary>
/// 后台控制程序（无界面）：复用 Fins.Core 的协议栈与测试序列引擎，
/// 既可以直接跑 JSON 测试脚本（产线自检、回归测试），也可以作为交互式命令行工具调试变量。
/// </summary>
internal static class Program
{
    private static CancellationTokenSource? _watchCts;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch
        {
            // 部分控制台不支持切换编码，忽略
        }

        var options = CliOptions.Parse(args);
        if (options.ShowHelp)
        {
            CliOptions.PrintUsage();
            return 0;
        }

        var catalog = TagCatalog.LoadOrCreate(options.TagsPath, Log);
        var fins = new FinsOptions
        {
            Host = options.Host,
            Port = options.Port,
            Transport = options.Transport,
            DestinationNode = options.Node,
            SourceNode = options.SourceNode,
            TimeoutMs = options.TimeoutMs
        };

        using var channel = new OmronPlcChannel(catalog, fins);
        channel.Log += (_, message) => Log(message);

        try
        {
            await channel.ConnectAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("✗ 连接失败：" + ex.Message);
            return 2;
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var runner = new TestSequenceRunner(channel, Log);

        if (!string.IsNullOrWhiteSpace(options.ScriptPath))
        {
            return await RunScriptAsync(runner, options, cts.Token);
        }

        await RunInteractiveAsync(channel, runner, cts.Token);
        return 0;
    }

    #region 脚本模式

    private static async Task<int> RunScriptAsync(TestSequenceRunner runner, CliOptions options, CancellationToken ct)
    {
        string path = options.ScriptPath!;
        if (!File.Exists(path))
        {
            Console.Error.WriteLine("✗ 找不到测试序列文件：" + path);
            return 2;
        }

        var sequence = TestSequence.Load(path);

        // --repeat 覆盖脚本里的 repeat（1=单次，0=无限，N=N 轮）；--loop 等价于无限循环
        if (options.Repeat is int repeat)
        {
            sequence.Repeat = repeat;
        }

        if (options.Loop)
        {
            sequence.Repeat = 0;
            sequence.RepeatDelayMs = Math.Max(0, options.IntervalMs);
        }

        Log(sequence.Repeat <= 0
            ? $"脚本：{sequence.Name}，{sequence.Steps.Count} 步，无限循环（Ctrl+C 停止）。"
            : $"脚本：{sequence.Name}，{sequence.Steps.Count} 步 × {sequence.Repeat} 轮。");

        try
        {
            TestResult result = await runner.RunAsync(sequence, ct);
            if (!result.Success)
            {
                return 1;
            }

            Log($"结束：共 {result.Rounds} 轮，用时 {result.Elapsed.TotalSeconds:F2} s。");
            return 0;
        }
        catch (OperationCanceledException)
        {
            Log("已取消。");
            return 0;
        }
    }

    #endregion

    #region 交互模式

    private static async Task RunInteractiveAsync(OmronPlcChannel channel, TestSequenceRunner runner, CancellationToken ct)
    {
        Console.WriteLine();
        Console.WriteLine($"已连接 {channel.Options.EndpointText}，本机节点 {channel.Client.AssignedNode}。");
        Console.WriteLine("输入 help 查看命令，exit 退出。");
        Console.WriteLine();

        PrintTagTable(channel.Catalog);
        await ReadAllAndPrintAsync(channel, ct);

        while (!ct.IsCancellationRequested)
        {
            Console.Write("fins> ");
            string? line = Console.ReadLine();
            if (line is null)
            {
                break;
            }

            line = line.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string command = parts[0].ToLowerInvariant();

            try
            {
                switch (command)
                {
                    case "exit":
                    case "quit":
                        return;
                    case "help":
                        CliOptions.PrintUsage();
                        break;
                    case "tags":
                        PrintTagTable(channel.Catalog);
                        break;
                    case "read":
                        await ReadOneAsync(channel, parts, ct);
                        break;
                    case "readall":
                        await ReadAllAndPrintAsync(channel, ct);
                        break;
                    case "write":
                        await WriteAsync(channel, parts, ct);
                        break;
                    case "pulse":
                        await PulseAsync(channel, parts, ct);
                        break;
                    case "axis":
                        await AxisAsync(channel, parts, ct);
                        break;
                    case "raw":
                        await RawReadAsync(channel, parts, ct);
                        break;
                    case "raww":
                        await RawWriteAsync(channel, parts, ct);
                        break;
                    case "probe":
                        // 自检要用独立连接，先断开主连接，否则会抢同一个 PLC 会话
                        channel.Disconnect();
                        await ProbeProtocolAsync(channel.Options, ct);
                        try
                        {
                            await channel.ConnectAsync(ct);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("✗ 自检后重连失败：" + ex.Message);
                        }

                        break;
                    case "watch":
                        StartOrStopWatch(channel, parts);
                        break;
                    case "run":
                        await RunOnceAsync(runner, parts, ct);
                        break;
                    default:
                        Console.WriteLine("未知命令，输入 help 查看。");
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine("✗ " + ex.Message);
            }
        }

        StopWatch();
    }

    private static async Task ReadOneAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 2)
        {
            Console.WriteLine("用法：read <变量名>");
            return;
        }

        var tag = channel.Catalog.Find(parts[1]);
        if (tag is null)
        {
            Console.WriteLine($"变量表中不存在 {parts[1]}");
            return;
        }

        var snapshot = await channel.ReadTagAsync(tag, ct);
        Console.WriteLine(snapshot.Ok
            ? $"  {tag.Name} = {snapshot.Text}   ({tag.CodesysAddress} → {tag.FinsAddressText})"
            : $"  {tag.Name} 读取失败：{snapshot.Error}");
    }

    private static async Task ReadAllAndPrintAsync(OmronPlcChannel channel, CancellationToken ct)
    {
        var snapshots = await channel.ReadAllAsync(ct);
        foreach (var snapshot in snapshots)
        {
            Console.WriteLine(snapshot.Ok
                ? $"  {snapshot.Tag.Name,-28} {snapshot.Tag.FinsAddressText,-22} {snapshot.Text}"
                : $"  {snapshot.Tag.Name,-28} {"读取失败",-22} {snapshot.Error}");
        }
    }

    private static async Task WriteAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 3)
        {
            Console.WriteLine("用法：write <变量名> <值>");
            return;
        }

        string value = string.Join(" ", parts.Skip(2));
        await channel.WriteByNameAsync(parts[1], value, ct);
        Console.WriteLine($"  ✓ {parts[1]} = {value}");
    }

    private static async Task PulseAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 2)
        {
            Console.WriteLine("用法：pulse <变量名> [保持毫秒]");
            return;
        }

        var tag = channel.Catalog.Find(parts[1]);
        if (tag is null)
        {
            Console.WriteLine($"变量表中不存在 {parts[1]}");
            return;
        }

        int hold = parts.Length >= 3 && int.TryParse(parts[2], out int ms) ? ms : 200;
        await channel.PulseAsync(tag, hold, ct);
        Console.WriteLine($"  ✓ 脉冲 {tag.Name}（{hold} ms）");
    }

    private static async Task AxisAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 3)
        {
            Console.WriteLine("用法：axis <A|B> power|stop|reset|setpos|move|gear | axis <A|B> target <位置> <速度>");
            return;
        }

        var tags = AxisTags.Resolve(channel.Catalog, parts[1], out string error);
        if (tags is null)
        {
            Console.WriteLine("✗ " + error);
            return;
        }

        var axis = new AxisControlService(channel, tags);
        switch (parts[2].ToLowerInvariant())
        {
            case "power":
                await axis.PowerOnAsync(ct);
                break;
            case "stop":
                await axis.StopAsync(ct);
                break;
            case "reset":
                await axis.ResetAsync(ct);
                break;
            case "setpos":
                await axis.SetPositionAsync(ct);
                break;
            case "move":
                await axis.MoveAsync(ct);
                break;
            case "gear":
                await axis.EngageGearAsync(ct);
                break;
            case "target":
                if (parts.Length < 5 || !double.TryParse(parts[3], out double position) || !double.TryParse(parts[4], out double velocity))
                {
                    Console.WriteLine("用法：axis <A|B> target <位置> <速度>");
                    return;
                }

                await axis.ApplyTargetAsync(position, velocity, ct);
                Console.WriteLine($"  ✓ 轴 {tags.Prefix} 目标：位置 {position} / 速度 {velocity}");
                return;
            default:
                Console.WriteLine("未知轴命令：" + parts[2]);
                return;
        }

        Console.WriteLine($"  ✓ 轴 {tags.Prefix} 命令 {parts[2]} 已发送");
    }

    /// <summary>区域自检：找出哪个区（D/W/CIO/H/A）能读通。</summary>
    private static async Task ProbeProtocolAsync(FinsOptions options, CancellationToken ct)
    {
        Console.WriteLine("  开始区域自检（D / W / CIO / H / A 各读字 0）…");
        var (attempts, winner) = await ProtocolProbe.RunAsync(options, line => Console.WriteLine("  " + line), ct);

        if (winner is null)
        {
            Console.WriteLine($"  自检失败：{attempts.Count} 个区都读不通，检查 IP/端口/FINS-TCP 是否开启。");
            return;
        }

        Console.WriteLine($"  自检通过：{winner.AreaName} 可读（首字 0x{winner.Value:X4}）");
        Console.WriteLine("  若 %M 都在这个区，把 config/tags.json 里的 \"Area\" 都改成对应枚举名（Dm/Work/Cio/Holding/Auxiliary）。");
    }

    private static async Task RawReadAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 4
            || !Enum.TryParse(parts[1], true, out FinsMemoryArea area)
            || !int.TryParse(parts[2], out int word)
            || !int.TryParse(parts[3], out int count))
        {
            Console.WriteLine("用法：raw <区域名 Dm/Work/Cio/Holding/Auxiliary> <字地址> <字数>");
            return;
        }

        var (words, hex) = await channel.ReadRawAsync(area, word, count, ct);
        Console.WriteLine($"  {area.ToDisplayName()} {word} 起 {words.Length} 字：{hex}");
    }

    private static async Task RawWriteAsync(OmronPlcChannel channel, string[] parts, CancellationToken ct)
    {
        if (parts.Length < 4
            || !Enum.TryParse(parts[1], true, out FinsMemoryArea area)
            || !int.TryParse(parts[2], out int word)
            || !ushort.TryParse(parts[3], System.Globalization.NumberStyles.HexNumber, null, out ushort value))
        {
            Console.WriteLine("用法：raww <区域名> <字地址> <HEX值，例如 00FF>");
            return;
        }

        await channel.WriteRawWordAsync(area, word, value, ct);
        Console.WriteLine($"  ✓ {area.ToDisplayName()} {word} ← 0x{value:X4}");
    }

    private static async Task RunOnceAsync(TestSequenceRunner runner, string[] parts, CancellationToken ct)
    {
        string path = parts.Length >= 2
            ? parts[1]
            : Path.Combine(AppContext.BaseDirectory, "config", "test-sequence.json");

        if (!File.Exists(path))
        {
            Console.WriteLine("✗ 找不到序列文件：" + path);
            return;
        }

        var result = await runner.RunAsync(TestSequence.Load(path), ct);
        Console.WriteLine(result.Success
            ? $"  ✓ 序列通过（{result.Elapsed.TotalSeconds:F2} s）"
            : $"  ✗ 第 {result.FailedStep} 步失败：{result.Error}");
    }

    private static void StartOrStopWatch(OmronPlcChannel channel, string[] parts)
    {
        StopWatch();

        if (parts.Length >= 2 && parts[1].Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("监视已停止。");
            return;
        }

        int period = parts.Length >= 2 && int.TryParse(parts[1], out int ms) ? Math.Max(50, ms) : 500;
        _watchCts = new CancellationTokenSource();
        var token = _watchCts.Token;

        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                var stopwatch = Stopwatch.StartNew();
                try
                {
                    var snapshots = await channel.ReadAllAsync(token);
                    stopwatch.Stop();
                    string payload = string.Join(" ", snapshots.Select(s => $"{s.Tag.Name}={(s.Ok ? s.Text : "ERR")}"));
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {stopwatch.Elapsed.TotalMilliseconds,5:F0}ms {payload}");
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("watch 失败：" + ex.Message);
                }

                try
                {
                    await Task.Delay(period, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, token);

        Console.WriteLine($"监视已启动，周期 {period} ms（watch off 停止）。");
    }

    private static void StopWatch()
    {
        _watchCts?.Cancel();
        _watchCts?.Dispose();
        _watchCts = null;
    }

    #endregion

    private static void PrintTagTable(TagCatalog catalog)
    {
        Console.WriteLine($"{"变量名",-28}{"类型",-10}{"CODESYS 地址",-14}{"FINS 地址",-20}说明");
        Console.WriteLine(new string('-', 110));
        foreach (var tag in catalog.Tags)
        {
            string type = tag.IsArray ? $"{tag.DataType.ToDisplayName()}[{tag.ArrayLength}]" : tag.DataType.ToDisplayName();
            Console.WriteLine($"{tag.Name,-28}{type,-10}{tag.CodesysAddress,-14}{tag.FinsAddressText,-20}{tag.Description}");
        }

        Console.WriteLine();
    }

    private static void Log(string message) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {message}");
}
