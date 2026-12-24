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

    public IPAddress IPv4Address { get; init; } = IPAddress.None;

    public IPAddress SubnetMask { get; init; } = IPAddress.Any;

    public int PrefixLength { get; init; }

    public IPAddress? Gateway { get; init; }

    public string MacAddress { get; init; } = "—";

    public uint NetworkAddressValue { get; init; }

    public uint BroadcastAddressValue { get; init; }

    public long UsableHostCount { get; init; }

    public string DisplayText => $"{(IsVirtual ? "[虚拟] " : string.Empty)}{Name} · {IPv4Address}/{PrefixLength}";

    public string IPv4Text => IPv4Address.ToString();

    public string MaskText => $"{SubnetMask}（/{PrefixLength}）";

    public string GatewayText => Gateway?.ToString() ?? "无";

    public string MacText => MacAddress;

    public string RangeText { get; init; } = "—";

    public string HostCountText => $"{UsableHostCount:N0} 个";

    public string SummaryText =>
        $"IP {IPv4Text} · 掩码 {SubnetMask}（/{PrefixLength}） · 网关 {GatewayText} · MAC {MacText}";
}