using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SinsegyeRteManager.Infrastructure.Theme;

/// <summary>
/// Apple 风格灰阶色板（深 / 浅两套），对齐最新项目说明的 Apple Design Skill 强化规范。
/// 在公共色板之后覆盖 Brush.* 资源：不使用纯黑 / 纯白，靠半透明材质、微弱灰度差与柔和阴影区分
/// 窗口背景、卡片与内嵌分组；文本与背景对比度按 WCAG AA 校准。
/// </summary>
internal static class ApplePalette
{
    private static readonly IReadOnlyDictionary<string, string> Dark = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#141418",
        ["Brush.WindowBg"] = "#C217171B",
        ["Brush.Chrome"] = "#991B1B20",
        ["Brush.Panel"] = "#F2232328",
        ["Brush.Panel2"] = "#2E2E35",
        ["Brush.Inset"] = "#A61E1E23",
        ["Brush.InsetBorder"] = "#464651",
        ["Brush.Input"] = "#1C1C21",
        ["Brush.Line"] = "#3F3F4A",
        ["Brush.Text"] = "#F5F5F7",
        ["Brush.Sub"] = "#AEAEB8",
        ["Brush.Accent"] = "#2997FF",
        ["Brush.AccentBorder"] = "#2997FF",
        ["Brush.AccentFill"] = "#0066CC",
        ["Brush.AccentFillBorder"] = "#0071E3",
        ["Brush.OnAccent"] = "#FFFFFF",
        ["Brush.Ok"] = "#30D158",
        ["Brush.Err"] = "#FF6B61",
        ["Brush.Warn"] = "#FFD60A",
        ["Brush.Row"] = "#00FFFFFF",
        ["Brush.RowAlt"] = "#0DFFFFFF",
        ["Brush.GridLine"] = "#3A3A44",
        ["Brush.HeaderBg"] = "#00000000",
        ["Brush.RowSelected"] = "#254B7A",
        ["Brush.RowSelectedText"] = "#FFFFFF",
        ["Brush.LogHover"] = "#33333B",
        ["Brush.LogDebug"] = "#AEAEB8",
        ["Brush.LogInfo"] = "#F0F0F3",
        ["Brush.LogWarn"] = "#FFD60A",
        ["Brush.LogError"] = "#FF6B61",
        ["Brush.LogHighlightBg"] = "#5C4A0A",
        ["Brush.LogHighlightFg"] = "#FFE45C",
        ["Brush.NavSearchHighlightBg"] = "#17506B",
        ["Brush.NavSearchHighlightFg"] = "#9DEBFF",
        ["Brush.BadgeBg"] = "#2F2F38",
        ["Brush.PillBg"] = "#32323C",
        ["Brush.PillBorder"] = "#50505D",
        ["Brush.IconChipBg"] = "#243B5A",
        ["Brush.IconChipBorder"] = "#3C628F",
        ["Brush.FooterPath"] = "#AEAEB8",
        ["Brush.BtnBg"] = "#30303A",
        ["Brush.BtnBorder"] = "#484854",
        ["Brush.BtnText"] = "#F5F5F7",
        ["Brush.BtnHover"] = "#3D3D48",
        ["Brush.BtnHoverBorder"] = "#62626F",
        ["Brush.BtnPressed"] = "#24242B",
        ["Brush.BtnPressedBorder"] = "#3A3A44",
        ["Brush.BtnDisabledBg"] = "#25252C",
        ["Brush.BtnDisabledBorder"] = "#34343D",
        ["Brush.BtnDisabledText"] = "#9898A3",
        ["Brush.AccentHover"] = "#0071E3",
        ["Brush.AccentHoverBorder"] = "#2997FF",
        ["Brush.AccentPressed"] = "#0052AD",
        ["Brush.AccentPressedBorder"] = "#0052AD",
        ["Brush.AccentDisabledBg"] = "#223A55",
        ["Brush.AccentDisabledBorder"] = "#2D4C70",
        ["Brush.AccentDisabledText"] = "#A8C2E2",
        ["Brush.DangerBg"] = "#3A2427",
        ["Brush.DangerBorder"] = "#7E3F45",
        ["Brush.DangerText"] = "#FF9A92",
        ["Brush.DangerHover"] = "#4A2E33",
        ["Brush.DangerHoverBorder"] = "#9A535D",
        ["Brush.DangerPressed"] = "#2A191B",
        ["Brush.DangerPressedBorder"] = "#5E3036",
        ["Brush.DangerDisabledBg"] = "#2A2224",
        ["Brush.DangerDisabledBorder"] = "#35292B",
        ["Brush.DangerDisabledText"] = "#9A8A8C",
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
        ["Brush.Chart5"] = "#FF375F"
    };

    private static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F5F5F7",
        ["Brush.WindowBg"] = "#C7F5F5F7",
        ["Brush.Chrome"] = "#BFFFFFFF",
        ["Brush.Panel"] = "#F2FFFFFF",
        ["Brush.Panel2"] = "#F5F5F7",
        ["Brush.Inset"] = "#F5F5F7",
        ["Brush.InsetBorder"] = "#E0E0E0",
        ["Brush.Input"] = "#FAFAFC",
        ["Brush.Line"] = "#E0E0E0",
        ["Brush.Text"] = "#1D1D1F",
        ["Brush.Sub"] = "#6E6E73",
        ["Brush.Accent"] = "#0066CC",
        ["Brush.AccentBorder"] = "#0066CC",
        ["Brush.AccentFill"] = "#0066CC",
        ["Brush.AccentFillBorder"] = "#0066CC",
        ["Brush.OnAccent"] = "#FFFFFF",
        ["Brush.Ok"] = "#1B7F37",
        ["Brush.Err"] = "#C4001A",
        ["Brush.Warn"] = "#9A4600",
        ["Brush.Row"] = "#00FFFFFF",
        ["Brush.RowAlt"] = "#07000000",
        ["Brush.GridLine"] = "#E0E0E0",
        ["Brush.HeaderBg"] = "#00000000",
        ["Brush.RowSelected"] = "#D6E8FF",
        ["Brush.RowSelectedText"] = "#1D1D1F",
        ["Brush.LogHover"] = "#F5F5F7",
        ["Brush.LogDebug"] = "#6E6E73",
        ["Brush.LogInfo"] = "#1D1D1F",
        ["Brush.LogWarn"] = "#9A4600",
        ["Brush.LogError"] = "#D70015",
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        ["Brush.NavSearchHighlightBg"] = "#A8DDF0",
        ["Brush.NavSearchHighlightFg"] = "#063B4C",
        ["Brush.BadgeBg"] = "#F5F5F7",
        ["Brush.PillBg"] = "#F5F5F7",
        ["Brush.PillBorder"] = "#E0E0E0",
        ["Brush.IconChipBg"] = "#EAF3FF",
        ["Brush.IconChipBorder"] = "#C7E0FF",
        ["Brush.FooterPath"] = "#6E6E73",
        ["Brush.BtnBg"] = "#FFFFFF",
        ["Brush.BtnBorder"] = "#E0E0E0",
        ["Brush.BtnText"] = "#1D1D1F",
        ["Brush.BtnHover"] = "#FAFAFC",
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
        ["Brush.DangerDisabledText"] = "#8A7373",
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
        ["Brush.Chart5"] = "#FF2D55"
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

        // 环境光使用预着色的径向渐变（无实时 BlurEffect），静态渲染开销极低。
        app.Resources["Brush.GlowA"] = CreateRadialGlow(
            light ? Color.FromArgb(0x42, 0x00, 0x66, 0xCC) : Color.FromArgb(0x3A, 0x29, 0x97, 0xFF));
        app.Resources["Brush.GlowB"] = CreateRadialGlow(
            light ? Color.FromArgb(0x36, 0x00, 0x52, 0xAD) : Color.FromArgb(0x2E, 0x00, 0x66, 0xCC));

        // 卡片阴影使用小半径 + Performance 模式，保留柔和层次，同时避免导航动画期间反复高开销重绘。
        var shadow = new DropShadowEffect
        {
            Color = light ? Color.FromRgb(24, 38, 66) : Colors.Black,
            Direction = 270,
            ShadowDepth = 4,
            BlurRadius = 18,
            Opacity = light ? 0.13 : 0.28,
            RenderingBias = RenderingBias.Performance
        };
        shadow.Freeze();
        app.Resources["CardShadowEffect"] = shadow;
    }

    private static RadialGradientBrush CreateRadialGlow(Color center)
    {
        Color clear = Color.FromArgb(0x00, center.R, center.G, center.B);
        Color mid = Color.FromArgb((byte)(center.A / 2), center.R, center.G, center.B);
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.GradientStops.Add(new GradientStop(center, 0));
        brush.GradientStops.Add(new GradientStop(mid, 0.55));
        brush.GradientStops.Add(new GradientStop(clear, 1));
        brush.Freeze();
        return brush;
    }
}
