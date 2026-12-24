using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fins.Core.Sequencing;

/// <summary>一条测试序列。</summary>
public sealed class TestSequence
{
    public string Name { get; set; } = "未命名序列";

    public string? Description { get; set; }

    /// <summary>
    /// 整条序列的执行轮数：1 = 只跑一遍（默认）；0 = 无限循环，执行到取消为止；N = 跑 N 轮。
    /// 用在「0-100 一直往返」这类耐久测试里，把一轮往返写成步骤，由本字段负责循环。
    /// </summary>
    public int Repeat { get; set; } = 1;

    /// <summary>每轮之间的间隔（毫秒），默认 0。</summary>
    public int RepeatDelayMs { get; set; }

    public List<TestSequenceStep> Steps { get; set; } = new();

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static TestSequence Load(string path) =>
        JsonSerializer.Deserialize<TestSequence>(File.ReadAllText(path), JsonOptions)
        ?? throw new InvalidOperationException($"测试序列文件内容为空：{path}");

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
}

/// <summary>一步测试动作。</summary>
public sealed class TestSequenceStep
{
    /// <summary>write / pulse / delay / waitUntil / assert / log。</summary>
    public string Kind { get; set; } = "write";

    /// <summary>目标变量名（来自 tags.json）。</summary>
    public string? Tag { get; set; }

    /// <summary>写入值或比较值，BOOLEAN 用 true/false，数组用逗号分隔。</summary>
    public string? Value { get; set; }

    /// <summary>
    /// 条件：truthy / falsy / reached / == / != / &gt;= / &lt;= / &gt; / &lt;。
    /// reached 等价于 |PV - Value| &lt;= Tolerance。
    /// </summary>
    public string? Condition { get; set; }

    /// <summary>比较容差。</summary>
    public double Tolerance { get; set; } = 0.01;

    /// <summary>数组变量取第几个元素参与比较，默认 0。</summary>
    public int Index { get; set; }

    /// <summary>按钮保持时间（pulse 步骤）。</summary>
    public int HoldMs { get; set; } = 200;

    /// <summary>延时（delay 步骤）。</summary>
    public int DelayMs { get; set; } = 500;

    /// <summary>等待超时（waitUntil / assert），默认 100 秒。</summary>
    public int TimeoutMs { get; set; } = 100000;

    /// <summary>等待轮询间隔。</summary>
    public int PollMs { get; set; } = 100;

    /// <summary>日志文本（log 步骤）。</summary>
    public string? Note { get; set; }

    public override string ToString() =>
        $"{Kind}{(Tag is null ? string.Empty : " " + Tag)}{(Value is null ? string.Empty : "=" + Value)}";
}

/// <summary>条件比较工具，waitUntil 与 assert 共用。</summary>
public static class SequenceCondition
{
    public static bool Evaluate(string? condition, double actual, double expected, double tolerance)
    {
        string key = (condition ?? "reached").Trim().ToLowerInvariant();
        return key switch
        {
            "truthy" or "true" or "on" => Math.Abs(actual) > double.Epsilon,
            "falsy" or "false" or "off" => Math.Abs(actual) <= double.Epsilon,
            "reached" or "abs" => Math.Abs(actual - expected) <= Math.Abs(tolerance),
            ">=" => actual >= expected - Math.Abs(tolerance),
            "<=" => actual <= expected + Math.Abs(tolerance),
            ">" => actual > expected + Math.Abs(tolerance),
            "<" => actual < expected - Math.Abs(tolerance),
            "==" or "=" => Math.Abs(actual - expected) <= Math.Abs(tolerance),
            "!=" or "<>" => Math.Abs(actual - expected) > Math.Abs(tolerance),
            _ => throw new ArgumentException($"未知条件：{condition}")
        };
    }
}
