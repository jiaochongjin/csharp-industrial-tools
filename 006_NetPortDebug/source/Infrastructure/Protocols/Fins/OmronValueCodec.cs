using System.Buffers.Binary;
using System.Text;

namespace NetPortDebug.Infrastructure.Protocols.Fins;

/// <summary>
/// 欧姆龙字/字节序转换工具。
/// FINS 传输时每个字为高字节在前；而 PLC 内部的 32 位数据为小端（低字在低地址），
/// 因此多字数据必须“按字拆开、字内小端”地重组。
/// </summary>
public static class OmronValueCodec
{
    /// <summary>float → 2 个字。</summary>
    public static ushort[] EncodeReal(float value)
    {
        var bytes = BitConverter.GetBytes(value);
        return new[]
        {
            (ushort)(bytes[0] | (bytes[1] << 8)),
            (ushort)(bytes[2] | (bytes[3] << 8))
        };
    }

    /// <summary>2 个字 → float。</summary>
    public static float DecodeReal(ReadOnlySpan<ushort> words, int wordOffset = 0)
    {
        if (words.Length < wordOffset + 2)
        {
            throw new ArgumentException("REAL 需要 2 个字。", nameof(words));
        }

        var bytes = new byte[4];
        for (int i = 0; i < 2; i++)
        {
            ushort word = words[wordOffset + i];
            bytes[i * 2] = (byte)(word & 0xFF);
            bytes[i * 2 + 1] = (byte)(word >> 8);
        }

        return BitConverter.ToSingle(bytes);
    }

    /// <summary>int32 → 2 个字（低字在前）。</summary>
    public static ushort[] EncodeInt32(int value) => new[]
    {
        (ushort)(value & 0xFFFF),
        (ushort)((value >> 16) & 0xFFFF)
    };

    /// <summary>2 个字 → int32。</summary>
    public static int DecodeInt32(ReadOnlySpan<ushort> words, int wordOffset = 0)
    {
        if (words.Length < wordOffset + 2)
        {
            throw new ArgumentException("INT32 需要 2 个字。", nameof(words));
        }

        return words[wordOffset] | (words[wordOffset + 1] << 16);
    }

    /// <summary>把字数组格式化为十六进制（每字 4 位），便于诊断。</summary>
    public static string ToHex(ReadOnlySpan<ushort> words)
    {
        var builder = new StringBuilder(words.Length * 6);
        for (int i = 0; i < words.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(' ');
            }

            builder.Append(words[i].ToString("X4"));
        }

        return builder.ToString();
    }

    /// <summary>把任意字节数组格式化为十六进制（每字节 2 位）。</summary>
    public static string ToHex(ReadOnlySpan<byte> data)
    {
        var builder = new StringBuilder(data.Length * 3);
        for (int i = 0; i < data.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(' ');
            }

            builder.Append(data[i].ToString("X2"));
        }

        return builder.ToString();
    }

    /// <summary>字数组 → 字节序列（FINS 字内高字节在前）。</summary>
    public static byte[] WordsToBytes(ReadOnlySpan<ushort> words)
    {
        var bytes = new byte[words.Length * 2];
        for (int i = 0; i < words.Length; i++)
        {
            bytes[i * 2] = (byte)(words[i] >> 8);
            bytes[i * 2 + 1] = (byte)(words[i] & 0xFF);
        }

        return bytes;
    }

    /// <summary>字节序列 → 字数组（FINS 字内高字节在前）。</summary>
    public static ushort[] BytesToWords(ReadOnlySpan<byte> data)
    {
        if (data.Length % 2 != 0)
        {
            throw new ArgumentException("字节数必须为偶数才能转换为字。", nameof(data));
        }

        var words = new ushort[data.Length / 2];
        for (int i = 0; i < words.Length; i++)
        {
            words[i] = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i * 2, 2));
        }

        return words;
    }
}
