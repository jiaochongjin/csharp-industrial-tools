using System.Windows;
using System.Windows.Media;
using Fins.TestApp.Infrastructure.Theme;
using Tools.Wpf.Common.Themes;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Infrastructure;

/// <summary>
/// 主题调色板与应用门面：调用 WPF-UI 主题管理器切换控件库主题，
/// 同时替换本程序自定义的 Brush.* 画刷资源（色板数据来自公共库 <see cref="CommonThemePalette"/>，界面使用 DynamicResource 引用）。
/// 支持深色 / 浅色 / 跟随系统；系统主题监听由 <see cref="ThemeService"/> 负责挂到窗口。
/// </summary>
public static class ThemeManager
{
    public static bool IsLight { get; private set; }

    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// 按三模式应用主题；跟随系统时调用 WPF-UI 的 ApplySystemTheme 按系统主题应用（含首次无配置默认跟随系统），
    /// 手动深色 / 浅色时直接应用所选主题。
    /// </summary>
    public static void Apply(AppThemeMode mode)
    {
        if (mode == AppThemeMode.System)
        {
            ApplicationThemeManager.ApplySystemTheme();
            ApplyResolved(ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Light);
            return;
        }

        ApplyResolved(mode == AppThemeMode.Light);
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

        CommonThemePalette.Apply(light);
        ApplePalette.Apply(light);

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string GetHex(string key) =>
        ApplePalette.Lookup(IsLight, key) ?? CommonThemePalette.Lookup(IsLight, key);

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
}