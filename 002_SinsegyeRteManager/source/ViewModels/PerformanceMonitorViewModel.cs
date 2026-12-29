using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SinsegyeRteManager.Infrastructure.Settings;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.Services;
using Tools.Wpf.Common.Logging;

namespace SinsegyeRteManager.ViewModels;

/// <summary>
/// 性能监控页 ViewModel：先通过 SSH 读取 CPU 核心数量，再按核心数量动态创建各核心曲线数据；
/// 使用 PeriodicTimer 周期采样：CPU 总占用与内存来自 /proc/stat、/proc/meminfo，
/// 各核心实时占用率来自 Xenomai 实时域 /proc/xenomai/sched/stat（不可用时回退 /proc/stat）。
/// </summary>
public partial class PerformanceMonitorViewModel : ObservableObject, IDisposable
{
    public const int MinIntervalMs = 200;
    public const int MaxIntervalMs = 60000;
    public const int DefaultIntervalMs = 1000;
    public const double ChartWindowSeconds = 60;

    private const double KeepHistorySeconds = 600;
    private const int MaxHistoryPoints = 10000;

    private readonly MainViewModel _main;
    private readonly ISshService _sshService;
    private readonly ICpuMonitorService _cpuMonitor;
    private readonly IAppSettingsService _appSettings;
    private readonly IHardwareInfoService _hardwareInfoService;

    private readonly List<TimeValuePoint> _cpuPoints = new();
    private readonly List<TimeValuePoint> _memoryPoints = new();
    private readonly Stopwatch _clock = new();

    private CancellationTokenSource? _cts;
    private PeriodicTimer? _timer;
    private bool _isLoopActive;
    private bool _shutdown;
    private int _activeIntervalMs = DefaultIntervalMs;
    private int _sampleCount;
    private int _consecutiveErrors;
    private double _latestTime;
    private int _attachedPages;
    private CoreUsageSource _loggedCoreSource = CoreUsageSource.None;
    private bool _hardwareInfoLoaded;

    public PerformanceMonitorViewModel(
        MainViewModel main,
        ISshService sshService,
        ICpuMonitorService cpuMonitor,
        IAppSettingsService appSettings,
        IHardwareInfoService hardwareInfoService)
    {
        _main = main;
        _sshService = sshService;
        _cpuMonitor = cpuMonitor;
        _appSettings = appSettings;
        _hardwareInfoService = hardwareInfoService;

        int savedInterval = appSettings.Current.MonitorRefreshIntervalMs;
        if (savedInterval < MinIntervalMs || savedInterval > MaxIntervalMs)
        {
            savedInterval = DefaultIntervalMs;
        }

        _activeIntervalMs = savedInterval;
        _refreshIntervalMsText = savedInterval.ToString(CultureInfo.InvariantCulture);
        _intervalHintText = FormatIntervalHint(savedInterval);
        _monitorStatusText = main.IsConnected ? "已连接：正在准备性能监控…" : "未连接：请先连接控制器";
        _coreCountText = "尚未读取";
        _lastSampleInfoText = "尚未采样";
        _hardwareInfoStatusText = main.IsConnected ? "等待读取" : "未连接";
        _hardwareModelText = main.IsConnected ? "尚未读取" : "未连接";

        main.PropertyChanged += OnMainPropertyChanged;
    }

    /// <summary>各核心占用率曲线数据：读取核心数量后按数量动态创建。</summary>
    public ObservableCollection<CoreUsageChartViewModel> CoreCharts { get; } = new();

    /// <summary>总体 CPU / 内存曲线数据变化通知，供 PerformanceOverviewChart 标记重绘。</summary>
    public event Action? Updated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoreSectionTitle))]
    private int _coreCount;

    public string CoreSectionTitle => CoreCount > 0
        ? $"各核心占用率（Xenomai 实时域，共 {CoreCount} 个核心）"
        : "各核心占用率（Xenomai 实时域）";

    [ObservableProperty]
private string _coreCountText;

    /// <summary>汇总栏中各核心当前占用率文本（如“核心 0 2.2% · 核心 1 0.0%”），首屏即可看到每个核心的当前值。</summary>
    [ObservableProperty]
    private string _coreUsageSummaryText = "—";

    [ObservableProperty]
    private string _coreUsageDetailsText = "—";

    [ObservableProperty]
    private string _monitorStatusText;

    [ObservableProperty]
    private bool _isMonitoring;

    [ObservableProperty]
    private bool _isReadingCoreCount;

    [ObservableProperty]
    private string _refreshIntervalMsText;

    [ObservableProperty]
    private string _intervalHintText;

    [ObservableProperty]
    private string _currentCpuText = "—";

    [ObservableProperty]
    private string _currentMemoryText = "—";

    [ObservableProperty]
    private string _memoryDetailText = "—";

    [ObservableProperty]
    private string _lastSampleInfoText;

    // ---------------- 控制器硬件信息（性能监控页卡片） ----------------

    [ObservableProperty]
    private string _hardwareInfoStatusText;

    [ObservableProperty]
    private string _hardwareModelText;

    [ObservableProperty]
    private string _hardwareArchitectureText = "—";

    [ObservableProperty]
    private string _hardwareVendorText = "—";

    [ObservableProperty]
    private string _hardwareCoreSummaryText = "—";

    [ObservableProperty]
    private string _hardwareFrequencyText = "—";

    [ObservableProperty]
    private string _hardwareCacheText = "—";

    [ObservableProperty]
    private string _hardwareOperatingSystemText = "—";

    [ObservableProperty]
    private string _hardwareKernelText = "—";

    [ObservableProperty]
    private string _hardwareMemoryText = "—";

    [ObservableProperty]
    private bool _isLoadingHardwareInfo;

    partial void OnIsMonitoringChanged(bool value) => NotifyCommands();

    partial void OnIsReadingCoreCountChanged(bool value) => NotifyCommands();

    partial void OnIsLoadingHardwareInfoChanged(bool value) => ReadHardwareInfoCommand.NotifyCanExecuteChanged();

    // ---------------- 页面生命周期 / 连接状态 ----------------

    /// <summary>页面加载时调用：若已连接且尚未读取核心数，自动读取核心数并创建图表。</summary>
    public void AttachPage()
    {
        _attachedPages++;
        if (_attachedPages == 1 && _main.IsConnected)
        {
            TryLoadHardwareInfo();
            if (CoreCount == 0 && !IsReadingCoreCount && ReadCoreCountCommand.CanExecute(null))
            {
                ReadCoreCountCommand.Execute(null);
            }
        }
    }

    private void TryLoadHardwareInfo()
    {
        if (_hardwareInfoLoaded || IsLoadingHardwareInfo || !_main.IsConnected)
        {
            return;
        }

        if (ReadHardwareInfoCommand.CanExecute(null))
        {
            ReadHardwareInfoCommand.Execute(null);
        }
    }

    /// <summary>页面卸载时调用；监控本身继续运行，返回页面时可直接看到最新曲线。</summary>
    public void DetachPage()
    {
        _attachedPages = Math.Max(0, _attachedPages - 1);
    }

    private void OnMainPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsConnected))
        {
            return;
        }

        if (_main.IsConnected)
        {
            if (CoreCount == 0 && !IsReadingCoreCount)
            {
                MonitorStatusText = "已连接：读取 CPU 核心数量后创建图表…";
            }

            if (_attachedPages > 0)
            {
                TryLoadHardwareInfo();
                if (CoreCount == 0 && !IsReadingCoreCount && !IsMonitoring && ReadCoreCountCommand.CanExecute(null))
                {
                    ReadCoreCountCommand.Execute(null);
                }
            }
        }
        else
        {
            ResetForDisconnect();
        }

        NotifyCommands();
    }

    private void ResetForDisconnect()
    {
        bool wasMonitoring = IsMonitoring || _isLoopActive;

        IsMonitoring = false;
        CancelLoop();

        CoreCharts.Clear();
        CoreCount = 0;
        CoreCountText = "尚未读取";
        CoreUsageSummaryText = "—";
        CoreUsageDetailsText = "—";

        _cpuPoints.Clear();
        _memoryPoints.Clear();
        _sampleCount = 0;
        _latestTime = 0;
        _consecutiveErrors = 0;
        _loggedCoreSource = CoreUsageSource.None;
        _clock.Reset();

        CurrentCpuText = "—";
        CurrentMemoryText = "—";
        MemoryDetailText = "—";
        LastSampleInfoText = "尚未采样";
        MonitorStatusText = "未连接：请先连接控制器";
        ResetHardwareInfo();

        _cpuMonitor.ResetBaseline();
        Updated?.Invoke();

        if (wasMonitoring)
        {
            _main.ReportLog("SSH 连接已断开，性能监控已停止。", AppLogLevel.Warn);
        }

        NotifyCommands();
    }

    // ---------------- 命令 ----------------

    private bool CanReadCoreCount() =>
        _main.IsConnected && !IsReadingCoreCount && !IsMonitoring && !_isLoopActive;

    private bool CanReadHardwareInfo() => _main.IsConnected && !IsLoadingHardwareInfo;

    /// <summary>重新读取控制器硬件信息（CPU 型号、架构、核心、缓存、系统与内存）。</summary>
    [RelayCommand(CanExecute = nameof(CanReadHardwareInfo))]
    private async Task ReadHardwareInfoAsync()
    {
        if (IsLoadingHardwareInfo || !_main.IsConnected)
        {
            return;
        }

        IsLoadingHardwareInfo = true;
        HardwareInfoStatusText = "读取中…";
        try
        {
            ControllerHardwareInfo info = await _hardwareInfoService.ReadAsync();
            if (!_main.IsConnected || _shutdown)
            {
                return;
            }

            HardwareModelText = info.CpuModel;
            HardwareArchitectureText = info.Architecture;
            HardwareVendorText = info.Vendor;
            HardwareCoreSummaryText = info.CoreSummary;
            HardwareFrequencyText = info.Frequency;
            HardwareCacheText = info.Cache;
            HardwareOperatingSystemText = info.OperatingSystem;
            HardwareKernelText = info.Kernel;
            HardwareMemoryText = info.MemoryTotal;
            HardwareInfoStatusText = "已读取";
            _hardwareInfoLoaded = true;
            _main.ReportLog($"控制器硬件信息：{info.CpuModel}｜{info.CoreSummary}｜{info.OperatingSystem}｜内核 {info.Kernel}｜内存 {info.MemoryTotal}", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            if (_main.IsConnected && !_shutdown)
            {
                HardwareInfoStatusText = "读取失败";
                _main.ReportLog("读取控制器硬件信息失败：" + Describe(ex), AppLogLevel.Warn);
            }
        }
        finally
        {
            IsLoadingHardwareInfo = false;
            ReadHardwareInfoCommand.NotifyCanExecuteChanged();
        }
    }

    private void ResetHardwareInfo()
    {
        _hardwareInfoLoaded = false;
        HardwareInfoStatusText = "未连接";
        HardwareModelText = "未连接";
        HardwareArchitectureText = "—";
        HardwareVendorText = "—";
        HardwareCoreSummaryText = "—";
        HardwareFrequencyText = "—";
        HardwareCacheText = "—";
        HardwareOperatingSystemText = "—";
        HardwareKernelText = "—";
        HardwareMemoryText = "—";
    }

    private bool CanStartMonitoring() =>
        _main.IsConnected && !IsReadingCoreCount && !IsMonitoring && !_isLoopActive;

    private bool CanStopMonitoring() => IsMonitoring;

    private void NotifyCommands()
    {
        ReadCoreCountCommand.NotifyCanExecuteChanged();
        StartMonitoringCommand.NotifyCanExecuteChanged();
        StopMonitoringCommand.NotifyCanExecuteChanged();
        ReadHardwareInfoCommand.NotifyCanExecuteChanged();
    }

    /// <summary>读取 CPU 核心数量，再按核心数量动态创建各核心占用率图表。</summary>
    [RelayCommand(CanExecute = nameof(CanReadCoreCount))]
    private async Task ReadCoreCountAsync()
    {
        if (IsReadingCoreCount)
        {
            return;
        }

        if (!_main.IsConnected)
        {
            MonitorStatusText = "未连接：请先连接控制器";
            _main.ReportLog("尚未连接控制器，无法读取 CPU 核心数量。", AppLogLevel.Warn);
            return;
        }

        IsReadingCoreCount = true;
        MonitorStatusText = "正在读取 CPU 核心数量…";

        try
        {
            int count = await _cpuMonitor.ReadCoreCountAsync();
            if (count <= 0)
            {
                throw new InvalidOperationException("控制器返回的核心数量无效。");
            }

            // 关键顺序：先读到核心数量，再按数量动态创建核心图表
            CoreCount = count;
            CoreCountText = $"{count} 个核心";
            CoreCharts.Clear();
            for (int i = 0; i < count; i++)
            {
                CoreCharts.Add(new CoreUsageChartViewModel(i));
            }

            _cpuMonitor.ResetBaseline();
            ClearDataInternal(restartClock: true);
            MonitorStatusText = $"已读取 {count} 个核心，已按核心数量创建 {count} 个核心占用率图表；点击“开始监控”采集数据。";
            _main.ReportLog($"读取到 CPU 核心数量：{count}，已动态创建 {count} 个核心占用率图表。", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            string error = Describe(ex);
            MonitorStatusText = "读取 CPU 核心数失败：" + error;
            _main.ReportLog("读取 CPU 核心数失败：" + error, AppLogLevel.Error);
        }
        finally
        {
            IsReadingCoreCount = false;
            NotifyCommands();
        }
    }

    /// <summary>开始周期采样：若尚未读取核心数会先读取并创建图表。</summary>
    [RelayCommand(CanExecute = nameof(CanStartMonitoring))]
    private async Task StartMonitoringAsync()
    {
        if (!TryParseInterval(RefreshIntervalMsText, out int intervalMs, out string error))
        {
            MonitorStatusText = "无法开始监控：" + error;
            _main.ReportLog("无法开始性能监控：" + error, AppLogLevel.Warn);
            return;
        }

        if (!_main.IsConnected)
        {
            MonitorStatusText = "未连接：请先连接控制器";
            _main.ReportLog("尚未连接控制器，无法开始性能监控。", AppLogLevel.Warn);
            return;
        }

        if (CoreCount <= 0 || CoreCharts.Count == 0)
        {
            await ReadCoreCountAsync();
            if (CoreCount <= 0 || CoreCharts.Count == 0)
            {
                return;
            }
        }

        if (IsMonitoring || _isLoopActive)
        {
            return;
        }

        _activeIntervalMs = intervalMs;
        _consecutiveErrors = 0;
        _loggedCoreSource = CoreUsageSource.None;
        _cpuMonitor.ResetBaseline();
        ClearDataInternal(restartClock: true);

        var cts = new CancellationTokenSource();
        _cts = cts;
        _isLoopActive = true;
        IsMonitoring = true;
        MonitorStatusText = $"监控中 · 刷新间隔 {intervalMs} ms · 窗口 60 秒";
        _main.ReportLog($"开始性能监控：核心数 {CoreCount}，刷新间隔 {intervalMs} ms。", AppLogLevel.Info);
        NotifyCommands();

        _ = RunMonitorLoopAsync(cts);
    }

    /// <summary>停止周期采样（保留当前曲线，可继续查看或清空）。</summary>
    [RelayCommand(CanExecute = nameof(CanStopMonitoring))]
    private void StopMonitoring()
    {
        if (!IsMonitoring && !_isLoopActive)
        {
            return;
        }

        StopMonitoringInternal("已停止监控（保留已采集曲线）", AppLogLevel.Info);
    }

    /// <summary>清空 CPU / 内存 / 各核心曲线数据；监控中仅清空显示，不中断采样。</summary>
    [RelayCommand]
    private void ClearData()
    {
        ClearDataInternal(restartClock: true);
        if (!IsMonitoring)
        {
            _cpuMonitor.ResetBaseline();
        }

        MonitorStatusText = IsMonitoring
            ? $"监控中 · 已清空曲线（刷新间隔 {_activeIntervalMs} ms）"
            : "已清空曲线数据";
        _main.ReportLog("已清空性能监控曲线数据。", AppLogLevel.Debug);
    }

    // ---------------- 刷新间隔 ----------------

    partial void OnRefreshIntervalMsTextChanged(string value)
    {
        if (!TryParseInterval(value, out int intervalMs, out string error))
        {
            IntervalHintText = error;
            return;
        }

        IntervalHintText = FormatIntervalHint(intervalMs);
        _activeIntervalMs = intervalMs;
        _appSettings.Current.MonitorRefreshIntervalMs = intervalMs;
        _appSettings.Save();

        if (IsMonitoring && _timer is not null)
        {
            _timer.Period = TimeSpan.FromMilliseconds(intervalMs);
            MonitorStatusText = $"监控中 · 刷新间隔 {intervalMs} ms · 窗口 60 秒";
            _main.ReportLog($"性能监控刷新间隔已调整为 {intervalMs} ms。", AppLogLevel.Info);
        }
    }

    private static bool TryParseInterval(string? text, out int intervalMs, out string error)
    {
        if (!int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out intervalMs))
        {
            error = $"刷新间隔需为整数（范围 {MinIntervalMs}–{MaxIntervalMs} ms）";
            return false;
        }

        if (intervalMs < MinIntervalMs || intervalMs > MaxIntervalMs)
        {
            error = $"刷新间隔需在 {MinIntervalMs}–{MaxIntervalMs} ms 之间";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static string FormatIntervalHint(int intervalMs)
    {
        string seconds = intervalMs % 1000 == 0
            ? $"{intervalMs / 1000} 秒"
            : $"{(intervalMs / 1000d).ToString("0.###", CultureInfo.InvariantCulture)} 秒";
        return $"当前有效：{intervalMs} ms（{seconds}）";
    }

    // ---------------- 采样循环 ----------------

    private async Task RunMonitorLoopAsync(CancellationTokenSource cts)
    {
        CancellationToken ct = cts.Token;
        PeriodicTimer? timer = null;

        try
        {
            timer = new PeriodicTimer(TimeSpan.FromMilliseconds(_activeIntervalMs));
            _timer = timer;

            // 立即采一次建立 /proc/stat 基准（同时拿到内存数据），随后按设定周期采样
            await PollOnceAsync(ct);

            while (!ct.IsCancellationRequested)
            {
                bool hasTick;
                try
                {
                    hasTick = await timer.WaitForNextTickAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (!hasTick || ct.IsCancellationRequested)
                {
                    break;
                }

                await PollOnceAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            // 停止监控时的正常取消
        }
        catch (Exception ex)
        {
            if (!_shutdown)
            {
                IsMonitoring = false;
                MonitorStatusText = "监控异常结束：" + Describe(ex);
                _main.ReportLog("性能监控异常结束：" + Describe(ex), AppLogLevel.Error);
            }
        }
        finally
        {
            timer?.Dispose();
            if (ReferenceEquals(_timer, timer))
            {
                _timer = null;
            }

            if (ReferenceEquals(_cts, cts))
            {
                _cts = null;
            }

            cts.Dispose();
            _isLoopActive = false;

            if (!_shutdown)
            {
                if (IsMonitoring)
                {
                    IsMonitoring = false;
                }

                NotifyCommands();
            }
        }
    }

    private async Task PollOnceAsync(CancellationToken ct)
    {
        try
        {
            PerformanceSample sample = await _cpuMonitor.ReadSampleAsync(_main.Settings.Password, ct);
            if (ct.IsCancellationRequested || _shutdown)
            {
                return;
            }

            ApplySample(sample);
            _consecutiveErrors = 0;
            LastSampleInfoText = $"{sample.Timestamp:HH:mm:ss} · 第 {_sampleCount} 次采样 · 命令耗时 {sample.CommandDuration.TotalMilliseconds:F0} ms";
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (ct.IsCancellationRequested || _shutdown)
            {
                return;
            }

            _consecutiveErrors++;
            string message = Describe(ex);
            LastSampleInfoText = $"{DateTime.Now:HH:mm:ss} · 采样失败（连续 {_consecutiveErrors} 次）：{message}";

            if (_consecutiveErrors == 1 || _consecutiveErrors % 5 == 0)
            {
                _main.ReportLog($"性能采样失败（连续 {_consecutiveErrors} 次）：{message}", AppLogLevel.Warn);
            }

            if (_consecutiveErrors >= 3 || !_main.IsConnected || !_sshService.IsConnected)
            {
                StopMonitoringInternal($"连续采样失败 {_consecutiveErrors} 次，已停止监控", AppLogLevel.Error);
            }
        }
    }

    private void ApplySample(PerformanceSample sample)
    {
        _sampleCount++;
        double now = _clock.Elapsed.TotalSeconds;
        _latestTime = now;

        if (sample.CoreUsageSource != CoreUsageSource.None && sample.CoreUsageSource != _loggedCoreSource)
        {
            _loggedCoreSource = sample.CoreUsageSource;
            if (sample.CoreUsageSource == CoreUsageSource.Xenomai)
            {
                _main.ReportLog("核心占用率来源：/proc/xenomai/sched/stat（Xenomai 实时域，核心占用率 = 100% − [ROOT/n] %CPU）。", AppLogLevel.Info);
            }
            else
            {
                _main.ReportLog("未读取到 /proc/xenomai/sched/stat，核心占用率回退为 /proc/stat 统计。", AppLogLevel.Warn);
            }
        }

        if (sample.CpuUsagePercent is double cpu && !double.IsNaN(cpu))
        {
            _cpuPoints.Add(new TimeValuePoint(now, Math.Clamp(cpu, 0d, 100d)));
            CurrentCpuText = $"{cpu:F1}%";
        }
        else if (_sampleCount == 1)
        {
            CurrentCpuText = "采样中…";
        }

        _memoryPoints.Add(new TimeValuePoint(now, Math.Clamp(sample.MemoryUsagePercent, 0d, 100d)));
        CurrentMemoryText = $"{sample.MemoryUsagePercent:F1}%";
        MemoryDetailText = $"{FormatBytes(sample.MemoryUsedBytes)} / {FormatBytes(sample.MemoryTotalBytes)}";

        int count = Math.Min(CoreCharts.Count, sample.CoreUsagePercents.Count);
        for (int i = 0; i < count; i++)
        {
            double? usage = sample.CoreUsagePercents[i];
            if (usage.HasValue && !double.IsNaN(usage.Value))
            {
                CoreCharts[i].AddPoint(now, Math.Clamp(usage.Value, 0d, 100d));
            }
        }

        RefreshCoreSummary();
        TrimHistory(now);
        Updated?.Invoke();
    }

    private void StopMonitoringInternal(string statusText, AppLogLevel logLevel)
    {
        bool wasMonitoring = IsMonitoring;
        IsMonitoring = false;

        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 循环已结束并释放 CTS
        }

        MonitorStatusText = statusText;
        if (wasMonitoring)
        {
            _main.ReportLog(statusText, logLevel);
        }

        NotifyCommands();
    }

    private void CancelLoop()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // 忽略
        }
    }

    private void ClearDataInternal(bool restartClock)
    {
        _cpuPoints.Clear();
        _memoryPoints.Clear();
        foreach (CoreUsageChartViewModel core in CoreCharts)
        {
            core.Clear();
        }

        RefreshCoreSummary();
        CurrentCpuText = "—";
        CurrentMemoryText = "—";
        MemoryDetailText = "—";
        LastSampleInfoText = "尚未采样";
        _sampleCount = 0;
        _latestTime = 0;
        _consecutiveErrors = 0;

        if (restartClock)
        {
            _clock.Restart();
        }

        Updated?.Invoke();
    }

    private void RefreshCoreSummary()
    {
        CoreUsageSummaryText = CoreCharts.Count == 0
            ? "—"
            : string.Join(" · ", CoreCharts.Select(core => $"{core.Title} {core.CurrentUsageText}"));
        CoreUsageDetailsText = CoreCharts.Count == 0
            ? "—"
            : string.Join("\n", CoreCharts.Select(core => $"{core.Title}  {core.CurrentUsageText}"));
    }

    private void TrimHistory(double latestTime)
    {
        double cutoff = latestTime - KeepHistorySeconds;
        TrimList(_cpuPoints, cutoff);
        TrimList(_memoryPoints, cutoff);
    }

    private static void TrimList(List<TimeValuePoint> points, double cutoff)
    {
        int removeCount = 0;
        while (removeCount < points.Count && points[removeCount].TimeSeconds < cutoff)
        {
            removeCount++;
        }

        if (removeCount > 0)
        {
            points.RemoveRange(0, removeCount);
        }

        if (points.Count > MaxHistoryPoints)
        {
            points.RemoveRange(0, points.Count - MaxHistoryPoints);
        }
    }

    /// <summary>取最近一个窗口内的 CPU 总占用与内存占用曲线。</summary>
    public OverviewSeriesSnapshot GetOverviewSnapshot(double windowSeconds)
    {
        double left = _latestTime <= windowSeconds ? 0 : _latestTime - windowSeconds;
        double right = _latestTime <= windowSeconds ? windowSeconds : _latestTime;
        return new OverviewSeriesSnapshot(
            FilterPoints(_cpuPoints, left, right),
            FilterPoints(_memoryPoints, left, right),
            left,
            right);
    }

    private static IReadOnlyList<TimeValuePoint> FilterPoints(List<TimeValuePoint> points, double left, double right)
    {
        var result = new List<TimeValuePoint>(points.Count);
        foreach (TimeValuePoint point in points)
        {
            if (point.TimeSeconds >= left && point.TimeSeconds <= right)
            {
                result.Add(point);
            }
        }

        return result;
    }

    private static string FormatBytes(double bytes)
    {
        const double gb = 1024d * 1024d * 1024d;
        const double mb = 1024d * 1024d;
        if (bytes >= gb)
        {
            return (bytes / gb).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
        }

        return (bytes / mb).ToString("0", CultureInfo.InvariantCulture) + " MB";
    }

    private static string Describe(Exception ex) => ex switch
    {
        OperationCanceledException => "操作已取消。",
        InvalidOperationException operation => operation.Message,
        TimeoutException => "操作超时。",
        _ => ex.GetType().Name + "：" + ex.Message
    };

    /// <summary>程序退出时调用：停止采样循环并取消连接状态订阅。</summary>
    public void Shutdown()
    {
        if (_shutdown)
        {
            return;
        }

        _shutdown = true;
        _main.PropertyChanged -= OnMainPropertyChanged;
        CancelLoop();
    }

    public void Dispose() => Shutdown();
}