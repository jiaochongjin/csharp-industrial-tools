namespace NetPortDebug.Infrastructure.Protocols.Ads;

/// <summary>ADS 连接参数（纯数据，不包含第三方库类型）。</summary>
public sealed class AdsConnectionParams
{
    /// <summary>目标 AMS NetId，如 192.168.1.10.1.1；留空使用本机 AMS NetId。</summary>
    public string TargetNetId { get; init; } = string.Empty;

    /// <summary>ADS 端口：PLC 运行时 851 / NC 500 / IO 300。</summary>
    public int Port { get; init; } = 851;

    /// <summary>源 AMS NetId（可选，留空由本机路由分配）。</summary>
    public string SourceNetId { get; init; } = string.Empty;

    /// <summary>超时（毫秒）。</summary>
    public int TimeoutMs { get; init; } = 3000;
}

/// <summary>设备状态读取结果。</summary>
public sealed class AdsDeviceStateInfo
{
    /// <summary>ADS 运行状态文本（Run / Stop / Config / Error 等）。</summary>
    public string AdsStateText { get; init; } = string.Empty;

    /// <summary>设备状态原始数值文本。</summary>
    public string DeviceStateText { get; init; } = string.Empty;

    /// <summary>是否处于 Run 状态。</summary>
    public bool IsRunning { get; init; }

    /// <summary>汇总文本。</summary>
    public string DisplayText { get; init; } = string.Empty;
}

/// <summary>单次读取结果：显示值 + 类型 + 字节数 + 原始 Hex。</summary>
public sealed class AdsReadResult
{
    public string ValueText { get; init; } = string.Empty;

    public string TypeName { get; init; } = string.Empty;

    public int ByteSize { get; init; }

    public string HexText { get; init; } = string.Empty;

    public byte[] RawBytes { get; init; } = System.Array.Empty<byte>();
}
