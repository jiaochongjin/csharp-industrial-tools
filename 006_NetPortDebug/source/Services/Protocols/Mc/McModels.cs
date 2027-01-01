namespace NetPortDebug.Services.Protocols.Mc;

/// <summary>传输方式：TCP / UDP。</summary>
public enum McTransport
{
    Tcp,
    Udp
}

/// <summary>MC 协议帧类型：3E / 4E。</summary>
public enum McFrameType
{
    E3,
    E4
}

/// <summary>通信编码：Binary / ASCII。</summary>
public enum McEncoding
{
    Binary,
    Ascii
}

/// <summary>CPU 系列：Q/L 系列（标准设备指定）/ iQ-R 系列（扩展设备指定）。</summary>
public enum McCpuSeries
{
    Q_L,
    IQ_R
}

/// <summary>远程操作类型。</summary>
public enum McRemoteOperation
{
    Run,
    Stop,
    Pause,
    Reset,
    LatchClear
}

/// <summary>连接参数（与第三方库解耦，VM 只依赖本记录）。</summary>
public sealed record McConnectionOptions(
    string Host,
    int Port,
    McTransport Transport,
    McFrameType Frame,
    McEncoding Encoding,
    int TimeoutMs,
    McCpuSeries Series,
    string Password);

/// <summary>一次读取的结果：原始值、显示文本与原始字节 Hex。</summary>
public sealed class McReadValue
{
    public object? Raw { get; init; }

    public string DisplayText { get; init; } = string.Empty;

    public string Hex { get; init; } = string.Empty;
}
