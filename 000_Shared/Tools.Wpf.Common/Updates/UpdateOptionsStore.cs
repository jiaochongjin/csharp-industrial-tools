using System.IO;
using System.Text.Json;

namespace Tools.Wpf.Common.Updates;

/// <summary>更新开关（公共持久化模型）：所有软件共用同一组字段，存于各软件目录 config\update-options.json。</summary>
public sealed class UpdateOptions
{
    /// <summary>自动检查：启动后自动检查一次更新。</summary>
    public bool AutoCheckOnStartup { get; set; } = true;

    /// <summary>自动下载更新：发现新版本后在后台自动下载（按流量计费的网络不自动下载）。</summary>
    public bool AutoDownloadUpdate { get; set; } = true;

    /// <summary>显示更新通知：发现新版本或下载完成时通过系统通知提醒。</summary>
    public bool ShowUpdateNotification { get; set; } = true;

    /// <summary>用户选择的更新下载目录；为空时使用默认目录 %LOCALAPPDATA%\{AppName}\updates\v版本\。</summary>
    public string DownloadDirectory { get; set; } = string.Empty;

    /// <summary>上次已通知的版本，同一版本只提醒一次。</summary>
    public string LastNotifiedUpdateVersion { get; set; } = string.Empty;
}

/// <summary>更新开关的本地存储：读写软件目录下 config\update-options.json，原子写入，失败不抛异常。</summary>
public sealed class UpdateOptionsStore
{
    private readonly string _filePath;

    public UpdateOptionsStore(string? baseDirectory = null)
    {
        string root = string.IsNullOrWhiteSpace(baseDirectory) ? AppContext.BaseDirectory : baseDirectory;
        _filePath = Path.Combine(root, "config", "update-options.json");
    }

    public string FilePath => _filePath;

    public UpdateOptions Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new UpdateOptions();
            }

            string json = File.ReadAllText(_filePath);
            UpdateOptions? loaded = JsonSerializer.Deserialize<UpdateOptions>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return loaded ?? new UpdateOptions();
        }
        catch
        {
            return new UpdateOptions();
        }
    }

    public bool Save(UpdateOptions options)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(options, new JsonSerializerOptions { WriteIndented = true });
            string tempPath = _filePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _filePath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }
}