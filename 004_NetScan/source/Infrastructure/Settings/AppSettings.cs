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

    // ===== 远程桌面（VNC）连接与 SFTP 传输参数（保存到 config/settings.json） =====

    public const string DefaultRemoteDesktopHost = "192.168.1.200";
    public const int DefaultRemoteDesktopPort = 5900;
    public const string DefaultRemoteDesktopPassword = "1";
    public const int DefaultSftpPort = 2224;
    public const string DefaultSftpUsername = "sinsegye";
    public const string DefaultSftpPassword = "1";
    public const string DefaultSftpRemoteDirectory = "/home/sinsegye/Downloads";

    /// <summary>远程桌面目标 IP 或主机名。</summary>
    public string RemoteDesktopHost { get; set; } = DefaultRemoteDesktopHost;

    /// <summary>远程桌面 VNC 端口，默认 5900。</summary>
    public int RemoteDesktopPort { get; set; } = DefaultRemoteDesktopPort;

    /// <summary>VNC 连接密码（仅保存在本机配置文件中）。</summary>
    public string RemoteDesktopPassword { get; set; } = DefaultRemoteDesktopPassword;

    /// <summary>SFTP 远端 SSH 端口（Ubuntu 自定义 SSH 端口如 2224；标准为 22）。</summary>
    public int SftpPort { get; set; } = DefaultSftpPort;

    /// <summary>SFTP 远端用户名。</summary>
    public string SftpUsername { get; set; } = DefaultSftpUsername;

    /// <summary>SFTP 远端密码（仅保存在本机配置文件中）。</summary>
    public string SftpPassword { get; set; } = DefaultSftpPassword;

    /// <summary>SFTP 远端上传目录；留空时按用户名默认到 /home/用户名/Downloads。</summary>
    public string SftpRemoteDirectory { get; set; } = DefaultSftpRemoteDirectory;

}