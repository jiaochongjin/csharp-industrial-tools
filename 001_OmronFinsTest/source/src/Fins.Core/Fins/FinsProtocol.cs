namespace Fins.Core.Fins;

/// <summary>
/// FINS 内存区代码（命令 0101/0102 的 Area 字节），按 CS/CJ/CP/NJ/NX 现行代码表：
/// CIO 0xB0、W 0xB1、H 0xB2、A 0xB3、D 0x82、EM0..EMF 0xA0..0xAF。
/// 位访问时仍用同一区域代码，靠参数里的位号字段（0x01..0x10）指定位。
/// </summary>
public enum FinsMemoryArea : byte
{
    /// <summary>CIO 区（0xB0）。</summary>
    Cio = 0xB0,

    /// <summary>工作区 W（0xB1）。</summary>
    Work = 0xB1,

    /// <summary>保持区 H（0xB2）。</summary>
    Holding = 0xB2,

    /// <summary>辅助区 A（0xB3）。</summary>
    Auxiliary = 0xB3,

    /// <summary>数据区 D（0x82）。</summary>
    Dm = 0x82,

    Em0 = 0xA0,
    Em1 = 0xA1,
    Em2 = 0xA2,
    Em3 = 0xA3,
    Em4 = 0xA4,
    Em5 = 0xA5,
    Em6 = 0xA6,
    Em7 = 0xA7,
    Em8 = 0xA8,
    Em9 = 0xA9,
    EmA = 0xAA,
    EmB = 0xAB,
    EmC = 0xAC,
    EmD = 0xAD,
    EmE = 0xAE,
    EmF = 0xAF
}

public static class FinsMemoryAreaText
{
    public static string ToDisplayName(this FinsMemoryArea area) => area switch
    {
        FinsMemoryArea.Cio => "CIO",
        FinsMemoryArea.Work => "W 工作区",
        FinsMemoryArea.Holding => "H 保持区",
        FinsMemoryArea.Auxiliary => "A 辅助区",
        FinsMemoryArea.Dm => "D 数据区",
        _ => area.ToString().Replace("Em", "EM") + " 扩展区"
    };
}

/// <summary>FINS 通讯异常。</summary>
public sealed class FinsException : Exception
{
    public FinsException(string message) : base(message) { }

    public FinsException(string message, Exception inner) : base(message, inner) { }

    /// <summary>PLC 返回的 FINS 响应码（0x0000 之外的非零码），非响应类异常时为 null。</summary>
    public int? Code { get; init; }

    public static FinsException FromCode(int code, string message) => new(message) { Code = code };
}

/// <summary>FINS 响应码中文说明（只收录现场最常见的几种）。</summary>
public static class FinsErrorText
{
    private static readonly Dictionary<int, string> Table = new()
    {
        [0x0000] = "正常",
        [0x0101] = "命令长度超出上限",
        [0x0102] = "命令长度不足",
        [0x0103] = "命令格式错误",
        [0x0104] = "命令不支持",
        [0x0105] = "当前状态下不可执行",
        [0x0401] = "目标节点未加入网络（检查目标节点号）",
        [0x0402] = "未注册路由表",
        [0x0501] = "响应超时（检查节点号与网络）",
        [0x1001] = "命令过长",
        [0x1002] = "命令过短",
        [0x1003] = "命令数据错误",
        [0x1004] = "命令格式错误",
        [0x1005] = "帧头错误（源节点不能为 0，或目标节点/网络号/单元号不合法）",
        [0x1101] = "区域类型不存在（检查内存区代码）",
        [0x1102] = "地址超出范围（检查字地址）",
        [0x1103] = "数据长度错误",
        [0x1104] = "访问方式不支持（字/位方式错）",
        [0x1106] = "数据长度超出上限",
        [0x110B] = "响应数据过大",
        [0x2001] = "目标不可读（读保护）",
        [0x2002] = "目标不可写（写保护）",
        [0x2101] = "目标区域只读",
        [0x2102] = "目标区域不可写",
        [0x2201] = "监视对象错误",
        [0x2202] = "监视状态错误",
        [0x2401] = "非法的读写偏移"
    };

    public static string Describe(int code) =>
        Table.TryGetValue(code, out var text) ? text : $"未定义响应码 0x{code:X4}";
}
