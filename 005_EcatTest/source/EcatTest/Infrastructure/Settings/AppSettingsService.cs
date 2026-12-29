using System.IO;
using System.Text.Json;
using EcatTest.Core.Models;
using EcatTest.Services;

namespace EcatTest.Infrastructure.Settings;

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _configDir;
    private readonly string _configPath;

    public AppSettingsService()
    {
        _configDir = Path.Combine(AppContext.BaseDirectory, "config");
        _configPath = Path.Combine(_configDir, "settings.json");
        Current = Load();
        Normalize(Current);
    }

    public AppSettings Current { get; private set; }

    public string? LastError { get; private set; }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(_configDir);
            string json = JsonSerializer.Serialize(Current, JsonOptions);
            string tmp = _configPath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _configPath, overwrite: true);
            LastError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastError = $"保存配置失败：{ex.Message}";
        }
    }

    private AppSettings Load()
    {
        try
        {
            if (!File.Exists(_configPath))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(_configPath);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LastError = $"读取配置失败，已使用默认配置：{ex.Message}";
            return new AppSettings();
        }
    }

    private static void Normalize(AppSettings s)
    {
        if (!Enum.TryParse(s.Theme, ignoreCase: true, out AppThemeMode _))
        {
            s.Theme = nameof(AppThemeMode.System);
        }

        s.LogDirectory ??= "";
        s.LogKeyword ??= "";
        s.LastAdapterName ??= "";
        s.FrameCommandFilter = string.IsNullOrWhiteSpace(s.FrameCommandFilter) ? "全部" : s.FrameCommandFilter;
        if (s.CycleUs <= 0)
        {
            s.CycleUs = 1000;
        }

        if (s.SdoTimeoutMs is < 1 or > 60000)
        {
            s.SdoTimeoutMs = 1000;
        }

        if (s.FrameMaxRetained is < 100 or > 100000)
        {
            s.FrameMaxRetained = 5000;
        }

        if (s.FrameDirectionFilter is < 0 or > 2)
        {
            s.FrameDirectionFilter = 0;
        }
    }
}