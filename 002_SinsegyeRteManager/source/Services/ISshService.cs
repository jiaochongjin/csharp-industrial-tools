using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Services;

/// <summary>
/// SSH 会话服务：负责连接、断开与远程命令执行。
/// </summary>
public interface ISshService : IDisposable
{
    bool IsConnected { get; }

    /// <summary>建立 SSH 连接（密码认证，兼容 keyboard-interactive）。</summary>
    Task ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken = default);

    /// <summary>断开连接并释放资源。</summary>
    void Disconnect();

    /// <summary>
    /// 执行一条命令。
    /// </summary>
    /// <param name="command">待执行的命令（可包含 sudo）。</param>
    /// <param name="sudoPassword">sudo 密码；为 null 时不使用 sudo。</param>
    Task<SshCommandResult> RunAsync(string command, string? sudoPassword, CancellationToken cancellationToken = default);

    /// <summary>通过 SFTP 上传本地文件到控制器（目标目录需已存在）。</summary>
    Task UploadFileAsync(string localFilePath, string remoteFilePath, CancellationToken cancellationToken = default);
}
