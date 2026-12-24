using System.Windows;
using System.Windows.Media;
using BatchPrinter.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace BatchPrinter.Infrastructure;

/// <summary>
/// 主题调色板与应用门面：调用 WPF-UI 主题管理器切换控件库主题，
/// 同时替换本程序自定义的 Brush.* 画刷资源。支持深色 / 浅色 / 跟随系统。
/// 系统主题监听由 <see cref="Services.ThemeService"/> 挂到窗口。
/// </summary>
public static class ThemeManager
{
    private static readonly Dictionary<string, string> DarkPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#171A1F",
        ["Brush.Panel"] = "#20242B",
        ["Brush.Panel2"] = "#2C3340",
        ["Brush.Input"] = "#1A1F26",
        ["Brush.Line"] = "#333A45",
        ["Brush.Text"] = "#E8ECF2",
        ["Brush.Sub"] = "#97A2B2",
        ["Brush.Accent"] = "#3D7DF6",
        ["Brush.Ok"] = "#31C46B",
        ["Brush.Err"] = "#E5534B",
        ["Brush.Warn"] = "#F2C14E",
        ["Brush.LogDebug"] = "#7C8798",
        ["Brush.LogInfo"] = "#E8ECF2",
        ["Brush.LogWarn"] = "#F2C14E",
        ["Brush.LogError"] = "#E5534B"
    };

    private static readonly Dictionary<string, string> LightPalette = new(StringComparer.Ordinal)
    {
        ["Brush.Bg"] = "#F3F4F6",
        ["Brush.Panel"] = "#FFFFFF",
        ["Brush.Panel2"] = "#F7F8FA",
        ["Brush.Input"] = "#FFFFFF",
        ["Brush.Line"] = "#D9DEE6",
        ["Brush.Text"] = "#1B2028",
        ["Brush.Sub"] = "#5F6B7A",
        ["Brush.Accent"] = "#2F6FED",
        ["Brush.Ok"] = "#1E8E3E",
        ["Brush.Err"] = "#DC2626",
        ["Brush.Warn"] = "#B45309",
        ["Brush.LogDebug"] = "#7A8594",
        ["Brush.LogInfo"] = "#1B2028",
        ["Brush.LogWarn"] = "#B45309",
        ["Brush.LogError"] = "#DC2626"
    };

    public static bool IsLight { get; private set; }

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
