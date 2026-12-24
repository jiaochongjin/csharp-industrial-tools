using SinsegyeRteManager.Infrastructure.Theme;

namespace SinsegyeRteManager.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置（主题选择）。</summary>
public sealed class AppSettings
{
    /// <summary>主题模式：Dark / Light / System；首次启动无配置时为 Dark（默认深色）。</summary>
    public string Theme { get; set; } = nameof(AppThemeMode.Dark);
}