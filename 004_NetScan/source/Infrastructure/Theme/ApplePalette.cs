using System.Windows;
using System.Windows.Media;

namespace NetScan.Infrastructure.Theme;

/// <summary>
/// NetScan 专用 Apple 风格灰阶色板（深 / 浅两套）。在公共色板之后覆盖 Brush.* 资源：
/// 不使用纯黑 / 纯白，靠微弱灰度差区分窗口背景、卡片与内嵌条。
/// 文本与背景的对比度均按 WCAG AA（正文 ≥ 4.5:1，非文本控件 ≥ 3:1）实测校准。
/// </summary>
internal static class ApplePalette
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
        ["Brush.Accent"] = "#4CA6FF",
        ["Brush.AccentBorder"] = "#409CFF",
        ["Brush.AccentFill"] = "#0A6AD8",
        ["Brush.AccentFillBorder"] = "#2F8BF0",
        ["Brush.OnAccent"] = "#FFFFFF",
        ["Brush.Ok"] = "#30D158",
        ["Brush.Err"] = "#FF6B61",
        ["Brush.Warn"] = "#FFD60A",
        ["Brush.Row"] = "#232327",
        ["Brush.RowAlt"] = "#27272B",
        ["Brush.GridLine"] = "#34343A",
        ["Brush.HeaderBg"] = "#2C2C31",
        ["Brush.RowSelected"] = "#1F3A5F",
        ["Brush.RowSelectedText"] = "#FFFFFF",
        ["Brush.LogHover"] = "#2C2C31",
        ["Brush.LogDebug"] = "#A1A1AA",
        ["Brush.LogInfo"] = "#E5E5EA",
        ["Brush.LogWarn"] = "#FFD60A",
        ["Brush.LogError"] = "#FF6B61",
        ["Brush.LogHighlightBg"] = "#5C4A0A",
        ["Brush.LogHighlightFg"] = "#FFE45C",
        ["Brush.BadgeBg"] = "#2C2C31",
        ["Brush.FooterPath"] = "#A1A1AA",
        ["Brush.BtnBg"] = "#2C2C31",
        ["Brush.BtnBorder"] = "#3E3E44",
        ["Brush.BtnText"] = "#F2F2F4",
        ["Brush.BtnHover"] = "#3A3A40",
        ["Brush.BtnHoverBorder"] = "#55555C",
        ["Brush.BtnPressed"] = "#1E1E22",
        ["Brush.BtnPressedBorder"] = "#34343A",
        ["Brush.BtnDisabledBg"] = "#232327",
        ["Brush.BtnDisabledBorder"] = "#303035",
        ["Brush.BtnDisabledText"] = "#8E8E96",
        ["Brush.AccentHover"] = "#0F72DE",
        ["Brush.AccentHoverBorder"] = "#55A5FF",
        ["Brush.AccentPressed"] = "#0058B8",
        ["Brush.AccentPressedBorder"] = "#004A9C",
        ["Brush.AccentDisabledBg"] = "#223A55",
        ["Brush.AccentDisabledBorder"] = "#2D4C70",
        ["Brush.AccentDisabledText"] = "#A8C2E2"
    };

    private static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F2F2F5",
        ["Brush.Panel"] = "#FAFAFC",
        ["Brush.Panel2"] = "#ECECF0",
        ["Brush.Input"] = "#F4F4F6",
        ["Brush.Line"] = "#DCDCE2",
        ["Brush.Text"] = "#1C1C1E",
        ["Brush.Sub"] = "#5F5F66",
        ["Brush.Accent"] = "#0066D6",
        ["Brush.AccentBorder"] = "#0066D6",
        ["Brush.AccentFill"] = "#0066D6",
        ["Brush.AccentFillBorder"] = "#0056B3",
        ["Brush.OnAccent"] = "#FFFFFF",
        ["Brush.Ok"] = "#1B7F37",
        ["Brush.Err"] = "#C4001A",
        ["Brush.Warn"] = "#9A4600",
        ["Brush.Row"] = "#FAFAFC",
        ["Brush.RowAlt"] = "#F3F3F6",
        ["Brush.GridLine"] = "#E4E4E9",
        ["Brush.HeaderBg"] = "#ECECF0",
        ["Brush.RowSelected"] = "#D8E9FF",
        ["Brush.RowSelectedText"] = "#1C1C1E",
        ["Brush.LogHover"] = "#ECECF0",
        ["Brush.LogDebug"] = "#66666C",
        ["Brush.LogInfo"] = "#1C1C1E",
        ["Brush.LogWarn"] = "#9A4600",
        ["Brush.LogError"] = "#D70015",
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        ["Brush.BadgeBg"] = "#ECECF0",
        ["Brush.FooterPath"] = "#66666C",
        ["Brush.BtnBg"] = "#F5F5F7",
        ["Brush.BtnBorder"] = "#D1D1D6",
        ["Brush.BtnText"] = "#1C1C1E",
        ["Brush.BtnHover"] = "#FDFDFE",
        ["Brush.BtnHoverBorder"] = "#A0A0A8",
        ["Brush.BtnPressed"] = "#E5E5EA",
        ["Brush.BtnPressedBorder"] = "#B8B8C0",
        ["Brush.BtnDisabledBg"] = "#EAEAEE",
        ["Brush.BtnDisabledBorder"] = "#DCDCE2",
        ["Brush.BtnDisabledText"] = "#717177",
        ["Brush.AccentHover"] = "#0F72DE",
        ["Brush.AccentHoverBorder"] = "#0066D6",
        ["Brush.AccentPressed"] = "#0052AD",
        ["Brush.AccentPressedBorder"] = "#004A9C",
        ["Brush.AccentDisabledBg"] = "#DFE6EF",
        ["Brush.AccentDisabledBorder"] = "#C7D2E0",
        ["Brush.AccentDisabledText"] = "#4F6478"
    };

    public static void Apply(bool light)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        foreach (var (key, hex) in light ? Light : Dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
            brush.Freeze();
            app.Resources[key] = brush;
        }
    }
}