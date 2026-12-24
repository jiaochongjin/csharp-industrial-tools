using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Infrastructure.Logging;
using NetScan.Infrastructure.Settings;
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

        _selectedPortPreset = PortCatalog.Presets[0];
        _portRangeText = _selectedPortPreset.DisplayText;
        _isCustomPorts = false;

        Logs.CollectionChanged += (_, _) => UpdateStatusSummary();
        ActiveDevices.CollectionChanged += (_, _) => UpdateStatusSummary();
        OpenPorts.CollectionChanged += (_, _) =>
        {
            UpdateStatusSummary();
            ClearPortsCommand.NotifyCanExecuteChanged();
        };

        LogDirectoryText = _settings.Current.LogDirectory;
        UpdateLogDirectoryInfo();
        UpdatePortCountPreview();

        if (!string.IsNullOrEmpty(_settings.LastError))
        {
            AppendLog(AppLogLevel.Warn, _settings.LastError);
        }

        AppendLog(AppLogLevel.Info, $"局域网扫描工具 v{VersionText} 启动，日志目录：{_logService.Directory}");
        AppendLog(AppLogLevel.Debug, "网络探测使用 .NET 内置 Ping / TcpClient；ARP 补充探测使用 Windows iphlpapi!SendARP，不发送任何应用层数据。");
        RefreshAdaptersCore();
    }

    public event Action<AppPage>? NavigationRequested;

    public string VersionText { get; } = "1.1.0.3";

    public IReadOnlyList<PortScanPreset> PortPresets { get; } = PortCatalog.Presets;

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public ObservableCollection<NetworkAdapterInfo> Adapters { get; } = new();

    public ObservableCollection<ActiveDevice> ActiveDevices { get; } = new();

    public ObservableCollection<PortScanResult> OpenPorts { get; } = new();

    public ObservableCollection<LogEntry> Logs { get; } = new();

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

    public bool CanEditAdapter => !IsHostScanning;

    public bool CanEditPortSettings => !IsPortScanning;

    public bool HasSelectedDevice => SelectedDevice is not null;

    public string TargetIpText => SelectedDevice?.IPAddress ?? "—";

    public string TargetSummaryText => SelectedDevice is null
        ? "尚未选择活跃设备。请先到“设备发现”页扫描并选择一台设备。"
        : $"IP {SelectedDevice.IPAddress} · MAC {SelectedDevice.MacText} · 主机名 {SelectedDevice.HostNameText} · 探测方式 {SelectedDevice.DetectionMethod}"
          + (SelectedDevice.IsLocal ? " · 本机" : string.Empty);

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
            ? $"将扫描 {ports.Count:N0} 个 TCP 端口"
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

        if (!TryGetPorts(out List<int> ports, out string? portError))
        {
            PortScanStatusText = "端口设置错误：" + portError;
            AppendLog(AppLogLevel.Error, "端口设置错误：" + portError);
            return;
        }

        if (!TryReadInt(PortTimeoutText, 50, 5000, "连接超时", out int timeoutMs, out string? timeoutError))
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
        PortScanProgress = 0;
        PortScanProgressText = $"0 / {ports.Count:N0}";
        PortScanStatusText = $"正在扫描 {device.IPAddress} 的 {ports.Count:N0} 个 TCP 端口...";

        AppendLog(AppLogLevel.Info,
            $"开始扫描 TCP 端口：目标 {device.IPAddress}（{device.HostNameText}），预设“{SelectedPortPreset?.Name}”，共 {ports.Count:N0} 个端口，超时 {timeoutMs} ms，并发 {concurrency}");

        var progress = new Progress<PortScanProgress>(p =>
        {
            if (generation != _portScanGeneration)
            {
                return;
            }

            PortScanProgress = p.Total > 0 ? p.Scanned * 100.0 / p.Total : 0;
            PortScanProgressText = $"{p.Scanned:N0} / {p.Total:N0}";
            PortScanStatusText = $"正在扫描：已探测 {p.Scanned:N0} / {p.Total:N0} 个端口，发现 {p.OpenCount} 个开放端口";

            if (p.NewOpenPort is not null && IsPortScanning
                && !OpenPorts.Any(r => r.Port == p.NewOpenPort.Port))
            {
                OpenPorts.Add(p.NewOpenPort);
            }
        });

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var options = new PortScanOptions { TimeoutMs = timeoutMs, Concurrency = concurrency };
            IReadOnlyList<PortScanResult> results = await _portScanService.ScanAsync(device.IPAddress, ports, options, progress, cts.Token);
            if (generation != _portScanGeneration)
            {
                return;
            }

            stopwatch.Stop();
            OpenPorts.Clear();
            foreach (PortScanResult openPort in results)
            {
                OpenPorts.Add(openPort);
            }

            PortScanProgress = 100;
            PortScanProgressText = $"{ports.Count:N0} / {ports.Count:N0}";

            if (results.Count == 0)
            {
                PortScanStatusText = $"扫描完成：未发现开放端口（共探测 {ports.Count:N0} 个 TCP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Warn, $"端口扫描完成：目标 {device.IPAddress} 未发现开放端口，共探测 {ports.Count:N0} 个端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
            }
            else
            {
                PortScanStatusText = $"扫描完成：发现 {results.Count} 个开放端口（共探测 {ports.Count:N0} 个 TCP 端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒）";
                AppendLog(AppLogLevel.Info, $"端口扫描完成：目标 {device.IPAddress} 发现 {results.Count} 个开放端口，共探测 {ports.Count:N0} 个端口，用时 {stopwatch.Elapsed.TotalSeconds:F1} 秒");
                foreach (PortScanResult result in results)
                {
                    AppendLog(AppLogLevel.Info, $"  开放端口 {result.Port} · {result.Service} · {result.Protocol} · 连接耗时 {result.ConnectTimeText}");
                }
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            if (generation == _portScanGeneration)
            {
                PortScanStatusText = $"已停止扫描：已发现 {OpenPorts.Count} 个开放端口";
                AppendLog(AppLogLevel.Warn, $"端口扫描已取消，已发现 {OpenPorts.Count} 个开放端口");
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
            Logs.RemoveAt(0);
        }

        LatestLogLevel = entry.Level;
        LatestLogText = entry.DisplayText;
    }

    [RelayCommand]
    private void ClearLogs()
    {
        Logs.Clear();
        LatestLogText = string.Empty;
        LatestLogLevel = AppLogLevel.Info;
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

            LogDirectoryText = _settings.Current.LogDirectory;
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
        LogDirectoryText = string.Empty;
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
        StatusSummaryText = $"网卡 {Adapters.Count} 个 · 活跃设备 {ActiveDevices.Count} 台（{deviceText}） · 开放端口 {OpenPorts.Count} 个";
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