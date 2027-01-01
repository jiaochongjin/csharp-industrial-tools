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
        ["Brush.Accent"] = "#5AAEFF",
        ["Brush.AccentBorder"] = "#5AAEFF",
        ["Brush.AccentFill"] = "#0A6AD8",
        ["Brush.AccentFillBorder"] = "#2F8BF0",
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
        ["Brush.Chart1"] = "#5AAEFF",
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
        ["Brush.AccentHover"] = "#0F72DE",
        ["Brush.AccentHoverBorder"] = "#55A5FF",
        ["Brush.AccentPressed"] = "#0058B8",
        ["Brush.AccentPressedBorder"] = "#004A9C",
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
        ["Brush.Bg"] = "#EDF1F8",
        ["Brush.WindowBg"] = "#C7F2F4F9",
        ["Brush.Chrome"] = "#BFFFFFFF",
        ["Brush.Panel"] = "#F2FFFFFF",
        ["Brush.Panel2"] = "#ECEEF4",
        ["Brush.Inset"] = "#F4F5F9",
        ["Brush.InsetBorder"] = "#E0E3EC",
        ["Brush.Input"] = "#F7F8FB",
        ["Brush.Line"] = "#E0E3EC",
        ["Brush.Text"] = "#1C1C1E",
        ["Brush.Sub"] = "#595961",
        ["Brush.Accent"] = "#0066D6",
        ["Brush.AccentBorder"] = "#0066D6",
        ["Brush.AccentFill"] = "#0066D6",
        ["Brush.AccentFillBorder"] = "#0056B3",
        ["Brush.OnAccent"] = "#FFFFFF",
        ["Brush.Ok"] = "#1B7F37",
        ["Brush.Err"] = "#C4001A",
        ["Brush.Warn"] = "#9A4600",
        ["Brush.Row"] = "#00FFFFFF",
        ["Brush.RowAlt"] = "#07000000",
        ["Brush.GridLine"] = "#E4E7EE",
        ["Brush.HeaderBg"] = "#00000000",
        ["Brush.RowSelected"] = "#D2E4FF",
        ["Brush.RowSelectedText"] = "#1C1C1E",
        ["Brush.TabSelected"] = "#D2E4FF",
        ["Brush.TabSelectedText"] = "#0056B3",
        ["Brush.TabHover"] = "#ECEEF4",
        ["Brush.LogHover"] = "#EEF3FB",
        ["Brush.LogDebug"] = "#66666C",
        ["Brush.LogInfo"] = "#1C1C1E",
        ["Brush.LogWarn"] = "#9A4600",
        ["Brush.LogError"] = "#D70015",
        ["Brush.LogHighlightBg"] = "#FFE066",
        ["Brush.LogHighlightFg"] = "#1F1A05",
        ["Brush.NavSearchHighlightBg"] = "#A8DDF0",
        ["Brush.NavSearchHighlightFg"] = "#063B4C",
        ["Brush.BadgeBg"] = "#ECEEF4",
        ["Brush.PillBg"] = "#F0F2F7",
        ["Brush.PillBorder"] = "#D9DDE7",
        ["Brush.IconChipBg"] = "#E6F0FF",
        ["Brush.IconChipBorder"] = "#BED4F4",
        ["Brush.FooterPath"] = "#66666C",
        ["Brush.ChartBg"] = "#F7F8FB",
        ["Brush.ChartDataBg"] = "#FFFFFF",
        ["Brush.ChartGrid"] = "#E4E7EE",
        ["Brush.ChartGridMinor"] = "#EEF0F5",
        ["Brush.ChartFrame"] = "#D5D9E2",
        ["Brush.ChartAxis"] = "#D5D9E2",
        ["Brush.Chart1"] = "#0066D6",
        ["Brush.Chart2"] = "#C25E00",
        ["Brush.Chart3"] = "#1B7F37",
        ["Brush.Chart4"] = "#8944AB",
        ["Brush.Chart5"] = "#C4002E",
        ["Brush.BtnBg"] = "#FFFFFF",
        ["Brush.BtnBorder"] = "#D5D9E2",
        ["Brush.BtnText"] = "#1C1C1E",
        ["Brush.BtnHover"] = "#F8FAFE",
        ["Brush.BtnHoverBorder"] = "#ABB4C4",
        ["Brush.BtnPressed"] = "#E8ECF4",
        ["Brush.BtnPressedBorder"] = "#B8C0CE",
        ["Brush.BtnDisabledBg"] = "#EEF0F5",
        ["Brush.BtnDisabledBorder"] = "#DDE1E9",
        ["Brush.BtnDisabledText"] = "#6E6E78",
        ["Brush.AccentHover"] = "#0F72DE",
        ["Brush.AccentHoverBorder"] = "#0066D6",
        ["Brush.AccentPressed"] = "#0052AD",
        ["Brush.AccentPressedBorder"] = "#004A9C",
        ["Brush.AccentDisabledBg"] = "#DFE6EF",
        ["Brush.AccentDisabledBorder"] = "#C7D2E0",
        ["Brush.AccentDisabledText"] = "#4F6478",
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
            light ? Color.FromArgb(0x42, 0x4C, 0x8C, 0xFF) : Color.FromArgb(0x3A, 0x4C, 0x8C, 0xFF));
        resources["Brush.GlowB"] = CreateRadialGlow(
            light ? Color.FromArgb(0x36, 0x4F, 0x7D, 0xFF) : Color.FromArgb(0x2E, 0x4F, 0x7D, 0xFF));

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
        ["NodifyEditor.SelectionRectangleColor"] = "#5AAEFF",
        ["NodifyEditor.PushedAreaColor"] = "#5AAEFF",
        ["ItemContainer.BorderColor"] = "#3F3F4A",
        ["ItemContainer.SelectedColor"] = "#5AAEFF",
        ["Node.BackgroundColor"] = "#24242A",
        ["Node.ContentColor"] = "#24242A",
        ["Node.ForegroundColor"] = "#F5F5F7",
        ["Node.HeaderForegroundColor"] = "#F5F5F7",
        ["Node.HeaderColor"] = "#2E2E35",
        ["Node.FooterColor"] = "#2E2E35",
        ["Node.BorderColor"] = "#3F3F4A",
        ["Connector.BackgroundColor"] = "#24242A",
        ["Connector.ForegroundColor"] = "#F5F5F7",
        ["Connector.BorderColor"] = "#5AAEFF",
        ["NodeInput.BackgroundColor"] = "#1C1C21",
        ["NodeInput.ForegroundColor"] = "#AEAEB8",
        ["NodeInput.BorderColor"] = "#5AAEFF",
        ["NodeOutput.BackgroundColor"] = "#1C1C21",
        ["NodeOutput.ForegroundColor"] = "#AEAEB8",
        ["NodeOutput.BorderColor"] = "#5AAEFF",
        ["Connection.StrokeColor"] = "#5AAEFF",
        ["LineConnection.StrokeColor"] = "#5AAEFF",
        ["CircuitConnection.StrokeColor"] = "#5AAEFF",
        ["StepConnection.StrokeColor"] = "#5AAEFF",
        ["PendingConnection.StrokeColor"] = "#5AAEFF",
        ["PendingConnection.BorderColor"] = "#1C1C21",
        ["PendingConnection.ForegroundColor"] = "#F5F5F7",
        ["PendingConnection.BackgroundColor"] = "#24242A"
    };

    private static readonly IReadOnlyDictionary<string, string> NodifyLightColors = new Dictionary<string, string>
    {
        ["NodifyEditor.BackgroundColor"] = "#F4F5F9",
        ["NodifyEditor.ForegroundColor"] = "#1C1C1E",
        ["NodifyEditor.SelectionRectangleColor"] = "#0066D6",
        ["NodifyEditor.PushedAreaColor"] = "#0066D6",
        ["ItemContainer.BorderColor"] = "#D5D9E2",
        ["ItemContainer.SelectedColor"] = "#0066D6",
        ["Node.BackgroundColor"] = "#FFFFFF",
        ["Node.ContentColor"] = "#FFFFFF",
        ["Node.ForegroundColor"] = "#1C1C1E",
        ["Node.HeaderForegroundColor"] = "#1C1C1E",
        ["Node.HeaderColor"] = "#EEF0F5",
        ["Node.FooterColor"] = "#EEF0F5",
        ["Node.BorderColor"] = "#D5D9E2",
        ["Connector.BackgroundColor"] = "#FFFFFF",
        ["Connector.ForegroundColor"] = "#1C1C1E",
        ["Connector.BorderColor"] = "#0066D6",
        ["NodeInput.BackgroundColor"] = "#F7F8FB",
        ["NodeInput.ForegroundColor"] = "#595961",
        ["NodeInput.BorderColor"] = "#0066D6",
        ["NodeOutput.BackgroundColor"] = "#F7F8FB",
        ["NodeOutput.ForegroundColor"] = "#595961",
        ["NodeOutput.BorderColor"] = "#0066D6",
        ["Connection.StrokeColor"] = "#0066D6",
        ["LineConnection.StrokeColor"] = "#0066D6",
        ["CircuitConnection.StrokeColor"] = "#0066D6",
        ["StepConnection.StrokeColor"] = "#0066D6",
        ["PendingConnection.StrokeColor"] = "#0066D6",
        ["PendingConnection.BorderColor"] = "#D5D9E2",
        ["PendingConnection.ForegroundColor"] = "#1C1C1E",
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