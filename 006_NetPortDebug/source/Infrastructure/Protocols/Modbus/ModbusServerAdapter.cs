using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using FluentModbus;

namespace NetPortDebug.Infrastructure.Protocols.Modbus;

/// <summary>已连接的主站客户端信息：对端地址与连接时间。</summary>
public sealed record ModbusServerClientInfo(string RemoteEndpoint, DateTime ConnectedAt);

/// <summary>
/// Modbus TCP 从站模拟适配器：唯一引用 FluentModbus 的位置之一。
/// 封装监听启停、缓冲区写入与访问计数；事件回调通过 <see cref="Changed"/> 通知上层投递到界面。
/// </summary>
public sealed class ModbusServerAdapter : IDisposable
{
    private ModbusTcpServer? _server;
    private TrackingTcpClientProvider? _provider;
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
        TrackingTcpClientProvider? provider = null;
        try
        {
            // 使用自带连接跟踪的 TCP 客户端提供器，库本身只暴露 ConnectionCount，不暴露对端地址。
            provider = new TrackingTcpClientProvider(new IPEndPoint(IPAddress.Any, port));
            server.Start(provider, leaveOpen: true);
        }
        catch (Exception ex)
        {
            server.RegistersChanged -= OnRegistersChanged;
            server.CoilsChanged -= OnCoilsChanged;
            try
            {
                provider?.Dispose();
            }
            catch
            {
                // 忽略
            }

            server.Dispose();
            throw new InvalidOperationException($"启动从站监听失败：{ex.Message}。请检查端口 {port} 是否被占用、是否有足够权限。");
        }

        _provider = provider;
        _server = server;
        WriteRequestCount = 0;
        LastAccessSummary = "监听中，等待主站访问";
    }

    /// <summary>停止监听并释放端口。</summary>
    public void Stop() => StopInternal();

    /// <summary>当前已连接的主站客户端快照（对端地址 + 连接时间，按连接先后排序）。</summary>
    public IReadOnlyList<ModbusServerClientInfo> GetConnectedClients()
    {
        TrackingTcpClientProvider? provider = _provider;
        return provider is null ? Array.Empty<ModbusServerClientInfo>() : provider.Snapshot();
    }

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

    /// <summary>某数据区的容量（地址个数，位区按位计；未启动时为 0）。</summary>
    public int GetAreaCapacity(ModbusArea area, byte unitId)
    {
        ModbusTcpServer? server = _server;
        if (server is null)
        {
            return 0;
        }

        lock (server.Lock)
        {
            return area switch
            {
                ModbusArea.Coil => server.GetCoilBuffer(unitId).Length * 8,
                ModbusArea.DiscreteInput => server.GetDiscreteInputBuffer(unitId).Length * 8,
                ModbusArea.InputRegister => server.GetInputRegisterBuffer(unitId).Length / 2,
                _ => server.GetHoldingRegisterBuffer(unitId).Length / 2
            };
        }
    }

    /// <summary>读取寄存器区（保持寄存器 / 输入寄存器）当前值，大端字序。</summary>
    public ushort[] ReadRegisters(ModbusArea area, byte unitId, int startAddress, int count)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = area == ModbusArea.InputRegister
                ? server.GetInputRegisterBuffer(unitId)
                : server.GetHoldingRegisterBuffer(unitId);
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

    /// <summary>读取位区（线圈 / 离散输入）当前值。</summary>
    public bool[] ReadBits(ModbusArea area, byte unitId, int startAddress, int count)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = area == ModbusArea.Coil
                ? server.GetCoilBuffer(unitId)
                : server.GetDiscreteInputBuffer(unitId);
            int totalBits = buffer.Length * 8;
            var result = new bool[count];
            for (int i = 0; i < count; i++)
            {
                int addr = startAddress + i;
                if (addr < 0 || addr >= totalBits)
                {
                    continue;
                }

                result[i] = (buffer[addr / 8] & (1 << (addr % 8))) != 0;
            }

            return result;
        }
    }

    /// <summary>写入寄存器区指定地址（保持寄存器对主站可写；输入寄存器为本地模拟修改）。</summary>
    public void WriteRegisterValue(ModbusArea area, byte unitId, int address, ushort value)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = area == ModbusArea.InputRegister
                ? server.GetInputRegisterBuffer(unitId)
                : server.GetHoldingRegisterBuffer(unitId);
            int total = buffer.Length / 2;
            if (address < 0 || address >= total)
            {
                throw new InvalidOperationException($"寄存器地址 {address} 超出从站范围（0–{total - 1}）。");
            }

            buffer[address * 2] = (byte)(value >> 8);
            buffer[address * 2 + 1] = (byte)(value & 0xFF);
        }
    }

    /// <summary>写入位区指定地址（线圈对主站可写；离散输入为本地模拟修改）。</summary>
    public void WriteBitValue(ModbusArea area, byte unitId, int address, bool value)
    {
        ModbusTcpServer? server = _server ?? throw new InvalidOperationException("从站尚未启动。");
        lock (server.Lock)
        {
            Span<byte> buffer = area == ModbusArea.Coil
                ? server.GetCoilBuffer(unitId)
                : server.GetDiscreteInputBuffer(unitId);
            int totalBits = buffer.Length * 8;
            if (address < 0 || address >= totalBits)
            {
                throw new InvalidOperationException($"位地址 {address} 超出从站范围（0–{totalBits - 1}）。");
            }

            int byteIndex = address / 8;
            int bitIndex = address % 8;
            if (value)
            {
                buffer[byteIndex] |= (byte)(1 << bitIndex);
            }
            else
            {
                buffer[byteIndex] &= (byte)~(1 << bitIndex);
            }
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
        TrackingTcpClientProvider? provider = _provider;
        _server = null;
        _provider = null;
        if (server is null)
        {
            try
            {
                provider?.Dispose();
            }
            catch
            {
                // 忽略
            }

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
        try
        {
            provider?.Dispose();
        }
        catch
        {
            // 忽略
        }
    }

    /// <summary>
    /// 自带连接跟踪的 TCP 提供器：记录每个被接受客户端的对端地址与连接时间，供界面显示连接列表。
    /// 连接是否已断开通过套接字可读且无数据（对端关闭）判定并自动剔除。
    /// </summary>
    private sealed class TrackingTcpClientProvider : ITcpClientProvider
    {
        private readonly TcpListener _listener;
        private readonly ConcurrentDictionary<TcpClient, ClientEntry> _clients = new();

        public TrackingTcpClientProvider(IPEndPoint endpoint)
        {
            _listener = new TcpListener(endpoint);
            _listener.Start();
        }

        public async Task<TcpClient> AcceptTcpClientAsync()
        {
            TcpClient client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
            string remote;
            try
            {
                remote = client.Client.RemoteEndPoint?.ToString() ?? "未知客户端";
            }
            catch
            {
                remote = "未知客户端";
            }

            _clients[client] = new ClientEntry(remote, DateTime.Now);
            return client;
        }

        public IReadOnlyList<ModbusServerClientInfo> Snapshot()
        {
            PruneClosed();
            return _clients.Values
                .OrderBy(c => c.ConnectedAt)
                .Select(c => new ModbusServerClientInfo(c.RemoteEndpoint, c.ConnectedAt))
                .ToList();
        }

        private void PruneClosed()
        {
            foreach (KeyValuePair<TcpClient, ClientEntry> pair in _clients.ToArray())
            {
                if (!IsClosed(pair.Key))
                {
                    continue;
                }

                if (_clients.TryRemove(pair.Key, out _))
                {
                    try
                    {
                        pair.Key.Dispose();
                    }
                    catch
                    {
                        // 忽略
                    }
                }
            }
        }

        private static bool IsClosed(TcpClient client)
        {
            try
            {
                Socket socket = client.Client;
                if (!client.Connected)
                {
                    return true;
                }

                // Poll 返回 true 且可读字节为 0 表示对端已关闭连接（FIN）
                return socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0;
            }
            catch
            {
                return true;
            }
        }

        public void Dispose()
        {
            try
            {
                _listener.Stop();
            }
            catch
            {
                // 忽略
            }

            foreach (TcpClient client in _clients.Keys.ToArray())
            {
                try
                {
                    client.Dispose();
                }
                catch
                {
                    // 忽略
                }
            }

            _clients.Clear();
        }

        private sealed record ClientEntry(string RemoteEndpoint, DateTime ConnectedAt);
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
