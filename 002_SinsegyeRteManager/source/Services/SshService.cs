using System.Diagnostics;
using System.IO;
using Renci.SshNet;
using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 基于 SSH.NET（Renci.SshNet）的 SSH 会话实现。
/// 协议层（密钥交换、加密、认证、通道）全部交给成熟库，这里只做业务封装。
/// </summary>
public sealed class SshService : ISshService
{
    // 用退出码标记取回远程真实退出码，避免依赖不同版本的 ExitStatus 行为。
    private const string ExitCodeMarker = "__EXIT_CODE__:";

    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private SshClient? _client;
    private ConnectionInfo? _connectionInfo;

    public bool IsConnected => _client is { IsConnected: true };

    public async Task ConnectAsync(ConnectionSettings settings, CancellationToken cancellationToken = default)
    {
        if (!settings.IsValid(out var error))
        {
            throw new ArgumentException(error);
        }

        Disconnect();

        // 同时提供密码认证与 keyboard-interactive，兼容不同 sshd 的认证策略。
        var passwordAuth = new PasswordAuthenticationMethod(settings.UserName, settings.Password);
        var keyboardAuth = new KeyboardInteractiveAuthenticationMethod(settings.UserName);
        keyboardAuth.AuthenticationPrompt += (_, e) =>
        {
            foreach (var prompt in e.Prompts)
            {
                prompt.Response = settings.Password;
            }
        };

        var connectionInfo = new ConnectionInfo(settings.Host, settings.Port, settings.UserName, passwordAuth, keyboardAuth)
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        var client = new SshClient(connectionInfo)
        {
            KeepAliveInterval = TimeSpan.FromSeconds(30)
        };

        try
        {
            await Task.Run(client.Connect, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _client = client;
        _connectionInfo = connectionInfo;
    }

    public void Disconnect()
    {
        var client = _client;
        _client = null;
        _connectionInfo = null;

        if (client is null)
        {
            return;
        }

        try
        {
            if (client.IsConnected)
            {
                client.Disconnect();
            }
        }
        catch
        {
            // 断开阶段的异常无需上抛
        }
        finally
        {
            client.Dispose();
        }
    }

    public async Task<SshCommandResult> RunAsync(
        string command,
        string? sudoPassword,
        CancellationToken cancellationToken = default)
    {        var client = _client ?? throw new InvalidOperationException("SSH 尚未连接，请先连接控制器。");
        if (!client.IsConnected)
        {
            throw new InvalidOperationException("SSH 连接已断开，请重新连接。");
        }

        await _commandLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var payload = BuildPayload(command, sudoPassword);
            using var sshCommand = client.CreateCommand(payload);
            sshCommand.CommandTimeout = TimeSpan.FromSeconds(30);

            var (rawOutput, rawError) = await Task.Run(
                () =>
                {
                    var output = sshCommand.Execute();
                    return (output, sshCommand.Error);
                },
                cancellationToken).ConfigureAwait(false);

            stopwatch.Stop();

            var (output2, exitCode) = StripExitCode(rawOutput);
            return new SshCommandResult(command, exitCode, output2, rawError ?? string.Empty, stopwatch.Elapsed);
        }
        finally
        {
            stopwatch.Stop();
            _commandLock.Release();
        }
    }

    public async Task UploadFileAsync(
        string localFilePath,
        string remoteFilePath,
        CancellationToken cancellationToken = default)
    {
        var connectionInfo = _connectionInfo ?? throw new InvalidOperationException("SSH 尚未连接，请先连接控制器。");
        if (!File.Exists(localFilePath))
        {
            throw new FileNotFoundException("本地文件不存在：" + localFilePath, localFilePath);
        }

        var fileSize = new FileInfo(localFilePath).Length;

        await _commandLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(
                () =>
                {
                    using var sftp = new SftpClient(connectionInfo);
                    sftp.Connect();

                    using var stream = File.OpenRead(localFilePath);
                    sftp.UploadFile(stream, remoteFilePath, true);

                    sftp.Disconnect();
                },
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _commandLock.Release();
        }

        // 上传后校验大小，避免半包静默失败
        var check = await RunAsync($"stat -c %s {QuoteShell(remoteFilePath)}", null, cancellationToken)
            .ConfigureAwait(false);

        if (!check.Success || !long.TryParse(check.Output.Trim(), out var remoteSize) || remoteSize != fileSize)
        {
            throw new IOException($"上传校验失败：本地 {fileSize} 字节，远端 {check.Output.Trim()} 字节。");
        }
    }

    private static string QuoteShell(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static string BuildPayload(string command, string? sudoPassword)
    {
        // 有 sudo 密码时，用 printf 把密码喂给 sudo 的标准输入（-S 表示从 stdin 读密码），
        // 免去 TTY 交互；命令自带的 "sudo " 前缀会被去掉，避免出现 sudo 套 sudo。
        string body;
        if (string.IsNullOrEmpty(sudoPassword))
        {
            body = command;
        }
        else
        {
            var effective = command.Trim();
            if (effective.StartsWith("sudo ", StringComparison.Ordinal))
            {
                effective = effective["sudo ".Length..].TrimStart();
            }

            body = $"printf '%s\\n' {Quote(sudoPassword)} | sudo -S -p '' bash -lc {Quote(effective)}";
        }

        return $"{body}; echo {ExitCodeMarker}$?";
    }

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static (string Output, int ExitCode) StripExitCode(string rawOutput)
    {
        if (string.IsNullOrEmpty(rawOutput))
        {
            return (string.Empty, -1);
        }

        var lines = rawOutput.Replace("\r\n", "\n").Split('\n');
        var exitCode = -1;
        var kept = new List<string>(lines.Length);

        for (var i = lines.Length - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (line.StartsWith(ExitCodeMarker, StringComparison.Ordinal))
            {
                if (int.TryParse(line[ExitCodeMarker.Length..].Trim(), out var parsed))
                {
                    exitCode = parsed;
                }

                continue;
            }

            kept.Insert(0, line);
        }

        return (string.Join(Environment.NewLine, kept).TrimEnd(), exitCode);
    }

    public void Dispose()
    {
        Disconnect();
        _commandLock.Dispose();
    }
}
