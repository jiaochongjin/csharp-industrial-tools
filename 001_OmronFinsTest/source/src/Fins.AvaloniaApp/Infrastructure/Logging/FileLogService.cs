using System.IO;
using System.Text;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Fins.AvaloniaApp.Infrastructure.Logging;

/// <summary>日志等级：界面按等级着色，同时以对应级别写入文件。</summary>
public enum AppLogLevel
{
    Debug,
    Info,
    Warn,
    Error
}

/// <summary>界面日志条目：时间、等级、正文；DisplayText 用于日志列表显示。</summary>
public sealed class LogEntry
{
    public LogEntry(DateTime timestamp, AppLogLevel level, string message)
    {
        Timestamp = timestamp;
        Level = level;
        Message = message;
    }

    public DateTime Timestamp { get; }

    public AppLogLevel Level { get; }

    public string Message { get; }

    public string TimeText => Timestamp.ToString("HH:mm:ss.fff");

    public string LevelText => Level switch
    {
        AppLogLevel.Debug => "DEBUG",
        AppLogLevel.Info => "INFO",
        AppLogLevel.Warn => "WARN",
        AppLogLevel.Error => "ERROR",
        _ => "INFO"
    };

    public string DisplayText => $"{TimeText}  [{LevelText,-5}]  {Message}";
}

/// <summary>文件日志服务接口：默认写入软件目录，可切换到用户指定目录。</summary>
public interface IFileLogService : IDisposable
{
    string DefaultDirectory { get; }

    string Directory { get; }

    string CurrentFilePath { get; }

    void SetDirectory(string? directory);

    void Write(AppLogLevel level, string message);

    string ResolveDirectory(string? directory);
}

/// <summary>
/// 基于 Serilog + Serilog.Sinks.File 的跨平台日志落盘实现（Linux / Windows 通用）：
/// 按天滚动（{filePrefix}-yyyyMMdd.log），保留最近 31 天，默认写入软件所在目录。
/// </summary>
public sealed class FileLogService : IFileLogService
{
    private const int RetainedFileCount = 31;
    private readonly string _filePrefix;
    private readonly string _probePrefix;
    private readonly object _sync = new();
    private Logger _logger;
    private string _directory;

    public FileLogService(string filePrefix, string? initialDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(filePrefix))
        {
            throw new ArgumentException("日志文件名前缀不能为空。", nameof(filePrefix));
        }

        _filePrefix = filePrefix;
        _probePrefix = "." + filePrefix.ToLowerInvariant() + "_log_write_test_";
        DefaultDirectory = Normalize(AppContext.BaseDirectory);
        string resolved = DefaultDirectory;

        if (!string.IsNullOrWhiteSpace(initialDirectory))
        {
            try
            {
                resolved = ResolveDirectory(initialDirectory);
            }
            catch
            {
                resolved = DefaultDirectory;
            }
        }

        try
        {
            _logger = CreateLogger(resolved);
            _directory = resolved;
        }
        catch
        {
            resolved = DefaultDirectory;
            _logger = CreateLogger(resolved);
            _directory = resolved;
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

    public string CurrentFilePath => Path.Combine(Directory, $"{_filePrefix}-{DateTime.Now:yyyyMMdd}.log");

    public string ResolveDirectory(string? directory)
    {
        string text = (directory ?? string.Empty).Trim().Trim('"');
        return text.Length == 0 ? DefaultDirectory : Normalize(text);
    }

    public void SetDirectory(string? directory)
    {
        string resolved = ResolveDirectory(directory);
        lock (_sync)
        {
            if (string.Equals(_directory, resolved, StringComparison.Ordinal))
            {
                return;
            }

            Logger newLogger = CreateLogger(resolved);
            Logger oldLogger = _logger;
            _logger = newLogger;
            _directory = resolved;
            oldLogger.Dispose();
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

        string probePath = Path.Combine(directory, $"{_probePrefix}{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probePath, string.Empty, Encoding.UTF8);
        File.Delete(probePath);

        return new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(directory, $"{_filePrefix}-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFileCount,
                shared: true,
                buffered: false,
                flushToDiskInterval: TimeSpan.FromSeconds(1),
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

    private static string Normalize(string path)
    {
        string full = Path.GetFullPath(path);
        return Path.TrimEndingDirectorySeparator(full);
    }
}