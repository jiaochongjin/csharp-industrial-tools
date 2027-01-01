using System.Collections.ObjectModel;
using NetPortDebug.Core.Models;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.Services;

/// <summary>会话级日志包装：为每个调试会话实例附加实例标识（如 [M1]），实际仍写入统一日志。</summary>
public sealed class SessionLogService : IAppLogService
{
    private readonly IAppLogService _inner;
    private readonly string _tag;

    public SessionLogService(IAppLogService inner, string tag)
    {
        _inner = inner;
        _tag = tag;
    }

    public string DefaultDirectory => _inner.DefaultDirectory;

    public string Directory => _inner.Directory;

    public string CurrentFilePath => _inner.CurrentFilePath;

    public event Action<LogEntry>? LogWritten
    {
        add => _inner.LogWritten += value;
        remove => _inner.LogWritten -= value;
    }

    public string ResolveDirectory(string? directory) => _inner.ResolveDirectory(directory);

    public void SetDirectory(string? directory) => _inner.SetDirectory(directory);

    public void Write(AppLogLevel level, string message) => _inner.Write(level, $"[{_tag}] {message}");

    public void Dispose()
    {
        // 底层日志由主容器统一释放
    }
}

/// <summary>会话级帧日志包装：抓包记录标注所属实例，集中写入全局抓包列表。</summary>
public sealed class SessionFrameLogService : IFrameLogService
{
    private readonly IFrameLogService _inner;
    private readonly string _tag;

    public SessionFrameLogService(IFrameLogService inner, string tag)
    {
        _inner = inner;
        _tag = tag;
    }

    public ObservableCollection<FrameRecord> Frames => _inner.Frames;

    public bool IsCaptureEnabled
    {
        get => _inner.IsCaptureEnabled;
        set => _inner.IsCaptureEnabled = value;
    }

    public void AddFrame(string protocol, FrameDirection direction, string remote, ReadOnlySpan<byte> data, string summary = "", bool isError = false, string instance = "")
        => _inner.AddFrame(protocol, direction, remote, data, summary, isError, string.IsNullOrEmpty(instance) ? _tag : instance);

    public void AddInfo(string protocol, string remote, string message, bool isError = false, string instance = "")
        => _inner.AddInfo(protocol, remote, message, isError, string.IsNullOrEmpty(instance) ? _tag : instance);

    public void Clear() => _inner.Clear();
}
