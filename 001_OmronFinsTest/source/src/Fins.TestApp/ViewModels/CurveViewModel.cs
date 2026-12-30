using System.Windows.Input;
using Fins.Core.Curves;
using Fins.Core.Sequencing;
using Fins.Core.Tags;
using Fins.TestApp.Infrastructure;

namespace Fins.TestApp.ViewModels;

/// <summary>曲线上的一个采样点：Values 按当前曲线配置的 SeriesIndex 顺序保存各监控变量值，不可用元素为 NaN。</summary>
public sealed class CurveSample
{
    public DateTime Time { get; init; }

    public double[] Values { get; init; } = Array.Empty<double>();
}

/// <summary>单轴实时曲线数据缓存，按时间滑动窗口给 TrendChart 绘制；监控变量由 config/curve.json 配置。</summary>
public sealed class CurveViewModel : ObservableObject
{
    private readonly object _sync = new();
    private readonly List<CurveSample> _samples = new();
    private volatile IReadOnlyList<CurveSlotDefinition> _slots = Array.Empty<CurveSlotDefinition>();
    private DateTime? _epoch;
    private bool _isPaused;
    private bool _autoFollow = true;

    public CurveViewModel(CurveAxisConfig axisConfig)
    {
        Prefix = axisConfig.Prefix;
        Title = string.IsNullOrWhiteSpace(axisConfig.Title) ? $"轴 {axisConfig.Prefix}" : axisConfig.Title;
        ApplyConfig(axisConfig);
    }

    public string Prefix { get; private set; }

    public string Title { get; private set; }

    /// <summary>当前 4 个子图及其监控变量定义（不可变，配置变化时整体替换）。</summary>
    public IReadOnlyList<CurveSlotDefinition> Slots => _slots;

    /// <summary>监控变量总数。</summary>
    public int SeriesCount => _slots.Sum(s => s.Series.Count);

    /// <summary>数据有更新时触发，曲线控件收到后重绘。</summary>
    public event Action? Updated;

    /// <summary>曲线监控变量/子图配置变化时触发，曲线控件据此重建图例与系列。</summary>
    public event Action? DefinitionsChanged;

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

    /// <summary>应用新的轴曲线配置：重建系列定义并清空旧数据（旧数据的变量集合不同，不能混用）。</summary>
    public void ApplyConfig(CurveAxisConfig axisConfig)
    {
        Prefix = axisConfig.Prefix;
        Title = string.IsNullOrWhiteSpace(axisConfig.Title) ? $"轴 {axisConfig.Prefix}" : axisConfig.Title;
        _slots = BuildDefinitions(axisConfig);

        lock (_sync)
        {
            _samples.Clear();
            _epoch = null;
        }

        CommandManager.InvalidateRequerySuggested();
        DefinitionsChanged?.Invoke();
        Updated?.Invoke();
    }

    private static IReadOnlyList<CurveSlotDefinition> BuildDefinitions(CurveAxisConfig axisConfig)
    {
        var result = new List<CurveSlotDefinition>(4);
        int seriesIndex = 0;
        var slots = axisConfig.Slots ?? new List<CurveSlotConfig>();
        for (int i = 0; i < 4; i++)
        {
            CurveSlotConfig? slot = i < slots.Count ? slots[i] : null;
            var definitions = new List<CurveSeriesDefinition>();
            if (slot is not null)
            {
                foreach (var series in slot.Series)
                {
                    if (string.IsNullOrWhiteSpace(series.TagName))
                    {
                        continue;
                    }

                    string label = string.IsNullOrWhiteSpace(series.Label)
                        ? (series.ElementIndex > 0 ? $"{series.TagName}[{series.ElementIndex}]" : series.TagName)
                        : series.Label;
                    definitions.Add(new CurveSeriesDefinition
                    {
                        SlotIndex = i,
                        SeriesIndex = seriesIndex++,
                        TagName = series.TagName.Trim(),
                        ElementIndex = Math.Max(0, series.ElementIndex),
                        Label = label,
                        Format = string.IsNullOrWhiteSpace(series.Format) ? "0.###" : series.Format
                    });
                }
            }

            result.Add(new CurveSlotDefinition
            {
                Index = i,
                Title = string.IsNullOrWhiteSpace(slot?.Title) ? $"子图 {i + 1}" : slot!.Title,
                Series = definitions
            });
        }

        return result;
    }

    /// <summary>按当前轮询结果生成采样点并追加；全部变量本轮都读取失败时不追加。</summary>
    public void Append(Dictionary<string, TagSnapshot> map, DateTime now)
    {
        var slots = _slots;
        var definitions = new List<CurveSeriesDefinition>();
        foreach (var slot in slots)
        {
            definitions.AddRange(slot.Series);
        }

        if (definitions.Count == 0)
        {
            return;
        }

        var values = new double[definitions.Count];
        bool hasValid = false;
        foreach (var definition in definitions)
        {
            double value = double.NaN;
            if (map.TryGetValue(definition.TagName, out var snapshot) && snapshot.Ok)
            {
                value = SequenceContext.Scalar(snapshot, definition.ElementIndex);
            }

            values[definition.SeriesIndex] = value;
            if (!double.IsNaN(value))
            {
                hasValid = true;
            }
        }

        if (!hasValid)
        {
            return;
        }

        var sample = new CurveSample { Time = now, Values = values };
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