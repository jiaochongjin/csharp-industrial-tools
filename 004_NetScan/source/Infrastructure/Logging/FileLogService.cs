using System.IO;
using System.Text;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace NetScan.Infrastructure.Logging;

/// <summary>文件日志服务接口：默认写入软件目录，可切换到用户指定目录。</summary>
public interface IFileLogService : IDisposable
{
    /// <summary>默认目录（软件所在目录）。</summary>
    string DefaultDirectory { get; }

    /// <summary>当前生效的日志目录（绝对路径）。</summary>
    string Directory { get; }

    /// <summary>当前正在写入的日志文件（按天滚动）。</summary>
    string CurrentFilePath { get; }

    /// <summary>切换日志目录；传空或空白表示恢复默认（软件目录）。目录不可写时抛出异常。</summary>
    void SetDirectory(string? directory);

    /// <summary>写入一条日志（线程安全，内部使用 Serilog 文件 Sink）。</summary>
    void Write(AppLogLevel level, string message);

    /// <summary>把用户输入路径规范化为绝对路径；空白表示默认目录。</summary>
    string ResolveDirectory(string? directory);
}

/// <summary>
/// 基于 Serilog + Serilog.Sinks.File 的日志落盘实现：
/// 按天滚动（NetScan-yyyyMMdd.log），保留最近 31 天。
/// </summary>
public sealed class FileLogService : IFileLogService
{
    private const string FilePrefix = "NetScan-";
    private const int RetainedFileCount = 31;
    private readonly object _sync = new();
    private Logger _logger;
    private string _directory;

    public FileLogService(string? initialDirectory)
    {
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
            if (!string.Equals(NormalizeOrEmpty(initialDirectory), resolved, StringComparison.OrdinalIgnoreCase))
            {
                _logger.Write(LogEventLevel.Warning, "无法使用配置的日志目录 {Directory}，已回退到软件目录 {Default}", initialDirectory, resolved);
            }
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

    public string CurrentFilePath => Path.Combine(Directory, $"{FilePrefix}{DateTime.Now:yyyyMMdd}.log");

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
            if (string.Equals(_directory, resolved, StringComparison.OrdinalIgnoreCase))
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

    private static Logger CreateLogger(string directory)
    {
        System.IO.Directory.CreateDirectory(directory);

        // 提前验证目录可写，失败时让调用方回退而不是静默丢日志
        string probePath = Path.Combine(directory, $".netscan_log_write_test_{Guid.NewGuid():N}.tmp");
        File.WriteAllText(probePath, string.Empty, Encoding.UTF8);
        File.Delete(probePath);

        return new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(directory, FilePrefix + ".log"),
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

    private static string NormalizeOrEmpty(string? path)
    {
        try
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty : Normalize(path.Trim().Trim('"'));
        }
        catch
        {
            return string.Empty;
        }
    }
}