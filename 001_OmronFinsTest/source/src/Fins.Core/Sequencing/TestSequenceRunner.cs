using System.Diagnostics;
using Fins.Core.Control;
using Fins.Core.Plc;
using Fins.Core.Tags;

namespace Fins.Core.Sequencing;

/// <summary>序列执行上下文：给各步骤处理器共享的通道、轴服务与日志出口。</summary>
public sealed class SequenceContext
{
    public SequenceContext(OmronPlcChannel channel, Action<string>? log = null)
    {
        Channel = channel;
        Log = log ?? (_ => { });
    }

    public OmronPlcChannel Channel { get; }

    public Action<string> Log { get; }

    /// <summary>取某轴命令层，便于自定义步骤直接调用轴命令。</summary>
    public AxisControlService CreateAxis(string prefix)
    {
        var tags = AxisTags.Resolve(Channel.Catalog, prefix, out string error)
                   ?? throw new InvalidOperationException(error);
        return new AxisControlService(Channel, tags);
    }

    public async Task<TagSnapshot> ReadAsync(string tagName, CancellationToken ct)
    {
        var tag = Channel.Catalog.Find(tagName) ?? throw new ArgumentException($"变量表中不存在 {tagName}");
        return await Channel.ReadTagAsync(tag, ct).ConfigureAwait(false);
    }

    /// <summary>把快照转成可比较的标量（数组按 Index 取值）。</summary>
    public static double Scalar(TagSnapshot snapshot, int index)
    {
        switch (snapshot.Value)
        {
            case double[] doubles:
                return index >= 0 && index < doubles.Length ? doubles[index] : double.NaN;
            case short[] shorts:
                return index >= 0 && index < shorts.Length ? shorts[index] : double.NaN;
            case int[] ints:
                return index >= 0 && index < ints.Length ? ints[index] : double.NaN;
            case bool b:
                return b ? 1 : 0;
            default:
                return snapshot.AsDouble();
        }
    }
}

/// <summary>步骤处理器接口：新增步骤类型只需实现本接口并 Register。</summary>
public interface ISequenceStepHandler
{
    string Kind { get; }

    Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct);
}

/// <summary>
/// 多种结果的分支步骤处理器：返回 true 走正向输出端口（判定「通过」/ 等待条件「满足」），
/// 返回 false 走负向输出端口（判定「不通过」/ 等待条件「超时」）。
/// </summary>
public interface ISequenceDecisionHandler
{
    Task<(bool Passed, string Message)> EvaluateAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct);
}

/// <summary>测试序列执行器。默认内置 write/pulse/delay/waitUntil/assert/log 六种步骤。</summary>
public sealed class TestSequenceRunner
{
    private readonly SequenceContext _context;
    private readonly List<ISequenceStepHandler> _handlers = new();

    public TestSequenceRunner(OmronPlcChannel channel, Action<string>? log = null)
    {
        _context = new SequenceContext(channel, log);
        Register(new WriteStepHandler());
        Register(new PulseStepHandler());
        Register(new DelayStepHandler());
        Register(new WaitUntilStepHandler());
        Register(new AssertStepHandler());
        Register(new LogStepHandler());
    }

    public void Register(ISequenceStepHandler handler)
    {
        _handlers.RemoveAll(h => string.Equals(h.Kind, handler.Kind, StringComparison.OrdinalIgnoreCase));
        _handlers.Add(handler);
    }

    public IReadOnlyList<string> SupportedKinds => _handlers.Select(h => h.Kind).ToList();

    /// <summary>每轮开始时触发，参数为轮次（从 1 开始）。</summary>
    public event Action<int>? RoundStarted;

    /// <summary>每一步开始执行前触发，参数为当前步骤对象（供流程图高亮当前节点）。</summary>
    public event Action<TestSequenceStep>? StepStarted;

    /// <summary>
    /// 执行整条序列：沿 Connections 从唯一起点逐步执行；有多个结果的节点（判定 assert、等待条件 waitUntil）
    /// 根据结果走正向（pass：判定通过 / 等待满足）或负向（fail：判定不通过 / 等待超时）输出；
    /// fail 端口未连接时负向结果直接结束本轮并失败。
    /// 旧版无连线脚本按 Steps 列表顺序执行；Repeat 决定跑几轮。
    /// </summary>
    public async Task<TestResult> RunAsync(TestSequence sequence, CancellationToken ct = default)
    {
        if (!TestSequenceGraph.TryValidate(sequence, out string graphError))
        {
            throw new InvalidOperationException(graphError);
        }

        var byId = sequence.Steps.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? nextMap = null;
        List<TestSequenceStep>? linearSteps = null;
        string startId;

        if (sequence.Connections is null || sequence.Connections.Count == 0)
        {
            linearSteps = sequence.Steps;
            startId = sequence.Steps[0].Id;
        }
        else
        {
            nextMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var connection in sequence.Connections)
            {
                var fromStep = byId[connection.From];
                string port = TestSequenceGraph.NormalizePort(connection.FromPort, fromStep);
                nextMap[connection.From + "|" + port] = connection.To;
                targets.Add(connection.To);
            }

            startId = sequence.Steps.First(s => !targets.Contains(s.Id)).Id;
        }

        string? NextAfter(TestSequenceStep step, string port)
        {
            if (nextMap is not null)
            {
                return nextMap.TryGetValue(step.Id + "|" + port, out string? next) ? next : null;
            }

            int index = linearSteps!.IndexOf(step);
            return index >= 0 && index + 1 < linearSteps.Count ? linearSteps[index + 1].Id : null;
        }

        bool HasBranch(TestSequenceStep step, string port) =>
            nextMap is not null && nextMap.ContainsKey(step.Id + "|" + port);

        var stopwatch = Stopwatch.StartNew();
        var result = new TestResult { SequenceName = sequence.Name };
        int planned = sequence.Repeat;                       // <=0 表示无限循环
        string loopText = planned <= 0 ? "无限循环，取消即停" : planned == 1 ? "单次" : $"{planned} 轮";

        _context.Log($"▶ 开始序列「{sequence.Name}」，共 {sequence.Steps.Count} 个节点 × {loopText}。");

        int round = 0;
        while (true)
        {
            round++;
            ct.ThrowIfCancellationRequested();
            RoundStarted?.Invoke(round);

            var roundWatch = Stopwatch.StartNew();
            if (planned != 1)
            {
                _context.Log($"── 第 {round} 轮 ──");
            }

            string? currentId = startId;
            int stepNumber = 0;
            while (currentId is not null)
            {
                ct.ThrowIfCancellationRequested();
                var step = byId[currentId];
                stepNumber++;
                var handler = _handlers.FirstOrDefault(h => string.Equals(h.Kind, step.Kind, StringComparison.OrdinalIgnoreCase));
                if (handler is null)
                {
                    throw new InvalidOperationException($"不支持的步骤类型：{step.Kind}（可用：{string.Join('/', SupportedKinds)}）");
                }

                StepStarted?.Invoke(step);
                _context.Log($"  [第 {stepNumber} 步] {Describe(step)}");
                string nextPort = TestSequenceGraph.PortOut;
                try
                {
                    if (handler is ISequenceDecisionHandler decision)
                    {
                        var (passed, message) = await decision.EvaluateAsync(_context, step, ct).ConfigureAwait(false);
                        _context.Log($"      ↳ {message}");
                        if (passed)
                        {
                            nextPort = TestSequenceGraph.PortPass;
                        }
                        else
                        {
                            if (!HasBranch(step, TestSequenceGraph.PortFail))
                            {
                                // 与旧版行为一致：负向分支未连接时，判定不通过 / 等待超时直接终止本轮
                                throw new InvalidOperationException(message);
                            }

                            nextPort = TestSequenceGraph.PortFail;
                            string failBranch = TestSequenceGraph.PortDisplayName(step, TestSequenceGraph.PortFail);
                            _context.Log($"      ↳ 进入「{failBranch}」分支");
                        }
                    }
                    else
                    {
                        await handler.ExecuteAsync(_context, step, ct).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    _context.Log("■ 序列被取消。");
                    throw;
                }
                catch (Exception ex)
                {
                    result.FailedStep = stepNumber;
                    result.Rounds = round;
                    result.Error = ex.Message;
                    _context.Log($"✗ 第 {round} 轮第 {stepNumber} 步失败：{ex.Message}");
                    stopwatch.Stop();
                    result.Elapsed = stopwatch.Elapsed;
                    return result;
                }

                currentId = NextAfter(step, nextPort);
            }

            result.Rounds = round;
            if (planned > 0 && round >= planned)
            {
                stopwatch.Stop();
                result.Success = true;
                result.Elapsed = stopwatch.Elapsed;
                _context.Log(round == 1
                    ? $"✔ 序列「{sequence.Name}」通过，用时 {result.Elapsed.TotalSeconds:F2} s。"
                    : $"✔ 序列「{sequence.Name}」完成 {round} 轮，用时 {result.Elapsed.TotalSeconds:F2} s。");
                return result;
            }

            _context.Log($"✔ 第 {round} 轮完成，用时 {roundWatch.Elapsed.TotalSeconds:F2} s，继续。");
            if (sequence.RepeatDelayMs > 0)
            {
                await Task.Delay(sequence.RepeatDelayMs, ct).ConfigureAwait(false);
            }
        }
    }

    private static string Describe(TestSequenceStep step) => step.Kind.ToLowerInvariant() switch
    {
        "write" => DescribeWrite(step),
        "pulse" => $"脉冲 {step.Tag}（保持 {step.HoldMs} ms）",
        "delay" => $"等待 {step.DelayMs} ms",
        "waituntil" => $"等待 {step.Tag} {step.Condition} {step.Value}（{SequenceStepCatalog.WaitTimeoutText(step.TimeoutMs)}）",
        "assert" => $"判定 {step.Tag} {step.Condition} {step.Value} ±{step.Tolerance}",
        "log" => step.Note ?? "记录",
        _ => step.ToString()
    };

    private static string DescribeWrite(TestSequenceStep step)
    {
        var writes = step.Writes is { Count: > 0 }
            ? step.Writes
            : new List<TestSequenceWriteItem> { new() { Tag = step.Tag, Value = step.Value } };
        return writes.Count == 1
            ? $"写入 {writes[0].Tag} = {writes[0].Value}"
            : $"写入 {writes.Count} 个变量：{string.Join("，", writes.Select(w => $"{w.Tag} = {w.Value}"))}";
    }
}

public sealed class TestResult
{
    public string SequenceName { get; set; } = string.Empty;

    public bool Success { get; set; }

    public int FailedStep { get; set; }

    public string? Error { get; set; }

    /// <summary>已完成的轮数（失败时为失败所在轮次）。</summary>
    public int Rounds { get; set; }

    public TimeSpan Elapsed { get; set; }
}

#region 内置步骤处理器

internal sealed class WriteStepHandler : ISequenceStepHandler
{
    public string Kind => "write";

    public async Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        var writes = step.Writes is { Count: > 0 }
            ? step.Writes
            : new List<TestSequenceWriteItem> { new() { Tag = step.Tag, Value = step.Value } };

        for (int i = 0; i < writes.Count; i++)
        {
            var write = writes[i];
            string tagName = write.Tag?.Trim() ?? string.Empty;
            string value = write.Value?.Trim() ?? string.Empty;
            if (tagName.Length == 0 || write.Value is null)
            {
                throw new ArgumentException(writes.Count > 1
                    ? $"write 步骤第 {i + 1} 个变量需要填写变量名与写入值。"
                    : "write 步骤需要 tag 与 value。");
            }

            var tag = context.Channel.Catalog.Find(tagName)
                      ?? throw new ArgumentException($"变量表中不存在 {tagName}");
            await context.Channel.WriteByNameAsync(tagName, value, ct).ConfigureAwait(false);

            // 写入后立即回读，日志显示 PLC 中实际值；不一致直接报错，避免“以为写进去了”继续等待
            var snapshot = await context.Channel.ReadTagAsync(tag, ct).ConfigureAwait(false);
            if (!snapshot.Ok)
            {
                throw new InvalidOperationException($"写入 {tagName} = {value} 后回读失败：{snapshot.Error}");
            }

            context.Log($"      ↳ 回读 {tagName} = {snapshot.Text}");
            if (!ValuesMatch(value, snapshot))
            {
                throw new InvalidOperationException(
                    $"写入 {tagName} = {value} 后回读不一致，PLC 实际值为 {snapshot.Text}");
            }
        }
    }

    private static bool ValuesMatch(string expected, TagSnapshot snapshot)
    {
        var text = expected.Trim();
        if (snapshot.Value is bool b)
        {
            return text.ToLowerInvariant() switch
            {
                "1" or "true" or "on" => b,
                "0" or "false" or "off" => !b,
                _ => false
            };
        }

        if (double.TryParse(text, out var exp) && !double.IsNaN(snapshot.AsDouble()))
        {
            return Math.Abs(snapshot.AsDouble() - exp) <= 1e-3;
        }

        static string Normalize(string s) => s.Replace(" ", "").Replace("[", "").Replace("]", "");
        return string.Equals(Normalize(snapshot.Text), Normalize(text), StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class PulseStepHandler : ISequenceStepHandler
{
    public string Kind => "pulse";

    public async Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(step.Tag))
        {
            throw new ArgumentException("pulse 步骤需要 tag。");
        }

        var tag = context.Channel.Catalog.Find(step.Tag)
                  ?? throw new ArgumentException($"变量表中不存在 {step.Tag}");
        await context.Channel.PulseAsync(tag, step.HoldMs, ct).ConfigureAwait(false);
    }
}

internal sealed class DelayStepHandler : ISequenceStepHandler
{
    public string Kind => "delay";

    public Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct) =>
        Task.Delay(Math.Max(1, step.DelayMs), ct);
}

internal sealed class WaitUntilStepHandler : ISequenceStepHandler, ISequenceDecisionHandler
{
    public string Kind => "waitUntil";

    /// <summary>
    /// 条件满足返回 true（走「满足」分支）；超时返回 false（走「超时」分支）。
    /// TimeoutMs 小于等于 0 表示一直等待：不会超时，直到条件满足或被取消。
    /// </summary>
    public async Task<(bool Passed, string Message)> EvaluateAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(step.Tag))
        {
            throw new ArgumentException("waitUntil 步骤需要 tag。");
        }

        double expected = double.TryParse(step.Value, out var parsed) ? parsed : 0;
        bool infinite = step.TimeoutMs <= 0;
        var stopwatch = Stopwatch.StartNew();
        string lastText = string.Empty;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (!infinite && stopwatch.ElapsedMilliseconds >= step.TimeoutMs)
            {
                break;
            }

            var snapshot = await context.ReadAsync(step.Tag, ct).ConfigureAwait(false);
            if (snapshot.Ok)
            {
                lastText = snapshot.Text;
                double actual = SequenceContext.Scalar(snapshot, step.Index);
                if (SequenceCondition.Evaluate(step.Condition, actual, expected, step.Tolerance))
                {
                    return (true, $"条件满足：{step.Tag} 当前 {actual:0.####}，满足 {step.Condition} {expected}（容差 {step.Tolerance}）");
                }
            }
            else
            {
                lastText = snapshot.Error ?? "读取失败";
            }

            if (!infinite && stopwatch.ElapsedMilliseconds >= step.TimeoutMs)
            {
                break;
            }

            await Task.Delay(Math.Max(20, step.PollMs), ct).ConfigureAwait(false);
        }

        string timeoutText = infinite ? "一直等待" : $"{step.TimeoutMs} ms";
        return (false, $"等待 {step.Tag} 条件「{step.Condition} {step.Value}」超时（{timeoutText}），最后值：{lastText}");
    }

    public async Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        var (met, message) = await EvaluateAsync(context, step, ct).ConfigureAwait(false);
        if (!met)
        {
            throw new TimeoutException(message);
        }
    }
}

internal sealed class AssertStepHandler : ISequenceStepHandler, ISequenceDecisionHandler
{
    public string Kind => "assert";

    public async Task<(bool Passed, string Message)> EvaluateAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(step.Tag))
        {
            throw new ArgumentException("assert 步骤需要 tag。");
        }

        double expected = double.TryParse(step.Value, out var parsed) ? parsed : 0;
        var snapshot = await context.ReadAsync(step.Tag, ct).ConfigureAwait(false);
        if (!snapshot.Ok)
        {
            throw new InvalidOperationException($"判定失败，读取 {step.Tag} 出错：{snapshot.Error}");
        }

        double actual = SequenceContext.Scalar(snapshot, step.Index);
        bool passed = SequenceCondition.Evaluate(step.Condition, actual, expected, step.Tolerance);
        string message = passed
            ? $"判定通过：{step.Tag} 当前 {actual:0.####}，满足 {step.Condition} {expected}（容差 {step.Tolerance}）"
            : $"判定不通过：{step.Tag} 当前 {actual:0.####}，期望 {step.Condition} {expected}（容差 {step.Tolerance}）";
        return (passed, message);
    }

    public async Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        var (passed, message) = await EvaluateAsync(context, step, ct).ConfigureAwait(false);
        if (!passed)
        {
            throw new InvalidOperationException(message);
        }
    }
}

internal sealed class LogStepHandler : ISequenceStepHandler
{
    public string Kind => "log";

    public Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        context.Log("  · " + (step.Note ?? string.Empty));
        return Task.CompletedTask;
    }
}

#endregion
