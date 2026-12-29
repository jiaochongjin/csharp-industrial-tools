namespace Fins.Core.Fins;

/// <summary>FINS 传输方式。</summary>
public enum FinsTransport
{
    /// <summary>FINS/TCP，默认端口 9600，带节点地址握手，推荐。</summary>
    Tcp = 0,

    /// <summary>FINS/UDP，默认端口 9600，无握手，开销更小但无重传。</summary>
    Udp = 1
}

/// <summary>FINS 连接参数。</summary>
public sealed class FinsOptions
{
    /// <summary>PLC 的 IP 地址。</summary>
    public string Host { get; set; } = "192.168.1.200";

    /// <summary>FINS 端口，欧姆龙默认为 9600。</summary>
    public int Port { get; set; } = 9600;

    /// <summary>传输方式。</summary>
    public FinsTransport Transport { get; set; } = FinsTransport.Tcp;

    /// <summary>目标节点号（DA1），一般取 IP 末位。</summary>
    public byte DestinationNode { get; set; } = 1;

    /// <summary>源节点号（SA1），0 表示由 PLC 自动分配（FINS/TCP 握手返回的节点）。</summary>
    public byte SourceNode { get; set; }

    /// <summary>目标网络号（DNA），同一网络填 0。</summary>
    public byte DestinationNetwork { get; set; }

    /// <summary>源网络号（SNA），同一网络填 0。</summary>
    public byte SourceNetwork { get; set; }

    /// <summary>目标单元号（DA2），CPU 单元为 0。</summary>
    public byte DestinationUnit { get; set; }

    /// <summary>源单元号（SA2），上位机为 0。</summary>
    public byte SourceUnit { get; set; }

    /// <summary>单帧超时时间（毫秒）。</summary>
    public int TimeoutMs { get; set; } = 2000;

    public string EndpointText => $"{Host}:{Port} ({Transport.ToString().ToUpperInvariant()})";

    public FinsOptions Clone() => (FinsOptions)MemberwiseClone();
}
