using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SinsegyeRteManager.Infrastructure.Theme;

/// <summary>
/// Windows 高对比度（增强对比度）色板：全部使用系统语义画刷，保证系统切换配色后可读；
/// 不覆盖为固定 hex，避免在黑色/白色高对比主题下出现低对比；环境光透明、卡片阴影关闭。
/// </summary>
internal static class HighContrastPalette
{
    public static void Apply()
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        void Set(string key, Brush brush) => app.Resources[key] = brush;

        var window = SystemColors.WindowBrush;
        var windowText = SystemColors.WindowTextBrush;
        var control = SystemColors.ControlBrush;
        var controlText = SystemColors.ControlTextBrush;
        var highlight = SystemColors.HighlightBrush;
        var highlightText = SystemColors.HighlightTextBrush;
        var hotTrack = SystemColors.HotTrackBrush;
        var grayText = SystemColors.GrayTextBrush;

        Set("Brush.Bg", window);
        Set("Brush.WindowBg", window);
        Set("Brush.Chrome", window);
        Set("Brush.Panel", window);
        Set("Brush.Panel2", control);
        Set("Brush.Inset", window);
        Set("Brush.InsetBorder", controlText);
        Set("Brush.Input", window);
        Set("Brush.Line", controlText);
        Set("Brush.Text", windowText);
        Set("Brush.Sub", windowText);
        Set("Brush.Accent", hotTrack);
        Set("Brush.AccentBorder", hotTrack);
        Set("Brush.AccentFill", highlight);
        Set("Brush.AccentFillBorder", highlight);
        Set("Brush.OnAccent", highlightText);
        Set("Brush.Ok", windowText);
        Set("Brush.Err", windowText);
        Set("Brush.Warn", windowText);
        Set("Brush.Row", window);
        Set("Brush.RowAlt", window);
        Set("Brush.GridLine", controlText);
        Set("Brush.HeaderBg", control);
        Set("Brush.RowSelected", highlight);
        Set("Brush.RowSelectedText", highlightText);
        Set("Brush.LogHover", control);
        Set("Brush.LogDebug", windowText);
        Set("Brush.LogInfo", windowText);
        Set("Brush.LogWarn", windowText);
        Set("Brush.LogError", windowText);
        Set("Brush.LogHighlightBg", highlight);
        Set("Brush.LogHighlightFg", highlightText);
        Set("Brush.NavSearchHighlightBg", windowText);
        Set("Brush.NavSearchHighlightFg", window);
        Set("Brush.BadgeBg", control);
        Set("Brush.PillBg", window);
        Set("Brush.PillBorder", controlText);
        Set("Brush.IconChipBg", control);
        Set("Brush.IconChipBorder", controlText);
        Set("Brush.GlowA", Brushes.Transparent);
        Set("Brush.GlowB", Brushes.Transparent);
        Set("Brush.FooterPath", windowText);
        Set("Brush.BtnBg", control);
        Set("Brush.BtnBorder", controlText);
        Set("Brush.BtnText", controlText);
        Set("Brush.BtnHover", window);
        Set("Brush.BtnHoverBorder", hotTrack);
        Set("Brush.BtnPressed", control);
        Set("Brush.BtnPressedBorder", controlText);
        Set("Brush.BtnDisabledBg", control);
        Set("Brush.BtnDisabledBorder", grayText);
        Set("Brush.BtnDisabledText", grayText);
        Set("Brush.AccentHover", highlight);
        Set("Brush.AccentHoverBorder", highlight);
        Set("Brush.AccentPressed", highlight);
        Set("Brush.AccentPressedBorder", highlight);
        Set("Brush.AccentDisabledBg", control);
        Set("Brush.AccentDisabledBorder", grayText);
        Set("Brush.AccentDisabledText", grayText);
        Set("Brush.DangerBg", control);
        Set("Brush.DangerBorder", controlText);
        Set("Brush.DangerText", controlText);
        Set("Brush.DangerHover", window);
        Set("Brush.DangerHoverBorder", hotTrack);
        Set("Brush.DangerPressed", control);
        Set("Brush.DangerPressedBorder", controlText);
        Set("Brush.DangerDisabledBg", control);
        Set("Brush.DangerDisabledBorder", grayText);
        Set("Brush.DangerDisabledText", grayText);

        // 图表同样使用系统语义色，避免高对比度下仍保留深色/浅色固定配色。
        Set("Brush.ChartBg", window);
        Set("Brush.ChartDataBg", window);
        Set("Brush.ChartGrid", controlText);
        Set("Brush.ChartGridMinor", control);
        Set("Brush.ChartFrame", controlText);
        Set("Brush.ChartAxis", controlText);
        Set("Brush.Chart1", hotTrack);
        Set("Brush.Chart2", hotTrack);
        Set("Brush.Chart3", hotTrack);
        Set("Brush.Chart4", hotTrack);
        Set("Brush.Chart5", hotTrack);

        var noShadow = new DropShadowEffect { Opacity = 0, BlurRadius = 0, ShadowDepth = 0 };
        noShadow.Freeze();
        app.Resources["CardShadowEffect"] = noShadow;
    }
}
