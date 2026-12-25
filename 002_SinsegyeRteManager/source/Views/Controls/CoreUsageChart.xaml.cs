using System.Windows;
using System.Windows.Controls;
using SinsegyeRteManager.Infrastructure.Theme;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Controls;

/// <summary>
/// 单个 CPU 核心的占用率曲线（ScottPlot 5，MIT）：核心数量读取后由 ItemsControl 按数量动态创建。
/// 固定 0~100% 纵轴、最近 60 秒滑动窗口，滚轮交给外层页面滚动。
/// </summary>
public partial class CoreUsageChart : UserControl
{
    private const int TickCount = 5;

    private CoreUsageChartViewModel? _vm;
    private bool _isLoaded;
    private bool _dirty = true;
    private ScottPlot.Plottables.Scatter? _scatter;

    public CoreUsageChart()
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
        var vm = DataContext as CoreUsageChartViewModel;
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
        if (_scatter is not null)
        {
            plt.Remove(_scatter);
            _scatter = null;
        }

        TimeSeriesSnapshot snapshot = _vm?.GetSnapshot(PerformanceMonitorViewModel.ChartWindowSeconds)
            ?? new TimeSeriesSnapshot(
                Array.Empty<TimeValuePoint>(),
                0,
                PerformanceMonitorViewModel.ChartWindowSeconds);

        if (snapshot.Points.Count > 0)
        {
            var xs = new double[snapshot.Points.Count];
            var ys = new double[snapshot.Points.Count];
            for (int i = 0; i < snapshot.Points.Count; i++)
            {
                xs[i] = snapshot.Points[i].TimeSeconds;
                ys[i] = snapshot.Points[i].Value;
            }

            _scatter = plt.Add.Scatter(xs, ys, PerformanceChartHelper.GetColor("Brush.Chart1"));
            _scatter.MarkerSize = 0;
            _scatter.LineWidth = 2.0f;
            _scatter.LegendText = string.Empty;
        }

        // 底部留 2 个百分点，让 0.0% 的曲线也能看清（否则正好压在底框线上）
        PerformanceChartHelper.UpdateAxes(plt, snapshot.Left, snapshot.Right, TickCount, bottomPadding: 2);
        Plot.Refresh();
    }
}