namespace NetPortDebug.ViewModels;

/// <summary>收发记录条目类型：系统事件、错误、发送、接收。</summary>
public enum TranscriptKind
{
    Event,
    Error,
    Tx,
    Rx
}

/// <summary>
/// 收发记录条目：按语义分段（时间、方向、目标、长度、HEX、ASCII），
/// 由视图按语义着色；同时保留完整文本 <see cref="Text"/> 便于复制与测试断言。
/// </summary>
public sealed class TranscriptEntry
{
    public DateTime Timestamp { get; init; }

    public string TimeText { get; init; } = string.Empty;

    public TranscriptKind Kind { get; init; }

    /// <summary>系统事件 / 错误文本（仅事件类条目使用）。</summary>
    public string EventText { get; init; } = string.Empty;

    /// <summary>发送目标：定向「→ 对端」、广播「广播 N 个客户端」或对端地址（仅收发类条目使用）。</summary>
    public string TargetText { get; init; } = string.Empty;

    /// <summary>是否为定向发送目标（用于强调显示）。</summary>
    public bool IsDirected { get; init; }

    public string LengthText { get; init; } = string.Empty;

    public string HexText { get; init; } = string.Empty;

    public string AsciiText { get; init; } = string.Empty;

    public bool IsMessage => Kind is TranscriptKind.Tx or TranscriptKind.Rx;

    public bool IsEvent => !IsMessage;

    public string DirectionText => Kind switch
    {
        TranscriptKind.Tx => "TX",
        TranscriptKind.Rx => "RX",
        TranscriptKind.Error => "ERR",
        _ => "--"
    };

    /// <summary>纯文本形式（与旧版收发记录格式保持一致，便于复制 / 搜索 / 自测断言）。</summary>
    public string Text => IsMessage
        ? $"{TimeText}  {DirectionText}  {TargetText}  {LengthText}  {HexText}  | {AsciiText}"
        : $"{TimeText}  {DirectionText}  {EventText}";

    public bool Contains(string value) => Text.Contains(value, StringComparison.Ordinal);

    public override string ToString() => Text;

    public static TranscriptEntry Event(DateTime timestamp, string message, bool isError = false) => new()
    {
        Timestamp = timestamp,
        TimeText = timestamp.ToString("HH:mm:ss.fff"),
        Kind = isError ? TranscriptKind.Error : TranscriptKind.Event,
        EventText = message
    };

    public static TranscriptEntry Message(DateTime timestamp, bool isTx, string target, int length, string hex, string ascii) => new()
    {
        Timestamp = timestamp,
        TimeText = timestamp.ToString("HH:mm:ss.fff"),
        Kind = isTx ? TranscriptKind.Tx : TranscriptKind.Rx,
        TargetText = target,
        IsDirected = target.StartsWith('→'),
        LengthText = $"{length} B",
        HexText = hex,
        AsciiText = ascii
    };
}
