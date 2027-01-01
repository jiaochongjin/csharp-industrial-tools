using System.Windows;
using Tools.Wpf.Common.Themes;

namespace NetPortDebug.Infrastructure.Theme;

/// <summary>主题画刷门面：深/浅两套 Apple 灰阶色板；系统开启高对比度时改用系统语义色。</summary>
public static class ThemePalette
{
    public static bool IsLight => CommonThemePalette.IsLight;

    public static void Apply(bool light)
    {
        CommonThemePalette.Apply(light);
        if (SystemParameters.HighContrast)
        {
            HighContrastPalette.Apply();
            return;
        }

        ApplePalette.Apply(light);
    }
}