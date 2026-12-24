using System.Text;
using Fins.Core.Fins;

namespace Fins.Core.Tags;

/// <summary>一次变量读操作的快照，成功与失败都携带，便于界面/日志统一处理。</summary>
public sealed class TagSnapshot
{
    private TagSnapshot(PlcTag tag, bool ok, object? value, string text, string? error)
    {
        Tag = tag;
        Ok = ok;
        Value = value;
        Text = text;
        Error = error;
        Timestamp = DateTime.Now;
    }

    public PlcTag Tag { get; }

    public bool Ok { get; }

    public object? Value { get; }

    /// <summary>用于显示/日志的文本。</summary>
    public string Text { get; }

    public string? Error { get; }

    public DateTime Timestamp { get; }

    public static TagSnapshot Success(PlcTag tag, object? value) =>
        new(tag, true, value, FormatValue(value), null);

    public static TagSnapshot Failure(PlcTag tag, string error) =>
        new(tag, false, null, "读取失败", error);

    public double AsDouble() => Value switch
    {
        double d => d,
        float f => f,
        short s => s,
        int i => i,
        ushort u => u,
        uint ui => ui,
        bool b => b ? 1 : 0,
        _ => double.NaN
    };

    public bool AsBool() => Value switch
    {
        bool b => b,
        double d => Math.Abs(d) > double.Epsilon,
        short s => s != 0,
        int i => i != 0,
        _ => false
    };

    public static string FormatValue(object? value) => value switch
    {
        null => "—",
        bool b => b ? "TRUE" : "FALSE",
        bool[] bits => "[" + string.Join(", ", bits.Select(x => x ? "1" : "0")) + "]",
        double d => d.ToString("0.####"),
        float f => f.ToString("0.####"),
        double[] array => FormatArray(array.Select(x => x.ToString("0.####"))),
        float[] array => FormatArray(array.Select(x => x.ToString("0.####"))),
        short[] shorts => FormatArray(shorts.Select(x => x.ToString())),
        int[] ints => FormatArray(ints.Select(x => x.ToString())),
        ushort[] words => OmronValueCodec.ToHex(words),
        _ => value.ToString() ?? "—"
    };

    private static string FormatArray(IEnumerable<string> items)
    {
        var builder = new StringBuilder("[");
        bool first = true;
        foreach (var item in items)
        {
            if (!first)
            {
                builder.Append(", ");
            }

            builder.Append(item);
            first = false;
        }

        builder.Append(']');
        return builder.ToString();
    }
}
