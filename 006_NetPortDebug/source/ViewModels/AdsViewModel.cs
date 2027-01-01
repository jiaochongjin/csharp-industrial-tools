using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Ads;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>ADS 访问方式：按符号名 / 按索引组地址。</summary>
public enum AdsAccessMode
{
    Symbol,
    Address
}

/// <summary>监控表行：名称、符号名/地址、类型、当前值、更新时间、错误。</summary>
public sealed partial class AdsMonitorRow : ObservableObject
{
    public string Name { get; init; } = string.Empty;

    public bool IsSymbol { get; init; }

    public string SymbolName { get; init; } = string.Empty;

    public uint Group { get; init; }

    public uint Offset { get; init; }

    public int Size { get; init; }

    public PlcDataType Type { get; init; }

    public string AddressText { get; init; } = string.Empty;

    public string TypeText => Type.ToDisplayName();

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _updateTimeText = string.Empty;

    [ObservableProperty]
    private string _errorText = string.Empty;
}

/// <summary>Beckhoff TwinCAT ADS 调试页：连接、符号读写、按地址读写、周期监控表。</summary>
public sealed partial class AdsViewModel : ProtocolViewModelBase
{
    private const int MinPeriodMs = 100;
    private const int DefaultPeriodMs = 500;
    private const int MaxPeriodMs = 60000;

    private readonly IAdsService _adapter;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _pollCts;
    private int _monitorRowSeq;

    public AdsViewModel(IAppLogService log, IFrameLogService frames, IAdsService adsService)
        : base("TwinCAT ADS", log, frames)
    {
        _adapter = adsService;
        AccessModes = new[]
        {
            new OptionItem<AdsAccessMode>("按符号名", AdsAccessMode.Symbol),
            new OptionItem<AdsAccessMode>("按索引组地址", AdsAccessMode.Address)
        };
        _selectedAccessMode = AccessModes[0];

        GroupOptions = new[]
        {
            new OptionItem<uint>("0x4000 PLC 输入映像 I", 0x4000),
            new OptionItem<uint>("0x4010 PLC 输出映像 Q", 0x4010),
            new OptionItem<uint>("0x4020 PLC 标志存储 M", 0x4020),
            new OptionItem<uint>("0x4030 PLC 保留数据 R", 0x4030),
            new OptionItem<uint>("0x4040 PLC 数据块 DB", 0x4040)
        };
        _selectedGroup = GroupOptions[2];

        TypeOptions = new[]
        {
            new OptionItem<PlcDataType>("Bool", PlcDataType.Bool),
            new OptionItem<PlcDataType>("Int16", PlcDataType.Int16),
            new OptionItem<PlcDataType>("UInt16", PlcDataType.UInt16),
            new OptionItem<PlcDataType>("Int32", PlcDataType.Int32),
            new OptionItem<PlcDataType>("UInt32", PlcDataType.UInt32),
            new OptionItem<PlcDataType>("Float", PlcDataType.Float),
            new OptionItem<PlcDataType>("Double", PlcDataType.Double),
            new OptionItem<PlcDataType>("String", PlcDataType.String),
            new OptionItem<PlcDataType>("Hex（字节数组）", PlcDataType.Hex)
        };
        _selectedType = TypeOptions[2];
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<AdsAccessMode>> AccessModes { get; }

    public IReadOnlyList<OptionItem<uint>> GroupOptions { get; }

    public IReadOnlyList<OptionItem<PlcDataType>> TypeOptions { get; }

    [ObservableProperty]
    private OptionItem<AdsAccessMode> _selectedAccessMode;

    [ObservableProperty]
    private OptionItem<uint> _selectedGroup;

    [ObservableProperty]
    private OptionItem<PlcDataType> _selectedType;

    [ObservableProperty]
    private string _targetNetId = "192.168.1.10.1.1";

    [ObservableProperty]
    private string _portText = "851";

    [ObservableProperty]
    private string _sourceNetId = string.Empty;

    [ObservableProperty]
    private string _timeoutText = "3000";

    [ObservableProperty]
    private string _deviceStateText = string.Empty;

    public bool IsSymbolMode => SelectedAccessMode.Value == AdsAccessMode.Symbol;

    partial void OnSelectedAccessModeChanged(OptionItem<AdsAccessMode> value)
    {
        OnPropertyChanged(nameof(IsSymbolMode));
    }

    partial void OnSelectedGroupChanged(OptionItem<uint> value)
    {
        if (value is not null)
        {
            GroupText = $"0x{value.Value:X}";
        }
    }

    // ===== 符号读写 =====

    [ObservableProperty]
    private string _symbolName = string.Empty;

    [ObservableProperty]
    private string _symbolWriteValue = string.Empty;

    [ObservableProperty]
    private string _symbolValueText = string.Empty;

    [ObservableProperty]
    private string _symbolTypeText = string.Empty;

    [ObservableProperty]
    private string _symbolSizeText = string.Empty;

    [ObservableProperty]
    private string _symbolHexText = string.Empty;

    [ObservableProperty]
    private string _symbolErrorText = string.Empty;

    // ===== 按地址读写 =====

    [ObservableProperty]
    private string _groupText = "0x4020";

    [ObservableProperty]
    private string _offsetText = "0";

    [ObservableProperty]
    private string _sizeText = "4";

    [ObservableProperty]
    private string _addressWriteValue = string.Empty;

    [ObservableProperty]
    private string _addressValueText = string.Empty;

    [ObservableProperty]
    private string _addressHexText = string.Empty;

    [ObservableProperty]
    private string _addressErrorText = string.Empty;

    // ===== 监控表 =====

    public ObservableCollection<AdsMonitorRow> MonitorRows { get; } = new();

    [ObservableProperty]
    private AdsMonitorRow? _selectedRow;

    [ObservableProperty]
    private string _rowNameText = string.Empty;

    [ObservableProperty]
    private string _periodText = DefaultPeriodMs.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private bool _isPolling;

    private bool CanManualIo => IsConnected;

    private bool CanStartPoll => IsConnected && !IsPolling && MonitorRows.Count > 0;

    private bool CanStopPoll => IsPolling;

    private bool CanRemoveRow => SelectedRow is not null;

    private bool CanClearRows => MonitorRows.Count > 0;

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        ReadSymbolCommand.NotifyCanExecuteChanged();
        WriteSymbolCommand.NotifyCanExecuteChanged();
        ReadAddressCommand.NotifyCanExecuteChanged();
        WriteAddressCommand.NotifyCanExecuteChanged();
        AddRowCommand.NotifyCanExecuteChanged();
        RemoveRowCommand.NotifyCanExecuteChanged();
        ClearRowsCommand.NotifyCanExecuteChanged();
        StartPollingCommand.NotifyCanExecuteChanged();
        StopPollingCommand.NotifyCanExecuteChanged();
    }

    protected override async Task ConnectCoreAsync()
    {
        AdsConnectionParams p = ParseParams();
        await _adapter.ConnectAsync(p, CancellationToken.None);
        try
        {
            AdsDeviceStateInfo state = await _adapter.ReadDeviceStateAsync(CancellationToken.None);
            DeviceStateText = state.DisplayText;
            SetState(ConnectionState.Connected, $"已连接 {_adapter.RemoteEndpoint}（{state.DisplayText}）");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"ADS 连接建立，{state.DisplayText}");
            Info($"连接成功：{_adapter.RemoteEndpoint}，{state.DisplayText}");
        }
        catch (Exception ex)
        {
            // 状态读取失败不阻断连接
            DeviceStateText = "状态读取失败";
            SetState(ConnectionState.Connected, $"已连接 {_adapter.RemoteEndpoint}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "ADS 连接建立");
            Warn("读取设备状态失败：" + DescribeError(ex));
        }
    }

    protected override async Task DisconnectCoreAsync()
    {
        StopPolling();
        await _adapter.DisconnectAsync(CancellationToken.None);
        DeviceStateText = string.Empty;
    }

    protected override void DisposeCore()
    {
        StopPolling();
        _adapter.Dispose();
        _gate.Dispose();
    }

    private AdsConnectionParams ParseParams()
    {
        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new ArgumentException("ADS 端口必须是 1–65535 之间的整数（PLC 运行时 851，NC 500，IO 300）。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout is < 50 or > 60000)
        {
            throw new ArgumentException("超时时间必须在 50–60000 ms 之间。");
        }

        return new AdsConnectionParams
        {
            TargetNetId = TargetNetId.Trim(),
            Port = port,
            SourceNetId = SourceNetId.Trim(),
            TimeoutMs = timeout
        };
    }

    // ===== 符号读写 =====

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task ReadSymbolAsync()
    {
        await _gate.WaitAsync();
        try
        {
            AdsReadResult result = await _adapter.ReadSymbolAsync(SymbolName, CancellationToken.None);
            SymbolValueText = result.ValueText;
            SymbolTypeText = result.TypeName;
            SymbolSizeText = result.ByteSize > 0 ? $"{result.ByteSize} 字节" : string.Empty;
            SymbolHexText = result.HexText;
            SymbolErrorText = string.Empty;
            Debug($"读取符号 {SymbolName.Trim()} = {result.ValueText}（{result.TypeName}，{result.ByteSize} 字节）");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"读取符号 {SymbolName.Trim()} → {result.ValueText}");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SymbolValueText = string.Empty;
            SymbolTypeText = string.Empty;
            SymbolSizeText = string.Empty;
            SymbolHexText = string.Empty;
            SymbolErrorText = msg;
            Error("读取符号失败：" + msg);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "读取符号失败：" + msg, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task WriteSymbolAsync()
    {
        if (string.IsNullOrWhiteSpace(SymbolWriteValue))
        {
            Warn("请输入要写入的值。");
            return;
        }

        await _gate.WaitAsync();
        try
        {
            await _adapter.WriteSymbolAsync(SymbolName, SymbolWriteValue.Trim(), CancellationToken.None);
            Info($"写入符号 {SymbolName.Trim()} = {SymbolWriteValue.Trim()}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"写入符号 {SymbolName.Trim()} = {SymbolWriteValue.Trim()}");
            await ReadSymbolOnceAsync();
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SymbolErrorText = msg;
            Error("写入符号失败：" + msg);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "写入符号失败：" + msg, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ReadSymbolOnceAsync()
    {
        try
        {
            AdsReadResult result = await _adapter.ReadSymbolAsync(SymbolName, CancellationToken.None);
            SymbolValueText = result.ValueText;
            SymbolTypeText = result.TypeName;
            SymbolSizeText = result.ByteSize > 0 ? $"{result.ByteSize} 字节" : string.Empty;
            SymbolHexText = result.HexText;
            SymbolErrorText = string.Empty;
        }
        catch (Exception ex)
        {
            SymbolErrorText = DescribeError(ex);
        }
    }

    // ===== 按地址读写 =====

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task ReadAddressAsync()
    {
        if (!TryParseAddress(out uint group, out uint offset, out int size, out string addrError))
        {
            AddressErrorText = addrError;
            Warn(addrError);
            return;
        }

        await _gate.WaitAsync();
        try
        {
            AdsReadResult result = await _adapter.ReadByAddressAsync(group, offset, size, SelectedType.Value, CancellationToken.None);
            AddressValueText = result.ValueText;
            AddressHexText = result.HexText;
            AddressErrorText = string.Empty;
            Debug($"读取地址 0x{group:X}.{offset}（{size} 字节）= {result.ValueText}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"读取地址 0x{group:X}.{offset} → {result.ValueText}");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            AddressValueText = string.Empty;
            AddressHexText = string.Empty;
            AddressErrorText = msg;
            Error("按地址读取失败：" + msg);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "按地址读取失败：" + msg, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task WriteAddressAsync()
    {
        if (!TryParseAddress(out uint group, out uint offset, out int size, out string addrError))
        {
            AddressErrorText = addrError;
            Warn(addrError);
            return;
        }

        byte[] data;
        try
        {
            data = ValueCodec.ParseTyped(AddressWriteValue, SelectedType.Value, littleEndian: true);
        }
        catch (Exception ex)
        {
            AddressErrorText = $"写入值解析失败：{ex.Message}";
            Warn(AddressErrorText);
            return;
        }

        await _gate.WaitAsync();
        try
        {
            await _adapter.WriteByAddressAsync(group, offset, data, CancellationToken.None);
            Info($"写入地址 0x{group:X}.{offset}，{data.Length} 字节");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"写入地址 0x{group:X}.{offset}，{data.Length} 字节");
            await ReadAddressOnceAsync(group, offset, size);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            AddressErrorText = msg;
            Error("按地址写入失败：" + msg);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "按地址写入失败：" + msg, isError: true);
            CheckDropped();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ReadAddressOnceAsync(uint group, uint offset, int size)
    {
        try
        {
            AdsReadResult result = await _adapter.ReadByAddressAsync(group, offset, size, SelectedType.Value, CancellationToken.None);
            AddressValueText = result.ValueText;
            AddressHexText = result.HexText;
            AddressErrorText = string.Empty;
        }
        catch (Exception ex)
        {
            AddressErrorText = DescribeError(ex);
        }
    }

    private bool TryParseAddress(out uint group, out uint offset, out int size, out string error)
    {
        group = 0;
        offset = 0;
        size = 0;

        if (!TryParseUint(GroupText, out group))
        {
            error = "Group（索引组）无效：支持十进制或 0x 十六进制，如 0x4020。";
            return false;
        }

        if (!TryParseUint(OffsetText, out offset))
        {
            error = "Offset（偏移）无效：支持十进制或 0x 十六进制。";
            return false;
        }

        if (!int.TryParse(SizeText.Trim(), out size) || size is < 1 or > 65536)
        {
            error = "Size（字节长度）须为 1–65536 之间的整数。";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryParseUint(string? text, out uint value)
    {
        string v = (text ?? string.Empty).Trim();
        if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(v[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        return uint.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    // ===== 监控表 =====

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private void AddRow()
    {
        if (IsSymbolMode)
        {
            if (string.IsNullOrWhiteSpace(SymbolName))
            {
                Warn("请输入符号名后再添加监控行。");
                return;
            }

            _monitorRowSeq++;
            var row = new AdsMonitorRow
            {
                Name = string.IsNullOrWhiteSpace(RowNameText) ? $"变量{_monitorRowSeq}" : RowNameText.Trim(),
                IsSymbol = true,
                SymbolName = SymbolName.Trim(),
                AddressText = SymbolName.Trim(),
                Type = SelectedType.Value
            };
            MonitorRows.Add(row);
        }
        else
        {
            if (!TryParseAddress(out uint group, out uint offset, out int size, out string addrError))
            {
                Warn(addrError);
                return;
            }

            _monitorRowSeq++;
            var row = new AdsMonitorRow
            {
                Name = string.IsNullOrWhiteSpace(RowNameText) ? $"变量{_monitorRowSeq}" : RowNameText.Trim(),
                IsSymbol = false,
                Group = group,
                Offset = offset,
                Size = size,
                Type = SelectedType.Value,
                AddressText = $"0x{group:X}.{offset}"
            };
            MonitorRows.Add(row);
        }

        RowNameText = string.Empty;
        SelectedRow = MonitorRows[^1];
        RefreshCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveRow))]
    private void RemoveRow()
    {
        if (SelectedRow is not null)
        {
            MonitorRows.Remove(SelectedRow);
            SelectedRow = null;
            RefreshCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanClearRows))]
    private void ClearRows()
    {
        MonitorRows.Clear();
        SelectedRow = null;
        RefreshCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanStartPoll))]
    private async Task StartPollingAsync()
    {
        int period = ParsePeriod();
        _pollCts = new CancellationTokenSource();
        IsPolling = true;
        RefreshCommandStates();
        Info($"开始周期监控，周期 {period} ms，共 {MonitorRows.Count} 行。");
        Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"开始周期监控（{period} ms）");
        _ = PollLoopAsync(period, _pollCts.Token);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanStopPoll))]
    private void StopPolling()
    {
        if (_pollCts is null && !IsPolling)
        {
            return;
        }

        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
        IsPolling = false;
        RefreshCommandStates();
    }

    private int ParsePeriod()
    {
        if (!int.TryParse(PeriodText.Trim(), out int period) || period < MinPeriodMs)
        {
            if (PeriodText.Trim().Length > 0)
            {
                Warn($"轮询周期低于 {MinPeriodMs} ms，已纠正为 {MinPeriodMs} ms。");
            }

            PeriodText = MinPeriodMs.ToString(CultureInfo.InvariantCulture);
            return MinPeriodMs;
        }

        if (period > MaxPeriodMs)
        {
            Warn($"轮询周期超出 {MaxPeriodMs} ms，已纠正为 {MaxPeriodMs} ms。");
            PeriodText = MaxPeriodMs.ToString(CultureInfo.InvariantCulture);
            return MaxPeriodMs;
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
        foreach (AdsMonitorRow row in MonitorRows.ToList())
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            await _gate.WaitAsync(ct);
            try
            {
                AdsReadResult result = row.IsSymbol
                    ? await _adapter.ReadSymbolAsync(row.SymbolName, ct)
                    : await _adapter.ReadByAddressAsync(row.Group, row.Offset, row.Size, row.Type, ct);
                RunOnUi(() =>
                {
                    row.ValueText = result.ValueText;
                    row.ErrorText = string.Empty;
                    row.UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
                });
            }
            catch (Exception ex)
            {
                string msg = DescribeError(ex);
                RunOnUi(() =>
                {
                    row.ErrorText = msg;
                    row.UpdateTimeText = DateTime.Now.ToString("HH:mm:ss.fff");
                });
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
                SetState(ConnectionState.Disconnected, "连接中断：ADS 连接已断开");
                Warn("检测到 ADS 连接已掉线。");
            });
        }
    }
}
