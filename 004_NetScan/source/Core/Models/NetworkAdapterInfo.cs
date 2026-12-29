using System.Net;
using System.Net.NetworkInformation;

namespace NetScan.Core.Models;

/// <summary>可选的 IPv4 网络适配器，包含地址、掩码、网关及计算后的可用主机范围。</summary>
public sealed class NetworkAdapterInfo
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public NetworkInterfaceType InterfaceType { get; init; }

    public bool IsVirtual { get; init; }

    /// <summary>是否为 169.254.0.0/16 自动专用地址（DHCP 未获取到地址时 Windows 自动分配）。</summary>
    public bool IsApipa { get; init; }

    /// <summary>该 IPv4 地址是否由 DHCP 自动获取。</summary>
    public bool IsDhcpEnabled { get; init; }

    public IPAddress IPv4Address { get; init; } = IPAddress.None;

    public IPAddress SubnetMask { get; init; } = IPAddress.Any;

    public int PrefixLength { get; init; }

    public IPAddress? Gateway { get; init; }

    public string MacAddress { get; init; } = "—";

    public uint NetworkAddressValue { get; init; }

    public uint BroadcastAddressValue { get; init; }

    public long UsableHostCount { get; init; }

    public string DisplayText
    {
        get
        {
            string prefix = IsApipa ? "[未获取 DHCP]" : IsVirtual ? "[虚拟]" : string.Empty;
            return $"{(prefix.Length > 0 ? prefix + " " : string.Empty)}{Name} · {IPv4Address}/{PrefixLength}";
        }
    }

    public string AddressModeText => IsApipa
        ? "169.254 自动地址（未获取 DHCP）"
        : IsDhcpEnabled ? "DHCP 自动获取" : "静态配置";

    public string IPv4Text => IPv4Address.ToString();

    public string MaskText => $"{SubnetMask}（/{PrefixLength}）";

    public string GatewayText => Gateway?.ToString() ?? "无";

    public string MacText => MacAddress;

    public string RangeText { get; init; } = "—";

    public string HostCountText => $"{UsableHostCount:N0} 个";

    public string SummaryText =>
        $"IP {IPv4Text} · 掩码 {SubnetMask}（/{PrefixLength}） · 地址来源 {AddressModeText} · 网关 {GatewayText} · MAC {MacText}";
}