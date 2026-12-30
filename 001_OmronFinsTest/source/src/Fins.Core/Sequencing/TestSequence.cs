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

    /// <summary>
    /// 节点连线（有向边）：From 的输出端口连接到 To 的输入端口。
    /// 为空时按 Steps 列表顺序作为线性序列执行，兼容旧版脚本。
    /// </summary>
    public List<TestSequenceConnection> Connections { get; set; } = new();

    /// <summary>
    /// 是否已保存为流程图格式（含节点 ID / 坐标）。旧版线性脚本没有该字段（false），
    /// 加载时会自动按 Steps 顺序生成默认连线和布局；保存流程图时写为 true。
    /// </summary>
    public bool FlowGraph { get; set; }

    /// <summary>
    /// 流程图节点布局版本：0/1 = 旧版横向行优先布局；2 = 竖向列优先布局（输入端口在上、输出端口在下）。
    /// 旧布局加载时自动重排为竖向布局，保存后写入 2，之后保留用户手动拖动的位置。
    /// </summary>
    public int LayoutVersion { get; set; }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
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
    /// <summary>节点唯一标识（图形编辑器中用于连线，保存时自动生成）。</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>节点在流程图画布中的 X 坐标。</summary>
    public double X { get; set; }

    /// <summary>节点在流程图画布中的 Y 坐标。</summary>
    public double Y { get; set; }

    /// <summary>write / pulse / delay / waitUntil / assert / log。</summary>
    public string Kind { get; set; } = "write";

    /// <summary>目标变量名（来自 tags.json）；write 多变量写入时同步保存第一个变量的名称以兼容旧版。</summary>
    public string? Tag { get; set; }

    /// <summary>写入值或比较值，BOOLEAN 用 true/false，数组用逗号分隔；write 多变量写入时同步保存第一个变量的值。</summary>
    public string? Value { get; set; }

    /// <summary>
    /// 写变量步骤（write）的多个写入项：一个节点可依次写入多个变量并逐个回读校验。
    /// 旧版单变量 write 步骤没有该字段，加载时自动由 Tag / Value 迁移生成一项。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<TestSequenceWriteItem>? Writes { get; set; }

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

    /// <summary>等待超时（waitUntil），默认 100 秒；0 表示一直等待（直到条件满足或被取消），不会触发超时分支。</summary>
    public int TimeoutMs { get; set; } = 100000;

    /// <summary>等待轮询间隔。</summary>
    public int PollMs { get; set; } = 100;

    /// <summary>日志文本（log 步骤）。</summary>
    public string? Note { get; set; }

    public override string ToString() =>
        $"{Kind}{(Tag is null ? string.Empty : " " + Tag)}{(Value is null ? string.Empty : "=" + Value)}";
}

/// <summary>写变量步骤中的一项：目标变量名与写入值。</summary>
public sealed class TestSequenceWriteItem
{
    public string? Tag { get; set; }

    public string? Value { get; set; }
}

/// <summary>测试序列节点之间的一条有向连线。</summary>
public sealed class TestSequenceConnection
{
    public string From { get; set; } = string.Empty;

    /// <summary>起点节点的输出端口：普通步骤为 out；分支节点为 pass（判定「通过」/ 等待条件「满足」）或 fail（判定「不通过」/ 等待条件「超时」）。</summary>
    public string FromPort { get; set; } = TestSequenceGraph.PortOut;

    public string To { get; set; } = string.Empty;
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
