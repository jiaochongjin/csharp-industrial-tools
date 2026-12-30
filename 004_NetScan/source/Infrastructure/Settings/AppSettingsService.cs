using System.IO;
using System.Text;
using System.Text.Json;

namespace NetScan.Infrastructure.Settings;

/// <summary>应用设置读写（config/settings.json），保存主题与自定义日志目录。</summary>
public interface IAppSettingsService
{
    AppSettings Current { get; }

    /// <summary>上次读取/保存失败的信息；成功时为 null。</summary>
    string? LastError { get; }

    /// <summary>同步写入（仅用于启动/退出等必须立即落盘的场景）。</summary>
    void Save();

    /// <summary>把当前设置排队到后台合并写入，不阻塞 UI 线程；连续多次调用只写入最新状态。</summary>
    void QueueSave();

    /// <summary>异步写入当前设置，供 UI 命令 await 后检查 <see cref="LastError"/>。</summary>
    Task SaveAsync();
}

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly object _sync = new();
    private readonly SemaphoreSlim _fileGate = new(1, 1);
    private readonly SemaphoreSlim _saveSignal = new(0, 1);
    private readonly string _filePath;
    private readonly string _directory;
    private int _saveRequested;
    private bool _saveWorkerStarted;

    public AppSettingsService()
    {
        _directory = Path.Combine(AppContext.BaseDirectory, "config");
        _filePath = Path.Combine(_directory, "settings.json");
        Load();
    }

    public AppSettings Current { get; private set; } = new();

    public string? LastError { get; private set; }

    public void Save()
    {
        _fileGate.Wait();
        try
        {
            WriteToDisk();
            lock (_sync)
            {
                LastError = null;
            }
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                LastError = ex.Message;
            }
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public void QueueSave()
    {
        EnsureSaveWorker();
        Interlocked.Exchange(ref _saveRequested, 1);
        try
        {
            _saveSignal.Release();
        }
        catch (SemaphoreFullException)
        {
            // 已有待处理信号，后台循环会被唤醒并读取最新 _saveRequested。
        }
    }

    public Task SaveAsync() => WriteSnapshotAsync();

    private void EnsureSaveWorker()
    {
        if (_saveWorkerStarted)
        {
            return;
        }

        lock (_sync)
        {
            if (_saveWorkerStarted)
            {
                return;
            }

            _saveWorkerStarted = true;
        }

        _ = Task.Run(SaveWorkerLoopAsync);
    }

    private async Task SaveWorkerLoopAsync()
    {
        while (true)
        {
            await _saveSignal.WaitAsync().ConfigureAwait(false);
            while (Interlocked.Exchange(ref _saveRequested, 0) == 1)
            {
                await WriteSnapshotAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task WriteSnapshotAsync()
    {
        await _fileGate.WaitAsync().ConfigureAwait(false);
        try
        {
            string json;
            lock (_sync)
            {
                json = JsonSerializer.Serialize(Current, JsonOptions);
            }

            await Task.Run(() =>
            {
                Directory.CreateDirectory(_directory);
                string tempPath = _filePath + ".tmp";
                File.WriteAllText(tempPath, json, Utf8NoBom);
                File.Move(tempPath, _filePath, overwrite: true);
            }).ConfigureAwait(false);

            lock (_sync)
            {
                LastError = null;
            }
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                LastError = ex.Message;
            }
        }
        finally
        {
            _fileGate.Release();
        }
    }

    private void WriteToDisk()
    {
        string json;
        lock (_sync)
        {
            json = JsonSerializer.Serialize(Current, JsonOptions);
        }

        Directory.CreateDirectory(_directory);
        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json, Utf8NoBom);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    private void Load()
    {
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    Current = new AppSettings();
                    NormalizeConnectionDefaults(Current);
                    WriteToDisk();
                    LastError = null;
                    return;
                }

                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                Current = loaded ?? new AppSettings();
                if (NormalizeConnectionDefaults(Current))
                {
                    // 旧配置中的空值 / 无效默认目录在启动时立即修正并写回，无需先打开远程桌面页。
                    WriteToDisk();
                }
                LastError = null;
            }
            catch (Exception ex)
            {
                Current = new AppSettings();
                LastError = "读取设置失败，已使用默认值：" + ex.Message;
            }
        }
    }

    /// <summary>把缺失、空白或无效的远程桌面 / SFTP 参数补齐为默认值；返回是否有改动。</summary>
    private static bool NormalizeConnectionDefaults(AppSettings settings)
    {
        bool changed = false;

        if (string.IsNullOrWhiteSpace(settings.RemoteDesktopHost))
        {
            settings.RemoteDesktopHost = AppSettings.DefaultRemoteDesktopHost;
            changed = true;
        }

        if (settings.RemoteDesktopPort is < 1 or > 65535)
        {
            settings.RemoteDesktopPort = AppSettings.DefaultRemoteDesktopPort;
            changed = true;
        }

        if (string.IsNullOrEmpty(settings.RemoteDesktopPassword))
        {
            settings.RemoteDesktopPassword = AppSettings.DefaultRemoteDesktopPassword;
            changed = true;
        }

        if (settings.SftpPort is < 1 or > 65535)
        {
            settings.SftpPort = AppSettings.DefaultSftpPort;
            changed = true;
        }

        if (string.IsNullOrWhiteSpace(settings.SftpUsername))
        {
            settings.SftpUsername = AppSettings.DefaultSftpUsername;
            changed = true;
        }

        if (string.IsNullOrEmpty(settings.SftpPassword))
        {
            settings.SftpPassword = AppSettings.DefaultSftpPassword;
            changed = true;
        }

        string userName = settings.SftpUsername.Trim();
        string dir = (settings.SftpRemoteDirectory ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = userName.Equals("root", StringComparison.OrdinalIgnoreCase)
                ? "/root/Downloads"
                : $"/home/{userName}/Downloads";
        }
        else if ((dir == "/" || dir == "/home" || dir == "/home/")
                 && !userName.Equals("root", StringComparison.OrdinalIgnoreCase))
        {
            dir = $"/home/{userName}/Downloads";
        }

        if (!string.Equals(dir, settings.SftpRemoteDirectory, StringComparison.Ordinal))
        {
            settings.SftpRemoteDirectory = dir;
            changed = true;
        }

        return changed;
    }
}