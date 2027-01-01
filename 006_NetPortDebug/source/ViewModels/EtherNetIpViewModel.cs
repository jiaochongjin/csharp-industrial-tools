using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.EtherNetIp;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>监控表行：名称、标签名、类型、个数、当前值、更新时间、错误信息。</summary>
public sealed partial class EnipMonitorRow : ObservableObject
{
    public string Name { get; init; } = string.Empty;

    public string TagName { get; init; } = string.Empty;

    public EnipDataType Type { get; init; }

    public int ElementCount { get; init; }

    public string TypeText => Type switch
    {
        EnipDataType.Bool => "Bool",
        EnipDataType.Sint => "SInt",
        EnipDataType.Int => "Int",
        EnipDataType.Dint => "DInt",
        EnipDataType.Lint => "LInt",
        EnipDataType.Real => "Real",
        EnipDataType.Lreal => "LReal",
        EnipDataType.String => "String",
        _ => Type.ToString()
    };

    [ObservableProperty]
    private string _valueText = string.Empty;

    [ObservableProperty]
    private string _updateTimeText = string.Empty;

    [ObservableProperty]
    private string _errorText = string.Empty;
}

/// <summary>EtherNet/IP（CIP 标签，含 AB 与欧姆龙 NJ/NX）调试页：连接、标签读写、周期监控与标签枚举。</summary>
public sealed partial class EtherNetIpViewModel : ProtocolViewModelBase
{
    private const int MinPeriodMs = 100;
    private const int DefaultPeriodMs = 500;

    private readonly IEtherNetIpService _adapter;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _pollCts;

    public EtherNetIpViewModel(IAppLogService log, IFrameLogService frames, IEtherNetIpService etherNetIpService)
        : base("EtherNet/IP", log, frames)
    {
        _adapter = etherNetIpService;
        KindOptions = new[]
        {
            new OptionItem<EnipPlcKind>("Allen-Bradley ControlLogix", EnipPlcKind.ControlLogix),
            new OptionItem<EnipPlcKind>("Allen-Bradley CompactLogix", EnipPlcKind.CompactLogix),
            new OptionItem<EnipPlcKind>("欧姆龙 NJ/NX（CIP 标签）", EnipPlcKind.OmronNx)
        };
        _selectedKind = KindOptions[0];

        TypeOptions = new[]
        {
            new OptionItem<EnipDataType>("Bool", EnipDataType.Bool),
            new OptionItem<EnipDataType>("SInt", EnipDataType.Sint),
            new OptionItem<EnipDataType>("Int", EnipDataType.Int),
            new OptionItem<EnipDataType>("DInt", EnipDataType.Dint),
            new OptionItem<EnipDataType>("LInt", EnipDataType.Lint),
            new OptionItem<EnipDataType>("Real", EnipDataType.Real),
            new OptionItem<EnipDataType>("LReal", EnipDataType.Lreal),
            new OptionItem<EnipDataType>("String", EnipDataType.String)
        };
        _selectedType = TypeOptions[3];
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<EnipPlcKind>> KindOptions { get; }

    public IReadOnlyList<OptionItem<EnipDataType>> TypeOptions { get; }

    [ObservableProperty]
    private OptionItem<EnipPlcKind> _selectedKind;

    [ObservableProperty]
    private OptionItem<EnipDataType> _selectedType;

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "44818";

    [ObservableProperty]
    private string _path = "1,0";

    [ObservableProperty]
    private string _timeoutText = "3000";

    /// <summary>当前所选是否为欧姆龙 NJ/NX。</summary>
    public bool IsOmron => SelectedKind.Value == EnipPlcKind.OmronNx;

    // ===== 手动读写 =====

    [ObservableProperty]
    private string _tagName = string.Empty;

    [ObservableProperty]
    private string _elementCountText = "1";

    [ObservableProperty]
    private string _writeValueText = string.Empty;

    [ObservableProperty]
    private string _readValueText = string.Empty;

    [ObservableProperty]
    private string _readErrorText = string.Empty;

    // ===== 监控表 =====

    public ObservableCollection<EnipMonitorRow> MonitorRows { get; } = new();

    public ObservableCollection<EnipTagInfo> ListedTags { get; } = new();

    [ObservableProperty]
    private EnipMonitorRow? _selectedRow;

    [ObservableProperty]
    private string _rowNameText = string.Empty;

    [ObservableProperty]
    private string _periodText = DefaultPeriodMs.ToString();

    [ObservableProperty]
    private bool _isPolling;

    private bool CanManualIo => IsConnected;

    private bool CanStartPoll => IsConnected && !IsPolling;

    private bool CanStopPoll => IsPolling;

    partial void OnSelectedKindChanged(OptionItem<EnipPlcKind> value)
    {
        OnPropertyChanged(nameof(IsOmron));
        Path = value?.Value == EnipPlcKind.OmronNx ? string.Empty : "1,0";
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
        WriteCommand.NotifyCanExecuteChanged();
        ListTagsCommand.NotifyCanExecuteChanged();
        StartPollingCommand.NotifyCanExecuteChanged();
        StopPollingCommand.NotifyCanExecuteChanged();
    }

    protected override async Task ConnectCoreAsync()
    {
        EnipConnectionOptions p = ParseParams();
        await _adapter.ConnectAsync(p, CancellationToken.None);
        SetState(ConnectionState.Connected,
            $"已连接 {p.Gateway}:{p.Port}（{SelectedKind.DisplayName}）");
        Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "EtherNet/IP 连接建立");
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

    private EnipConnectionOptions ParseParams()
    {
        string gateway = Host.Trim();
        if (gateway.Length == 0)
        {
            throw new ArgumentException("请输入 PLC 的网关 IP 地址。");
        }

        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new ArgumentException("端口号必须是 1–65535 之间的整数（EtherNet/IP 默认 44818）。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout is < 500 or > 60000)
        {
            throw new ArgumentException("超时时间必须在 500–60000 ms 之间。");
        }

        return new EnipConnectionOptions(gateway, Path.Trim(), port, timeout, SelectedKind.Value);
    }

    private bool TryParseTagSpec(out string tagName, out int count, out string error)
    {
        tagName = TagName.Trim();
        error = string.Empty;
        if (tagName.Length == 0)
        {
            count = 0;
            error = "请输入标签名（Tag Name）。";
            return false;
        }

        if (!int.TryParse(ElementCountText.Trim(), out count) || count < 1)
        {
            count = 0;
            error = "元素个数必须是不小于 1 的整数（数组标签填大于 1 的个数）。";
            return false;
        }

        return true;
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task ReadAsync()
    {
        if (!TryParseTagSpec(out string tagName, out int count, out string error))
        {
            ReadErrorText = error;
            Warn("标签参数错误：" + error);
            return;
        }

        await _gate.WaitAsync();
        try
        {
            EnipReadResult result = await _adapter.ReadAsync(tagName, SelectedType.Value, count, CancellationToken.None);
            ReadValueText = result.ValueText;
            ReadErrorText = string.Empty;
            Debug($"读取 {tagName} = {result.ValueText}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"读取 {tagName} → {result.ValueText}");
        }
        catch (Exception ex)
        {
            ReadValueText = string.Empty;
            ReadErrorText = ex.Message;
            Error("读取失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "读取失败：" + ex.Message, isError: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task WriteAsync()
    {
        if (!TryParseTagSpec(out string tagName, out int count, out string error))
        {
            ReadErrorText = error;
            Warn("标签参数错误：" + error);
            return;
        }

        if (string.IsNullOrWhiteSpace(WriteValueText))
        {
            Warn("请输入要写入的值。");
            return;
        }

        await _gate.WaitAsync();
        try
        {
            await _adapter.WriteAsync(tagName, SelectedType.Value, count, WriteValueText.Trim(), CancellationToken.None);
            Info($"写入 {tagName} = {WriteValueText.Trim()}");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"写入 {tagName} = {WriteValueText.Trim()}");

            EnipReadResult result = await _adapter.ReadAsync(tagName, SelectedType.Value, count, CancellationToken.None);
            ReadValueText = result.ValueText;
            ReadErrorText = string.Empty;
        }
        catch (Exception ex)
        {
            ReadErrorText = ex.Message;
            Error("写入失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "写入失败：" + ex.Message, isError: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    [RelayCommand(CanExecute = nameof(CanManualIo))]
    private async Task ListTagsAsync()
    {
        if (SelectedKind.Value == EnipPlcKind.OmronNx)
        {
            Warn("NJ/NX 暂不支持通过 CIP 枚举标签列表，请按变量名直接读写。");
            return;
        }

        await _gate.WaitAsync();
        try
        {
            IReadOnlyList<EnipTagInfo> tags = await _adapter.ListTagsAsync(CancellationToken.None);
            ListedTags.Clear();
            foreach (EnipTagInfo tag in tags)
            {
                ListedTags.Add(tag);
            }

            Info($"枚举到 {tags.Count} 个标签。");
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, $"枚举标签 {tags.Count} 个");
        }
        catch (Exception ex)
        {
            Error("枚举标签失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, _adapter.RemoteEndpoint, "枚举标签失败：" + ex.Message, isError: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    // ===== 监控表 =====

    [RelayCommand]
    private void AddRow()
    {
        if (!TryParseTagSpec(out string tagName, out int count, out string error))
        {
            ReadErrorText = error;
            Warn("添加监控行失败：" + error);
            return;
        }

        MonitorRows.Add(new EnipMonitorRow
        {
            Name = string.IsNullOrWhiteSpace(RowNameText) ? tagName : RowNameText.Trim(),
            TagName = tagName,
            Type = SelectedType.Value,
            ElementCount = count
        });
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
        foreach (EnipMonitorRow row in MonitorRows.ToList())
        {
            if (ct.IsCancellationRequested)
            {
                return;
            }

            await _gate.WaitAsync(ct);
            try
            {
                EnipReadResult result = await _adapter.ReadAsync(row.TagName, row.Type, row.ElementCount, ct);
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
}
