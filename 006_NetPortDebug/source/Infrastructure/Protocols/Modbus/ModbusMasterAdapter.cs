using System.IO;
using System.Net.Sockets;
using FluentModbus;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Modbus;

namespace NetPortDebug.Infrastructure.Protocols.Modbus;

/// <summary>
/// Modbus TCP 主站适配器：唯一引用 FluentModbus 的位置之一。
/// 向上层暴露解耦后的读写接口；同一连接上的请求通过 <see cref="SemaphoreSlim"/> 串行化，
/// 库异常统一翻译为中文可读信息（原因 + 修复建议）。
/// </summary>
public sealed class ModbusMasterAdapter : IModbusMasterService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ModbusTcpClient? _client;
    private int _timeoutMs = 1000;
    private bool _disposed;

    /// <summary>当前是否已连接。</summary>
    public bool IsConnected => _client?.IsConnected == true;

    /// <summary>远端端点（用于日志与帧记录）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>建立 TCP 连接。</summary>
    public async Task ConnectAsync(string host, int port, byte unitId, int timeoutMs, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("请输入从站 IP 地址或主机名。");
        }

        if (port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须在 1–65535 之间。");
        }

        _timeoutMs = timeoutMs is >= 50 and <= 60000 ? timeoutMs : 1000;

        string trimmedHost = host.Trim();
        string endpoint = port == 502 ? trimmedHost : $"{trimmedHost}:{port}";

        var client = new ModbusTcpClient
        {
            ConnectTimeout = _timeoutMs,
            ReadTimeout = _timeoutMs,
            WriteTimeout = _timeoutMs
        };

        try
        {
            await Task.Run(() => client.Connect(endpoint), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            client.Dispose();
            throw Translate(ex, $"连接 {endpoint}（Unit ID {unitId}）", cancellationToken);
        }

        ModbusTcpClient? previous = _client;
        _client = client;
        RemoteEndpoint = endpoint;
        try
        {
            previous?.Disconnect();
            previous?.Dispose();
        }
        catch
        {
            // 旧连接释放异常忽略
        }
    }

    /// <summary>断开连接并释放库实例。</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        ModbusTcpClient? client = _client;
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
                client.Disconnect();
            }
            catch
            {
                // 断开异常忽略
            }

            client.Dispose();
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>01 读线圈，返回打包位（每字节 8 个线圈，位 0 为首个线圈）。</summary>
    public Task<byte[]> ReadCoilsAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken)
        => ExecuteAsync(async c => (await c.ReadCoilsAsync(unitId, address, count, cancellationToken).ConfigureAwait(false)).ToArray(), cancellationToken);

    /// <summary>02 读离散输入，返回打包位。</summary>
    public Task<byte[]> ReadDiscreteInputsAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken)
        => ExecuteAsync(async c => (await c.ReadDiscreteInputsAsync(unitId, address, count, cancellationToken).ConfigureAwait(false)).ToArray(), cancellationToken);

    /// <summary>03 读保持寄存器，返回大端原始字节（每寄存器 2 字节）。</summary>
    public Task<byte[]> ReadHoldingRegistersAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken)
        => ExecuteAsync(async c => (await c.ReadHoldingRegistersAsync(unitId, address, count, cancellationToken).ConfigureAwait(false)).ToArray(), cancellationToken);

    /// <summary>04 读输入寄存器，返回大端原始字节。</summary>
    public Task<byte[]> ReadInputRegistersAsync(byte unitId, ushort address, ushort count, CancellationToken cancellationToken)
        => ExecuteAsync(async c => (await c.ReadInputRegistersAsync(unitId, address, count, cancellationToken).ConfigureAwait(false)).ToArray(), cancellationToken);

    /// <summary>05 写单线圈。</summary>
    public Task WriteSingleCoilAsync(byte unitId, ushort address, bool value, CancellationToken cancellationToken)
        => ExecuteAsync(async c => await c.WriteSingleCoilAsync(unitId, address, value, cancellationToken).ConfigureAwait(false), cancellationToken);

    /// <summary>06 写单寄存器（入参为大端 2 字节；库 byte[] 重载按小端解析，故换算为寄存器数值后用 UInt16 重载写入）。</summary>
    public Task WriteSingleRegisterAsync(byte unitId, ushort address, byte[] value, CancellationToken cancellationToken)
    {
        if (value.Length < 2)
        {
            throw new ArgumentException("单寄存器写入需要 2 字节数据。", nameof(value));
        }

        ushort registerValue = (ushort)((value[0] << 8) | value[1]);
        return ExecuteAsync(async c => await c.WriteSingleRegisterAsync(unitId, address, registerValue, cancellationToken).ConfigureAwait(false), cancellationToken);
    }

    /// <summary>0F 写多线圈。</summary>
    public Task WriteMultipleCoilsAsync(byte unitId, ushort address, bool[] values, CancellationToken cancellationToken)
        => ExecuteAsync(async c => await c.WriteMultipleCoilsAsync(unitId, address, values, cancellationToken).ConfigureAwait(false), cancellationToken);

    /// <summary>10 写多寄存器（入参为大端字节序列；库按小端解析每个寄存器，故逐寄存器交换字节后传入）。</summary>
    public Task WriteMultipleRegistersAsync(byte unitId, ushort address, byte[] data, CancellationToken cancellationToken)
    {
        if (data.Length < 2 || data.Length % 2 != 0)
        {
            throw new ArgumentException("写多寄存器数据须为偶数个字节（每寄存器 2 字节）。", nameof(data));
        }

        byte[] swapped = new byte[data.Length];
        for (int i = 0; i < data.Length; i += 2)
        {
            swapped[i] = data[i + 1];
            swapped[i + 1] = data[i];
        }

        return ExecuteAsync(async c => await c.WriteMultipleRegistersAsync(unitId, address, swapped, cancellationToken).ConfigureAwait(false), cancellationToken);
    }

    private async Task<T> ExecuteAsync<T>(Func<ModbusTcpClient, Task<T>> action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ModbusTcpClient? client = _client;
        if (client is null)
        {
            throw new InvalidOperationException("当前未与 Modbus 从站建立连接。");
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
            throw Translate(ex, "请求从站", cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ExecuteAsync(Func<ModbusTcpClient, Task> action, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ModbusTcpClient? client = _client;
        if (client is null)
        {
            throw new InvalidOperationException("当前未与 Modbus 从站建立连接。");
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
            throw Translate(ex, "请求从站", cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static Exception Translate(Exception ex, string action, CancellationToken cancellationToken)
    {
        switch (ex)
        {
            case OperationCanceledException when cancellationToken.IsCancellationRequested:
                return ex;
            case OperationCanceledException:
            case TimeoutException:
                return new TimeoutException($"{action}超时：从站未在规定时间内响应，请检查网络、从站是否在线，或适当延长超时时间。");
            case ModbusException mb:
                return new InvalidOperationException($"{action}失败：从站返回协议异常（代码 {(int)mb.ExceptionCode}）。{ExplainCode(mb.ExceptionCode)}");
            case SocketException se:
                return new InvalidOperationException($"{action}失败：网络连接异常（{se.SocketErrorCode}）。请确认 IP/端口正确、本机与从站处于同一网段，且从站已上电并监听 502 端口。");
            case IOException:
                return new InvalidOperationException($"{action}失败：连接已被对端关闭或网络中断（{ex.Message}）。请检查从站状态后重新连接。");
            case InvalidOperationException:
                return ex;
            default:
                return new InvalidOperationException($"{action}失败：{ex.Message}");
        }
    }

    private static string ExplainCode(ModbusExceptionCode code) => code switch
    {
        ModbusExceptionCode.IllegalFunction => "从站不支持该功能码，请核对设备协议。",
        ModbusExceptionCode.IllegalDataAddress => "访问地址超出从站缓冲区范围，请核对起始地址与数量。",
        ModbusExceptionCode.IllegalDataValue => "数据值或数量不合法，请核对写入格式、取值范围与字节序。",
        ModbusExceptionCode.ServerDeviceFailure => "从站设备内部故障，请检查从站硬件与运行状态。",
        ModbusExceptionCode.Acknowledge => "从站已确认但需较长处理时间，请稍后重试。",
        ModbusExceptionCode.ServerDeviceBusy => "从站忙，请稍后重试。",
        ModbusExceptionCode.MemoryParityError => "从站存储区奇偶校验错误，请重新读取或检查设备。",
        ModbusExceptionCode.GatewayPathUnavailable => "网关路径不可用，请检查网关配置。",
        ModbusExceptionCode.GatewayTargetDeviceFailedToRespond => "网关后端目标设备无响应，请检查下游设备链路。",
        _ => "请对照 Modbus 异常码表排查。"
    };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _client?.Disconnect();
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
