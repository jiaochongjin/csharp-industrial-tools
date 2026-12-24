using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 使用 Windows 自带 iphlpapi!SendARP 解析局域网 IPv4 对应的 MAC 地址。
/// 仅进行 ARP 询问，不构造原始数据包，也不需要管理员权限或 Npcap 驱动。
/// </summary>
internal static class ArpHelper
{
    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destIp, uint srcIp, byte[] pMacAddr, ref uint phyAddrLen);

    public static Task<string?> ResolveMacAsync(IPAddress ip, CancellationToken cancellationToken) =>
        Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ResolveMac(ip);
        }, cancellationToken);

    internal static string? ResolveMac(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork)
        {
            return null;
        }

        try
        {
            // SendARP 的 destIp 参数为网络字节序的 DWORD；按小端内存布局转换，不能直接用主机序大端整数
            uint destination = BitConverter.ToUInt32(ip.GetAddressBytes(), 0);
            var macBytes = new byte[6];
            uint length = (uint)macBytes.Length;
            int result = SendARP(destination, 0, macBytes, ref length);
            if (result != 0 || length < 6)
            {
                return null;
            }

            // 过滤无效响应：全 0、全 FF（广播）以及组播 MAC（首字节最低位为 1）
            if (macBytes.Take(6).All(b => b == 0) || macBytes.Take(6).All(b => b == 0xFF))
            {
                return null;
            }

            if ((macBytes[0] & 0x01) != 0)
            {
                return null;
            }

            return string.Join("-", macBytes.Take(6).Select(b => b.ToString("X2")));
        }
        catch
        {
            return null;
        }
    }
}