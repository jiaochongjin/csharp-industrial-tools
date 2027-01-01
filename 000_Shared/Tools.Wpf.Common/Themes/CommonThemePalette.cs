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
        // 日志关键字命中：暗黄底 + 亮黄字
        ["Brush.LogHighlightBg"] = "#5C4A0A",
        ["Brush.LogHighlightFg"] = "#FFE45C",
        // 侧边栏搜索命中：深青蓝底 + 亮青字（与日志黄色高亮区分）
        ["Brush.NavSearchHighlightBg"] = "#17506B",
        ["Brush.NavSearchHighlightFg"] = "#9DEBFF",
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
        ["Brush.AccentHover"] = "#5C96FF",
        ["Brush.AccentHoverBorder"] = "#7AABFF",
        ["Brush.AccentPressed"] = "#2B63D9",
        ["Brush.AccentPressedBorder"] = "#2153BD",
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
        // 日志关键字命中：浅黄底 + 深色字
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        // 侧边栏搜索命中：浅青蓝底 + 深青字（与日志黄色高亮区分）
        ["Brush.NavSearchHighlightBg"] = "#A8DDF0",
        ["Brush.NavSearchHighlightFg"] = "#063B4C",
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
        ["Brush.Chart5"] = "#DB2777",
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
        ["Brush.AccentDisabledText"] = "#7D93B5",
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