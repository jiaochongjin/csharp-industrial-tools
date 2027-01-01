using NetPortDebug.Core.Models;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.Services;

/// <summary>应用日志：写文件并通知界面日志页（线程安全，通知可能来自后台线程）。</summary>
public interface IAppLogService : IDisposable
{
    string DefaultDirectory { get; }
    string Directory { get; }
    string CurrentFilePath { get; }
    string ResolveDirectory(string? directory);
    void SetDirectory(string? directory);
    void Write(AppLogLevel level, string message);
    event Action<LogEntry>? LogWritten;
}

/// <summary>帧日志：集中收集各协议收发的数据帧，供抓包页统一查看（最新 500 条）。</summary>
public interface IFrameLogService
{
    System.Collections.ObjectModel.ObservableCollection<FrameRecord> Frames { get; }
    bool IsCaptureEnabled { get; set; }
    void AddFrame(string protocol, FrameDirection direction, string remote, ReadOnlySpan<byte> data, string summary = "", bool isError = false, string instance = "");
    void AddInfo(string protocol, string remote, string message, bool isError = false, string instance = "");
    void Clear();
}

/// <summary>应用设置服务：读写 config/settings.json。</summary>
public interface IAppSettingsService
{
    NetPortDebug.Infrastructure.Settings.AppSettings Current { get; }
    string? LastError { get; }
    void Save();
    void QueueSave();
}

/// <summary>选择本地文件夹（日志存储目录）。</summary>
public interface IFolderPickerService
{
    string? PickFolder(string title, string? initialDirectory);
}
