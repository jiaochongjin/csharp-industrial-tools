using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Siemens;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>监控表行：名称、地址、类型、当前值、更新时间、错误信息。</summary>
public sealed partial class S7MonitorRow : ObservableObject
{
    public string Name { get; init; } = string.Empty;

    public S7Region Region { get; init; }

    public S7Address Address { get; init; } = null!;

    public S7DataType Type { get; init; }

    public string AddressText { get; init; } = string.Empty;

    public string TypeText => Type switch
    {
        S7DataType.Bool => "Bool",
        S7DataType.Byte => "Byte",
        S7DataType.Word => "Word",
        S7DataType.DWord => "DWord",
        S7DataType.Int => "Int",
        S7DataType.DInt => "DInt",
        S7DataType.Real => "Real",
        S7DataType.String => "String",
        _ => Type.ToString()
    };

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _updateTimeText = string.Empty;

    [ObservableProperty]
    private string _errorText = string.Empty;
}

/// <summary>西门子 S7 调试页：连接、区域读写、周期监控表。</summary>
public sealed partial class S7ViewModel : ProtocolViewModelBase
{
    private const int MinPeriodMs = 100;
    private const int DefaultPeriodMs = 500;
    private const int DefaultStringLength = 254;

    private readonly IS7Service _adapter;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _pollCts;

    public S7ViewModel(IAppLogService log, IFrameLogService frames, IS7Service s7Service)
        : base("西门子 S7", log, frames)
    {
        _adapter = s7Service;
        CpuOptions = new[]
        {
            new OptionItem<S7CpuKind>("S7-200", S7CpuKind.S7200),
            new OptionItem<S7CpuKind>("S7-300", S7CpuKind.S7300),
            new OptionItem<S7CpuKind>("S7-400", S7CpuKind.S7400),
            new OptionItem<S7CpuKind>("S7-1200", S7CpuKind.S71200),
            new OptionItem<S7CpuKind>("S7-1500", S7CpuKind.S71500)
        };
        _selectedCpu = CpuOptions[3];

        RegionOptions = new[]
        {
            new OptionItem<S7Region>("DB 数据块", S7Region.DataBlock),
            new OptionItem<S7Region>("M 位存储", S7Region.Memory),
            new OptionItem<S7Region>("I 输入", S7Region.Input),
            new OptionItem<S7Region>("Q 输出", S7Region.Output),
            new OptionItem<S7Region>("V 变量存储", S7Region.VMemory),
            new OptionItem<S7Region>("T 定时器", S7Region.Timer),
            new OptionItem<S7Region>("C 计数器", S7Region.Counter)
        };
        _selectedRegion = RegionOptions[0];

        TypeOptions = new[]
        {
            new OptionItem<S7DataType>("Bool", S7DataType.Bool),
            new OptionItem<S7DataType>("Byte", S7DataType.Byte),
            new OptionItem<S7DataType>("Word", S7DataType.Word),
            new OptionItem<S7DataType>("DWord", S7DataType.DWord),
            new OptionItem<S7DataType>("Int", S7DataType.Int),
            new OptionItem<S7DataType>("DInt", S7DataType.DInt),
            new OptionItem<S7DataType>("Real", S7DataType.Real),
            new OptionItem<S7DataType>("String", S7DataType.String)
        };
        _selectedType = TypeOptions[2];

        _adapter.Disconnected += OnAdapterDropped;
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<S7CpuKind>> CpuOptions { get; }

    public IReadOnlyList<OptionItem<S7Region>> RegionOptions { get; }

    public IReadOnlyList<OptionItem<S7DataType>> TypeOptions { get; }

    [ObservableProperty]
    private OptionItem<S7CpuKind> _selectedCpu;

    [ObservableProperty]
    private OptionItem<S7Region> _selectedRegion;

    [ObservableProperty]
    private OptionItem<S7DataType> _selectedType;

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "102";

    [ObservableProperty]
    private string _rackText = "0";

    [ObservableProperty]
    private string _slotText = "1";

    [ObservableProperty]
    private string _timeoutText = "3000";

    // ===== 手动读写 =====

    [ObservableProperty]
    private string _addressText = string.Empty;

    [ObservableProperty]
    private string _writeValueText = string.Empty;

    [ObservableProperty]
    private string _stringLengthText = DefaultStringLength.ToString();

    [ObservableProperty]
    private string _readValueText = string.Empty;

    [ObservableProperty]
    private string _readHexText = string.Empty;

    [ObservableProperty]
    private string _readErrorText = string.Empty;

    public bool IsStringSelected => SelectedType.Value == S7DataType.String;

    partial void OnSelectedTypeChanged(OptionItem<S7DataType> value)
    {
        OnPropertyChanged(nameof(IsStringSelected));
    }

    // ===== 监控表 =====

    public ObservableCollection<S7MonitorRow> MonitorRows { get; } = new();

    [ObservableProperty]
    private S7MonitorRow? _selectedRow;

    [ObservableProperty]
    private string _rowNameText = string.Empty;

    [ObservableProperty]
    private string _periodText = DefaultPeriodMs.ToString();

    [ObservableProperty]
    private bool _isPolling;

    private bool CanManualIo => IsConnected;

    private bool CanStartPoll => IsConnected && !IsPolling;

    private bool CanStopPoll => IsPolling;

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        ReadCommand.NotifyCanExecuteChanged();
        WriteCommand.NotifyCanExecuteChanged();
        StartPollingCommand.NotifyCanExecuteChanged();
        StopPollingCommand.NotifyCanExecuteChanged();
    }

    protected override async Task ConnectCoreAsync()
    {
        S7ConnectionParams p = ParseParams();
        await _adapter.ConnectAsync(p, CancellationToken.None);
        SetState(ConnectionState.Connected,
            $"已连接 {p.Ip}:{p.Port}（{SelectedCpu.DisplayName}，Rack {p.Rack} / Slot {p.Slot}）");
        Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "S7 连接建立");
    }

    protected override Task DisconnectCoreAsync()
    {
        StopPolling();
        _adapter.Disconnect();
        return Task.CompletedTask;
    }

    protected override void DisposeCore()
    {
        StopPolling();
        _adapter.Dispose();
        _gate.Dispose();
    }

    private S7ConnectionParams ParseParams()
    {
        string ip = Host.Trim();
        if (ip.Length == 0)
        {
            throw new ArgumentException("请输入 PLC 的 IP 地址。");
        }

        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new ArgumentException("端口号必须是 1–65535 之间的整数（S7 默认 102）。");
        }

        if (!short.TryParse(RackText.Trim(), out short rack) || rack < 0)
        {
            throw new ArgumentException("Rack（机架）必须为非负整数：S7-300/400 通常为 0，S7-1200/1500 通常为 0。");
        }

        if (!short.TryParse(SlotText.Trim(), out short slot) || slot < 0)
        {
            throw new ArgumentException("Slot（槽号）必须为非负整数：S7-300/400 通常为 2，S7-1200/1500 通常为 1。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout is < 500 or > 60000)
        {
            throw new ArgumentException("超时时间必须在 500–60000 ms 之间。");
        }

        return new S7ConnectionParams
        {
            Ip = ip,
            Port = port,
            Cpu = SelectedCpu.Value,
            Rack = rack,
            Slot = slot,
            TimeoutMs = timeout
        };
    }

    private int ParseStringLength()
    {
        if (!int.TryParse(StringLengthText.Trim(), out int len) || len is < 1 or > 254)
        {
            Warn("字符串长度无效，已按默认 254 处理。");
            StringLengthText = DefaultStringLength.ToString();
            return DefaultStringLength;
        }

        return len;
    }

    private S7Address? ParseSelectedAddress(out string error)
    {
        try
        {
            S7Address address = S7AddressParser.Parse(SelectedRegion.Value, AddressText, SelectedType.Value);
            error = string.Empty;
            return address;
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task ReadAsync()
    {
        S7Address? address = ParseSelectedAddress(out string error);
        if (address is null)
        {
            ReadErrorText = error;
            Warn("地址错误：" + error);
            return;
        }

        int strLen = ParseStringLength();
        await _gate.WaitAsync();
        try
        {
            await ReadOnceAsync(address, strLen, CancellationToken.None);
        }
        catch (Exception ex)
        {
            ReadValueText = string.Empty;
            ReadHexText = string.Empty;
            ReadErrorText = ex.Message;
            Error("读取失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "读取失败：" + ex.Message, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task WriteAsync()
    {
        S7Address? address = ParseSelectedAddress(out string error);
        if (address is null)
        {
            ReadErrorText = error;
            Warn("地址错误：" + error);
            return;
        }

        if (string.IsNullOrWhiteSpace(WriteValueText))
        {
            Warn("请输入要写入的值。");
            return;
        }

        int strLen = ParseStringLength();
        await _gate.WaitAsync();
        try
        {
            await _adapter.WriteAsync(address, SelectedType.Value, WriteValueText.Trim(), strLen, CancellationToken.None);
            Info($"写入 {address.RawText} = {WriteValueText.Trim()}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"写入 {address.RawText} = {WriteValueText.Trim()}");
            await ReadOnceAsync(address, strLen, CancellationToken.None);
        }
        catch (Exception ex)
        {
            ReadErrorText = ex.Message;
            Error("写入失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "写入失败：" + ex.Message, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ReadOnceAsync(S7Address address, int strLen, CancellationToken ct)
    {
        S7ReadResult result = await _adapter.ReadAsync(address, SelectedType.Value, strLen, ct);
        ReadValueText = result.ValueText;
        ReadHexText = result.HexText;
        ReadErrorText = string.Empty;
        Debug($"读取 {address.RawText} = {result.ValueText}（{result.HexText}）");
        Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"读取 {address.RawText} → {result.ValueText}");
    }

    // ===== 监控表 =====

    [RelayCommand]
    private void AddRow()
    {
        S7Address? address = ParseSelectedAddress(out string error);
        if (address is null)
        {
            ReadErrorText = error;
            Warn("添加监控行失败：" + error);
            return;
        }

        var row = new S7MonitorRow
        {
            Name = RowNameText.Trim(),
            Region = SelectedRegion.Value,
            Address = address,
            Type = SelectedType.Value,
            AddressText = address.RawText
        };
        MonitorRows.Add(row);
        RowNameText = string.Empty;
    }

    [RelayCommand]
    private void RemoveRow()
    {
        if (SelectedRow is not null)
        {
            MonitorRows.Remove(SelectedRow);
        }
    }

    [RelayCommand]
    private void ClearRows()
    {
        MonitorRows.Clear();
    }

    [RelayCommand(CanExecute = nameof(CanStartPoll))]
    private async Task StartPollingAsync()
    {
        int period = ParsePeriod();
        _pollCts = new CancellationTokenSource();
        IsPolling = true;
        RefreshCommandStates();
        Info($"开始周期监控，周期 {period} ms，共 {MonitorRows.Count} 行。");
        _ = PollLoopAsync(period, _pollCts.Token);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanStopPoll))]
    private void StopPolling()
    {
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
        IsPolling = false;
    }

    private int ParsePeriod()
    {
        if (!int.TryParse(PeriodText.Trim(), out int period) || period < MinPeriodMs)
        {
            if (PeriodText.Trim().Length > 0)
            {
                Warn($"轮询周期低于 {MinPeriodMs} ms，已纠正为 {MinPeriodMs} ms。");
            }

            PeriodText = MinPeriodMs.ToString();
            return MinPeriodMs;
        }

        return period;
    }

    private async Task PollLoopAsync(int period, CancellationToken ct)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(period));
            while (!ct.IsCancellationRequested)
            {
                await PollOnceAsync(ct);
                await timer.WaitForNextTickAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常停止
        }
        finally
        {
            RunOnUi(() =>
            {
                IsPolling = false;
                RefreshCommandStates();
            });
        }
    }

    private async Task PollOnceAsync(CancellationToken ct)
    {
        int strLen = ParseStringLength();
        foreach (S7MonitorRow row in MonitorRows.ToList())
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            await _gate.WaitAsync(ct);
            try
            {
                S7ReadResult result = await _adapter.ReadAsync(row.Address, row.Type, strLen, ct);
                row.ValueText = result.ValueText;
                row.ErrorText = string.Empty;
                row.UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
            }
            catch (Exception ex)
            {
                row.ErrorText = ex.Message;
                row.UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
            }
            finally
            {
                _gate.Release();
            }
        }
    }

    private void CheckDropped()
    {
        if (!_adapter.IsConnected)
        {
            RunOnUi(() =>
            {
                StopPolling();
                SetState(ConnectionState.Disconnected, "连接中断：PLC 连接已断开");
                Warn("检测到 S7 连接已掉线。");
            });
        }
    }

    private void OnAdapterDropped(string reason)
    {
        RunOnUi(() =>
        {
            if (State != ConnectionState.Connected)
            {
                return;
            }

            StopPolling();
            SetState(ConnectionState.Disconnected, "连接中断：" + reason);
            Warn("连接中断：" + reason);
        });
    }
}
