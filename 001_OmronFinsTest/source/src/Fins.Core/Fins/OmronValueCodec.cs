using System.Buffers.Binary;

namespace Fins.Core.Fins;

/// <summary>
/// 欧姆龙字/字节序转换工具。
/// FINS 传输时每个字为高字节在前；而 PLC 内部的 32/64 位数据为小端（低字在低地址），
/// 因此 64 位数据必须“按字拆开、字内小端”地重组。
/// </summary>
public static class OmronValueCodec
{
    /// <summary>double → 4 个字（word0 最低）。</summary>
    public static ushort[] EncodeLReal(double value)
    {
        var bytes = BitConverter.GetBytes(value); // 小端
        var words = new ushort[4];
        for (int i = 0; i < 4; i++)
        {
            words[i] = (ushort)(bytes[i * 2] | (bytes[i * 2 + 1] << 8));
        }

        return words;
    }

    /// <summary>4 个字 → double。</summary>
    public static double DecodeLReal(ReadOnlySpan<ushort> words, int wordOffset = 0)
    {
        if (words.Length < wordOffset + 4)
        {
            throw new ArgumentException("LREAL 需要 4 个字。", nameof(words));
        }

        var bytes = new byte[8];
        for (int i = 0; i < 4; i++)
        {
            ushort word = words[wordOffset + i];
            bytes[i * 2] = (byte)(word & 0xFF);
            bytes[i * 2 + 1] = (byte)(word >> 8);
        }

        return BitConverter.ToDouble(bytes);
    }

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

    /// <summary>把字数组格式化为十六进制，便于诊断。</summary>
    public static string ToHex(ReadOnlySpan<ushort> words)
    {
        var builder = new System.Text.StringBuilder(words.Length * 6);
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

    /// <summary>把任意字节数组格式化为十六进制。</summary>
    public static string ToHex(ReadOnlySpan<byte> data)
    {
        var builder = new System.Text.StringBuilder(data.Length * 3);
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

    /// <summary>按字写前的字节解码辅助：从 FINS 返回的原始字节得到字数组。</summary>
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
