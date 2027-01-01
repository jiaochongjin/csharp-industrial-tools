using System.Globalization;
using System.Net.Sockets;
using McpXLib;
using McpXLib.Enums;
using McpXLib.Exceptions;
using NetPortDebug.Core.Codecs;

namespace NetPortDebug.Infrastructure.Protocols.Mc;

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

/// <summary>
/// 三菱 MC 协议适配器：仅在本目录引用 McpX 第三方库，向上层暴露解耦后的参数、类型与结果。
/// 所有请求通过 <see cref="SemaphoreSlim"/> 串行化；同步/异步库调用均在后台任务中包裹超时与取消令牌。
/// </summary>
public sealed class McClientAdapter : IDisposable
{
    private static readonly Dictionary<string, Prefix> PrefixMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["X"] = Prefix.X,
        ["Y"] = Prefix.Y,
        ["M"] = Prefix.M,
        ["L"] = Prefix.L,
        ["F"] = Prefix.F,
        ["V"] = Prefix.V,
        ["B"] = Prefix.B,
        ["D"] = Prefix.D,
        ["W"] = Prefix.W,
        ["TS"] = Prefix.TS,
        ["TC"] = Prefix.TC,
        ["TN"] = Prefix.TN,
        ["SS"] = Prefix.SS,
        ["SC"] = Prefix.SC,
        ["SN"] = Prefix.SN,
        ["CS"] = Prefix.CS,
        ["CC"] = Prefix.CC,
        ["CN"] = Prefix.CN,
        ["SB"] = Prefix.SB,
        ["SW"] = Prefix.SW,
        ["S"] = Prefix.S,
        ["DX"] = Prefix.DX,
        ["DY"] = Prefix.DY,
        ["SM"] = Prefix.SM,
        ["SD"] = Prefix.SD,
        ["Z"] = Prefix.Z,
        ["R"] = Prefix.R,
        ["ZR"] = Prefix.ZR,
        // 常见简写：T 取定时器现值、C 取计数器现值、ST 走步进继电器 S。
        ["T"] = Prefix.TN,
        ["C"] = Prefix.CN,
        ["ST"] = Prefix.S
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private McpX? _client;
    private int _timeoutMs = 5000;
    private bool _disposed;

    /// <summary>当前是否已连接。</summary>
    public bool IsConnected => _client is not null;

    /// <summary>远端端点（用于日志与帧记录）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>解析 “D100”“M100” 形式的设备地址为设备代码与地址部分。</summary>
    public static bool TryParseDevice(string? text, out string code, out string address)
    {
        code = string.Empty;
        address = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string t = text.Trim();
        int i = 0;
        while (i < t.Length && !char.IsDigit(t[i]))
        {
            i++;
        }

        if (i == 0 || i >= t.Length)
        {
            return false;
        }

        code = t[..i].ToUpperInvariant();
        address = t[i..];
        return address.Length > 0;
    }

    /// <summary>设备代码是否被库支持。</summary>
    public static bool IsSupportedDevice(string code) => PrefixMap.ContainsKey(code);

    /// <summary>建立连接（库构造函数内部完成 TCP/UDP 连接与超时判定）。</summary>
    public async Task ConnectAsync(McConnectionOptions options, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            throw new InvalidOperationException("请输入 PLC 的 IP 地址或主机名。");
        }

        if (options.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须在 1–65535 之间。");
        }

        _timeoutMs = options.TimeoutMs is >= 50 and <= 60000 ? options.TimeoutMs : 5000;

        RequestFrame frame = options.Frame == McFrameType.E4 ? RequestFrame.E4 : RequestFrame.E3;
        ProcessorSeries series = options.Series == McCpuSeries.IQ_R ? ProcessorSeries.iQR : ProcessorSeries.Q;

        McpX? created = null;
        try
        {
            await Task.Run(() =>
            {
                created = new McpX(
                    options.Host.Trim(),
                    options.Port,
                    options.Password ?? string.Empty,
                    options.Encoding == McEncoding.Ascii,
                    options.Transport == McTransport.Udp,
                    frame,
                    (ushort)_timeoutMs,
                    series,
                    false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, cancellationToken);
        }

        _client = created;
        RemoteEndpoint = $"{options.Host.Trim()}:{options.Port}";
    }

    /// <summary>断开连接并释放库实例。</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        McpX? client = _client;
        _client = null;
        RemoteEndpoint = string.Empty;
        if (client is null)
        {
            return;
        }

        await Task.Run(() =>
        {
            try
            {
                client.Dispose();
            }
            catch
            {
                // 断开释放异常忽略
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>单点读取。</summary>
    public Task<McReadValue> ReadSingleAsync(string deviceCode, string address, PlcDataType type, ushort stringPoints, CancellationToken cancellationToken)
    {
        Prefix prefix = MapPrefix(deviceCode);
        return ExecuteAsync(async client =>
        {
            object? raw = type switch
            {
                PlcDataType.Bool => await client.ReadBoolAsync(prefix, address).ConfigureAwait(false),
                PlcDataType.Int16 => await client.ReadInt16Async(prefix, address).ConfigureAwait(false),
                PlcDataType.UInt16 => await client.ReadUInt16Async(prefix, address).ConfigureAwait(false),
                PlcDataType.Int32 => await client.ReadInt32Async(prefix, address).ConfigureAwait(false),
                PlcDataType.UInt32 => await client.ReadUInt32Async(prefix, address).ConfigureAwait(false),
                PlcDataType.Int64 => await client.ReadInt64Async(prefix, address).ConfigureAwait(false),
                PlcDataType.UInt64 => await client.ReadUInt64Async(prefix, address).ConfigureAwait(false),
                PlcDataType.Float => await client.ReadSingleAsync(prefix, address).ConfigureAwait(false),
                PlcDataType.Double => await client.ReadDoubleAsync(prefix, address).ConfigureAwait(false),
                PlcDataType.String => await client.ReadStringAsync(prefix, address, stringPoints).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"不支持的数据类型 {type.ToDisplayName()}。")
            };

            return BuildReadValue(raw, type);
        }, cancellationToken);
    }

    /// <summary>批量连续读取（字符串类型不支持批量读取）。</summary>
    public Task<IReadOnlyList<McReadValue>> ReadBatchAsync(string deviceCode, string address, PlcDataType type, ushort length, CancellationToken cancellationToken)
    {
        if (type == PlcDataType.String)
        {
            throw new InvalidOperationException("字符串类型不支持批量读取，请改用单点读取。");
        }

        if (length == 0)
        {
            throw new InvalidOperationException("批量读取点数必须大于 0。");
        }

        Prefix prefix = MapPrefix(deviceCode);
        return ExecuteAsync(async client =>
        {
            Array array = type switch
            {
                PlcDataType.Bool => await client.BatchReadBoolAsync(prefix, address, length).ConfigureAwait(false),
                PlcDataType.Int16 => await client.BatchReadInt16Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.UInt16 => await client.BatchReadUInt16Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.Int32 => await client.BatchReadInt32Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.UInt32 => await client.BatchReadUInt32Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.Int64 => await client.BatchReadInt64Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.UInt64 => await client.BatchReadUInt64Async(prefix, address, length).ConfigureAwait(false),
                PlcDataType.Float => await client.BatchReadSingleAsync(prefix, address, length).ConfigureAwait(false),
                PlcDataType.Double => await client.BatchReadDoubleAsync(prefix, address, length).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"不支持批量读取的数据类型 {type.ToDisplayName()}。")
            };

            var list = new List<McReadValue>(array.Length);
            foreach (object? item in array)
            {
                list.Add(BuildReadValue(item, type));
            }

            return (IReadOnlyList<McReadValue>)list;
        }, cancellationToken);
    }

    /// <summary>单点写入。</summary>
    public Task WriteSingleAsync(string deviceCode, string address, PlcDataType type, string valueText, CancellationToken cancellationToken)
    {
        Prefix prefix = MapPrefix(deviceCode);
        string text = (valueText ?? string.Empty).Trim();
        return ExecuteAsync(async client =>
        {
            switch (type)
            {
                case PlcDataType.Bool:
                    await client.WriteBoolAsync(prefix, address, ParseBool(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.Int16:
                    await client.WriteInt16Async(prefix, address, ParseNumber<short>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.UInt16:
                    await client.WriteUInt16Async(prefix, address, ParseNumber<ushort>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.Int32:
                    await client.WriteInt32Async(prefix, address, ParseNumber<int>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.UInt32:
                    await client.WriteUInt32Async(prefix, address, ParseNumber<uint>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.Int64:
                    await client.WriteInt64Async(prefix, address, ParseNumber<long>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.UInt64:
                    await client.WriteUInt64Async(prefix, address, ParseNumber<ulong>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.Float:
                    await client.WriteSingleAsync(prefix, address, ParseNumber<float>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.Double:
                    await client.WriteDoubleAsync(prefix, address, ParseNumber<double>(text)).ConfigureAwait(false);
                    break;
                case PlcDataType.String:
                    await client.WriteStringAsync(prefix, address, text).ConfigureAwait(false);
                    break;
                default:
                    throw new InvalidOperationException($"不支持写入的数据类型 {type.ToDisplayName()}。");
            }
        }, cancellationToken);
    }

    /// <summary>远程操作（RUN / STOP / PAUSE / RESET / 锁存清除）。</summary>
    public Task RemoteOperationAsync(McRemoteOperation operation, CancellationToken cancellationToken)
    {
        return ExecuteAsync(async client =>
        {
            switch (operation)
            {
                case McRemoteOperation.Run:
                    await client.RemoteRunAsync(false, RemoteRunClearMode.None).ConfigureAwait(false);
                    break;
                case McRemoteOperation.Stop:
                    await client.RemoteStopAsync().ConfigureAwait(false);
                    break;
                case McRemoteOperation.Pause:
                    await client.RemotePauseAsync(false).ConfigureAwait(false);
                    break;
                case McRemoteOperation.Reset:
                    // 0：复位后不等待重连（复位后连接可能被 PLC 断开）。
                    await client.RemoteResetAsync(0).ConfigureAwait(false);
                    break;
                case McRemoteOperation.LatchClear:
                    await client.RemoteLatchClearAsync().ConfigureAwait(false);
                    break;
                default:
                    throw new InvalidOperationException($"未知的远程操作 {operation}。");
            }
        }, cancellationToken);
    }

    private static Prefix MapPrefix(string deviceCode)
    {
        if (!PrefixMap.TryGetValue(deviceCode, out Prefix prefix))
        {
            throw new InvalidOperationException($"不支持的设备代码“{deviceCode}”，请改用 D/M/X/Y/W/B/L/F/V/T/C/S/R/ZR 等常用设备。");
        }

        return prefix;
    }

    private async Task<T> ExecuteAsync<T>(Func<McpX, Task<T>> action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        McpX? client = _client;
        if (client is null)
        {
            throw new InvalidOperationException("当前未与 PLC 建立连接。");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeoutMs);
            Task<T> task = Task.Run(() => action(client), timeoutCts.Token);
            return await task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ExecuteAsync(Func<McpX, Task> action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        McpX? client = _client;
        if (client is null)
        {
            throw new InvalidOperationException("当前未与 PLC 建立连接。");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeoutMs);
            Task task = Task.Run(() => action(client), timeoutCts.Token);
            await task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static McReadValue BuildReadValue(object? raw, PlcDataType type)
    {
        if (raw is null)
        {
            return new McReadValue();
        }

        string hex = type == PlcDataType.String ? string.Empty : ToValueHex(raw);
        string display = raw.ToString() ?? string.Empty;
        return new McReadValue { Raw = raw, DisplayText = display, Hex = hex };
    }

    private static string ToValueHex(object raw)
    {
        byte[] bytes = raw switch
        {
            bool b => BitConverter.GetBytes(b),
            short s => BitConverter.GetBytes(s),
            ushort u => BitConverter.GetBytes(u),
            int i => BitConverter.GetBytes(i),
            uint u => BitConverter.GetBytes(u),
            long l => BitConverter.GetBytes(l),
            ulong u => BitConverter.GetBytes(u),
            float f => BitConverter.GetBytes(f),
            double d => BitConverter.GetBytes(d),
            _ => Array.Empty<byte>()
        };

        return ValueCodec.ToHex(bytes);
    }

    private static bool ParseBool(string text)
    {
        if (text is "1" or "true" or "TRUE" or "True" or "ON" or "on" or "On")
        {
            return true;
        }

        if (text is "0" or "false" or "FALSE" or "False" or "OFF" or "off" or "Off")
        {
            return false;
        }

        throw new InvalidOperationException($"无法把“{text}”解析为布尔值（可用 1/0、true/false、ON/OFF）。");
    }

    private static T ParseNumber<T>(string text) where T : struct
    {
        try
        {
            return (T)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"无法把“{text}”解析为 {typeof(T).Name} 类型数值，请检查输入格式与取值范围。");
        }
        catch (OverflowException)
        {
            throw new InvalidOperationException($"“{text}”超出 {typeof(T).Name} 的取值范围。");
        }
    }

    private static Exception Translate(Exception ex, CancellationToken cancellationToken)
    {
        switch (ex)
        {
            case OperationCanceledException when cancellationToken.IsCancellationRequested:
                return ex;
            case OperationCanceledException:
                return new TimeoutException("通信超时：PLC 未在规定时间内响应，请检查网络与 PLC 侧 SLMP/MC 协议设置。原始：" + ex.Message);
            case TimeoutException:
                return new InvalidOperationException("连接/通信超时：无法在规定时间内与 PLC 通信，请核对 IP、端口、网线及 PLC 的 MC 协议允许设置。原始：" + ex.Message);
            case SocketException se:
                return new InvalidOperationException($"网络连接失败（{se.SocketErrorCode}）：连接被拒绝或不可达，请确认 PLC 已上电、IP/端口正确且本机与 PLC 处于同一网段。");
            case McProtocolException mp:
                return new InvalidOperationException($"PLC 返回错误码 0x{mp.ErrorCode:X4}：{mp.Message}（请对照 MC 协议错误码表，检查设备地址、数据类型或 CPU 运行状态）。");
            case DeviceAddressException:
                return new InvalidOperationException($"设备地址格式不正确：{ex.Message}（示例：D100、M100、X0）。");
            case RecivePacketException:
                return new InvalidOperationException($"收到的响应报文异常：{ex.Message}（帧类型 / 编码与 PLC 设置不一致时可能出现，请核对 3E/4E、Binary/ASCII）。");
            case PlcDuplicationException:
                return new InvalidOperationException("PLC 端检测到重复连接：该 PLC 可能已被另一主站占用，或仅允许一个 MC 连接。");
            case InvalidOperationException:
                return ex;
            default:
                return new InvalidOperationException($"通信失败：{ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _client?.Dispose();
        }
        catch
        {
            // 释放异常忽略
        }

        _client = null;
        _gate.Dispose();
    }
}
