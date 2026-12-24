using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Fins.Core.Fins;

namespace Fins.Core.Tags;

/// <summary>PLC 变量数据类型（对应 CODESYS 的 BOOL/INT/LREAL 等）。</summary>
public enum PlcDataType
{
    Bool,
    Int16,
    Int32,
    Word,
    DWord,
    Real,
    LReal
}

/// <summary>变量方向。</summary>
public enum TagDirection
{
    /// <summary>只读（PLC → 上位机）。</summary>
    Read,

    /// <summary>只写（上位机 → PLC）。</summary>
    Write,

    /// <summary>可读可写。</summary>
    ReadWrite
}

public static class PlcDataTypeText
{
    public static string ToDisplayName(this PlcDataType type) => type switch
    {
        PlcDataType.Bool => "BOOL",
        PlcDataType.Int16 => "INT",
        PlcDataType.Int32 => "DINT",
        PlcDataType.Word => "WORD",
        PlcDataType.DWord => "DWORD",
        PlcDataType.Real => "REAL",
        PlcDataType.LReal => "LREAL",
        _ => type.ToString()
    };

    /// <summary>单个元素占用的字节数。</summary>
    public static int SizeInBytes(this PlcDataType type) => type switch
    {
        PlcDataType.Bool => 1,
        PlcDataType.Int16 => 2,
        PlcDataType.Word => 2,
        PlcDataType.Int32 => 4,
        PlcDataType.DWord => 4,
        PlcDataType.Real => 4,
        PlcDataType.LReal => 8,
        _ => 2
    };

    public static PlcDataType Parse(string text) => text.Trim().ToUpperInvariant() switch
    {
        "BOOL" or "BIT" => PlcDataType.Bool,
        "INT" or "INT16" or "SHORT" => PlcDataType.Int16,
        "DINT" or "INT32" => PlcDataType.Int32,
        "WORD" or "UINT" => PlcDataType.Word,
        "DWORD" or "UDINT" => PlcDataType.DWord,
        "REAL" or "FLOAT" => PlcDataType.Real,
        "LREAL" or "DOUBLE" => PlcDataType.LReal,
        _ => throw new FormatException($"无法识别的数据类型：{text}")
    };
}

/// <summary>
/// 一个 PLC 变量定义。
/// CodesysAddress 写法与 CODESYS 的 AT 声明一致（%MX100.0 / %ML1500），
/// FINS 地址由它按“字节偏移 → 字地址”规则换算，换算结果可手工覆盖。
/// </summary>
public sealed class PlcTag
{
    private static readonly Regex AddressPattern = new(
        @"^%\s*(?<area>[A-Za-z])\s*(?<size>[XBWDL])\s*(?<number>\d+)(?:\s*\.\s*(?<bit>\d+))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Name { get; set; } = string.Empty;

    public PlcDataType DataType { get; set; } = PlcDataType.Bool;

    /// <summary>CODESYS 直接地址，例如 %MX100.0、%ML1500；留空表示内部变量（不参与 FINS 通讯）。</summary>
    public string CodesysAddress { get; set; } = string.Empty;

    /// <summary>FINS 内存区，默认 D 数据区。</summary>
    public FinsMemoryArea Area { get; set; } = FinsMemoryArea.Dm;

    /// <summary>数组长度，1 表示标量。</summary>
    public int ArrayLength { get; set; } = 1;

    public TagDirection Direction { get; set; } = TagDirection.ReadWrite;

    public string Description { get; set; } = string.Empty;

    /// <summary>手工覆盖的 FINS 字地址，小于 0 表示按 CodesysAddress 自动换算。</summary>
    public int WordAddressOverride { get; set; } = -1;

    /// <summary>手工覆盖的 FINS 位号（0..15），小于 0 表示按 CodesysAddress 自动换算。</summary>
    public int BitPositionOverride { get; set; } = -1;

    [JsonIgnore]
    public int WordAddress { get; private set; }

    [JsonIgnore]
    public int BitPosition { get; private set; } = -1;

    [JsonIgnore]
    public string AddressError { get; private set; } = string.Empty;

    [JsonIgnore]
    public bool IsInternal => string.IsNullOrWhiteSpace(CodesysAddress);

    [JsonIgnore]
    public bool IsArray => ArrayLength > 1;

    [JsonIgnore]
    public bool IsReadable => Direction != TagDirection.Write;

    [JsonIgnore]
    public bool IsWritable => Direction != TagDirection.Read;

    [JsonIgnore]
    public int ElementWordCount => Math.Max(1, DataType.SizeInBytes() / 2);

    [JsonIgnore]
    public int WordCount => IsInternal ? 0 : ElementWordCount * Math.Max(1, ArrayLength);

    /// <summary>FINS 地址显示文本，例如 “D 4004 (4 字)”。</summary>
    [JsonIgnore]
    public string FinsAddressText => IsInternal
        ? "—（内部变量）"
        : DataType == PlcDataType.Bool
            ? $"{Area.ToDisplayName()} {WordAddress}.{BitPosition:00}"
            : $"{Area.ToDisplayName()} {WordAddress}（{WordCount} 字）";

    /// <summary>按 CodesysAddress 重新计算 FINS 字/位地址。</summary>
    public void Refresh()
    {
        AddressError = string.Empty;
        WordAddress = 0;
        BitPosition = -1;

        if (IsInternal)
        {
            return;
        }

        var match = AddressPattern.Match(CodesysAddress.Trim());
        if (!match.Success)
        {
            AddressError = $"无法解析地址 {CodesysAddress}";
            return;
        }

        char size = char.ToUpperInvariant(match.Groups["size"].Value[0]);
        int number = int.Parse(match.Groups["number"].Value);
        bool hasBit = match.Groups["bit"].Success;
        int bit = hasBit ? int.Parse(match.Groups["bit"].Value) : 0;

        int unitBytes = size switch
        {
            'B' => 1,
            'W' => 2,
            'D' => 4,
            'L' => 8,
            'X' => 1,
            _ => 1
        };

        // CODESYS 直接地址以“该尺寸单位的序号”编址：%ML1500 = 第 1500 个 LREAL，
        // 换算到字节偏移后除以 2 得到 FINS 字地址（字 = 2 字节）。
        int byteOffset = number * unitBytes;
        int word = byteOffset / 2;
        int bitInWord = (byteOffset % 2) * 8 + (hasBit ? bit : 0);

        WordAddress = WordAddressOverride >= 0 ? WordAddressOverride : word;
        BitPosition = DataType == PlcDataType.Bool
            ? (BitPositionOverride >= 0 ? BitPositionOverride : bitInWord)
            : -1;

        if (DataType == PlcDataType.Bool && !hasBit && BitPositionOverride < 0)
        {
            AddressError = $"BOOL 变量 {Name} 的地址缺少位号（示例 %MX100.0）";
        }
    }

    /// <summary>在变量表中复制一份定义（用于生成新变量）。</summary>
    public PlcTag Clone() => (PlcTag)MemberwiseClone();
}
