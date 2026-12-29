using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using BatchPrinter.Core.Collections;
using BatchPrinter.Core.Models;
using BatchPrinter.Core.Printing;
using BatchPrinter.Infrastructure.Settings;
using BatchPrinter.Services;
using BatchPrinter.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Tools.Wpf.Common.Logging;

namespace BatchPrinter.ViewModels;

/// <summary>
/// 主视图模型：只管界面状态、命令与交互编排；
/// 文档扫描、批量打印、报销识别、打印机枚举、主题、日志落盘、设置持久化都经 Service 接口调用下层。
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxLogEntries = 2000;

    private readonly IBatchPrintService _batchPrintService;
    private readonly IPrinterService _printerService;
    private readonly IDocumentScanService _documentScanService;
    private readonly IFileLogService _logService;
    private readonly IFolderPickerService _folderPicker;
    private readonly IThemeService _themeService;
    private readonly IAppSettingsService _appSettings;

    private CancellationTokenSource? _printCts;
    private CancellationTokenSource? _scanCts;
    private bool _suppressLogFilter;
    private List<LogEntry>? _clearedLogsSnapshot;
    private List<PrintJobItem>? _documentsSnapshot;

    public MainViewModel(
        IBatchPrintService batchPrintService,
        IPrinterService printerService,
        IDocumentScanService documentScanService,
        IFileLogService logService,
        IFolderPickerService folderPicker,
        IThemeService themeService,
        IAppSettingsService appSettings)
    {
        _batchPrintService = batchPrintService;
        _printerService = printerService;
        _documentScanService = documentScanService;
        _logService = logService;
        _folderPicker = folderPicker;
        _themeService = themeService;
        _appSettings = appSettings;

        ThemeOptions = new[]
        {
            new ThemeOption("深色", AppThemeMode.Dark),
            new ThemeOption("浅色", AppThemeMode.Light),
            new ThemeOption("跟随系统", AppThemeMode.System)
        };
        _selectedThemeOption = ThemeOptions.FirstOrDefault(t => t.Mode == _themeService.CurrentMode) ?? ThemeOptions[^1];

        LogFilterPresets = new[]
        {
            new LogFilterPresetOption("全部等级", true, true, true, true),
            new LogFilterPresetOption("INFO 及以上（隐藏 DEBUG）", false, true, true, true),
            new LogFilterPresetOption("警告与错误（WARN+ERROR）", false, false, true, true),
            new LogFilterPresetOption("仅错误（ERROR）", false, false, false, true),
            new LogFilterPresetOption("自定义", false, false, false, false, IsCustom: true)
        };
        AppSettings saved = _appSettings.Current;
        _isDebugLogEnabled = saved.LogFilterDebug;
        _isInfoLogEnabled = saved.LogFilterInfo;
        _isWarnLogEnabled = saved.LogFilterWarn;
        _isErrorLogEnabled = saved.LogFilterError;
        _logKeyword = saved.LogKeyword ?? string.Empty;
        _selectedLogFilterPreset = FindMatchingLogFilterPreset() ?? LogFilterPresets[^1];
        UpdateLogFilterSummary();

        Settings.PropertyChanged += (_, _) => OnPropertyChanged(nameof(SettingsSummaryText));
        Documents.CollectionChanged += OnDocumentsChanged;

        LogDirectoryText = _logService.Directory;
        UpdateLogDirectoryInfo();

        if (!string.IsNullOrEmpty(_appSettings.LastError))
        {
            AppendLog(AppLogLevel.Warn, _appSettings.LastError);
        }

        AppendLog(AppLogLevel.Info, $"批量打印工具 v{VersionText} 启动。");
        AppendLog(AppLogLevel.Debug, $"日志存储目录：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}");
        LoadPrinters();
        UpdateStatusSummary();
    }

    // ================= 集合与数据 =================

    public ObservableCollection<PrintJobItem> Documents { get; } = new();

    public ObservableCollection<string> Printers { get; } = new();

    public RangeObservableCollection<LogEntry> Logs { get; } = new();

    /// <summary>按当前日志筛选条件过滤后的日志列表（绑定到运行日志页）。</summary>
    public RangeObservableCollection<LogEntry> VisibleLogs { get; } = new();

    public PrintSettings Settings { get; } = new();

    /// <summary>打印设置摘要（份数 / 纸张 / 方向 / 双面），设置变更后即时刷新。</summary>
    public string SettingsSummaryText => $"份数 {Settings.Copies} · {Settings.PaperSize} · {Settings.OrientationText} · {Settings.Duplex}";

    // ================= 版本与标题 =================

    /// <summary>当前版本号：读程序集元数据，改 csproj 的 Version 即自动生效，界面不写死。</summary>
    public string VersionText { get; } = ReadAppVersion();

    /// <summary>当前版本的发布日期（版本升级时同步修改）。</summary>
    public string VersionDateText { get; } = "2026-12-29";

    /// <summary>带前缀的版本号，如 v1.7.3.3。</summary>
    public string VersionDisplayText => $"v{VersionText}";

    /// <summary>标题栏文本：软件名 · 英文名 · 版本号。</summary>
    public string WindowTitle => $"批量打印工具 · BatchPrinter · v{VersionText}";

    /// <summary>侧边栏搜索关键字：匹配页面名称与关键词，命中项保留并高亮，未命中项隐藏。</summary>
    [ObservableProperty]
    private string _navSearchText = string.Empty;

    // ================= 主题 =================

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    [ObservableProperty]
    private ThemeOption _selectedThemeOption = null!;

    partial void OnSelectedThemeOptionChanged(ThemeOption value)
    {
        if (value is null)
        {
            return;
        }

        _themeService.Apply(value.Mode);
        AppendLog(AppLogLevel.Info, $"界面主题已切换为：{value.DisplayName}");
    }

    // ================= 打印机与打印任务 =================

    [ObservableProperty]
    private string? _selectedPrinter;

    [ObservableProperty]
    private string _currentProgressText = "就绪";

    [ObservableProperty]
    private double _printProgress;

    [ObservableProperty]
    private bool _isPrinting;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private string _listCountText = "列表中有 0 个文档";

    /// <summary>报销打印：勾选后，识别为火车票 / 飞机票 / 专票的文档自动打印 2 份。</summary>
    [ObservableProperty]
    private bool _isReimbursePrint;

    [ObservableProperty]
    private string _documentNoticeText = string.Empty;

    [ObservableProperty]
    private bool _hasDocumentNotice;

    [ObservableProperty]
    private string _latestLogText = string.Empty;

    [ObservableProperty]
    private AppLogLevel _latestLogLevel;

    [ObservableProperty]
    private string _statusSummaryText = string.Empty;

    public bool IsIdle => !IsPrinting && !IsScanning;

    public string PrintButtonText => IsPrinting ? "正在打印…" : "开始打印";

    public string AddFolderButtonText => IsScanning ? "正在扫描…" : "添加文件夹";

    partial void OnSelectedPrinterChanged(string? value)
    {
        OpenPrinterPropertiesCommand.NotifyCanExecuteChanged();
        PrintCommand.NotifyCanExecuteChanged();
        UpdateStatusSummary();
    }

    partial void OnIsPrintingChanged(bool value) => OnBusyStateChanged();

    partial void OnIsScanningChanged(bool value) => OnBusyStateChanged();

    private void OnBusyStateChanged()
    {
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(PrintButtonText));
        OnPropertyChanged(nameof(AddFolderButtonText));
        PrintCommand.NotifyCanExecuteChanged();
        StopPrintCommand.NotifyCanExecuteChanged();
        AddDocumentsCommand.NotifyCanExecuteChanged();
        AddFolderCommand.NotifyCanExecuteChanged();
        OpenSettingsCommand.NotifyCanExecuteChanged();
        NotifyDocumentCommands();
        UpdateStatusSummary();
    }

    private void UpdateStatusSummary()
    {
        string printerText = string.IsNullOrEmpty(SelectedPrinter) ? "未选择打印机" : SelectedPrinter;
        int selectedCount = Documents.Count(d => d.IsSelected);
        string stateText = IsPrinting ? "正在打印" : IsScanning ? "正在扫描文件夹" : "空闲";
        StatusSummaryText = $"打印机 {printerText} · 文档 {Documents.Count} 个（已勾选 {selectedCount} 个） · {stateText} · {VersionDisplayText}";
    }

    private bool CanEditDocuments() => !IsPrinting && !IsScanning;

    private bool CanAddDocuments() => CanEditDocuments();

    private bool CanSelectAll() => CanEditDocuments() && Documents.Count > 0;

    private bool CanRemoveSelected() => CanEditDocuments() && Documents.Any(d => d.IsSelected);

    private bool CanClearAll() => CanEditDocuments() && Documents.Count > 0;

    private bool CanPrint() => CanEditDocuments() && !string.IsNullOrEmpty(SelectedPrinter) && Documents.Any(d => d.IsSelected);

    private bool CanStopPrint() => IsPrinting;

    private bool CanOpenPrinterProperties() => !string.IsNullOrEmpty(SelectedPrinter);

    private void NotifyDocumentCommands()
    {
        PrintCommand.NotifyCanExecuteChanged();
        SelectAllCommand.NotifyCanExecuteChanged();
        UnselectAllCommand.NotifyCanExecuteChanged();
        RemoveSelectedCommand.NotifyCanExecuteChanged();
        ClearAllCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanAddDocuments))]
    private void AddDocuments()
    {
        var dialog = new OpenFileDialog
        {
            Title = "添加文档",
            Multiselect = true,
            Filter = DocumentFormat.SupportedFilter
        };
        if (dialog.ShowDialog() == true)
        {
            AddFiles(dialog.FileNames.Select(f => (f, (string?)null)));
        }
    }

    [RelayCommand(CanExecute = nameof(CanAddDocuments))]
    private async Task AddFolderAsync()
    {
        IReadOnlyList<string> folders = _folderPicker.PickFolders("选择文件夹（可多选，自动包含子文件夹）", null, multiselect: true);
        if (folders.Count == 0)
        {
            return;
        }

        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        CancellationToken ct = _scanCts.Token;

        IsScanning = true;
        CurrentProgressText = "正在扫描文件夹…";
        try
        {
            IReadOnlyList<ScannedDocument> scanned = await _documentScanService.ScanAsync(folders, AppendLog, ct);
            if (scanned.Count == 0)
            {
                CurrentProgressText = "所选文件夹及其子文件夹下没有支持的文档格式";
                AppendLog(AppLogLevel.Warn, $"添加文件夹：所选文件夹及其子文件夹下没有支持的文档格式（支持 {DocumentFormat.SupportedSummary}）");
                return;
            }

            AddFiles(scanned.Select(s => (s.FilePath, (string?)s.SourceFolder)));
        }
        catch (OperationCanceledException)
        {
            CurrentProgressText = "已取消扫描文件夹";
            AppendLog(AppLogLevel.Warn, "已取消扫描文件夹。");
        }
        catch (Exception ex)
        {
            CurrentProgressText = "扫描文件夹失败：" + ex.Message;
            AppendLog(AppLogLevel.Error, "扫描文件夹失败：" + ex.Message);
        }
        finally
        {
            IsScanning = false;
        }
    }

    private void AddFiles(IEnumerable<(string File, string? Folder)> files)
    {
        int added = 0;
        foreach ((string file, string? folder) in files)
        {
            if (!File.Exists(file) || !DocumentFormat.IsSupported(file)) continue;
            if (Documents.Any(d => string.Equals(d.FilePath, file, StringComparison.OrdinalIgnoreCase))) continue;
            Documents.Add(new PrintJobItem(file, folder));
            added++;
        }

        Renumber();
        if (added > 0)
        {
            DismissDocumentNotice();
            if (!IsPrinting)
            {
                CurrentProgressText = $"已添加 {added} 个文档，点击「开始打印」";
            }

            AppendLog(AppLogLevel.Info, $"添加 {added} 个文档，当前共 {Documents.Count} 个");
        }
    }

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (PrintJobItem item in e.NewItems)
            {
                item.PropertyChanged += OnDocumentPropertyChanged;
            }
        }

        if (e.OldItems is not null)
        {
            foreach (PrintJobItem item in e.OldItems)
            {
                item.PropertyChanged -= OnDocumentPropertyChanged;
            }
        }

        NotifyDocumentCommands();
        UpdateStatusSummary();
    }

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrintJobItem.IsSelected))
        {
            NotifyDocumentCommands();
            UpdateStatusSummary();
        }
    }

    private void Renumber()
    {
        for (int i = 0; i < Documents.Count; i++)
        {
            Documents[i].Index = i + 1;
        }

        ListCountText = $"列表中有 {Documents.Count} 个文档";
        NotifyDocumentCommands();
        UpdateStatusSummary();
    }

    [RelayCommand(CanExecute = nameof(CanSelectAll))]
    private void SelectAll()
    {
        foreach (PrintJobItem d in Documents) d.IsSelected = true;
        UpdateStatusSummary();
    }

    [RelayCommand(CanExecute = nameof(CanSelectAll))]
    private void UnselectAll()
    {
        foreach (PrintJobItem d in Documents) d.IsSelected = false;
        UpdateStatusSummary();
    }

    [RelayCommand(CanExecute = nameof(CanRemoveSelected))]
    private void RemoveSelected()
    {
        List<PrintJobItem> removed = Documents.Where(d => d.IsSelected).ToList();
        if (removed.Count == 0)
        {
            return;
        }

        _documentsSnapshot = Documents.ToList();
        foreach (PrintJobItem d in removed)
        {
            Documents.Remove(d);
        }

        Renumber();
        AppendLog(AppLogLevel.Info, $"移除 {removed.Count} 个文档，剩余 {Documents.Count} 个");
        ShowDocumentNotice($"已移除 {removed.Count} 个文档（当前共 {Documents.Count} 个），可撤销。");
    }

    [RelayCommand(CanExecute = nameof(CanClearAll))]
    private void ClearAll()
    {
        int count = Documents.Count;
        if (count == 0)
        {
            return;
        }

        _documentsSnapshot = Documents.ToList();
        Documents.Clear();
        Renumber();
        CurrentProgressText = "就绪";
        AppendLog(AppLogLevel.Info, $"清空文档列表（{count} 个）");
        ShowDocumentNotice($"已清空文档列表中的 {count} 个文档，可撤销。");
    }

    [RelayCommand]
    private void UndoDocuments()
    {
        List<PrintJobItem>? snapshot = _documentsSnapshot;
        DismissDocumentNotice();
        if (snapshot is null || snapshot.Count == 0)
        {
            return;
        }

        Documents.Clear();
        foreach (PrintJobItem item in snapshot)
        {
            Documents.Add(item);
        }

        Renumber();
        CurrentProgressText = $"已恢复 {Documents.Count} 个文档，点击「开始打印」";
        AppendLog(AppLogLevel.Info, $"已撤销，恢复 {Documents.Count} 个文档");
    }

    [RelayCommand]
    private void DismissDocumentNotice()
    {
        _documentsSnapshot = null;
        HasDocumentNotice = false;
        DocumentNoticeText = string.Empty;
    }

    private void ShowDocumentNotice(string text)
    {
        DocumentNoticeText = text;
        HasDocumentNotice = true;
    }

    [RelayCommand(CanExecute = nameof(CanOpenPrinterProperties))]
    private void OpenPrinterProperties()
    {
        if (string.IsNullOrEmpty(SelectedPrinter))
        {
            return;
        }

        try
        {
            AppendLog(AppLogLevel.Info, $"打开打印机属性：{SelectedPrinter}");
            _printerService.OpenPrinterProperties(SelectedPrinter);
        }
        catch (Exception ex)
        {
            CurrentProgressText = "打开打印机属性失败：" + ex.Message;
            AppendLog(AppLogLevel.Error, $"打开打印机属性失败：{ex.Message}（请确认打印机驱动已正确安装）");
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditDocuments))]
    private void OpenSettings()
    {
        var vm = new PrintSettingsViewModel(Settings.Clone());
        var win = new PrintSettingsWindow
        {
            DataContext = vm,
            Owner = Application.Current.MainWindow
        };
        vm.CloseRequested += (_, ok) =>
        {
            if (ok)
            {
                Settings.CopyFrom(vm.Settings);
                AppendLog(AppLogLevel.Info, $"打印设置已更新：份数={Settings.Copies}，纸张={Settings.PaperSize}，方向={Settings.OrientationText}，双面={Settings.Duplex}，PDF 直接打印={(Settings.DirectPdf ? "是" : "否")}");
            }

            win.DialogResult = ok;
        };
        win.ShowDialog();
    }

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private async Task PrintAsync()
    {
        List<PrintJobItem> jobs = Documents.Where(d => d.IsSelected).ToList();
        if (jobs.Count == 0 || string.IsNullOrEmpty(SelectedPrinter))
        {
            return;
        }

        DismissDocumentNotice();
        _printCts?.Dispose();
        _printCts = new CancellationTokenSource();
        CancellationToken ct = _printCts.Token;
        string printer = SelectedPrinter;
        PrintSettings settings = Settings.Clone();

        IsPrinting = true;
        PrintProgress = 0;
        CurrentProgressText = $"正在打印第 1 个文档（共 {jobs.Count} 个）";
        AppendLog(AppLogLevel.Info, $"开始打印 {jobs.Count} 个文档 → {printer}（份数={settings.Copies}，纸张={settings.PaperSize}，{settings.OrientationText}，{settings.Duplex}）");

        var progress = new Progress<BatchPrintProgress>(OnPrintProgress);
        try
        {
            BatchPrintResult result = await _batchPrintService.PrintAsync(jobs, printer, settings, IsReimbursePrint, progress, AppendLog, ct);
            PrintProgress = result.Total == 0 ? 0 : 100.0 * (result.SuccessCount + result.FailedCount) / result.Total;
            CurrentProgressText = result.Cancelled
                ? $"已停止打印：成功 {result.SuccessCount} 个，失败 {result.FailedCount} 个"
                : $"打印完成：成功 {result.SuccessCount} 个，失败 {result.FailedCount} 个";
            AppendLog(result.Cancelled ? AppLogLevel.Warn : AppLogLevel.Info, result.Cancelled ? "用户停止打印" : "本次打印任务结束");
        }
        catch (OperationCanceledException)
        {
            CurrentProgressText = "已停止打印";
            AppendLog(AppLogLevel.Warn, "用户停止打印");
        }
        catch (Exception ex)
        {
            CurrentProgressText = "打印任务异常：" + ex.Message;
            AppendLog(AppLogLevel.Error, "打印任务异常：" + ex.Message);
        }
        finally
        {
            IsPrinting = false;
        }
    }

    private void OnPrintProgress(BatchPrintProgress progress)
    {
        PrintProgress = progress.Total == 0 ? 0 : 100.0 * progress.Completed / progress.Total;
        if (progress.CurrentIndex is int index)
        {
            CurrentProgressText = $"正在打印第 {index + 1} 个文档（共 {progress.Total} 个）";
        }
        else if (progress.Completed > 0 && progress.Completed < progress.Total)
        {
            CurrentProgressText = $"已处理 {progress.Completed} / {progress.Total} 个文档（成功 {progress.SuccessCount}，失败 {progress.FailedCount}）";
        }
    }

    [RelayCommand(CanExecute = nameof(CanStopPrint))]
    private void StopPrint() => _printCts?.Cancel();

    private void LoadPrinters()
    {
        Printers.Clear();
        IReadOnlyList<string> list = _printerService.GetPrinters(out string? defaultPrinter);
        foreach (string p in list)
        {
            Printers.Add(p);
        }

        SelectedPrinter = !string.IsNullOrEmpty(defaultPrinter) && Printers.Contains(defaultPrinter)
            ? defaultPrinter
            : Printers.FirstOrDefault();
        AppendLog(Printers.Count == 0 ? AppLogLevel.Warn : AppLogLevel.Info,
            Printers.Count == 0
                ? "未检测到可用打印机（请确认 Print Spooler 服务已启动，并已在 Windows 设置中添加打印机）"
                : $"检测到 {Printers.Count} 台打印机，当前选择：{SelectedPrinter}");
    }

    // ================= 日志目录 =================

    [ObservableProperty]
    private string _logDirectoryText = string.Empty;

    [ObservableProperty]
    private string _logDirectoryModeText = string.Empty;

    [ObservableProperty]
    private string _logFilePathText = string.Empty;

    [RelayCommand]
    private void ApplyLogDirectory()
    {
        string resolved;
        try
        {
            resolved = _logService.ResolveDirectory(LogDirectoryText);
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "日志目录路径无效：" + ex.Message);
            LogDirectoryText = _logService.Directory;
            return;
        }

        string previous = _logService.Directory;
        bool isDefault = string.Equals(resolved, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
        try
        {
            _logService.SetDirectory(isDefault ? null : resolved);
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, $"日志目录不可用（{resolved}）：{ex.Message}");
            LogDirectoryText = _logService.Directory;
            return;
        }

        _appSettings.Current.LogDirectory = isDefault ? string.Empty : _logService.Directory;
        _appSettings.Save();
        if (!string.IsNullOrEmpty(_appSettings.LastError))
        {
            AppendLog(AppLogLevel.Warn, "保存日志目录设置失败：" + _appSettings.LastError);
        }

        LogDirectoryText = _logService.Directory;
        UpdateLogDirectoryInfo();
        if (!string.Equals(previous, _logService.Directory, StringComparison.OrdinalIgnoreCase))
        {
            AppendLog(AppLogLevel.Info, $"日志存储目录已切换为：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}");
        }
        else
        {
            AppendLog(AppLogLevel.Debug, $"日志存储目录保持不变：{_logService.Directory}（{LogDirectoryModeText}）。");
        }
    }

    [RelayCommand]
    private void SelectLogDirectory()
    {
        string? picked = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            LogDirectoryText = picked;
            ApplyLogDirectory();
        }
    }

    [RelayCommand]
    private void ResetLogDirectory()
    {
        LogDirectoryText = _logService.DefaultDirectory;
        ApplyLogDirectory();
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        try
        {
            Directory.CreateDirectory(_logService.Directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_logService.Directory}\"") { UseShellExecute = true });
            AppendLog(AppLogLevel.Info, $"已打开日志目录：{_logService.Directory}");
        }
        catch (Exception ex)
        {
            AppendLog(AppLogLevel.Error, "打开日志目录失败：" + ex.Message);
        }
    }

    private void UpdateLogDirectoryInfo()
    {
        bool isDefault = string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
        LogDirectoryModeText = isDefault ? "当前：默认（软件所在目录）" : "当前：自定义目录";
        LogFilePathText = _logService.CurrentFilePath;
    }

    // ================= 运行日志（落盘 + 界面集合 + 筛选 + 清空撤销） =================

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
    private LogFilterPresetOption _selectedLogFilterPreset = null!;

    [ObservableProperty]
    private string _logFilterSummaryText = string.Empty;

    [ObservableProperty]
    private string _logClearNotice = string.Empty;

    [ObservableProperty]
    private bool _hasLogClearNotice;

    public IReadOnlyList<LogFilterPresetOption> LogFilterPresets { get; }

    /// <summary>写一条日志：先落盘（文件保留完整记录），再按当前线程切回界面线程加入界面集合。</summary>
    public void AppendLog(AppLogLevel level, string message)
    {
        _logService.Write(level, message);
        var entry = new LogEntry(DateTime.Now, level, message);

        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => AddLogEntry(entry));
        }
        else
        {
            AddLogEntry(entry);
        }
    }

    private void AddLogEntry(LogEntry entry)
    {
        Logs.Add(entry);
        while (Logs.Count > MaxLogEntries)
        {
            LogEntry oldest = Logs[0];
            Logs.RemoveAt(0);
            VisibleLogs.Remove(oldest);
        }

        if (MatchesLogFilter(entry))
        {
            VisibleLogs.Add(entry);
        }

        UpdateLogFilterSummary();
        LatestLogLevel = entry.Level;
        LatestLogText = entry.DisplayText;
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanClearLogs))]
    private void ClearLogs()
    {
        int clearedCount = Logs.Count;
        if (clearedCount == 0)
        {
            return;
        }

        _clearedLogsSnapshot = Logs.ToList();
        Logs.ReplaceAll(Array.Empty<LogEntry>());
        VisibleLogs.ReplaceAll(Array.Empty<LogEntry>());
        UpdateLogFilterSummary();
        LatestLogText = string.Empty;
        LatestLogLevel = AppLogLevel.Info;
        LogClearNotice = $"已清空当前显示的 {clearedCount:N0} 条日志（日志文件不受影响），可撤销。";
        HasLogClearNotice = true;
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    private bool CanClearLogs() => Logs.Count > 0;

    [RelayCommand]
    private void UndoClearLogs()
    {
        if (_clearedLogsSnapshot is null || _clearedLogsSnapshot.Count == 0)
        {
            DismissLogClearNotice();
            return;
        }

        List<LogEntry> merged = _clearedLogsSnapshot
            .Concat(Logs)
            .OrderBy(e => e.Timestamp)
            .ToList();
        if (merged.Count > MaxLogEntries)
        {
            merged = merged.Skip(merged.Count - MaxLogEntries).ToList();
        }

        Logs.ReplaceAll(merged);
        RefreshVisibleLogs();
        LogEntry? latest = Logs.LastOrDefault();
        LatestLogText = latest?.DisplayText ?? string.Empty;
        LatestLogLevel = latest?.Level ?? AppLogLevel.Info;
        DismissLogClearNotice();
        ClearLogsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void DismissLogClearNotice()
    {
        _clearedLogsSnapshot = null;
        HasLogClearNotice = false;
        LogClearNotice = string.Empty;
    }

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
        LogFilterPresets.FirstOrDefault(p => p.Matches(IsDebugLogEnabled, IsInfoLogEnabled, IsWarnLogEnabled, IsErrorLogEnabled));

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
        LogFilterSummaryText = $"显示 {VisibleLogs.Count:N0} / {Logs.Count:N0} 条";
    }

    private void SaveLogFilterSettings()
    {
        AppSettings settings = _appSettings.Current;
        settings.LogFilterDebug = IsDebugLogEnabled;
        settings.LogFilterInfo = IsInfoLogEnabled;
        settings.LogFilterWarn = IsWarnLogEnabled;
        settings.LogFilterError = IsErrorLogEnabled;
        settings.LogKeyword = LogKeyword ?? string.Empty;
        _appSettings.Save();
    }

    // ================= 退出清理 =================

    /// <summary>关闭窗口时中止正在进行的打印与扫描任务并释放取消令牌。</summary>
    public void Shutdown()
    {
        try
        {
            _printCts?.Cancel();
            _scanCts?.Cancel();
        }
        catch
        {
            // 退出阶段忽略取消失败
        }

        _printCts?.Dispose();
        _printCts = null;
        _scanCts?.Dispose();
        _scanCts = null;
    }

    private static string ReadAppVersion()
    {
        Assembly assembly = typeof(MainViewModel).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            int plusIndex = informational.IndexOf('+');
            return plusIndex > 0 ? informational[..plusIndex] : informational;
        }

        Version? version = assembly.GetName().Version;
        return version is null ? "0.0.0.0" : $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
    }
}