using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Fins;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>欧姆龙 FINS（FINS/TCP）调试页：区域读写 + 周期监控表。NJ/NX 标签通讯见 EtherNet/IP 页。</summary>
public sealed partial class FinsViewModel : ProtocolViewModelBase
{
    private const int MinPollPeriodMs = 100;
    private const int MaxWords = 999;

    private readonly Func<FinsOptions, IFinsService> _clientFactory;
    private IFinsService? _client;
    private CancellationTokenSource? _pollCts;
    private Task? _pollTask;

    public FinsViewModel(IAppLogService log, IFrameLogService frames, Func<FinsOptions, IFinsService> clientFactory)
        : base("欧姆龙 FINS", log, frames)
    {
        _clientFactory = clientFactory;
        Areas = new[]
        {
            new OptionItem<FinsMemoryArea>("CIO", FinsMemoryArea.Cio),
            new OptionItem<FinsMemoryArea>("W 工作区", FinsMemoryArea.Work),
            new OptionItem<FinsMemoryArea>("H 保持区", FinsMemoryArea.Holding),
            new OptionItem<FinsMemoryArea>("A 辅助区", FinsMemoryArea.Auxiliary),
            new OptionItem<FinsMemoryArea>("D 数据区", FinsMemoryArea.Dm)
        };
        _selectedArea = Areas[^1];

        Types = new[]
        {
            new OptionItem<PlcDataType>("Bool", PlcDataType.Bool),
            new OptionItem<PlcDataType>("Int16", PlcDataType.Int16),
            new OptionItem<PlcDataType>("UInt16", PlcDataType.UInt16),
            new OptionItem<PlcDataType>("Int32", PlcDataType.Int32),
            new OptionItem<PlcDataType>("UInt32", PlcDataType.UInt32),
            new OptionItem<PlcDataType>("Float", PlcDataType.Float),
            new OptionItem<PlcDataType>("String", PlcDataType.String),
            new OptionItem<PlcDataType>("Hex 字数组", PlcDataType.Hex)
        };
        _selectedType = Types[1];
    }

    #region 连接参数

    public IReadOnlyList<OptionItem<FinsMemoryArea>> Areas { get; }

    public IReadOnlyList<OptionItem<PlcDataType>> Types { get; }

    [ObservableProperty]
    private string _host = "192.168.1.200";

    [ObservableProperty]
    private string _portText = "9600";

    [ObservableProperty]
    private string _timeoutText = "2000";

    [ObservableProperty]
    private string _handshakeInfo = string.Empty;

    [ObservableProperty]
    private OptionItem<FinsMemoryArea> _selectedArea;

    [ObservableProperty]
    private OptionItem<PlcDataType> _selectedType;

    #endregion

    #region 手动读写

    [ObservableProperty]
    private string _wordAddressText = "100";

    [ObservableProperty]
    private string _bitText = "0";

    [ObservableProperty]
    private string _countText = "1";

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _readResultText = string.Empty;

    [ObservableProperty]
    private string _readResultHex = string.Empty;

    public bool IsBoolSelected => SelectedType?.Value == PlcDataType.Bool;

    public bool ShowBit => IsBoolSelected;

    public bool ShowCount => SelectedType?.Value is PlcDataType.String or PlcDataType.Hex;

    partial void OnSelectedTypeChanged(OptionItem<PlcDataType> value)
    {
        OnPropertyChanged(nameof(IsBoolSelected));
        OnPropertyChanged(nameof(ShowBit));
        OnPropertyChanged(nameof(ShowCount));
    }

    #endregion

    #region 监控表

    public ObservableCollection<FinsMonitorRow> Rows { get; } = new();

    [ObservableProperty]
    private FinsMonitorRow? _selectedRow;

    [ObservableProperty]
    private string _rowName = string.Empty;

    [ObservableProperty]
    private string _pollPeriodText = "500";

    [ObservableProperty]
    private bool _isPolling;

    #endregion

    #region 命令可用性

    private bool CanManual => IsConnected;

    private bool CanStartPolling => IsConnected && !IsPolling;

    private bool CanStopPolling => IsPolling;

    private bool CanDeleteRow => SelectedRow is not null;

    private bool CanClearRows => Rows.Count > 0;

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
        AddRowCommand.NotifyCanExecuteChanged();
        DeleteRowCommand.NotifyCanExecuteChanged();
        ClearRowsCommand.NotifyCanExecuteChanged();
        StartPollingCommand.NotifyCanExecuteChanged();
        StopPollingCommand.NotifyCanExecuteChanged();
    }

    #endregion

    #region 连接 / 断开

    protected override async Task ConnectCoreAsync()
    {
        string host = Host.Trim();
        if (host.Length == 0)
        {
            throw new ArgumentException("请输入 PLC 的 IP 地址。");
        }

        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new ArgumentException("端口号必须是 1–65535 之间的整数（欧姆龙 FINS 默认 9600）。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeoutMs) || timeoutMs is < 200 or > 60000)
        {
            throw new ArgumentException("超时时间必须是 200–60000 ms 之间的整数。");
        }

        var options = new FinsOptions
        {
            Host = host,
            Port = port,
            TimeoutMs = timeoutMs,
            Transport = FinsTransport.Tcp
        };

        var client = _clientFactory(options);
        await client.ConnectAsync();

        _client?.Dispose();
        _client = client;

        HandshakeInfo = $"本机节点 {client.AssignedNode} · PLC 节点 {client.PlcNode}";
        SetState(ConnectionState.Connected, $"已连接 {options.EndpointText}");
        Frames.AddInfo("FINS", options.EndpointText, $"握手成功：本机节点 {client.AssignedNode}，PLC 节点 {client.PlcNode}");
    }

    protected override async Task DisconnectCoreAsync()
    {
        StopPolling();

        var client = _client;
        _client = null;
        if (client is not null)
        {
            await client.DisconnectAsync();
        }

        HandshakeInfo = string.Empty;
    }

    protected override void DisposeCore()
    {
        StopPolling();
        _client?.Dispose();
        _client = null;
    }

    #endregion

    #region 手动读写

    [RelayCommand(CanExecute = nameof(CanManual))]
    private async Task ReadAsync()
    {
        ReadResultText = string.Empty;
        ReadResultHex = string.Empty;

        if (!TryParseTarget(out FinsMemoryArea area, out PlcDataType type, out int word, out int bit, out string? error))
        {
            Warn(error!);
            return;
        }

        IFinsService? client = _client;
        if (client is null)
        {
            return;
        }

        string remote = $"{Host.Trim()}:{PortText.Trim()}";
        try
        {
            ushort[] words;
            string valueText;
            string hexText;

            if (type == PlcDataType.Bool)
            {
                bool[] bits = await client.ReadBitsAsync(area, word, bit, 1);
                words = await client.ReadWordsAsync(area, word, 1);
                valueText = bits[0] ? "True" : "False";
                hexText = OmronValueCodec.ToHex(words);
            }
            else
            {
                int count = WordCountFor(type);
                words = await client.ReadWordsAsync(area, word, count);
                (valueText, hexText) = DecodeWords(type, words);
            }

            ReadResultText = valueText;
            ReadResultHex = hexText;
            string address = type == PlcDataType.Bool ? $"{area.ToDisplayName()} {word}.{bit}" : $"{area.ToDisplayName()} {word}";
            Info($"读取成功 {address}：{valueText}（{hexText}）");
            Frames.AddInfo("FINS", remote, $"读取 {address} => {valueText} [{hexText}]");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            ReadResultText = "读取失败：" + msg;
            ReadResultHex = string.Empty;
            Error("读取失败：" + msg);
            Frames.AddInfo("FINS", remote, "读取失败：" + msg, isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanManual))]
    private async Task WriteAsync()
    {
        ReadResultText = string.Empty;
        ReadResultHex = string.Empty;

        if (!TryParseTarget(out FinsMemoryArea area, out PlcDataType type, out int word, out int bit, out string? error))
        {
            Warn(error!);
            return;
        }

        string valueText = ValueText.Trim();
        if (valueText.Length == 0)
        {
            Warn("请输入要写入的值。");
            return;
        }

        IFinsService? client = _client;
        if (client is null)
        {
            return;
        }

        string remote = $"{Host.Trim()}:{PortText.Trim()}";
        try
        {
            ushort[] words;
            if (type == PlcDataType.Bool)
            {
                bool value = valueText is "1" or "true" or "TRUE" or "True" or "ON" or "on";
                if (!value && valueText is not ("0" or "false" or "FALSE" or "False" or "OFF" or "off"))
                {
                    throw new FormatException($"无法把“{valueText}”解析为布尔值（可用 1/0、true/false、ON/OFF）。");
                }

                await client.WriteBitAsync(area, word, bit, value);
                words = await client.ReadWordsAsync(area, word, 1);
                ReadResultText = $"已写入 {value}";
            }
            else
            {
                words = EncodeWords(type, valueText, out int count);
                await client.WriteWordsAsync(area, word, words);
                ReadResultText = $"已写入 {count} 字";
            }

            ReadResultHex = OmronValueCodec.ToHex(words);
            string address = type == PlcDataType.Bool ? $"{area.ToDisplayName()} {word}.{bit}" : $"{area.ToDisplayName()} {word}";
            Info($"写入成功 {address}：{valueText}");
            Frames.AddInfo("FINS", remote, $"写入 {address} <= {valueText} [{ReadResultHex}]");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            ReadResultText = "写入失败：" + msg;
            ReadResultHex = string.Empty;
            Error("写入失败：" + msg);
            Frames.AddInfo("FINS", remote, "写入失败：" + msg, isError: true);
        }
    }

    #endregion

    #region 监控表命令

    [RelayCommand(CanExecute = nameof(CanManual))]
    private void AddRow()
    {
        if (!TryParseTarget(out FinsMemoryArea area, out PlcDataType type, out int word, out int bit, out string? error))
        {
            Warn(error!);
            return;
        }

        string name = RowName.Trim();
        if (name.Length == 0)
        {
            name = type == PlcDataType.Bool ? $"{area.ToDisplayName()}{word}.{bit}" : $"{area.ToDisplayName()}{word}";
        }

        var row = new FinsMonitorRow
        {
            Name = name,
            Area = area,
            DataType = type,
            WordAddress = word,
            BitPosition = bit
        };
        Rows.Add(row);
    }

    [RelayCommand(CanExecute = nameof(CanDeleteRow))]
    private void DeleteRow()
    {
        if (SelectedRow is not null)
        {
            Rows.Remove(SelectedRow);
            SelectedRow = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanClearRows))]
    private void ClearRows() => Rows.Clear();

    [RelayCommand(CanExecute = nameof(CanStartPolling))]
    private void StartPolling()
    {
        int period = ParsePollPeriod();
        PollPeriodText = period.ToString(CultureInfo.InvariantCulture);

        _pollCts = new CancellationTokenSource();
        CancellationToken token = _pollCts.Token;
        _pollTask = PollLoopAsync(period, token);
        IsPolling = true;
        RefreshCommandStates();
        Info($"开始周期监控，周期 {period} ms。");
    }

    [RelayCommand(CanExecute = nameof(CanStopPolling))]
    private void StopPolling()
    {
        CancellationTokenSource? cts = _pollCts;
        _pollCts = null;
        try
        {
            cts?.Cancel();
        }
        catch
        {
            // 忽略
        }

        cts?.Dispose();
        _pollTask = null;
        IsPolling = false;
        RefreshCommandStates();
    }

    private async Task PollLoopAsync(int periodMs, CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(periodMs));
        while (!token.IsCancellationRequested)
        {
            await PollOnceAsync(token);
            try
            {
                await timer.WaitForNextTickAsync(token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task PollOnceAsync(CancellationToken token)
    {
        IFinsService? client = _client;
        if (client is null || Rows.Count == 0)
        {
            return;
        }

        foreach (FinsMonitorRow row in Rows.ToList())
        {
            if (token.IsCancellationRequested)
            {
                return;
            }

            try
            {
                ushort[] words;
                string valueText;
                if (row.DataType == PlcDataType.Bool)
                {
                    bool[] bits = await client.ReadBitsAsync(row.Area, row.WordAddress, row.BitPosition, 1, token);
                    words = await client.ReadWordsAsync(row.Area, row.WordAddress, 1, token);
                    valueText = bits[0] ? "True" : "False";
                }
                else
                {
                    int count = WordCountFor(row.DataType);
                    words = await client.ReadWordsAsync(row.Area, row.WordAddress, count, token);
                    (valueText, _) = DecodeWords(row.DataType, words);
                }

                RunOnUi(() =>
                {
                    row.CurrentValue = valueText;
                    row.Error = string.Empty;
                    row.UpdatedText = DateTime.Now.ToString("HH:mm:ss.fff");
                });
            }
            catch (Exception ex)
            {
                string msg = DescribeError(ex);
                RunOnUi(() =>
                {
                    row.Error = msg;
                    row.UpdatedText = DateTime.Now.ToString("HH:mm:ss.fff");
                });
            }
        }
    }

    private int ParsePollPeriod()
    {
        if (!int.TryParse(PollPeriodText.Trim(), out int period) || period < MinPollPeriodMs)
        {
            Warn($"轮询周期低于 {MinPollPeriodMs} ms，已纠正为 {MinPollPeriodMs} ms。");
            return MinPollPeriodMs;
        }

        return Math.Min(period, 60000);
    }

    #endregion

    #region 编解码与参数校验

    private bool TryParseTarget(out FinsMemoryArea area, out PlcDataType type, out int word, out int bit, out string? error)
    {
        area = SelectedArea?.Value ?? FinsMemoryArea.Dm;
        type = SelectedType?.Value ?? PlcDataType.UInt16;
        word = 0;
        bit = 0;
        error = null;

        if (!int.TryParse(WordAddressText.Trim(), out word) || word < 0)
        {
            error = "字地址必须是非负整数。";
            return false;
        }

        if (type == PlcDataType.Bool)
        {
            if (!int.TryParse(BitText.Trim(), out bit) || bit is < 0 or > 15)
            {
                error = "位号必须在 0..15 之间。";
                return false;
            }
        }

        return true;
    }

    private int WordCountFor(PlcDataType type) => type switch
    {
        PlcDataType.Bool or PlcDataType.Int16 or PlcDataType.UInt16 => 1,
        PlcDataType.Int32 or PlcDataType.UInt32 or PlcDataType.Float => 2,
        PlcDataType.String or PlcDataType.Hex => ParseCount(),
        _ => 1
    };

    private int ParseCount()
    {
        if (!int.TryParse(CountText.Trim(), out int count) || count is < 1 or > MaxWords)
        {
            throw new FormatException($"数量必须是 1..{MaxWords} 之间的整数。");
        }

        return count;
    }

    private static (string ValueText, string HexText) DecodeWords(PlcDataType type, ushort[] words)
    {
        switch (type)
        {
            case PlcDataType.Int16:
                return (unchecked((short)words[0]).ToString(CultureInfo.InvariantCulture), OmronValueCodec.ToHex(words));
            case PlcDataType.UInt16:
                return (words[0].ToString(CultureInfo.InvariantCulture), OmronValueCodec.ToHex(words));
            case PlcDataType.Int32:
                return (OmronValueCodec.DecodeInt32(words).ToString(CultureInfo.InvariantCulture), OmronValueCodec.ToHex(words));
            case PlcDataType.UInt32:
                return (unchecked((uint)OmronValueCodec.DecodeInt32(words)).ToString(CultureInfo.InvariantCulture), OmronValueCodec.ToHex(words));
            case PlcDataType.Float:
                return (OmronValueCodec.DecodeReal(words).ToString("G7", CultureInfo.InvariantCulture), OmronValueCodec.ToHex(words));
            case PlcDataType.String:
            {
                byte[] bytes = OmronValueCodec.WordsToBytes(words);
                string text = ValueCodec.DecodeText(bytes, Encoding.UTF8).TrimEnd('\0');
                return (text, OmronValueCodec.ToHex(bytes));
            }
            default:
                return (OmronValueCodec.ToHex(words), OmronValueCodec.ToHex(words));
        }
    }

    private static ushort[] EncodeWords(PlcDataType type, string valueText, out int count)
    {
        switch (type)
        {
            case PlcDataType.Int16:
                count = 1;
                return new[] { unchecked((ushort)short.Parse(valueText, CultureInfo.InvariantCulture)) };
            case PlcDataType.UInt16:
                count = 1;
                return new[] { ushort.Parse(valueText, CultureInfo.InvariantCulture) };
            case PlcDataType.Int32:
                count = 2;
                return OmronValueCodec.EncodeInt32(int.Parse(valueText, CultureInfo.InvariantCulture));
            case PlcDataType.UInt32:
                count = 2;
                return OmronValueCodec.EncodeInt32(unchecked((int)uint.Parse(valueText, CultureInfo.InvariantCulture)));
            case PlcDataType.Float:
                count = 2;
                return OmronValueCodec.EncodeReal(float.Parse(valueText, CultureInfo.InvariantCulture));
            case PlcDataType.String:
            {
                byte[] bytes = ValueCodec.EncodeText(valueText, Encoding.UTF8);
                if (bytes.Length % 2 != 0)
                {
                    Array.Resize(ref bytes, bytes.Length + 1);
                }

                ushort[] words = OmronValueCodec.BytesToWords(bytes);
                count = words.Length;
                return words;
            }
            case PlcDataType.Hex:
            {
                byte[] bytes = ValueCodec.ParseHex(valueText);
                if (bytes.Length % 2 != 0)
                {
                    Array.Resize(ref bytes, bytes.Length + 1);
                }

                ushort[] words = OmronValueCodec.BytesToWords(bytes);
                count = words.Length;
                return words;
            }
            default:
                throw new NotSupportedException($"数据类型 {type.ToDisplayName()} 不支持写入。");
        }
    }

    #endregion
}

/// <summary>监控表行：名称、区域、地址、类型、当前值、更新时间、错误。</summary>
public sealed partial class FinsMonitorRow : ObservableObject
{
    public FinsMemoryArea Area { get; init; }

    public PlcDataType DataType { get; init; }

    public int WordAddress { get; init; }

    public int BitPosition { get; init; }

    public string Name { get; init; } = string.Empty;

    public string AreaDisplay => Area.ToDisplayName();

    public string TypeDisplay => DataType.ToDisplayName();

    public string AddressText => DataType == PlcDataType.Bool
        ? $"{WordAddress}.{BitPosition}"
        : WordAddress.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private string _currentValue = string.Empty;

    [ObservableProperty]
    private string _updatedText = string.Empty;

    [ObservableProperty]
    private string _error = string.Empty;
}
