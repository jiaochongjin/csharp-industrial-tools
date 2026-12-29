using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Services;

namespace NetScan.Infrastructure.Network;

/// <summary>基于 .NET NetworkInterface API 枚举本机已启用的 IPv4 网卡。</summary>
public sealed class NetworkAdapterService : INetworkAdapterService
{
    private static readonly string[] VirtualKeywords =
    {
        "vmware", "virtual", "hyper-v", "vethernet", "virtualbox", "tap-windows",
        "wireguard", "zerotier", "tailscale", "loopback", "bluetooth", "wintun", "npcap"
    };

    public IReadOnlyList<NetworkAdapterInfo> GetAdapters()
    {
        var result = new List<NetworkAdapterInfo>();

        foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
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

            IPAddress? gateway = properties.GatewayAddresses
                .Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);

            string mac = FormatPhysicalAddress(nic.GetPhysicalAddress());
            bool isVirtual = nic.NetworkInterfaceType is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp
                || VirtualKeywords.Any(k => nic.Description.Contains(k, StringComparison.OrdinalIgnoreCase)
                                         || nic.Name.Contains(k, StringComparison.OrdinalIgnoreCase));

            foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                // 169.254.0.0/16 是 DHCP 未获取到地址时 Windows 自动分配的 APIPA 地址：
                // 保留该适配器，便于在“自动获取但没拿到 DHCP”时扫描本链路，并在界面标明地址来源。
                byte[] addressBytes = unicast.Address.GetAddressBytes();
                bool isApipa = addressBytes[0] == 169 && addressBytes[1] == 254;

                bool isDhcpEnabled = false;
                try
                {
                    isDhcpEnabled = properties.GetIPv4Properties()?.IsDhcpEnabled ?? false;
                }
                catch
                {
                    // 个别网卡不提供 IPv4 属性，按未知/静态处理
                }

                IPAddress? mask = unicast.IPv4Mask;
                if (mask is null)
                {
                    continue;
                }

                if (!SubnetCalculator.TryCalculate(unicast.Address, mask, out SubnetRange range, out _))
                {
                    continue;
                }

                if (!SubnetCalculator.TryGetPrefixLength(mask, out int prefixLength))
                {
                    continue;
                }

                result.Add(new NetworkAdapterInfo
                {
                    Id = $"{nic.Id}|{unicast.Address}",
                    Name = nic.Name,
                    Description = nic.Description,
                    InterfaceType = nic.NetworkInterfaceType,
                    IsVirtual = isVirtual,
                    IsApipa = isApipa,
                    IsDhcpEnabled = isDhcpEnabled,
                    IPv4Address = unicast.Address,
                    SubnetMask = mask,
                    PrefixLength = prefixLength,
                    Gateway = gateway,
                    MacAddress = mac,
                    NetworkAddressValue = SubnetCalculator.ToUInt32(unicast.Address) & SubnetCalculator.ToUInt32(mask),
                    BroadcastAddressValue = (SubnetCalculator.ToUInt32(unicast.Address) & SubnetCalculator.ToUInt32(mask))
                                           | ~SubnetCalculator.ToUInt32(mask),
                    UsableHostCount = range.Count,
                    RangeText = $"{SubnetCalculator.FromUInt32(range.Start)} ~ {SubnetCalculator.FromUInt32(range.End)}"
                });
            }
        }

        return result
            .OrderByDescending(a => a.Gateway is not null)
            .ThenBy(a => a.IsVirtual)
            .ThenBy(a => a.IsApipa)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(a => a.IPv4Address.ToString(), StringComparer.Ordinal)
            .ToList();
    }

    private static string FormatPhysicalAddress(PhysicalAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return bytes.Length == 0 ? "—" : string.Join("-", bytes.Select(b => b.ToString("X2")));
    }
}