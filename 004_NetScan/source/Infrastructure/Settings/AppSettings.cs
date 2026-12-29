using NetScan.Core.Models;

namespace NetScan.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置。</summary>
public sealed class AppSettings
{
    /// <summary>主题模式：Dark / Light / System；首次启动无配置时为 System（默认跟随系统）。</summary>
    public string Theme { get; set; } = nameof(AppThemeMode.System);

    /// <summary>自定义日志目录；空白表示默认（软件所在目录）。</summary>
    public string LogDirectory { get; set; } = string.Empty;

    /// <summary>日志筛选：各等级是否显示。</summary>
    public bool LogFilterDebug { get; set; } = true;

    public bool LogFilterInfo { get; set; } = true;

    public bool LogFilterWarn { get; set; } = true;

    public bool LogFilterError { get; set; } = true;

    /// <summary>日志筛选：关键字（空白表示不过滤）。</summary>
    public string LogFilterKeyword { get; set; } = string.Empty;

}