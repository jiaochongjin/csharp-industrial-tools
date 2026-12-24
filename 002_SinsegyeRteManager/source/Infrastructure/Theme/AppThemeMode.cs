namespace SinsegyeRteManager.Infrastructure.Theme;

/// <summary>界面主题模式：深色 / 浅色 / 跟随系统。</summary>
public enum AppThemeMode
{
    Dark,
    Light,
    System
}

/// <summary>主题下拉选项。</summary>
public sealed record ThemeOption(string DisplayName, AppThemeMode Mode);
