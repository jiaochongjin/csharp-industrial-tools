using System.Globalization;

namespace NetPortDebug.Infrastructure.Protocols.Siemens;

/// <summary>
/// S7 地址解析：把区域 + 地址字符串（如 DB1.DBD0、DB1.DBX0.0、MW10、M0.0、I0.0、Q1.1、T37、C0）
/// 解析为 <see cref="S7Address"/>。非法格式在发送前抛出带中文原因的 <see cref="FormatException"/>。
/// </summary>
public static class S7AddressParser
{
    /// <summary>解析地址；解析失败抛出 <see cref="FormatException"/>，消息为中文原因。</summary>
    public static S7Address Parse(S7Region region, string? text, S7DataType type)
    {
        string raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            throw new FormatException("地址不能为空。");
        }

        string s = raw.ToUpperInvariant().Replace(" ", string.Empty);

        if (region == S7Region.DataBlock)
        {
            if (!s.StartsWith("DB", StringComparison.Ordinal))
            {
                throw new FormatException("DB 区地址需以 DB 开头，例如 DB1.DBD0。");
            }

            int dot = s.IndexOf('.', StringComparison.Ordinal);
            if (dot < 0)
            {
                throw new FormatException("DB 区地址格式应为 DB1.DBD0（DB 号.类型+字节偏移），例如 DB1.DBW2。");
            }

            string dbPart = s[2..dot];
            if (!int.TryParse(dbPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int db) || db < 1)
            {
                throw new FormatException($"DB 编号“{dbPart}”无效，应为正整数（如 DB1）。");
            }

            string tail = s[(dot + 1)..];
            return ParseTail(region, db, tail, raw, type);
        }

        char prefix = region switch
        {
            S7Region.Memory => 'M',
            S7Region.Input => 'I',
            S7Region.Output => 'Q',
            S7Region.VMemory => 'V',
            S7Region.Timer => 'T',
            S7Region.Counter => 'C',
            _ => '?'
        };

        if (s[0] != prefix)
        {
            throw new FormatException($"当前区域为 {RegionDisplayName(region)}，地址前缀应为 “{prefix}”。");
        }

        return ParseTail(region, 0, s[1..], raw, type);
    }

    private static S7Address ParseTail(S7Region region, int db, string tail, string raw, S7DataType type)
    {
        if (tail.Length == 0)
        {
            throw new FormatException("地址缺少偏移量。");
        }

        int i = 0;
        while (i < tail.Length && char.IsLetter(tail[i]))
        {
            i++;
        }

        string suffix = tail[..i];
        string num = tail[i..];

        int dot = num.IndexOf('.', StringComparison.Ordinal);
        string bytePart = dot >= 0 ? num[..dot] : num;
        string bitPart = dot >= 0 ? num[(dot + 1)..] : string.Empty;

        if (!int.TryParse(bytePart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int byteOffset) || byteOffset < 0)
        {
            throw new FormatException($"字节偏移“{bytePart}”无效，应为非负整数。");
        }

        int bitOffset = 0;
        bool isBit = bitPart.Length > 0;
        if (isBit)
        {
            if (!int.TryParse(bitPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out bitOffset) || bitOffset is < 0 or > 7)
            {
                throw new FormatException($"位偏移“{bitPart}”无效，应为 0–7。");
            }
        }

        if (type == S7DataType.Bool && !isBit)
        {
            throw new FormatException("Bool 类型地址需带位偏移，例如 M0.0、I0.0、DB1.DBX0.0。");
        }

        if (type != S7DataType.Bool && isBit)
        {
            throw new FormatException($"类型 {type} 不是位类型，地址不应包含位偏移（.bit）。");
        }

        // 类型后缀与所选类型仅做一致性提示，不阻断（不同写法可互通）。
        if (suffix.Length > 0)
        {
            ExpectSuffix(type, suffix);
        }

        return new S7Address
        {
            Region = region,
            DbNumber = db,
            ByteOffset = byteOffset,
            BitOffset = bitOffset,
            IsBit = isBit,
            RawText = raw
        };
    }

    private static void ExpectSuffix(S7DataType type, string suffix)
    {
        char last = suffix[^1];
        bool ok = type switch
        {
            S7DataType.Bool => last == 'X',
            S7DataType.Byte => last == 'B',
            S7DataType.Word => last == 'W',
            S7DataType.DWord => last == 'D',
            S7DataType.Int => last == 'W',
            S7DataType.DInt => last == 'D',
            S7DataType.Real => last == 'D',
            S7DataType.String => last == 'S',
            _ => true
        };

        if (!ok)
        {
            throw new FormatException($"地址后缀 “{suffix}” 与所选类型 {type} 不匹配，请核对类型或地址。");
        }
    }

    /// <summary>区域显示名（用于界面与错误提示）。</summary>
    public static string RegionDisplayName(S7Region region) => region switch
    {
        S7Region.DataBlock => "DB 数据块",
        S7Region.Memory => "M 位存储",
        S7Region.Input => "I 输入",
        S7Region.Output => "Q 输出",
        S7Region.Timer => "T 定时器",
        S7Region.Counter => "C 计数器",
        S7Region.VMemory => "V 变量存储",
        _ => region.ToString()
    };
}
