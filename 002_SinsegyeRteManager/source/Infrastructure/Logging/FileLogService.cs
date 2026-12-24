using System.IO;
using System.Text;
using System.Text.Json;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace SinsegyeRteManager.Infrastructure.Logging;

/// <summary>文件日志服务接口：默认写入软件目录，可切换到用户指定目录并持久化。</summary>
public interface IFileLogService : IDisposable
{
    string DefaultDirectory { get; }
    string Directory { get; }
    string CurrentFilePath { get; }
    string ConfiguredDirectory { get; }
    void SetDirectory(string? directory);
    void Write(AppLogLevel level, string message);
    string ResolveDirectory(string? directory);
}

/// <summary>
/// 基于 Serilog + Serilog.Sinks.File 的日志落盘实现：
/// 按天滚动（SinsegyeRte-yyyyMMdd.log），保留最近 31 天，支持自定义目录并写入 config\settings.json。
/// </summary>
public sealed class FileLogService : IFileLogService
{
    private const int RetainedFileCount = 31;
    private const string SettingsDirectoryName = "config";
    private const string SettingsFileName = "settings.json";
    private const string LogDirectoryProperty = "LogDirectory";

    private readonly object _sync = new();
    private readonly string _filePrefix;
    private readonly string _settingsPath;
    private Logger _logger;
    private string _directory;
    private string _configuredDirectory;

    public FileLogService(string filePrefix)
    {
        _filePrefix = filePrefix;
        DefaultDirectory = Normalize(AppContext.BaseDirectory);
        _settingsPath = Path.Combine(DefaultDirectory, SettingsDirectoryName, SettingsFileName);

        string saved = LoadConfiguredDirectory();
        string initial = DefaultDirectory;
        if (saved.Length > 0)
        {
            try
            {
                string resolved = ResolveDirectory(saved);
                initial = resolved;
            }
            catch
            {
                saved = string.Empty;
            }
        }

        try
        {
            _logger = CreateLogger(initial);
            _directory = initial;
            _configuredDirectory = saved;
        }
        catch
        {
            // 保存的自定义目录不可用（磁盘/权限变化）时回退到软件目录，保证软件可启动
            _logger = CreateLogger(DefaultDirectory);
            _directory = DefaultDirectory;
            _configuredDirectory = string.Empty;
        }
    }

    public string DefaultDirectory { get; }

    public string Directory
    {
        get
        {
            lock (_sync)
            {
                return _directory;
            }
        }
    }

    public string ConfiguredDirectory
    {
        get
        {
            lock (_sync)
            {
                return _configuredDirectory;
            }
        }
    }

    public string CurrentFilePath => Path.Combine(Directory, $"{_filePrefix}-{DateTime.Now:yyyyMMdd}.log");

    public string ResolveDirectory(string? directory)
    {
        string text = (directory ?? string.Empty).Trim().Trim('"');
        return text.Length == 0 ? DefaultDirectory : Normalize(text);
    }

    public void SetDirectory(string? directory)
    {
        string resolved = ResolveDirectory(directory);
        bool isDefault = string.Equals(resolved, DefaultDirectory, StringComparison.OrdinalIgnoreCase);

        lock (_sync)
        {
            if (string.Equals(_directory, resolved, StringComparison.OrdinalIgnoreCase)
                && string.Equals(_configuredDirectory, isDefault ? string.Empty : resolved, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Logger newLogger = CreateLogger(resolved);
            Logger oldLogger = _logger;
            _logger = newLogger;
            _directory = resolved;
            _configuredDirectory = isDefault ? string.Empty : resolved;
            oldLogger.Dispose();
            SaveConfiguredDirectory(_configuredDirectory);
        }
    }

    public void Write(AppLogLevel level, string message)
    {
        lock (_sync)
        {
            try
            {
                _logger.Write(ToSerilogLevel(level), "{Message}", message);
            }
            catch
            {
                // 日志落盘失败不能影响主程序运行
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _logger.Dispose();
        }
    }

    private Logger CreateLogger(string directory)
    {
        System.IO.Directory.CreateDirectory(directory);

        // 提前验证目录可写，失败时让调用方回退而不是静默丢日志
        string probePath = Path.Combine(directory, $".log_write_test_{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probePath, string.Empty, Encoding.UTF8);
        File.Delete(probePath);

        return new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(directory, $"{_filePrefix}-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFileCount,
                shared: true,
                encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private static LogEventLevel ToSerilogLevel(AppLogLevel level) => level switch
    {
        AppLogLevel.Debug => LogEventLevel.Debug,
        AppLogLevel.Info => LogEventLevel.Information,
        AppLogLevel.Warn => LogEventLevel.Warning,
        AppLogLevel.Error => LogEventLevel.Error,
        _ => LogEventLevel.Information
    };

    private string LoadConfiguredDirectory()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return string.Empty;
            string json = File.ReadAllText(_settingsPath, Encoding.UTF8);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty(LogDirectoryProperty, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            {
                return (value.GetString() ?? string.Empty).Trim();
            }
        }
        catch
        {
            // 配置文件损坏时按默认目录处理
        }

        return string.Empty;
    }

    private void SaveConfiguredDirectory(string directory)
    {
        try
        {
            string? folder = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(folder)) System.IO.Directory.CreateDirectory(folder);
            var payload = new Dictionary<string, string> { [LogDirectoryProperty] = directory };
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        catch
        {
            // 配置写不进时不阻断日志目录自身的切换
        }
    }

    private static string Normalize(string path)
    {
        string full = Path.GetFullPath(path);
        return Path.TrimEndingDirectorySeparator(full);
    }
}