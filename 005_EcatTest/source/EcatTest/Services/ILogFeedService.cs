using Tools.Wpf.Common.Logging;

namespace EcatTest.Services;

/// <summary>日志总线：汇总各服务写入的日志并在 UI 线程广播给日志页/状态栏。</summary>
public interface ILogFeedService
{
    event Action<LogEntry>? EntryAdded;

    IReadOnlyList<LogEntry> Snapshot();

    void Append(AppLogLevel level, string message);
}