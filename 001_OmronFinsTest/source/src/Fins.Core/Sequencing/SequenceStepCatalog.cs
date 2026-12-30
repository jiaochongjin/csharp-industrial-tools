namespace Fins.Core.Sequencing;

/// <summary>流程图左侧步骤库中的一种步骤类型。</summary>
public sealed record SequenceStepKindInfo(string Kind, string Title, string Badge, string Description);

/// <summary>测试序列步骤类型的统一目录（双端共用）：提供步骤库、默认参数与节点摘要。</summary>
public static class SequenceStepCatalog
{
    public static IReadOnlyList<SequenceStepKindInfo> All { get; } = new[]
    {
        new SequenceStepKindInfo("write", "写变量", "写", "写入目标值并回读校验"),
        new SequenceStepKindInfo("pulse", "按钮脉冲", "冲", "置位按钮并保持后复位"),
        new SequenceStepKindInfo("delay", "延时", "延", "固定等待指定毫秒"),
        new SequenceStepKindInfo("waitUntil", "等待条件", "等", "轮询变量直到条件满足或超时；超时填 0 表示一直等待"),
        new SequenceStepKindInfo("assert", "判定", "判", "立即检查变量是否合格"),
        new SequenceStepKindInfo("log", "日志", "志", "在运行日志中输出提示")
    };

    public static SequenceStepKindInfo? Find(string? kind) =>
        All.FirstOrDefault(x => string.Equals(x.Kind, kind, StringComparison.OrdinalIgnoreCase));

    public static string KindTitle(string? kind) => Find(kind)?.Title ?? TestSequenceGraph.KindTitle(kind);

    public static string Badge(string? kind) => Find(kind)?.Badge ?? "步";

    public static string NormalizeKind(string? kind)
    {
        string key = (kind ?? string.Empty).Trim();
        return Find(key)?.Kind ?? "write";
    }

    /// <summary>按类型创建一个带合理默认参数的步骤节点。</summary>
    public static TestSequenceStep Create(string kind, string id)
    {
        string normalized = NormalizeKind(kind);
        var step = new TestSequenceStep { Id = id, Kind = normalized };
        switch (normalized)
        {
            case "write":
                step.Tag = string.Empty;
                step.Value = "0";
                step.Writes = new List<TestSequenceWriteItem>
                {
                    new() { Tag = string.Empty, Value = "0" }
                };
                break;
            case "pulse":
                step.Tag = string.Empty;
                step.HoldMs = 200;
                break;
            case "delay":
                step.DelayMs = 500;
                break;
            case "waitUntil":
                step.Tag = string.Empty;
                step.Condition = "reached";
                step.Value = "0";
                step.Tolerance = 0.5;
                step.PollMs = 50;
                step.TimeoutMs = 100000;
                break;
            case "assert":
                step.Tag = string.Empty;
                step.Condition = "falsy";
                step.Value = "0";
                step.Tolerance = 0.5;
                break;
            case "log":
                step.Note = "新日志";
                break;
        }

        return step;
    }

    /// <summary>节点卡片上显示的一行摘要。</summary>
    public static string Summary(TestSequenceStep step)
    {
        static string T(string? s) => string.IsNullOrWhiteSpace(s) ? "未填写" : s.Trim();

        return step.Kind.ToLowerInvariant() switch
        {
            "write" => WriteSummary(step),
            "pulse" => $"{T(step.Tag)} · 保持 {step.HoldMs} ms",
            "delay" => $"等待 {step.DelayMs} ms",
            "waituntil" => $"{T(step.Tag)} {T(step.Condition)} {T(step.Value)} · {WaitTimeoutText(step.TimeoutMs)}",
            "assert" => $"{T(step.Tag)} {T(step.Condition)} {T(step.Value)} ±{step.Tolerance}",
            "log" => T(step.Note),
            _ => step.ToString()
        };
    }

    /// <summary>写变量节点摘要：单变量显示“变量 = 值”，多变量显示“第一个变量 = 值 等 N 个变量”。</summary>
    private static string WriteSummary(TestSequenceStep step)
    {
        static string T(string? s) => string.IsNullOrWhiteSpace(s) ? "未填写" : s.Trim();
        var writes = step.Writes;
        if (writes is null || writes.Count == 0)
        {
            return $"{T(step.Tag)} = {T(step.Value)}";
        }

        if (writes.Count == 1)
        {
            return $"{T(writes[0].Tag)} = {T(writes[0].Value)}";
        }

        return $"{T(writes[0].Tag)} = {T(writes[0].Value)} 等 {writes.Count} 个变量";
    }

    /// <summary>等待条件节点摘要中的超时文本：0 或负数表示一直等待。</summary>
    public static string WaitTimeoutText(int timeoutMs) =>
        timeoutMs <= 0 ? "一直等待" : $"超时 {timeoutMs} ms";
}