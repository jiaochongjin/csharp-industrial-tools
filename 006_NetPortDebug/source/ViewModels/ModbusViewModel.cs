using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Modbus;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>Modbus 从站已连接主站客户端：对端地址 + 连接时间。</summary>
public sealed class ModbusServerClientRow
{
    public ModbusServerClientRow(string remoteEndpoint, string connectedAtText)
    {
        RemoteEndpoint = remoteEndpoint;
        ConnectedAtText = connectedAtText;
    }

    public string RemoteEndpoint { get; }

    public string ConnectedAtText { get; }
}

/// <summary>从站保持寄存器表行：地址 + 可编辑的当前值（写回从站缓冲区）。</summary>
/// <summary>从站数据区表行：地址（0x / 十进制）、当前值（十进制或开关状态 / 0x）、修改值输入框。</summary>
public sealed partial class ModbusRegisterRow : ObservableObject
{
    private readonly Action<ModbusRegisterRow, string> _apply;
    private bool _syncing;

    public ModbusRegisterRow(ushort address, bool isBit, Action<ModbusRegisterRow, string> apply)
    {
        Address = address;
        IsBit = isBit;
        _apply = apply;
    }

    public ushort Address { get; }

    /// <summary>是否位区（线圈 / 离散输入）。</summary>
    public bool IsBit { get; }

    /// <summary>十进制地址。</summary>
    public string AddressText => Address.ToString(CultureInfo.InvariantCulture);

    /// <summary>十六进制地址（0x0000 形式）。</summary>
    public string AddressHexText => "0x" + Address.ToString("X4", CultureInfo.InvariantCulture);

    /// <summary>数据区当前值（与从站缓冲区同步）：寄存器为十进制，位为 1/0。</summary>
    [ObservableProperty]
    private string _valueText = "0";

    /// <summary>当前值显示：寄存器十进制，位显示 ON / OFF 开关状态。</summary>
    public string ValueDisplayText => IsBit ? (ValueText == "1" ? "ON" : "OFF") : ValueText;

    /// <summary>当前值十六进制显示（位区显示 —）。</summary>
    public string ValueHexText => IsBit
        ? "—"
        : ushort.TryParse(ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort v)
            ? "0x" + v.ToString("X4", CultureInfo.InvariantCulture)
            : "—";

    /// <summary>位区是否为 ON（供状态着色）。</summary>
    public bool IsOn => IsBit && ValueText == "1";

    /// <summary>表格「修改值」列输入文本（失焦或回车生效，写回从站缓冲区后回显）。</summary>
    [ObservableProperty]
    private string _editText = "0";

    /// <summary>由缓冲区同步值（同时刷新编辑框，不触发写回）。</summary>
    public void ApplyFromBuffer(string text)
    {
        _syncing = true;
        try
        {
            ValueText = text;
            EditText = text;
        }
        finally
        {
            _syncing = false;
        }
    }

    partial void OnValueTextChanged(string value)
    {
        OnPropertyChanged(nameof(ValueDisplayText));
        OnPropertyChanged(nameof(ValueHexText));
        OnPropertyChanged(nameof(IsOn));
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        try
        {
            EditText = value;
        }
        finally
        {
            _syncing = false;
        }

        _apply(this, value);
    }

    partial void OnEditTextChanged(string value)
    {
        if (!_syncing)
        {
            _apply(this, value);
        }
    }
}

/// <summary>监控表行：名称、区域、地址、类型、字节序、当前值、更新时间、错误。</summary>
public sealed partial class ModbusMonitorRow : ObservableObject
{
    public string Name { get; init; } = string.Empty;

    public ModbusArea Area { get; init; }

    public ushort Address { get; init; }

    public PlcDataType Type { get; init; }

    public ModbusWordOrder Order { get; init; }

    public int Count { get; init; }

    public string AddressText { get; init; } = string.Empty;

    public string AreaText => Area.ToDisplayName();

    public string TypeText => Type.ToDisplayName();

    public string OrderText => Order.ToDisplayName();

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _updateTimeText = string.Empty;

    [ObservableProperty]
    private string _errorText = string.Empty;
}

/// <summary>Modbus TCP 调试页：主站读写 + 从站模拟、周期监控表。</summary>
public sealed partial class ModbusViewModel : ProtocolViewModelBase
{
    private const int MinPeriodMs = 50;
    private const int DefaultPeriodMs = 500;
    private const int MaxPeriodMs = 60000;

    private readonly IModbusMasterService _master;
    private readonly IModbusServerService _slave;

    private CancellationTokenSource? _sessionCts;
    private CancellationTokenSource? _pollCts;
    private CancellationTokenSource? _slaveStatsCts;
    private int _monitorRowSeq;

    public ModbusViewModel(IAppLogService log, IFrameLogService frames, IModbusMasterService masterService, IModbusServerService serverService)
        : base("Modbus TCP", log, frames)
    {
        _master = masterService;
        _slave = serverService;
        RunModes = new[]
        {
            new OptionItem<ModbusRunMode>("主站读写", ModbusRunMode.Master),
            new OptionItem<ModbusRunMode>("从站模拟", ModbusRunMode.Slave)
        };
        _selectedRunMode = RunModes[0];

        AreaOptions = new[]
        {
            new OptionItem<ModbusArea>("线圈（01）", ModbusArea.Coil),
            new OptionItem<ModbusArea>("离散输入（02）", ModbusArea.DiscreteInput),
            new OptionItem<ModbusArea>("保持寄存器（03）", ModbusArea.HoldingRegister),
            new OptionItem<ModbusArea>("输入寄存器（04）", ModbusArea.InputRegister)
        };
        _selectedArea = AreaOptions[2];

        BasisOptions = new[]
        {
            new OptionItem<bool>("0 基偏移", false),
            new OptionItem<bool>("PLC 基（4xxxx/3xxxx/0xxxx/1xxxx）", true)
        };
        _selectedBasis = BasisOptions[0];

        TypeOptions = new[]
        {
            new OptionItem<PlcDataType>("Bool", PlcDataType.Bool),
            new OptionItem<PlcDataType>("UInt16", PlcDataType.UInt16),
            new OptionItem<PlcDataType>("Int16", PlcDataType.Int16),
            new OptionItem<PlcDataType>("UInt32", PlcDataType.UInt32),
            new OptionItem<PlcDataType>("Int32", PlcDataType.Int32),
            new OptionItem<PlcDataType>("UInt64", PlcDataType.UInt64),
            new OptionItem<PlcDataType>("Int64", PlcDataType.Int64),
            new OptionItem<PlcDataType>("Float", PlcDataType.Float),
            new OptionItem<PlcDataType>("Double", PlcDataType.Double),
            new OptionItem<PlcDataType>("String", PlcDataType.String)
        };
        _selectedType = TypeOptions[1];

        OrderOptions = new[]
        {
            new OptionItem<ModbusWordOrder>("ABCD（大端）", ModbusWordOrder.Abcd),
            new OptionItem<ModbusWordOrder>("DCBA（小端）", ModbusWordOrder.Dcba),
            new OptionItem<ModbusWordOrder>("BADC（字交换）", ModbusWordOrder.Badc),
            new OptionItem<ModbusWordOrder>("CDAB（字节交换）", ModbusWordOrder.Cdab)
        };
        _selectedOrder = OrderOptions[0];
        _selectedSlaveArea = AreaOptions[2];
        RebuildSlaveRows();
    }

    // ===== 从站数据区（四类数据区实时可见、可直接修改） =====

    private const int SlaveDefaultRowCount = 32;
    private const int SlaveMaxRowCount = 128;
    private bool _syncingSlaveRegisters;

    /// <summary>从站模拟当前查看/编辑的数据区（线圈 / 离散输入 / 保持寄存器 / 输入寄存器）。</summary>
    [ObservableProperty]
    private OptionItem<ModbusArea> _selectedSlaveArea;

    [ObservableProperty]
    private string _slaveStartAddressText = "0";

    [ObservableProperty]
    private string _slaveRowCountText = "32";

    [ObservableProperty]
    private string _slaveAreaInfoText = "从站未启动";

    /// <summary>从站数据区表行（地址 + 当前值；随主站写入/轮询实时刷新，可直接编辑写回从站缓冲区）。</summary>
    public ObservableCollection<ModbusRegisterRow> SlaveRegisters { get; } = new();

    /// <summary>未运行从站模拟时数据区表只读。</summary>
    public bool SlaveRegisterReadOnly => !(IsConnected && IsSlaveMode);

    /// <summary>从站数据区表「修改值」列是否可编辑（取 SlaveRegisterReadOnly 的反值，供 DataGrid 单元格绑定）。</summary>
    public bool SlaveRegisterEditable => !SlaveRegisterReadOnly;

    /// <summary>从站当前已连接的主站客户端列表（对端地址 + 连接时间，500 ms 刷新）。</summary>
    public ObservableCollection<ModbusServerClientRow> SlaveClients { get; } = new();

    partial void OnSelectedSlaveAreaChanged(OptionItem<ModbusArea> value) => RebuildSlaveRows();

    partial void OnSlaveStartAddressTextChanged(string value) => RebuildSlaveRows();

    partial void OnSlaveRowCountTextChanged(string value) => RebuildSlaveRows();

    /// <summary>按所选数据区、起始地址与行数重建地址行，并立即同步当前值。</summary>
    private void RebuildSlaveRows()
    {
        if (SelectedSlaveArea is null)
        {
            return;
        }

        if (!int.TryParse(SlaveStartAddressText.Trim(), out int start) || start < 0)
        {
            start = 0;
        }

        if (!int.TryParse(SlaveRowCountText.Trim(), out int count) || count < 1)
        {
            count = SlaveDefaultRowCount;
        }

        if (count > SlaveMaxRowCount)
        {
            count = SlaveMaxRowCount;
        }

        _syncingSlaveRegisters = true;
        try
        {
            SlaveRegisters.Clear();
            for (int i = 0; i < count; i++)
            {
                int address = start + i;
                if (address > ushort.MaxValue)
                {
                    break;
                }

                SlaveRegisters.Add(new ModbusRegisterRow((ushort)address, SelectedSlaveArea.Value is ModbusArea.Coil or ModbusArea.DiscreteInput, OnSlaveRegisterEdited));
            }
        }
        finally
        {
            _syncingSlaveRegisters = false;
        }

        SyncSlaveRegisters(force: true);
    }

    private void SyncSlaveClients()
    {
        IReadOnlyList<ModbusServerClientInfo> clients = _slave.IsRunning ? _slave.GetConnectedClients() : Array.Empty<ModbusServerClientInfo>();
        for (int i = SlaveClients.Count - 1; i >= 0; i--)
        {
            ModbusServerClientRow row = SlaveClients[i];
            bool exists = clients.Any(c => c.RemoteEndpoint == row.RemoteEndpoint && c.ConnectedAt.ToString("HH:mm:ss") == row.ConnectedAtText);
            if (!exists)
            {
                SlaveClients.RemoveAt(i);
            }
        }

        foreach (ModbusServerClientInfo client in clients)
        {
            string time = client.ConnectedAt.ToString("HH:mm:ss");
            bool exists = SlaveClients.Any(r => r.RemoteEndpoint == client.RemoteEndpoint && r.ConnectedAtText == time);
            if (!exists)
            {
                SlaveClients.Add(new ModbusServerClientRow(client.RemoteEndpoint, time));
            }
        }
    }

    private void OnSlaveRegisterEdited(ModbusRegisterRow row, string text)
    {
        if (_syncingSlaveRegisters)
        {
            return;
        }

        if (!IsConnected || !IsSlaveMode || !_slave.IsRunning || SelectedSlaveArea is null)
        {
            SyncSlaveRegisters(force: true);
            return;
        }

        ModbusArea area = SelectedSlaveArea.Value;
        string input = (text ?? string.Empty).Trim();

        if (area is ModbusArea.Coil or ModbusArea.DiscreteInput)
        {
            string lowered = input.ToLowerInvariant();
            bool bit;
            if (lowered is "1" or "true" or "on")
            {
                bit = true;
            }
            else if (lowered is "0" or "false" or "off")
            {
                bit = false;
            }
            else
            {
                Warn($"{area.ToDisplayName()} 地址 {row.Address} 的值“{input}”不是有效的位值（可用 1/0、true/false、ON/OFF），已恢复原值。");
                SyncSlaveRegisters(force: true);
                return;
            }

            try
            {
                _slave.WriteBitValue(area, ParseUnit(SlaveUnitIdText), row.Address, bit);
                Info($"从站{area.ToDisplayName()} {row.Address} 已修改为 {(bit ? 1 : 0)}");
                SyncSlaveRegisters(force: true);
            }
            catch (Exception ex)
            {
                Warn($"写入从站{area.ToDisplayName()} {row.Address} 失败：{DescribeError(ex)}");
                SyncSlaveRegisters(force: true);
            }

            return;
        }

        bool parsed = ushort.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort value);
        if (!parsed && input.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            parsed = ushort.TryParse(input[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        if (!parsed)
        {
            Warn($"{area.ToDisplayName()} 地址 {row.Address} 的值“{input}”不是有效的 0–65535 整数（支持十进制或 0x 十六进制），已恢复原值。");
            SyncSlaveRegisters(force: true);
            return;
        }

        try
        {
            _slave.WriteRegisterValue(area, ParseUnit(SlaveUnitIdText), row.Address, value);
            Info($"从站{area.ToDisplayName()} {row.Address} 已修改为 {value}（0x{value:X4}）");
            SyncSlaveRegisters(force: true);
        }
        catch (Exception ex)
        {
            Warn($"写入从站{area.ToDisplayName()} {row.Address} 失败：{DescribeError(ex)}");
            SyncSlaveRegisters(force: true);
        }
    }

    private void SyncSlaveRegisters(bool force = false)
    {
        if (SelectedSlaveArea is null || SlaveRegisters.Count == 0)
        {
            return;
        }

        if (!_slave.IsRunning)
        {
            return;
        }

        byte unit;
        try
        {
            unit = ParseUnit(SlaveUnitIdText);
        }
        catch
        {
            return;
        }

        ModbusArea area = SelectedSlaveArea.Value;
        bool isBit = area is ModbusArea.Coil or ModbusArea.DiscreteInput;
        int start = SlaveRegisters[0].Address;
        int count = SlaveRegisters.Count;
        string[] texts;
        int capacity;
        try
        {
            if (isBit)
            {
                bool[] bits = _slave.ReadBits(area, unit, start, count);
                texts = bits.Select(b => b ? "1" : "0").ToArray();
            }
            else
            {
                ushort[] values = _slave.ReadRegisters(area, unit, start, count);
                texts = values.Select(v => v.ToString(CultureInfo.InvariantCulture)).ToArray();
            }

            capacity = _slave.GetAreaCapacity(area, unit);
        }
        catch
        {
            return;
        }

        _syncingSlaveRegisters = true;
        try
        {
            for (int i = 0; i < texts.Length && i < SlaveRegisters.Count; i++)
            {
                if (force || SlaveRegisters[i].ValueText != texts[i])
                {
                    SlaveRegisters[i].ApplyFromBuffer(texts[i]);
                }
            }
        }
        finally
        {
            _syncingSlaveRegisters = false;
        }

        int last = start + count - 1;
        SlaveAreaInfoText = capacity > 0
            ? $"{area.ToDisplayName()}：显示地址 {start}–{last}，数据区容量 {capacity}（地址 0–{capacity - 1}）"
            : $"{area.ToDisplayName()}：显示地址 {start}–{last}";
    }

    // ===== 模式与连接参数 =====

    public IReadOnlyList<OptionItem<ModbusRunMode>> RunModes { get; }

    public IReadOnlyList<OptionItem<ModbusArea>> AreaOptions { get; }

    public IReadOnlyList<OptionItem<bool>> BasisOptions { get; }

    public IReadOnlyList<OptionItem<PlcDataType>> TypeOptions { get; }

    public IReadOnlyList<OptionItem<ModbusWordOrder>> OrderOptions { get; }

    [ObservableProperty]
    private OptionItem<ModbusRunMode> _selectedRunMode;

    [ObservableProperty]
    private OptionItem<ModbusArea> _selectedArea;

    [ObservableProperty]
    private OptionItem<bool> _selectedBasis;

    [ObservableProperty]
    private OptionItem<PlcDataType> _selectedType;

    [ObservableProperty]
    private OptionItem<ModbusWordOrder> _selectedOrder;

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "502";

    [ObservableProperty]
    private string _unitIdText = "1";

    [ObservableProperty]
    private string _timeoutText = "1000";

    [ObservableProperty]
    private string _slavePortText = "502";

    [ObservableProperty]
    private string _slaveUnitIdText = "1";

    public bool IsMasterMode => SelectedRunMode.Value == ModbusRunMode.Master;

    public bool IsSlaveMode => !IsMasterMode;

    private byte CurrentUnit => IsMasterMode ? ParseUnit(UnitIdText) : ParseUnit(SlaveUnitIdText);

    partial void OnSelectedRunModeChanged(OptionItem<ModbusRunMode> value)
    {
        OnPropertyChanged(nameof(IsMasterMode));
        OnPropertyChanged(nameof(IsSlaveMode));
        if (value is null)
        {
            return;
        }

        if (IsConnected)
        {
            _ = TeardownAsync();
            SetState(ConnectionState.Disconnected, "未连接");
        }
    }

    // ===== 读写面板 =====

    [ObservableProperty]
    private string _addressText = "0";

    [ObservableProperty]
    private string _countText = "10";

    [ObservableProperty]
    private string _writeValueText = "100";

    [ObservableProperty]
    private bool _writeCoilValue;

    [ObservableProperty]
    private string _lastResultText = string.Empty;

    [ObservableProperty]
    private string _lastResultHex = string.Empty;

    [ObservableProperty]
    private bool _hasResultError;

    private bool CanOperate => IsConnected && IsMasterMode;

    // ===== 监控表 =====

    public ObservableCollection<ModbusMonitorRow> MonitorRows { get; } = new();

    [ObservableProperty]
    private ModbusMonitorRow? _selectedRow;

    [ObservableProperty]
    private string _periodText = DefaultPeriodMs.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private bool _isPolling;

    private bool CanStartPoll => IsConnected && IsMasterMode && !IsPolling && MonitorRows.Count > 0;

    private bool CanStopPoll => IsPolling;

    private bool CanRemoveRow => SelectedRow is not null;

    private bool CanClearRows => MonitorRows.Count > 0;

    // ===== 从站模拟参数与统计 =====

    [ObservableProperty]
    private string _coilCountText = "100";

    [ObservableProperty]
    private string _discreteCountText = "100";

    [ObservableProperty]
    private string _holdingCountText = "100";

    [ObservableProperty]
    private string _inputCountText = "100";

    [ObservableProperty]
    private string _slaveConnectionCountText = "0";

    [ObservableProperty]
    private string _slaveWriteCountText = "0";

    [ObservableProperty]
    private string _slaveLastAccessText = "暂无访问";

    private bool CanFillTest => IsConnected && IsSlaveMode;

    protected override async Task ConnectCoreAsync()
    {
        _sessionCts?.Cancel();
        _sessionCts?.Dispose();
        _sessionCts = new CancellationTokenSource();

        if (IsMasterMode)
        {
            string host = Host.Trim();
            int port = ParsePort(PortText);
            byte unit = ParseUnit(UnitIdText);
            int timeout = ParseTimeout(TimeoutText);

            await _master.ConnectAsync(host, port, unit, timeout, _sessionCts.Token);
            SetState(ConnectionState.Connected, $"已连接 {host}:{port}（Unit ID {unit}）");
            Frames.AddInfo("Modbus", $"{host}:{port}", $"主站连接成功，Unit ID {unit}");
            Info($"连接成功：{host}:{port}，Unit ID {unit}，超时 {timeout} ms");
        }
        else
        {
            int port = ParsePort(SlavePortText);
            byte unit = ParseUnit(SlaveUnitIdText);

            _slave.Changed += OnSlaveChanged;
            _slave.Start(port, unit);
            SetState(ConnectionState.Connected, $"从站监听中 0.0.0.0:{port}（Unit ID {unit}）");
            Frames.AddInfo("Modbus", $"0.0.0.0:{port}", $"从站监听启动，Unit ID {unit}");
            Info($"从站监听启动：端口 {port}，Unit ID {unit}");
            RefreshSlaveStats();
            SyncSlaveRegisters(force: true);
            StartSlaveStatsLoop();
        }
    }

    protected override Task DisconnectCoreAsync() => TeardownAsync();

    protected override void DisposeCore()
    {
        StopPolling();
        StopSlaveStatsLoop();
        _sessionCts?.Cancel();
        _sessionCts?.Dispose();
        _master.Dispose();
        _slave.Dispose();
    }

    private async Task TeardownAsync()
    {
        StopPolling();
        StopSlaveStatsLoop();
        CancellationTokenSource? sessionCts = _sessionCts;
        _sessionCts = null;
        sessionCts?.Cancel();

        if (IsMasterMode)
        {
            await _master.DisconnectAsync(CancellationToken.None);
        }
        else
        {
            _slave.Changed -= OnSlaveChanged;
            _slave.Stop();
            RunOnUi(() =>
            {
                SlaveConnectionCountText = "0";
                SlaveWriteCountText = "0";
                SlaveLastAccessText = "暂无访问";
                SlaveClients.Clear();
            });
        }

        sessionCts?.Dispose();
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        ReadCommand.NotifyCanExecuteChanged();
        WriteSingleCoilCommand.NotifyCanExecuteChanged();
        WriteMultipleCoilsCommand.NotifyCanExecuteChanged();
        WriteSingleRegisterCommand.NotifyCanExecuteChanged();
        WriteMultipleRegistersCommand.NotifyCanExecuteChanged();
        AddMonitorRowCommand.NotifyCanExecuteChanged();
        RemoveMonitorRowCommand.NotifyCanExecuteChanged();
        ClearMonitorRowsCommand.NotifyCanExecuteChanged();
        StartPollingCommand.NotifyCanExecuteChanged();
        StopPollingCommand.NotifyCanExecuteChanged();
        FillTestValuesCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SlaveRegisterReadOnly));
        OnPropertyChanged(nameof(SlaveRegisterEditable));
    }

    // ===== 主站读写 =====

    [RelayCommand(CanExecute = nameof(CanOperate))]
    private async Task ReadAsync()
    {
        ModbusArea area = SelectedArea.Value;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            SetResult(addrError, string.Empty, isError: true);
            Warn(addrError);
            return;
        }

        int max = ModbusTypes.MaxReadCount(area);
        if (!ushort.TryParse(CountText.Trim(), out ushort count) || count < 1 || count > max)
        {
            string msg = $"读取数量须为 1–{max} 之间的整数。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte unit = CurrentUnit;
        byte[] data;
        try
        {
            data = area switch
            {
                ModbusArea.Coil => await _master.ReadCoilsAsync(unit, address, count, _sessionCts!.Token),
                ModbusArea.DiscreteInput => await _master.ReadDiscreteInputsAsync(unit, address, count, _sessionCts!.Token),
                ModbusArea.HoldingRegister => await _master.ReadHoldingRegistersAsync(unit, address, count, _sessionCts!.Token),
                _ => await _master.ReadInputRegistersAsync(unit, address, count, _sessionCts!.Token)
            };
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetResult(msg, string.Empty, isError: true);
            Error($"读取失败：{msg}");
            Frames.AddInfo("Modbus", _master.RemoteEndpoint, "读取失败：" + msg, isError: true);
            return;
        }

        string hex = ValueCodec.ToHex(data);
        string display = area is ModbusArea.Coil or ModbusArea.DiscreteInput
            ? string.Join(" ", UnpackCoils(data, count).Select(b => b ? "1" : "0"))
            : DecodeRegisters(data, SelectedType.Value, SelectedOrder.Value);

        SetResult(display, hex, isError: false);
        Debug($"读取成功：{area.ToDisplayName()} 地址 {address}，{count} 点，{data.Length} 字节");
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, $"读取 {area.ToDisplayName()} 地址 {address}，{count} 点");
    }

    [RelayCommand(CanExecute = nameof(CanOperate))]
    private async Task WriteSingleCoilAsync()
    {
        ModbusArea area = ModbusArea.Coil;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            SetResult(addrError, string.Empty, isError: true);
            Warn(addrError);
            return;
        }

        byte unit = CurrentUnit;
        try
        {
            await _master.WriteSingleCoilAsync(unit, address, WriteCoilValue, _sessionCts!.Token);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetResult(msg, string.Empty, isError: true);
            Error($"写单线圈失败：{msg}");
            Frames.AddInfo("Modbus", _master.RemoteEndpoint, "写单线圈失败：" + msg, isError: true);
            return;
        }

        string summary = $"写单线圈 地址 {address} = {(WriteCoilValue ? "ON" : "OFF")}";
        SetResult(summary, string.Empty, isError: false);
        Info(summary);
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, summary);
    }

    [RelayCommand(CanExecute = nameof(CanOperate))]
    private async Task WriteMultipleCoilsAsync()
    {
        ModbusArea area = ModbusArea.Coil;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            SetResult(addrError, string.Empty, isError: true);
            Warn(addrError);
            return;
        }

        bool[] values;
        try
        {
            values = ParseBools(WriteValueText);
        }
        catch (Exception ex)
        {
            SetResult(ex.Message, string.Empty, isError: true);
            Warn(ex.Message);
            return;
        }

        if (values.Length > 1968)
        {
            string msg = "多线圈写入数量最多 1968 个。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte unit = CurrentUnit;
        try
        {
            await _master.WriteMultipleCoilsAsync(unit, address, values, _sessionCts!.Token);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetResult(msg, string.Empty, isError: true);
            Error($"写多线圈失败：{msg}");
            Frames.AddInfo("Modbus", _master.RemoteEndpoint, "写多线圈失败：" + msg, isError: true);
            return;
        }

        string summary = $"写多线圈 地址 {address}，{values.Length} 个值";
        SetResult(summary, string.Empty, isError: false);
        Info(summary);
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, summary);
    }

    [RelayCommand(CanExecute = nameof(CanOperate))]
    private async Task WriteSingleRegisterAsync()
    {
        ModbusArea area = ModbusArea.HoldingRegister;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            SetResult(addrError, string.Empty, isError: true);
            Warn(addrError);
            return;
        }

        PlcDataType type = SelectedType.Value;
        if (type is not (PlcDataType.UInt16 or PlcDataType.Int16))
        {
            string msg = "单寄存器写入仅支持 UInt16 / Int16 类型。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte[] wire;
        try
        {
            byte[] abcd = ValueCodec.ParseTyped(WriteValueText, type, littleEndian: false);
            wire = ModbusTypes.Rearrange(abcd, SelectedOrder.Value);
        }
        catch (Exception ex)
        {
            string msg = $"写入值解析失败：{ex.Message}";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        if (wire.Length < 2)
        {
            string msg = "单寄存器写入需要 2 字节数据。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte unit = CurrentUnit;
        try
        {
            await _master.WriteSingleRegisterAsync(unit, address, wire, _sessionCts!.Token);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetResult(msg, string.Empty, isError: true);
            Error($"写单寄存器失败：{msg}");
            Frames.AddInfo("Modbus", _master.RemoteEndpoint, "写单寄存器失败：" + msg, isError: true);
            return;
        }

        string summary = $"写单寄存器 地址 {address} = {WriteValueText.Trim()}";
        SetResult(summary, ValueCodec.ToHex(wire), isError: false);
        Info(summary);
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, summary);
    }

    [RelayCommand(CanExecute = nameof(CanOperate))]
    private async Task WriteMultipleRegistersAsync()
    {
        ModbusArea area = ModbusArea.HoldingRegister;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            SetResult(addrError, string.Empty, isError: true);
            Warn(addrError);
            return;
        }

        PlcDataType type = SelectedType.Value;
        if (type == PlcDataType.Bool)
        {
            string msg = "多寄存器写入不支持 Bool 类型，请选择数值或 String 类型。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte[] wire;
        try
        {
            wire = EncodeRegisterValues(WriteValueText, type, SelectedOrder.Value);
        }
        catch (Exception ex)
        {
            SetResult(ex.Message, string.Empty, isError: true);
            Warn(ex.Message);
            return;
        }

        if (wire.Length is < 2 or > 246)
        {
            string msg = "多寄存器写入数据须为 2–246 字节（1–123 个寄存器）。";
            SetResult(msg, string.Empty, isError: true);
            Warn(msg);
            return;
        }

        byte unit = CurrentUnit;
        try
        {
            await _master.WriteMultipleRegistersAsync(unit, address, wire, _sessionCts!.Token);
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetResult(msg, string.Empty, isError: true);
            Error($"写多寄存器失败：{msg}");
            Frames.AddInfo("Modbus", _master.RemoteEndpoint, "写多寄存器失败：" + msg, isError: true);
            return;
        }

        string summary = $"写多寄存器 地址 {address}，{wire.Length / 2} 个寄存器";
        SetResult(summary, ValueCodec.ToHex(wire), isError: false);
        Info(summary);
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, summary);
    }

    // ===== 监控表命令 =====

    [RelayCommand]
    private void AddMonitorRow()
    {
        ModbusArea area = SelectedArea.Value;
        if (!ModbusTypes.TryParseAddress(AddressText, area, SelectedBasis.Value, out ushort address, out string addrError))
        {
            Warn(addrError);
            return;
        }

        PlcDataType type = SelectedType.Value;
        int count = area is ModbusArea.Coil or ModbusArea.DiscreteInput ? 1 : RegistersPerType(type);
        if (count <= 0)
        {
            count = 1;
        }

        _monitorRowSeq++;
        var row = new ModbusMonitorRow
        {
            Name = $"变量{_monitorRowSeq}",
            Area = area,
            Address = address,
            AddressText = AddressText.Trim(),
            Type = type,
            Order = SelectedOrder.Value,
            Count = count
        };
        MonitorRows.Add(row);
        SelectedRow = row;
        RefreshCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveRow))]
    private void RemoveMonitorRow()
    {
        if (SelectedRow is null)
        {
            return;
        }

        MonitorRows.Remove(SelectedRow);
        SelectedRow = null;
        RefreshCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanClearRows))]
    private void ClearMonitorRows()
    {
        MonitorRows.Clear();
        SelectedRow = null;
        RefreshCommandStates();
    }

    [RelayCommand(CanExecute = nameof(CanStartPoll))]
    private async Task StartPollingAsync()
    {
        if (!int.TryParse(PeriodText.Trim(), out int period))
        {
            period = DefaultPeriodMs;
        }

        if (period < MinPeriodMs)
        {
            Warn($"轮询周期 {period} ms 低于下限 {MinPeriodMs} ms，已自动纠正为 {MinPeriodMs} ms。");
            period = MinPeriodMs;
        }
        else if (period > MaxPeriodMs)
        {
            Warn($"轮询周期 {period} ms 超出上限 {MaxPeriodMs} ms，已自动纠正。");
            period = MaxPeriodMs;
        }

        PeriodText = period.ToString(CultureInfo.InvariantCulture);
        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = new CancellationTokenSource();
        IsPolling = true;
        Info($"开始周期轮询，周期 {period} ms，共 {MonitorRows.Count} 个变量");
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, $"开始周期轮询（{period} ms）");
        RefreshCommandStates();

        _ = PollLoopAsync(period, _pollCts.Token);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(CanStopPoll))]
    private void StopPolling()
    {
        if (!IsPolling)
        {
            return;
        }

        _pollCts?.Cancel();
        _pollCts?.Dispose();
        _pollCts = null;
        IsPolling = false;
        Info("已停止周期轮询");
        Frames.AddInfo("Modbus", _master.RemoteEndpoint, "停止周期轮询");
        RefreshCommandStates();
    }

    private async Task PollLoopAsync(int period, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(period));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                await PollOnceAsync(ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 正常停止
        }
        catch (Exception ex)
        {
            RunOnUi(() => Error("轮询循环异常：" + DescribeError(ex)));
        }
    }

    private async Task PollOnceAsync(CancellationToken ct)
    {
        foreach (ModbusMonitorRow row in MonitorRows)
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            try
            {
                byte[] data = await ReadRowAsync(row, ct).ConfigureAwait(false);
                string decoded = DecodeRow(row, data);
                RunOnUi(() =>
                {
                    row.ValueText = decoded;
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
        }
    }

    private async Task<byte[]> ReadRowAsync(ModbusMonitorRow row, CancellationToken ct)
    {
        byte unit = CurrentUnit;
        return row.Area switch
        {
            ModbusArea.Coil => await _master.ReadCoilsAsync(unit, row.Address, (ushort)row.Count, ct),
            ModbusArea.DiscreteInput => await _master.ReadDiscreteInputsAsync(unit, row.Address, (ushort)row.Count, ct),
            ModbusArea.HoldingRegister => await _master.ReadHoldingRegistersAsync(unit, row.Address, (ushort)row.Count, ct),
            _ => await _master.ReadInputRegistersAsync(unit, row.Address, (ushort)row.Count, ct)
        };
    }

    private static string DecodeRow(ModbusMonitorRow row, byte[] data)
    {
        if (row.Area is ModbusArea.Coil or ModbusArea.DiscreteInput)
        {
            return string.Join(" ", UnpackCoils(data, row.Count).Select(b => b ? "True" : "False"));
        }

        return DecodeRegisters(data, row.Type, row.Order);
    }

    // ===== 从站模拟 =====

    [RelayCommand(CanExecute = nameof(CanFillTest))]
    private void FillTestValues()
    {
        byte unit = CurrentUnit;
        if (!int.TryParse(HoldingCountText.Trim(), out int count) || count is < 1 or > 100)
        {
            Warn("保持寄存器测试数量须为 1–100。");
            return;
        }

        try
        {
            _slave.FillHoldingRamp(unit, count);
            Info($"已向保持寄存器前 {count} 个地址写入递增测试值");
            Frames.AddInfo("Modbus", $"0.0.0.0:{SlavePortText}", $"写入保持寄存器测试值 {count} 个");
            SyncSlaveRegisters(force: true);
        }
        catch (Exception ex)
        {
            Warn("写入测试值失败：" + DescribeError(ex));
        }
    }

    private void StartSlaveStatsLoop()
    {
        StopSlaveStatsLoop();
        _slaveStatsCts = new CancellationTokenSource();
        _ = SlaveStatsLoopAsync(_slaveStatsCts.Token);
    }

    private void StopSlaveStatsLoop()
    {
        _slaveStatsCts?.Cancel();
        _slaveStatsCts?.Dispose();
        _slaveStatsCts = null;
    }

    private async Task SlaveStatsLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                RefreshSlaveStats();
            }
        }
        catch (OperationCanceledException)
        {
            // 正常停止
        }
    }

    private void RefreshSlaveStats()
    {
        RunOnUi(() =>
        {
            SlaveConnectionCountText = _slave.ConnectionCount.ToString(CultureInfo.InvariantCulture);
            SlaveWriteCountText = _slave.WriteRequestCount.ToString(CultureInfo.InvariantCulture);
            SlaveLastAccessText = _slave.LastAccessSummary;
            SyncSlaveRegisters();
            SyncSlaveClients();
        });
    }

    private void OnSlaveChanged() => RefreshSlaveStats();

    // ===== 解析与编解码辅助 =====

    private static int RegistersPerType(PlcDataType type) => type switch
    {
        PlcDataType.Bool => 1,
        PlcDataType.UInt16 => 1,
        PlcDataType.Int16 => 1,
        PlcDataType.UInt32 => 2,
        PlcDataType.Int32 => 2,
        PlcDataType.Float => 2,
        PlcDataType.UInt64 => 4,
        PlcDataType.Int64 => 4,
        PlcDataType.Double => 4,
        PlcDataType.String => 4,
        _ => 1
    };

    private static string DecodeRegisters(byte[] wire, PlcDataType type, ModbusWordOrder order)
    {
        if (type == PlcDataType.String)
        {
            return ValueCodec.DecodeText(wire, Encoding.UTF8).TrimEnd('\0');
        }

        byte[] abcd = ModbusTypes.Rearrange(wire, order);
        return ValueCodec.FormatTyped(abcd, type, littleEndian: false);
    }

    private static byte[] EncodeRegisterValues(string text, PlcDataType type, ModbusWordOrder order)
    {
        if (type == PlcDataType.String)
        {
            byte[] raw = ValueCodec.EncodeText(text, Encoding.UTF8);
            if (raw.Length % 2 == 1)
            {
                Array.Resize(ref raw, raw.Length + 1);
            }

            return raw;
        }

        string[] tokens = (text ?? string.Empty)
            .Split([',', ' ', '\t', '\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .ToArray();

        if (tokens.Length == 0)
        {
            throw new InvalidOperationException("请输入待写入的数值（多个用逗号或空格分隔）。");
        }

        var wires = new List<byte>();
        foreach (string token in tokens)
        {
            byte[] abcd = ValueCodec.ParseTyped(token, type, littleEndian: false);
            byte[] rearranged = ModbusTypes.Rearrange(abcd, order);
            wires.AddRange(rearranged);
        }

        return wires.ToArray();
    }

    private static bool[] ParseBools(string text)
    {
        string[] tokens = (text ?? string.Empty)
            .Split([',', ' ', '\t', '\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .ToArray();

        if (tokens.Length == 0)
        {
            throw new InvalidOperationException("请输入线圈值（0/1 或 true/false，多个用逗号或空格分隔）。");
        }

        var list = new List<bool>(tokens.Length);
        foreach (string token in tokens)
        {
            list.Add(token switch
            {
                "1" or "true" or "TRUE" or "True" or "ON" or "on" or "On" => true,
                "0" or "false" or "FALSE" or "False" or "OFF" or "off" or "Off" => false,
                _ => throw new InvalidOperationException($"无法把“{token}”解析为布尔值（可用 1/0、true/false、ON/OFF）。")
            });
        }

        return list.ToArray();
    }

    private static List<bool> UnpackCoils(byte[] packed, int count)
    {
        var list = new List<bool>(count);
        for (int i = 0; i < count; i++)
        {
            int byteIndex = i / 8;
            int bitIndex = i % 8;
            list.Add(byteIndex < packed.Length && (packed[byteIndex] & (1 << bitIndex)) != 0);
        }

        return list;
    }

    private static int ParsePort(string text)
    {
        if (!int.TryParse(text.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须在 1–65535 之间的整数。");
        }

        return port;
    }

    private static byte ParseUnit(string text)
    {
        if (!byte.TryParse(text.Trim(), out byte unit))
        {
            throw new InvalidOperationException("Unit ID 必须为 0–255 的整数。");
        }

        return unit;
    }

    private static int ParseTimeout(string text)
    {
        if (!int.TryParse(text.Trim(), out int timeout) || timeout is < 50 or > 60000)
        {
            throw new InvalidOperationException("超时时间须为 50–60000 ms 之间的整数。");
        }

        return timeout;
    }

    private void SetResult(string text, string hex, bool isError)
    {
        LastResultText = text;
        LastResultHex = hex;
        HasResultError = isError;
    }
}
