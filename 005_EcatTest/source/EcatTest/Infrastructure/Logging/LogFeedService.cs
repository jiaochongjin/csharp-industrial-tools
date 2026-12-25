using System.Windows;
using EcatTest.Services;
using Tools.Wpf.Common.Logging;

namespace EcatTest.Infrastructure.Logging;

/// <summary>日志总线实现：写文件服务 + 广播到 UI（确保 EntryAdded 在 UI 线程触发）。</summary>
public sealed class LogFeedService : ILogFeedService, IDisposable
{
    private const int MaxMemoryEntries = 2000;
    private readonly IFileLogService _fileLog;
    private readonly List<LogEntry> _entries = [];
    private readonly object _sync = new();

    public LogFeedService(IFileLogService fileLog)
    {
        _fileLog = fileLog;
    }

    public event Action<LogEntry>? EntryAdded;

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (_sync)
        {
            return _entries.ToList();
        }
    }

    public void Append(AppLogLevel level, string message)
    {
        DateTime now = DateTime.Now;
        _fileLog.Write(level, message);
        LogEntry entry = new(now, level, message);
        lock (_sync)
        {
            _entries.Add(entry);
            if (_entries.Count > MaxMemoryEntries)
            {
                _entries.RemoveRange(0, _entries.Count - MaxMemoryEntries);
            }
        }

        Action<LogEntry>? handler = EntryAdded;
        if (handler is null)
        {
            return;
        }

        Application? app = Application.Current;
        if (app is null || app.Dispatcher.CheckAccess())
        {
            handler(entry);
        }
        else
        {
            app.Dispatcher.BeginInvoke(() => handler(entry));
        }
    }

    public void Dispose()
    {
        // IFileLogService 的生命周期由 App 统一管理，这里不重复释放，避免双重 Dispose。
        EntryAdded = null;
    }
}