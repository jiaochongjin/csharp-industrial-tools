using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Infrastructure.Protocols.Mc;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>三菱 MC 协议调试页：连接、单点/批量读写、周期监控表与远程 RUN/STOP/PAUSE/复位。</summary>
public sealed partial class McViewModel : ProtocolViewModelBase
{
    private const int MinPollPeriodMs = 100;
    private const int DefaultPollPeriodMs = 500;

    private readonly McClientAdapter _adapter = new();
    private CancellationTokenSource? _pollCts;
    private Task? _pollTask;
    private bool _polling;

    public McViewModel(IAppLogService log, IFrameLogService frames)
        : base("三菱 MC", log, frames)
    {
        Transports = new[]
        {
            new OptionItem<McTransport>("TCP", McTransport.Tcp),
            new OptionItem<McTransport>("UDP", McTransport.Udp)
        };
        FrameOptions = new[]
        {
            new OptionItem<McFrameType>("3E 帧", McFrameType.E3),
            new OptionItem<McFrameType>("4E 帧", McFrameType.E4)
        };
        Encodings = new[]
        {
            new OptionItem<McEncoding>("Binary", McEncoding.Binary),
            new OptionItem<McEncoding>("ASCII", McEncoding.Ascii)
        };
        SeriesOptions = new[]
        {
            new OptionItem<McCpuSeries>("Q / L 系列", McCpuSeries.Q_L),
            new OptionItem<McCpuSeries>("iQ-R 系列", McCpuSeries.IQ_R)
        };
        TypeOptions = new[]
        {
            new OptionItem<PlcDataType>("Bool", PlcDataType.Bool),
            new OptionItem<PlcDataType>("Int16", PlcDataType.Int16),
            new OptionItem<PlcDataType>("UInt16", PlcDataType.UInt16),
            new OptionItem<PlcDataType>("Int32", PlcDataType.Int32),
            new OptionItem<PlcDataType>("UInt32", PlcDataType.UInt32),
            new OptionItem<PlcDataType>("Int64", PlcDataType.Int64),
            new OptionItem<PlcDataType>("UInt64", PlcDataType.UInt64),
            new OptionItem<PlcDataType>("Float", PlcDataType.Float),
            new OptionItem<PlcDataType>("Double", PlcDataType.Double),
            new OptionItem<PlcDataType>("String", PlcDataType.String)
        };

        _selectedTransport = Transports[0];
        _selectedFrame = FrameOptions[0];
        _selectedEncoding = Encodings[0];
        _selectedSeries = SeriesOptions[0];
        _selectedType = TypeOptions[1];
        _selectedMonitorType = TypeOptions[1];
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<McTransport>> Transports { get; }

    public IReadOnlyList<OptionItem<McFrameType>> FrameOptions { get; }

    public IReadOnlyList<OptionItem<McEncoding>> Encodings { get; }

    public IReadOnlyList<OptionItem<McCpuSeries>> SeriesOptions { get; }

    public IReadOnlyList<OptionItem<PlcDataType>> TypeOptions { get; }

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "5000";

    [ObservableProperty]
    private string _timeoutText = "3000";

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private OptionItem<McTransport> _selectedTransport;

    [ObservableProperty]
    private OptionItem<McFrameType> _selectedFrame;

    [ObservableProperty]
    private OptionItem<McEncoding> _selectedEncoding;

    [ObservableProperty]
    private OptionItem<McCpuSeries> _selectedSeries;

    // ===== 单点读写 =====

    [ObservableProperty]
    private string _addressText = "D100";

    [ObservableProperty]
    private OptionItem<PlcDataType> _selectedType;

    [ObservableProperty]
    private string _stringPointsText = "8";

    [ObservableProperty]
    private string _writeValueText = "0";

    [ObservableProperty]
    private string _readValueText = string.Empty;

    [ObservableProperty]
    private string _readHexText = string.Empty;

    public bool IsStringType => SelectedType.Value == PlcDataType.String;

    partial void OnSelectedTypeChanged(OptionItem<PlcDataType> value) => OnPropertyChanged(nameof(IsStringType));

    // ===== 批量读取 =====

    [ObservableProperty]
    private string _batchAddressText = "D100";

    [ObservableProperty]
    private string _batchCountText = "10";

    public ObservableCollection<McBatchRow> BatchResults { get; } = new();

    // ===== 监控表 =====

    public ObservableCollection<McMonitorItem> MonitorItems { get; } = new();

    [ObservableProperty]
    private McMonitorItem? _selectedMonitorItem;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string _newAddress = string.Empty;

    [ObservableProperty]
    private OptionItem<PlcDataType> _selectedMonitorType;

    [ObservableProperty]
    private string _pollPeriodText = DefaultPollPeriodMs.ToString();

    [ObservableProperty]
    private string _remoteResultText = string.Empty;

    public bool IsMonitoring => _polling;

    private bool CanReadWrite => IsConnected;

    private bool CanStartMonitor => IsConnected && !IsMonitoring;

    private bool CanStopMonitor => _polling;

    // ===== 连接生命周期 =====

    protected override async Task ConnectCoreAsync()
    {
        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须是 1–65535 之间的整数。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout < 50)
        {
            throw new InvalidOperationException("超时时间必须是不小于 50 ms 的整数。");
        }

        var options = new McConnectionOptions(
            Host.Trim(),
            port,
            SelectedTransport.Value,
            SelectedFrame.Value,
            SelectedEncoding.Value,
            timeout,
            SelectedSeries.Value,
            Password ?? string.Empty);

        await _adapter.ConnectAsync(options, CancellationToken.None).ConfigureAwait(false);
        SetState(ConnectionState.Connected, $"已连接 {_adapter.RemoteEndpoint}");
        Frames.AddInfo("MC", _adapter.RemoteEndpoint,
            $"连接成功（{SelectedTransport.DisplayName} / {SelectedFrame.DisplayName} / {SelectedEncoding.DisplayName}）");
    }

    protected override async Task DisconnectCoreAsync()
    {
        StopMonitoring();
        await _adapter.DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
    }

    protected override void DisposeCore()
    {
        StopMonitoring();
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
        ReadSingleCommand.NotifyCanExecuteChanged();
        WriteSingleCommand.NotifyCanExecuteChanged();
        ReadBatchCommand.NotifyCanExecuteChanged();
        StartMonitorCommand.NotifyCanExecuteChanged();
        StopMonitorCommand.NotifyCanExecuteChanged();
        RemoteRunCommand.NotifyCanExecuteChanged();
        RemoteStopCommand.NotifyCanExecuteChanged();
        RemotePauseCommand.NotifyCanExecuteChanged();
        RemoteResetCommand.NotifyCanExecuteChanged();
    }

    // ===== 单点读写 =====

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private async Task ReadSingleAsync()
    {
        if (!McClientAdapter.TryParseDevice(AddressText, out string code, out string address))
        {
            Warn("设备地址格式不正确，示例：D100、M100、X0。");
            return;
        }

        if (!ushort.TryParse(StringPointsText.Trim(), out ushort points) || points < 1)
        {
            Warn("字符串长度（点数）必须是不小于 1 的整数。");
            return;
        }

        try
        {
            McReadValue value = await _adapter.ReadSingleAsync(code, address, SelectedType.Value, points, CancellationToken.None)
                .ConfigureAwait(false);
            ReadValueText = value.DisplayText;
            ReadHexText = value.Hex;
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"读取 {AddressText.Trim()}（{SelectedType.DisplayName}）= {value.DisplayText}");
            Debug($"读取 {AddressText.Trim()} = {value.DisplayText} {value.Hex}");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            ReadValueText = string.Empty;
            ReadHexText = string.Empty;
            Error($"读取 {AddressText.Trim()} 失败：{msg}");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"读取失败 {AddressText.Trim()}：{msg}", isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private async Task WriteSingleAsync()
    {
        if (!McClientAdapter.TryParseDevice(AddressText, out string code, out string address))
        {
            Warn("设备地址格式不正确，示例：D100、M100、X0。");
            return;
        }

        if (!ushort.TryParse(StringPointsText.Trim(), out ushort points) || points < 1)
        {
            Warn("字符串长度（点数）必须是不小于 1 的整数。");
            return;
        }

        try
        {
            await _adapter.WriteSingleAsync(code, address, SelectedType.Value, WriteValueText, CancellationToken.None)
                .ConfigureAwait(false);
            Info($"写入 {AddressText.Trim()}（{SelectedType.DisplayName}）= {WriteValueText.Trim()}");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"写入 {AddressText.Trim()} = {WriteValueText.Trim()}");

            // 写入后回读一次，就地刷新结果。
            McReadValue value = await _adapter.ReadSingleAsync(code, address, SelectedType.Value, points, CancellationToken.None)
                .ConfigureAwait(false);
            ReadValueText = value.DisplayText;
            ReadHexText = value.Hex;
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"写入 {AddressText.Trim()} 失败：{msg}");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"写入失败 {AddressText.Trim()}：{msg}", isError: true);
        }
    }

    // ===== 批量读取 =====

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private async Task ReadBatchAsync()
    {
        if (!McClientAdapter.TryParseDevice(BatchAddressText, out string code, out string address))
        {
            Warn("批量起始地址格式不正确，示例：D100。");
            return;
        }

        if (!ushort.TryParse(BatchCountText.Trim(), out ushort count) || count < 1)
        {
            Warn("批量读取点数必须是不小于 1 的整数。");
            return;
        }

        try
        {
            IReadOnlyList<McReadValue> results = await _adapter
                .ReadBatchAsync(code, address, SelectedType.Value, count, CancellationToken.None)
                .ConfigureAwait(false);

            RunOnUi(() =>
            {
                BatchResults.Clear();
                int baseIndex = 0;
                int.TryParse(address, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out baseIndex);
                for (int i = 0; i < results.Count; i++)
                {
                    string label = $"{code}{baseIndex + i}";
                    BatchResults.Add(new McBatchRow(label, results[i]));
                }
            });

            Info($"批量读取 {BatchAddressText.Trim()} 共 {results.Count} 点完成");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"批量读取 {BatchAddressText.Trim()} ×{results.Count}");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"批量读取失败：{msg}");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"批量读取失败 {BatchAddressText.Trim()}：{msg}", isError: true);
        }
    }

    // ===== 监控表 =====

    [RelayCommand]
    private void AddMonitor()
    {
        if (!McClientAdapter.TryParseDevice(NewAddress, out _, out _))
        {
            Warn("监控地址格式不正确，示例：D100。");
            return;
        }

        string name = string.IsNullOrWhiteSpace(NewName) ? NewAddress.Trim() : NewName.Trim();
        MonitorItems.Add(new McMonitorItem(name, NewAddress.Trim(), SelectedMonitorType.Value));
        NewName = string.Empty;
        NewAddress = string.Empty;
    }

    [RelayCommand]
    private void RemoveMonitor()
    {
        if (SelectedMonitorItem is not null)
        {
            MonitorItems.Remove(SelectedMonitorItem);
        }
    }

    [RelayCommand]
    private void ClearMonitor() => MonitorItems.Clear();

    [RelayCommand(CanExecute = nameof(CanStartMonitor))]
    private async Task StartMonitorAsync()
    {
        if (MonitorItems.Count == 0)
        {
            Warn("监控表为空，请先添加监控行。");
            return;
        }

        int period = ParsePeriod();
        _pollCts = new CancellationTokenSource();
        _polling = true;
        OnPropertyChanged(nameof(IsMonitoring));
        RefreshCommandStates();

        Info($"开始周期轮询，周期 {period} ms");
        Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"开始监控轮询（{period} ms）");
        _pollTask = MonitorLoopAsync(_pollCts.Token);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanStopMonitor))]
    private async Task StopMonitorAsync()
    {
        StopMonitoring();
        Info("已停止周期轮询");
        await Task.CompletedTask;
    }

    private void StopMonitoring()
    {
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
        _pollTask = null;
        _polling = false;
        OnPropertyChanged(nameof(IsMonitoring));
        RefreshCommandStates();
    }

    private async Task MonitorLoopAsync(CancellationToken token)
    {
        int period = ParsePeriod();
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(period));
        while (!token.IsCancellationRequested)
        {
            try
            {
                await timer.WaitForNextTickAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (token.IsCancellationRequested)
            {
                break;
            }

            await PollOnceAsync(token).ConfigureAwait(false);
        }
    }

    private async Task PollOnceAsync(CancellationToken token)
    {
        List<McMonitorItem> snapshot = new();
        RunOnUi(() => snapshot = MonitorItems.ToList());

        foreach (McMonitorItem item in snapshot)
        {
            if (token.IsCancellationRequested)
            {
                break;
            }

            if (!McClientAdapter.TryParseDevice(item.AddressText, out string code, out string address))
            {
                RunOnUi(() => item.SetError("地址格式不正确"));
                continue;
            }

            try
            {
                McReadValue value = await _adapter
                    .ReadSingleAsync(code, address, item.DataType, 8, token)
                    .ConfigureAwait(false);
                RunOnUi(() => item.Update(value));
            }
            catch (Exception ex)
            {
                string msg = DescribeError(ex);
                RunOnUi(() => item.SetError(msg));
            }
        }
    }

    private int ParsePeriod()
    {
        if (!int.TryParse(PollPeriodText.Trim(), out int period) || period < MinPollPeriodMs)
        {
            period = MinPollPeriodMs;
            RunOnUi(() => PollPeriodText = MinPollPeriodMs.ToString());
            Warn($"轮询周期低于下限 {MinPollPeriodMs} ms，已自动纠正为 {MinPollPeriodMs} ms。");
        }

        return period;
    }

    // ===== 远程操作 =====

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private Task RemoteRunAsync() =>
        RemoteConfirmAndExecuteAsync(McRemoteOperation.Run, "RUN", "将 CPU 切换到 RUN 状态，用户程序开始执行。");

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private Task RemoteStopAsync() =>
        RemoteConfirmAndExecuteAsync(McRemoteOperation.Stop, "STOP", "将 CPU 切换到 STOP 状态，用户程序停止执行。");

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private Task RemotePauseAsync() =>
        RemoteConfirmAndExecuteAsync(McRemoteOperation.Pause, "PAUSE", "将 CPU 切换到 PAUSE 状态，程序暂时暂停。");

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private Task RemoteResetAsync() =>
        RemoteConfirmAndExecuteAsync(McRemoteOperation.Reset, "复位", "复位 CPU 单元；复位后连接可能被 PLC 断开，需重新连接。");

    private async Task RemoteConfirmAndExecuteAsync(McRemoteOperation operation, string title, string description)
    {
        MessageBoxResult confirm = MessageBox.Show(
            $"警告：即将对 PLC 执行远程 {title} 操作。\n{description}\n请确认现场设备处于安全工况后再继续。",
            $"确认远程{title}",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.OK)
        {
            Info($"已取消远程 {title} 操作。");
            return;
        }

        try
        {
            await _adapter.RemoteOperationAsync(operation, CancellationToken.None).ConfigureAwait(false);
            RemoteResultText = $"远程 {title} 执行成功";
            Info($"远程操作 {title} 成功");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"远程 {title}");

            if (operation == McRemoteOperation.Reset)
            {
                StopMonitoring();
            }
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            RemoteResultText = $"远程 {title} 失败：{msg}";
            Error($"远程 {title} 失败：{msg}");
            Frames.AddInfo("MC", _adapter.RemoteEndpoint, $"远程 {title} 失败：{msg}", isError: true);
        }
    }
}

/// <summary>监控表行：名称、地址、类型、当前值、原始 Hex、更新时间与错误信息。</summary>
public sealed partial class McMonitorItem : ObservableObject
{
    public McMonitorItem(string name, string address, PlcDataType dataType)
    {
        Name = name;
        AddressText = address;
        DataType = dataType;
        TypeDisplayName = dataType.ToDisplayName();
    }

    public string Name { get; }

    public string AddressText { get; }

    public PlcDataType DataType { get; }

    public string TypeDisplayName { get; }

    [ObservableProperty]
    private string _currentValue = string.Empty;

    [ObservableProperty]
    private string _hex = string.Empty;

    [ObservableProperty]
    private string _updateTimeText = string.Empty;

    [ObservableProperty]
    private string _error = string.Empty;

    public void Update(McReadValue value)
    {
        CurrentValue = value.DisplayText;
        Hex = value.Hex;
        UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
        Error = string.Empty;
    }

    public void SetError(string message)
    {
        Error = message;
        UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
    }
}

/// <summary>批量读取结果行。</summary>
public sealed class McBatchRow
{
    public McBatchRow(string address, McReadValue value)
    {
        Address = address;
        CurrentValue = value.DisplayText;
        Hex = value.Hex;
    }

    public string Address { get; }

    public string CurrentValue { get; }

    public string Hex { get; }
}
