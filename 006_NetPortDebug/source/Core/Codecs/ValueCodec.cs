using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace NetPortDebug.Core.Codecs;

public enum PlcDataType
{
    Bool,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Float,
    Double,
    String,
    Hex
}

/// <summary>字节/数值编解码工具：十六进制与 ASCII 文本互转、按数据类型与字节序打包解包。</summary>
public static class ValueCodec
{
    public static string ToHex(ReadOnlySpan<byte> data, int maxBytes = 512)
    {
        if (data.Length == 0)
        {
            return string.Empty;
        }

        int count = Math.Min(data.Length, maxBytes);
        var sb = new StringBuilder(count * 3);
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }

            sb.Append(data[i].ToString("X2"));
        }

        if (data.Length > count)
        {
            sb.Append(" …");
        }

        return sb.ToString();
    }

    public static string ToAscii(ReadOnlySpan<byte> data, int maxBytes = 256)
    {
        int count = Math.Min(data.Length, maxBytes);
        var chars = new char[count];
        for (int i = 0; i < count; i++)
        {
            byte b = data[i];
            chars[i] = b >= 0x20 && b <= 0x7E ? (char)b : '.';
        }

        return new string(chars);
    }

    public static byte[] ParseHex(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<byte>();
        }

        string cleaned = text
            .Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(",", " ", StringComparison.Ordinal)
            .Replace("-", " ", StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Replace("\t", " ", StringComparison.Ordinal)
            .Replace(";", " ", StringComparison.Ordinal);
        string[] parts = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var bytes = new List<byte>(parts.Length);
        foreach (string raw in parts)
        {
            string part = raw.Trim();
            if (part.Length == 0)
            {
                continue;
            }

            if (part.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                part = part[2..];
            }

            if (part.Length % 2 != 0)
            {
                throw new FormatException($"十六进制数据“{part}”长度为奇数，请补前导 0 或核对输入。");
            }

            for (int i = 0; i < part.Length; i += 2)
            {
                if (!byte.TryParse(part.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte value))
                {
                    throw new FormatException($"无法解析十六进制数据“{part}”，请检查输入。");
                }

                bytes.Add(value);
            }
        }

        return bytes.ToArray();
    }

    public static byte[] EncodeText(string? text, Encoding? encoding = null)
        => (encoding ?? Encoding.UTF8).GetBytes(text ?? string.Empty);

    public static string DecodeText(ReadOnlySpan<byte> data, Encoding? encoding = null)
        => (encoding ?? Encoding.UTF8).GetString(data);

    public static byte[] PackNumber(double number, int size, bool littleEndian)
    {
        var bytes = new byte[size];
        switch (size)
        {
            case 1:
                bytes[0] = unchecked((byte)(long)number);
                break;
            case 2:
                if (littleEndian)
                {
                    BinaryPrimitives.WriteInt16LittleEndian(bytes, unchecked((short)(long)number));
                }
                else
                {
                    BinaryPrimitives.WriteInt16BigEndian(bytes, unchecked((short)(long)number));
                }
                break;
            case 4:
                if (littleEndian)
                {
                    BinaryPrimitives.WriteInt32LittleEndian(bytes, unchecked((int)(long)number));
                }
                else
                {
                    BinaryPrimitives.WriteInt32BigEndian(bytes, unchecked((int)(long)number));
                }
                break;
            case 8:
                if (littleEndian)
                {
                    BinaryPrimitives.WriteInt64LittleEndian(bytes, unchecked((long)number));
                }
                else
                {
                    BinaryPrimitives.WriteInt64BigEndian(bytes, unchecked((long)number));
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(size));
        }

        return bytes;
    }

    /// <summary>按数据类型把文本解析成字节序列（多字节数值按指定字节序），供通用写/寄存器写使用。</summary>
    public static byte[] ParseTyped(string? text, PlcDataType type, bool littleEndian)
    {
        string value = (text ?? string.Empty).Trim();
        try
        {
            switch (type)
            {
                case PlcDataType.Bool:
                    bool b = value is "1" or "true" or "TRUE" or "True" or "ON" or "on";
                    if (!b && value is not ("0" or "false" or "FALSE" or "False" or "OFF" or "off"))
                    {
                        throw new FormatException($"无法把“{value}”解析为布尔值（可用 1/0、true/false、ON/OFF）。");
                    }

                    return new[] { b ? (byte)1 : (byte)0 };
                case PlcDataType.Int16:
                    return PackSigned(short.Parse(value, CultureInfo.InvariantCulture), 2, littleEndian);
                case PlcDataType.UInt16:
                    return PackUnsigned(ushort.Parse(value, CultureInfo.InvariantCulture), 2, littleEndian);
                case PlcDataType.Int32:
                    return PackSigned(int.Parse(value, CultureInfo.InvariantCulture), 4, littleEndian);
                case PlcDataType.UInt32:
                    return PackUnsigned(uint.Parse(value, CultureInfo.InvariantCulture), 4, littleEndian);
                case PlcDataType.Int64:
                    return PackSigned(long.Parse(value, CultureInfo.InvariantCulture), 8, littleEndian);
                case PlcDataType.UInt64:
                    return PackUnsigned(ulong.Parse(value, CultureInfo.InvariantCulture), 8, littleEndian);
                case PlcDataType.Float:
                    return PackFloat(float.Parse(value, CultureInfo.InvariantCulture), littleEndian);
                case PlcDataType.Double:
                    return PackDouble(double.Parse(value, CultureInfo.InvariantCulture), littleEndian);
                case PlcDataType.String:
                    return EncodeText(text, Encoding.UTF8);
                default:
                    return ParseHex(text);
            }
        }
        catch (FormatException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new FormatException($"无法把“{value}”解析为 {type.ToDisplayName()}：{ex.Message}", ex);
        }
    }

    public static string FormatTyped(ReadOnlySpan<byte> data, PlcDataType type, bool littleEndian)
    {
        try
        {
            switch (type)
            {
                case PlcDataType.Bool:
                    return data.Length > 0 && data[0] != 0 ? "True" : "False";
                case PlcDataType.Int16 when data.Length >= 2:
                    return (littleEndian ? BinaryPrimitives.ReadInt16LittleEndian(data) : BinaryPrimitives.ReadInt16BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.UInt16 when data.Length >= 2:
                    return (littleEndian ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.Int32 when data.Length >= 4:
                    return (littleEndian ? BinaryPrimitives.ReadInt32LittleEndian(data) : BinaryPrimitives.ReadInt32BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.UInt32 when data.Length >= 4:
                    return (littleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(data) : BinaryPrimitives.ReadUInt32BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.Int64 when data.Length >= 8:
                    return (littleEndian ? BinaryPrimitives.ReadInt64LittleEndian(data) : BinaryPrimitives.ReadInt64BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.UInt64 when data.Length >= 8:
                    return (littleEndian ? BinaryPrimitives.ReadUInt64LittleEndian(data) : BinaryPrimitives.ReadUInt64BigEndian(data)).ToString(CultureInfo.InvariantCulture);
                case PlcDataType.Float when data.Length >= 4:
                    return (littleEndian ? BinaryPrimitives.ReadSingleLittleEndian(data) : BinaryPrimitives.ReadSingleBigEndian(data)).ToString("G7", CultureInfo.InvariantCulture);
                case PlcDataType.Double when data.Length >= 8:
                    return (littleEndian ? BinaryPrimitives.ReadDoubleLittleEndian(data) : BinaryPrimitives.ReadDoubleBigEndian(data)).ToString("G15", CultureInfo.InvariantCulture);
                case PlcDataType.String:
                    return DecodeText(data, Encoding.UTF8).TrimEnd('\0');
                case PlcDataType.Hex:
                    return ToHex(data);
                default:
                    return ToHex(data);
            }
        }
        catch
        {
            return ToHex(data);
        }
    }

    private static byte[] PackSigned(long value, int size, bool littleEndian)
    {
        var bytes = new byte[size];
        for (int i = 0; i < size; i++)
        {
            int shift = littleEndian ? i * 8 : (size - 1 - i) * 8;
            bytes[littleEndian ? i : size - 1 - i] = unchecked((byte)(value >> shift));
        }

        return bytes;
    }

    private static byte[] PackUnsigned(ulong value, int size, bool littleEndian)
    {
        var bytes = new byte[size];
        for (int i = 0; i < size; i++)
        {
            int shift = littleEndian ? i * 8 : (size - 1 - i) * 8;
            bytes[littleEndian ? i : size - 1 - i] = unchecked((byte)(value >> shift));
        }

        return bytes;
    }

    private static byte[] PackFloat(float value, bool littleEndian)
    {
        var bytes = new byte[4];
        if (littleEndian)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes, value);
        }
        else
        {
            BinaryPrimitives.WriteSingleBigEndian(bytes, value);
        }

        return bytes;
    }

    private static byte[] PackDouble(double value, bool littleEndian)
    {
        var bytes = new byte[8];
        if (littleEndian)
        {
            BinaryPrimitives.WriteDoubleLittleEndian(bytes, value);
        }
        else
        {
            BinaryPrimitives.WriteDoubleBigEndian(bytes, value);
        }

        return bytes;
    }

    public static string ToDisplayName(this PlcDataType type) => type switch
    {
        PlcDataType.Bool => "Bool",
        PlcDataType.Int16 => "Int16",
        PlcDataType.UInt16 => "UInt16",
        PlcDataType.Int32 => "Int32",
        PlcDataType.UInt32 => "UInt32",
        PlcDataType.Int64 => "Int64",
        PlcDataType.UInt64 => "UInt64",
        PlcDataType.Float => "Float",
        PlcDataType.Double => "Double",
        PlcDataType.String => "String",
        _ => "Hex"
    };
}
