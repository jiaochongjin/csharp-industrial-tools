namespace EcatTest.Core.Models;

/// <summary>EtherCAT 从站状态常量与常用 AL Status Code 说明。</summary>
public static class EcatStateHelper
{
    public const int Init = 0x01;
    public const int PreOp = 0x02;
    public const int Boot = 0x03;
    public const int SafeOp = 0x04;
    public const int Op = 0x08;

    public static IReadOnlyList<StateOption> StateOptions { get; } =
    [
        new StateOption("INIT", "初始化状态，仅允许邮箱通信", Init),
        new StateOption("PRE-OP", "预运行，可访问邮箱 / SDO", PreOp),
        new StateOption("SAFE-OP", "安全运行，输入有效、输出保持安全值", SafeOp),
        new StateOption("OP", "运行状态，输入输出过程数据均有效", Op)
    ];

    public static string StateName(int stateCode) => stateCode switch
    {
        0x01 => "INIT",
        0x02 => "PRE-OP",
        0x03 => "BOOT",
        0x04 => "SAFE-OP",
        0x05 => "SAFE-OP+ERR",
        0x06 => "INIT+ERR",
        0x07 => "PRE-OP+ERR",
        0x08 => "OP",
        0x09 => "OP+ERR",
        _ => $"UNKNOWN(0x{stateCode:X})"
    };
}

public sealed record StateOption(string Name, string Description, int Value)
{
    public string DisplayName => $"{Name} — {Description}";
}

/// <summary>AL Status Code 中文说明（常用标准错误码，未收录时提示参考 ETG.1000）。</summary>
public static class EcatAlStatusCodes
{
    private static readonly Dictionary<ushort, string> Exact = new()
    {
        [0x0000] = "无错误",
        [0x0001] = "未指定的错误",
        [0x0002] = "无 IDN",
        [0x0003] = "无物理内存",
        [0x0004] = "无效内容",
        [0x0005] = "看门狗超时",
        [0x0006] = "无效的邮箱配置",
        [0x0007] = "无效的邮箱配置",
        [0x0008] = "没有有效的输入数据",
        [0x0009] = "未指定的错误",
        [0x000A] = "同步错误",
        [0x000B] = "同步管理器看门狗超时",
        [0x000C] = "无效的同步管理器类型",
        [0x000D] = "无效的输出配置",
        [0x000E] = "无效的输入配置",
        [0x000F] = "无效的看门狗配置",
        [0x0050] = "无效的邮箱配置",
        [0x0051] = "无效的邮箱配置",
        [0x0052] = "无效的邮箱配置",
        [0x0053] = "无效的邮箱配置",
        [0x0054] = "无效的邮箱配置",
        [0x0055] = "无效的邮箱配置",
        [0x0056] = "无效的邮箱配置",
        [0x0057] = "无效的邮箱配置"
    };

    public static string Describe(ushort code) => code switch
    {
        0x0000 => "无错误",
        _ when Exact.TryGetValue(code, out string? text) => text,
        >= 0x0010 and <= 0x001F => "同步管理器配置无效",
        >= 0x0020 and <= 0x002F => "同步管理器配置无效",
        >= 0x0030 and <= 0x0039 => "DC 同步或锁存配置无效",
        >= 0x0040 and <= 0x0048 => "无效的同步管理器配置",
        >= 0x0049 and <= 0x005F => "无效的 PDO 映射",
        >= 0x0060 and <= 0x007F => "无效的同步管理器配置",
        >= 0x0080 and <= 0x00FF => "EEPROM 访问错误",
        >= 0x0100 and <= 0x0101 => "EEPROM 无有效数据",
        >= 0x0102 and <= 0x010F => "EEPROM 读写或校验错误",
        >= 0x0110 and <= 0x011F => "EEPROM 设备接口错误",
        >= 0x0120 and <= 0x013F => "EEPROM 设备配置错误",
        >= 0x0300 and <= 0x030F => "固件错误",
        >= 0x8000 => "厂商自定义错误",
        _ => "未知 AL 状态码（参考 ETG.1000）"
    };
}
