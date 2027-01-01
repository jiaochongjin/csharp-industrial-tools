using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.ViewModels;

public enum GenericDebugMode
{
    TcpClient,
    TcpServer,
    Udp
}

/// <summary>TCP 服务器已连接客户端行：远端 IP:端口、连接时间、收发字节与最近活动。</summary>
public sealed partial class ServerClientRow : ObservableObject
{
    public ServerClientRow(string remoteEndpoint, DateTime connectedAt)
    {
        RemoteEndpoint = remoteEndpoint;
        ConnectedAt = connectedAt;
        ConnectedAtText = connectedAt.ToString("HH:mm:ss");
    }

    public string RemoteEndpoint { get; }

    public DateTime ConnectedAt { get; }

    public string ConnectedAtText { get; }

    [ObservableProperty]
    private string _rxBytesText = "0 B";

    [ObservableProperty]
    private string _txBytesText = "0 B";

    [ObservableProperty]
    private string _lastActivityText = "—";

    [ObservableProperty]
    private bool _isSendTarget;

    public string SendTargetBadge => IsSendTarget ? "● 定向目标" : string.Empty;

    partial void OnIsSendTargetChanged(bool value) => OnPropertyChanged(nameof(SendTargetBadge));
}

/// <summary>TCP 服务器发送目标选项：广播（全部客户端）或某个已连接客户端。</summary>
public sealed class SendTargetOption
{
    public SendTargetOption(string displayName, ServerClientRow? client)
    {
        DisplayName = displayName;
        Client = client;
    }

    public string DisplayName { get; }

    public ServerClientRow? Client { get; }

    public bool IsBroadcast => Client is null;
}

/// <summary>通用 TCP 客户端 / TCP 服务器 / UDP 收发调试。</summary>
public sealed partial class GenericDebugViewModel : ProtocolViewModelBase
{
    private sealed class ServerClientEntry
    {
        public ServerClientEntry(TcpClient client, string remote, ServerClientRow row)
        {
            Client = client;
            Remote = remote;
            Row = row;
        }

        public TcpClient Client { get; }

        public string Remote { get; }

        public ServerClientRow Row { get; }

        public long RxBytes { get; set; }

        public long TxBytes { get; set; }
    }

    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly Dictionary<TcpClient, ServerClientEntry> _serverClients = new();
    private readonly object _clientsLock = new();

    private TcpClient? _tcpClient;
    private NetworkStream? _clientStream;
    private string _clientRemote = string.Empty;
    private TcpListener? _listener;
    private UdpClient? _udp;
    private IPEndPoint? _udpTarget;
    private CancellationTokenSource? _sessionCts;
    private int _generation;

    public GenericDebugViewModel(IAppLogService log, IFrameLogService frames)
        : base("通用调试", log, frames)
    {
        Modes = new[]
        {
            new OptionItem<GenericDebugMode>("TCP 客户端（主动连接）", GenericDebugMode.TcpClient),
            new OptionItem<GenericDebugMode>("TCP 服务器（本地监听）", GenericDebugMode.TcpServer),
            new OptionItem<GenericDebugMode>("UDP 收发", GenericDebugMode.Udp)
        };
        _selectedMode = Modes[0];
        SendTargetOptions.Add(_broadcastSendTarget);
        _selectedSendTarget = _broadcastSendTarget;
    }

    public IReadOnlyList<OptionItem<GenericDebugMode>> Modes { get; }

    private readonly SendTargetOption _broadcastSendTarget = new("广播（全部客户端）", null);
    private bool _syncingSendTarget;

    /// <summary>TCP 服务器模式下的发送目标选择：广播（全部客户端）+ 当前已连接客户端（实时增删）。</summary>
    public ObservableCollection<SendTargetOption> SendTargetOptions { get; } = new();

    [ObservableProperty]
    private SendTargetOption? _selectedSendTarget;

    /// <summary>已连接客户端列表当前选中行（与发送目标双向联动）。</summary>
    [ObservableProperty]
    private ServerClientRow? _selectedServerClient;

    public bool IsTargetedSend => IsTcpServerMode && SelectedSendTarget?.Client is not null;

    public string SendTargetSummaryText => SelectedSendTarget?.Client is null
        ? "广播（全部客户端）"
        : $"定向 → {SelectedSendTarget.Client.RemoteEndpoint}";

    [ObservableProperty]
    private OptionItem<GenericDebugMode> _selectedMode;

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "8000";

    [ObservableProperty]
    private string _sendText = "01 02 03 04 05";

    [ObservableProperty]
    private bool _isHexSend = true;

    public ObservableCollection<TranscriptEntry> Transcript { get; } = new();

    /// <summary>TCP 服务器模式：当前已连接客户端列表（远端 IP:端口、连接时间、收发字节、最近活动）。</summary>
    public ObservableCollection<ServerClientRow> ServerClients { get; } = new();

    [ObservableProperty]
    private int _serverClientCount;

    public string ServerClientCountText => $"{ServerClientCount} 个客户端已连接";

    partial void OnServerClientCountChanged(int value) => OnPropertyChanged(nameof(ServerClientCountText));

    private static string FormatBytes(long bytes) => bytes < 1024 ? $"{bytes} B" : $"{bytes / 1024.0:0.0} KB";

    public bool IsTcpClientMode => SelectedMode.Value == GenericDebugMode.TcpClient;

    public bool IsTcpServerMode => SelectedMode.Value == GenericDebugMode.TcpServer;

    public bool IsUdpMode => SelectedMode.Value == GenericDebugMode.Udp;

    public string HostCaption => IsTcpServerMode ? "监听地址" : IsUdpMode ? "目标主机" : "远程主机";

    public string HostHint => IsTcpServerMode ? "0.0.0.0 或留空表示监听全部网卡" : "目标设备 IP 或主机名";

    partial void OnSelectedSendTargetChanged(SendTargetOption? value)
    {
        if (_syncingSendTarget)
        {
            return;
        }

        _syncingSendTarget = true;
        try
        {
            ServerClientRow? targetRow = value?.Client;
            foreach (ServerClientRow row in ServerClients)
            {
                row.IsSendTarget = ReferenceEquals(row, targetRow);
            }

            if (!ReferenceEquals(SelectedServerClient, targetRow))
            {
                SelectedServerClient = targetRow;
            }
        }
        finally
        {
            _syncingSendTarget = false;
        }

        OnPropertyChanged(nameof(IsTargetedSend));
        OnPropertyChanged(nameof(SendTargetSummaryText));
    }

    partial void OnSelectedServerClientChanged(ServerClientRow? value)
    {
        if (_syncingSendTarget)
        {
            return;
        }

        _syncingSendTarget = true;
        try
        {
            SendTargetOption option = value is null
                ? _broadcastSendTarget
                : SendTargetOptions.FirstOrDefault(o => ReferenceEquals(o.Client, value)) ?? _broadcastSendTarget;
            if (!ReferenceEquals(SelectedSendTarget, option))
            {
                SelectedSendTarget = option;
            }

            foreach (ServerClientRow row in ServerClients)
            {
                row.IsSendTarget = ReferenceEquals(row, value);
            }
        }
        finally
        {
            _syncingSendTarget = false;
        }

        OnPropertyChanged(nameof(IsTargetedSend));
        OnPropertyChanged(nameof(SendTargetSummaryText));
    }

    /// <summary>把发送目标锁定到指定客户端（供客户端列表行内「发送数据到该客户端」与选中行使用）。</summary>
    [RelayCommand]
    private void SendToClient(ServerClientRow? row)
    {
        if (row is null)
        {
            return;
        }

        SendTargetOption? option = SendTargetOptions.FirstOrDefault(o => ReferenceEquals(o.Client, row));
        if (option is null)
        {
            return;
        }

        SelectedSendTarget = option;
        SelectedServerClient = row;
    }

    private void RemoveSendTargetForRow(ServerClientRow row)
    {
        row.IsSendTarget = false;
        SendTargetOption? option = SendTargetOptions.FirstOrDefault(o => ReferenceEquals(o.Client, row));
        if (option is null)
        {
            return;
        }

        bool wasSelected = ReferenceEquals(SelectedSendTarget, option);
        if (wasSelected)
        {
            SelectedSendTarget = _broadcastSendTarget;
            SelectedServerClient = null;
        }

        SendTargetOptions.Remove(option);
        if (wasSelected)
        {
            string message = $"发送目标 {row.RemoteEndpoint} 已断开，已自动切换为广播（全部客户端）。";
            Warn(message);
            AddTranscript("-- " + message);
        }
    }

    private void NotifySendTargetState()
    {
        OnPropertyChanged(nameof(IsTargetedSend));
        OnPropertyChanged(nameof(SendTargetSummaryText));
    }
    public bool CanSend => IsConnected;

    partial void OnSelectedModeChanged(OptionItem<GenericDebugMode> value)
    {
        if (value is null)
        {
            return;
        }

        OnPropertyChanged(nameof(IsTcpClientMode));
        OnPropertyChanged(nameof(IsTcpServerMode));
        OnPropertyChanged(nameof(IsUdpMode));
        OnPropertyChanged(nameof(HostCaption));
        OnPropertyChanged(nameof(HostHint));
        NotifySendTargetState();
        if (value.Value == GenericDebugMode.TcpServer)
        {
            Host = "0.0.0.0";
            PortText = "8000";
        }
        else if (value.Value == GenericDebugMode.Udp)
        {
            Host = "192.168.1.10";
            PortText = "8000";
        }
        else
        {
            Host = "192.168.1.10";
            PortText = "8000";
        }
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        SendCommand.NotifyCanExecuteChanged();
    }

    protected override async Task ConnectCoreAsync()
    {
        int port = ParsePort(PortText);
        StopSession();
        _sessionCts = new CancellationTokenSource();
        int generation = ++_generation;
        CancellationToken token = _sessionCts.Token;

        switch (SelectedMode.Value)
        {
            case GenericDebugMode.TcpClient:
            {
                string host = Host.Trim();
                if (host.Length == 0)
                {
                    throw new ArgumentException("请输入远程主机地址。");
                }

                var client = new TcpClient();
                try
                {
                    using var timeout = new CancellationTokenSource(6000);
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, timeout.Token);
                    await client.ConnectAsync(host, port, linked.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    client.Dispose();
                    throw new TimeoutException($"连接 {host}:{port} 超时（6 秒）。");
                }
                catch
                {
                    client.Dispose();
                    throw;
                }

                _tcpClient = client;
                _clientStream = client.GetStream();
                _clientRemote = client.Client.RemoteEndPoint?.ToString() ?? $"{host}:{port}";
                AddTranscript($"-- 已连接 {_clientRemote}");
                SetState(ConnectionState.Connected, $"已连接 {_clientRemote}");
                _ = ClientReadLoopAsync(client, _clientStream, _clientRemote, generation, token);
                break;
            }

            case GenericDebugMode.TcpServer:
            {
                IPAddress bind = ParseBindAddress(Host);
                var listener = new TcpListener(bind, port);
                listener.Start();
                _listener = listener;
                string endpoint = $"{bind}:{port}";
                SetState(ConnectionState.Connected, $"监听中 {endpoint}，客户端 0 个");
                AddTranscript($"-- 开始监听 {endpoint}");
                _ = AcceptLoopAsync(listener, endpoint, generation, token);
                break;
            }

            case GenericDebugMode.Udp:
            {
                string host = Host.Trim();
                if (host.Length == 0)
                {
                    throw new ArgumentException("请输入目标主机地址。");
                }

                if (!IPAddress.TryParse(host, out IPAddress? remoteIp))
                {
                    IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, token);
                    remoteIp = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                        ?? throw new ArgumentException($"无法解析主机“{host}”的 IPv4 地址。");
                }

                var udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
                _udp = udp;
                _udpTarget = new IPEndPoint(remoteIp, port);
                string info = $"本地端口 {port} → 目标 {_udpTarget}";
                SetState(ConnectionState.Connected, "UDP 就绪 · " + info);
                AddTranscript($"-- UDP 已就绪：{info}");
                _ = UdpReceiveLoopAsync(udp, generation, token);
                break;
            }
        }
    }

    protected override Task DisconnectCoreAsync()
    {
        StopSession();
        return Task.CompletedTask;
    }

    protected override void DisposeCore()
    {
        StopSession();
        _sendGate.Dispose();
    }

    private void StopSession()
    {
        _generation++;
        CancellationTokenSource? cts = _sessionCts;
        _sessionCts = null;
        try
        {
            cts?.Cancel();
        }
        catch
        {
            // 忽略
        }

        cts?.Dispose();

        TcpListener? listener = _listener;
        _listener = null;
        try
        {
            listener?.Stop();
        }
        catch
        {
            // 忽略
        }

        List<ServerClientEntry> clients;
        lock (_clientsLock)
        {
            clients = _serverClients.Values.ToList();
            _serverClients.Clear();
        }

        foreach (ServerClientEntry entry in clients)
        {
            try
            {
                entry.Client.Close();
                entry.Client.Dispose();
            }
            catch
            {
                // 忽略
            }
        }

        RunOnUi(() =>
        {
            foreach (ServerClientRow row in ServerClients)
            {
                row.IsSendTarget = false;
            }

            ServerClients.Clear();
            ServerClientCount = 0;
            SendTargetOptions.Clear();
            SendTargetOptions.Add(_broadcastSendTarget);
            SelectedSendTarget = _broadcastSendTarget;
            SelectedServerClient = null;
        });

        TcpClient? tcp = _tcpClient;
        _tcpClient = null;
        _clientStream = null;
        _clientRemote = string.Empty;
        try
        {
            tcp?.Close();
            tcp?.Dispose();
        }
        catch
        {
            // 忽略
        }

        UdpClient? udp = _udp;
        _udp = null;
        _udpTarget = null;
        try
        {
            udp?.Dispose();
        }
        catch
        {
            // 忽略
        }
    }

    private async Task ClientReadLoopAsync(TcpClient client, NetworkStream stream, string remote, int generation, CancellationToken token)
    {
        var buffer = new byte[8192];
        string? error = null;
        try
        {
            while (!token.IsCancellationRequested)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(), token);
                if (read <= 0)
                {
                    break;
                }

                RecordRx(remote, buffer.AsSpan(0, read));
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (token.IsCancellationRequested || generation != _generation)
        {
            return;
        }

        RunOnUi(() =>
        {
            if (generation != _generation || State != ConnectionState.Connected)
            {
                return;
            }

            StopSession();
            SetState(ConnectionState.Disconnected, error is null ? "对端已关闭连接" : "连接中断：" + error);
            if (error is null)
            {
                Warn("对端已关闭连接");
            }
            else
            {
                Error("连接中断：" + error);
            }
        });
    }

    private async Task AcceptLoopAsync(TcpListener listener, string endpoint, int generation, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    AddTranscript("-- 接受客户端失败：" + ex.Message);
                }

                break;
            }

            string remote = client.Client.RemoteEndPoint?.ToString() ?? "未知客户端";
            var row = new ServerClientRow(remote, DateTime.Now);
            var entry = new ServerClientEntry(client, remote, row);
            lock (_clientsLock)
            {
                _serverClients[client] = entry;
            }

            RunOnUi(() =>
            {
                if (generation != _generation)
                {
                    return;
                }

                ServerClients.Add(row);
                ServerClientCount = ServerClients.Count;
                SendTargetOptions.Add(new SendTargetOption(row.RemoteEndpoint, row));
            });

            AddTranscript($"-- 客户端已连接：{remote}");
            Frames.AddInfo("TCP", remote, "客户端已连接");
            UpdateServerClientCount(generation, endpoint);
            _ = ServerClientReadLoopAsync(client, entry, generation, endpoint, token);
        }
    }

    private async Task ServerClientReadLoopAsync(TcpClient client, ServerClientEntry entry, int generation, string endpoint, CancellationToken token)
    {
        string remote = entry.Remote;
        var buffer = new byte[8192];
        try
        {
            NetworkStream stream = client.GetStream();
            while (!token.IsCancellationRequested)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(), token);
                if (read <= 0)
                {
                    break;
                }

                long rxTotal;
                lock (_clientsLock)
                {
                    entry.RxBytes += read;
                    rxTotal = entry.RxBytes;
                }

                DateTime now = DateTime.Now;
                RunOnUi(() =>
                {
                    entry.Row.RxBytesText = FormatBytes(rxTotal);
                    entry.Row.LastActivityText = $"{now:HH:mm:ss} 接收 {read} B";
                });

                RecordRx(remote, buffer.AsSpan(0, read));
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
            {
                AddTranscript($"-- 客户端 {remote} 异常断开：{ex.Message}");
            }
        }
        finally
        {
            lock (_clientsLock)
            {
                _serverClients.Remove(client);
            }

            try
            {
                client.Close();
                client.Dispose();
            }
            catch
            {
                // 忽略
            }

            if (!token.IsCancellationRequested && generation == _generation)
            {
                RunOnUi(() =>
                {
                    ServerClients.Remove(entry.Row);
                    ServerClientCount = ServerClients.Count;
                    RemoveSendTargetForRow(entry.Row);
                });
                AddTranscript($"-- 客户端已断开：{remote}");
                Frames.AddInfo("TCP", remote, "客户端断开");
                UpdateServerClientCount(generation, endpoint);
            }
        }
    }

    private void UpdateServerClientCount(int generation, string endpoint)
    {
        int count;
        lock (_clientsLock)
        {
            count = _serverClients.Count;
        }

        RunOnUi(() =>
        {
            if (generation == _generation && State == ConnectionState.Connected)
            {
                UpdateStatusMessage($"监听中 {endpoint}，客户端 {count} 个");
            }
        });
    }

    private async Task UdpReceiveLoopAsync(UdpClient udp, int generation, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                UdpReceiveResult result = await udp.ReceiveAsync(token);
                RecordRx(result.RemoteEndPoint.ToString(), result.Buffer);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    AddTranscript("-- UDP 接收失败：" + ex.Message);
                }
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        byte[] data;
        try
        {
            data = IsHexSend ? ValueCodec.ParseHex(SendText) : ValueCodec.EncodeText(SendText);
        }
        catch (Exception ex)
        {
            Error("发送数据格式错误：" + ex.Message);
            return;
        }

        if (data.Length == 0)
        {
            Warn("发送内容为空。");
            return;
        }

        await _sendGate.WaitAsync();
        try
        {
            switch (SelectedMode.Value)
            {
                case GenericDebugMode.TcpClient:
                {
                    NetworkStream? stream = _clientStream;
                    if (stream is null)
                    {
                        throw new InvalidOperationException("当前未连接。");
                    }

                    await stream.WriteAsync(data);
                    RecordTx(_clientRemote, data);
                    break;
                }

                case GenericDebugMode.TcpServer:
                {
                    SendTargetOption? target = SelectedSendTarget;
                    ServerClientEntry? targeted = null;
                    List<ServerClientEntry> entries;
                    lock (_clientsLock)
                    {
                        entries = _serverClients.Values.ToList();
                        if (target?.Client is not null)
                        {
                            targeted = entries.FirstOrDefault(e => ReferenceEquals(e.Row, target.Client));
                        }
                    }

                    if (entries.Count == 0)
                    {
                        Warn("当前没有已连接的客户端，无法发送。");
                        return;
                    }

                    // 定向发送：仅发往选中的客户端；若目标已断开则提示并自动回退为广播（全部客户端）。
                    if (target?.Client is not null)
                    {
                        if (targeted is null)
                        {
                            string fallenRemote = target.Client.RemoteEndpoint;
                            FallbackToBroadcast(target);
                            Warn($"发送目标 {fallenRemote} 已断开，已回退为广播（全部客户端）。");
                            AddTranscript($"-- 发送目标 {fallenRemote} 已断开，回退为广播（全部客户端）");
                        }
                        else
                        {
                            try
                            {
                                await targeted.Client.GetStream().WriteAsync(data);
                                long txTotal;
                                lock (_clientsLock)
                                {
                                    targeted.TxBytes += data.Length;
                                    txTotal = targeted.TxBytes;
                                }

                                DateTime now = DateTime.Now;
                                RunOnUi(() =>
                                {
                                    targeted.Row.TxBytesText = FormatBytes(txTotal);
                                    targeted.Row.LastActivityText = $"{now:HH:mm:ss} 发送 {data.Length} B";
                                });
                                RecordTx($"→ {targeted.Remote}", data);
                                break;
                            }
                            catch (Exception ex)
                            {
                                string fallenRemote = targeted.Remote;
                                FallbackToBroadcast(target);
                                Warn($"向客户端 {fallenRemote} 定向发送失败：{ex.Message}，已回退为广播（全部客户端）。");
                                AddTranscript($"-- 向客户端 {fallenRemote} 定向发送失败，回退为广播（全部客户端）");
                            }
                        }
                    }

                    foreach (ServerClientEntry entry in entries)
                    {
                        try
                        {
                            await entry.Client.GetStream().WriteAsync(data);
                            long txTotal;
                            lock (_clientsLock)
                            {
                                entry.TxBytes += data.Length;
                                txTotal = entry.TxBytes;
                            }

                            DateTime now = DateTime.Now;
                            RunOnUi(() =>
                            {
                                entry.Row.TxBytesText = FormatBytes(txTotal);
                                entry.Row.LastActivityText = $"{now:HH:mm:ss} 发送 {data.Length} B";
                            });
                        }
                        catch (Exception ex)
                        {
                            Warn($"向客户端 {entry.Remote} 发送失败：{ex.Message}");
                        }
                    }

                    RecordTx($"广播 {entries.Count} 个客户端", data);
                    break;
                }
                case GenericDebugMode.Udp:
                {
                    UdpClient udp = _udp ?? throw new InvalidOperationException("UDP 尚未就绪。");
                    IPEndPoint target = _udpTarget ?? throw new InvalidOperationException("未设置 UDP 目标地址。");
                    await udp.SendAsync(data, target);
                    RecordTx(target.ToString(), data);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Error("发送失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, string.Empty, "发送失败：" + ex.Message, isError: true);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private void FallbackToBroadcast(SendTargetOption target)
    {
        RunOnUi(() =>
        {
            if (ReferenceEquals(SelectedSendTarget, target))
            {
                SelectedSendTarget = _broadcastSendTarget;
                SelectedServerClient = null;
            }
        });
    }
    private void RecordTx(string remote, byte[] data)
    {
        string hex = ValueCodec.ToHex(data);
        string ascii = ValueCodec.ToAscii(data);
        AppendTranscript(TranscriptEntry.Message(DateTime.Now, true, remote, data.Length, hex, ascii));
        Frames.AddFrame(SelectedMode.Value == GenericDebugMode.Udp ? "UDP" : "TCP", FrameDirection.Send, remote, data, $"发送 {data.Length} 字节");
    }

    private void RecordRx(string remote, ReadOnlySpan<byte> data)
    {
        string hex = ValueCodec.ToHex(data);
        string ascii = ValueCodec.ToAscii(data);
        AppendTranscript(TranscriptEntry.Message(DateTime.Now, false, remote, data.Length, hex, ascii));
        Frames.AddFrame(SelectedMode.Value == GenericDebugMode.Udp ? "UDP" : "TCP", FrameDirection.Receive, remote, data, $"接收 {data.Length} 字节");
    }

    private void AddTranscript(string text)
    {
        string message = text.StartsWith("-- ", StringComparison.Ordinal) ? text[3..] : text;
        bool isError = message.Contains("失败", StringComparison.Ordinal) || message.Contains("异常", StringComparison.Ordinal);
        AppendTranscript(TranscriptEntry.Event(DateTime.Now, message, isError));
    }

    private void AppendTranscript(TranscriptEntry entry)
    {
        RunOnUi(() =>
        {
            Transcript.Add(entry);
            while (Transcript.Count > 500)
            {
                Transcript.RemoveAt(0);
            }
        });
    }

    [RelayCommand]
    private void ClearTranscript() => Transcript.Clear();

    private static int ParsePort(string text)
    {
        if (!int.TryParse(text.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new ArgumentException("端口号必须是 1–65535 之间的整数。");
        }

        return port;
    }

    private static IPAddress ParseBindAddress(string text)
    {
        string value = (text ?? string.Empty).Trim();
        if (value.Length == 0 || value == "*")
        {
            return IPAddress.Any;
        }

        return IPAddress.TryParse(value, out IPAddress? ip)
            ? ip
            : throw new ArgumentException($"监听地址“{value}”不是有效的 IP 地址（监听全部网卡请填 0.0.0.0）。");
    }
}
