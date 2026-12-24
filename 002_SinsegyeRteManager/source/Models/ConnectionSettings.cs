using CommunityToolkit.Mvvm.ComponentModel;

namespace SinsegyeRteManager.Models;

/// <summary>
/// 控制器 SSH 连接参数（默认值与现场设备保持一致）。
/// </summary>
public sealed partial class ConnectionSettings : ObservableObject
{
    [ObservableProperty]
    private string _host = "192.168.1.200";

    [ObservableProperty]
    private int _port = 2224;

    [ObservableProperty]
    private string _userName = "sinsegye";

    [ObservableProperty]
    private string _password = "1";

    /// <summary>连接断开后是否自动重连。</summary>
    [ObservableProperty]
    private bool _autoReconnect = true;

    /// <summary>自动重连间隔（秒），最小 5 秒。</summary>
    [ObservableProperty]
    private int _reconnectIntervalSeconds = 5;

    /// <summary>自动重连最大次数，0 表示一直尝试。</summary>
    [ObservableProperty]
    private int _reconnectMaxAttempts = 0;

    partial void OnReconnectIntervalSecondsChanged(int value)
    {
        if (value < 5)
        {
            ReconnectIntervalSeconds = 5;
        }
    }

    partial void OnReconnectMaxAttemptsChanged(int value)
    {
        if (value < 0)
        {
            ReconnectMaxAttempts = 0;
        }
    }

    public bool IsValid(out string? error)
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            error = "IP 地址不能为空。";
            return false;
        }

        if (Port is <= 0 or > 65535)
        {
            error = "端口必须在 1 ~ 65535 之间。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(UserName))
        {
            error = "用户名不能为空。";
            return false;
        }

        error = null;
        return true;
    }
}
