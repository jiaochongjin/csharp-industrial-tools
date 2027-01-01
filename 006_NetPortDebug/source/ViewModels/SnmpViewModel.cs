using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Snmp;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>SNMP 调试页：参数校验探测、GET 单/多 OID、WALK 子树遍历与常用 OID 预设。</summary>
public sealed partial class SnmpViewModel : ProtocolViewModelBase
{
    private const int MaxResultRows = 1000;
    private const int MaxGetOids = 10;
    private const int DefaultWalkCount = 200;
    private const int MaxWalkCount = 1000;

    private readonly ISnmpService _adapter;
    private CancellationTokenSource? _walkCts;
    private bool _walking;

    public SnmpViewModel(IAppLogService log, IFrameLogService frames, ISnmpService snmpService)
        : base("SNMP", log, frames)
    {
        _adapter = snmpService;
        VersionOptions = new[]
        {
            new OptionItem<SnmpProtocolVersion>("v1", SnmpProtocolVersion.V1),
            new OptionItem<SnmpProtocolVersion>("v2c", SnmpProtocolVersion.V2C)
        };
        _selectedVersion = VersionOptions[1];

        Presets = new[]
        {
            new OptionItem<string>("sysDescr（系统描述）", ".1.3.6.1.2.1.1.1.0"),
            new OptionItem<string>("sysObjectID（系统对象 ID）", ".1.3.6.1.2.1.1.2.0"),
            new OptionItem<string>("sysUpTime（运行时长）", ".1.3.6.1.2.1.1.3.0"),
            new OptionItem<string>("sysContact（联系人）", ".1.3.6.1.2.1.1.4.0"),
            new OptionItem<string>("sysName（设备名称）", ".1.3.6.1.2.1.1.5.0"),
            new OptionItem<string>("sysLocation（位置）", ".1.3.6.1.2.1.1.6.0"),
            new OptionItem<string>("sysServices（服务等级）", ".1.3.6.1.2.1.1.7.0")
        };
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<SnmpProtocolVersion>> VersionOptions { get; }

    public IReadOnlyList<OptionItem<string>> Presets { get; }

    public ObservableCollection<SnmpResultRow> Results { get; } = new();

    [ObservableProperty]
    private string _host = "192.168.1.10";

    [ObservableProperty]
    private string _portText = "161";

    [ObservableProperty]
    private OptionItem<SnmpProtocolVersion> _selectedVersion;

    [ObservableProperty]
    private string _community = "public";

    [ObservableProperty]
    private string _timeoutText = "2000";

    [ObservableProperty]
    private string _retryText = "1";

    // ===== GET =====

    [ObservableProperty]
    private string _oidText = ".1.3.6.1.2.1.1.1.0";

    [ObservableProperty]
    private OptionItem<string>? _selectedPreset;

    // ===== WALK =====

    [ObservableProperty]
    private string _rootOidText = "1.3.6.1.2.1.1";

    [ObservableProperty]
    private string _maxCountText = DefaultWalkCount.ToString();

    public bool IsWalking => _walking;

    private bool CanGet => IsConnected;

    private bool CanWalk => IsConnected && !_walking;

    private bool CanCancelWalk => _walking;

    partial void OnSelectedPresetChanged(OptionItem<string>? value)
    {
        if (value is null)
        {
            return;
        }

        OidText = value.Value;
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        GetCommand.NotifyCanExecuteChanged();
        WalkCommand.NotifyCanExecuteChanged();
        CancelWalkCommand.NotifyCanExecuteChanged();
    }

    // ===== 连接生命周期 =====

    protected override async Task ConnectCoreAsync()
    {
        if (!int.TryParse(PortText.Trim(), out int port) || port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须是 1–65535 之间的整数。");
        }

        if (!int.TryParse(TimeoutText.Trim(), out int timeoutMs) || timeoutMs < 50)
        {
            throw new InvalidOperationException("超时时间必须是不小于 50 ms 的整数。");
        }

        if (!int.TryParse(RetryText.Trim(), out int retries) || retries < 0 || retries > 10)
        {
            throw new InvalidOperationException("重试次数必须是 0–10 之间的整数。");
        }

        var options = new SnmpConnectionOptions(
            Host.Trim(),
            port,
            SelectedVersion.Value,
            string.IsNullOrWhiteSpace(Community) ? "public" : Community.Trim(),
            timeoutMs,
            retries);

        _adapter.Configure(options);

        // SNMP 为无连接 UDP：连接动作 = 校验参数并探测一次 sysDescr GET，确认设备可达。
        await _adapter.GetAsync(new[] { ".1.3.6.1.2.1.1.1.0" }, CancellationToken.None).ConfigureAwait(false);
        SetState(ConnectionState.Connected, $"已就绪 {_adapter.RemoteEndpoint}");
        Frames.AddInfo("SNMP", _adapter.RemoteEndpoint, "参数校验与探测成功");
    }

    protected override Task DisconnectCoreAsync()
    {
        CancelWalk();
        return Task.CompletedTask;
    }

    protected override void DisposeCore()
    {
        CancelWalk();
        _adapter.Dispose();
    }

    // ===== GET =====

    [RelayCommand(CanExecute = nameof(CanGet))]
    private async Task GetAsync()
    {
        List<string> oids = ParseOids(OidText);
        if (oids.Count == 0)
        {
            Warn("请输入要查询的 OID（多个用逗号或换行分隔）。");
            return;
        }

        if (oids.Count > MaxGetOids)
        {
            Warn($"单次 GET 最多支持 {MaxGetOids} 个 OID，已取前 {MaxGetOids} 个。");
            oids = oids.Take(MaxGetOids).ToList();
        }

        try
        {
            IReadOnlyList<SnmpValueItem> items = await _adapter.GetAsync(oids, CancellationToken.None).ConfigureAwait(false);
            AppendResults(items);
            Info($"GET 完成，共返回 {items.Count} 个变量。");
            Frames.AddInfo("SNMP", _adapter.RemoteEndpoint, $"GET {oids.Count} 个 OID，返回 {items.Count} 个变量");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"GET 失败：{msg}");
            Frames.AddInfo("SNMP", _adapter.RemoteEndpoint, $"GET 失败：{msg}", isError: true);
        }
    }

    // ===== WALK =====

    [RelayCommand(CanExecute = nameof(CanWalk))]
    private async Task WalkAsync()
    {
        string root = RootOidText.Trim();
        if (root.Length == 0)
        {
            Warn("请输入 WALK 起始 OID。");
            return;
        }

        int maxCount = DefaultWalkCount;
        if (int.TryParse(MaxCountText.Trim(), out int parsed) && parsed is > 0 and <= MaxWalkCount)
        {
            maxCount = parsed;
        }
        else if (parsed > MaxWalkCount)
        {
            Warn($"WALK 条数上限为 {MaxWalkCount}，已自动纠正为 {MaxWalkCount}。");
            maxCount = MaxWalkCount;
        }

        _walkCts = new CancellationTokenSource();
        _walking = true;
        OnPropertyChanged(nameof(IsWalking));
        RefreshCommandStates();

        try
        {
            var progress = new Progress<SnmpValueItem>(item => AppendResults(new[] { item }));
            IReadOnlyList<SnmpValueItem> items = await _adapter
                .WalkAsync(root, maxCount, progress, _walkCts.Token)
                .ConfigureAwait(false);

            Info($"WALK 完成，共收集 {items.Count} 个变量。");
            Frames.AddInfo("SNMP", _adapter.RemoteEndpoint, $"WALK {root}，收集 {items.Count} 个变量");
        }
        catch (OperationCanceledException)
        {
            Warn("WALK 已取消。");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"WALK 失败：{msg}");
            Frames.AddInfo("SNMP", _adapter.RemoteEndpoint, $"WALK 失败：{msg}", isError: true);
        }
        finally
        {
            _walkCts?.Dispose();
            _walkCts = null;
            _walking = false;
            OnPropertyChanged(nameof(IsWalking));
            RefreshCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelWalk))]
    private void CancelWalk()
    {
        CancellationTokenSource? cts = _walkCts;
        if (cts is not null && !cts.IsCancellationRequested)
        {
            cts.Cancel();
        }
    }

    [RelayCommand]
    private void ClearResults() => Results.Clear();

    // ===== 内部辅助 =====

    private void AppendResults(IEnumerable<SnmpValueItem> items)
    {
        RunOnUi(() =>
        {
            foreach (SnmpValueItem item in items)
            {
                Results.Add(new SnmpResultRow(item));
            }

            while (Results.Count > MaxResultRows)
            {
                Results.RemoveAt(0);
            }
        });
    }

    private static List<string> ParseOids(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<string>();
        }

        return text
            .Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(oid => oid.Trim())
            .Where(oid => oid.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

/// <summary>SNMP 结果表行：OID、类型、值与错误标记。</summary>
public sealed class SnmpResultRow
{
    public SnmpResultRow(SnmpValueItem item)
    {
        Oid = item.Oid;
        TypeName = item.TypeName;
        ValueText = item.ValueText;
        Error = item.IsError ? "无此对象/实例" : string.Empty;
    }

    public string Oid { get; }

    public string TypeName { get; }

    public string ValueText { get; }

    public string Error { get; }
}
