namespace NetPortDebug.Infrastructure.Protocols.Snmp;

/// <summary>SNMP 协议版本（适配器内映射到 SharpSnmpLib 的 VersionCode）。</summary>
public enum SnmpProtocolVersion
{
    /// <summary>SNMP v1。</summary>
    V1,

    /// <summary>SNMP v2c。</summary>
    V2C
}

/// <summary>SNMP 连接参数（与第三方库解耦，VM 只依赖本记录）。</summary>
public sealed record SnmpConnectionOptions(
    string Host,
    int Port,
    SnmpProtocolVersion Version,
    string Community,
    int TimeoutMs,
    int Retries);

/// <summary>一次 GET / WALK 返回的单个变量绑定结果。</summary>
public sealed class SnmpValueItem
{
    /// <summary>OID（点分十进制）。</summary>
    public string Oid { get; init; } = string.Empty;

    /// <summary>变量类型显示名（Integer32 / 字符串 / Counter32 …）。</summary>
    public string TypeName { get; init; } = string.Empty;

    /// <summary>变量值文本。</summary>
    public string ValueText { get; init; } = string.Empty;

    /// <summary>是否为错误绑定（NoSuchObject / NoSuchInstance / EndOfMibView 等）。</summary>
    public bool IsError { get; init; }
}
