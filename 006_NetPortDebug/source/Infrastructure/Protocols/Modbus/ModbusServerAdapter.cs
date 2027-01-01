using System.Net;
using FluentModbus;

namespace NetPortDebug.Infrastructure.Protocols.Modbus;

/// <summary>
/// Modbus TCP 从站模拟适配器：唯一引用 FluentModbus 的位置之一。
/// 封装监听启停、缓冲区写入与访问计数；事件回调通过 <see cref="Changed"/> 通知上层投递到界面。
/// </summary>
public sealed class ModbusServerAdapter : IDisposable
{
    private ModbusTcpServer? _server;
    private bool _disposed;

    /// <summary>从站是否正在监听。</summary>
    public bool IsRunning => _server is not null;

    /// <summary>当前 TCP 连接数。</summary>
    public int ConnectionCount => _server?.ConnectionCount ?? 0;

    /// <summary>已记录的写入请求次数（寄存器/线圈变更事件计数）。</summary>
    public int WriteRequestCount { get; private set; }

    /// <summary>最近一次访问摘要。</summary>
    public string LastAccessSummary { get; private set; } = "暂无访问";

    /// <summary>计数器/摘要变化时触发（可能来自库内部线程）。</summary>
    public event Action? Changed;

    /// <summary>启动监听。</summary>
    public void Start(int port, byte unitId)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        StopInternal();

        if (port is < 1 or > 65535)
        {
            throw new InvalidOperationException("监听端口必须在 1–65535 之间。");
        }

        var server = new ModbusTcpServer();
        server.AddUnit(unitId);
        server.EnableRaisingEvents = true;
        server.RegistersChanged += OnRegistersChanged;
        server.CoilsChanged += OnCoilsChanged;
        try
        {
            server.Start(new IPEndPoint(IPAddress.Any, port));
        }
        catch (Exception ex)
        {
            server.RegistersChanged -= OnRegistersChanged;
            server.CoilsChanged -= OnCoilsChanged;
            server.Dispose();
            throw new InvalidOperationException($"启动从站监听失败：{ex.Message}。请检查端口 {port} 是否被占用、是否有足够权限。");
        }

        _server = server;
        WriteRequestCount = 0;
        LastAccessSummary = "监听中，等待主站访问";
    }

    /// <summary>停止监听并释放端口。</summary>
    public void Stop() => StopInternal();

    /// <summary>向保持寄存器写入大端字节序列（地址以寄存器为单位）。</summary>
    public void WriteHoldingRegisters(byte unitId, ushort address, byte[] data)
    {
        ModbusTcpServer? server = _server;
        if (server is null)
        {
            throw new InvalidOperationException("从站尚未启动。");
        }

        lock (server.Lock)
        {
            Span<byte> buffer = server.GetHoldingRegisterBuffer(unitId);
            int start = address * 2;
            for (int i = 0; i < data.Length && start + i < buffer.Length; i++)
            {
                buffer[start + i] = data[i];
            }
        }
    }

    /// <summary>向线圈区写入布尔序列（地址以线圈为单位，打包位存储）。</summary>
    public void WriteCoils(byte unitId, ushort address, bool[] values)
    {
        ModbusTcpServer? server = _server;
        if (server is null)
        {
            throw new InvalidOperationException("从站尚未启动。");
        }

        lock (server.Lock)
        {
            Span<byte> buffer = server.GetCoilBuffer(unitId);
            for (int i = 0; i < values.Length; i++)
            {
                int absolute = address + i;
                int byteIndex = absolute / 8;
                int bitIndex = absolute % 8;
                if (byteIndex >= buffer.Length)
                {
                    break;
                }

                if (values[i])
                {
                    buffer[byteIndex] |= (byte)(1 << bitIndex);
                }
                else
                {
                    buffer[byteIndex] &= (byte)~(1 << bitIndex);
                }
            }
        }
    }

    /// <summary>当前从站单元的保持寄存器容量（寄存器个数，未启动时为 0）。</summary>
    public int GetHoldingRegisterCount(byte unitId)
    {
        ModbusTcpServer? server = _server;
        if (server is null)
        {
            return 0;
        }

        lock (server.Lock)
        {
            return server.GetHoldingRegisterBuffer(unitId).Length / 2;
        }
    }

    /// <summary>读取从站保持寄存器当前值（大端字序，地址以寄存器为单位）。</summary>
    public ushort[] ReadHoldingRegisters(byte unitId, int startAddress, int count)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = server.GetHoldingRegisterBuffer(unitId);
            int total = buffer.Length / 2;
            var result = new ushort[count];
            for (int i = 0; i < count; i++)
            {
                int addr = startAddress + i;
                if (addr < 0 || addr >= total)
                {
                    continue;
                }

                result[i] = (ushort)((buffer[addr * 2] << 8) | buffer[addr * 2 + 1]);
            }

            return result;
        }
    }

    /// <summary>写入单个保持寄存器（地址以寄存器为单位），写回后主站读取即可看到新值。</summary>
    public void WriteHoldingRegister(byte unitId, int address, ushort value)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = server.GetHoldingRegisterBuffer(unitId);
            int total = buffer.Length / 2;
            if (address < 0 || address >= total)
            {
                throw new InvalidOperationException($"寄存器地址 {address} 超出从站范围（0–{total - 1}）。");
            }

            buffer[address * 2] = (byte)(value >> 8);
            buffer[address * 2 + 1] = (byte)(value & 0xFF);
        }
    }

    /// <summary>向保持寄存器填充递增测试值（0、1、2…，按寄存器递增）。</summary>
    public void FillHoldingRamp(byte unitId, int registerCount)
    {
        ModbusTcpServer? server = _server;
        if (server is null)
        {
            throw new InvalidOperationException("从站尚未启动。");
        }

        lock (server.Lock)
        {
            Span<byte> buffer = server.GetHoldingRegisterBuffer(unitId);
            for (int i = 0; i < registerCount; i++)
            {
                int offset = i * 2;
                if (offset + 1 >= buffer.Length)
                {
                    break;
                }

                ushort value = (ushort)(i % 65535);
                buffer[offset] = (byte)(value >> 8);
                buffer[offset + 1] = (byte)(value & 0xFF);
            }
        }
    }

    private void OnRegistersChanged(object? sender, RegistersChangedEventArgs e)
    {
        WriteRequestCount++;
        LastAccessSummary = $"保持寄存器 {e.Registers.Length} 个地址被写入（Unit {e.UnitIdentifier}）";
        Changed?.Invoke();
    }

    private void OnCoilsChanged(object? sender, CoilsChangedEventArgs e)
    {
        WriteRequestCount++;
        LastAccessSummary = $"线圈 {e.Coils.Length} 个地址被写入（Unit {e.UnitIdentifier}）";
        Changed?.Invoke();
    }

    private void StopInternal()
    {
        ModbusTcpServer? server = _server;
        _server = null;
        if (server is null)
        {
            return;
        }

        server.RegistersChanged -= OnRegistersChanged;
        server.CoilsChanged -= OnCoilsChanged;
        try
        {
            server.Stop();
        }
        catch
        {
            // 停止异常忽略
        }

        server.Dispose();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        StopInternal();
    }
}
