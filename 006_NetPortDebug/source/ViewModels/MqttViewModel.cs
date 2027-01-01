using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Mqtt;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>MQTT 客户端调试页：连接 Broker、订阅 / 取消订阅主题、发布消息并查看收发记录。</summary>
public sealed partial class MqttViewModel : ProtocolViewModelBase
{
    private const int MaxRecords = 500;

    private readonly IMqttService _adapter;
    private readonly ConcurrentQueue<MqttRecordRow> _pending = new();
    private readonly object _recordsLock = new();
    private CancellationTokenSource? _flushCts;
    private int _totalRecords;

    public MqttViewModel(IAppLogService log, IFrameLogService frames, IMqttService mqttService)
        : base("MQTT", log, frames)
    {
        _adapter = mqttService;
        ProtocolVersions = new[]
        {
            new OptionItem<MqttProtocolOption>("MQTT 3.1.1", MqttProtocolOption.V311),
            new OptionItem<MqttProtocolOption>("MQTT 5.0", MqttProtocolOption.V500)
        };
        QosOptions = new[]
        {
            new OptionItem<int>("QoS 0", 0),
            new OptionItem<int>("QoS 1", 1),
            new OptionItem<int>("QoS 2", 2)
        };

        _selectedProtocolVersion = ProtocolVersions[0];
        _selectedSubscribeQos = QosOptions[0];
        _selectedPublishQos = QosOptions[1];
        _clientId = CreateClientId();

        StartFlushLoop();
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<MqttProtocolOption>> ProtocolVersions { get; }

    public IReadOnlyList<OptionItem<int>> QosOptions { get; }

    [ObservableProperty]
    private string _host = "127.0.0.1";

    [ObservableProperty]
    private string _portText = "1883";

    [ObservableProperty]
    private bool _useTls;

    [ObservableProperty]
    private bool _ignoreCertificateErrors;

    [ObservableProperty]
    private string _clientId = string.Empty;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _keepAliveText = "60";

    [ObservableProperty]
    private bool _cleanStart = true;

    [ObservableProperty]
    private OptionItem<MqttProtocolOption> _selectedProtocolVersion;

    [ObservableProperty]
    private string _timeoutText = "5000";

    /// <summary>仅 TLS 连接时允许忽略证书校验。</summary>
    public bool CanIgnoreCertErrors => UseTls && CanEditParameters;

    partial void OnUseTlsChanged(bool value)
    {
        OnPropertyChanged(nameof(CanIgnoreCertErrors));
        // 勾选 TLS 默认切 8883，取消时回到 1883；用户已手动改过端口则不覆盖
        if (value && PortText == "1883")
        {
            PortText = "8883";
        }
        else if (!value && PortText == "8883")
        {
            PortText = "1883";
        }
    }

    [RelayCommand]
    private void GenerateClientId() => ClientId = CreateClientId();

    // ===== 订阅管理 =====

    public ObservableCollection<MqttSubscriptionRow> Subscriptions { get; } = new();

    [ObservableProperty]
    private string _subscribeTopic = string.Empty;

    [ObservableProperty]
    private OptionItem<int> _selectedSubscribeQos;

    [ObservableProperty]
    private MqttSubscriptionRow? _selectedSubscription;

    partial void OnSelectedSubscriptionChanged(MqttSubscriptionRow? value) =>
        UnsubscribeCommand.NotifyCanExecuteChanged();

    private bool CanSubscribe => IsConnected;

    private bool CanUnsubscribe => IsConnected && SelectedSubscription is not null;

    // ===== 发布 =====

    [ObservableProperty]
    private string _publishTopic = string.Empty;

    [ObservableProperty]
    private OptionItem<int> _selectedPublishQos;

    [ObservableProperty]
    private bool _retain;

    [ObservableProperty]
    private string _payloadText = string.Empty;

    [ObservableProperty]
    private bool _isHexPayload;

    [ObservableProperty]
    private string _publishResultText = string.Empty;

    private bool CanPublish => IsConnected;

    // ===== 消息记录 =====

    public ObservableCollection<MqttRecordRow> Records { get; } = new();

    public ObservableCollection<MqttRecordRow> FilteredRecords { get; } = new();

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    private bool _isHexDisplay;

    [ObservableProperty]
    private string _recordCountText = "共 0 条";

    partial void OnFilterTextChanged(string value) => ApplyFilter();

    partial void OnIsHexDisplayChanged(bool value)
    {
        foreach (MqttRecordRow row in Records)
        {
            row.IsHexDisplay = value;
        }
    }

    // ===== 连接生命周期 =====

    protected override async Task ConnectCoreAsync()
    {
        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须是 1–65535 之间的整数。");
        }

        if (!int.TryParse(KeepAliveText.Trim(), out int keepAlive) || keepAlive < 0)
        {
            throw new InvalidOperationException("KeepAlive 必须是不小于 0 的秒数。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeoutMs) || timeoutMs < 50)
        {
            throw new InvalidOperationException("超时时间必须是不小于 50 ms 的整数。");
        }

        if (string.IsNullOrWhiteSpace(Host))
        {
            throw new InvalidOperationException("请输入 Broker 主机地址。");
        }

        var options = new MqttConnectOptions(
            Host.Trim(),
            port,
            UseTls,
            IgnoreCertificateErrors,
            string.IsNullOrWhiteSpace(ClientId) ? CreateClientId() : ClientId.Trim(),
            Username.Trim(),
            Password,
            keepAlive,
            CleanStart,
            SelectedProtocolVersion.Value,
            timeoutMs);

        _adapter.MessageReceived += OnMessageReceived;
        _adapter.ConnectionLost += OnConnectionLost;
        await _adapter.ConnectAsync(options, CancellationToken.None).ConfigureAwait(false);

        UpdateStatusMessage($"已连接 {_adapter.RemoteEndpoint}");
        Frames.AddInfo("MQTT", _adapter.RemoteEndpoint,
            $"连接成功（{(UseTls ? "TLS" : "明文")}，{SelectedProtocolVersion.DisplayName}）");

        // 重连后自动恢复连接前已保存的订阅
        foreach (MqttSubscriptionRow sub in Subscriptions.ToList())
        {
            await _adapter.SubscribeAsync(sub.Topic, MapQos(sub.Qos), CancellationToken.None).ConfigureAwait(false);
        }
    }

    protected override async Task DisconnectCoreAsync()
    {
        await _adapter.DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        // 保留订阅列表，便于下次连接后自动恢复
    }

    protected override void DisposeCore()
    {
        _adapter.MessageReceived -= OnMessageReceived;
        _adapter.ConnectionLost -= OnConnectionLost;
        _flushCts?.Cancel();
        _adapter.Dispose();
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        OnPropertyChanged(nameof(CanIgnoreCertErrors));
        SubscribeCommand.NotifyCanExecuteChanged();
        UnsubscribeCommand.NotifyCanExecuteChanged();
        PublishCommand.NotifyCanExecuteChanged();
    }

    // ===== 订阅 / 取消订阅 =====

    [RelayCommand(CanExecute = nameof(CanSubscribe))]
    private async Task SubscribeAsync()
    {
        string topic = SubscribeTopic.Trim();
        if (string.IsNullOrWhiteSpace(topic))
        {
            Warn("请输入订阅主题过滤器。");
            return;
        }

        if (Subscriptions.Any(s => string.Equals(s.Topic, topic, StringComparison.OrdinalIgnoreCase)))
        {
            Warn("该主题已在订阅列表中。");
            return;
        }

        int qos = SelectedSubscribeQos.Value;
        try
        {
            await _adapter.SubscribeAsync(topic, MapQos(qos), CancellationToken.None).ConfigureAwait(false);
            RunOnUi(() => Subscriptions.Add(new MqttSubscriptionRow(topic, qos)));
            Info($"订阅 {topic}（QoS {qos}）");
            Frames.AddInfo("MQTT", topic, $"订阅成功 QoS {qos}");
            SubscribeTopic = string.Empty;
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"订阅失败：{msg}");
            Frames.AddInfo("MQTT", topic, $"订阅失败：{msg}", isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanUnsubscribe))]
    private async Task UnsubscribeAsync()
    {
        if (SelectedSubscription is not { } row)
        {
            return;
        }

        try
        {
            await _adapter.UnsubscribeAsync(row.Topic, CancellationToken.None).ConfigureAwait(false);
            RunOnUi(() => Subscriptions.Remove(row));
            Info($"取消订阅 {row.Topic}");
            Frames.AddInfo("MQTT", row.Topic, "取消订阅成功");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"取消订阅失败：{msg}");
            Frames.AddInfo("MQTT", row.Topic, $"取消订阅失败：{msg}", isError: true);
        }
    }

    // ===== 发布 =====

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private async Task PublishAsync()
    {
        string topic = PublishTopic.Trim();
        if (string.IsNullOrWhiteSpace(topic))
        {
            Warn("请输入发布主题。");
            return;
        }

        byte[] payload;
        try
        {
            payload = IsHexPayload
                ? ValueCodec.ParseHex(PayloadText)
                : ValueCodec.EncodeText(PayloadText);
        }
        catch (Exception ex)
        {
            PublishResultText = "载荷格式错误：" + ex.Message;
            Error("发布载荷格式错误：" + ex.Message);
            return;
        }

        int qos = SelectedPublishQos.Value;
        try
        {
            await _adapter.PublishAsync(topic, payload, MapQos(qos), Retain, CancellationToken.None).ConfigureAwait(false);
            PublishResultText = "发布成功";
            Info($"发布 {topic}（{payload.Length} 字节，QoS {qos}）");
            Frames.AddFrame("MQTT", FrameDirection.Send, topic, payload, $"TX QoS {qos}{(Retain ? " Retain" : "")}");
            EnqueueRecord(true, topic, qos, Retain, payload);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            PublishResultText = "发布失败：" + msg;
            Error($"发布失败：{msg}");
            Frames.AddInfo("MQTT", topic, $"发布失败：{msg}", isError: true);
        }
    }

    // ===== 消息记录 =====

    private void OnMessageReceived(object? sender, MqttReceivedMessage message)
    {
        Frames.AddFrame("MQTT", FrameDirection.Receive, message.Topic, message.Payload,
            $"RX QoS {message.Qos}{(message.Retain ? " Retain" : "")}");
        EnqueueRecord(false, message.Topic, message.Qos, message.Retain, message.Payload);
    }

    private void OnConnectionLost(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            Subscriptions.Clear();
            SetState(ConnectionState.Disconnected, "与 Broker 的连接已断开");
            Warn("与 Broker 的连接已断开，请检查网络后重新连接。");
            Frames.AddInfo("MQTT", _adapter.RemoteEndpoint, "连接中断", isError: true);
        });
    }

    private void EnqueueRecord(bool isTx, string topic, int qos, bool retain, byte[] payload)
    {
        Interlocked.Increment(ref _totalRecords);
        string text = ValueCodec.DecodeText(payload);
        string hex = ValueCodec.ToHex(payload);
        var row = new MqttRecordRow
        {
            Timestamp = DateTime.Now,
            IsTx = isTx,
            Topic = topic,
            Qos = qos,
            Retain = retain,
            Payload = payload,
            PayloadText = text,
            PayloadHex = hex,
            IsHexDisplay = IsHexDisplay
        };
        _pending.Enqueue(row);
    }

    /// <summary>100ms 周期批量投递后台消息到 UI 集合，避免高频消息逐条刷新阻塞界面。</summary>
    private void StartFlushLoop()
    {
        _flushCts = new CancellationTokenSource();
        CancellationToken token = _flushCts.Token;
        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (!await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
                    {
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                DrainPending();
            }
        }, token);
    }

    private void DrainPending()
    {
        if (_pending.IsEmpty)
        {
            return;
        }

        var batch = new List<MqttRecordRow>();
        while (_pending.TryDequeue(out MqttRecordRow? row))
        {
            batch.Add(row);
        }

        RunOnUi(() => AppendRows(batch));
    }

    private void AppendRows(List<MqttRecordRow> batch)
    {
        lock (_recordsLock)
        {
            foreach (MqttRecordRow row in batch)
            {
                // 暂停期间不追加显示，但总计数保留
                if (IsPaused)
                {
                    continue;
                }

                Records.Add(row);
                if (MatchesFilter(row))
                {
                    FilteredRecords.Add(row);
                }
            }

            while (Records.Count > MaxRecords)
            {
                Records.RemoveAt(0);
            }

            while (FilteredRecords.Count > MaxRecords)
            {
                FilteredRecords.RemoveAt(0);
            }

            RecordCountText = $"共 {_totalRecords} 条";
        }
    }

    private void ApplyFilter()
    {
        FilteredRecords.Clear();
        foreach (MqttRecordRow row in Records)
        {
            if (MatchesFilter(row))
            {
                FilteredRecords.Add(row);
            }
        }
    }

    private bool MatchesFilter(MqttRecordRow row) =>
        string.IsNullOrWhiteSpace(FilterText) ||
        row.Topic.Contains(FilterText, StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void ClearRecords()
    {
        lock (_recordsLock)
        {
            Records.Clear();
            FilteredRecords.Clear();
            _totalRecords = 0;
            RecordCountText = "共 0 条";
        }
    }

    private static MqttQosLevel MapQos(int qos) => qos switch
    {
        1 => MqttQosLevel.AtLeastOnce,
        2 => MqttQosLevel.ExactlyOnce,
        _ => MqttQosLevel.AtMostOnce
    };

    private static string CreateClientId() => "NetPortDebug-" + Random.Shared.Next(0, 1000000).ToString("D6");
}

/// <summary>订阅列表行模型。</summary>
public sealed class MqttSubscriptionRow
{
    public MqttSubscriptionRow(string topic, int qos)
    {
        Topic = topic;
        Qos = qos;
    }

    public string Topic { get; }

    public int Qos { get; }

    public string QosText => $"QoS {Qos}";
}

/// <summary>收发记录行模型。</summary>
public sealed partial class MqttRecordRow : ObservableObject
{
    public DateTime Timestamp { get; init; }

    public string TimeText => Timestamp.ToString("HH:mm:ss.fff");

    public bool IsTx { get; init; }

    public string DirectionText => IsTx ? "TX" : "RX";

    public string Topic { get; init; } = string.Empty;

    public int Qos { get; init; }

    public string QosText => $"QoS {Qos}";

    public bool Retain { get; init; }

    public string RetainText => Retain ? "是" : "否";

    public byte[] Payload { get; init; } = Array.Empty<byte>();

    public string PayloadText { get; init; } = string.Empty;

    public string PayloadHex { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _isHexDisplay;

    public string DisplayPayload => IsHexDisplay ? PayloadHex : PayloadText;

    partial void OnIsHexDisplayChanged(bool value) => OnPropertyChanged(nameof(DisplayPayload));
}
