using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Collections;
using NetPortDebug.Core.Models;
using NetPortDebug.Infrastructure.Settings;
using NetPortDebug.Services;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxLogEntries = 2000;

    private readonly IAppLogService _logService;
    private readonly IAppSettingsService _settings;
    private readonly IThemeService _themeService;
    private readonly IFolderPickerService _folderPicker;
    private bool _suppressLogFilter;
    private List<LogEntry>? _clearedLogsSnapshot;

    public MainViewModel(
        IAppLogService logService,
        IAppSettingsService settings,
        IThemeService themeService,
        IFolderPickerService folderPicker)
    {
        _logService = logService;
        _settings = settings;
        _themeService = themeService;
        _folderPicker = folderPicker;

        ThemeOptions = new[]
        {
            new ThemeOption("深色", AppThemeMode.Dark),
            new ThemeOption("浅色", AppThemeMode.Light),
            new ThemeOption("跟随系统", AppThemeMode.System)
        };
        _selectedThemeOption = ThemeOptions.FirstOrDefault(t => t.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];

        LogFilterPresets = new[]
        {
            new LogFilterPresetOption("全部", true, true, true, true),
            new LogFilterPresetOption("INFO 及以上（隐藏 DEBUG）", false, true, true, true),
            new LogFilterPresetOption("仅警告及以上（WARN+ERROR）", false, false, true, true),
            new LogFilterPresetOption("仅错误（ERROR）", false, false, false, true),
            new LogFilterPresetOption("自定义", false, false, false, false, isCustom: true)
        };
        _isDebugLogEnabled = _settings.Current.LogFilterDebug;
        _isInfoLogEnabled = _settings.Current.LogFilterInfo;
        _isWarnLogEnabled = _settings.Current.LogFilterWarn;
        _isErrorLogEnabled = _settings.Current.LogFilterError;
        _logKeyword = _settings.Current.LogFilterKeyword ?? string.Empty;
        _selectedLogFilterPreset = FindMatchingLogFilterPreset() ?? LogFilterPresets[^1];
        UpdateLogFilterSummary();

        Logs.CollectionChanged += (_, _) => UpdateStatusSummary();
        _logService.LogWritten += OnLogWritten;
        _logDirectoryText = _logService.Directory;
        _logFilePathText = _logService.CurrentFilePath;

        if (!string.IsNullOrEmpty(_settings.LastError))
        {
            AppendLog(AppLogLevel.Warn, _settings.LastError);
        }

        AppendLog(AppLogLevel.Info, $"网口调试工具 v{VersionText} 启动，日志目录：{_logService.Directory}");
        AppendLog(AppLogLevel.Debug, "协议栈全部基于开源库：FluentModbus / S7netplus / POmronFinsTCP.Net / McpX / libplctag / OPC UA .NET Standard / MQTTnet / TwinCAT.Ads / BACnet / SharpSnmpLib。");
    }

    public event Action<AppPage>? NavigationRequested;

    public string VersionText { get; } = ReadAppVersion();

    public string VersionDateText { get; } = "2027-01-01";

    public string VersionDisplayText => $"v{VersionText}";

    public string WindowTitle => $"网口调试工具 · NetPortDebug · v{VersionText}";

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public IReadOnlyList<LogFilterPresetOption> LogFilterPresets { get; }

    public RangeObservableCollection<LogEntry> Logs { get; } = new();

    public RangeObservableCollection<LogEntry> VisibleLogs { get; } = new();

    // ===== 状态栏 =====

    [ObservableProperty]
    private string _latestLogText = string.Empty;

    [ObservableProperty]
    private AppLogLevel _latestLogLevel = AppLogLevel.Info;

    [ObservableProperty]
    private string _statusSummaryText = string.Empty;

    // ===== 主题 =====

    [ObservableProperty]
    private ThemeOption _selectedThemeOption;

    partial void OnSelectedThemeOptionChanged(ThemeOption value)
    {
        if (value is null)
        {
            return;
        }

        _themeService.Apply(value.Mode);
        _settings.Current.Theme = value.Mode.ToString();
        _settings.QueueSave();
    }

    // ===== 日志页：目录 / 清空 / 撤销 =====

    [ObservableProperty]
    private string _logDirectoryText = string.Empty;

    [ObservableProperty]
    private string _logFilePathText = string.Empty;

    [ObservableProperty]
    private string _logClearNotice = string.Empty;

    [ObservableProperty]
    private bool _hasLogClearNotice;

    [RelayCommand]
    private void ApplyLogDirectory()
    {
        try
        {
            _logService.SetDirectory(LogDirectoryText);
            LogDirectoryText = _logService.Directory;
            _settings.Current.LogDirectory = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : _logService.Directory;
            _settings.QueueSave();
            LogFilePathText = _logService.CurrentFilePath;
            AppendLog(AppLogLevel.Info, $"日志目录已切换为：{_logService.Directory}");
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, $"切换日志目录失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private void SelectLogDirectory()
    {
        string? picked = _folderPicker.PickFolder("选择日志存储目录", LogDirectoryText);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            LogDirectoryText = picked;
            ApplyLogDirectory();
        }
    }

    [RelayCommand]
    private void ResetLogDirectory()
    {
        LogDirectoryText = string.Empty;
        ApplyLogDirectory();
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", _logService.Directory)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Warn, $"打开日志目录失败：{ex.Message}");
        }
    }

    [RelayCommand]
    private void ClearLogs()
    {
        if (Logs.Count == 0)
        {
            return;
        }

        _clearedLogsSnapshot = Logs.ToList();
        int clearedCount = Logs.Count;
        Logs.Clear();
        RefreshVisibleLogs();
        LogClearNotice = $"已清空 {clearedCount:N0} 条";
        HasLogClearNotice = true;
    }

    [RelayCommand]
    private void UndoClearLogs()
    {
        if (_clearedLogsSnapshot is null)
        {
            return;
        }

        Logs.ReplaceAll(_clearedLogsSnapshot);
        _clearedLogsSnapshot = null;
        RefreshVisibleLogs();
        DismissLogClearNotice();
    }

    [RelayCommand]
    private void DismissLogClearNotice()
    {
        HasLogClearNotice = false;
        LogClearNotice = string.Empty;
    }

    // ===== 日志筛选 =====

    [ObservableProperty]
    private bool _isDebugLogEnabled;

    [ObservableProperty]
    private bool _isInfoLogEnabled;

    [ObservableProperty]
    private bool _isWarnLogEnabled;

    [ObservableProperty]
    private bool _isErrorLogEnabled;

    [ObservableProperty]
    private string _logKeyword = string.Empty;

    [ObservableProperty]
    private LogFilterPresetOption _selectedLogFilterPreset;

    [ObservableProperty]
    private string _logFilterSummaryText = string.Empty;

    partial void OnIsDebugLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsInfoLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsWarnLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnIsErrorLogEnabledChanged(bool value) => HandleLogLevelFilterChanged();

    partial void OnLogKeywordChanged(string value)
    {
        if (_suppressLogFilter)
        {
            return;
        }

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    partial void OnSelectedLogFilterPresetChanged(LogFilterPresetOption value)
    {
        if (_suppressLogFilter || value is null || value.IsCustom)
        {
            return;
        }

        _suppressLogFilter = true;
        IsDebugLogEnabled = value.Debug;
        IsInfoLogEnabled = value.Info;
        IsWarnLogEnabled = value.Warn;
        IsErrorLogEnabled = value.Error;
        _suppressLogFilter = false;

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    [RelayCommand]
    private void ResetLogFilter()
    {
        _suppressLogFilter = true;
        IsDebugLogEnabled = true;
        IsInfoLogEnabled = true;
        IsWarnLogEnabled = true;
        IsErrorLogEnabled = true;
        LogKeyword = string.Empty;
        SelectedLogFilterPreset = LogFilterPresets[0];
        _suppressLogFilter = false;

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    private void HandleLogLevelFilterChanged()
    {
        if (_suppressLogFilter)
        {
            return;
        }

        LogFilterPresetOption matched = FindMatchingLogFilterPreset() ?? LogFilterPresets[^1];
        if (!ReferenceEquals(SelectedLogFilterPreset, matched))
        {
            _suppressLogFilter = true;
            SelectedLogFilterPreset = matched;
            _suppressLogFilter = false;
        }

        RefreshVisibleLogs();
        SaveLogFilterSettings();
    }

    private LogFilterPresetOption? FindMatchingLogFilterPreset() =>
        LogFilterPresets.FirstOrDefault(p => !p.IsCustom
            && p.Debug == IsDebugLogEnabled && p.Info == IsInfoLogEnabled && p.Warn == IsWarnLogEnabled && p.Error == IsErrorLogEnabled);

    private bool MatchesLogFilter(LogEntry entry)
    {
        bool levelMatched = entry.Level switch
        {
            AppLogLevel.Debug => IsDebugLogEnabled,
            AppLogLevel.Info => IsInfoLogEnabled,
            AppLogLevel.Warn => IsWarnLogEnabled,
            AppLogLevel.Error => IsErrorLogEnabled,
            _ => true
        };
        if (!levelMatched)
        {
            return false;
        }

        string keyword = (LogKeyword ?? string.Empty).Trim();
        return keyword.Length == 0 || entry.DisplayText.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshVisibleLogs()
    {
        VisibleLogs.ReplaceAll(Logs.Where(MatchesLogFilter));
        UpdateLogFilterSummary();
    }

    private void UpdateLogFilterSummary()
    {
        string levels = string.Join("/", new[]
        {
            IsDebugLogEnabled ? "DEBUG" : null,
            IsInfoLogEnabled ? "INFO" : null,
            IsWarnLogEnabled ? "WARN" : null,
            IsErrorLogEnabled ? "ERROR" : null
        }.Where(x => x is not null));
        if (levels.Length == 0)
        {
            levels = "无";
        }

        string keyword = (LogKeyword ?? string.Empty).Trim();
        LogFilterSummaryText = keyword.Length == 0
            ? $"显示 {VisibleLogs.Count} / {Logs.Count} 条 · {levels}"
            : $"显示 {VisibleLogs.Count} / {Logs.Count} 条 · {levels} · 关键字“{keyword}”";
    }

    private void SaveLogFilterSettings()
    {
        _settings.Current.LogFilterDebug = IsDebugLogEnabled;
        _settings.Current.LogFilterInfo = IsInfoLogEnabled;
        _settings.Current.LogFilterWarn = IsWarnLogEnabled;
        _settings.Current.LogFilterError = IsErrorLogEnabled;
        _settings.Current.LogFilterKeyword = LogKeyword ?? string.Empty;
        _settings.QueueSave();
    }

    // ===== 日志写入 =====

    public void AppendExternalLog(AppLogLevel level, string message) => _logService.Write(level, message);

    public void AppendLog(AppLogLevel level, string message) => _logService.Write(level, message);

    private void OnLogWritten(LogEntry entry)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            AppendLogEntryToUi(entry);
        }
        else
        {
            dispatcher.BeginInvoke(() => AppendLogEntryToUi(entry));
        }
    }

    private void AppendLogEntryToUi(LogEntry entry)
    {
        Logs.Add(entry);
        while (Logs.Count > MaxLogEntries)
        {
            LogEntry oldest = Logs[0];
            Logs.RemoveAt(0);
            if (VisibleLogs.Count > 0 && ReferenceEquals(VisibleLogs[0], oldest))
            {
                VisibleLogs.RemoveAt(0);
            }
        }

        if (MatchesLogFilter(entry))
        {
            VisibleLogs.Add(entry);
        }

        LatestLogText = entry.DisplayText;
        LatestLogLevel = entry.Level;
        UpdateLogFilterSummary();
        UpdateStatusSummary();
    }

    private void UpdateStatusSummary()
    {
        StatusSummaryText = $"日志 {Logs.Count} 条";
    }

    public void Shutdown()
    {
        _logService.LogWritten -= OnLogWritten;
        _settings.Save();
    }

    private static string ReadAppVersion()
    {
        var assembly = System.Reflection.Assembly.GetExecutingAssembly();
        string? info = assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            int plus = info.IndexOf('+');
            if (plus >= 0)
            {
                info = info[..plus];
            }

            return info;
        }

        return assembly.GetName().Version?.ToString() ?? "1.0.0.0";
    }
}
