using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace NetScan.Infrastructure.Network;

internal sealed record LocalInterfaceInfo(string Name, string MacAddress);

/// <summary>
/// 枚举本机所有已启用网卡的 IPv4 地址与对应网卡名 / MAC，
/// 用于识别“本机其他网卡”（例如同时接入同一网段的 Wi-Fi 与背面网口）。
/// </summary>
internal static class LocalInterfaceProvider
{
    public static IReadOnlyDictionary<string, LocalInterfaceInfo> GetLocalIPv4Interfaces()
    {
        var result = new Dictionary<string, LocalInterfaceInfo>(StringComparer.Ordinal);
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up
                    || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties properties;
                try
                {
                    properties = nic.GetIPProperties();
                }
                catch
                {
                    continue;
                }

                string mac = FormatPhysicalAddress(nic.GetPhysicalAddress());
                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    result[unicast.Address.ToString()] = new LocalInterfaceInfo(nic.Name, mac);
                }
            }
        }
        catch
        {
            // 枚举本机网卡失败时不影响扫描，仅退化为只标记所选网卡 IP
        }

        return result;
    }

    private static string FormatPhysicalAddress(PhysicalAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return bytes.Length == 0 ? "—" : string.Join("-", bytes.Select(b => b.ToString("X2")));
    }
}