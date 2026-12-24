using System.Windows;
using System.Windows.Media;
using Fins.TestApp.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Infrastructure;

/// <summary>
/// 主题调色板与应用门面：调用 WPF-UI 主题管理器切换控件库主题，
/// 同时替换本程序自定义的 Brush.* 画刷资源（界面使用 DynamicResource 引用，切换后立即生效）。
/// 支持深色 / 浅色 / 跟随系统；系统主题监听由 <see cref="ThemeService"/> 负责挂到窗口。
/// </summary>
public static class ThemeManager
{
    private static readonly Dictionary<string, string> DarkPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#14171C",
        ["Brush.Panel"] = "#1E232B",
        ["Brush.Panel2"] = "#2A313D",
        ["Brush.Input"] = "#181D24",
        ["Brush.Line"] = "#2D3541",
        ["Brush.Text"] = "#E8ECF2",
        ["Brush.Sub"] = "#97A2B2",
        ["Brush.Accent"] = "#3D7DF6",
        ["Brush.AccentBorder"] = "#5C93FF",
        ["Brush.Ok"] = "#31C46B",
        ["Brush.Err"] = "#E5534B",
        ["Brush.Warn"] = "#F2C14E",
        ["Brush.Row"] = "#1B2028",
        ["Brush.RowAlt"] = "#212832",
        ["Brush.GridLine"] = "#2A323D",
        ["Brush.HeaderBg"] = "#252C37",
        ["Brush.RowSelected"] = "#2D4166",
        ["Brush.TabSelected"] = "#26334A",
        ["Brush.TabSelectedText"] = "#FFFFFF",
        ["Brush.TabHover"] = "#1B2230",
        ["Brush.LogHover"] = "#242B35",
        ["Brush.LogDebug"] = "#7C8798",
        ["Brush.LogInfo"] = "#DCE3EE",
        ["Brush.LogWarn"] = "#F2C14E",
        ["Brush.LogError"] = "#FF6B63",
        ["Brush.BadgeBg"] = "#2A313C",
        ["Brush.FooterPath"] = "#6C7686",
        ["Brush.ChartBg"] = "#141920",
        ["Brush.ChartDataBg"] = "#1A1F26",
        ["Brush.ChartGrid"] = "#2A3340",
        ["Brush.ChartGridMinor"] = "#1F2732",
        ["Brush.ChartFrame"] = "#333A45",
        ["Brush.ChartAxis"] = "#333A45",
        ["Brush.Chart1"] = "#4FC1FF",
        ["Brush.Chart2"] = "#F97316",
        ["Brush.Chart3"] = "#22C55E",
        ["Brush.Chart4"] = "#C084FC",
        ["Brush.BtnBg"] = "#262C36",
        ["Brush.BtnBorder"] = "#394250",
        ["Brush.BtnText"] = "#E8ECF2",
        ["Brush.BtnHover"] = "#3A4555",
        ["Brush.BtnHoverBorder"] = "#56687F",
        ["Brush.BtnPressed"] = "#13171D",
        ["Brush.BtnPressedBorder"] = "#262D38",
        ["Brush.BtnDisabledBg"] = "#1E232A",
        ["Brush.BtnDisabledBorder"] = "#2A303A",
        ["Brush.BtnDisabledText"] = "#6F7A8A",
        ["Brush.AccentHover"] = "#5C96FF",
        ["Brush.AccentHoverBorder"] = "#7AABFF",
        ["Brush.AccentPressed"] = "#2B63D9",
        ["Brush.AccentPressedBorder"] = "#2153BD",
        ["Brush.AccentDisabledBg"] = "#2B3B57",
        ["Brush.AccentDisabledBorder"] = "#334766",
        ["Brush.AccentDisabledText"] = "#8FA3C4"
    };

    private static readonly Dictionary<string, string> LightPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F3F4F6",
        ["Brush.Panel"] = "#FFFFFF",
        ["Brush.Panel2"] = "#E9EDF3",
        ["Brush.Input"] = "#FFFFFF",
        ["Brush.Line"] = "#D9DEE6",
        ["Brush.Text"] = "#1B2028",
        ["Brush.Sub"] = "#5F6B7A",
        ["Brush.Accent"] = "#2563EB",
        ["Brush.AccentBorder"] = "#1D4ED8",
        ["Brush.Ok"] = "#16A34A",
        ["Brush.Err"] = "#DC2626",
        ["Brush.Warn"] = "#D97706",
        ["Brush.Row"] = "#FFFFFF",
        ["Brush.RowAlt"] = "#F7F8FA",
        ["Brush.GridLine"] = "#E5E9EF",
        ["Brush.HeaderBg"] = "#EEF1F6",
        ["Brush.RowSelected"] = "#D6E4FF",
        ["Brush.TabSelected"] = "#DBEAFE",
        ["Brush.TabSelectedText"] = "#1D4ED8",
        ["Brush.TabHover"] = "#E9EEF6",
        ["Brush.LogHover"] = "#EEF2F8",
        ["Brush.LogDebug"] = "#7A8594",
        ["Brush.LogInfo"] = "#1B2028",
        ["Brush.LogWarn"] = "#B45309",
        ["Brush.LogError"] = "#DC2626",
        ["Brush.BadgeBg"] = "#E8EDF4",
        ["Brush.FooterPath"] = "#7A8594",
        ["Brush.ChartBg"] = "#FFFFFF",
        ["Brush.ChartDataBg"] = "#FAFBFD",
        ["Brush.ChartGrid"] = "#E3E7EE",
        ["Brush.ChartGridMinor"] = "#F0F2F5",
        ["Brush.ChartFrame"] = "#D0D7E2",
        ["Brush.ChartAxis"] = "#D0D7E2",
        ["Brush.Chart1"] = "#2563EB",
        ["Brush.Chart2"] = "#D97706",
        ["Brush.Chart3"] = "#16A34A",
        ["Brush.Chart4"] = "#7C3AED",
        ["Brush.BtnBg"] = "#F8FAFD",
        ["Brush.BtnBorder"] = "#CFD6E0",
        ["Brush.BtnText"] = "#1B2028",
        ["Brush.BtnHover"] = "#FFFFFF",
        ["Brush.BtnHoverBorder"] = "#9DB9E0",
        ["Brush.BtnPressed"] = "#D3DFF0",
        ["Brush.BtnPressedBorder"] = "#9EB3CF",
        ["Brush.BtnDisabledBg"] = "#F3F5F8",
        ["Brush.BtnDisabledBorder"] = "#E3E8EF",
        ["Brush.BtnDisabledText"] = "#8A94A3",
        ["Brush.AccentHover"] = "#4F8DF7",
        ["Brush.AccentHoverBorder"] = "#6EA6FF",
        ["Brush.AccentPressed"] = "#1D4ED8",
        ["Brush.AccentPressedBorder"] = "#1A45C0",
        ["Brush.AccentDisabledBg"] = "#DCE6F7",
        ["Brush.AccentDisabledBorder"] = "#CBD9F0",
        ["Brush.AccentDisabledText"] = "#7D93B5"
    };

    public static bool IsLight { get; private set; }

    public static event EventHandler? ThemeChanged;

    /// <summary>按三模式应用主题；跟随系统时解析当前系统深浅色。</summary>
    public static void Apply(AppThemeMode mode)
    {
        bool light = ResolveIsLight(mode);
        ApplyResolved(light);
    }

    /// <summary>兼容旧调用：直接按深色/浅色应用。</summary>
    public static void Apply(bool light)
    {
        ApplyResolved(light);
    }

    /// <summary>解析跟随系统模式对应的实际深浅色。</summary>
    public static bool ResolveIsLight(AppThemeMode mode)
    {
        if (mode == AppThemeMode.Light)
        {
            return true;
        }

        if (mode == AppThemeMode.Dark)
        {
            return false;
        }

        SystemTheme system = ApplicationThemeManager.GetSystemTheme();
        return system == SystemTheme.Light;
    }

    private static void ApplyResolved(bool light)
    {
        IsLight = light;

        ApplicationThemeManager.Apply(
            light ? ApplicationTheme.Light : ApplicationTheme.Dark,
            WindowBackdropType.Mica,
            true);

        ApplyPaletteBrushes(light ? LightPalette : DarkPalette);

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string GetHex(string key)
    {
        var palette = IsLight ? LightPalette : DarkPalette;
        return palette.TryGetValue(key, out string? hex) ? hex : "#808080";
    }

    public static Color GetColor(string key) =>
        (Color)ColorConverter.ConvertFromString(GetHex(key))!;

    public static SolidColorBrush GetBrush(string key)
    {
        var brush = new SolidColorBrush(GetColor(key));
        brush.Freeze();
        return brush;
    }

    /// <summary>供 ScottPlot 使用的颜色（ScottPlot.Color.FromHex 使用 6 位 RRGGBB）。</summary>
    public static ScottPlot.Color GetPlotColor(string key) =>
        ScottPlot.Color.FromHex(GetHex(key));

    private static void ApplyPaletteBrushes(Dictionary<string, string> palette)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        foreach (var (key, hex) in palette)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
