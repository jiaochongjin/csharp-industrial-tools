using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ScottPlot;

namespace SinsegyeRteManager.Views.Controls;

/// <summary>ScottPlot 5 图表公共样式：从应用画刷读取颜色，深 / 浅主题切换时由控件重新应用。</summary>
internal static class PerformanceChartHelper
{
    public static ScottPlot.Color GetColor(string resourceKey)
    {
        if (Application.Current?.TryFindResource(resourceKey) is SolidColorBrush brush)
        {
            // 只传 #RRGGBB，避免 8 位 ARGB 字符串被 ScottPlot 当作 RRGGBBAA 解析导致偏色
            return ScottPlot.Color.FromHex($"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}");
        }

        return ScottPlot.Color.FromHex("#808080");
    }

    public static void ApplyTheme(Plot plt)
    {
        plt.FigureBackground.Color = GetColor("Brush.ChartBg");
        plt.DataBackground.Color = GetColor("Brush.ChartDataBg");
        plt.Grid.MajorLineColor = GetColor("Brush.ChartGrid");
        plt.Grid.MinorLineColor = GetColor("Brush.ChartGridMinor");
        plt.Axes.Color(GetColor("Brush.ChartAxis"));
        plt.Axes.FrameColor(GetColor("Brush.ChartFrame"));

        ScottPlot.Color tickColor = GetColor("Brush.Sub");
        plt.Axes.Bottom.TickLabelStyle.ForeColor = tickColor;
        plt.Axes.Left.TickLabelStyle.ForeColor = tickColor;
        plt.Axes.Bottom.TickLabelStyle.FontSize = 10;
        plt.Axes.Left.TickLabelStyle.FontSize = 10;

        plt.Grid.MajorLineWidth = 1;
        plt.Axes.FrameWidth(1);
    }

    public static void InitPlot(Plot plt, double windowSeconds)
    {
        ApplyTheme(plt);
        UpdateAxes(plt, 0, windowSeconds, 6);
    }

    /// <summary>固定纵轴 0~100%，横轴为最近窗口的相对秒数；bottomPadding 为底部留白（百分点），让 0% 曲线不贴框线。</summary>
    public static void UpdateAxes(Plot plt, double left, double right, int tickCount, double bottomPadding = 0)
    {
        plt.Axes.SetLimits(left, right, -Math.Max(0, bottomPadding), 100);
        plt.Axes.Left.SetTicks(
            new[] { 0d, 20d, 40d, 60d, 80d, 100d },
            new[] { "0", "20", "40", "60", "80", "100" });

        int count = Math.Max(2, tickCount);
        double span = Math.Max(1e-6, right - left);
        var positions = new double[count];
        var labels = new string[count];
        for (int i = 0; i < count; i++)
        {
            double pos = left + span * i / (count - 1);
            positions[i] = pos;
            labels[i] = span >= 30
                ? pos.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "s"
                : pos.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s";
        }

        plt.Axes.Bottom.SetTicks(positions, labels);
    }
}

/// <summary>多个实时曲线控件共用的重绘节拍，避免每个核心各建一个 DispatcherTimer。</summary>
internal static class ChartRenderClock
{
    private static readonly DispatcherTimer Timer;

    static ChartRenderClock()
    {
        Timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };
        Timer.Tick += (_, _) => Tick?.Invoke();
    }

    public static event Action? Tick;

    public static void EnsureRunning()
    {
        if (!Timer.IsEnabled)
        {
            Timer.Start();
        }
    }
}