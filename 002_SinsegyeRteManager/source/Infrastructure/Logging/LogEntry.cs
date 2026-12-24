namespace SinsegyeRteManager.Infrastructure.Logging;

/// <summary>日志等级：界面按等级着色，同时以对应级别写入文件。</summary>
public enum AppLogLevel
{
    Debug,
    Info,
    Warn,
    Error
}

/// <summary>界面日志条目：时间、等级、正文；DisplayText 用于日志列表显示与复制。</summary>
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

    public string DisplayText => $"[{TimeText}] [{LevelText}] {Message}";

    /// <summary>兼容界面或旧代码中的 Text 绑定。</summary>
    public string Text => DisplayText;
}