namespace NetScan.Core.Models;

/// <summary>一次活跃 IP 扫描发现的设备。</summary>
public sealed class ActiveDevice
{
    public uint AddressValue { get; init; }

    public string IPAddress { get; init; } = string.Empty;

    public string MacAddress { get; init; } = "—";

    public string HostName { get; init; } = "—";

    public long? LatencyMs { get; init; }

    public string DetectionMethod { get; init; } = string.Empty;

    public bool IsLocal { get; init; }

    /// <summary>本机设备备注：仅所选网卡显示“本机”，同机其他网卡显示“本机（网卡名）”。</summary>
    public string LocalNote { get; init; } = string.Empty;

    public string MacText => string.IsNullOrWhiteSpace(MacAddress) ? "—" : MacAddress;

    public string HostNameText => string.IsNullOrWhiteSpace(HostName) ? "—" : HostName;

    public string LatencyText => LatencyMs is null
        ? "—"
        : LatencyMs < 1 ? "<1 ms" : $"{LatencyMs} ms";

    public string NoteText => !string.IsNullOrWhiteSpace(LocalNote)
        ? LocalNote
        : IsLocal ? "本机" : string.Empty;

    public string DisplayText => $"{IPAddress}（{HostNameText}）";
}