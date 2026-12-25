using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EcatTest.Core.Models;
using EcatTest.Core.Parsing;
using EcatTest.Services;
using Tools.Wpf.Common.Logging;

namespace EcatTest.ViewModels;

public sealed partial class ProcessDataViewModel : ObservableObject
{
    private readonly IEcatSessionService _session;
    private readonly IEcatMasterService _master;
    private readonly IAppSettingsService _settings;
    private readonly ILogFeedService _log;
    private Timer? _timer;
    private int _tickBusy;

    [ObservableProperty]
    private string _cycleUsText = "1000";

    [ObservableProperty]
    private string _pdoSummaryText = "尚未映射过程数据";

    [ObservableProperty]
    private string _targetCycleText = "目标周期：—";

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyOutputsCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _startHintText = "请先到“适配器与扫描”页扫描从站并完成 PDO 映射。";

    [ObservableProperty]
    private string _wkcText = "— / —";

    [ObservableProperty]
    private string _cycleCountText = "0";

    [ObservableProperty]
    private string _cycleTimingText = "平均 — ｜ 最大 — ｜ 最小 — ｜ 抖动 —";

    [ObservableProperty]
    private string _errorCycleText = "0";

    [ObservableProperty]
    private string _lastErrorText = "无";

    [ObservableProperty]
    private string _inputsHex = "";

    [ObservableProperty]
    private string _outputsHex = "";

    [ObservableProperty]
    private string _actualOutputsText = "实际发出：—";

    [ObservableProperty]
    private string _outputsHintText = "十六进制字节，可按字节编辑后点击“下发输出”写入主站输出区。";

    [ObservableProperty]
    private bool _isInputPaused;

    public ProcessDataViewModel(
        IEcatSessionService session,
        IEcatMasterService master,
        IAppSettingsService settings,
        ILogFeedService log)
    {
        _session = session;
        _master = master;
        _settings = settings;
        _log = log;
        _cycleUsText = settings.Current.CycleUs.ToString(CultureInfo.InvariantCulture);
        _session.PropertyChanged += OnSessionPropertyChanged;

        UpdatePdoSummary();
    }

    public IReadOnlyList<int> CyclePresets { get; } = [125, 250, 500, 1000, 2000, 5000, 10000];

    public bool IsMasterOpen => _session.IsMasterOpen;

    public bool IsPdoMapped => _session.PdoInfo?.Mapped == true;

    public bool HasOutputs => _session.PdoInfo?.OutputBytes > 0;

    public void Initialize()
    {
        EnsureTimer();
        UpdatePdoSummary();
        RefreshCommands();
    }

    partial void OnIsRunningChanged(bool value)
    {
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
        ApplyOutputsCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanEditOutputs));
    }

    public bool CanEditOutputs => !IsRunning ? false : true;

    partial void OnIsInputPausedChanged(bool value)
    {
        if (!value)
        {
            RefreshFromSnapshot(_master.GetCycleSnapshot());
        }
    }

    [RelayCommand]
    private void SelectCyclePreset(object? parameter)
    {
        if (parameter is null)
        {
            return;
        }

        CycleUsText = parameter.ToString() ?? CycleUsText;
        _log.Append(AppLogLevel.Debug, $"选择周期预设：{CycleUsText} µs");
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (IsBusy || IsRunning)
        {
            return;
        }

        if (!long.TryParse(CycleUsText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long cycleUs) || cycleUs <= 0)
        {
            StartHintText = "周期无效：请输入大于 0 的整数（单位 µs），例如 125、250、500、1000。";
            _log.Append(AppLogLevel.Warn, $"周期输入无效：{CycleUsText}");
            return;
        }

        IsBusy = true;
        StartHintText = $"正在启动周期收发（{cycleUs} µs）…";
        try
        {
            CyclicStartResult result = await Task.Run(() => _master.StartCyclic(cycleUs));
            if (!result.Success)
            {
                StartHintText = "启动失败：" + result.Error;
                _log.Append(AppLogLevel.Error, $"启动周期收发失败（{cycleUs} µs）：{result.Error}");
                return;
            }

            if (result.PdoInfo is not null)
            {
                _session.PdoInfo = result.PdoInfo;
            }

            sessionRunningSet(cycleUs);
            IsRunning = true;
            IsInputPaused = false;
            StartHintText = string.IsNullOrWhiteSpace(result.Warning)
                ? $"周期收发运行中：目标周期 {cycleUs} µs（界面每 100 ms 刷新统计）。"
                : result.Warning;
            int outBytes = result.PdoInfo?.OutputBytes ?? 0;
            OutputsHex = outBytes > 0 ? HexFormat.ToSpacedHex(new byte[outBytes]) : "";
            OutputsHintText = outBytes > 0
                ? $"映射输出区 {outBytes} 字节；编辑十六进制后点击“下发输出”。"
                : "当前 PDO 没有输出过程数据（仅输入）。";
            _log.Append(AppLogLevel.Info, $"周期收发已启动：{cycleUs} µs，IO {result.PdoInfo?.IoSize ?? 0} B（输出 {outBytes} B / 输入 {result.PdoInfo?.InputBytes ?? 0} B），期望 WKC {result.PdoInfo?.ExpectedWkc ?? 0}");
            if (!string.IsNullOrWhiteSpace(result.Warning))
            {
                _log.Append(AppLogLevel.Warn, "周期启动警告：" + result.Warning);
            }

            EnsureTimer();
        }
        catch (Exception ex)
        {
            StartHintText = "启动异常：" + ex.Message;
            _log.Append(AppLogLevel.Error, "启动周期收发异常：" + ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanStart() => !IsBusy && !IsRunning && _session.IsMasterOpen;

    private void sessionRunningSet(long cycleUs)
    {
        _session.IsCyclicRunning = true;
        _session.CycleUs = cycleUs <= int.MaxValue ? (int)cycleUs : int.MaxValue;
        _settings.Current.CycleUs = cycleUs <= int.MaxValue ? (int)cycleUs : int.MaxValue;
        _settings.Save();
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync()
    {
        if (IsBusy || !IsRunning)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await Task.Run(() => _master.StopCyclic());
            IsRunning = false;
            _session.IsCyclicRunning = false;
            RefreshFromSnapshot(_master.GetCycleSnapshot());
            StartHintText = "周期收发已停止。";
            _log.Append(AppLogLevel.Info, $"周期收发已停止（累计周期 {CycleCountText}，错误周期 {ErrorCycleText}）");
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Error, "停止周期收发异常：" + ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanStop() => !IsBusy && IsRunning;

    [RelayCommand(CanExecute = nameof(CanApplyOutputs))]
    private void ApplyOutputs()
    {
        if (!_session.PdoInfo?.Mapped ?? true)
        {
            OutputsHintText = "PDO 尚未映射，无法下发输出。";
            return;
        }

        if (!HexFormat.TryParseHexBytes(OutputsHex, out byte[] bytes, out string error))
        {
            OutputsHintText = "十六进制格式错误：" + error;
            _log.Append(AppLogLevel.Warn, "下发输出失败：十六进制格式错误：" + error);
            return;
        }

        int outBytes = _session.PdoInfo?.OutputBytes ?? 0;
        if (outBytes == 0)
        {
            OutputsHintText = "当前 PDO 没有输出过程数据（仅输入）。";
            _log.Append(AppLogLevel.Warn, "下发输出失败：当前 PDO 没有输出过程数据");
            return;
        }

        if (bytes.Length > outBytes)
        {
            OutputsHintText = $"输出数据 {bytes.Length} 字节超过映射输出区 {outBytes} 字节。";
            _log.Append(AppLogLevel.Warn, OutputsHintText);
            return;
        }

        byte[] padded = new byte[outBytes];
        Buffer.BlockCopy(bytes, 0, padded, 0, bytes.Length);
        _master.UpdateOutputs(padded);
        OutputsHintText = $"已下发输出 {bytes.Length} 字节（输出区 {outBytes} 字节，不足补 0）：{HexFormat.ToSpacedHex(padded)}";
        _log.Append(AppLogLevel.Info, $"已更新主站输出数据（{outBytes} 字节）：{HexFormat.ToSpacedHex(padded)}");
    }

    private bool CanApplyOutputs() => !IsBusy && IsRunning && _session.PdoInfo?.Mapped == true && (_session.PdoInfo?.OutputBytes ?? 0) > 0;

    [RelayCommand]
    private void ZeroOutputs()
    {
        int outBytes = _session.PdoInfo?.OutputBytes ?? 0;
        OutputsHex = outBytes > 0 ? HexFormat.ToSpacedHex(new byte[outBytes]) : "";
        OutputsHintText = outBytes > 0 ? "已填入全 0 输出（点击“下发输出”生效）。" : "当前 PDO 没有输出过程数据（仅输入）。";
    }

    private void EnsureTimer()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = new Timer(_ => OnTimerTick(), null, 100, 100);
    }

    private void OnTimerTick()
    {
        if (Interlocked.Exchange(ref _tickBusy, 1) == 1)
        {
            return;
        }

        bool handedOff = false;
        try
        {
            if (!IsRunning)
            {
                return;
            }

            CycleSnapshot snapshot = _master.GetCycleSnapshot();
            Application? app = Application.Current;
            if (app is null)
            {
                return;
            }

            handedOff = true;
            app.Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    if (IsRunning || snapshot.CycleCount > 0)
                    {
                        RefreshFromSnapshot(snapshot);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _tickBusy, 0);
                }
            });
        }
        catch (Exception)
        {
            handedOff = false;
        }
        finally
        {
            if (!handedOff)
            {
                Interlocked.Exchange(ref _tickBusy, 0);
            }
        }
    }

    private void RefreshFromSnapshot(CycleSnapshot snapshot)
    {
        WkcText = $"{snapshot.LastWkc} / 期望 {snapshot.ExpectedWkc}";
        CycleCountText = snapshot.CycleCount.ToString("N0", CultureInfo.InvariantCulture);
        CycleTimingText = $"平均 {snapshot.AvgCycleUs:F1} µs ｜ 最大 {snapshot.MaxCycleUs:F1} µs ｜ 最小 {snapshot.MinCycleUs:F1} µs ｜ 抖动 {snapshot.JitterUs:F1} µs";
        TargetCycleText = $"目标周期：{snapshot.TargetCycleUs} µs";
        ErrorCycleText = snapshot.ErrorCycleCount.ToString("N0", CultureInfo.InvariantCulture);
        LastErrorText = string.IsNullOrWhiteSpace(snapshot.LastError) ? "无" : snapshot.LastError;

        if (!IsInputPaused)
        {
            InputsHex = snapshot.Inputs.Length > 0
                ? HexFormat.ToSpacedHex(snapshot.Inputs)
                : "（无输入过程数据）";
        }

        ActualOutputsText = snapshot.Outputs.Length > 0
            ? "实际发出：" + HexFormat.ToSpacedHex(snapshot.Outputs)
            : "实际发出：（无输出过程数据）";
    }

    private void UpdatePdoSummary()
    {
        EcatPdoInfo? pdo = _session.PdoInfo;
        if (pdo is null)
        {
            PdoSummaryText = _session.IsMasterOpen
                ? "当前没有 PDO 映射信息（未发现从站或尚未映射）。"
                : "尚未扫描从站：请先在“适配器与扫描”页打开网口并扫描。";
            StartHintText = _session.IsMasterOpen ? "PDO 未映射：请重新扫描从站。" : "请先到“适配器与扫描”页扫描从站并完成 PDO 映射。";
            return;
        }

        if (!pdo.Mapped)
        {
            PdoSummaryText = "PDO 尚未映射。";
            StartHintText = "PDO 尚未映射：请到“从站与 SDO”页切换到 SAFE-OP 或 OP，或重新扫描从站。";
        }
        else
        {
            string dc = pdo.HasDcCount > 0
                ? $"支持 DC {pdo.HasDcCount} 个（已激活 {pdo.DcActiveCount} 个），DC 时间 {pdo.DcTimeNs} ns"
                : "无分布式时钟（DC）从站";
            PdoSummaryText = $"映射状态：已映射  ｜  IO {pdo.IoSize} B（输出 {pdo.OutputBytes} B / 输入 {pdo.InputBytes} B）  ｜  WKC 期望 {pdo.ExpectedWkc}（输出 {pdo.OutputsWkc} + 输入 {pdo.InputsWkc}）  ｜  从站 {pdo.SlaveCount} 个  ｜  {dc}";
            if (!IsRunning)
            {
                StartHintText = "PDO 已映射，可启动周期收发。";
            }
        }
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(IsMasterOpen));
        OnPropertyChanged(nameof(IsPdoMapped));
        OnPropertyChanged(nameof(HasOutputs));
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
        ApplyOutputsCommand.NotifyCanExecuteChanged();
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.BeginInvoke(() => OnSessionPropertyChanged(sender, e));
            return;
        }

        if (e.PropertyName == nameof(IEcatSessionService.IsCyclicRunning) && !_session.IsCyclicRunning && IsRunning)
        {
            IsRunning = false;
            StartHintText = "周期收发已由其他操作停止。";
            RefreshFromSnapshot(_master.GetCycleSnapshot());
        }

        if (e.PropertyName is nameof(IEcatSessionService.PdoInfo) or nameof(IEcatSessionService.IsMasterOpen) or nameof(IEcatSessionService.IsCyclicRunning))
        {
            UpdatePdoSummary();
            RefreshCommands();
            if (IsRunning && _session.IsCyclicRunning)
            {
                OnPropertyChanged(nameof(IsRunning));
            }
        }
    }
}