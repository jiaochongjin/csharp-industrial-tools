using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Fins.TestApp.Infrastructure.Theme;

/// <summary>
/// OmronFinsTest 专用 Apple 风格色板（深 / 浅两套），与 NetScan v1.2.1.0 基线保持一致：
/// 半透明材质、微弱灰度差与柔和阴影区分窗口背景、卡片与内嵌分组；文本与背景对比度按 WCAG AA 校准。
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
        ["Brush.TabSelected"] = "#254B7A",
        ["Brush.TabSelectedText"] = "#FFFFFF",
        ["Brush.TabHover"] = "#2E2E35",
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
        ["Brush.ChartBg"] = "#1C1C21",
        ["Brush.ChartDataBg"] = "#232328",
        ["Brush.ChartGrid"] = "#3F3F4A",
        ["Brush.ChartGridMinor"] = "#2E2E35",
        ["Brush.ChartFrame"] = "#464651",
        ["Brush.ChartAxis"] = "#464651",
        ["Brush.Chart1"] = "#2997FF",
        ["Brush.Chart2"] = "#FF9F0A",
        ["Brush.Chart3"] = "#30D158",
        ["Brush.Chart4"] = "#BF5AF2",
        ["Brush.Chart5"] = "#FF375F",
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
        ["Brush.DangerDisabledText"] = "#9A8A8C"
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
        ["Brush.TabSelected"] = "#D6E8FF",
        ["Brush.TabSelectedText"] = "#0066CC",
        ["Brush.TabHover"] = "#F5F5F7",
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
        ["Brush.ChartBg"] = "#FAFAFC",
        ["Brush.ChartDataBg"] = "#FFFFFF",
        ["Brush.ChartGrid"] = "#E0E0E0",
        ["Brush.ChartGridMinor"] = "#F5F5F7",
        ["Brush.ChartFrame"] = "#E0E0E0",
        ["Brush.ChartAxis"] = "#E0E0E0",
        ["Brush.Chart1"] = "#0066CC",
        ["Brush.Chart2"] = "#C25E00",
        ["Brush.Chart3"] = "#1B7F37",
        ["Brush.Chart4"] = "#8944AB",
        ["Brush.Chart5"] = "#C4002E",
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
        ["Brush.DangerDisabledText"] = "#A08F8F"
    };

    public static string? Lookup(bool light, string key)
    {
        IReadOnlyDictionary<string, string> palette = light ? Light : Dark;
        return palette.TryGetValue(key, out string? hex) ? hex : null;
    }

    public static void Apply(bool light)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        var resources = app.Resources;
        foreach (var (key, hex) in light ? Light : Dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
            brush.Freeze();
            resources[key] = brush;
        }

        resources["Brush.GlowA"] = CreateRadialGlow(
            light ? Color.FromArgb(0x42, 0x00, 0x66, 0xCC) : Color.FromArgb(0x3A, 0x29, 0x97, 0xFF));
        resources["Brush.GlowB"] = CreateRadialGlow(
            light ? Color.FromArgb(0x36, 0x00, 0x52, 0xAD) : Color.FromArgb(0x2E, 0x00, 0x66, 0xCC));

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
        resources["Shadow.Card"] = shadow;
        resources["CardShadowEffect"] = shadow;

        foreach (var (key, hex) in light ? NodifyLightColors : NodifyDarkColors)
        {
            resources[key] = (Color)ColorConverter.ConvertFromString(hex)!;
        }
    }

    private static readonly IReadOnlyDictionary<string, string> NodifyDarkColors = new Dictionary<string, string>
    {
        ["NodifyEditor.BackgroundColor"] = "#1A1A1F",
        ["NodifyEditor.ForegroundColor"] = "#F5F5F7",
        ["NodifyEditor.SelectionRectangleColor"] = "#2997FF",
        ["NodifyEditor.PushedAreaColor"] = "#2997FF",
        ["ItemContainer.BorderColor"] = "#3F3F4A",
        ["ItemContainer.SelectedColor"] = "#2997FF",
        ["Node.BackgroundColor"] = "#24242A",
        ["Node.ContentColor"] = "#24242A",
        ["Node.ForegroundColor"] = "#F5F5F7",
        ["Node.HeaderForegroundColor"] = "#F5F5F7",
        ["Node.HeaderColor"] = "#2E2E35",
        ["Node.FooterColor"] = "#2E2E35",
        ["Node.BorderColor"] = "#3F3F4A",
        ["Connector.BackgroundColor"] = "#24242A",
        ["Connector.ForegroundColor"] = "#F5F5F7",
        ["Connector.BorderColor"] = "#2997FF",
        ["NodeInput.BackgroundColor"] = "#1C1C21",
        ["NodeInput.ForegroundColor"] = "#AEAEB8",
        ["NodeInput.BorderColor"] = "#2997FF",
        ["NodeOutput.BackgroundColor"] = "#1C1C21",
        ["NodeOutput.ForegroundColor"] = "#AEAEB8",
        ["NodeOutput.BorderColor"] = "#2997FF",
        ["Connection.StrokeColor"] = "#2997FF",
        ["LineConnection.StrokeColor"] = "#2997FF",
        ["CircuitConnection.StrokeColor"] = "#2997FF",
        ["StepConnection.StrokeColor"] = "#2997FF",
        ["PendingConnection.StrokeColor"] = "#2997FF",
        ["PendingConnection.BorderColor"] = "#1C1C21",
        ["PendingConnection.ForegroundColor"] = "#F5F5F7",
        ["PendingConnection.BackgroundColor"] = "#24242A"
    };

    private static readonly IReadOnlyDictionary<string, string> NodifyLightColors = new Dictionary<string, string>
    {
        ["NodifyEditor.BackgroundColor"] = "#F5F5F7",
        ["NodifyEditor.ForegroundColor"] = "#1D1D1F",
        ["NodifyEditor.SelectionRectangleColor"] = "#0066CC",
        ["NodifyEditor.PushedAreaColor"] = "#0066CC",
        ["ItemContainer.BorderColor"] = "#E0E0E0",
        ["ItemContainer.SelectedColor"] = "#0066CC",
        ["Node.BackgroundColor"] = "#FFFFFF",
        ["Node.ContentColor"] = "#FFFFFF",
        ["Node.ForegroundColor"] = "#1D1D1F",
        ["Node.HeaderForegroundColor"] = "#1D1D1F",
        ["Node.HeaderColor"] = "#F5F5F7",
        ["Node.FooterColor"] = "#F5F5F7",
        ["Node.BorderColor"] = "#E0E0E0",
        ["Connector.BackgroundColor"] = "#FFFFFF",
        ["Connector.ForegroundColor"] = "#1D1D1F",
        ["Connector.BorderColor"] = "#0066CC",
        ["NodeInput.BackgroundColor"] = "#FAFAFC",
        ["NodeInput.ForegroundColor"] = "#6E6E73",
        ["NodeInput.BorderColor"] = "#0066CC",
        ["NodeOutput.BackgroundColor"] = "#FAFAFC",
        ["NodeOutput.ForegroundColor"] = "#6E6E73",
        ["NodeOutput.BorderColor"] = "#0066CC",
        ["Connection.StrokeColor"] = "#0066CC",
        ["LineConnection.StrokeColor"] = "#0066CC",
        ["CircuitConnection.StrokeColor"] = "#0066CC",
        ["StepConnection.StrokeColor"] = "#0066CC",
        ["PendingConnection.StrokeColor"] = "#0066CC",
        ["PendingConnection.BorderColor"] = "#E0E0E0",
        ["PendingConnection.ForegroundColor"] = "#1D1D1F",
        ["PendingConnection.BackgroundColor"] = "#FFFFFF"
    };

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