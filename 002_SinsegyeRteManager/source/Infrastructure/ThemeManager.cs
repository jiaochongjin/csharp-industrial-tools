using System.Windows;
using System.Windows.Media;
using SinsegyeRteManager.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Infrastructure;

/// <summary>
/// 主题调色板与应用门面：调用 WPF-UI 主题管理器切换控件库主题，
/// 同时替换本程序自定义的 Brush.* 画刷资源。支持深色 / 浅色 / 跟随系统。
/// 系统主题监听由 <see cref="Services.ThemeService"/> 挂到窗口。
/// </summary>
public static class ThemeManager
{
    private static readonly Dictionary<string, string> DarkPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#191C21",
        ["Brush.Panel"] = "#22262D",
        ["Brush.Panel2"] = "#1B1F26",
        ["Brush.Input"] = "#171A1F",
        ["Brush.Line"] = "#343B46",
        ["Brush.LineSoft"] = "#2E3540",
        ["Brush.Text"] = "#E6EAF2",
        ["Brush.Sub"] = "#9AA4B2",
        ["Brush.SubSoft"] = "#7C8798",
        ["Brush.Accent"] = "#2F6FED",
        ["Brush.AccentBorder"] = "#2F6FED",
        ["Brush.Row"] = "#1B1F26",
        ["Brush.RowAlt"] = "#22262D",
        ["Brush.LogDebug"] = "#7C8798",
        ["Brush.LogInfo"] = "#E6EAF2",
        ["Brush.LogWarn"] = "#F2C14E",
        ["Brush.LogError"] = "#FF6B63",
        ["Brush.BtnBg"] = "#2A3038",
        ["Brush.BtnBorder"] = "#3D4552",
        ["Brush.BtnText"] = "#D5DCE8",
        ["Brush.TerminalBg"] = "#13161A",
        ["Brush.BadgeBg"] = "#4A5261"
    };

    private static readonly Dictionary<string, string> LightPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F3F4F6",
        ["Brush.Panel"] = "#FFFFFF",
        ["Brush.Panel2"] = "#F7F8FA",
        ["Brush.Input"] = "#FFFFFF",
        ["Brush.Line"] = "#D9DEE6",
        ["Brush.LineSoft"] = "#E5E9EF",
        ["Brush.Text"] = "#1B2028",
        ["Brush.Sub"] = "#5F6B7A",
        ["Brush.SubSoft"] = "#7C8798",
        ["Brush.Accent"] = "#2F6FED",
        ["Brush.AccentBorder"] = "#1D4ED8",
        ["Brush.Row"] = "#FFFFFF",
        ["Brush.RowAlt"] = "#F7F8FA",
        ["Brush.LogDebug"] = "#7A8594",
        ["Brush.LogInfo"] = "#1B2028",
        ["Brush.LogWarn"] = "#B45309",
        ["Brush.LogError"] = "#DC2626",
        ["Brush.BtnBg"] = "#F8FAFD",
        ["Brush.BtnBorder"] = "#CFD6E0",
        ["Brush.BtnText"] = "#1B2028",
        ["Brush.TerminalBg"] = "#FAFBFD",
        ["Brush.BadgeBg"] = "#B9C2D0"
    };

    public static bool IsLight { get; private set; }

    public static event EventHandler? ThemeChanged;

    public static void Apply(AppThemeMode mode)
    {
        ApplyResolved(ResolveIsLight(mode));
    }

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

        return ApplicationThemeManager.GetSystemTheme() == SystemTheme.Light;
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

    public static SolidColorBrush GetBrush(string key)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(GetHex(key))!);
        brush.Freeze();
        return brush;
    }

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
