using NetScan.Core.Models;

namespace NetScan.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置。</summary>
public sealed class AppSettings
{
    /// <summary>主题模式：Dark / Light / System；首次启动无配置时为 Dark（默认深色）。</summary>
    public string Theme { get; set; } = nameof(AppThemeMode.Dark);

    /// <summary>自定义日志目录；空白表示默认（软件所在目录）。</summary>
    public string LogDirectory { get; set; } = string.Empty;

    /// <summary>日志筛选：各等级是否显示。</summary>
    public bool LogFilterDebug { get; set; } = true;

    public bool LogFilterInfo { get; set; } = true;

    public bool LogFilterWarn { get; set; } = true;

    public bool LogFilterError { get; set; } = true;

    /// <summary>日志筛选：关键字（空白表示不过滤）。</summary>
    public string LogFilterKeyword { get; set; } = string.Empty;

    /// <summary>自动检查：启动后自动检查一次更新。</summary>
    public bool AutoCheckOnStartup { get; set; } = true;

    /// <summary>自动下载更新：发现新版本后在后台自动下载安装包（按流量计费的网络不自动下载）。</summary>
    public bool AutoDownloadUpdate { get; set; } = true;

    /// <summary>显示更新通知：发现新版本或下载完成时通过系统通知提醒。</summary>
    public bool ShowUpdateNotification { get; set; } = true;

    /// <summary>上次已弹过“发现新版本”通知的版本号，避免同一版本重复打扰。</summary>
    public string LastNotifiedUpdateVersion { get; set; } = string.Empty;
}