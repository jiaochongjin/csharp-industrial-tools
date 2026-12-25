using System.Buffers.Binary;
using System.Text;
using EcatTest.Core.Models;

namespace EcatTest.Core.Parsing;

/// <summary>只读解析 EtherCAT 以太网帧头与数据报摘要（不修改报文）。</summary>
public static class EthercatFrameParser
{
    public static (bool IsEthercat, string EtherTypeText, IReadOnlyList<EcatDatagramInfo> Datagrams) Parse(byte[] bytes)
    {
        if (bytes.Length < 14)
        {
            return (false, "—", Array.Empty<EcatDatagramInfo>());
        }

        ushort etherType = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(12, 2));
        string typeText = etherType switch
        {
            0x88A4 => "0x88A4 EtherCAT",
            0x0800 => "0x0800 IPv4",
            0x0806 => "0x0806 ARP",
            0x86DD => "0x86DD IPv6",
            _ => $"0x{etherType:X4}"
        };

        if (etherType != 0x88A4 || bytes.Length < 16)
        {
            return (false, typeText, Array.Empty<EcatDatagramInfo>());
        }

        var list = new List<EcatDatagramInfo>();
        int offset = 14;
        ushort header = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset, 2));
        int frameType = (header >> 12) & 0x0F;
        offset += 2;

        if (frameType == 1)
        {
            int guard = 0;
            while (offset + 12 <= bytes.Length && guard++ < 64)
            {
                byte cmd = bytes[offset];
                byte index = bytes[offset + 1];
                uint address = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 2, 4));
                ushort lenWord = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 6, 2));
                ushort irq = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 8, 2));
                ushort wkc = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 10, 2));
                int dataLen = lenWord & 0x07FF;
                bool more = (lenWord & 0x8000) != 0;
                int dataOffset = offset + 10;
                if (dataOffset + dataLen > bytes.Length)
                {
                    list.Add(new EcatDatagramInfo
                    {
                        CommandCode = cmd,
                        CommandName = CommandName(cmd) + " (截断)",
                        Index = index,
                        Address = address,
                        Length = dataLen,
                        Interrupt = irq,
                        Wkc = wkc,
                        DataOffset = dataOffset,
                        DataLength = Math.Max(0, bytes.Length - dataOffset),
                        MoreFlag = more
                    });
                    break;
                }

                list.Add(new EcatDatagramInfo
                {
                    CommandCode = cmd,
                    CommandName = CommandName(cmd),
                    Index = index,
                    Address = address,
                    Length = dataLen,
                    Interrupt = irq,
                    Wkc = wkc,
                    DataOffset = dataOffset,
                    DataLength = dataLen,
                    MoreFlag = more
                });

                offset = dataOffset + dataLen;
                if (!more)
                {
                    break;
                }
            }
        }

        return (true, typeText, list);
    }

    public static string Mac(byte[] bytes, int offset)
    {
        if (bytes.Length < offset + 6)
        {
            return "—";
        }

        return string.Join(":", Enumerable.Range(0, 6).Select(i => bytes[offset + i].ToString("X2")));
    }

    public static string CommandName(byte code) => code switch
    {
        0x01 => "APRD",
        0x02 => "APWR",
        0x03 => "APRW",
        0x04 => "FPRD",
        0x05 => "FPWR",
        0x06 => "FPRW",
        0x07 => "BRD",
        0x08 => "BWR",
        0x09 => "BRW",
        0x0A => "LRD",
        0x0B => "LWR",
        0x0C => "LRW",
        0x0D => "ARMW",
        0x0E => "FRMW",
        _ => $"CMD_{code:X2}"
    };

    public static IReadOnlyList<string> KnownCommandNames { get; } =
    [
        "APRD", "APWR", "APRW", "FPRD", "FPWR", "FPRW", "BRD", "BWR", "BRW",
        "LRD", "LWR", "LRW", "ARMW", "FRMW"
    ];
}

public static class HexFormat
{
    public static string ToSpacedHex(byte[] data)
    {
        return data.Length == 0 ? "" : BitConverter.ToString(data).Replace("-", " ");
    }

    public static bool TryParseHexBytes(string? text, out byte[] bytes, out string error)
    {
        bytes = Array.Empty<byte>();
        error = "";
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string cleaned = text.Replace("0x", "", StringComparison.OrdinalIgnoreCase)
            .Replace(",", " ").Replace("-", " ").Replace("_", " ");
        string compact = string.Concat(cleaned.Where(c => !char.IsWhiteSpace(c)));
        if (compact.Length == 0)
        {
            return true;
        }

        if (compact.Length % 2 != 0)
        {
            error = "十六进制字节数必须为偶数";
            return false;
        }

        if (compact.Any(c => !Uri.IsHexDigit(c)))
        {
            error = "包含非十六进制字符（仅允许 0-9、A-F、空格、逗号）";
            return false;
        }

        var result = new byte[compact.Length / 2];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = Convert.ToByte(compact.Substring(i * 2, 2), 16);
        }

        bytes = result;
        return true;
    }

    public static string Dump(byte[] data, int bytesPerLine = 16)
    {
        if (data.Length == 0)
        {
            return "（无数据）";
        }

        var sb = new StringBuilder();
        for (int offset = 0; offset < data.Length; offset += bytesPerLine)
        {
            int count = Math.Min(bytesPerLine, data.Length - offset);
            sb.Append(offset.ToString("X4")).Append("  ");
            for (int i = 0; i < bytesPerLine; i++)
            {
                if (i < count)
                {
                    sb.Append(data[offset + i].ToString("X2")).Append(' ');
                }
                else
                {
                    sb.Append("   ");
                }

                if (i == bytesPerLine / 2 - 1)
                {
                    sb.Append(' ');
                }
            }

            sb.Append(" |");
            for (int i = 0; i < count; i++)
            {
                byte b = data[offset + i];
                sb.Append(b is >= 0x20 and < 0x7F ? (char)b : '.');
            }

            sb.AppendLine("|");
        }

        return sb.ToString().TrimEnd();
    }
}