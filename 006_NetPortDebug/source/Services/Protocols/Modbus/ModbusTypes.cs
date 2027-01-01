namespace NetPortDebug.Services.Protocols.Modbus;

/// <summary>运行模式：主站读写 / 从站模拟。</summary>
public enum ModbusRunMode
{
    Master,
    Slave
}

/// <summary>Modbus 数据区域。</summary>
public enum ModbusArea
{
    /// <summary>01 线圈（可读写）。</summary>
    Coil,

    /// <summary>02 离散输入（只读）。</summary>
    DiscreteInput,

    /// <summary>03 保持寄存器（可读写）。</summary>
    HoldingRegister,

    /// <summary>04 输入寄存器（只读）。</summary>
    InputRegister
}

/// <summary>多字节值在寄存器间的字/字节序（线上寄存器为大端字）。</summary>
public enum ModbusWordOrder
{
    /// <summary>大端：高字在前、高字节在前（ABCD）。</summary>
    Abcd,

    /// <summary>全反序：低字低字节在前（DCBA，小端）。</summary>
    Dcba,

    /// <summary>字交换：高/低字互换、字内字节不变（BADC）。</summary>
    Badc,

    /// <summary>字内字节交换（CDAB）。</summary>
    Cdab
}

/// <summary>Modbus 区域与地址的公共解析、显示辅助（不引用第三方库）。</summary>
public static class ModbusTypes
{
    /// <summary>各区域单次读取的最大点数（线圈/离散输入 2000，寄存器 125）。</summary>
    public static int MaxReadCount(ModbusArea area) => area is ModbusArea.Coil or ModbusArea.DiscreteInput ? 2000 : 125;

    /// <summary>区域显示名。</summary>
    public static string ToDisplayName(this ModbusArea area) => area switch
    {
        ModbusArea.Coil => "线圈",
        ModbusArea.DiscreteInput => "离散输入",
        ModbusArea.HoldingRegister => "保持寄存器",
        ModbusArea.InputRegister => "输入寄存器",
        _ => area.ToString()
    };

    /// <summary>PLC 基地址前缀：4 保持 / 3 输入寄存器 / 0 线圈 / 1 离散输入。</summary>
    public static string PlcPrefix(this ModbusArea area) => area switch
    {
        ModbusArea.Coil => "0",
        ModbusArea.DiscreteInput => "1",
        ModbusArea.HoldingRegister => "4",
        ModbusArea.InputRegister => "3",
        _ => "0"
    };

    /// <summary>字/字节序显示名。</summary>
    public static string ToDisplayName(this ModbusWordOrder order) => order switch
    {
        ModbusWordOrder.Abcd => "ABCD",
        ModbusWordOrder.Dcba => "DCBA",
        ModbusWordOrder.Badc => "BADC",
        ModbusWordOrder.Cdab => "CDAB",
        _ => order.ToString()
    };

    /// <summary>
    /// 解析起始地址。<paramref name="plcBased"/> 为 true 时按 PLC 基地址（4xxxx/3xxxx/0xxxx/1xxxx）解析，
    /// 前缀可省略（按所选区域）；返回 0 基偏移。
    /// </summary>
    public static bool TryParseAddress(string? text, ModbusArea area, bool plcBased, out ushort offset, out string error)
    {
        offset = 0;
        error = string.Empty;
        string raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            error = "请输入起始地址。";
            return false;
        }

        if (!plcBased)
        {
            if (!ushort.TryParse(raw, out offset) || offset > 65535)
            {
                error = "0 基偏移地址须为 0–65535 的整数。";
                return false;
            }

            return true;
        }

        // PLC 基：首字符为区域前缀时先识别区域，剩余部分为 1 基序号。
        char prefix = raw[0];
        ModbusArea? prefixArea = prefix switch
        {
            '0' => ModbusArea.Coil,
            '1' => ModbusArea.DiscreteInput,
            '3' => ModbusArea.InputRegister,
            '4' => ModbusArea.HoldingRegister,
            _ => null
        };

        string numberPart = prefixArea is null ? raw : raw[1..];
        if (prefixArea is not null && prefixArea.Value != area)
        {
            error = $"前缀 {prefix}xxxx 对应 {prefixArea.Value.ToDisplayName()}，与当前所选区域 {area.ToDisplayName()} 不一致，请核对。";
            return false;
        }

        if (!int.TryParse(numberPart, out int oneBased) || oneBased < 1)
        {
            error = $"PLC 基地址格式不正确（示例：{area.PlcPrefix()}0001）。";
            return false;
        }

        offset = (ushort)(oneBased - 1);
        if (offset > 65535)
        {
            error = "地址超出 0–65535 范围。";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 按所选字/字节序重排字节序列。该置换为自逆置换，编解码使用同一函数：
    /// 线上字节 → 调用一次得到 ABCD 大端字节；ABCD 字节 → 调用一次得到线上字节。
    /// </summary>
    public static byte[] Rearrange(byte[] bigEndian, ModbusWordOrder order)
    {
        if (bigEndian.Length == 0)
        {
            return Array.Empty<byte>();
        }

        return order switch
        {
            ModbusWordOrder.Abcd => (byte[])bigEndian.Clone(),
            ModbusWordOrder.Dcba => bigEndian.Reverse().ToArray(),
            ModbusWordOrder.Badc => SwapWords(bigEndian),
            ModbusWordOrder.Cdab => SwapBytesInWords(bigEndian),
            _ => (byte[])bigEndian.Clone()
        };
    }

    /// <summary>按 2 字节字为单位交换相邻字（BADC）。奇数长度时末字节保持原位。</summary>
    private static byte[] SwapWords(byte[] data)
    {
        var result = (byte[])data.Clone();
        for (int i = 0; i + 3 < result.Length; i += 4)
        {
            (result[i], result[i + 2]) = (result[i + 2], result[i]);
            (result[i + 1], result[i + 3]) = (result[i + 3], result[i + 1]);
        }

        return result;
    }

    /// <summary>交换每个 2 字节字内的两个字节（CDAB）。奇数长度时末字节保持原位。</summary>
    private static byte[] SwapBytesInWords(byte[] data)
    {
        var result = (byte[])data.Clone();
        for (int i = 0; i + 1 < result.Length; i += 2)
        {
            (result[i], result[i + 1]) = (result[i + 1], result[i]);
        }

        return result;
    }
}

/// <summary>已连接的主站客户端信息：对端地址与连接时间。</summary>
public sealed record ModbusServerClientInfo(string RemoteEndpoint, DateTime ConnectedAt);
