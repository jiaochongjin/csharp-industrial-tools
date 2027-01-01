using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using NetPortDebug.Core.Codecs;
using S7.Net;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Siemens;

namespace NetPortDebug.Infrastructure.Protocols.Siemens;

/// <summary>
/// 西门子 S7 适配器（S7netplus 0.20.0）。第三方协议库引用仅集中在本目录。
/// 负责：连接/断开、按地址读写、异常翻译为中文“原因 + 修复建议”。
/// 同步阻塞调用已由库提供的 Async API 包裹；超时/取消令牌由调用方传入。
/// </summary>
public sealed class S7ClientAdapter : IS7Service
{
    private Plc? _plc;
    private bool _disposed;

    /// <summary>当前底层连接是否已建立。</summary>
    public bool IsConnected => _plc?.IsConnected ?? false;

    /// <summary>对端地址文本（日志/帧记录用）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>底层掉线通知（参数为原因）。</summary>
    public event Action<string>? Disconnected;

    /// <summary>建立连接。失败时抛出带中文说明的 <see cref="InvalidOperationException"/>。</summary>
    public async Task ConnectAsync(S7ConnectionParams parameters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var plc = new Plc(MapCpu(parameters.Cpu), parameters.Ip, parameters.Port, parameters.Rack, parameters.Slot)
        {
            ReadTimeout = parameters.TimeoutMs,
            WriteTimeout = parameters.TimeoutMs
        };

        try
        {
            using var timeoutCts = new CancellationTokenSource(parameters.TimeoutMs);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            await plc.OpenAsync(linked.Token);
        }
        catch (Exception ex)
        {
            ((IDisposable)plc).Dispose();
            throw new InvalidOperationException(TranslateConnect(ex, parameters), ex);
        }

        _plc = plc;
        RemoteEndpoint = $"{parameters.Ip}:{parameters.Port}";
    }

    /// <summary>断开并释放底层连接。</summary>
    public void Disconnect()
    {
        Plc? plc = _plc;
        _plc = null;
        RemoteEndpoint = string.Empty;
        try
        {
            plc?.Close();
        }
        catch
        {
            // 关闭异常忽略
        }

        if (plc is not null)
        {
            ((IDisposable)plc).Dispose();
        }
    }

    /// <summary>按地址读取并解码。</summary>
    public async Task<S7ReadResult> ReadAsync(S7Address address, S7DataType type, int stringMaxLength, CancellationToken ct)
    {
        Plc plc = _plc ?? throw new InvalidOperationException("当前未连接 S7 PLC。");
        DataType dataType = MapRegion(address.Region);
        int count = ByteLength(type, stringMaxLength);

        byte[] bytes;
        try
        {
            bytes = await plc.ReadBytesAsync(dataType, address.DbNumber, address.ByteOffset, count, ct);
        }
        catch (Exception ex)
        {
            HandleDrop(ex);
            throw new InvalidOperationException(TranslateIo(ex, "读取"), ex);
        }

        string value = Decode(bytes, type, address.BitOffset, stringMaxLength);
        return new S7ReadResult
        {
            ValueText = value,
            HexText = ValueCodec.ToHex(bytes),
            RawBytes = bytes
        };
    }

    /// <summary>按类型把值写入地址。</summary>
    public async Task WriteAsync(S7Address address, S7DataType type, string value, int stringMaxLength, CancellationToken ct)
    {
        Plc plc = _plc ?? throw new InvalidOperationException("当前未连接 S7 PLC。");
        DataType dataType = MapRegion(address.Region);

        try
        {
            if (type == S7DataType.Bool)
            {
                bool bit = ParseBool(value);
                await plc.WriteBitAsync(dataType, address.DbNumber, address.ByteOffset, address.BitOffset, bit, ct);
                return;
            }

            byte[] bytes = Encode(type, value, stringMaxLength);
            await plc.WriteBytesAsync(dataType, address.DbNumber, address.ByteOffset, bytes, ct);
        }
        catch (Exception ex)
        {
            HandleDrop(ex);
            throw new InvalidOperationException(TranslateIo(ex, "写入"), ex);
        }
    }

    /// <summary>某类型在 S7 中占用的字节数（String 含 2 字节头部）。</summary>
    public static int ByteLength(S7DataType type, int stringMaxLength) => type switch
    {
        S7DataType.Bool => 1,
        S7DataType.Byte => 1,
        S7DataType.Word => 2,
        S7DataType.DWord => 4,
        S7DataType.Int => 2,
        S7DataType.DInt => 4,
        S7DataType.Real => 4,
        S7DataType.String => 2 + Math.Clamp(stringMaxLength, 1, 254),
        _ => 1
    };

    private static string Decode(byte[] bytes, S7DataType type, int bitOffset, int stringMaxLength)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return string.Empty;
        }

        switch (type)
        {
            case S7DataType.Bool:
                return ((bytes[0] >> bitOffset) & 1) != 0 ? "True" : "False";

            case S7DataType.Byte:
                return bytes[0].ToString(CultureInfo.InvariantCulture);

            case S7DataType.String:
            {
                // S7 String：第 1 字节最大长度，第 2 字节当前长度，其后为字符。
                int maxLen = bytes.Length >= 1 ? bytes[0] : 0;
                int curLen = bytes.Length >= 2 ? bytes[1] : 0;
                curLen = Math.Clamp(curLen, 0, Math.Min(maxLen, Math.Max(0, bytes.Length - 2)));
                return Encoding.UTF8.GetString(bytes, 2, curLen).TrimEnd('\0');
            }

            default:
                return ValueCodec.FormatTyped(bytes, MapCodecType(type), littleEndian: false);
        }
    }

    private static byte[] Encode(S7DataType type, string value, int stringMaxLength)
    {
        if (type == S7DataType.String)
        {
            int maxLen = Math.Clamp(stringMaxLength, 1, 254);
            byte[] payload = Encoding.UTF8.GetBytes((value ?? string.Empty).TrimEnd('\0'));
            int len = Math.Min(payload.Length, maxLen);
            var bytes = new byte[2 + maxLen];
            bytes[0] = (byte)maxLen;
            bytes[1] = (byte)len;
            Array.Copy(payload, 0, bytes, 2, len);
            return bytes;
        }

        if (type == S7DataType.Byte)
        {
            if (!byte.TryParse((value ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
            {
                throw new FormatException($"无法把“{value}”解析为 Byte（0–255）。");
            }

            return new[] { b };
        }

        return ValueCodec.ParseTyped(value, MapCodecType(type), littleEndian: false);
    }

    private static bool ParseBool(string? value)
    {
        string v = (value ?? string.Empty).Trim();
        return v is "1" or "true" or "TRUE" or "True" or "ON" or "on";
    }

    private static PlcDataType MapCodecType(S7DataType type) => type switch
    {
        S7DataType.Byte => PlcDataType.UInt16,
        S7DataType.Word => PlcDataType.UInt16,
        S7DataType.DWord => PlcDataType.UInt32,
        S7DataType.Int => PlcDataType.Int16,
        S7DataType.DInt => PlcDataType.Int32,
        S7DataType.Real => PlcDataType.Float,
        S7DataType.String => PlcDataType.String,
        _ => PlcDataType.Bool
    };

    private static DataType MapRegion(S7Region region) => region switch
    {
        S7Region.DataBlock => DataType.DataBlock,
        S7Region.Memory => DataType.Memory,
        S7Region.VMemory => DataType.Memory,
        S7Region.Input => DataType.Input,
        S7Region.Output => DataType.Output,
        S7Region.Timer => DataType.Timer,
        S7Region.Counter => DataType.Counter,
        _ => DataType.DataBlock
    };

    private static CpuType MapCpu(S7CpuKind kind) => kind switch
    {
        S7CpuKind.S7200 => CpuType.S7200,
        S7CpuKind.S7300 => CpuType.S7300,
        S7CpuKind.S7400 => CpuType.S7400,
        S7CpuKind.S71200 => CpuType.S71200,
        S7CpuKind.S71500 => CpuType.S71500,
        _ => CpuType.S71200
    };

    private void HandleDrop(Exception ex)
    {
        bool dropped = ex is SocketException or IOException or ObjectDisposedException;
        if (dropped && _plc is not null && !_plc.IsConnected)
        {
            Disconnected?.Invoke(ex.Message);
        }
    }

    private static string TranslateConnect(Exception ex, S7ConnectionParams p)
    {
        if (ex is OperationCanceledException)
        {
            return $"连接 {p.Ip}:{p.Port} 超时：PLC 未在 {p.TimeoutMs} ms 内响应。请检查 IP、网线、防火墙与 PLC 供电；S7-1200/1500 还需在博途中启用 PUT/GET 通信访问。";
        }

        if (ex is PlcException pe)
        {
            switch (pe.ErrorCode)
            {
                case ErrorCode.ConnectionError:
                case ErrorCode.IPAddressNotAvailable:
                    return $"无法连接到 {p.Ip}:{p.Port}：连接被拒绝或主机不可达。请核对 IP/端口、网线与防火墙；若为 S7-1200/1500，需在博途“防护与安全 → 连接机制”中勾选“允许来自远程伙伴的 PUT/GET 通信访问”。";
                case ErrorCode.WrongCPU_Type:
                    return "CPU 型号与连接参数不匹配：请核对所选 CPU 型号、Rack（机架）与 Slot（槽号）。S7-300/400 槽号通常为 2，S7-1200/1500 槽号通常为 1。";
                default:
                    return $"连接失败：{pe.Message}";
            }
        }

        if (ex is SocketException se)
        {
            return $"无法连接到 {p.Ip}:{p.Port}：{se.Message}。请检查 IP 地址、网络连通性与防火墙。";
        }

        return $"连接失败：{ex.Message}";
    }

    private static string TranslateIo(Exception ex, string action)
    {
        if (ex is OperationCanceledException)
        {
            return $"{action}超时：PLC 未在规定时间内响应，请检查网络负载与连接稳定性。";
        }

        if (ex is PlcException pe)
        {
            switch (pe.ErrorCode)
            {
                case ErrorCode.ReadData:
                case ErrorCode.WriteData:
                case ErrorCode.SendData:
                    return $"{action}失败：PLC 返回读写错误（{pe.Message}）。常见原因：DB 不存在或未下载、地址越界、DB 为“优化的块访问”需改为非优化块、S7-1200/1500 未启用 PUT/GET。";
                case ErrorCode.WrongNumberReceivedBytes:
                    return $"{action}失败：返回字节数与预期不符（{pe.Message}），请核对数据类型与地址长度。";
                case ErrorCode.WrongVarFormat:
                    return $"{action}失败：变量格式错误（{pe.Message}），请核对地址与类型。";
                default:
                    return $"{action}失败：{pe.Message}";
            }
        }

        if (ex is SocketException || ex is IOException)
        {
            return $"{action}失败：网络连接中断（{ex.Message}），PLC 可能已掉线。";
        }

        return $"{action}失败：{ex.Message}";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Disconnect();
    }
}
