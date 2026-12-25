using CommunityToolkit.Mvvm.ComponentModel;
using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.ViewModels;

/// <summary>
/// 单个 CPU 核心的占用率曲线数据：核心占用率文本、历史点（最多保留 10 分钟）与可视区快照。
/// </summary>
public sealed partial class CoreUsageChartViewModel : ObservableObject
{
    internal const double KeepHistorySeconds = 600;
    internal const int MaxHistoryPoints = 10000;

    private readonly List<TimeValuePoint> _points = new();

    public CoreUsageChartViewModel(int coreIndex)
    {
        CoreIndex = coreIndex;
    }

    public int CoreIndex { get; }

    public string Title => $"核心 {CoreIndex}";

    [ObservableProperty]
    private string _currentUsageText = "—";

    /// <summary>数据变化通知，供对应的 CoreUsageChart 控件标记重绘。</summary>
    public event Action? Updated;

    public void AddPoint(double timeSeconds, double usagePercent)
    {
        _points.Add(new TimeValuePoint(timeSeconds, usagePercent));
        Trim(timeSeconds);
        CurrentUsageText = $"{usagePercent:F1}%";
        Updated?.Invoke();
    }

    public void Clear()
    {
        _points.Clear();
        CurrentUsageText = "—";
        Updated?.Invoke();
    }

    /// <summary>取最近一段窗口内的曲线点与横轴范围。无数据时返回 0 ~ windowSeconds 的空窗口。</summary>
    public TimeSeriesSnapshot GetSnapshot(double windowSeconds)
    {
        if (_points.Count == 0)
        {
            return new TimeSeriesSnapshot(Array.Empty<TimeValuePoint>(), 0, windowSeconds);
        }

        double latest = _points[^1].TimeSeconds;
        double left = latest <= windowSeconds ? 0 : latest - windowSeconds;
        double right = latest <= windowSeconds ? windowSeconds : latest;
        var visible = new List<TimeValuePoint>(_points.Count);
        foreach (TimeValuePoint point in _points)
        {
            if (point.TimeSeconds >= left && point.TimeSeconds <= right)
            {
                visible.Add(point);
            }
        }

        return new TimeSeriesSnapshot(visible, left, right);
    }

    private void Trim(double latestTime)
    {
        double cutoff = latestTime - KeepHistorySeconds;
        int removeCount = 0;
        while (removeCount < _points.Count && _points[removeCount].TimeSeconds < cutoff)
        {
            removeCount++;
        }

        if (removeCount > 0)
        {
            _points.RemoveRange(0, removeCount);
        }

        if (_points.Count > MaxHistoryPoints)
        {
            _points.RemoveRange(0, _points.Count - MaxHistoryPoints);
        }
    }
}