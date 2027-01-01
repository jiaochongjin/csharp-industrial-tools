namespace NetPortDebug.Infrastructure.Protocols.EtherNetIp;

/// <summary>PLC 平台类型（EtherNet/IP，CIP 标签）。</summary>
public enum EnipPlcKind
{
    /// <summary>Allen-Bradley ControlLogix。</summary>
    ControlLogix,

    /// <summary>Allen-Bradley CompactLogix。</summary>
    CompactLogix,

    /// <summary>欧姆龙 NJ/NX（CIP 标签访问）。</summary>
    OmronNx
}

/// <summary>标签数据类型（与 libplctag 内置 mapper 一一对应）。</summary>
public enum EnipDataType
{
    Bool,
    Sint,
    Int,
    Dint,
    Lint,
    Real,
    Lreal,
    String
}

/// <summary>连接参数（与第三方库解耦，ViewModel 只依赖本记录）。</summary>
public sealed record EnipConnectionOptions(
    string Gateway,
    string Path,
    int Port,
    int TimeoutMs,
    EnipPlcKind Kind);

/// <summary>一次读取的结果：显示文本与元素个数。</summary>
public sealed class EnipReadResult
{
    public string ValueText { get; init; } = string.Empty;

    public int ElementCount { get; init; }
}

/// <summary>枚举到的 PLC 标签信息（AB 控制器标签）。</summary>
public sealed class EnipTagInfo
{
    public string Name { get; init; } = string.Empty;

    public string TypeText { get; init; } = string.Empty;

    public string SizeText { get; init; } = string.Empty;
}
