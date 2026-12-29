using System.IO;
using System.Text;
using System.Text.Json;

namespace BatchPrinter.Infrastructure.Settings;

/// <summary>应用设置读写（config/settings.json），保存主题选择、日志目录与日志筛选状态。</summary>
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
                Directory.CreateDirectory(_directory);
                string tempPath = _filePath + ".tmp";
                string json = JsonSerializer.Serialize(Current, JsonOptions);
                File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                File.Move(tempPath, _filePath, overwrite: true);
                LastError = null;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }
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
                    LastError = null;
                    return;
                }

                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                Current = loaded ?? new AppSettings();
                LastError = null;
            }
            catch (Exception ex)
            {
                Current = new AppSettings();
                LastError = "读取设置失败，已使用默认值：" + ex.Message;
            }
        }
    }
}