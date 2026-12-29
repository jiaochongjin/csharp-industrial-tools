using System.IO;
using System.Text;
using System.Text.Json;

namespace NetScan.Infrastructure.Settings;

/// <summary>应用设置读写（config/settings.json），保存主题与自定义日志目录。</summary>
public interface IAppSettingsService
{
    AppSettings Current { get; }

    /// <summary>最近一次读取/保存失败的信息；成功时为 null。</summary>
    string? LastError { get; }

    void Save();
}

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _sync = new();
    private readonly string _filePath;
    private readonly string _directory;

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
        lock (_sync)
        {
            try
            {
                WriteToDisk();
                LastError = null;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }
    }

    private void WriteToDisk()
    {
        Directory.CreateDirectory(_directory);
        string tempPath = _filePath + ".tmp";
        string json = JsonSerializer.Serialize(Current, JsonOptions);
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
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