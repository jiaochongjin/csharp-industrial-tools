using Fins.AvaloniaApp.Infrastructure;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>曲线上的一个采样点：定位按钮回读、命令位置、各反馈位置、各反馈速度、各轴状态字。</summary>
public sealed class CurveSample
{
    public DateTime Time { get; init; }

    public double MoveButton { get; init; }

    public double CommandPosition { get; init; }

    /// <summary>反馈位置数组（按轴变量长度，如轴 A 3 路、轴 B 4 路），不可用元素为 NaN。</summary>
    public double[] FeedbackPosition { get; init; } = Array.Empty<double>();

    /// <summary>反馈速度数组，不可用元素为 NaN。</summary>
    public double[] FeedbackVelocity { get; init; } = Array.Empty<double>();

    /// <summary>轴状态字数组，不可用元素为 NaN。</summary>
    public double[] AxisState { get; init; } = Array.Empty<double>();
}

/// <summary>单轴实时曲线数据缓存，按时间滑动窗口给 TrendChart 绘制。</summary>
public sealed class CurveViewModel : ObservableObject
{
    private readonly object _sync = new();
    private readonly List<CurveSample> _samples = new();
    private DateTime? _epoch;
    private bool _isPaused;
    private bool _autoFollow = true;

    public CurveViewModel(string prefix, int channelCount = 1)
    {
        Prefix = prefix;
        ChannelCount = Math.Max(1, channelCount);
    }

    public string Prefix { get; }

    public string Title => $"轴 {Prefix}";

    /// <summary>轴反馈数组的通道数（反馈位置 / 反馈速度 / 轴状态字同长度）。</summary>
    public int ChannelCount { get; }

    /// <summary>数据有更新时触发，曲线控件收到后重绘。</summary>
    public event Action? Updated;

    public bool IsPaused
    {
        get => _isPaused;
        set => SetProperty(ref _isPaused, value);
    }

    /// <summary>是否自动跟随最新数据并自动缩放；滚轮缩放/拖拽后变 false，手动勾选恢复 true。</summary>
    public bool AutoFollow
    {
        get => _autoFollow;
        set
        {
            if (SetProperty(ref _autoFollow, value) && value)
            {
                Updated?.Invoke();
            }
        }
    }

    public int WindowSeconds { get; } = 300;

    /// <summary>时间轴 0 秒对应的时刻（首条数据到达时确定，清空曲线后重新计时）。</summary>
    public DateTime? Epoch
    {
        get
        {
            lock (_sync)
            {
                return _epoch;
            }
        }
    }

    /// <summary>当前曲线已记录时长（最新采样点相对 0 秒时刻的秒数；暂停 / 无数据时保持不变）。</summary>
    public double ElapsedSeconds
    {
        get
        {
            lock (_sync)
            {
                if (_epoch is null || _samples.Count == 0)
                {
                    return 0;
                }

                double seconds = (_samples[^1].Time - _epoch.Value).TotalSeconds;
                return seconds > 0 ? seconds : 0;
            }
        }
    }

    public void Append(CurveSample sample)
    {
        lock (_sync)
        {
            _epoch ??= sample.Time;
            _samples.Add(sample);
            var cutoff = sample.Time.AddSeconds(-(WindowSeconds + 10));
            int remove = 0;
            while (remove < _samples.Count && _samples[remove].Time < cutoff)
            {
                remove++;
            }

            if (remove > 0)
            {
                _samples.RemoveRange(0, remove);
            }

            if (_samples.Count > 20000)
            {
                _samples.RemoveRange(0, _samples.Count - 20000);
            }
        }

        Updated?.Invoke();
    }

    public IReadOnlyList<CurveSample> Snapshot()
    {
        lock (_sync)
        {
            return _samples.ToArray();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _samples.Clear();
            _epoch = null;
        }

        Updated?.Invoke();
    }
}