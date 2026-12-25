using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using EcatTest.Core.Parsing;

namespace EcatTest.Core.Models;

public enum SdoDataTypeKind
{
    UInt8,
    Int8,
    UInt16,
    Int16,
    UInt32,
    Int32,
    Real,
    Boolean,
    VisibleString,
    OctetString
}

public sealed record SdoDataType(string Name, string Description, SdoDataTypeKind Kind, int FixedByteSize)
{
    public override string ToString() => $"{Name} — {Description}";
}

public static class SdoDataTypes
{
    public static IReadOnlyList<SdoDataType> All { get; } =
    [
        new SdoDataType("UINT8", "8 位无符号整数", SdoDataTypeKind.UInt8, 1),
        new SdoDataType("INT8", "8 位有符号整数", SdoDataTypeKind.Int8, 1),
        new SdoDataType("UINT16", "16 位无符号整数", SdoDataTypeKind.UInt16, 2),
        new SdoDataType("INT16", "16 位有符号整数", SdoDataTypeKind.Int16, 2),
        new SdoDataType("UINT32", "32 位无符号整数", SdoDataTypeKind.UInt32, 4),
        new SdoDataType("INT32", "32 位有符号整数", SdoDataTypeKind.Int32, 4),
        new SdoDataType("REAL", "32 位浮点数", SdoDataTypeKind.Real, 4),
        new SdoDataType("BOOLEAN", "布尔值", SdoDataTypeKind.Boolean, 1),
        new SdoDataType("VISIBLE_STRING", "ASCII/UTF-8 字符串（变长）", SdoDataTypeKind.VisibleString, 0),
        new SdoDataType("OCTET_STRING", "原始字节串（十六进制输入）", SdoDataTypeKind.OctetString, 0)
    ];

    public static SdoDataType FindByName(string? name)
    {
        return All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) ?? All[4];
    }

    public static SdoDataType FromEsiType(string? esiType)
    {
        if (string.IsNullOrWhiteSpace(esiType))
        {
            return All[4];
        }

        string t = esiType.Trim().ToUpperInvariant();
        return t switch
        {
            "BOOLEAN" => FindByName("BOOLEAN"),
            "INTEGER8" or "SINT" or "INT8" => FindByName("INT8"),
            "INTEGER16" or "INT16" => FindByName("INT16"),
            "INTEGER32" or "INT32" or "INTEGER24" => FindByName("INT32"),
            "UNSIGNED8" or "USINT" or "BYTE" or "UINT8" => FindByName("UINT8"),
            "UNSIGNED16" or "UINT" or "WORD" or "UINT16" => FindByName("UINT16"),
            "UNSIGNED32" or "UDINT" or "DWORD" or "UINT32" => FindByName("UINT32"),
            "REAL32" or "REAL" or "FLOAT" => FindByName("REAL"),
            "VISIBLE_STRING" or "STRING" => FindByName("VISIBLE_STRING"),
            "OCTET_STRING" => FindByName("OCTET_STRING"),
            _ when t.Contains("VISIBLE") || t.Contains("STRING") => FindByName("VISIBLE_STRING"),
            _ => FindByName("OCTET_STRING")
        };
    }
}

/// <summary>SDO 数据类型的编解码（小端字节序，与 EtherCAT 从站一致）。</summary>
public static class SdoValueCodec
{
    public static bool TryEncode(SdoDataType type, string? input, out byte[] data, out string error)
    {
        data = Array.Empty<byte>();
        error = "";
        string text = input?.Trim() ?? "";
        try
        {
            switch (type.Kind)
            {
                case SdoDataTypeKind.UInt8:
                {
                    if (!TryParseUInt(text, out ulong v) || v > byte.MaxValue) { error = "UINT8 取值范围 0 ~ 255（支持十进制或 0xFF）"; return false; }
                    data = [ (byte)v ];
                    return true;
                }
                case SdoDataTypeKind.Int8:
                {
                    if (!TryParseInt(text, out long v) || v < sbyte.MinValue || v > sbyte.MaxValue) { error = "INT8 取值范围 -128 ~ 127"; return false; }
                    data = [ unchecked((byte)(sbyte)v) ];
                    return true;
                }
                case SdoDataTypeKind.UInt16:
                {
                    if (!TryParseUInt(text, out ulong v) || v > ushort.MaxValue) { error = "UINT16 取值范围 0 ~ 65535（支持 0xFFFF）"; return false; }
                    data = new byte[2];
                    BinaryPrimitives.WriteUInt16LittleEndian(data, (ushort)v);
                    return true;
                }
                case SdoDataTypeKind.Int16:
                {
                    if (!TryParseInt(text, out long v) || v < short.MinValue || v > short.MaxValue) { error = "INT16 取值范围 -32768 ~ 32767"; return false; }
                    data = new byte[2];
                    BinaryPrimitives.WriteInt16LittleEndian(data, (short)v);
                    return true;
                }
                case SdoDataTypeKind.UInt32:
                {
                    if (!TryParseUInt(text, out ulong v) || v > uint.MaxValue) { error = "UINT32 取值范围 0 ~ 4294967295（支持 0xFFFFFFFF）"; return false; }
                    data = new byte[4];
                    BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)v);
                    return true;
                }
                case SdoDataTypeKind.Int32:
                {
                    if (!TryParseInt(text, out long v) || v < int.MinValue || v > int.MaxValue) { error = "INT32 取值范围 -2147483648 ~ 2147483647"; return false; }
                    data = new byte[4];
                    BinaryPrimitives.WriteInt32LittleEndian(data, (int)v);
                    return true;
                }
                case SdoDataTypeKind.Real:
                {
                    if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) { error = "REAL 需要有效浮点数，例如 1.5"; return false; }
                    data = new byte[4];
                    BinaryPrimitives.WriteSingleLittleEndian(data, v);
                    return true;
                }
                case SdoDataTypeKind.Boolean:
                {
                    string lower = text.ToLowerInvariant();
                    bool b = lower switch
                    {
                        "true" or "1" or "on" or "yes" => true,
                        "false" or "0" or "off" or "no" => false,
                        _ => throw new FormatException()
                    };
                    data = [ b ? (byte)1 : (byte)0 ];
                    return true;
                }
                case SdoDataTypeKind.VisibleString:
                {
                    data = Encoding.UTF8.GetBytes(input ?? "");
                    if (data.Length > 1486) { error = "字符串过长（最大 1486 字节）"; data = Array.Empty<byte>(); return false; }
                    return true;
                }
                case SdoDataTypeKind.OctetString:
                {
                    if (!HexFormat.TryParseHexBytes(input, out data, out error)) { return false; }
                    if (data.Length > 1486) { error = "字节串过长（最大 1486 字节）"; data = Array.Empty<byte>(); return false; }
                    return data.Length > 0 || SetError("OCTET_STRING 至少需要 1 个字节，例如 01 02 AB", out error);
                }
                default:
                    error = "不支持的数据类型";
                    return false;
            }
        }
        catch (FormatException)
        {
            error = type.Kind == SdoDataTypeKind.Boolean ? "BOOLEAN 仅接受 true/false/1/0/on/off" : $"{type.Name} 输入格式无效";
            return false;
        }
    }

    public static string Decode(SdoDataType type, byte[] data, int length)
    {
        int len = Math.Min(length, data.Length);
        if (len <= 0)
        {
            return "（空）";
        }

        ReadOnlySpan<byte> span = data.AsSpan(0, len);
        return type.Kind switch
        {
            SdoDataTypeKind.UInt8 => $"{span[0]}（0x{span[0]:X2}）",
            SdoDataTypeKind.Int8 => $"{unchecked((sbyte)span[0])}",
            SdoDataTypeKind.UInt16 when len >= 2 => $"{BinaryPrimitives.ReadUInt16LittleEndian(span)}（0x{BinaryPrimitives.ReadUInt16LittleEndian(span):X4}）",
            SdoDataTypeKind.Int16 when len >= 2 => $"{BinaryPrimitives.ReadInt16LittleEndian(span)}",
            SdoDataTypeKind.UInt32 when len >= 4 => $"{BinaryPrimitives.ReadUInt32LittleEndian(span)}（0x{BinaryPrimitives.ReadUInt32LittleEndian(span):X8}）",
            SdoDataTypeKind.Int32 when len >= 4 => $"{BinaryPrimitives.ReadInt32LittleEndian(span)}",
            SdoDataTypeKind.Real when len >= 4 => $"{BinaryPrimitives.ReadSingleLittleEndian(span).ToString("G9", CultureInfo.InvariantCulture)}",
            SdoDataTypeKind.Boolean => span[0] != 0 ? "true（1）" : "false（0）",
            SdoDataTypeKind.VisibleString => '"' + Encoding.UTF8.GetString(span).TrimEnd('\0') + '"',
            SdoDataTypeKind.OctetString => HexFormat.ToSpacedHex(span.ToArray()),
            _ => $"原始字节：{HexFormat.ToSpacedHex(span.ToArray())}（长度不足）"
        };
    }

    public static string DescribeAbort(uint abortCode)
    {
        return abortCode switch
        {
            0 => "无（0x00000000）",
            0x05030000 => "0x05030000 切换位未设置或重复切换位",
            0x05040000 => "0x05040000 SDO 协议超时",
            0x05040001 => "0x05040001 客户端/服务器命令字无效",
            0x05040005 => "0x05040005 内存不足",
            0x06010000 => "0x06010000 不支持访问此对象",
            0x06010001 => "0x06010001 尝试读只写对象",
            0x06010002 => "0x06010002 尝试写只读对象",
            0x06020000 => "0x06020000 对象字典中不存在该对象",
            0x06040041 => "0x06040041 对象不能映射到 PDO",
            0x06040042 => "0x06040042 PDO 映射长度不匹配",
            0x06040043 => "0x06040043 参数不兼容",
            0x06040047 => "0x06040047 内部不兼容",
            0x06060000 => "0x06060000 硬件错误导致访问失败",
            0x06070010 => "0x06070010 数据类型或长度不匹配",
            0x06070012 => "0x06070012 数据类型不匹配（长度过长）",
            0x06070013 => "0x06070013 数据类型不匹配（长度过短）",
            0x06090011 => "0x06090011 子索引不存在",
            0x06090030 => "0x06090030 参数值超出范围",
            0x06090031 => "0x06090031 参数值过大",
            0x06090032 => "0x06090032 参数值过小",
            0x08000000 => "0x08000000 一般错误",
            0x08000020 => "0x08000020 数据无法传输或保存",
            0x08000022 => "0x08000022 当前设备状态不允许访问",
            0x08000024 => "0x08000024 数据不可用",
            _ => $"0x{abortCode:X8} 从站返回 Abort Code"
        };
    }

    private static bool SetError(string message, out string error)
    {
        error = message;
        return false;
    }

    private static bool TryParseUInt(string text, out ulong value)
    {
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return ulong.TryParse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        return ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseInt(string text, out long value)
    {
        bool negative = text.StartsWith('-');
        string body = negative ? text[1..] : text;
        if (body.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (ulong.TryParse(body[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong hex))
            {
                value = negative ? -(long)hex : (long)hex;
                return true;
            }

            value = 0;
            return false;
        }

        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}