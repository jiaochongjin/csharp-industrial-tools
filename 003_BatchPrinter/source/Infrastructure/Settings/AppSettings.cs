using BatchPrinter.Core.Models;

namespace BatchPrinter.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置（主题选择、日志目录与日志筛选状态）。</summary>
public sealed class AppSettings
{
    /// <summary>主题模式：Dark / Light / System；首次启动无配置时为 System（默认跟随系统）。</summary>
    public string Theme { get; set; } = nameof(AppThemeMode.System);

    /// <summary>自定义日志目录；空白表示默认（软件所在目录）。</summary>
    public string LogDirectory { get; set; } = string.Empty;

    /// <summary>日志筛选：是否显示 DEBUG 等级。</summary>
    public bool LogFilterDebug { get; set; } = true;

    /// <summary>日志筛选：是否显示 INFO 等级。</summary>
    public bool LogFilterInfo { get; set; } = true;

    /// <summary>日志筛选：是否显示 WARN 等级。</summary>
    public bool LogFilterWarn { get; set; } = true;

    /// <summary>日志筛选：是否显示 ERROR 等级。</summary>
    public bool LogFilterError { get; set; } = true;

    /// <summary>日志筛选关键字（不区分大小写）。</summary>
    public string LogKeyword { get; set; } = string.Empty;
}