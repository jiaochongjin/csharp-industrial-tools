using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EcatTest.Core.Collections;
using EcatTest.Core.Models;
using EcatTest.Services;
using Tools.Wpf.Common.Logging;

namespace EcatTest.ViewModels;

public sealed partial class LogViewModel : ObservableObject
{
    private const int MaxEntries = 2000;
    private readonly IFileLogService _logService;
    private readonly IAppSettingsService _settings;
    private readonly ILogFeedService _feed;
    private readonly IFolderPickerService _folderPicker;
    private readonly List<LogEntry> _all = [];
    private bool _applyingPreset;
    private bool _suppressPersist;

    [ObservableProperty]
    private RangeObservableCollection<LogEntry> _visibleLogs = new();

    [ObservableProperty]
    private LogFilterPresetOption? _selectedLogFilterPreset;

    [ObservableProperty]
    private bool _isDebugLogEnabled;

    [ObservableProperty]
    private bool _isInfoLogEnabled;

    [ObservableProperty]
    private bool _isWarnLogEnabled;

    [ObservableProperty]
    private bool _isErrorLogEnabled;

    [ObservableProperty]
    private string _logKeyword = "";

    [ObservableProperty]
    private string _logFilterSummaryText = "";

    [ObservableProperty]
    private string _logDirectoryText = "";

    [ObservableProperty]
    private string _logDirectoryModeText = "";

    [ObservableProperty]
    private string _logFilePathText = "";

    [ObservableProperty]
    private string _logDirectoryMessage = "";

    [ObservableProperty]
    private string _latestLogText = "尚无日志";

    [ObservableProperty]
    private AppLogLevel _latestLogLevel = AppLogLevel.Info;

    public LogViewModel(
        IFileLogService logService,
        IAppSettingsService settings,
        ILogFeedService feed,
        IFolderPickerService folderPicker)
    {
        _logService = logService;
        _settings = settings;
        _feed = feed;
        _folderPicker = folderPicker;

        LogFilterPresets =
        [
            new LogFilterPresetOption("全部等级", true, true, true, true),
            new LogFilterPresetOption("INFO 及以上", false, true, true, true),
            new LogFilterPresetOption("警告与错误（WARN+ERROR）", false, false, true, true),
            new LogFilterPresetOption("仅错误（ERROR）", false, false, false, true),
            new LogFilterPresetOption("自定义", false, false, false, false)
        ];

        AppSettings s = settings.Current;
        _suppressPersist = true;
        _isDebugLogEnabled = s.LogFilterDebug;
        _isInfoLogEnabled = s.LogFilterInfo;
        _isWarnLogEnabled = s.LogFilterWarn;
        _isErrorLogEnabled = s.LogFilterError;
        _logKeyword = s.LogKeyword ?? "";
        _selectedLogFilterPreset = FindPresetOption(s.LogFilterDebug, s.LogFilterInfo, s.LogFilterWarn, s.LogFilterError);
        _suppressPersist = false;

        foreach (LogEntry entry in _feed.Snapshot())
        {
            _all.Add(entry);
        }

        RefreshDirectoryState(message: "");
        RefreshVisibleLogs();
        if (_all.Count > 0)
        {
            LogEntry last = _all[^1];
            LatestLogText = last.DisplayText;
            LatestLogLevel = last.Level;
        }

        _feed.EntryAdded += OnEntryAdded;
    }

    public IReadOnlyList<LogFilterPresetOption> LogFilterPresets { get; }

    partial void OnSelectedLogFilterPresetChanged(LogFilterPresetOption? value)
    {
        if (_applyingPreset || value is null || value.Name == "自定义")
        {
            return;
        }

        _applyingPreset = true;
        try
        {
            IsDebugLogEnabled = value.Debug;
            IsInfoLogEnabled = value.Info;
            IsWarnLogEnabled = value.Warn;
            IsErrorLogEnabled = value.Error;
        }
        finally
        {
            _applyingPreset = false;
        }

        RefreshVisibleLogs();
        PersistFilter();
    }

    partial void OnIsDebugLogEnabledChanged(bool value) => OnLevelFilterChanged();
    partial void OnIsInfoLogEnabledChanged(bool value) => OnLevelFilterChanged();
    partial void OnIsWarnLogEnabledChanged(bool value) => OnLevelFilterChanged();
    partial void OnIsErrorLogEnabledChanged(bool value) => OnLevelFilterChanged();

    partial void OnLogKeywordChanged(string value)
    {
        if (_suppressPersist)
        {
            return;
        }

        RefreshVisibleLogs();
        PersistFilter();
    }

    private void OnLevelFilterChanged()
    {
        if (_applyingPreset || _suppressPersist)
        {
            return;
        }

        _applyingPreset = true;
        try
        {
            SelectedLogFilterPreset = FindPresetOption(IsDebugLogEnabled, IsInfoLogEnabled, IsWarnLogEnabled, IsErrorLogEnabled);
        }
        finally
        {
            _applyingPreset = false;
        }

        RefreshVisibleLogs();
        PersistFilter();
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _all.Clear();
        VisibleLogs.ReplaceAll(Array.Empty<LogEntry>());
        UpdateSummary();
    }

    [RelayCommand]
    private void ResetLogFilter()
    {
        _suppressPersist = true;
        try
        {
            IsDebugLogEnabled = true;
            IsInfoLogEnabled = true;
            IsWarnLogEnabled = true;
            IsErrorLogEnabled = true;
            LogKeyword = "";
            SelectedLogFilterPreset = FindPresetOption(true, true, true, true);
        }
        finally
        {
            _suppressPersist = false;
        }

        RefreshVisibleLogs();
        PersistFilter();
    }

    [RelayCommand]
    private void ApplyLogDirectory()
    {
        ApplyDirectoryCore(LogDirectoryText);
    }

    [RelayCommand]
    private void SelectLogDirectory()
    {
        string? selected = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (string.IsNullOrWhiteSpace(selected))
        {
            return;
        }

        LogDirectoryText = selected;
        ApplyDirectoryCore(selected);
    }

    [RelayCommand]
    private void ResetLogDirectory()
    {
        LogDirectoryText = _logService.DefaultDirectory;
        ApplyDirectoryCore(_logService.DefaultDirectory);
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        try
        {
            string dir = _logService.Directory;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            LogDirectoryMessage = "打开目录失败：" + ex.Message;
            _feed.Append(AppLogLevel.Error, "打开日志目录失败：" + ex.Message);
        }
    }

    private void ApplyDirectoryCore(string? directory)
    {
        try
        {
            _logService.SetDirectory(string.IsNullOrWhiteSpace(directory) ? null : directory.Trim());
            RefreshDirectoryState(message: "日志目录已生效");
            string actual = _logService.Directory;
            bool isDefault = string.Equals(actual.TrimEnd('\\', '/'), _logService.DefaultDirectory.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            _settings.Current.LogDirectory = isDefault ? "" : actual;
            _settings.Save();
            _feed.Append(AppLogLevel.Info, $"日志目录已切换为：{actual}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            LogDirectoryMessage = "设置失败：" + ex.Message;
            LogDirectoryText = _logService.Directory;
            _feed.Append(AppLogLevel.Error, "切换日志目录失败：" + ex.Message);
        }
    }

    private void RefreshDirectoryState(string message)
    {
        string actual = _logService.Directory;
        LogDirectoryText = actual;
        LogDirectoryModeText = string.Equals(actual.TrimEnd('\\', '/'), _logService.DefaultDirectory.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)
            ? "默认：软件目录"
            : "自定义目录";
        LogFilePathText = _logService.CurrentFilePath;
        LogDirectoryMessage = message;
    }

    private void OnEntryAdded(LogEntry entry)
    {
        if (!Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.BeginInvoke(() => AddEntry(entry));
            return;
        }

        AddEntry(entry);
    }

    private void AddEntry(LogEntry entry)
    {
        _all.Add(entry);
        if (_all.Count > MaxEntries)
        {
            _all.RemoveRange(0, _all.Count - MaxEntries);
        }

        if (Matches(entry))
        {
            VisibleLogs.Add(entry);
            while (VisibleLogs.Count > MaxEntries)
            {
                VisibleLogs.RemoveAt(0);
            }
        }

        LatestLogLevel = entry.Level;
        LatestLogText = entry.DisplayText;
        UpdateSummary();
    }

    private void RefreshVisibleLogs()
    {
        List<LogEntry> matched = _all.Where(Matches).ToList();
        VisibleLogs.ReplaceAll(matched);
        UpdateSummary();
    }

    private bool Matches(LogEntry entry)
    {
        bool levelOk = entry.Level switch
        {
            AppLogLevel.Debug => IsDebugLogEnabled,
            AppLogLevel.Info => IsInfoLogEnabled,
            AppLogLevel.Warn => IsWarnLogEnabled,
            AppLogLevel.Error => IsErrorLogEnabled,
            _ => true
        };
        if (!levelOk)
        {
            return false;
        }

        string keyword = LogKeyword.Trim();
        return keyword.Length == 0 || entry.DisplayText.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateSummary()
    {
        LogFilterSummaryText = $"显示 {VisibleLogs.Count} / {_all.Count} 条日志";
    }

    private void PersistFilter()
    {
        if (_suppressPersist)
        {
            return;
        }

        AppSettings s = _settings.Current;
        s.LogFilterDebug = IsDebugLogEnabled;
        s.LogFilterInfo = IsInfoLogEnabled;
        s.LogFilterWarn = IsWarnLogEnabled;
        s.LogFilterError = IsErrorLogEnabled;
        s.LogKeyword = LogKeyword ?? "";
        _settings.Save();
    }

    private LogFilterPresetOption FindPresetOption(bool debug, bool info, bool warn, bool error)
    {
        foreach (LogFilterPresetOption option in LogFilterPresets)
        {
            if (option.Name != "自定义" && option.Matches(debug, info, warn, error))
            {
                return option;
            }
        }

        return LogFilterPresets.First(o => o.Name == "自定义");
    }
}