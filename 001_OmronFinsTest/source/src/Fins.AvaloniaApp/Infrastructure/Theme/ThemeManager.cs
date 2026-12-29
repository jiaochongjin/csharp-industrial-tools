using Avalonia;
using Avalonia.Media;

namespace Fins.AvaloniaApp.Infrastructure.Theme;

/// <summary>
/// Apple 官网卡片式风格的灰阶色板（深 / 浅两套），跨平台（Windows / Linux）通用。
/// 不使用纯黑 / 纯白，靠微弱灰度差区分窗口背景、卡片与内嵌条；主题切换时刷新全部资源并通知图表重绘。
/// </summary>
public static class ThemeManager
{
    private static readonly IReadOnlyDictionary<string, string> Dark = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#18181B",
        ["Brush.Panel"] = "#232327",
        ["Brush.Panel2"] = "#2C2C31",
        ["Brush.Input"] = "#1E1E22",
        ["Brush.Line"] = "#34343A",
        ["Brush.Text"] = "#F2F2F4",
        ["Brush.Sub"] = "#A1A1AA",
        ["Brush.Accent"] = "#0A84FF",
        ["Brush.AccentBorder"] = "#409CFF",
        ["Brush.Ok"] = "#30D158",
        ["Brush.Err"] = "#FF453A",
        ["Brush.Warn"] = "#FFD60A",
        ["Brush.Row"] = "#232327",
        ["Brush.RowAlt"] = "#27272B",
        ["Brush.GridLine"] = "#34343A",
        ["Brush.HeaderBg"] = "#2C2C31",
        ["Brush.RowSelected"] = "#1F3A5F",
        ["Brush.TabSelected"] = "#1F3A5F",
        ["Brush.TabSelectedText"] = "#FFFFFF",
        ["Brush.TabHover"] = "#2C2C31",
        ["Brush.LogHover"] = "#2C2C31",
        ["Brush.LogDebug"] = "#8E8E93",
        ["Brush.LogInfo"] = "#E5E5EA",
        ["Brush.LogWarn"] = "#FFD60A",
        ["Brush.LogError"] = "#FF6B61",
        ["Brush.LogHighlightBg"] = "#5C4A0A",
        ["Brush.LogHighlightFg"] = "#FFE45C",
        ["Brush.BadgeBg"] = "#2C2C31",
        ["Brush.FooterPath"] = "#8E8E93",
        ["Brush.ChartBg"] = "#1E1E22",
        ["Brush.ChartDataBg"] = "#232327",
        ["Brush.ChartGrid"] = "#34343A",
        ["Brush.ChartGridMinor"] = "#2A2A2F",
        ["Brush.ChartFrame"] = "#3E3E44",
        ["Brush.ChartAxis"] = "#3E3E44",
        ["Brush.Chart1"] = "#0A84FF",
        ["Brush.Chart2"] = "#FF9F0A",
        ["Brush.Chart3"] = "#30D158",
        ["Brush.Chart4"] = "#BF5AF2",
        ["Brush.Chart5"] = "#FF375F",
        ["Brush.BtnBg"] = "#2C2C31",
        ["Brush.BtnBorder"] = "#3E3E44",
        ["Brush.BtnText"] = "#F2F2F4",
        ["Brush.BtnHover"] = "#3A3A40",
        ["Brush.BtnHoverBorder"] = "#55555C",
        ["Brush.BtnPressed"] = "#1E1E22",
        ["Brush.BtnPressedBorder"] = "#34343A",
        ["Brush.BtnDisabledBg"] = "#232327",
        ["Brush.BtnDisabledBorder"] = "#303035",
        ["Brush.BtnDisabledText"] = "#7C7C84",
        ["Brush.AccentHover"] = "#409CFF",
        ["Brush.AccentHoverBorder"] = "#64B0FF",
        ["Brush.AccentPressed"] = "#0070E0",
        ["Brush.AccentPressedBorder"] = "#0062C4",
        ["Brush.AccentDisabledBg"] = "#1F3A5F",
        ["Brush.AccentDisabledBorder"] = "#274B78",
        ["Brush.AccentDisabledText"] = "#8AA6C8",
        ["Brush.SidebarBg"] = "#1F1F23",
        ["Brush.CardShadow"] = "#0A0A0C"
    };

    private static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F2F2F5",
        ["Brush.Panel"] = "#FAFAFC",
        ["Brush.Panel2"] = "#ECECF0",
        ["Brush.Input"] = "#F4F4F6",
        ["Brush.Line"] = "#DCDCE2",
        ["Brush.Text"] = "#1C1C1E",
        ["Brush.Sub"] = "#6B6B70",
        ["Brush.Accent"] = "#007AFF",
        ["Brush.AccentBorder"] = "#0066D6",
        ["Brush.Ok"] = "#34C759",
        ["Brush.Err"] = "#FF3B30",
        ["Brush.Warn"] = "#FF9500",
        ["Brush.Row"] = "#FAFAFC",
        ["Brush.RowAlt"] = "#F3F3F6",
        ["Brush.GridLine"] = "#E4E4E9",
        ["Brush.HeaderBg"] = "#ECECF0",
        ["Brush.RowSelected"] = "#D8E9FF",
        ["Brush.TabSelected"] = "#D8E9FF",
        ["Brush.TabSelectedText"] = "#0066D6",
        ["Brush.TabHover"] = "#ECECF0",
        ["Brush.LogHover"] = "#ECECF0",
        ["Brush.LogDebug"] = "#8E8E93",
        ["Brush.LogInfo"] = "#1C1C1E",
        ["Brush.LogWarn"] = "#B25000",
        ["Brush.LogError"] = "#D70015",
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        ["Brush.BadgeBg"] = "#ECECF0",
        ["Brush.FooterPath"] = "#8E8E93",
        ["Brush.ChartBg"] = "#F4F4F6",
        ["Brush.ChartDataBg"] = "#FAFAFC",
        ["Brush.ChartGrid"] = "#E4E4E9",
        ["Brush.ChartGridMinor"] = "#EEEEF2",
        ["Brush.ChartFrame"] = "#D1D1D6",
        ["Brush.ChartAxis"] = "#D1D1D6",
        ["Brush.Chart1"] = "#007AFF",
        ["Brush.Chart2"] = "#FF9500",
        ["Brush.Chart3"] = "#34C759",
        ["Brush.Chart4"] = "#AF52DE",
        ["Brush.Chart5"] = "#FF2D55",
        ["Brush.BtnBg"] = "#F5F5F7",
        ["Brush.BtnBorder"] = "#D1D1D6",
        ["Brush.BtnText"] = "#1C1C1E",
        ["Brush.BtnHover"] = "#FDFDFE",
        ["Brush.BtnHoverBorder"] = "#A0A0A8",
        ["Brush.BtnPressed"] = "#E5E5EA",
        ["Brush.BtnPressedBorder"] = "#B8B8C0",
        ["Brush.BtnDisabledBg"] = "#EFEFF2",
        ["Brush.BtnDisabledBorder"] = "#E2E2E7",
        ["Brush.BtnDisabledText"] = "#8E8E93",
        ["Brush.AccentHover"] = "#3395FF",
        ["Brush.AccentHoverBorder"] = "#5CA9FF",
        ["Brush.AccentPressed"] = "#0062CC",
        ["Brush.AccentPressedBorder"] = "#0055B3",
        ["Brush.AccentDisabledBg"] = "#D4E6FF",
        ["Brush.AccentDisabledBorder"] = "#BFD9FF",
        ["Brush.AccentDisabledText"] = "#7DA5D6",
        ["Brush.SidebarBg"] = "#EAEAF0",
        ["Brush.CardShadow"] = "#1C1C1E"
    };

    public static bool IsDark { get; private set; } = true;

    public static bool IsLight => !IsDark;

    /// <summary>主题切换完成事件（曲线控件收到后重绘并刷新图例颜色）。</summary>
    public static event EventHandler? ThemeChanged;

    public static void Apply(bool light)
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        foreach (var (key, hex) in light ? Light : Dark)
        {
            app.Resources[key] = new SolidColorBrush(Color.Parse(hex));
        }

        var errorColor = Color.Parse(light ? "#D70015" : "#FF6B61");
        app.Resources["Brush.LatestError"] = new SolidColorBrush(errorColor);
        app.Resources["Brush.LatestWarn"] = new SolidColorBrush(Color.Parse(light ? "#B25000" : "#FFD60A"));
        app.Resources["Brush.LatestInfo"] = new SolidColorBrush(Color.Parse(light ? "#1C1C1E" : "#E5E5EA"));
        app.Resources["Brush.LatestDebug"] = new SolidColorBrush(Color.Parse("#8E8E93"));

        IsDark = !light;
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static SolidColorBrush GetBrush(string key)
    {
        var app = Application.Current;
        if (app is not null && app.Resources.TryGetValue(key, out object? value) && value is SolidColorBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(Colors.Gray);
    }

    public static Color GetColor(string key) => GetBrush(key).Color;

    public static ScottPlot.Color GetPlotColor(string key)
    {
        Color c = GetColor(key);
        return new ScottPlot.Color(c.R, c.G, c.B, c.A);
    }
}