using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using System.Windows;
using System.Windows.Media;

namespace Tools.Wpf.Common.Themes;

/// <summary>
/// 四款工业上位工具共用的主题色板（深 / 浅两套，含日志关键字高亮配色）。
/// 界面通过 DynamicResource 引用 Brush.* 资源，主题切换时统一替换即可立即生效。
/// </summary>
public static class CommonThemePalette
{
    private static readonly IReadOnlyDictionary<string, string> DarkPalette = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#14171C",
        ["Brush.Panel"] = "#1E232B",
        ["Brush.Panel2"] = "#2A313D",
        ["Brush.Input"] = "#181D24",
        ["Brush.Line"] = "#2D3541",
        ["Brush.Text"] = "#E8ECF2",
        ["Brush.Sub"] = "#97A2B2",
        ["Brush.Accent"] = "#2997FF",
        ["Brush.AccentBorder"] = "#2997FF",
        ["Brush.Ok"] = "#31C46B",
        ["Brush.Err"] = "#E5534B",
        ["Brush.Warn"] = "#F2C14E",
        ["Brush.Row"] = "#1D1D1F",
        ["Brush.RowAlt"] = "#212832",
        ["Brush.GridLine"] = "#2A323D",
        ["Brush.HeaderBg"] = "#252C37",
        ["Brush.RowSelected"] = "#2D4166",
        ["Brush.TabSelected"] = "#1F3A5F",
        ["Brush.TabSelectedText"] = "#FFFFFF",
        ["Brush.TabHover"] = "#2E2E35",
        ["Brush.LogHover"] = "#242B35",
        ["Brush.LogDebug"] = "#7C8798",
        ["Brush.LogInfo"] = "#DCE3EE",
        ["Brush.LogWarn"] = "#F2C14E",
        ["Brush.LogError"] = "#FF6B63",
        // 日志关键字命中：暗黄底 + 亮黄字
        ["Brush.LogHighlightBg"] = "#5C4A0A",
        ["Brush.LogHighlightFg"] = "#FFE45C",
        // 侧边栏搜索命中：深青蓝底 + 亮青字（与日志黄色高亮区分）
        ["Brush.NavSearchHighlightBg"] = "#17506B",
        ["Brush.NavSearchHighlightFg"] = "#9DEBFF",
        ["Brush.BadgeBg"] = "#2A313C",
        ["Brush.FooterPath"] = "#6C7686",
        ["Brush.ChartBg"] = "#1C1C21",
        ["Brush.ChartDataBg"] = "#232328",
        ["Brush.ChartGrid"] = "#3F3F4A",
        ["Brush.ChartGridMinor"] = "#2E2E35",
        ["Brush.ChartFrame"] = "#464651",
        ["Brush.ChartAxis"] = "#464651",
        ["Brush.Chart1"] = "#2997FF",
        ["Brush.Chart2"] = "#F97316",
        ["Brush.Chart3"] = "#22C55E",
        ["Brush.Chart4"] = "#C084FC",
        ["Brush.Chart5"] = "#F472B6",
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
        ["Brush.AccentHover"] = "#0071E3",
        ["Brush.AccentHoverBorder"] = "#2997FF",
        ["Brush.AccentPressed"] = "#0052AD",
        ["Brush.AccentPressedBorder"] = "#0052AD",
        ["Brush.AccentDisabledBg"] = "#2B3B57",
        ["Brush.AccentDisabledBorder"] = "#334766",
        ["Brush.AccentDisabledText"] = "#8FA3C4",
        ["Brush.DangerBg"] = "#3A2427",
        ["Brush.DangerBorder"] = "#7E3F45",
        ["Brush.DangerText"] = "#FF9A92",
        ["Brush.DangerHover"] = "#4A2E33",
        ["Brush.DangerHoverBorder"] = "#9A535D",
        ["Brush.DangerPressed"] = "#2A191B",
        ["Brush.DangerPressedBorder"] = "#5E3036",
        ["Brush.DangerDisabledBg"] = "#2A2224",
        ["Brush.DangerDisabledBorder"] = "#35292B",
        ["Brush.DangerDisabledText"] = "#9A8A8C"
    };

    private static readonly IReadOnlyDictionary<string, string> LightPalette = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F5F5F7",
        ["Brush.Panel"] = "#FFFFFF",
        ["Brush.Panel2"] = "#F5F5F7",
        ["Brush.Input"] = "#FFFFFF",
        ["Brush.Line"] = "#E0E0E0",
        ["Brush.Text"] = "#1D1D1F",
        ["Brush.Sub"] = "#6E6E73",
        ["Brush.Accent"] = "#0066CC",
        ["Brush.AccentBorder"] = "#0066CC",
        ["Brush.Ok"] = "#16A34A",
        ["Brush.Err"] = "#DC2626",
        ["Brush.Warn"] = "#D97706",
        ["Brush.Row"] = "#FFFFFF",
        ["Brush.RowAlt"] = "#F7F8FA",
        ["Brush.GridLine"] = "#E5E9EF",
        ["Brush.HeaderBg"] = "#EEF1F6",
        ["Brush.RowSelected"] = "#D6E8FF",
        ["Brush.TabSelected"] = "#D6E8FF",
        ["Brush.TabSelectedText"] = "#0066CC",
        ["Brush.TabHover"] = "#F5F5F7",
        ["Brush.LogHover"] = "#F5F5F7",
        ["Brush.LogDebug"] = "#6E6E73",
        ["Brush.LogInfo"] = "#1D1D1F",
        ["Brush.LogWarn"] = "#B45309",
        ["Brush.LogError"] = "#DC2626",
        // 日志关键字命中：浅黄底 + 深色字
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        // 侧边栏搜索命中：浅青蓝底 + 深青字（与日志黄色高亮区分）
        ["Brush.NavSearchHighlightBg"] = "#A8DDF0",
        ["Brush.NavSearchHighlightFg"] = "#063B4C",
        ["Brush.BadgeBg"] = "#F5F5F7",
        ["Brush.FooterPath"] = "#6E6E73",
        ["Brush.ChartBg"] = "#FFFFFF",
        ["Brush.ChartDataBg"] = "#FAFAFC",
        ["Brush.ChartGrid"] = "#E0E0E0",
        ["Brush.ChartGridMinor"] = "#F5F5F7",
        ["Brush.ChartFrame"] = "#E0E0E0",
        ["Brush.ChartAxis"] = "#E0E0E0",
        ["Brush.Chart1"] = "#0066CC",
        ["Brush.Chart2"] = "#D97706",
        ["Brush.Chart3"] = "#16A34A",
        ["Brush.Chart4"] = "#7C3AED",
        ["Brush.Chart5"] = "#DB2777",
        ["Brush.BtnBg"] = "#FFFFFF",
        ["Brush.BtnBorder"] = "#E0E0E0",
        ["Brush.BtnText"] = "#1D1D1F",
        ["Brush.BtnHover"] = "#FFFFFF",
        ["Brush.BtnHoverBorder"] = "#C7C7CC",
        ["Brush.BtnPressed"] = "#F0F0F3",
        ["Brush.BtnPressedBorder"] = "#B8B8BF",
        ["Brush.BtnDisabledBg"] = "#F5F5F7",
        ["Brush.BtnDisabledBorder"] = "#E5E5EA",
        ["Brush.BtnDisabledText"] = "#6E6E73",
        ["Brush.AccentHover"] = "#0071E3",
        ["Brush.AccentHoverBorder"] = "#0066CC",
        ["Brush.AccentPressed"] = "#0052AD",
        ["Brush.AccentPressedBorder"] = "#0052AD",
        ["Brush.AccentDisabledBg"] = "#E8F0FA",
        ["Brush.AccentDisabledBorder"] = "#C7D7EC",
        ["Brush.AccentDisabledText"] = "#4F6075",
        ["Brush.DangerBg"] = "#FDECEC",
        ["Brush.DangerBorder"] = "#F0B4B4",
        ["Brush.DangerText"] = "#B42318",
        ["Brush.DangerHover"] = "#FEE2E2",
        ["Brush.DangerHoverBorder"] = "#E89A9A",
        ["Brush.DangerPressed"] = "#FAD4D4",
        ["Brush.DangerPressedBorder"] = "#DB8C8C",
        ["Brush.DangerDisabledBg"] = "#F7F1F1",
        ["Brush.DangerDisabledBorder"] = "#EAD5D5",
        ["Brush.DangerDisabledText"] = "#A08F8F"
    };

    public static bool IsLight { get; private set; }

    /// <summary>替换 Application 资源中的全部 Brush.* 画刷，并记录当前深浅色。</summary>
    public static void Apply(bool light)
    {
        IsLight = light;
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        foreach (var (key, hex) in light ? LightPalette : DarkPalette)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
            brush.Freeze();
            resources[key] = brush;
        }
    }

    public static string Lookup(bool light, string key)
    {
        IReadOnlyDictionary<string, string> palette = light ? LightPalette : DarkPalette;
        return palette.TryGetValue(key, out string? hex) ? hex : "#808080";
    }
}