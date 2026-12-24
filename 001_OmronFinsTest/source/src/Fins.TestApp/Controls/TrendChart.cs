using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Fins.TestApp.Infrastructure;
using Fins.TestApp.ViewModels;
using ScottPlot.WPF;

namespace Fins.TestApp.Controls;

/// <summary>
/// 实时曲线控件：基于开源库 ScottPlot 5（MIT）显示 4 张子图（定位按钮回读 / 命令位置 / 命令速度 / 轴状态）。
/// 每张子图独立自动缩放 Y 轴，横轴为最近 5 分钟的相对秒数（0 = 最新），支持滚轮缩放、拖拽平移和右键菜单。
/// </summary>
public partial class TrendChart : UserControl
{
    private sealed class PlotSlot
    {
        public required WpfPlot Plot { get; init; }
        public required TextBlock Title { get; init; }
        public required TextBlock Value { get; init; }
        public required Func<CurveSample, double> Selector { get; init; }
        public required int ColorIndex { get; init; }
        public required string Name { get; init; }
        public string Format { get; init; } = "0.###";
        public bool FixedBool { get; init; }
        public bool KeepZeroMin { get; init; }
        public ScottPlot.Plottables.Scatter? Current { get; set; }
        public string ColorKey => $"Brush.Chart{ColorIndex}";
    }

    private readonly PlotSlot[] _slots;
    private readonly DispatcherTimer _refreshTimer;
    private CurveViewModel? _vm;
    private bool _dirty = true;

    public TrendChart()
    {
        InitializeComponent();

        _slots = new[]
        {
            MakeSlot(Plot0, Title0, Value0, "定位按钮（回读）", 1,
                s => s.MoveButton, "0", fixedBool: true, keepZeroMin: false),
            MakeSlot(Plot1, Title1, Value1, "命令位置", 2,
                s => s.CommandPosition, "0.###", fixedBool: false, keepZeroMin: true),
            MakeSlot(Plot2, Title2, Value2, "命令速度", 3,
                s => s.CommandVelocity, "0.###", fixedBool: false, keepZeroMin: true),
            MakeSlot(Plot3, Title3, Value3, "轴状态", 4,
                s => s.AxisState, "0.###", fixedBool: false, keepZeroMin: false)
        };

        foreach (var slot in _slots)
        {
            InitPlot(slot.Plot);
            slot.Value.Foreground = ThemeManager.GetBrush(slot.ColorKey);
        }

        HookUserViewInteraction();
        DataContextChanged += OnDataContextChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;

        // 数据可能 20~30 Hz 刷新，绘图限速到 10 Hz，避免高频重绘拖慢界面
        _refreshTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _refreshTimer.Tick += (_, _) =>
        {
            if (!_dirty)
            {
                return;
            }

            _dirty = false;
            RenderAll();
        };
        _refreshTimer.Start();
    }

    private static PlotSlot MakeSlot(WpfPlot plot, TextBlock title, TextBlock value, string name, int colorIndex,
        Func<CurveSample, double> selector, string format, bool fixedBool, bool keepZeroMin)
    {
        return new PlotSlot
        {
            Plot = plot,
            Title = title,
            Value = value,
            Name = name,
            ColorIndex = colorIndex,
            Selector = selector,
            Format = format,
            FixedBool = fixedBool,
            KeepZeroMin = keepZeroMin
        };
    }

    /// <summary>滚轮缩放或左键拖拽平移时，自动退出“自动跟随”，否则每 100ms 的自动设限会把用户缩放覆盖掉。</summary>
    private void HookUserViewInteraction()
    {
        PreviewMouseWheel += (_, _) => DisableAutoFollow();

        Point? dragStart = null;
        PreviewMouseLeftButtonDown += (_, e) => dragStart = e.GetPosition(this);
        PreviewMouseMove += (_, e) =>
        {
            if (dragStart is not Point start || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            Point now = e.GetPosition(this);
            if (Math.Abs(now.X - start.X) + Math.Abs(now.Y - start.Y) > 4)
            {
                DisableAutoFollow();
            }
        };
        PreviewMouseLeftButtonUp += (_, _) => dragStart = null;
    }

    private void DisableAutoFollow()
    {
        if (_vm is { AutoFollow: true } vm)
        {
            vm.AutoFollow = false;
            _dirty = true;
        }
    }

    private static void InitPlot(WpfPlot wpfPlot)
    {
        var plt = wpfPlot.Plot;
        ApplyPlotTheme(plt);
        plt.Grid.MajorLineWidth = 1;
        plt.Axes.FrameWidth(1);

        plt.Axes.Bottom.TickLabelStyle.FontSize = 10;
        plt.Axes.Left.TickLabelStyle.FontSize = 10;

        // 绘图区边距（X 轴范围由 SetLimits 精确控制）
        plt.Axes.SetLimits(-300, 0, 0, 1.2);
    }

    private static void ApplyPlotTheme(ScottPlot.Plot plt)
    {
        plt.FigureBackground.Color = ThemeManager.GetPlotColor("Brush.ChartBg");
        plt.DataBackground.Color = ThemeManager.GetPlotColor("Brush.ChartDataBg");
        plt.Grid.MajorLineColor = ThemeManager.GetPlotColor("Brush.ChartGrid");
        plt.Grid.MinorLineColor = ThemeManager.GetPlotColor("Brush.ChartGridMinor");
        plt.Axes.Color(ThemeManager.GetPlotColor("Brush.ChartAxis"));
        plt.Axes.FrameColor(ThemeManager.GetPlotColor("Brush.ChartFrame"));

        var tickColor = ThemeManager.GetPlotColor("Brush.Sub");
        plt.Axes.Bottom.TickLabelStyle.ForeColor = tickColor;
        plt.Axes.Left.TickLabelStyle.ForeColor = tickColor;
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => OnThemeChanged(sender, e)));
            return;
        }

        foreach (var slot in _slots)
        {
            ApplyPlotTheme(slot.Plot.Plot);
            slot.Value.Foreground = ThemeManager.GetBrush(slot.ColorKey);
        }

        _dirty = true;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
        {
            _vm.Updated -= OnCurveUpdated;
        }

        _vm = DataContext as CurveViewModel;
        if (_vm is not null)
        {
            _vm.Updated += OnCurveUpdated;
        }

        string axisTitle = _vm?.Title ?? "轴";
        foreach (var slot in _slots)
        {
            slot.Title.Text = $"{axisTitle} · {slot.Name}";
            slot.Value.Text = "当前 —";
            slot.Value.Foreground = ThemeManager.GetBrush(slot.ColorKey);
        }

        _dirty = true;
    }

    private void OnCurveUpdated()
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

    private const int MaxRenderPoints = 10000;

    private void RenderAll()
    {
        var vm = _vm;
        var samples = vm?.Snapshot() ?? Array.Empty<CurveSample>();
        int window = Math.Max(5, vm?.WindowSeconds ?? 300);
        DateTime? epoch = vm?.Epoch;
        double lastX = samples.Count > 0 && epoch.HasValue
            ? Math.Max(0, (samples[^1].Time - epoch.Value).TotalSeconds)
            : 0;
        bool autoFollow = _vm?.AutoFollow ?? true;

        foreach (var slot in _slots)
        {
            var plt = slot.Plot.Plot;
            if (slot.Current is not null)
            {
                plt.Remove(slot.Current);
                slot.Current = null;
            }

            // 时间轴从 0 秒开始按实际经过时间增长：未满 5 分钟显示 0 ~ 当前秒数，满 5 分钟后窗口向前滑动；
            // 手动缩放时只取当前可视时间范围，范围越小分辨率越高
            double viewLeft;
            double viewRight;
            if (autoFollow)
            {
                if (samples.Count > 0 && epoch.HasValue)
                {
                    viewLeft = lastX <= window ? 0 : lastX - window;
                    viewRight = lastX <= window ? Math.Max(5, lastX) : lastX;
                }
                else
                {
                    viewLeft = 0;
                    viewRight = window;
                }
            }
            else
            {
                var limits = plt.Axes.GetLimits();
                viewLeft = limits.Left;
                viewRight = limits.Right;
            }

            // 横轴刻度跟随当前可视范围，放大后自动给出更细的时间刻度
            var (tickPositions, tickLabels) = BuildTicks(viewLeft, viewRight);

            var points = new List<(double X, double Y)>(Math.Min(samples.Count, 2048));
            if (epoch.HasValue)
            {
                foreach (var sample in samples)
                {
                    double x = (sample.Time - epoch.Value).TotalSeconds;
                    if (x < viewLeft || x > viewRight)
                    {
                        continue;
                    }

                    double v = slot.Selector(sample);
                    if (double.IsNaN(v))
                    {
                        continue;
                    }

                    points.Add((x, v));
                }
            }

            double? latest = LastValidValue(samples, slot.Selector);
            slot.Value.Text = latest.HasValue
                ? $"当前 {latest.Value.ToString(slot.Format, CultureInfo.InvariantCulture)}"
                : "当前 —";
            slot.Value.Foreground = ThemeManager.GetBrush(slot.ColorKey);

            if (points.Count == 0)
            {
                if (autoFollow)
                {
                    plt.Axes.SetLimits(viewLeft, viewRight, 0, slot.FixedBool ? 1.2 : 1);
                }

                plt.Axes.Bottom.SetTicks(tickPositions, tickLabels);
                slot.Plot.Refresh();
                continue;
            }

            // 单张子图最多绘制 10000 个点：超出时按时间分桶保留每桶最小/最大值（峰值不丢）；
            // 放大到局部范围后可视点数减少，会自动恢复为原始采样点，细节更精确。
            var renderPoints = points.Count > MaxRenderPoints
                ? DecimateMinMax(points, MaxRenderPoints)
                : points;

            var xs = new double[renderPoints.Count];
            var ys = new double[renderPoints.Count];
            for (int i = 0; i < renderPoints.Count; i++)
            {
                xs[i] = renderPoints[i].X;
                ys[i] = renderPoints[i].Y;
            }

            var color = ThemeManager.GetPlotColor(slot.ColorKey);
            var scatter = plt.Add.Scatter(xs, ys, color);
            scatter.MarkerSize = 0;
            scatter.LineWidth = 1.8f;
            scatter.LegendText = string.Empty;
            slot.Current = scatter;

            if (!autoFollow)
            {
                // 手动查看模式：保留用户的缩放/平移范围，只更新曲线数据与刻度标签
                plt.Axes.Bottom.SetTicks(tickPositions, tickLabels);
                slot.Plot.Refresh();
                continue;
            }

            double min = points.Min(p => p.Y);
            double max = points.Max(p => p.Y);
            if (slot.FixedBool)
            {
                min = 0;
                max = 1.2;
            }
            else
            {
                if (Math.Abs(max - min) < 1e-9)
                {
                    double pad = Math.Max(1.0, Math.Abs(max) * 0.1);
                    min -= pad;
                    max += pad;
                }
                else
                {
                    double pad = (max - min) * 0.12;
                    min -= pad;
                    max += pad;
                }

                if (slot.KeepZeroMin && min > 0 && max <= 110)
                {
                    min = 0;
                }
            }

            plt.Axes.SetLimits(viewLeft, viewRight, min, max);
            plt.Axes.Bottom.SetTicks(tickPositions, tickLabels);
            slot.Plot.Refresh();
        }
    }

    private static (double[] Positions, string[] Labels) BuildTicks(double left, double right)
    {
        const int count = 6;
        var positions = new double[count];
        var labels = new string[count];
        double span = Math.Max(1e-6, right - left);
        string format = span >= 30 ? "0" : span >= 3 ? "0.0" : "0.00";

        for (int i = 0; i < count; i++)
        {
            double t = left + span * i / (count - 1);
            positions[i] = t;
            labels[i] = Math.Abs(t) < span / 10000
                ? "0s"
                : t.ToString(format, CultureInfo.InvariantCulture) + "s";
        }

        return (positions, labels);
    }

    private static double? LastValidValue(IReadOnlyList<CurveSample> samples, Func<CurveSample, double> selector)
    {
        for (int i = samples.Count - 1; i >= 0; i--)
        {
            double v = selector(samples[i]);
            if (!double.IsNaN(v))
            {
                return v;
            }
        }

        return null;
    }

    /// <summary>
    /// 峰值保留降采样：按 X 时间等分成桶，每桶保留最小值与最大值两个点（按时间先后排序），
    /// 输出点数不超过 maxPoints，且不会丢失尖峰/毛刺。
    /// </summary>
    private static List<(double X, double Y)> DecimateMinMax(List<(double X, double Y)> points, int maxPoints)
    {
        if (points.Count <= maxPoints || maxPoints < 4)
        {
            return points;
        }

        int bucketCount = Math.Max(1, (maxPoints - 1) / 2);
        double minX = points[0].X;
        double maxX = points[^1].X;
        double span = Math.Max(1e-9, maxX - minX);

        var result = new List<(double X, double Y)>(maxPoints);
        int index = 0;
        for (int bucket = 0; bucket < bucketCount && index < points.Count; bucket++)
        {
            double bucketEnd = minX + span * (bucket + 1) / bucketCount;
            int start = index;
            int minIdx = index;
            int maxIdx = index;

            while (index < points.Count && (bucket == bucketCount - 1 || points[index].X < bucketEnd))
            {
                if (points[index].Y < points[minIdx].Y)
                {
                    minIdx = index;
                }

                if (points[index].Y > points[maxIdx].Y)
                {
                    maxIdx = index;
                }

                index++;
            }

            if (index == start)
            {
                continue;
            }

            if (minIdx == maxIdx)
            {
                result.Add(points[minIdx]);
            }
            else if (minIdx < maxIdx)
            {
                result.Add(points[minIdx]);
                result.Add(points[maxIdx]);
            }
            else
            {
                result.Add(points[maxIdx]);
                result.Add(points[minIdx]);
            }
        }

        var last = points[^1];
        if (result.Count == 0 || result[^1].X != last.X || result[^1].Y != last.Y)
        {
            if (result.Count >= maxPoints)
            {
                result.RemoveAt(result.Count - 1);
            }

            result.Add(last);
        }

        return result;
    }
}