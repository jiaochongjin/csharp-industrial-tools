using System.Diagnostics;
using Fins.Core.Tags;

namespace Fins.Core.Plc;

/// <summary>一轮轮询的结果。</summary>
public sealed class PollResult
{
    public IReadOnlyList<TagSnapshot> Snapshots { get; init; } = Array.Empty<TagSnapshot>();

    public double CycleMs { get; init; }

    public DateTime Timestamp { get; init; } = DateTime.Now;

    public string? Error { get; init; }

    public bool Success => Error is null;

    public int FailCount => Snapshots.Count(s => !s.Ok);
}

/// <summary>
/// 后台周期读取服务：独立于界面运行，固定周期读取变量表并抛出事件。
/// 界面只是订阅者，关掉界面不影响已在运行的后台采集逻辑（见 Fins.BackendHost）。
/// </summary>
public sealed class PlcPollingService : IDisposable
{
    private readonly OmronPlcChannel _channel;
    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public PlcPollingService(OmronPlcChannel channel)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
    }

    /// <summary>轮询周期（毫秒），修改后需重新 Start 生效。</summary>
    public int PeriodMs { get; set; } = 200;

    public bool IsRunning { get; private set; }

    public event EventHandler<PollResult>? Updated;

    public event EventHandler<string>? Log;

    public void Start()
    {
        lock (_sync)
        {
            if (IsRunning)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            IsRunning = true;
            _loop = Task.Run(() => LoopAsync(_cts.Token));
        }

        Log?.Invoke(this, $"后台轮询已启动，周期 {PeriodMs} ms。");
    }

    /// <summary>请求停止（不等待）。</summary>
    public void Stop()
    {
        CancellationTokenSource? cts;
        lock (_sync)
        {
            cts = _cts;
            _cts = null;
            IsRunning = false;
        }

        if (cts is null)
        {
            return;
        }

        cts.Cancel();
        Log?.Invoke(this, "后台轮询已停止。");
    }

    /// <summary>请求停止并等待循环退出。</summary>
    public async Task StopAsync()
    {
        Task? loop;
        Stop();
        lock (_sync)
        {
            loop = _loop;
        }

        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch
            {
                // 取消导致的异常忽略
            }
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(Math.Max(20, PeriodMs)));
        while (!ct.IsCancellationRequested)
        {
            var stopwatch = Stopwatch.StartNew();
            PollResult result;
            try
            {
                var snapshots = await _channel.ReadAllAsync(ct).ConfigureAwait(false);
                stopwatch.Stop();
                result = new PollResult { Snapshots = snapshots, CycleMs = stopwatch.Elapsed.TotalMilliseconds };
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result = new PollResult { CycleMs = stopwatch.Elapsed.TotalMilliseconds, Error = ex.Message };
            }

            Updated?.Invoke(this, result);

            try
            {
                if (!await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
