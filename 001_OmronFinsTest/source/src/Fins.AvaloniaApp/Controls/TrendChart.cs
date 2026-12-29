using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Fins.AvaloniaApp.Infrastructure;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.ViewModels;
using ScottPlot.Avalonia;

namespace Fins.AvaloniaApp.Controls;

/// <summary>
/// 实时曲线控件（跨平台 Avalonia 版）：基于开源库 ScottPlot 5（MIT）显示 4 张子图
/// （定位按钮回读 / 位置 / 反馈速度 / 轴状态），位置、反馈速度、轴状态支持多路同图显示。
/// 每张子图独立 Y 轴自动缩放，横轴为最近 5 分钟的相对秒数（0 = 起点）。
/// </summary>
public sealed class TrendChart : UserControl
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

    private sealed class LegendRow
    {
        public required string Label { get; init; }
        public required string ColorKey { get; init; }
        public required TextBlock ValueText { get; init; }
        public required Ellipse Dot { get; init; }
        public required TextBlock LabelText { get; init; }
    }

    private sealed class PlotSlot
    {
        public required AvaPlot Plot { get; init; }
        public required TextBlock Title { get; init; }
        public required WrapPanel Legend { get; init; }
        public required Border Tile { get; init; }
        public required string Name { get; init; }
        public bool FixedBool { get; init; }
        public bool KeepZeroMin { get; init; }
        public List<SeriesDefinition> Series { get; } = new();
        public List<LegendRow> LegendItems { get; } = new();
        public List<ScottPlot.Plottables.Scatter> Current { get; } = new();
    }

    private readonly PlotSlot[] _slots;
    private readonly DispatcherTimer _refreshTimer;
    private CurveViewModel? _vm;
    private bool _dirty = true;
    private Point? _dragStart;
    private bool _hooked;

    public TrendChart()
    {
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("*,*"),
            Margin = new Thickness(0)
        };

        _slots = new[]
        {
            CreateSlot("定位按钮（回读）", "定位按钮（回读）", fixedBool: true, keepZeroMin: false, row: 0, col: 0, root),
            CreateSlot("位置", "位置", fixedBool: false, keepZeroMin: true, row: 0, col: 1, root),
            CreateSlot("反馈速度", "反馈速度", fixedBool: false, keepZeroMin: true, row: 1, col: 0, root),
            CreateSlot("轴状态", "轴状态", fixedBool: false, keepZeroMin: true, row: 1, col: 1, root)
        };

        // 格间留 10px
        for (int i = 0; i < _slots.Length; i++)
        {
            Border tile = _slots[i].Tile;
            tile.Margin = i switch
            {
                0 => new Thickness(0, 0, 5, 5),
                1 => new Thickness(5, 0, 0, 5),
                2 => new Thickness(0, 5, 5, 0),
                _ => new Thickness(5, 5, 0, 0)
            };
        }

        Content = root;

        // 数据可能 20~30 Hz 刷新，绘图限速到 10 Hz，避免高频重绘拖慢界面
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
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

        ConfigureSlotsForAxis(null);
        HookMouseEvents();
        DataContextChanged += (_, _) => OnDataContextChanged();
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            ThemeManager.ThemeChanged += OnThemeChanged;
            if (!_refreshTimer.IsEnabled)
            {
                _refreshTimer.Start();
            }

            _dirty = true;
        };
        DetachedFromVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            _refreshTimer.Stop();
        };
    }

    private PlotSlot CreateSlot(string name, string initialTitle, bool fixedBool, bool keepZeroMin, int row, int col, Grid root)
    {
        var title = new TextBlock
        {
            Text = initialTitle,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(2, 0, 0, 4)
        };
        var legend = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        var plot = new AvaPlot
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = 120
        };

        var inner = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*")
        };
        inner.Children.Add(title);
        Grid.SetRow(legend, 1);
        inner.Children.Add(legend);
        Grid.SetRow(plot, 2);
        inner.Children.Add(plot);

        var tile = new Border { Child = inner };
        tile.Classes.Add("chartTile");
        Grid.SetRow(tile, row);
        Grid.SetColumn(tile, col);
        root.Children.Add(tile);

        InitPlot(plot);

        return new PlotSlot
        {
            Plot = plot,
            Title = title,
            Legend = legend,
            Tile = tile,
            Name = name,
            FixedBool = fixedBool,
            KeepZeroMin = keepZeroMin
        };
    }

    private void HookMouseEvents()
    {
        if (_hooked)
        {
            return;
        }

        _hooked = true;
        AddHandler(PointerWheelChangedEvent, (_, _) => DisableAutoFollow(), RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                _dragStart = e.GetPosition(this);
            }
        }, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (_dragStart is not Point start || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            Point now = e.GetPosition(this);
            if (Math.Abs(now.X - start.X) + Math.Abs(now.Y - start.Y) > 4)
            {
                DisableAutoFollow();
            }
        }, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, (_, _) => _dragStart = null, RoutingStrategies.Tunnel);
    }

    private void DisableAutoFollow()
    {
        if (_vm is { AutoFollow: true } vm)
        {
            vm.AutoFollow = false;
            _dirty = true;
        }
    }

    private static void InitPlot(AvaPlot plot)
    {
        var plt = plot.Plot;
        ApplyPlotTheme(plt);
        plt.Grid.MajorLineWidth = 1;
        plt.Axes.FrameWidth(1);

        plt.Axes.Bottom.TickLabelStyle.FontSize = 10;
        plt.Axes.Left.TickLabelStyle.FontSize = 10;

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
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnThemeChanged(sender, e));
            return;
        }

        foreach (var slot in _slots)
        {
            ApplyPlotTheme(slot.Plot.Plot);
            slot.Title.Foreground = ThemeManager.GetBrush("Brush.Text");
            foreach (var item in slot.LegendItems)
            {
                item.Dot.Fill = ThemeManager.GetBrush(item.ColorKey);
                item.LabelText.Foreground = ThemeManager.GetBrush("Brush.Sub");
                item.ValueText.Foreground = ThemeManager.GetBrush("Brush.Text");
            }
        }

        _dirty = true;
    }

    private void OnDataContextChanged()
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
        RenderAll();
    }

    private void ConfigureSlotsForAxis(CurveViewModel? vm)
    {
        string axisTitle = vm?.Title ?? "轴";
        int channels = Math.Max(1, vm?.ChannelCount ?? 1);

        foreach (var slot in _slots)
        {
            slot.Title.Text = $"{axisTitle} · {slot.Name}";
            slot.Title.Foreground = ThemeManager.GetBrush("Brush.Text");
            slot.Series.Clear();
            slot.Series.AddRange(BuildSeries(slot.Name, channels));

            slot.Legend.Children.Clear();
            slot.LegendItems.Clear();
            foreach (var definition in slot.Series)
            {
                var dot = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Margin = new Thickness(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Fill = ThemeManager.GetBrush(definition.ColorKey)
                };
                var label = new TextBlock
                {
                    Text = definition.Label,
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ThemeManager.GetBrush("Brush.Sub")
                };
                var value = new TextBlock
                {
                    Text = "—",
                    FontSize = 11,
                    FontWeight = FontWeight.SemiBold,
                    Margin = new Thickness(0, 0, 12, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ThemeManager.GetBrush("Brush.Text")
                };
                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 0, 2)
                };
                row.Children.Add(dot);
                row.Children.Add(label);
                row.Children.Add(value);
                slot.Legend.Children.Add(row);
                slot.LegendItems.Add(new LegendRow
                {
                    Label = definition.Label,
                    ColorKey = definition.ColorKey,
                    ValueText = value,
                    LabelText = label,
                    Dot = dot
                });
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
        if (Dispatcher.UIThread.CheckAccess())
        {
            _dirty = true;
        }
        else
        {
            Dispatcher.UIThread.Post(() => _dirty = true);
        }
    }

    private const int MaxRenderPoints = 10000;

    private void RenderAll()
    {
        var vm = _vm;
        if (vm is null)
        {
            return;
        }

        var samples = vm.Snapshot();
        int window = Math.Max(5, vm.WindowSeconds);
        DateTime? epoch = vm.Epoch;
        double lastX = samples.Count > 0 && epoch.HasValue
            ? Math.Max(0, (samples[^1].Time - epoch.Value).TotalSeconds)
            : 0;
        bool autoFollow = vm.AutoFollow;

        foreach (var slot in _slots)
        {
            var plt = slot.Plot.Plot;
            foreach (var scatter in slot.Current)
            {
                plt.Remove(scatter);
            }

            slot.Current.Clear();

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
                    slot.LegendItems[si].ValueText.Text = latest.HasValue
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