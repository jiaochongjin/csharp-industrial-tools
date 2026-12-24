using NetScan.Core.Models;

namespace NetScan.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置。</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = nameof(AppThemeMode.System);

    /// <summary>自定义日志目录；空白表示默认（软件所在目录）。</summary>
    public string LogDirectory { get; set; } = string.Empty;
}