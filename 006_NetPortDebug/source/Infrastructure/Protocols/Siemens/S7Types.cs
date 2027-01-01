namespace NetPortDebug.Infrastructure.Protocols.Siemens;

/// <summary>S7 CPU 型号（与 S7.Net.CpuType 对应，映射隔离在适配器内部）。</summary>
public enum S7CpuKind
{
    S7200,
    S7300,
    S7400,
    S71200,
    S71500
}

/// <summary>S7 访问区域。</summary>
public enum S7Region
{
    /// <summary>数据块 DB（需带 DB 号）。</summary>
    DataBlock,

    /// <summary>位存储 M（标志位存储区）。</summary>
    Memory,

    /// <summary>输入过程映像 I。</summary>
    Input,

    /// <summary>输出过程映像 Q。</summary>
    Output,

    /// <summary>定时器 T。</summary>
    Timer,

    /// <summary>计数器 C。</summary>
    Counter,

    /// <summary>S7-200 V 变量存储区（按 M 区访问）。</summary>
    VMemory
}

/// <summary>读写数据类型。</summary>
public enum S7DataType
{
    Bool,
    Byte,
    Word,
    DWord,
    Int,
    DInt,
    Real,
    String
}

/// <summary>连接参数（纯数据，不包含第三方库类型）。</summary>
public sealed class S7ConnectionParams
{
    public string Ip { get; init; } = string.Empty;

    public int Port { get; init; } = 102;

    public S7CpuKind Cpu { get; init; }

    public short Rack { get; init; }

    public short Slot { get; init; }

    public int TimeoutMs { get; init; } = 3000;
}

/// <summary>解析后的 S7 地址：区域 + DB 号 + 字节偏移 + 位偏移。</summary>
public sealed class S7Address
{
    public S7Region Region { get; init; }

    public int DbNumber { get; init; }

    public int ByteOffset { get; init; }

    public int BitOffset { get; init; }

    public bool IsBit { get; init; }

    public string RawText { get; init; } = string.Empty;

    public override string ToString() => RawText;
}

/// <summary>单次读取结果：显示值 + 原始 Hex + 原始字节。</summary>
public sealed class S7ReadResult
{
    public string ValueText { get; init; } = string.Empty;

    public string HexText { get; init; } = string.Empty;

    public byte[] RawBytes { get; init; } = System.Array.Empty<byte>();
}
