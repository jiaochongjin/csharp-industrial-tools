using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace NetScan.Infrastructure.Update;

/// <summary>
/// 判断当前上网连接是否按流量计费：读取 Windows 系统按媒体类型配置的默认计费策略
/// （HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\DefaultMediaCost），
/// 值为 1 表示不计量，2（固定）/ 4（可变）表示按流量计费。
/// 只对当前已连线且有网关的网卡判定；读取失败时按“不计费”处理，不让自动下载被系统差异卡住。
/// </summary>
public static class MeteredNetworkHelper
{
    private const string MediaCostKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\DefaultMediaCost";

    public static bool IsMeteredConnection()
    {
        try
        {
            NetworkInterface[] active = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) &&
                            n.GetIPProperties().GatewayAddresses.Count > 0)
                .ToArray();
            if (active.Length == 0)
            {
                return false;
            }

            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(MediaCostKeyPath);
            if (key is null)
            {
                return false;
            }

            foreach (NetworkInterface adapter in active)
            {
                string? mediaName = adapter.NetworkInterfaceType switch
                {
                    NetworkInterfaceType.Wireless80211 => "WiFi",
                    NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT => "Ethernet",
                    _ => null
                };
                if (mediaName is null)
                {
                    continue;
                }

                if (key.GetValue(mediaName) is int cost && cost >= 2)
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }
}