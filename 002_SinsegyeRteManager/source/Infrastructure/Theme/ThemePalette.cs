using System.Windows;
using Tools.Wpf.Common.Themes;

namespace SinsegyeRteManager.Infrastructure.Theme;

/// <summary>主题画刷门面：深/浅两套 Apple 灰阶色板；系统开启高对比度时改用系统语义色。</summary>
public static class ThemePalette
{
    /// <summary>主题画刷替换完成后触发，供自绘图表（ScottPlot 等）同步配色。</summary>
    public static event EventHandler? Changed;

    public static bool IsLight => CommonThemePalette.IsLight;

    public static void Apply(bool light)
    {
        CommonThemePalette.Apply(light);
        if (SystemParameters.HighContrast)
        {
            HighContrastPalette.Apply();
        }
        else
        {
            ApplePalette.Apply(light);
        }

        Changed?.Invoke(null, EventArgs.Empty);
    }
}
