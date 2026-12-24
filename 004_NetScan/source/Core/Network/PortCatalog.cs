using NetScan.Core.Models;

namespace NetScan.Core.Network;

/// <summary>常用端口服务名与内置扫描预设（面向工业现场与通用网络服务）。</summary>
public static class PortCatalog
{
    private static readonly Dictionary<int, string> Services = new()
    {
        [21] = "FTP",
        [22] = "SSH",
        [23] = "Telnet",
        [25] = "SMTP",
        [53] = "DNS",
        [67] = "DHCP Server",
        [68] = "DHCP Client",
        [69] = "TFTP",
        [80] = "HTTP",
        [102] = "ISO-TSAP（S7）",
        [110] = "POP3",
        [111] = "RPCbind",
        [123] = "NTP",
        [135] = "MSRPC",
        [137] = "NetBIOS-NS",
        [138] = "NetBIOS-DGM",
        [139] = "NetBIOS",
        [143] = "IMAP",
        [161] = "SNMP",
        [162] = "SNMP Trap",
        [319] = "PTP Event",
        [320] = "PTP General",
        [389] = "LDAP",
        [443] = "HTTPS",
        [445] = "SMB",
        [465] = "SMTPS",
        [500] = "ISAKMP / IKE",
        [502] = "Modbus TCP / UDP",
        [514] = "Syslog",
        [587] = "SMTP Submission",
        [631] = "IPP",
        [993] = "IMAPS",
        [995] = "POP3S",
        [1433] = "Microsoft SQL Server",
        [1521] = "Oracle",
        [1883] = "MQTT",
        [1900] = "SSDP / UPnP",
        [2049] = "NFS",
        [2222] = "EtherNet/IP Implicit",
        [3306] = "MySQL",
        [3389] = "RDP",
        [3702] = "WS-Discovery",
        [4500] = "IPsec NAT-T",
        [4840] = "OPC UA",
        [5432] = "PostgreSQL",
        [5683] = "CoAP",
        [5900] = "VNC",
        [6379] = "Redis",
        [8080] = "HTTP-Alt",
        [8443] = "HTTPS-Alt",
        [8883] = "MQTT/TLS",
        [9100] = "RAW Print",
        [27017] = "MongoDB",
        [34962] = "PROFINET RT",
        [34963] = "PROFINET RT",
        [34964] = "PROFINET DCP",
        [44818] = "EtherNet/IP",
        [47808] = "BACnet/IP",
        [5353] = "mDNS"
    };

    private static readonly int[] CommonTcpPorts =
    {
        21, 22, 23, 25, 53, 80, 102, 110, 111, 135, 139, 143, 161, 389, 443, 445, 465,
        502, 587, 631, 993, 995, 1433, 1521, 1883, 2049, 3306, 3389, 44818, 4840, 5432,
        5900, 6379, 8080, 8443, 8883, 9100, 27017
    };

    private static readonly int[] CommonUdpPorts =
    {
        53, 67, 68, 69, 123, 137, 138, 161, 162, 319, 320, 500, 502, 514, 1900, 2049,
        2222, 3702, 4500, 47808, 4840, 5353, 5683, 34962, 34963, 34964, 44818
    };

    /// <summary>按扫描协议返回内置预设（常用端口随 TCP / UDP 变化）。</summary>
    public static IReadOnlyList<PortScanPreset> GetPresets(PortScanProtocol protocol)
    {
        int[] commonPorts = protocol == PortScanProtocol.Udp ? CommonUdpPorts : CommonTcpPorts;
        string protocolName = protocol == PortScanProtocol.Udp ? "UDP" : "TCP";

        return new[]
        {
            new PortScanPreset
            {
                Name = "常用端口（工业 + 服务）",
                Ports = commonPorts,
                DisplayText = $"内置常用端口（{commonPorts.Length} 个）",
                ToolTipText = string.Join(", ", commonPorts)
            },
            new PortScanPreset
            {
                Name = "1-1024（常用系统端口）",
                RangeText = "1-1024",
                DisplayText = "1-1024",
                ToolTipText = $"扫描 1~1024 共 1024 个 {protocolName} 端口"
            },
            new PortScanPreset
            {
                Name = "1-65535（全端口，较慢）",
                RangeText = "1-65535",
                DisplayText = "1-65535",
                ToolTipText = $"扫描全部 65535 个 {protocolName} 端口，耗时较长，可适当提高并发数"
            },
            new PortScanPreset
            {
                Name = "自定义端口",
                IsCustom = true,
                DisplayText = "80,443,8000-8100",
                ToolTipText = "支持单端口和区间，用逗号或空格分隔，例如 80,443,8000-8100"
            }
        };
    }

    public static string GetServiceName(int port) =>
        Services.TryGetValue(port, out string? name) ? name : "未知服务";
}