namespace NetPortDebug.Infrastructure.Protocols.Fins;

/// <summary>FINS 传输方式（首期仅实现 FINS/TCP）。</summary>
public enum FinsTransport
{
    /// <summary>FINS/TCP，默认端口 9600，带节点地址握手，推荐。</summary>
    Tcp = 0,

    /// <summary>FINS/UDP（首期未实现）。</summary>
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

    /// <summary>单帧超时时间（毫秒）。</summary>
    public int TimeoutMs { get; set; } = 2000;

    public string EndpointText => $"{Host}:{Port} (FINS/TCP)";

    public FinsOptions Clone() => (FinsOptions)MemberwiseClone();
}
