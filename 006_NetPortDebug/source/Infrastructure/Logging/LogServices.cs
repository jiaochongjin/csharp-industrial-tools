using System.IO;
using System.Windows;
using NetPortDebug.Core.Models;
using NetPortDebug.Services;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.Infrastructure.Logging;

/// <summary>应用日志服务：委托给公共 FileLogService 落盘，并向界面广播日志条目。</summary>
public sealed class AppLogService : IAppLogService
{
    private readonly FileLogService _fileLog;

    public AppLogService(string filePrefix, string? initialDirectory)
    {
        _fileLog = new FileLogService(filePrefix, initialDirectory);
    }

    public event Action<LogEntry>? LogWritten;

    public string DefaultDirectory => _fileLog.DefaultDirectory;

    public string Directory => _fileLog.Directory;

    public string CurrentFilePath => _fileLog.CurrentFilePath;

    public string ResolveDirectory(string? directory) => _fileLog.ResolveDirectory(directory);

    public void SetDirectory(string? directory) => _fileLog.SetDirectory(directory);

    public void Write(AppLogLevel level, string message)
    {
        _fileLog.Write(level, message);
        LogWritten?.Invoke(new LogEntry(DateTime.Now, level, message));
    }

    public void Dispose() => _fileLog.Dispose();
}

/// <summary>帧日志服务：在 UI 线程维护帧列表，限制最多 500 条。</summary>
public sealed class FrameLogService : IFrameLogService
{
    private const int MaxFrames = 500;
    private long _seq;

    public System.Collections.ObjectModel.ObservableCollection<FrameRecord> Frames { get; } = new();

    public bool IsCaptureEnabled { get; set; } = true;

    public void AddFrame(string protocol, FrameDirection direction, string remote, ReadOnlySpan<byte> data, string summary = "", bool isError = false, string instance = "")
    {
        if (!IsCaptureEnabled)
        {
            return;
        }

        var record = new FrameRecord
        {
            Seq = Interlocked.Increment(ref _seq),
            Timestamp = DateTime.Now,
            Protocol = protocol,
            Instance = instance,
            Direction = direction,
            Remote = remote,
            Length = data.Length,
            Hex = Core.Codecs.ValueCodec.ToHex(data),
            Ascii = Core.Codecs.ValueCodec.ToAscii(data),
            Summary = summary,
            IsError = isError
        };
        RunOnUi(() =>
        {
            Frames.Add(record);
            while (Frames.Count > MaxFrames)
            {
                Frames.RemoveAt(0);
            }
        });
    }

    public void AddInfo(string protocol, string remote, string message, bool isError = false, string instance = "")
    {
        if (!IsCaptureEnabled)
        {
            return;
        }

        var record = new FrameRecord
        {
            Seq = Interlocked.Increment(ref _seq),
            Timestamp = DateTime.Now,
            Protocol = protocol,
            Instance = instance,
            Direction = FrameDirection.Info,
            Remote = remote,
            Summary = message,
            IsError = isError
        };
        RunOnUi(() =>
        {
            Frames.Add(record);
            while (Frames.Count > MaxFrames)
            {
                Frames.RemoveAt(0);
            }
        });
    }

    public void Clear() => RunOnUi(() => Frames.Clear());

    private static void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}
