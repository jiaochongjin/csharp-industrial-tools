using System.Windows;
using System.Windows.Controls;
using SinsegyeRteManager.Infrastructure.Theme;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Controls;

/// <summary>
/// 总体 CPU 总占用率 + 内存占用率曲线（ScottPlot 5，MIT），固定 0~100% 纵轴、最近 60 秒滑动窗口。
/// 曲线自动跟随最新数据；滚轮交给外层页面滚动。
/// </summary>
public partial class PerformanceOverviewChart : UserControl
{
    private const int TickCount = 6;

    private PerformanceMonitorViewModel? _vm;
    private bool _isLoaded;
    private bool _dirty = true;
    private ScottPlot.Plottables.Scatter? _cpuScatter;
    private ScottPlot.Plottables.Scatter? _memoryScatter;

    public PerformanceOverviewChart()
    {
        InitializeComponent();
        PerformanceChartHelper.InitPlot(Plot.Plot, PerformanceMonitorViewModel.ChartWindowSeconds);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;

        // 外层页面 ScrollViewer 先处理滚轮滚动；到边界时把事件吃掉，避免 ScottPlot 把滚轮当成缩放。
        PreviewMouseWheel += (_, e) => e.Handled = true;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        ChartRenderClock.EnsureRunning();
        ChartRenderClock.Tick += OnClockTick;
        ThemePalette.Changed += OnThemeChanged;
        AttachVm();
        _dirty = true;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        ChartRenderClock.Tick -= OnClockTick;
        ThemePalette.Changed -= OnThemeChanged;
        DetachVm();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!_isLoaded)
        {
            return;
        }

        AttachVm();
        _dirty = true;
    }

    private void AttachVm()
    {
        var vm = DataContext as PerformanceMonitorViewModel;
        if (ReferenceEquals(_vm, vm))
        {
            return;
        }

        DetachVm();
        _vm = vm;
        if (_vm is not null)
        {
            _vm.Updated += OnDataUpdated;
        }
    }

    private void DetachVm()
    {
        if (_vm is not null)
        {
            _vm.Updated -= OnDataUpdated;
            _vm = null;
        }
    }

    private void OnDataUpdated()
    {
        if (Dispatcher.CheckAccess())
        {
            _dirty = true;
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() => _dirty = true));
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnThemeChanged(sender, e)));
            return;
        }

        PerformanceChartHelper.ApplyTheme(Plot.Plot);
        _dirty = true;
    }

    private void OnClockTick()
    {
        if (!_dirty)
        {
            return;
        }

        _dirty = false;
        Render();
    }

    private void Render()
    {
        var plt = Plot.Plot;
        if (_cpuScatter is not null)
        {
            plt.Remove(_cpuScatter);
            _cpuScatter = null;
        }

        if (_memoryScatter is not null)
        {
            plt.Remove(_memoryScatter);
            _memoryScatter = null;
        }

        OverviewSeriesSnapshot snapshot = _vm?.GetOverviewSnapshot(PerformanceMonitorViewModel.ChartWindowSeconds)
            ?? new OverviewSeriesSnapshot(
                Array.Empty<TimeValuePoint>(),
                Array.Empty<TimeValuePoint>(),
                0,
                PerformanceMonitorViewModel.ChartWindowSeconds);

        if (snapshot.CpuPoints.Count > 0)
        {
            _cpuScatter = AddScatter(plt, snapshot.CpuPoints, "Brush.Chart1");
        }

        if (snapshot.MemoryPoints.Count > 0)
        {
            _memoryScatter = AddScatter(plt, snapshot.MemoryPoints, "Brush.Chart2");
        }

        PerformanceChartHelper.UpdateAxes(plt, snapshot.Left, snapshot.Right, TickCount);
        Plot.Refresh();
    }

    private static ScottPlot.Plottables.Scatter AddScatter(
        ScottPlot.Plot plt,
        IReadOnlyList<TimeValuePoint> points,
        string colorKey)
    {
        var xs = new double[points.Count];
        var ys = new double[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            xs[i] = points[i].TimeSeconds;
            ys[i] = points[i].Value;
        }

        ScottPlot.Plottables.Scatter scatter = plt.Add.Scatter(xs, ys, PerformanceChartHelper.GetColor(colorKey));
        scatter.MarkerSize = 0;
        scatter.LineWidth = 1.8f;
        scatter.LegendText = string.Empty;
        return scatter;
    }
}