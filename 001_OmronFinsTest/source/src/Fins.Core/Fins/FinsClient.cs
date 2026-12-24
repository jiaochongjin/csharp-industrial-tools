using POmronFinsTCP.Net;

namespace Fins.Core.Fins;

/// <summary>
/// 欧姆龙 FINS 客户端（FINS/TCP）。
/// 协议收发完全交给开源库 <c>POmronFinsTCP.Net</c>（MIT，github.com/ping9719/OmronFinsTCP.Net），
/// 本类只做三件事：把异常/返回值统一成 FinsException、给同步阻塞调用加超时、把区域枚举映射成库的 PlcMemory。
/// 单实例内部串行化，可被多个线程/后台任务同时调用。
/// </summary>
public sealed class FinsClient : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private EtherNetPLC? _plc;
    private bool _disposed;

    public FinsClient(FinsOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public FinsOptions Options { get; }

    public bool IsConnected { get; private set; }

    /// <summary>握手后 PLC 分配给本机的节点号（SA1）。</summary>
    public byte AssignedNode => _plc?.PcNode ?? 0;

    /// <summary>握手时 PLC 回给自己的节点号（DA1），库用它当目标节点。</summary>
    public byte PlcNode => _plc?.PlcNode ?? 0;

    /// <summary>命令帧里实际使用的源节点。</summary>
    public byte SourceNodeInUse => AssignedNode;

    public event EventHandler<string>? Trace;

    #region 连接管理

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            CloseTransport();

            if (Options.Transport != FinsTransport.Tcp)
            {
                throw new FinsException("开源库 POmronFinsTCP.Net 只实现 FINS/TCP，请把协议改为 TCP 再连接。");
            }

            var plc = new EtherNetPLC();
            short result;
            try
            {
                result = await InvokeAsync(
                    () => plc.Link(Options.Host, Options.Port, (short)Options.TimeoutMs),
                    Options.TimeoutMs + 2000,
                    ct,
                    plc).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                TryClose(plc);
                if (ex is FinsException)
                {
                    throw;
                }
                throw new FinsException($"连接 {Options.Host}:{Options.Port} 失败：{ex.Message}", ex);
            }

            if (result != 0)
            {
                TryClose(plc);
                throw new FinsException(
                    $"连接 {Options.Host}:{Options.Port} 失败（库返回 {result}）：" +
                    "请确认 IP/端口 9600、PLC 已开放 FINS/TCP、能 ping 通该地址。");
            }

            _plc = plc;
            IsConnected = true;
            Trace?.Invoke(this, $"开源库 POmronFinsTCP.Net 连接成功：本机节点 {plc.PcNode}，PLC 节点 {plc.PlcNode}。");
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Disconnect()
    {
        CloseTransport();
        Trace?.Invoke(this, "已断开 FINS 连接。");
    }

    /// <summary>等待当前读写结束后再断开，避免与正在进行的 Connect/Read/Write 竞争。</summary>
    public async Task DisconnectAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            CloseTransport();
        }
        finally
        {
            _gate.Release();
        }

        Trace?.Invoke(this, "已断开 FINS 连接。");
    }

    private void CloseTransport()
    {
        IsConnected = false;
        var plc = _plc;
        _plc = null;
        TryClose(plc);
    }

    private static void TryClose(EtherNetPLC? plc)
    {
        if (plc is null)
        {
            return;
        }

        try
        {
            plc.Close();
        }
        catch
        {
            // 关闭阶段的异常忽略
        }

        // 开源库的 Close() 在 stream 为 null 时直接抛异常，不会关闭底层 TcpClient；
        // 这里兜底把底层 socket 也关掉，避免超时/失败的连接在后台残留并占用 PLC 连接数。
        try
        {
            const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var type = typeof(EtherNetPLC);
            if (type.GetField("stream", Flags)?.GetValue(plc) is System.IO.Stream stream)
            {
                stream.Dispose();
            }

            if (type.GetField("client", Flags)?.GetValue(plc) is System.Net.Sockets.TcpClient client)
            {
                client.Close();
                client.Dispose();
            }
        }
        catch
        {
            // 底层 socket 已关闭时忽略
        }
    }

    private EtherNetPLC RequirePlc()
    {
        var plc = _plc;
        if (plc is null || !IsConnected)
        {
            throw new FinsException("尚未连接 PLC，请先连接。");
        }

        return plc;
    }

    #endregion

    #region 存储区读写

    /// <summary>按字读（1..999 字）。</summary>
    public async Task<ushort[]> ReadWordsAsync(FinsMemoryArea area, int wordAddress, int count, CancellationToken ct = default)
    {
        if (count <= 0 || count > 999)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "字读取数量必须在 1..999 之间。");
        }

        var memory = MapMemory(area);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // 必须在锁内取连接：等待期间可能已断线重连，不能拿旧 plc 去读
            var plc = RequirePlc();
            short[]? data = null;

            short result = await InvokeAsync(
                () =>
                {
                    short rc = plc.ReadWords(memory, (short)wordAddress, (short)count, out var words);
                    data = words;
                    return rc;
                },
                Options.TimeoutMs,
                ct,
                plc).ConfigureAwait(false);

            if (result != 0 || data is null)
            {
                throw Fail("读字", area, wordAddress, count, result);
            }

            var values = new ushort[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = unchecked((ushort)data[i]);
            }

            return values;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 按位读（bitPosition 0..15）。位访问统一走「读整字再取位」：
    /// 开源库的位读写走 0x02/0x31 这类位区代码，各家 PLC 解释不一致，用字读更稳。
    /// </summary>
    public async Task<bool[]> ReadBitsAsync(FinsMemoryArea area, int wordAddress, int bitPosition, int count, CancellationToken ct = default)
    {
        if (bitPosition < 0 || bitPosition > 15)
        {
            throw new ArgumentOutOfRangeException(nameof(bitPosition), "位号必须在 0..15 之间。");
        }

        if (count <= 0 || count > 1998)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "位读取数量必须在 1..1998 之间。");
        }

        int firstBit = bitPosition;
        int lastBit = bitPosition + count - 1;
        int wordCount = (lastBit / 16) + 1;
        var words = await ReadWordsAsync(area, wordAddress, wordCount, ct).ConfigureAwait(false);

        var bits = new bool[count];
        for (int i = 0; i < count; i++)
        {
            int absolute = firstBit + i;
            int index = absolute / 16;
            int offset = absolute % 16;
            bits[i] = index < words.Length && ((words[index] >> offset) & 1) == 1;
        }

        return bits;
    }

    /// <summary>按字写。</summary>
    public async Task WriteWordsAsync(FinsMemoryArea area, int wordAddress, IReadOnlyList<ushort> words, CancellationToken ct = default)
    {
        if (words.Count == 0 || words.Count > 999)
        {
            throw new ArgumentOutOfRangeException(nameof(words), "字写入数量必须在 1..999 之间。");
        }

        var memory = MapMemory(area);
        var data = new short[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            data[i] = unchecked((short)words[i]);
        }

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var plc = RequirePlc();

            short result = await InvokeAsync(
                () => plc.WriteWords(memory, (short)wordAddress, (short)data.Length, data),
                Options.TimeoutMs,
                ct,
                plc).ConfigureAwait(false);

            if (result != 0)
            {
                throw Fail("写字", area, wordAddress, data.Length, result);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 按位写。同样走「读整字 → 改位 → 写回」，避免依赖位区代码。
    /// 注意：这是读改写，不是原子的；只适合点按钮这类同一个字由上位机独占的场合。
    /// </summary>
    public async Task WriteBitAsync(FinsMemoryArea area, int wordAddress, int bitPosition, bool value, CancellationToken ct = default)
    {
        if (bitPosition < 0 || bitPosition > 15)
        {
            throw new ArgumentOutOfRangeException(nameof(bitPosition), "位号必须在 0..15 之间。");
        }

        var current = await ReadWordsAsync(area, wordAddress, 1, ct).ConfigureAwait(false);
        ushort word = current[0];
        ushort mask = (ushort)(1 << bitPosition);
        ushort updated = value ? (ushort)(word | mask) : (ushort)(word & ~mask);

        if (updated == word)
        {
            return;
        }

        await WriteWordsAsync(area, wordAddress, new[] { updated }, ct).ConfigureAwait(false);
    }

    #endregion

    #region 内部工具

    private static PlcMemory MapMemory(FinsMemoryArea area) => area switch
    {
        FinsMemoryArea.Cio => PlcMemory.CIO,
        FinsMemoryArea.Work => PlcMemory.WR,
        FinsMemoryArea.Holding => PlcMemory.HR,
        FinsMemoryArea.Auxiliary => PlcMemory.AR,
        FinsMemoryArea.Dm => PlcMemory.DM,
        _ => throw new FinsException("开源库只支持 CIO / W / H / A / D 五个区，EM 扩展区请改用 D 区或换用别的客户端。")
    };

    private FinsException Fail(string action, FinsMemoryArea area, int wordAddress, int count, short code) =>
        new($"{action}失败：{area.ToDisplayName()} 字地址 {wordAddress}（{count} 字），库返回 {code}。" +
            "常见原因：区域或地址在 PLC 里不存在、%M 实际落在别的区、PLC 拒绝该命令。");

    /// <summary>
    /// 库是同步阻塞调用（内部 Read 没有超时），这里统一放到线程池并加超时；
    /// 一旦超时就把连接关掉，让阻塞的 Read 立刻返回，避免界面卡死。
    /// </summary>
    private async Task<T> InvokeAsync<T>(Func<T> call, int timeoutMs, CancellationToken ct, EtherNetPLC? connection = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var task = Task.Run(call, CancellationToken.None);
        var finished = await Task.WhenAny(task, Task.Delay(Math.Max(timeoutMs, 200), cts.Token)).ConfigureAwait(false);

        if (finished != task)
        {
            cts.Cancel();
            // 只关闭本次调用使用的连接；连接握手超时也要把本地 plc 关掉，避免后台残留连接占满 PLC 连接数
            var target = connection ?? _plc;
            if (target is not null)
            {
                if (ReferenceEquals(_plc, target))
                {
                    CloseTransport();
                }
                else
                {
                    TryClose(target);
                }
            }

            ct.ThrowIfCancellationRequested();
            throw new FinsException($"FINS 调用超时（{timeoutMs} ms），已断开连接。");
        }

        cts.Cancel();
        return await task.ConfigureAwait(false);
    }

    #endregion

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CloseTransport();
        _gate.Dispose();
    }
}
