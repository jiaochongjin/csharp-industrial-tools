using Tools.Wpf.Common.Themes;

namespace NetScan.Infrastructure.Theme;

/// <summary>主题画刷门面：色板数据与替换逻辑统一由公共库提供，界面通过 DynamicResource 引用。</summary>
public static class ThemePalette
{
    public static bool IsLight => CommonThemePalette.IsLight;

    public static void Apply(bool light)
    {
        CommonThemePalette.Apply(light);
        ApplePalette.Apply(light);
    }
}