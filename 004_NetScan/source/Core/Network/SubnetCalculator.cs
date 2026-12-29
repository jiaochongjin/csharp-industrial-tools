using System.Net;
using System.Net.Sockets;

namespace NetScan.Core.Network;

/// <summary>IPv4 子网内可用主机范围。</summary>
public readonly record struct SubnetRange(uint Start, uint End, long Count);

/// <summary>IPv4 子网换算：掩码转前缀长度、网络地址/广播地址、可用主机范围。</summary>
public static class SubnetCalculator
{
    public static bool TryCalculate(IPAddress address, IPAddress mask, out SubnetRange range, out string error)
    {
        range = default;
        error = string.Empty;

        if (address.AddressFamily != AddressFamily.InterNetwork || mask.AddressFamily != AddressFamily.InterNetwork)
        {
            error = "仅支持 IPv4 地址";
            return false;
        }

        if (!TryGetPrefixLength(mask, out int prefixLength))
        {
            error = "子网掩码不是连续的 IPv4 掩码";
            return false;
        }

        uint ip = ToUInt32(address);
        uint maskValue = ToUInt32(mask);
        uint network = ip & maskValue;
        uint broadcast = network | ~maskValue;

        uint start;
        uint end;
        if (prefixLength >= 31)
        {
            // /31 点对点链路两个地址均可用，/32 仅本机一个地址
            start = network;
            end = broadcast;
        }
        else
        {
            start = network + 1;
            end = broadcast - 1;
        }

        if (end < start)
        {
            error = "子网内没有可扫描的主机地址";
            return false;
        }

        range = new SubnetRange(start, end, (long)end - start + 1);
        return true;
    }

    public static bool TryGetPrefixLength(IPAddress mask, out int prefixLength)
    {
        prefixLength = 0;
        uint value = ToUInt32(mask);
        if (value == 0)
        {
            return false;
        }

        // 掩码必须高位连续：取反加一后应为 2 的幂
        uint inverted = ~value;
        if ((inverted & (inverted + 1)) != 0)
        {
            return false;
        }

        uint bit = 0x80000000;
        while (bit != 0 && (value & bit) != 0)
        {
            prefixLength++;
            bit >>= 1;
        }

        return true;
    }

    public static IPAddress GetMaskFromPrefix(int prefixLength)
    {
        prefixLength = Math.Clamp(prefixLength, 0, 32);
        uint mask = prefixLength == 0 ? 0u : uint.MaxValue << (32 - prefixLength);
        return FromUInt32(mask);
    }

    public static uint ToUInt32(IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24)
             | ((uint)bytes[1] << 16)
             | ((uint)bytes[2] << 8)
             | bytes[3];
    }

    public static IPAddress FromUInt32(uint value) =>
        new(new[]
        {
            (byte)(value >> 24),
            (byte)(value >> 16),
            (byte)(value >> 8),
            (byte)value
        });
}