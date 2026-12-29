using NetScan.Core.Network;

namespace NetScan.Core.Models;

/// <summary>本次活跃 IP 扫描实际使用的目标地址范围。</summary>
public sealed class ScanTargetInfo
{
    /// <summary>目标来源说明，如“本机网卡网段”或“自定义目标范围”。</summary>
    public string DisplayName { get; init; } = string.Empty;

    public string InputText { get; init; } = string.Empty;

    public uint StartValue { get; init; }

    public uint EndValue { get; init; }

    /// <summary>CIDR 目标时的前缀长度；自定义起止范围或单个 IP 时为 -1。</summary>
    public int PrefixLength { get; init; } = -1;

    public bool IsCustom { get; init; }

    public long HostCount => (long)EndValue - StartValue + 1;

    public string RangeText => $"{SubnetCalculator.FromUInt32(StartValue)} ~ {SubnetCalculator.FromUInt32(EndValue)}";

    public string HostCountText => $"{HostCount:N0} 个";

    public string SummaryText => $"{RangeText}（{HostCount:N0} 个地址）";

    public static ScanTargetInfo FromAdapter(NetworkAdapterInfo adapter)
    {
        uint start = adapter.PrefixLength >= 31 ? adapter.NetworkAddressValue : adapter.NetworkAddressValue + 1;
        uint end = adapter.PrefixLength >= 31 ? adapter.BroadcastAddressValue : adapter.BroadcastAddressValue - 1;
        return new ScanTargetInfo
        {
            DisplayName = "本机网卡网段",
            InputText = $"{adapter.IPv4Address}/{adapter.PrefixLength}",
            StartValue = start,
            EndValue = end,
            PrefixLength = adapter.PrefixLength,
            IsCustom = false
        };
    }
}

public enum HostScanMode
{
    AdapterSubnet,
    CustomRange
}

/// <summary>扫描范围下拉选项。</summary>
public sealed record ScanModeOption(string DisplayName, HostScanMode Mode, string Hint);
