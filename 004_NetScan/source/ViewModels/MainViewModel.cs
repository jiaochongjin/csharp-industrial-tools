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
using NetScan.Infrastructure.Update;
using NetScan.Services;

namespace NetScan.ViewModels;

public enum AppPage
{
    Discovery,
    PortScan,
    Logs,
    About
}

public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxLogEntries = 2000;
    private const string DefaultPortEmptyHint = "暂无扫描结果。请选择目标设备、扫描协议与端口预设后点击“开始扫描端口”。";

    private readonly INetworkAdapterService _adapterService;
    private readonly IHostScanService _hostScanService;
    private readonly IPortScanService _portScanService;
    private readonly IFileLogService _logService;
    private readonly IAppSettingsService _settings;
    private readonly IThemeService _themeService;
    private readonly IFolderPickerService _folderPicker;
    private readonly IUpdateChecker _updateChecker;
    private readonly IUpdateDownloader _updateDownloader;
    private readonly INotificationService _notification;

    private CancellationTokenSource? _hostScanCts;
    private CancellationTokenSource? _portScanCts;
    private CancellationTokenSource? _updateCts;
    private CancellationTokenSource? _downloadCts;
    private int _hostScanGeneration;
    private int _portScanGeneration;
    private string _customPortText = "80,443,8000-8100";
    private bool _suppressLogFilter;
    private string? _updateReleaseUrl;
    private string? _updateAssetUrl;
    private string? _updateAssetName;
    private string _latestVersion = string.Empty;
    private string? _downloadedUpdatePath;
    private bool _startupAutoCheckStarted;

    public MainViewModel(
        INetworkAdapterService adapterService,
        IHostScanService hostScanService,
        IPortScanService portScanService,
        IFileLogService logService,
        IAppSettingsService settings,
        IThemeService themeService,
        IFolderPickerService folderPicker,
        IUpdateChecker updateChecker,
        IUpdateDownloader updateDownloader,
        INotificationService notification)
    {
        _adapterService = adapterService;
        _hostScanService = hostScanService;
        _portScanService = portScanService;
        _logService = logService;
        _settings = settings;
        _themeService = themeService;
        _folderPicker = folderPicker;
        _updateChecker = updateChecker;
        _updateDownloader = updateDownloader;
        _notification = notification;

        // 更新相关开关（持久化在 config\settings.json）
        _autoCheckOnStartup = _settings.Current.AutoCheckOnStartup;
        _autoDownloadUpdate = _settings.Current.AutoDownloadUpdate;
        _showUpdateNotification = _settings.Current.ShowUpdateNotification;

        ThemeOptions = new[] { new ThemeOption("深色", AppThemeMode.Dark), new ThemeOption("浅色", AppThemeMode.Light), new ThemeOption("跟随系统", AppThemeMode.System) };
        _selectedThemeOption = ThemeOptions.FirstOrDefault(t => t.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];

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
            new LogFilterPresetOption("全部等级", true, true, true, true),
            new LogFilterPresetOption("INFO 及以上（隐藏 DEBUG）", false, true, true, true),
            new LogFilterPresetOption("警告与错误（WARN+ERROR）", false, false, true, true),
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

    /// <summary>侧边栏搜索关键字：匹配页面名称与关键词，命中项保留并高亮，未命中项隐藏。</summary>
    [ObservableProperty]
    private string _navSearchText = string.Empty;

    /// <summary>当前版本号：读程序集元数据，改 csproj 的 Version 即自动生效，界面不写死。</summary>
    public string VersionText { get; } = ReadAppVersion();

    /// <summary>当前版本的发布日期（版本升级时同步修改）。</summary>
    public string VersionDateText { get; } = "2026-12-28";

    /// <summary>带前缀的版本号，如 v1.1.4.0。</summary>
    public string VersionDisplayText => $"v{VersionText}";

    /// <summary>标题栏文本：软件名 · 英文名 · 版本号。</summary>
    public string WindowTitle => $"局域网扫描工具 · NetScan · v{VersionText}";

    /// <summary>更新源说明。</summary>
    public string UpdateSourceText =>
        $"更新源：GitHub Releases（{_updateChecker.RepositoryText}）· 公开仓库匿名检查，无需令牌";

    public IReadOnlyList<PortProtocolOption> PortProtocols { get; }

    public IReadOnlyList<LogFilterPresetOption> LogFilterPresets { get; }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public ObservableCollection<NetworkAdapterInfo> Adapters { get; } = new();

    public ObservableCollection<ActiveDevice> ActiveDevices { get; } = new();

    public RangeObservableCollection<PortScanResult> OpenPorts { get; } = new();

    public ObservableCollection<LogEntry> Logs { get; } = new();

    /// <summary>按当前日志筛选条件过滤后的日志列表（绑定到运行日志页）。</summary>
    public RangeObservableCollection<LogEntry> VisibleLogs { get; } = new();

    // ===== 网卡与活跃 IP 扫描 =====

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

    public bool CanEditAdapter => !IsHostScanning;

    public bool CanEditPortSettings => !IsPortScanning;

    public bool IsUdpProtocol => SelectedPortProtocol?.Protocol == PortScanProtocol.Udp;

    public bool CanShowOpenOrFiltered => !IsPortScanning && IsUdpProtocol;

    public bool HasSelectedDevice => SelectedDevice is not null;

    public string TargetIpText => SelectedDevice?.IPAddress ?? "—";

    public string TargetSummaryText => SelectedDevice is null
        ? "尚未选择活跃设备。请先到“设备发现”页扫描并选择一台设备。"
        : $"IP {SelectedDevice.IPAddress} · MAC {SelectedDevice.MacText} · 主机名 {SelectedDevice.HostNameText} · 探测方式 {SelectedDevice.DetectionMethod}"
          + (SelectedDevice.IsLocal ? " · 本机" : string.Empty);

    public string PortResultHint => SelectedPortProtocol?.Protocol == PortScanProtocol.Udp
        ? "UDP 无连接：收到应答 = 开放；ICMP 端口不可达 = 关闭（不列出）；超时无应答 = 开放或过滤"
        : "仅列出可建立 TCP 连接的端口，不发送任何应用层数据";

    // ===== 网卡刷新 =====

    [RelayCommand(CanExecute = nameof(CanRefreshAdapters))]
    private void RefreshAdapters()
    {
        RefreshAdaptersCore();
    }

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
                AppendLog(AppLogLevel.Info, $"已加载 {Adapters.Count} 个网络适配器，当前选择：{selected.DisplayText}（可用主机 {selected.UsableHostCount:N0} 个）");
                if (selected.UsableHostCount > 65534)
                {
                    AppendLog(AppLogLevel.Warn, $"所选网段可用主机数为 {selected.UsableHostCount:N0}，超过 65534 上限，请选择掩码更大的网卡");
                }
            }
        }
        catch (Exception ex)
        {
            HostScanStatusText = "枚举网络适配器失败：" + ex.Message;
            AppendLog(AppLogLevel.Error, "枚举网络适配器失败：" + ex.Message);
        }

        UpdateCommandStates();
        UpdateStatusSummary();
    }

    partial void OnSelectedAdapterChanged(NetworkAdapterInfo? value)
    {
        if (IsHostScanning)
        {
            return;
        }

        ActiveDevices.Clear();
        SelectedDevice = null;
        OpenPorts.Clear();
        PortEmptyHint = DefaultPortEmptyHint;
        HostScanProgress = 0;
        HostScanProgressText = string.Empty;
        HostScanStatusText = value is null
            ? "就绪：未选择网卡"
            : $"就绪：{value.RangeText}（可用主机 {value.UsableHostCount:N0} 个），点击“开始扫描活跃 IP”";

        if (value is not null)
        {
            AppendLog(AppLogLevel.Debug, $"网卡切换为：{value.DisplayText}，可用范围 {value.RangeText}，共 {value.UsableHostCount:N0} 个地址");
        }

        UpdateCommandStates();
        UpdateStatusSummary();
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
        PortEmptyHint = DefaultPortEmptyHint;
        HostScanProgress = 0;
        HostScanProgressText = $"0 / {adapter.UsableHostCount:N0}";
        HostScanStatusText = $"正在扫描 {adapter.RangeText}（共 {adapter.UsableHostCount:N0} 个地址）...";

        AppendLog(AppLogLevel.Info,
            $"开始扫描活跃 IP：{adapter.DisplayText}，范围 {adapter.RangeText}，共 {adapter.UsableHostCount:N0} 个地址，Ping 超时 {timeoutMs} ms，并发 {concurrency}，ARP 补充探测={(UseArpFallback ? "开" : "关")}，解析主机名={(ResolveHostName ? "开" : "关")}");
        if (UseArpFallback && adapter.UsableHostCount > 1024)
        {
            AppendLog(AppLogLevel.Warn,
                $"当前网段共 {adapter.UsableHostCount:N0} 个地址，ARP 补充探测对每个 Ping 无响应地址约需 3~4 秒（已并发处理），耗时较长；如只需快速发现常规在线设备，可关闭“ARP 补充探测”");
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
                "RESOLVE" => $"正在解析主机名与 MAC：已发现 {p.ActiveCount} 台活跃设备，请稍候...",
                "DONE" => $"扫描完成：发现 {p.ActiveCount} 台活跃设备",
                _ => $"正在 Ping 探测：已处理 {p.PhaseScanned:N0} / {p.PhaseTotal:N0} 个地址，发现 {p.ActiveCount} 台活跃设备"
            };

            if (p.NewDevice is not null && IsHostScanning
                && !ActiveDevices.Any(d => d.IPAddress == p.NewDevice.IPAddress))
            {
                ActiveDevices.Add(p.NewDevice);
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

            IReadOnlyList<ActiveDevice> results = await _hostScanService.ScanAsync(adapter, options, progress, cts.Token);
            if (generation != _hostScanGeneration)
            {
                return;
            }

            stopwatch.Stop();
            ActiveDevices.Clear();
            foreach (ActiveDevice device in results)
            {
                ActiveDevices.Add(device);
            }

            HostScanProgress = 100;
            HostScanProgressText = $"{adapter.UsableHostCount:N0} / {adapter.UsableHostCount:N0}";

            if (results.Count == 0)
            {
                HostScanStatusText = $"扫描完成：未发现活跃设备（用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Warn, $"活跃 IP 扫描完成：未发现活跃设备，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
            }
            else
            {
                HostScanStatusText = $"扫描完成：发现 {results.Count} 台活跃设备（用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒），请选择设备后扫描端口";
                AppendLog(AppLogLevel.Info, $"活跃 IP 扫描完成：发现 {results.Count} 台活跃设备，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
                foreach (ActiveDevice device in results)
                {
                    AppendLog(AppLogLevel.Info,
                        $"  发现设备 {device.IPAddress} · MAC {device.MacText} · 主机名 {device.HostNameText} · {device.LatencyText} · {device.DetectionMethod}{(device.IsLocal ? " · 本机" : string.Empty)}");
                }

                SelectedDevice = ActiveDevices.FirstOrDefault(d => !d.IsLocal) ?? ActiveDevices[0];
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
        PortEmptyHint = DefaultPortEmptyHint;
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
        PortEmptyHint = DefaultPortEmptyHint;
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
            PortEmptyHint = DefaultPortEmptyHint;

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
        if (IsPortScanning)
        {
            return;
        }

        OpenPorts.Clear();
        PortEmptyHint = DefaultPortEmptyHint;
        PortScanProgress = 0;
        PortScanProgressText = string.Empty;
        PortScanStatusText = SelectedDevice is null
            ? "就绪：请先选择活跃设备"
            : $"就绪：目标 {SelectedDevice.IPAddress}（{SelectedDevice.HostNameText}），点击“开始扫描端口”";
    }

    private bool CanClearPorts() => !IsPortScanning && OpenPorts.Count > 0;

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
        UpdateCommandStates();
    }

    partial void OnIsPortScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditPortSettings));
        OnPropertyChanged(nameof(CanShowOpenOrFiltered));
        UpdateCommandStates();
    }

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
    }

    [RelayCommand]
    private void ClearLogs()
    {
        Logs.Clear();
        VisibleLogs.Clear();
        UpdateLogFilterSummary();
        LatestLogText = string.Empty;
        LatestLogLevel = AppLogLevel.Info;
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
        _settings.Save();
    }

    private void UpdateLogDirectoryInfo()
    {
        bool isDefault = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
        LogDirectoryModeText = isDefault ? "当前：默认（软件所在目录）" : "当前：自定义目录";
        LogFilePathText = _logService.CurrentFilePath;
    }

    [RelayCommand]
    private void ApplyLogDirectory()
    {
        try
        {
            string resolved = _logService.ResolveDirectory(LogDirectoryText);
            _logService.SetDirectory(resolved);

            bool isDefault = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
            _settings.Current.LogDirectory = isDefault ? string.Empty : _logService.Directory;
            _settings.Save();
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
    private void SelectLogDirectory()
    {
        string? directory = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (directory is not null)
        {
            LogDirectoryText = directory;
            ApplyLogDirectory();
        }
    }

    [RelayCommand]
    private void ResetLogDirectory()
    {
        LogDirectoryText = _logService.DefaultDirectory;
        ApplyLogDirectory();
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

// ===== 关于页：联网检查更新 =====

    [ObservableProperty]
    private string _updateStatusText = "尚未检查更新，点击“检查更新”获取最新发布版本。";

    [ObservableProperty]
    private string _updateDetailText = string.Empty;

    [ObservableProperty]
    private bool _hasUpdateDetail;

    [ObservableProperty]
    private bool _isCheckingUpdate;

    [ObservableProperty]
    private bool _hasNewVersion;

    [ObservableProperty]
    private bool _isUpdateNotesExpanded = true;

    [ObservableProperty]
    private string _updateNotesToggleText = "更新内容 ▴";

    [ObservableProperty]
    private string _downloadStatusText = string.Empty;

    [ObservableProperty]
    private bool _hasDownloadStatus;

    [ObservableProperty]
    private string _updateActionText = "下载新版本";

    [ObservableProperty]
    private bool _isDownloadingUpdate;

    // ===== 更新开关（持久化到 config\settings.json） =====

    /// <summary>自动检查：启动后自动检查一次更新。</summary>
    [ObservableProperty]
    private bool _autoCheckOnStartup;

    /// <summary>自动下载更新：发现新版本后在后台自动下载（按流量计费的网络不自动下载）。</summary>
    [ObservableProperty]
    private bool _autoDownloadUpdate;

    /// <summary>显示更新通知：发现新版本或下载完成时通过系统通知提醒。</summary>
    [ObservableProperty]
    private bool _showUpdateNotification;

    partial void OnAutoCheckOnStartupChanged(bool value) => SaveUpdateSettings();

    partial void OnAutoDownloadUpdateChanged(bool value) => SaveUpdateSettings();

    partial void OnShowUpdateNotificationChanged(bool value) => SaveUpdateSettings();

    private void SaveUpdateSettings()
    {
        AppSettings settings = _settings.Current;
        settings.AutoCheckOnStartup = AutoCheckOnStartup;
        settings.AutoDownloadUpdate = AutoDownloadUpdate;
        settings.ShowUpdateNotification = ShowUpdateNotification;
        _settings.Save();
        if (!string.IsNullOrEmpty(_settings.LastError))
        {
            AppendLog(AppLogLevel.Warn, "保存更新设置失败：" + _settings.LastError);
        }
    }

    partial void OnIsCheckingUpdateChanged(bool value) => CheckUpdateCommand.NotifyCanExecuteChanged();

    partial void OnHasNewVersionChanged(bool value)
    {
        OpenReleasePageCommand.NotifyCanExecuteChanged();
        DownloadOrInstallCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsDownloadingUpdateChanged(bool value) => DownloadOrInstallCommand.NotifyCanExecuteChanged();

    /// <summary>展开 / 收起“更新内容”（各版本改动列表）。</summary>
    partial void OnIsUpdateNotesExpandedChanged(bool value) =>
        UpdateNotesToggleText = value ? "更新内容 ▴" : "更新内容 ▾";

    [RelayCommand]
    private void ToggleUpdateNotes() => IsUpdateNotesExpanded = !IsUpdateNotesExpanded;

    /// <summary>窗口加载后调用：勾选了“自动检查”时在后台检查一次更新。</summary>
    public async Task RunStartupAutoCheckAsync()
    {
        if (_startupAutoCheckStarted || !AutoCheckOnStartup)
        {
            return;
        }

        _startupAutoCheckStarted = true;
        AppendLog(AppLogLevel.Info, "已开启“自动检查”，启动后在后台自动检查一次更新");
        await CheckUpdateAsync();
    }

    [RelayCommand(CanExecute = nameof(CanCheckUpdate))]
    private async Task CheckUpdateAsync()
    {
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        CancellationToken token = _updateCts.Token;

        // 新一轮检查：取消上一轮未完成的下载，重置下载状态
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        _downloadedUpdatePath = null;
        IsDownloadingUpdate = false;
        SetDownloadStatus(string.Empty, "下载新版本");

        IsCheckingUpdate = true;
        UpdateStatusText = "正在检查最新版本…";
        SetUpdateDetail(string.Empty);
        AppendLog(AppLogLevel.Info, $"开始检查更新（当前版本 v{VersionText}），{UpdateSourceText}");

        UpdateCheckResult result;
        try
        {
            result = await _updateChecker.CheckAsync(VersionText, token);
        }
        catch (Exception ex)
        {
            result = UpdateCheckResult.Fail("检查更新异常：" + ex.Message);
        }
        finally
        {
            IsCheckingUpdate = false;
        }

        if (!result.Succeeded)
        {
            HasNewVersion = false;
            _updateReleaseUrl = null;
            _updateAssetUrl = null;
            _updateAssetName = null;
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
            UpdateStatusText = "检查更新失败";
            SetUpdateDetail(result.ErrorMessage ?? "未知原因");
            AppendLog(AppLogLevel.Warn, "检查更新失败：" + (result.ErrorMessage ?? "未知原因"));
            return;
        }

        _updateReleaseUrl = result.ReleaseUrl;
        _updateAssetUrl = result.AssetDownloadUrl;
        _updateAssetName = result.AssetName;
        string published = result.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "未知";

        if (result.HasUpdate)
        {
            _latestVersion = result.LatestVersion ?? string.Empty;
            HasNewVersion = true;
            UpdateStatusText = $"发现新版本 v{_latestVersion}（发布日期：{published}）· 当前版本 v{VersionText}";
            SetUpdateDetail(string.IsNullOrWhiteSpace(result.Notes)
                ? "点击“下载新版本”打开 GitHub 发布页面；各版本改动见下方“更新内容”。"
                : TrimReleaseNotes(result.Notes));
            AppendLog(AppLogLevel.Info, $"检查到新版本 v{_latestVersion}（发布日期：{published}），当前版本 v{VersionText}");
            IsUpdateNotesExpanded = true;
            DownloadOrInstallCommand.NotifyCanExecuteChanged();

            NotifyNewVersionOnce(_latestVersion, published);

            if (AutoDownloadUpdate)
            {
                if (!string.IsNullOrWhiteSpace(_updateAssetUrl) && !string.IsNullOrWhiteSpace(_updateAssetName))
                {
                    if (MeteredNetworkHelper.IsMeteredConnection())
                    {
                        SetDownloadStatus("当前网络按流量计费，已跳过自动下载；需要时请点击“下载新版本”手动下载。", "下载新版本");
                        AppendLog(AppLogLevel.Info, "当前网络按流量计费，已跳过自动下载更新");
                    }
                    else
                    {
                        // 后台下载，不阻塞界面；按钮状态与进度同步刷新
                        await StartUpdateDownloadAsync();
                    }
                }
                else
                {
                    SetDownloadStatus("该版本发布未附带可下载的安装包，请点击“下载新版本”打开发布页面手动下载。", "下载新版本");
                }
            }
        }
        else
        {
            HasNewVersion = false;
            _latestVersion = result.LatestVersion ?? string.Empty;
            UpdateStatusText = $"已是最新版本 v{VersionText}（检查于 {DateTime.Now:HH:mm:ss}）";
            SetUpdateDetail($"GitHub 上最新的 NetScan 发布为 v{result.LatestVersion}（发布日期：{published}）。");
            AppendLog(AppLogLevel.Info, $"已是最新版本 v{VersionText}，GitHub 最新发布 v{result.LatestVersion}");
        }
    }

    private bool CanCheckUpdate() => !IsCheckingUpdate;

    /// <summary>发现新版本时弹一次系统通知（同一版本只通知一次，避免每次启动重复打扰）。</summary>
    private void NotifyNewVersionOnce(string version, string published)
    {
        if (!ShowUpdateNotification)
        {
            return;
        }

        if (string.Equals(_settings.Current.LastNotifiedUpdateVersion, version, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _settings.Current.LastNotifiedUpdateVersion = version;
        _settings.Save();
        _notification.Notify(
            "发现新版本",
            $"NetScan v{version} 已发布（{published}），当前版本 v{VersionText}。点击查看更新。",
            OpenReleasePage);
    }

    /// <summary>“下载新版本 / 安装新版本”按钮：已下载则启动安装包，否则有安装资产就直接下载，没有就打开浏览器发布页。</summary>
    [RelayCommand(CanExecute = nameof(CanDownloadOrInstall))]
    private async Task DownloadOrInstallAsync()
    {
        if (!string.IsNullOrEmpty(_downloadedUpdatePath))
        {
            InstallDownloadedUpdate();
            return;
        }

        if (IsDownloadingUpdate)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_updateAssetUrl) && !string.IsNullOrWhiteSpace(_updateAssetName))
        {
            await StartUpdateDownloadAsync();
        }
        else
        {
            OpenReleasePage();
        }
    }

    private bool CanDownloadOrInstall() =>
        !IsDownloadingUpdate && (HasNewVersion || !string.IsNullOrEmpty(_downloadedUpdatePath));

    private async Task StartUpdateDownloadAsync()
    {
        if (string.IsNullOrWhiteSpace(_updateAssetUrl) || string.IsNullOrWhiteSpace(_updateAssetName))
        {
            return;
        }

        string version = _latestVersion;
        string assetName = _updateAssetName;
        string assetUrl = _updateAssetUrl;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        CancellationToken cancellationToken = _downloadCts.Token;

        IsDownloadingUpdate = true;
        SetDownloadStatus($"正在后台下载 v{version}（{assetName}）… 0%", "正在下载 0%");
        AppendLog(AppLogLevel.Info, $"开始在后台下载新版本 v{version}：{assetName}");

        var progress = new Progress<double>(percent =>
        {
            string percentText = percent >= 0 ? $" {percent:0}%" : string.Empty;
            SetDownloadStatus($"正在后台下载 v{version}（{assetName}）…{percentText}", $"正在下载{percentText}");
        });

        UpdateDownloadResult result;
        try
        {
            result = await _updateDownloader.DownloadAsync(version, assetName, assetUrl, progress, cancellationToken);
        }
        catch (Exception ex)
        {
            result = UpdateDownloadResult.Fail("下载异常：" + ex.Message);
        }
        finally
        {
            IsDownloadingUpdate = false;
        }

        if (result.Succeeded && !string.IsNullOrEmpty(result.FilePath))
        {
            _downloadedUpdatePath = result.FilePath;
            SetDownloadStatus($"新版本 v{version} 已下载完成：{result.FilePath}", "安装新版本");
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
            AppendLog(AppLogLevel.Info, $"新版本 v{version} 下载完成：{result.FilePath}");

            if (ShowUpdateNotification)
            {
                _notification.Notify("更新下载完成", $"NetScan v{version} 已下载完成，点击安装。", InstallDownloadedUpdate);
            }
        }
        else
        {
            SetDownloadStatus("后台下载失败：" + (result.ErrorMessage ?? "未知原因") + "；可点击“下载新版本”到发布页面手动下载。", "下载新版本");
            AppendLog(AppLogLevel.Warn, "后台下载失败：" + (result.ErrorMessage ?? "未知原因"));
        }
    }

    private void InstallDownloadedUpdate()
    {
        if (string.IsNullOrEmpty(_downloadedUpdatePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_downloadedUpdatePath) { UseShellExecute = true });
            AppendLog(AppLogLevel.Info, "已启动新版本安装包：" + _downloadedUpdatePath);
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "启动新版本安装包失败：" + ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenReleasePage))]
    private void OpenReleasePage()
    {
        if (string.IsNullOrWhiteSpace(_updateReleaseUrl))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_updateReleaseUrl) { UseShellExecute = true });
            AppendLog(AppLogLevel.Info, "已在浏览器打开新版本发布页面：" + _updateReleaseUrl);
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "打开发布页面失败：" + ex.Message);
        }
    }

    private bool CanOpenReleasePage() => HasNewVersion && !string.IsNullOrWhiteSpace(_updateReleaseUrl);

    private void SetUpdateDetail(string text)
    {
        UpdateDetailText = text;
        HasUpdateDetail = !string.IsNullOrWhiteSpace(text);
    }

    private void SetDownloadStatus(string text, string actionText)
    {
        DownloadStatusText = text ?? string.Empty;
        HasDownloadStatus = !string.IsNullOrWhiteSpace(text);
        UpdateActionText = actionText;
    }

    /// <summary>发布说明过长时截断，避免卡片撑爆；完整说明在浏览器发布页里看。</summary>
    private static string TrimReleaseNotes(string notes)
    {
        string text = notes.Trim();
        const int maxLength = 400;
        return text.Length <= maxLength
            ? "发布说明：" + text
            : "发布说明：" + text[..maxLength] + "…（完整说明请点击“下载新版本”在浏览器查看）";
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
        _updateCts?.Cancel();
        _downloadCts?.Cancel();
        _hostScanCts?.Dispose();
        _portScanCts?.Dispose();
        _updateCts?.Dispose();
        _downloadCts?.Dispose();
        _hostScanCts = null;
        _portScanCts = null;
        _updateCts = null;
        _downloadCts = null;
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