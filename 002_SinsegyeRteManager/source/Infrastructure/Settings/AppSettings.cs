using SinsegyeRteManager.Infrastructure.Theme;

namespace SinsegyeRteManager.Infrastructure.Settings;

/// <summary>持久化到 config/settings.json 的应用设置（主题选择与日志筛选状态）。</summary>
public sealed class AppSettings
{
    /// <summary>主题模式：Dark / Light / System；首次启动无配置时为 System（默认跟随系统）。</summary>
    public string Theme { get; set; } = nameof(AppThemeMode.System);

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

    /// <summary>日志快捷筛选组合：0 全部 / 1 仅警告及以上 / 2 仅错误 / 3 自定义。</summary>
    public int LogFilterPreset { get; set; }

    /// <summary>性能监控刷新间隔（毫秒），范围 200–60000，默认 1000。</summary>
    public int MonitorRefreshIntervalMs { get; set; } = 1000;

    // ===== 远程桌面（VNC）与 SFTP 传输参数（目标地址与 SSH 账号沿用顶部 SSH 连接设置） =====

    /// <summary>远程桌面 VNC 端口，默认 5900；IP 与密码沿用顶部 SSH 连接设置。</summary>
    public int RemoteDesktopPort { get; set; } = 5900;

    /// <summary>SFTP 远端上传目录；留空时按用户名默认到 /home/用户名/Downloads。</summary>
    public string SftpRemoteDirectory { get; set; } = string.Empty;
}