using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetScan.Core.Collections;
using NetScan.Core.Models;
using NetScan.Core.Network;
using Tools.Wpf.Common.Logging;
using NetScan.Infrastructure.Settings;
using NetScan.Services;

namespace NetScan.ViewModels;

public enum AppPage
{
    Discovery,
    PortScan,
    RemoteDesktop,
    Logs,
    About
}

public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxLogEntries = 2000;
    private const string DefaultPortEmptyHint = "请先在「设备发现」页选择目标设备，再点击「开始扫描端口」。";

    private readonly INetworkAdapterService _adapterService;
    private readonly IHostScanService _hostScanService;
    private readonly IPortScanService _portScanService;
    private readonly IFileLogService _logService;
    private readonly IAppSettingsService _settings;
    private readonly IThemeService _themeService;
    private readonly IFolderPickerService _folderPicker;
    private CancellationTokenSource? _hostScanCts;
    private CancellationTokenSource? _portScanCts;
    private int _hostScanGeneration;
    private int _portScanGeneration;
    private string _customPortText = "80,443,8000-8100";
    private bool _suppressLogFilter;
    private List<LogEntry>? _clearedLogsSnapshot;
    private List<PortScanResult>? _clearedPortsSnapshot;

    public MainViewModel(
        INetworkAdapterService adapterService,
        IHostScanService hostScanService,
        IPortScanService portScanService,
        IFileLogService logService,
        IAppSettingsService settings,
        IThemeService themeService,
        IFolderPickerService folderPicker)
    {
        _adapterService = adapterService;
        _hostScanService = hostScanService;
        _portScanService = portScanService;
        _logService = logService;
        _settings = settings;
        _themeService = themeService;
        _folderPicker = folderPicker;
        ThemeOptions = new[] { new ThemeOption("深色", AppThemeMode.Dark), new ThemeOption("浅色", AppThemeMode.Light), new ThemeOption("跟随系统", AppThemeMode.System) };
        _selectedThemeOption = ThemeOptions.FirstOrDefault(t => t.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];

        ScanModes = new[]
        {
            new ScanModeOption("本机网卡网段", HostScanMode.AdapterSubnet, "扫描所选网卡 IPv4 地址所在网段（DHCP 自动获取同样适用）"),
            new ScanModeOption("自定义网段 / IP 范围", HostScanMode.CustomRange, "扫描任意候选网段：如 192.168.1.0/24、192.168.1.1-192.168.1.254、192.168.1.* 或单个 IP")
        };
        _selectedScanMode = ScanModes[0];

        PortProtocols = new[]
        {
            new PortProtocolOption("TCP 连接探测", "TCP", PortScanProtocol.Tcp),
            new PortProtocolOption("UDP 数据报探测", "UDP", PortScanProtocol.Udp)
        };
        _selectedPortProtocol = PortProtocols[0];
        IReadOnlyList<PortScanPreset> initialPresets = PortCatalog.GetPresets(PortScanProtocol.Tcp);
        _portPresets = initialPresets;
        _selectedPortPreset = initialPresets[0];
        _portRangeText = _selectedPortPreset.DisplayText;
        _isCustomPorts = false;

        LogFilterPresets = new[]
        {
            new LogFilterPresetOption("全部", true, true, true, true),
            new LogFilterPresetOption("INFO 及以上（隐藏 DEBUG）", false, true, true, true),
            new LogFilterPresetOption("仅警告及以上（WARN+ERROR）", false, false, true, true),
            new LogFilterPresetOption("仅错误（ERROR）", false, false, false, true),
            new LogFilterPresetOption("自定义", false, false, false, false, IsCustom: true)
        };
        _isDebugLogEnabled = _settings.Current.LogFilterDebug;
        _isInfoLogEnabled = _settings.Current.LogFilterInfo;
        _isWarnLogEnabled = _settings.Current.LogFilterWarn;
        _isErrorLogEnabled = _settings.Current.LogFilterError;
        _logKeyword = _settings.Current.LogFilterKeyword ?? string.Empty;
        _selectedLogFilterPreset = FindMatchingLogFilterPreset() ?? LogFilterPresets[^1];
        UpdateLogFilterSummary();

        Logs.CollectionChanged += (_, _) => UpdateStatusSummary();
        ActiveDevices.CollectionChanged += (_, _) => UpdateStatusSummary();
        OpenPorts.CollectionChanged += (_, _) =>
        {
            UpdateStatusSummary();
            ClearPortsCommand.NotifyCanExecuteChanged();
        };

        LogDirectoryText = _logService.Directory;
        UpdateLogDirectoryInfo();
        UpdatePortCountPreview();

        if (!string.IsNullOrEmpty(_settings.LastError))
        {
            AppendLog(AppLogLevel.Warn, _settings.LastError);
        }

        AppendLog(AppLogLevel.Info, $"局域网扫描工具 v{VersionText} 启动，日志目录：{_logService.Directory}");
        AppendLog(AppLogLevel.Debug, "网络探测使用 .NET 内置 Ping / TcpClient / Socket(UDP)；ARP 补充探测使用 Windows iphlpapi!SendARP，不发送任何应用层数据。");
        RefreshAdaptersCore();
    }

    public event Action<AppPage>? NavigationRequested;

    /// <summary>当前版本号：读程序集元数据，改 csproj 的 Version 即自动生效，界面不写死。</summary>
    public string VersionText { get; } = ReadAppVersion();

    /// <summary>当前版本的发布日期（版本升级时同步修改）。</summary>
    public string VersionDateText { get; } = "2026-12-30";

    /// <summary>带前缀的版本号，如 v1.1.4.0。</summary>
    public string VersionDisplayText => $"v{VersionText}";

    /// <summary>标题栏文本：软件名 · 英文名 · 版本号。</summary>
    public string WindowTitle => $"局域网扫描工具 · NetScan · v{VersionText}";

    public IReadOnlyList<PortProtocolOption> PortProtocols { get; }

    public IReadOnlyList<LogFilterPresetOption> LogFilterPresets { get; }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public ObservableCollection<NetworkAdapterInfo> Adapters { get; } = new();

    public ObservableCollection<ActiveDevice> ActiveDevices { get; } = new();

    public RangeObservableCollection<PortScanResult> OpenPorts { get; } = new();

    public RangeObservableCollection<LogEntry> Logs { get; } = new();

    /// <summary>按当前日志筛选条件过滤后的日志列表（绑定到运行日志页）。</summary>
    public RangeObservableCollection<LogEntry> VisibleLogs { get; } = new();

    // ===== 网卡与活跃 IP 扫描 =====

    public IReadOnlyList<ScanModeOption> ScanModes { get; }

    [ObservableProperty]
    private ScanModeOption _selectedScanMode;

    [ObservableProperty]
    private string _customTargetText = "192.168.1.0/24";

    [ObservableProperty]
    private string _targetPreviewText = "—";

    [ObservableProperty]
    private string _targetRelationText = string.Empty;

    [ObservableProperty]
    private bool _targetRelationIsWarning;

    [ObservableProperty]
    private NetworkAdapterInfo? _selectedAdapter;

    [ObservableProperty]
    private ActiveDevice? _selectedDevice;

    [ObservableProperty]
    private bool _isHostScanning;

    [ObservableProperty]
    private string _hostScanStatusText = "就绪：请选择网卡后开始扫描";

    [ObservableProperty]
    private double _hostScanProgress;

    [ObservableProperty]
    private string _hostScanProgressText = string.Empty;

    [ObservableProperty]
    private string _pingTimeoutText = "300";

    [ObservableProperty]
    private string _hostConcurrencyText = "128";

    [ObservableProperty]
    private bool _useArpFallback = true;

    [ObservableProperty]
    private bool _resolveHostName = true;

    // ===== 端口扫描 =====

    [ObservableProperty]
    private PortProtocolOption _selectedPortProtocol;

    [ObservableProperty]
    private IReadOnlyList<PortScanPreset> _portPresets = Array.Empty<PortScanPreset>();

    [ObservableProperty]
    private PortScanPreset _selectedPortPreset;

    [ObservableProperty]
    private string _portRangeText;

    [ObservableProperty]
    private bool _isCustomPorts;

    [ObservableProperty]
    private string _portCountPreviewText = string.Empty;

    [ObservableProperty]
    private string _portTimeoutText = "300";

    [ObservableProperty]
    private string _portConcurrencyText = "128";

    [ObservableProperty]
    private bool _isPortScanning;

    [ObservableProperty]
    private string _portScanStatusText = "就绪：请先选择活跃设备";

    [ObservableProperty]
    private double _portScanProgress;

    [ObservableProperty]
    private string _portScanProgressText = string.Empty;

    [ObservableProperty]
    private bool _showOpenOrFiltered;

    [ObservableProperty]
    private string _portEmptyHint = DefaultPortEmptyHint;

    [ObservableProperty]
    private string _portClearNotice = string.Empty;

    [ObservableProperty]
    private bool _hasPortClearNotice;

    // ===== 日志 / 主题 / 状态栏 =====

    [ObservableProperty]
    private string _logDirectoryText = string.Empty;

    [ObservableProperty]
    private string _logDirectoryModeText = string.Empty;

    [ObservableProperty]
    private string _logFilePathText = string.Empty;

    [ObservableProperty]
    private string _latestLogText = string.Empty;

    [ObservableProperty]
    private AppLogLevel _latestLogLevel = AppLogLevel.Info;

    [ObservableProperty]
    private ThemeOption? _selectedThemeOption;

    [ObservableProperty]
    private string _statusSummaryText = string.Empty;

    // ===== 日志筛选（等级多选 / 快捷组合 / 关键字，持久化） =====

    [ObservableProperty]
    private bool _isDebugLogEnabled;

    [ObservableProperty]
    private bool _isInfoLogEnabled;

    [ObservableProperty]
    private bool _isWarnLogEnabled;

    [ObservableProperty]
    private bool _isErrorLogEnabled;

    [ObservableProperty]
    private string _logKeyword = string.Empty;

    [ObservableProperty]
    private LogFilterPresetOption _selectedLogFilterPreset;

    [ObservableProperty]
    private string _logFilterSummaryText = "显示 0 / 0 条";

    [ObservableProperty]
    private string _logClearNotice = string.Empty;

    [ObservableProperty]
    private bool _hasLogClearNotice;

    /// <summary>高级探测参数折叠时的摘要，让用户不展开也能确认当前设置。</summary>
    public string HostAdvancedSummary =>
        $"Ping {PingTimeoutText} ms · 并发 {HostConcurrencyText} · ARP 补充{(UseArpFallback ? "开" : "关")} · 主机名解析{(ResolveHostName ? "开" : "关")}";

    /// <summary>端口扫描高级参数折叠时的摘要。</summary>
    public string PortAdvancedSummary =>
        $"超时 {PortTimeoutText} ms · 并发 {PortConcurrencyText}"
        + (IsUdpProtocol ? $" · 开放或过滤{(ShowOpenOrFiltered ? "显示" : "仅统计")}" : string.Empty);

    public bool CanEditAdapter => !IsHostScanning;

    public bool IsCustomScanMode => SelectedScanMode?.Mode == HostScanMode.CustomRange;

    public bool CanEditPortSettings => !IsPortScanning;

    public bool IsUdpProtocol => SelectedPortProtocol?.Protocol == PortScanProtocol.Udp;

    public bool CanShowOpenOrFiltered => !IsPortScanning && IsUdpProtocol;

    public bool HasSelectedDevice => SelectedDevice is not null;

    public string TargetIpText => SelectedDevice?.IPAddress ?? "—";

    public string TargetSummaryText => SelectedDevice is null
        ? "尚未选择活跃设备。请先到“设备发现”页扫描并选择一台设备。"
        : $"IP {SelectedDevice.IPAddress} · MAC {SelectedDevice.MacText} · 主机名 {SelectedDevice.HostNameText} · 探测方式 {SelectedDevice.DetectionMethod}"
          + (SelectedDevice.IsLocal ? " · 本机" : string.Empty);

    public string HostScanButtonText => IsHostScanning ? "正在扫描…" : "开始扫描活跃 IP";

    public string PortScanButtonText => IsPortScanning ? "正在扫描…" : "开始扫描端口";

    public string PortResultHint => SelectedPortProtocol?.Protocol == PortScanProtocol.Udp
        ? "UDP 无连接：收到应答 = 开放；ICMP 端口不可达 = 关闭（不列出）；超时无应答 = 开放或过滤"
        : "仅列出可建立 TCP 连接的端口，不发送任何应用层数据";

    // ===== 网卡刷新 =====

    [RelayCommand(CanExecute = nameof(CanRefreshAdapters))]
    private void RefreshAdapters()
    {
        RefreshAdaptersCore();
    }

    private string ResetPortEmptyHintValue() =>
        SelectedDevice is null
            ? DefaultPortEmptyHint
            : "点击「开始扫描端口」，开放端口会显示在这里。";

    private bool CanRefreshAdapters() => !IsHostScanning;

    private void RefreshAdaptersCore()
    {
        try
        {
            string? previousId = SelectedAdapter?.Id;
            IReadOnlyList<NetworkAdapterInfo> adapters = _adapterService.GetAdapters();

            Adapters.Clear();
            foreach (NetworkAdapterInfo adapter in adapters)
            {
                Adapters.Add(adapter);
            }

            NetworkAdapterInfo? selected = Adapters.FirstOrDefault(a => a.Id == previousId)
                ?? Adapters.FirstOrDefault(a => a.Gateway is not null && !a.IsVirtual)
                ?? Adapters.FirstOrDefault(a => !a.IsVirtual)
                ?? Adapters.FirstOrDefault();

            SelectedAdapter = selected;

            if (selected is null)
            {
                HostScanStatusText = "未检测到可用的 IPv4 网络适配器，请确认网卡已连接并启用";
                AppendLog(AppLogLevel.Warn, "未检测到可用的 IPv4 网络适配器（仅枚举已启用且非回环的网卡）");
            }
            else
            {
                AppendLog(AppLogLevel.Info, $"已加载 {Adapters.Count} 个网络适配器，当前选择：{selected.DisplayText}（{selected.AddressModeText}，可用主机 {selected.UsableHostCount:N0} 个）");
                if (selected.IsApipa)
                {
                    AppendLog(AppLogLevel.Warn, "所选网卡为 169.254 自动专用地址（未从 DHCP 获取到 IPv4 地址）：可扫描本链路 169.254 设备，或切换到“自定义网段 / IP 范围”探测候选网段");
                }
                if (selected.UsableHostCount > 65534)
                {
                    AppendLog(AppLogLevel.Warn, $"所选网段可用主机数为 {selected.UsableHostCount:N0}，超过 65534 上限，请选择掩码更大的网卡或改用自定义范围");
                }
            }
        }
        catch (Exception ex)
        {
            HostScanStatusText = "枚举网络适配器失败：" + ex.Message;
            AppendLog(AppLogLevel.Error, "枚举网络适配器失败：" + ex.Message);
        }

        UpdateTargetPreview();
        UpdateCommandStates();
        UpdateStatusSummary();
    }

    partial void OnSelectedAdapterChanged(NetworkAdapterInfo? value)
    {
        if (IsHostScanning)
        {
            return;
        }

        ResetHostScanResults();
        HostScanStatusText = value is null
            ? "就绪：未选择网卡"
            : $"就绪：{value.RangeText}（可用主机 {value.UsableHostCount:N0} 个，{value.AddressModeText}），点击“开始扫描活跃 IP”";

        if (value is not null)
        {
            AppendLog(AppLogLevel.Debug, $"网卡切换为：{value.DisplayText}，{value.AddressModeText}，可用范围 {value.RangeText}，共 {value.UsableHostCount:N0} 个地址");
        }

        UpdateTargetPreview();
        UpdateCommandStates();
        UpdateStatusSummary();
    }

    partial void OnSelectedScanModeChanged(ScanModeOption value)
    {
        OnPropertyChanged(nameof(IsCustomScanMode));
        if (!IsHostScanning)
        {
            ResetHostScanResults();
            UpdateHostScanReadyStatus();
        }

        UpdateTargetPreview();
    }

    partial void OnCustomTargetTextChanged(string value)
    {
        if (IsHostScanning)
        {
            return;
        }

        ResetHostScanResults();
        UpdateHostScanReadyStatus();
        UpdateTargetPreview();
    }

    private void ResetHostScanResults()
    {
        ActiveDevices.Clear();
        SelectedDevice = null;
        OpenPorts.Clear();
        PortEmptyHint = ResetPortEmptyHintValue();
        HostScanProgress = 0;
        HostScanProgressText = string.Empty;
    }

    private void UpdateHostScanReadyStatus()
    {
        if (SelectedAdapter is null)
        {
            HostScanStatusText = "就绪：未选择网卡";
            return;
        }

        if (TryBuildCurrentTarget(out ScanTargetInfo? target, out string error) && target is not null)
        {
            HostScanStatusText = $"就绪：{target.DisplayName} {target.RangeText}（共 {target.HostCount:N0} 个地址），点击“开始扫描活跃 IP”";
        }
        else
        {
            HostScanStatusText = "目标范围待修正：" + error;
        }
    }

    private bool TryBuildCurrentTarget(out ScanTargetInfo? target, out string error)
    {
        target = null;
        error = string.Empty;
        NetworkAdapterInfo? adapter = SelectedAdapter;
        if (adapter is null)
        {
            error = "未检测到可用的 IPv4 网络适配器";
            return false;
        }

        if (IsCustomScanMode)
        {
            return ScanTargetParser.TryParse(CustomTargetText, out target, out error);
        }

        target = ScanTargetInfo.FromAdapter(adapter);
        if (target.HostCount <= 0)
        {
            error = "所选网卡没有可扫描的主机地址";
            return false;
        }

        return true;
    }

    private void UpdateTargetPreview()
    {
        NetworkAdapterInfo? adapter = SelectedAdapter;
        if (adapter is null)
        {
            TargetPreviewText = "—";
            TargetRelationText = "未检测到可用的 IPv4 网络适配器，请连接网线或启用网卡后点击「刷新网卡」";
            TargetRelationIsWarning = true;
            return;
        }

        if (!IsCustomScanMode)
        {
            ScanTargetInfo adapterTarget = ScanTargetInfo.FromAdapter(adapter);
            TargetPreviewText = adapterTarget.SummaryText;
            TargetRelationText = adapter.IsApipa
                ? "注意：本机网卡为 169.254 自动地址（未获取 DHCP），仅能发现同链路自动地址设备；其它网段请改用「自定义网段 / IP 范围」"
                : $"本机网卡网段 · {adapter.AddressModeText}（{adapter.IPv4Text}/{adapter.PrefixLength}）";
            TargetRelationIsWarning = adapter.IsApipa || adapterTarget.HostCount > ScanTargetParser.MaxHostCount;
            return;
        }

        if (!ScanTargetParser.TryParse(CustomTargetText, out ScanTargetInfo? target, out string error) || target is null)
        {
            TargetPreviewText = "—";
            TargetRelationText = $"目标格式有误：{error}。请修正后重新输入，例如 192.168.1.0/24。";
            TargetRelationIsWarning = true;
            return;
        }

        TargetPreviewText = target.SummaryText;
        if (IsRangeInsideAdapterSubnet(target, adapter))
        {
            TargetRelationText = $"与所选网卡同网段（{adapter.AddressModeText}），可使用 Ping + ARP 探测";
            TargetRelationIsWarning = false;
        }
        else if (adapter.Gateway is not null)
        {
            TargetRelationText = "注意：跨网段目标仅执行 Ping（ARP 不适用），需网关可路由到目标网段";
            TargetRelationIsWarning = true;
        }
        else
        {
            TargetRelationText = "注意：与所选网卡不同网段且本机无网关，通常无法到达；直连设备请将网卡改到目标网段，或连接可分配该网段的 DHCP";
            TargetRelationIsWarning = true;
        }
    }

    private static bool IsRangeInsideAdapterSubnet(ScanTargetInfo target, NetworkAdapterInfo adapter)
    {
        uint mask = SubnetCalculator.ToUInt32(adapter.SubnetMask);
        return (target.StartValue & mask) == adapter.NetworkAddressValue
            && (target.EndValue & mask) == adapter.NetworkAddressValue;
    }

    // ===== 活跃 IP 扫描 =====

    [RelayCommand(CanExecute = nameof(CanStartHostScan))]
    private async Task StartHostScanAsync()
    {
        NetworkAdapterInfo? adapter = SelectedAdapter;
        if (adapter is null)
        {
            return;
        }

        if (!TryBuildCurrentTarget(out ScanTargetInfo? target, out string targetError) || target is null)
        {
            HostScanStatusText = "扫描目标错误：" + targetError;
            AppendLog(AppLogLevel.Error, "活跃 IP 扫描目标错误：" + targetError);
            return;
        }

        bool rangeOnLink = IsRangeInsideAdapterSubnet(target, adapter);
        bool hasGateway = adapter.Gateway is not null;

        if (!TryReadInt(PingTimeoutText, 100, 5000, "Ping 超时", out int timeoutMs, out string? timeoutError))
        {
            HostScanStatusText = "扫描参数错误：" + timeoutError;
            AppendLog(AppLogLevel.Error, "活跃 IP 扫描参数错误：" + timeoutError);
            return;
        }

        if (!TryReadInt(HostConcurrencyText, 1, 512, "扫描并发数", out int concurrency, out string? concurrencyError))
        {
            HostScanStatusText = "扫描参数错误：" + concurrencyError;
            AppendLog(AppLogLevel.Error, "活跃 IP 扫描参数错误：" + concurrencyError);
            return;
        }

        _hostScanCts?.Dispose();
        var cts = new CancellationTokenSource();
        _hostScanCts = cts;
        int generation = ++_hostScanGeneration;

        IsHostScanning = true;
        ActiveDevices.Clear();
        SelectedDevice = null;
        OpenPorts.Clear();
        PortEmptyHint = ResetPortEmptyHintValue();
        HostScanProgress = 0;
        HostScanProgressText = $"0 / {target.HostCount:N0}";
        HostScanStatusText = $"正在扫描 {target.DisplayName} {target.RangeText}（共 {target.HostCount:N0} 个地址）...";

        AppendLog(AppLogLevel.Info,
            $"开始扫描活跃 IP：{target.DisplayName} {target.RangeText}，共 {target.HostCount:N0} 个地址；所选网卡 {adapter.DisplayText}（{adapter.AddressModeText}），Ping/ARP 绑定源地址 {adapter.IPv4Address}；Ping 超时 {timeoutMs} ms，并发 {concurrency}，ARP 补充探测={(UseArpFallback ? "开" : "关")}，解析主机名={(ResolveHostName ? "开" : "关")}");
        if (UseArpFallback && target.HostCount > 1024)
        {
            AppendLog(AppLogLevel.Warn,
                $"当前目标共 {target.HostCount:N0} 个地址，ARP 补充探测对每个 Ping 无响应地址约需 3~4 秒（已并发处理），耗时较长；如只需快速发现常规在线设备，可关闭“ARP 补充探测”");
        }
        if (UseArpFallback && !rangeOnLink)
        {
            AppendLog(AppLogLevel.Warn,
                "目标范围与所选网卡不在同一网段：ARP 补充探测只对同网段地址生效，跨网段地址仅执行 Ping 探测，需要网关/路由可达目标网段");
        }
        if (adapter.IsApipa)
        {
            AppendLog(AppLogLevel.Warn,
                "所选网卡为 169.254 自动地址（未从 DHCP 获取 IPv4 地址）：只能扫描本链路 169.254 地址；如对方为静态私网 IP，请改用“自定义网段 / IP 范围”输入候选网段并确认路由可达，或让本机网卡加入目标网段");
        }
        if (target.IsCustom && !rangeOnLink && !hasGateway)
        {
            AppendLog(AppLogLevel.Warn,
                "当前网卡未配置网关，跨网段目标通常无法到达；直连设备请把本机网卡改到目标网段，或连接可分配该网段的 DHCP");
        }

        var progress = new Progress<HostScanProgress>(p =>
        {
            if (generation != _hostScanGeneration)
            {
                return;
            }

            HostScanProgress = p.Total > 0 ? Math.Min(100.0, p.Scanned * 100.0 / p.Total) : 0;
            HostScanProgressText = $"{p.PhaseScanned:N0} / {p.PhaseTotal:N0}";
            HostScanStatusText = p.Phase switch
            {
                "ARP" => $"正在 ARP 补充探测：已处理 {p.PhaseScanned:N0} / {p.PhaseTotal:N0} 个 Ping 无响应地址，发现 {p.ActiveCount} 台活跃设备",
                "DONE" => $"扫描完成：发现 {p.ActiveCount} 台活跃设备",
                _ => $"正在 Ping 探测：已处理 {p.PhaseScanned:N0} / {p.PhaseTotal:N0} 个地址，发现 {p.ActiveCount} 台活跃设备"
            };

            if (p.NewDevice is not null && IsHostScanning
                && !ActiveDevices.Any(d => d.IPAddress == p.NewDevice.IPAddress))
            {
                // 发现一台立即加入列表：扫描中即可看到设备逐台出现，无需等扫描结束
                ActiveDevice device = p.NewDevice;
                ActiveDevices.Add(device);
                AppendLog(AppLogLevel.Info,
                    $"  发现设备 {device.IPAddress} · MAC {device.MacText} · 主机名 {device.HostNameText} · {device.LatencyText} · {device.DetectionMethod}{(string.IsNullOrWhiteSpace(device.NoteText) ? string.Empty : " · " + device.NoteText)}");
            }
        });

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var options = new HostScanOptions
            {
                PingTimeoutMs = timeoutMs,
                Concurrency = concurrency,
                UseArpFallback = UseArpFallback,
                ResolveHostName = ResolveHostName
            };

            IReadOnlyList<ActiveDevice> results = await _hostScanService.ScanAsync(adapter, target, options, progress, cts.Token);
            if (generation != _hostScanGeneration)
            {
                return;
            }

            stopwatch.Stop();
            // 扫描过程中设备已逐台加入列表，这里只做核对补齐与按 IP 排序，不清空重建，避免列表闪烁与已选设备丢失
            SyncActiveDevices(results);

            HostScanProgress = 100;
            HostScanProgressText = $"{target.HostCount:N0} / {target.HostCount:N0}";

            if (results.Count == 0)
            {
                HostScanStatusText = $"扫描完成：未发现活跃设备（用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Warn, $"活跃 IP 扫描完成：未发现活跃设备，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
            }
            else
            {
                HostScanStatusText = $"扫描完成：发现 {results.Count} 台活跃设备（用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒），请选择设备后扫描端口";
                AppendLog(AppLogLevel.Info, $"活跃 IP 扫描完成：发现 {results.Count} 台活跃设备，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
                if (SelectedDevice is null || !ActiveDevices.Contains(SelectedDevice))
                {
                    SelectedDevice = ActiveDevices.FirstOrDefault(d => !d.IsLocal) ?? ActiveDevices.FirstOrDefault();
                }
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (generation == _hostScanGeneration)
            {
                HostScanStatusText = $"已停止扫描：已发现 {ActiveDevices.Count} 台活跃设备";
                AppendLog(AppLogLevel.Warn, $"活跃 IP 扫描已取消，已发现 {ActiveDevices.Count} 台设备");
            }
        }
        catch (Exception ex)
        {
            if (generation == _hostScanGeneration)
            {
                HostScanStatusText = "扫描失败：" + ex.Message;
                AppendLog(AppLogLevel.Error, "活跃 IP 扫描失败：" + ex.Message);
            }
        }
        finally
        {
            if (generation == _hostScanGeneration)
            {
                stopwatch.Stop();
                IsHostScanning = false;
                _hostScanCts?.Dispose();
                _hostScanCts = null;
                UpdateStatusSummary();
            }
        }
    }

    private bool CanStartHostScan() => !IsHostScanning && SelectedAdapter is not null;

    /// <summary>
    /// 扫描结束后把列表与最终结果（按 IP 升序）核对一致：移除多余项、补齐遗漏项，并通过 Move 排序，不整体清空重建。
    /// </summary>
    private void SyncActiveDevices(IReadOnlyList<ActiveDevice> results)
    {
        var resultIps = new HashSet<string>(results.Select(d => d.IPAddress));
        for (int i = ActiveDevices.Count - 1; i >= 0; i--)
        {
            if (!resultIps.Contains(ActiveDevices[i].IPAddress))
            {
                ActiveDevices.RemoveAt(i);
            }
        }

        for (int targetIndex = 0; targetIndex < results.Count; targetIndex++)
        {
            string ip = results[targetIndex].IPAddress;
            int existingIndex = -1;
            for (int j = targetIndex; j < ActiveDevices.Count; j++)
            {
                if (ActiveDevices[j].IPAddress == ip)
                {
                    existingIndex = j;
                    break;
                }
            }

            if (existingIndex < 0)
            {
                ActiveDevices.Insert(targetIndex, results[targetIndex]);
            }
            else if (existingIndex != targetIndex)
            {
                ActiveDevices.Move(existingIndex, targetIndex);
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelHostScan))]
    private void CancelHostScan()
    {
        if (_hostScanCts is { IsCancellationRequested: false } cts)
        {
            AppendLog(AppLogLevel.Info, "正在停止活跃 IP 扫描...");
            cts.Cancel();
        }
    }

    private bool CanCancelHostScan() => IsHostScanning;

    // ===== 设备选择与页间导航 =====

    partial void OnSelectedDeviceChanged(ActiveDevice? value)
    {
        if (IsPortScanning)
        {
            _portScanGeneration++;
            _portScanCts?.Cancel();
            _portScanCts?.Dispose();
            _portScanCts = null;
            IsPortScanning = false;
            AppendLog(AppLogLevel.Warn, "目标设备已变更，已停止正在进行的端口扫描");
        }

        OpenPorts.Clear();
        DismissPortClearNotice();
        PortEmptyHint = ResetPortEmptyHintValue();
        PortScanProgress = 0;
        PortScanProgressText = string.Empty;
        PortScanStatusText = value is null
            ? "就绪：请先选择活跃设备"
            : $"就绪：目标 {value.IPAddress}（{value.HostNameText}），点击“开始扫描端口”";

        OnPropertyChanged(nameof(TargetIpText));
        OnPropertyChanged(nameof(TargetSummaryText));
        OnPropertyChanged(nameof(HasSelectedDevice));

        if (value is not null)
        {
            AppendLog(AppLogLevel.Debug,
                $"已选择活跃设备：{value.IPAddress}（主机名 {value.HostNameText}，MAC {value.MacText}，探测方式 {value.DetectionMethod}{(value.IsLocal ? "，本机" : string.Empty)}）");
        }

        UpdateCommandStates();
        UpdateStatusSummary();
    }

    [RelayCommand(CanExecute = nameof(CanGoPortScan))]
    private void GoPortScan()
    {
        if (SelectedDevice is null)
        {
            return;
        }

        AppendLog(AppLogLevel.Info, $"准备扫描端口，目标设备：{SelectedDevice.IPAddress}（{SelectedDevice.HostNameText}）");
        NavigationRequested?.Invoke(AppPage.PortScan);
    }

    private bool CanGoPortScan() => SelectedDevice is not null;

    [RelayCommand]
    private void GoDiscovery()
    {
        NavigationRequested?.Invoke(AppPage.Discovery);
    }

    // ===== 远程桌面（VNC） =====

    /// <summary>远程桌面页默认带出的目标 IP（从端口扫描结果跳转时写入）。</summary>
    [ObservableProperty]
    private string _remoteDesktopHost = string.Empty;

    /// <summary>远程桌面页默认带出的端口（默认 VNC 5900）。</summary>
    [ObservableProperty]
    private int _remoteDesktopPort = 5900;

    /// <summary>从端口扫描结果打开发起远程桌面：带入当前目标 IP 与 VNC 端口并切换页面。</summary>
    [RelayCommand]
    private void OpenRemoteDesktop(PortScanResult? result)
    {
        if (result is null || SelectedDevice is null)
        {
            return;
        }

        RemoteDesktopHost = SelectedDevice.IPAddress;
        RemoteDesktopPort = result.Port;
        AppendLog(AppLogLevel.Info, $"准备打开远程桌面：{RemoteDesktopHost}:{RemoteDesktopPort}（VNC），请在弹出的页面输入 VNC 密码");
        NavigationRequested?.Invoke(AppPage.RemoteDesktop);
    }

    /// <summary>供远程桌面页写入日志。</summary>
    public void ReportRemoteDesktopLog(AppLogLevel level, string message) => AppendLog(level, message);

    /// <summary>公共更新管理器等外部模块写日志：同时落文件并进入运行日志页列表。</summary>
    public void AppendExternalLog(AppLogLevel level, string message) => AppendLog(level, message);

    // ===== 端口扫描 =====

    partial void OnSelectedPortProtocolChanged(PortProtocolOption value)
    {
        if (value is null)
        {
            return;
        }

        int selectedIndex = 0;
        if (SelectedPortPreset is not null)
        {
            for (int i = 0; i < PortPresets.Count; i++)
            {
                if (PortPresets[i].Name == SelectedPortPreset.Name)
                {
                    selectedIndex = i;
                    break;
                }
            }
        }

        IReadOnlyList<PortScanPreset> presets = PortCatalog.GetPresets(value.Protocol);
        PortPresets = presets;
        SelectedPortPreset = presets[Math.Clamp(selectedIndex, 0, presets.Count - 1)];
        OnPropertyChanged(nameof(PortResultHint));
        OnPropertyChanged(nameof(PortAdvancedSummary));
        OnPropertyChanged(nameof(IsUdpProtocol));
        OnPropertyChanged(nameof(CanShowOpenOrFiltered));
        UpdatePortCountPreview();
        AppendLog(AppLogLevel.Info, $"端口扫描协议切换为 {value.DisplayName}");
    }

    partial void OnSelectedPortPresetChanged(PortScanPreset value)
    {
        if (value is null)
        {
            return;
        }

        bool wasCustom = IsCustomPorts;
        if (wasCustom && !value.IsCustom)
        {
            _customPortText = PortRangeText;
        }

        IsCustomPorts = value.IsCustom;
        if (value.IsCustom)
        {
            PortRangeText = string.IsNullOrWhiteSpace(_customPortText) ? value.DisplayText : _customPortText;
        }
        else
        {
            PortRangeText = value.DisplayText;
        }

        UpdatePortCountPreview();
    }

    partial void OnPortRangeTextChanged(string value)
    {
        if (IsCustomPorts)
        {
            _customPortText = value ?? string.Empty;
        }

        UpdatePortCountPreview();
    }

    private void UpdatePortCountPreview()
    {
        if (SelectedPortPreset is null)
        {
            PortCountPreviewText = string.Empty;
            return;
        }

        PortCountPreviewText = TryGetPorts(out List<int> ports, out string? error)
            ? $"将扫描 {ports.Count:N0} 个 {SelectedPortProtocol?.ShortName ?? "TCP"} 端口"
            : "端口格式错误：" + error;
    }

    private bool TryGetPorts(out List<int> ports, out string? error)
    {
        ports = new List<int>();
        error = null;

        try
        {
            if (SelectedPortPreset is null)
            {
                error = "请选择端口预设";
                return false;
            }

            if (SelectedPortPreset.IsCustom)
            {
                ports = PortSpecParser.Parse(PortRangeText).ToList();
            }
            else if (SelectedPortPreset.Ports is not null)
            {
                ports = SelectedPortPreset.Ports.Distinct().OrderBy(p => p).ToList();
            }
            else if (!string.IsNullOrWhiteSpace(SelectedPortPreset.RangeText))
            {
                ports = PortSpecParser.Parse(SelectedPortPreset.RangeText).ToList();
            }
            else
            {
                error = "端口预设内容为空";
                return false;
            }

            if (ports.Count == 0)
            {
                error = "没有可扫描的端口";
                return false;
            }

            return true;
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartPortScan))]
    private async Task StartPortScanAsync()
    {
        ActiveDevice? device = SelectedDevice;
        if (device is null)
        {
            return;
        }

        PortScanProtocol protocol = SelectedPortProtocol?.Protocol ?? PortScanProtocol.Tcp;
        string protocolName = protocol == PortScanProtocol.Udp ? "UDP" : "TCP";

        if (!TryGetPorts(out List<int> ports, out string? portError))
        {
            PortScanStatusText = "端口设置错误：" + portError;
            AppendLog(AppLogLevel.Error, "端口设置错误：" + portError);
            return;
        }

        if (!TryReadInt(PortTimeoutText, 50, 5000, "探测超时", out int timeoutMs, out string? timeoutError))
        {
            PortScanStatusText = "扫描参数错误：" + timeoutError;
            AppendLog(AppLogLevel.Error, "端口扫描参数错误：" + timeoutError);
            return;
        }

        if (!TryReadInt(PortConcurrencyText, 1, 1024, "扫描并发数", out int concurrency, out string? concurrencyError))
        {
            PortScanStatusText = "扫描参数错误：" + concurrencyError;
            AppendLog(AppLogLevel.Error, "端口扫描参数错误：" + concurrencyError);
            return;
        }

        _portScanCts?.Dispose();
        var cts = new CancellationTokenSource();
        _portScanCts = cts;
        int generation = ++_portScanGeneration;

        IsPortScanning = true;
        OpenPorts.Clear();
        DismissPortClearNotice();
        PortEmptyHint = "正在扫描端口，开放端口会逐条显示在这里。";
        PortScanProgress = 0;
        PortScanProgressText = $"0 / {ports.Count:N0}";
        PortScanStatusText = $"正在扫描 {device.IPAddress} 的 {ports.Count:N0} 个 {protocolName} 端口...";

        AppendLog(AppLogLevel.Info,
            $"开始扫描 {protocolName} 端口：目标 {device.IPAddress}（{device.HostNameText}），预设“{SelectedPortPreset?.Name}”，共 {ports.Count:N0} 个端口，超时 {timeoutMs} ms，并发 {concurrency}"
            + (protocol == PortScanProtocol.Udp ? $"，显示开放或过滤={(ShowOpenOrFiltered ? "开（最多 2,000 条）" : "关")}" : string.Empty));
        if (protocol == PortScanProtocol.Udp)
        {
            AppendLog(AppLogLevel.Info,
                "UDP 无连接探测：发送空数据报；收到应答 = 开放，收到 ICMP 端口不可达 = 关闭，超时无应答 = 开放或过滤（无法确认开放，可能被防火墙过滤；默认只统计不列出）");
        }

        var progress = new Progress<PortScanProgress>(p =>
        {
            if (generation != _portScanGeneration)
            {
                return;
            }

            PortScanProgress = p.Total > 0 ? p.Scanned * 100.0 / p.Total : 0;
            PortScanProgressText = $"{p.Scanned:N0} / {p.Total:N0}";
            PortScanStatusText = protocol == PortScanProtocol.Udp
                ? $"正在扫描：已探测 {p.Scanned:N0} / {p.Total:N0} 个端口，确认开放 {p.OpenCount} 个，开放或过滤 {p.FilteredCount} 个"
                : $"正在扫描：已探测 {p.Scanned:N0} / {p.Total:N0} 个端口，发现 {p.OpenCount} 个开放端口";

            if (p.NewOpenPort is not null && IsPortScanning
                && !OpenPorts.Any(r => r.Port == p.NewOpenPort.Port && r.Protocol == p.NewOpenPort.Protocol))
            {
                OpenPorts.Add(p.NewOpenPort);
            }
        });

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var options = new PortScanOptions
            {
                TimeoutMs = timeoutMs,
                Concurrency = concurrency,
                Protocol = protocol,
                ShowOpenOrFiltered = protocol == PortScanProtocol.Udp && ShowOpenOrFiltered,
                MaxOpenOrFilteredResults = 2000
            };
            PortScanReport report = await _portScanService.ScanAsync(device.IPAddress, ports, options, progress, cts.Token);
            if (generation != _portScanGeneration)
            {
                return;
            }

            stopwatch.Stop();
            // 整体替换集合，只触发一次界面刷新，避免海量结果逐条 Add 卡死界面
            OpenPorts.ReplaceAll(report.Results);

            PortScanProgress = 100;
            PortScanProgressText = $"{ports.Count:N0} / {ports.Count:N0}";
            PortEmptyHint = "未发现开放端口。可切换端口预设或协议后重新扫描。";

            if (protocol == PortScanProtocol.Udp)
            {
                int shownFilteredCount = report.Results.Count(r => r.State != "开放");
                string listNote = string.Empty;
                if (report.FilteredCount > 0)
                {
                    if (!ShowOpenOrFiltered)
                    {
                        listNote = "；列表仅列出确认开放端口";
                        if (report.OpenCount == 0)
                        {
                            PortEmptyHint = $"未确认开放端口；开放或过滤 {report.FilteredCount:N0} 个（未列出，可勾选“显示开放或过滤”后重新扫描查看）";
                        }
                    }
                    else if (shownFilteredCount < report.FilteredCount)
                    {
                        listNote = $"；开放或过滤仅列出前 {shownFilteredCount:N0} 个";
                    }
                }

                if (report.OpenCount == 0 && report.FilteredCount == 0)
                {
                    PortScanStatusText = $"扫描完成：未发现开放端口（共探测 {report.Total:N0} 个 UDP 端口，关闭 {report.ClosedCount:N0} 个，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                    AppendLog(AppLogLevel.Warn, $"UDP 端口扫描完成：目标 {device.IPAddress} 未发现开放端口，关闭 {report.ClosedCount:N0} 个，共探测 {report.Total:N0} 个端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
                }
                else
                {
                    PortScanStatusText = $"扫描完成：确认开放 {report.OpenCount:N0} 个，开放或过滤 {report.FilteredCount:N0} 个，关闭 {report.ClosedCount:N0} 个（共探测 {report.Total:N0} 个 UDP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）{listNote}";
                    AppendLog(report.OpenCount > 0 ? AppLogLevel.Info : AppLogLevel.Warn,
                        $"UDP 端口扫描完成：目标 {device.IPAddress} 确认开放 {report.OpenCount:N0} 个，开放或过滤 {report.FilteredCount:N0} 个，关闭 {report.ClosedCount:N0} 个，共探测 {report.Total:N0} 个端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒{listNote}");
                    foreach (PortScanResult result in report.Results)
                    {
                        if (result.State == "开放")
                        {
                            AppendLog(AppLogLevel.Info, $"  开放 {result.Port} · {result.Service} · UDP · {result.Description} · 耗时 {result.ConnectTimeText}");
                        }
                    }
                }
            }
            else if (report.OpenCount == 0)
            {
                PortScanStatusText = $"扫描完成：未发现开放端口（共探测 {report.Total:N0} 个 TCP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Warn, $"端口扫描完成：目标 {device.IPAddress} 未发现开放端口，共探测 {report.Total:N0} 个 TCP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
            }
            else
            {
                PortScanStatusText = $"扫描完成：发现 {report.OpenCount} 个开放端口（共探测 {report.Total:N0} 个 TCP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Info, $"端口扫描完成：目标 {device.IPAddress} 发现 {report.OpenCount} 个开放端口，共探测 {report.Total:N0} 个端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
                foreach (PortScanResult result in report.Results)
                {
                    AppendLog(AppLogLevel.Info, $"  开放端口 {result.Port} · {result.Service} · TCP · 开放 · 连接耗时 {result.ConnectTimeText}");
                }
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (generation == _portScanGeneration)
            {
                PortScanStatusText = protocol == PortScanProtocol.Udp
                    ? $"已停止扫描：已确认开放 {OpenPorts.Count} 个（开放或过滤结果仅在扫描完成后列出）"
                    : $"已停止扫描：已发现 {OpenPorts.Count} 个开放端口";
                AppendLog(AppLogLevel.Warn, protocol == PortScanProtocol.Udp
                    ? $"UDP 端口扫描已取消，已确认开放 {OpenPorts.Count} 个"
                    : $"端口扫描已取消，已发现 {OpenPorts.Count} 个开放端口");
            }
        }
        catch (Exception ex)
        {
            if (generation == _portScanGeneration)
            {
                PortScanStatusText = "扫描失败：" + ex.Message;
                AppendLog(AppLogLevel.Error, "端口扫描失败：" + ex.Message);
            }
        }
        finally
        {
            if (generation == _portScanGeneration)
            {
                stopwatch.Stop();
                IsPortScanning = false;
                _portScanCts?.Dispose();
                _portScanCts = null;
                UpdateStatusSummary();
            }
        }
    }

    private bool CanStartPortScan() => !IsPortScanning && SelectedDevice is not null;

    [RelayCommand(CanExecute = nameof(CanCancelPortScan))]
    private void CancelPortScan()
    {
        if (_portScanCts is { IsCancellationRequested: false } cts)
        {
            AppendLog(AppLogLevel.Info, "正在停止端口扫描...");
            cts.Cancel();
        }
    }

    private bool CanCancelPortScan() => IsPortScanning;

    [RelayCommand(CanExecute = nameof(CanClearPorts))]
    private void ClearPorts()
    {
        if (IsPortScanning || OpenPorts.Count == 0)
        {
            return;
        }

        int clearedCount = OpenPorts.Count;
        _clearedPortsSnapshot = OpenPorts.ToList();
        OpenPorts.Clear();
        PortEmptyHint = ResetPortEmptyHintValue();
        PortClearNotice = $"已清空 {clearedCount:N0} 条扫描结果，可撤销。";
        HasPortClearNotice = true;
        PortScanStatusText = SelectedDevice is null
            ? "就绪：请先选择活跃设备"
            : "扫描结果已清空：可点击「撤销」恢复，或重新扫描。";
        ClearPortsCommand.NotifyCanExecuteChanged();
    }

    private bool CanClearPorts() => !IsPortScanning && OpenPorts.Count > 0;

    [RelayCommand]
    private void UndoClearPorts()
    {
        if (_clearedPortsSnapshot is null || _clearedPortsSnapshot.Count == 0)
        {
            DismissPortClearNotice();
            return;
        }

        List<PortScanResult> restored = _clearedPortsSnapshot;
        OpenPorts.ReplaceAll(restored);
        PortEmptyHint = ResetPortEmptyHintValue();
        PortScanStatusText = SelectedDevice is null
            ? "就绪：请先选择活跃设备"
            : $"已恢复 {restored.Count:N0} 条扫描结果（目标 {SelectedDevice.IPAddress}）。";
        DismissPortClearNotice();
        ClearPortsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void DismissPortClearNotice()
    {
        _clearedPortsSnapshot = null;
        HasPortClearNotice = false;
        PortClearNotice = string.Empty;
    }

    // ===== 主题 =====

    partial void OnSelectedThemeOptionChanged(ThemeOption? value)
    {
        if (value is null)
        {
            return;
        }

        _themeService.Apply(value.Mode);
        AppendLog(AppLogLevel.Info, $"界面主题已切换为：{value.DisplayName}");
    }

    // ===== 日志与日志目录 =====

    partial void OnIsHostScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditAdapter));
        OnPropertyChanged(nameof(HostScanButtonText));
        UpdateCommandStates();
    }

    partial void OnIsPortScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditPortSettings));
        OnPropertyChanged(nameof(CanShowOpenOrFiltered));
        OnPropertyChanged(nameof(PortScanButtonText));
        UpdateCommandStates();
    }

    partial void OnPingTimeoutTextChanged(string value) => OnPropertyChanged(nameof(HostAdvancedSummary));

    partial void OnHostConcurrencyTextChanged(string value) => OnPropertyChanged(nameof(HostAdvancedSummary));

    partial void OnUseArpFallbackChanged(bool value) => OnPropertyChanged(nameof(HostAdvancedSummary));

    partial void OnResolveHostNameChanged(bool value) => OnPropertyChanged(nameof(HostAdvancedSummary));

    partial void OnPortTimeoutTextChanged(string value) => OnPropertyChanged(nameof(PortAdvancedSummary));

    partial void OnPortConcurrencyTextChanged(string value) => OnPropertyChanged(nameof(PortAdvancedSummary));

    partial void OnShowOpenOrFilteredChanged(bool value) => OnPropertyChanged(nameof(PortAdvancedSummary));

    private void AppendLog(AppLogLevel level, string message)
    {
        _logService.Write(level, message);
        var entry = new LogEntry(DateTime.Now, level, message);

        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => AddLogEntry(entry));
        }
        else
        {
            AddLogEntry(entry);
        }
    }

    private void AddLogEntry(LogEntry entry)
    {
        Logs.Add(entry);
        while (Logs.Count > MaxLogEntries)
        {
            LogEntry oldest = Logs[0];
            Logs.RemoveAt(0);
            VisibleLogs.Remove(oldest);
        }

        if (MatchesLogFilter(entry))
        {
            VisibleLogs.Add(entry);
        }

        UpdateLogFilterSummary();
        LatestLogLevel = entry.Level;
        LatestLogText = entry.DisplayText;
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanClearLogs))]
    private void ClearLogs()
    {
        int clearedCount = Logs.Count;
        if (clearedCount == 0)
        {
            return;
        }

        _clearedLogsSnapshot = Logs.ToList();
        Logs.ReplaceAll(Array.Empty<LogEntry>());
        VisibleLogs.ReplaceAll(Array.Empty<LogEntry>());
        UpdateLogFilterSummary();
        LatestLogText = string.Empty;
        LatestLogLevel = AppLogLevel.Info;
        LogClearNotice = $"已清空当前显示的 {clearedCount:N0} 条日志（日志文件不受影响），可撤销。";
        HasLogClearNotice = true;
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    private bool CanClearLogs() => Logs.Count > 0;

    [RelayCommand]
    private void UndoClearLogs()
    {
        if (_clearedLogsSnapshot is null || _clearedLogsSnapshot.Count == 0)
        {
            DismissLogClearNotice();
            return;
        }

        List<LogEntry> merged = _clearedLogsSnapshot
            .Concat(Logs)
            .OrderBy(e => e.Timestamp)
            .ToList();
        if (merged.Count > MaxLogEntries)
        {
            merged = merged.Skip(merged.Count - MaxLogEntries).ToList();
        }

        Logs.ReplaceAll(merged);
        RefreshVisibleLogs();
        LogEntry? latest = Logs.LastOrDefault();
        LatestLogText = latest?.DisplayText ?? string.Empty;
        LatestLogLevel = latest?.Level ?? AppLogLevel.Info;
        DismissLogClearNotice();
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void DismissLogClearNotice()
    {
        _clearedLogsSnapshot = null;
        HasLogClearNotice = false;
        LogClearNotice = string.Empty;
    }

    // ===== 日志筛选（等级多选 / 快捷组合 / 关键字，持久化） =====

    partial void OnIsDebugLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsInfoLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsWarnLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsErrorLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnLogKeywordChanged(string value)
    {
        if (_suppressLogFilter)
        {
            return;
        }

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    partial void OnSelectedLogFilterPresetChanged(LogFilterPresetOption value)
    {
        if (_suppressLogFilter || value is null || value.IsCustom)
        {
            return;
        }

        _suppressLogFilter = true;
        IsDebugLogEnabled = value.Debug;
        IsInfoLogEnabled = value.Info;
        IsWarnLogEnabled = value.Warn;
        IsErrorLogEnabled = value.Error;
        _suppressLogFilter = false;

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    [RelayCommand]
    private void ResetLogFilter()
    {
        _suppressLogFilter = true;
        IsDebugLogEnabled = true;
        IsInfoLogEnabled = true;
        IsWarnLogEnabled = true;
        IsErrorLogEnabled = true;
        LogKeyword = string.Empty;
        SelectedLogFilterPreset = LogFilterPresets[0];
        _suppressLogFilter = false;

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    private void HandleLogLevelFilterChanged()
    {
        if (_suppressLogFilter)
        {
            return;
        }

        LogFilterPresetOption matched = FindMatchingLogFilterPreset() ?? LogFilterPresets[^1];
        if (!ReferenceEquals(SelectedLogFilterPreset, matched))
        {
            _suppressLogFilter = true;
            SelectedLogFilterPreset = matched;
            _suppressLogFilter = false;
        }

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    private LogFilterPresetOption? FindMatchingLogFilterPreset() =>
        LogFilterPresets.FirstOrDefault(p => p.Matches(IsDebugLogEnabled, IsInfoLogEnabled, IsWarnLogEnabled, IsErrorLogEnabled));

    private bool MatchesLogFilter(LogEntry entry)
    {
        bool levelMatched = entry.Level switch
        {
            AppLogLevel.Debug => IsDebugLogEnabled,
            AppLogLevel.Info => IsInfoLogEnabled,
            AppLogLevel.Warn => IsWarnLogEnabled,
            AppLogLevel.Error => IsErrorLogEnabled,
            _ => true
        };
        if (!levelMatched)
        {
            return false;
        }

        string keyword = (LogKeyword ?? string.Empty).Trim();
        return keyword.Length == 0 || entry.DisplayText.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshVisibleLogs()
    {
        VisibleLogs.ReplaceAll(Logs.Where(MatchesLogFilter));
        UpdateLogFilterSummary();
    }

    private void UpdateLogFilterSummary()
    {
        LogFilterSummaryText = $"显示 {VisibleLogs.Count:N0} / {Logs.Count:N0} 条";
    }

    private void SaveLogFilterSettings()
    {
        AppSettings settings = _settings.Current;
        settings.LogFilterDebug = IsDebugLogEnabled;
        settings.LogFilterInfo = IsInfoLogEnabled;
        settings.LogFilterWarn = IsWarnLogEnabled;
        settings.LogFilterError = IsErrorLogEnabled;
        settings.LogFilterKeyword = LogKeyword ?? string.Empty;
        _settings.QueueSave();
    }

    private void UpdateLogDirectoryInfo()
    {
        bool isDefault = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
        LogDirectoryModeText = isDefault ? "当前：默认（软件所在目录）" : "当前：自定义目录";
        LogFilePathText = _logService.CurrentFilePath;
    }

    [RelayCommand]
    private async Task ApplyLogDirectoryAsync()
    {
        try
        {
            string resolved = _logService.ResolveDirectory(LogDirectoryText);
            _logService.SetDirectory(resolved);

            bool isDefault = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
            _settings.Current.LogDirectory = isDefault ? string.Empty : _logService.Directory;
            await _settings.SaveAsync();
            if (!string.IsNullOrEmpty(_settings.LastError))
            {
                AppendLog(AppLogLevel.Warn, "保存日志目录设置失败：" + _settings.LastError);
            }

            LogDirectoryText = _logService.Directory;
            UpdateLogDirectoryInfo();
            AppendLog(AppLogLevel.Info, $"日志存储目录已切换为：{_logService.Directory}");
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "设置日志目录失败：" + ex.Message);
        }
    }

    [RelayCommand]
    private async Task SelectLogDirectoryAsync()
    {
        string? directory = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (directory is not null)
        {
            LogDirectoryText = directory;
            await ApplyLogDirectoryAsync();
        }
    }

    [RelayCommand]
    private async Task ResetLogDirectoryAsync()
    {
        LogDirectoryText = _logService.DefaultDirectory;
        await ApplyLogDirectoryAsync();
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        try
        {
            Directory.CreateDirectory(_logService.Directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_logService.Directory}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "打开日志目录失败：" + ex.Message);
        }
    }

    private static string ReadAppVersion()
    {
        Assembly assembly = typeof(MainViewModel).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            int plusIndex = informational.IndexOf('+');
            return plusIndex > 0 ? informational[..plusIndex] : informational;
        }

        Version? version = assembly.GetName().Version;
        return version is null ? "0.0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }

    // ===== 状态与辅助 =====

    public void Shutdown()
    {
        _hostScanGeneration++;
        _portScanGeneration++;
        _hostScanCts?.Cancel();
        _portScanCts?.Cancel();
        _hostScanCts?.Dispose();
        _portScanCts?.Dispose();
        _hostScanCts = null;
        _portScanCts = null;
    }

    private void UpdateCommandStates()
    {
        RefreshAdaptersCommand.NotifyCanExecuteChanged();
        StartHostScanCommand.NotifyCanExecuteChanged();
        CancelHostScanCommand.NotifyCanExecuteChanged();
        StartPortScanCommand.NotifyCanExecuteChanged();
        CancelPortScanCommand.NotifyCanExecuteChanged();
        GoPortScanCommand.NotifyCanExecuteChanged();
        ClearPortsCommand.NotifyCanExecuteChanged();
    }

    private void UpdateStatusSummary()
    {
        string deviceText = SelectedDevice is null ? "未选择设备" : $"已选 {SelectedDevice.IPAddress}";
        StatusSummaryText = $"网卡 {Adapters.Count} 个 · 活跃设备 {ActiveDevices.Count} 台（{deviceText}） · 扫描结果 {OpenPorts.Count} 个";
    }

    private static bool TryReadInt(string? text, int min, int max, string label, out int value, out string? error)
    {
        if (!int.TryParse((text ?? string.Empty).Trim(), out value) || value < min || value > max)
        {
            error = $"{label}需为 {min}~{max} 的整数";
            return false;
        }

        error = null;
        return true;
    }
}