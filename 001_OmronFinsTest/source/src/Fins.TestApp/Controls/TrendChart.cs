using System.Collections.ObjectModel;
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
/// 实时曲线控件：基于开源库 ScottPlot 5（MIT）显示 4 张子图（定位按钮回读 / 位置 / 反馈速度 / 轴状态）。
/// 位置、反馈速度、轴状态支持多条曲线同图显示（命令位置 + 多路反馈位置、多路反馈速度、多路状态字），
/// 每张子图共用独立 Y 轴自动缩放，横轴为最近 5 分钟的相对秒数（0 = 起点）。
/// </summary>
public partial class TrendChart : UserControl
{
    private static readonly string[] SeriesColorKeys =
    {
        "Brush.Chart1", "Brush.Chart2", "Brush.Chart3", "Brush.Chart4", "Brush.Chart5"
    };

    private sealed class SeriesDefinition
    {
        public required string Label { get; init; }
        public required string ColorKey { get; init; }
        public required Func<CurveSample, double> Selector { get; init; }
        public string Format { get; init; } = "0.###";
    }

    private sealed class LegendItem : ObservableObject
    {
        private string _valueText = "—";
        private Brush _brush;

        public LegendItem(string label, string colorKey)
        {
            Label = label;
            ColorKey = colorKey;
            _brush = ThemeManager.GetBrush(colorKey);
        }

        public string Label { get; }

        public string ColorKey { get; }

        public string ValueText
        {
            get => _valueText;
            set => SetProperty(ref _valueText, value);
        }

        public Brush Brush
        {
            get => _brush;
            set => SetProperty(ref _brush, value);
        }
    }

    private sealed class PlotSlot
    {
        public required WpfPlot Plot { get; init; }
        public required TextBlock Title { get; init; }
        public required ItemsControl Legend { get; init; }
        public required string Name { get; init; }
        public bool FixedBool { get; init; }
        public bool KeepZeroMin { get; init; }
        public ObservableCollection<SeriesDefinition> Series { get; } = new();
        public ObservableCollection<LegendItem> LegendItems { get; } = new();
        public List<ScottPlot.Plottables.Scatter> Current { get; } = new();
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
            new PlotSlot
            {
                Plot = Plot0, Title = Title0, Legend = Legend0, Name = "定位按钮（回读）",
                FixedBool = true, KeepZeroMin = false
            },
            new PlotSlot
            {
                Plot = Plot1, Title = Title1, Legend = Legend1, Name = "位置",
                FixedBool = false, KeepZeroMin = true
            },
            new PlotSlot
            {
                Plot = Plot2, Title = Title2, Legend = Legend2, Name = "反馈速度",
                FixedBool = false, KeepZeroMin = true
            },
            new PlotSlot
            {
                Plot = Plot3, Title = Title3, Legend = Legend3, Name = "轴状态",
                FixedBool = false, KeepZeroMin = true
            }
        };

        foreach (var slot in _slots)
        {
            InitPlot(slot.Plot);
            slot.Legend.ItemsSource = slot.LegendItems;
        }

        ConfigureSlotsForAxis(null);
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
            foreach (var item in slot.LegendItems)
            {
                item.Brush = ThemeManager.GetBrush(item.ColorKey);
            }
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

        ConfigureSlotsForAxis(_vm);
        _dirty = true;
    }

    /// <summary>按当前轴（A 轴 3 路 / B 轴 4 路）重建各子图的曲线系列与图例。</summary>
    private void ConfigureSlotsForAxis(CurveViewModel? vm)
    {
        string axisTitle = vm?.Title ?? "轴";
        int channels = Math.Max(1, vm?.ChannelCount ?? 1);

        foreach (var slot in _slots)
        {
            slot.Title.Text = $"{axisTitle} · {slot.Name}";
            slot.Series.Clear();
            foreach (var definition in BuildSeries(slot.Name, channels))
            {
                slot.Series.Add(definition);
            }

            slot.LegendItems.Clear();
            foreach (var definition in slot.Series)
            {
                slot.LegendItems.Add(new LegendItem(definition.Label, definition.ColorKey));
            }
        }
    }

    private static List<SeriesDefinition> BuildSeries(string slotName, int channels)
    {
        var list = new List<SeriesDefinition>();
        switch (slotName)
        {
            case "定位按钮（回读）":
                list.Add(new SeriesDefinition
                {
                    Label = "回读",
                    ColorKey = ColorKeyAt(0),
                    Selector = s => s.MoveButton,
                    Format = "0"
                });
                break;

            case "位置":
                // 命令位置 + 各反馈位置同图显示（A 轴 1+3 条，B 轴 1+4 条）
                list.Add(new SeriesDefinition
                {
                    Label = "命令位置",
                    ColorKey = ColorKeyAt(0),
                    Selector = s => s.CommandPosition
                });
                for (int i = 0; i < channels; i++)
                {
                    int index = i;
                    list.Add(new SeriesDefinition
                    {
                        Label = $"反馈位置[{index}]",
                        ColorKey = ColorKeyAt(i + 1),
                        Selector = s => ValueAt(s.FeedbackPosition, index)
                    });
                }
                break;

            case "反馈速度":
                for (int i = 0; i < channels; i++)
                {
                    int index = i;
                    list.Add(new SeriesDefinition
                    {
                        Label = $"反馈速度[{index}]",
                        ColorKey = ColorKeyAt(i),
                        Selector = s => ValueAt(s.FeedbackVelocity, index)
                    });
                }
                break;

            case "轴状态":
                for (int i = 0; i < channels; i++)
                {
                    int index = i;
                    list.Add(new SeriesDefinition
                    {
                        Label = $"状态字[{index}]",
                        ColorKey = ColorKeyAt(i),
                        Selector = s => ValueAt(s.AxisState, index),
                        Format = "0"
                    });
                }
                break;
        }

        return list;
    }

    private static string ColorKeyAt(int index) => SeriesColorKeys[Math.Abs(index) % SeriesColorKeys.Length];

    private static double ValueAt(double[] values, int index) =>
        index >= 0 && index < values.Length ? values[index] : double.NaN;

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
            foreach (var scatter in slot.Current)
            {
                plt.Remove(scatter);
            }

            slot.Current.Clear();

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

            bool hasAnyPoints = false;
            double dataMin = double.PositiveInfinity;
            double dataMax = double.NegativeInfinity;
            int seriesCount = Math.Max(1, slot.Series.Count);
            int perSeriesMaxPoints = Math.Max(2000, MaxRenderPoints / seriesCount);

            for (int si = 0; si < slot.Series.Count; si++)
            {
                var definition = slot.Series[si];
                var points = CollectPoints(samples, epoch, definition.Selector, viewLeft, viewRight);
                double? latest = LastValidValue(samples, definition.Selector);
                if (si < slot.LegendItems.Count)
                {
                    slot.LegendItems[si].ValueText = latest.HasValue
                        ? latest.Value.ToString(definition.Format, CultureInfo.InvariantCulture)
                        : "—";
                }

                if (points.Count == 0)
                {
                    continue;
                }

                hasAnyPoints = true;
                foreach (var point in points)
                {
                    if (point.Y < dataMin)
                    {
                        dataMin = point.Y;
                    }

                    if (point.Y > dataMax)
                    {
                        dataMax = point.Y;
                    }
                }

                // 单张子图总绘制点数控制在约 10000 个：超出时每路按时间分桶保留最小/最大值（峰值不丢）；
                // 放大到局部范围后可视点数减少，会自动恢复为原始采样点，细节更精确。
                var renderPoints = points.Count > perSeriesMaxPoints
                    ? DecimateMinMax(points, perSeriesMaxPoints)
                    : points;

                var xs = new double[renderPoints.Count];
                var ys = new double[renderPoints.Count];
                for (int i = 0; i < renderPoints.Count; i++)
                {
                    xs[i] = renderPoints[i].X;
                    ys[i] = renderPoints[i].Y;
                }

                var color = ThemeManager.GetPlotColor(definition.ColorKey);
                var scatter = plt.Add.Scatter(xs, ys, color);
                scatter.MarkerSize = 0;
                scatter.LineWidth = 1.8f;
                scatter.LegendText = string.Empty;
                slot.Current.Add(scatter);
            }

            if (!hasAnyPoints)
            {
                if (autoFollow)
                {
                    plt.Axes.SetLimits(viewLeft, viewRight, 0, slot.FixedBool ? 1.2 : 1);
                }

                plt.Axes.Bottom.SetTicks(tickPositions, tickLabels);
                slot.Plot.Refresh();
                continue;
            }

            if (!autoFollow)
            {
                // 手动查看模式：保留用户的缩放/平移范围，只更新曲线数据与刻度标签
                plt.Axes.Bottom.SetTicks(tickPositions, tickLabels);
                slot.Plot.Refresh();
                continue;
            }

            double min = dataMin;
            double max = dataMax;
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

    private static List<(double X, double Y)> CollectPoints(
        IReadOnlyList<CurveSample> samples,
        DateTime? epoch,
        Func<CurveSample, double> selector,
        double viewLeft,
        double viewRight)
    {
        var points = new List<(double X, double Y)>(Math.Min(samples.Count, 2048));
        if (!epoch.HasValue)
        {
            return points;
        }

        foreach (var sample in samples)
        {
            double x = (sample.Time - epoch.Value).TotalSeconds;
            if (x < viewLeft || x > viewRight)
            {
                continue;
            }

            double v = selector(sample);
            if (double.IsNaN(v))
            {
                continue;
            }

            points.Add((x, v));
        }

        return points;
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