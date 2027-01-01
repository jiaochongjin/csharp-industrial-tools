using System.IO;
using System.Text.Json;
using NetPortDebug.Core.Models;

namespace NetPortDebug.Infrastructure.Settings;

using NetPortDebug.Core.Models;
using NetPortDebug.Services;

/// <summary>应用配置：config/settings.json（位于软件目录下），主题、日志目录与日志筛选持久化。</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = nameof(AppThemeMode.System);
    public string LogDirectory { get; set; } = string.Empty;
    public bool LogFilterDebug { get; set; } = true;
    public bool LogFilterInfo { get; set; } = true;
    public bool LogFilterWarn { get; set; } = true;
    public bool LogFilterError { get; set; } = true;
    public string LogFilterKeyword { get; set; } = string.Empty;
}

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _configPath;
    private readonly object _sync = new();
    private System.Threading.Timer? _saveTimer;
    private bool _savePending;

    public AppSettingsService()
    {
        string configDir = Path.Combine(AppContext.BaseDirectory, "config");
        _configPath = Path.Combine(configDir, "settings.json");
        Current = new AppSettings();
        try
        {
            if (File.Exists(_configPath))
            {
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_configPath), JsonOptions);
                if (loaded is not null)
                {
                    Current = loaded;
                }
            }
        }
        catch (Exception ex)
        {
            LastError = $"读取配置文件失败，已使用默认配置：{ex.Message}";
        }
    }

    public AppSettings Current { get; private set; }

    public string? LastError { get; }

    public void Save()
    {
        lock (_sync)
        {
            _savePending = false;
            try
            {
                string? dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempPath = _configPath + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(Current, JsonOptions));
                File.Move(tempPath, _configPath, overwrite: true);
            }
            catch
            {
                // 配置写入失败不能影响主程序
            }
        }
    }

    public void QueueSave()
    {
        lock (_sync)
        {
            _savePending = true;
            _saveTimer ??= new System.Threading.Timer(_ =>
            {
                bool shouldSave;
                lock (_sync)
                {
                    shouldSave = _savePending;
                }

                if (shouldSave)
                {
                    Save();
                }
            }, null, 500, Timeout.Infinite);
        }
    }
}
