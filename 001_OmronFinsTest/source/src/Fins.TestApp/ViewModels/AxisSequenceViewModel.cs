using System.IO;
using System.Windows.Input;
using System.Windows.Threading;
using Fins.Core.Sequencing;
using Fins.TestApp.Infrastructure;
using Tools.Wpf.Common.Logging;

namespace Fins.TestApp.ViewModels;

/// <summary>
/// 单轴测试序列的 ViewModel：每条轴各自持有一个独立脚本与执行器，可分别启动、取消并并行运行。
/// 脚本路径固定为 config/test-sequence-A.json / config/test-sequence-B.json（可直接编辑后重启生效）。
/// </summary>
public sealed class AxisSequenceViewModel : ObservableObject
{
    private readonly string _sequencePath;
    private readonly TestSequenceRunner _runner;
    private readonly Func<bool> _isConnected;
    private readonly Action<string, AppLogLevel> _log;
    private readonly Dispatcher _dispatcher;
    private readonly Action _onStarted;
    private readonly Action _onStopped;

    private CancellationTokenSource? _cts;
    private string? _cancelReason;
    private bool _isRunning;
    private string _status = "未运行";
    private string _repeatCountText = "0";
    private string _runningSequenceName = string.Empty;
    private int _lastRound;

    public AxisSequenceViewModel(
        string axis,
        string configDirectory,
        TestSequenceRunner runner,
        Func<bool> isConnected,
        Action<string, AppLogLevel> log,
        Dispatcher dispatcher,
        Action onStarted,
        Action onStopped)
    {
        Axis = axis.Trim().ToUpperInvariant();
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _isConnected = isConnected ?? throw new ArgumentNullException(nameof(isConnected));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _onStarted = onStarted ?? throw new ArgumentNullException(nameof(onStarted));
        _onStopped = onStopped ?? throw new ArgumentNullException(nameof(onStopped));
        _sequencePath = Path.Combine(configDirectory, $"test-sequence-{Axis}.json");
        if (DefaultSequenceFiles.EnsureExists(_sequencePath, typeof(AxisSequenceViewModel).Assembly))
        {
            _log($"[轴 {Axis}] 未找到序列文件，已生成默认脚本：{_sequencePath}", AppLogLevel.Info);
        }

        RunCommand = new AsyncRelayCommand(RunAsync, () => _isConnected() && !IsRunning,
            ex => _log($"[轴 {Axis}] 序列异常：{ex.Message}", AppLogLevel.Error));
        CancelCommand = new RelayCommand(Cancel, () => IsRunning);

        _runner.RoundStarted += round => _dispatcher.BeginInvoke(new Action(() =>
        {
            _lastRound = round;
            if (_runningSequenceName.Length > 0)
            {
                Status = $"运行中：{_runningSequenceName}（第 {round} 轮）";
            }
        }));
    }

    /// <summary>轴标识：A / B。</summary>
    public string Axis { get; }

    public string Title => $"轴 {Axis} 测试序列";

    public string FileName => Path.GetFileName(_sequencePath);

    public string FilePath => _sequencePath;

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    /// <summary>序列轮数：1 = 只跑一遍，0 = 无限循环（点取消停止），N = 跑 N 轮。</summary>
    public string RepeatCountText
    {
        get => _repeatCountText;
        set => SetProperty(ref _repeatCountText, value);
    }

    /// <summary>测试序列脚本内容（只读展示，按轴各自的脚本文件）。</summary>
    public string SampleText
    {
        get
        {
            try
            {
                return File.Exists(_sequencePath)
                    ? File.ReadAllText(_sequencePath)
                    : $"未找到 {_sequencePath}，可参考 README 中的步骤格式自行创建。";
            }
            catch (Exception ex)
            {
                return "读取序列文件失败：" + ex.Message;
            }
        }
    }

    public ICommand RunCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>连接断开时取消本轴正在运行的序列（重连成功后不自动重启，需手动再次点击运行）。</summary>
    public void CancelForDisconnect()
    {
        if (!IsRunning || _cts is null || _cts.IsCancellationRequested)
        {
            return;
        }

        _cancelReason = "连接已断开";
        _cts.Cancel();
        _log($"[轴 {Axis}] 连接已断开，正在取消运行中的测试序列。", AppLogLevel.Warn);
    }

    /// <summary>窗口关闭时取消本轴正在运行的序列。</summary>
    public void CancelForShutdown() => _cts?.Cancel();

    private void Cancel() => _cts?.Cancel();

    private async Task RunAsync()
    {
        if (!File.Exists(_sequencePath))
        {
            _log($"[轴 {Axis}] 找不到测试序列文件：{_sequencePath}", AppLogLevel.Warn);
            Status = "缺少序列文件";
            return;
        }

        TestSequence sequence;
        try
        {
            sequence = TestSequence.Load(_sequencePath);
        }
        catch (Exception ex)
        {
            _log($"[轴 {Axis}] 测试序列解析失败：{ex.Message}", AppLogLevel.Error);
            Status = "序列解析失败";
            return;
        }

        // 界面上的"轮数"优先于脚本里的 repeat：1=单次，0=无限循环，N=N 轮
        if (int.TryParse(RepeatCountText, out int repeat))
        {
            sequence.Repeat = repeat;
        }

        _cancelReason = null;
        _cts = new CancellationTokenSource();
        IsRunning = true;
        _onStarted();
        _runningSequenceName = sequence.Name;
        _lastRound = 0;
        Status = sequence.Repeat <= 0
            ? $"运行中：{sequence.Name}（循环，点取消停止）"
            : $"运行中：{sequence.Name}（{sequence.Repeat} 轮）";
        var token = _cts.Token;

        try
        {
            TestResult result = await Task.Run(() => _runner.RunAsync(sequence, token), token);
            Status = result.Success
                ? $"通过：{result.SequenceName}（{result.Rounds} 轮，{result.Elapsed.TotalSeconds:F2} s）"
                : $"第 {result.Rounds} 轮第 {result.FailedStep} 步失败：{result.Error}";
            _log($"[轴 {Axis}] 序列结果 → {Status}", AppLogLevel.Info);
        }
        catch (OperationCanceledException)
        {
            if (_cancelReason is not null)
            {
                Status = $"{_cancelReason}，已取消序列（完成 {_lastRound} 轮）";
                _log($"[轴 {Axis}] {_cancelReason}，测试序列已取消，完成 {_lastRound} 轮。", AppLogLevel.Warn);
            }
            else
            {
                Status = $"已取消（完成 {_lastRound} 轮）";
                _log($"[轴 {Axis}] 测试序列已取消，完成 {_lastRound} 轮。", AppLogLevel.Info);
            }
        }
        catch (Exception ex)
        {
            Status = "异常：" + ex.Message;
            _log($"[轴 {Axis}] 测试序列异常：{ex.Message}", AppLogLevel.Error);
        }
        finally
        {
            _runningSequenceName = string.Empty;
            IsRunning = false;
            _cancelReason = null;
            _cts?.Dispose();
            _cts = null;
            _onStopped();
        }
    }
}