using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using BatchPrinter.Infrastructure;
using Tools.Wpf.Common.Logging;
using BatchPrinter.Infrastructure.Settings;
using BatchPrinter.Infrastructure.Theme;
using BatchPrinter.Models;
using BatchPrinter.Mvvm;
using BatchPrinter.Services;
using BatchPrinter.Views;
using Microsoft.Win32;

namespace BatchPrinter.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly PrintEngine _engine = new();
    private readonly AsyncRelayCommand _printCommand;
    private readonly IFileLogService _logService;
    private readonly IFolderPickerService _folderPicker;
    private readonly IThemeService _themeService;
    private readonly IAppSettingsService _appSettings;
    private CancellationTokenSource? _cts;

    // 日志筛选状态：默认全部显示，持久化到 config/settings.json
    private bool _logFilterDebug = true;
    private bool _logFilterInfo = true;
    private bool _logFilterWarn = true;
    private bool _logFilterError = true;
    private int _selectedLogPresetIndex;
    private string _logKeyword = string.Empty;
    private bool _updatingLogFilter;

    private string? _selectedPrinter;
    private string _currentProgressText = "就绪";
    private string _listCountText = "列表中有 0 个文档";
    private bool _isPrinting;
    private bool _isReimbursePrint;
    private string _logDirectoryText = string.Empty;
    private string _latestLogText = string.Empty;
    private AppLogLevel _latestLogLevel;
    private string _statusSummaryText = string.Empty;

    private const int MaxLogLines = 500;

    public MainViewModel(IFileLogService logService, IFolderPickerService folderPicker, IThemeService themeService, IAppSettingsService appSettings)
    {
        _logService = logService;
        _folderPicker = folderPicker;
        _themeService = themeService;
        _appSettings = appSettings;
        _logDirectoryText = _logService.Directory;

        Printers = new ObservableCollection<string>();
        Documents = new ObservableCollection<PrintJobItem>();
        Logs = new ObservableCollection<LogEntry>();
        Documents.CollectionChanged += OnDocumentsChanged;

        // 日志筛选：ICollectionView 过滤，只影响界面显示，不删除 Logs、不影响文件落盘与自动滚底
        AppSettings saved = _appSettings.Current;
        _logFilterDebug = saved.LogFilterDebug;
        _logFilterInfo = saved.LogFilterInfo;
        _logFilterWarn = saved.LogFilterWarn;
        _logFilterError = saved.LogFilterError;
        _logKeyword = saved.LogKeyword ?? string.Empty;
        _selectedLogPresetIndex = saved.LogFilterPreset is >= 0 and <= 3 ? saved.LogFilterPreset : 0;
        LogsView = CollectionViewSource.GetDefaultView(Logs);
        LogsView.Filter = FilterLogEntry;

        ClearLogsCommand = new RelayCommand(ClearLogs);
        ClearLogKeywordCommand = new RelayCommand(() => LogKeyword = string.Empty);
        ApplyLogDirectoryCommand = new RelayCommand(() => ApplyLogDirectoryInput(LogDirectoryText));
        SelectLogDirectoryCommand = new RelayCommand(SelectLogDirectory);
        ResetLogDirectoryCommand = new RelayCommand(() => ApplyLogDirectoryInput(_logService.DefaultDirectory, forceDefault: true));
        OpenLogDirectoryCommand = new RelayCommand(OpenLogDirectory);

        AddDocumentsCommand = new RelayCommand(AddDocuments);
        AddFolderCommand = new RelayCommand(AddFolder);
        PrinterPropertiesCommand = new RelayCommand(OpenPrinterProperties, () => !string.IsNullOrEmpty(SelectedPrinter));
        SettingsCommand = new RelayCommand(OpenSettings);
        _printCommand = new AsyncRelayCommand(PrintAsync, CanPrint);
        PrintCommand = _printCommand;
        StopCommand = new RelayCommand(StopPrint, () => IsPrinting);
        SelectAllCommand = new RelayCommand(() => SetAllSelected(true));
        UnselectAllCommand = new RelayCommand(() => SetAllSelected(false));
        RemoveSelectedCommand = new RelayCommand(RemoveSelected);
        ClearAllCommand = new RelayCommand(ClearAll);

        // 主题初始化由 App 启动时完成，这里只按当前主题选中下拉项（不触发保存）
        _selectedThemeOption = ThemeOptions.FirstOrDefault(o => o.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];

        AddLog("软件启动。", AppLogLevel.Info);
        AddLog($"日志存储目录：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}", AppLogLevel.Debug);
        LoadPrinters();
        UpdateStatusSummary();
    }

    public ObservableCollection<PrintJobItem> Documents { get; }
    public ObservableCollection<string> Printers { get; }
    public ObservableCollection<LogEntry> Logs { get; }
    public PrintSettings Settings { get; } = new();

    /// <summary>日志列表的筛选视图（等级多选 + 关键字），界面绑定该视图，Logs 集合本身保持完整。</summary>
    public ICollectionView LogsView { get; }

    /// <summary>日志快捷筛选组合：0 全部 / 1 仅警告及以上 / 2 仅错误 / 3 自定义。</summary>
    public IReadOnlyList<string> LogPresetOptions { get; } = new[] { "全部", "仅警告及以上", "仅错误", "自定义" };

    public bool LogFilterDebug
    {
        get => _logFilterDebug;
        set
        {
            if (!SetProperty(ref _logFilterDebug, value) || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveLogFilterSettings();
        }
    }

    public bool LogFilterInfo
    {
        get => _logFilterInfo;
        set
        {
            if (!SetProperty(ref _logFilterInfo, value) || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveLogFilterSettings();
        }
    }

    public bool LogFilterWarn
    {
        get => _logFilterWarn;
        set
        {
            if (!SetProperty(ref _logFilterWarn, value) || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveLogFilterSettings();
        }
    }

    public bool LogFilterError
    {
        get => _logFilterError;
        set
        {
            if (!SetProperty(ref _logFilterError, value) || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveLogFilterSettings();
        }
    }

    /// <summary>快捷筛选下拉选中项；选择“全部 / 仅警告及以上 / 仅错误”时同步勾选等级复选框。</summary>
    public int SelectedLogPresetIndex
    {
        get => _selectedLogPresetIndex;
        set
        {
            if (!SetProperty(ref _selectedLogPresetIndex, value) || _updatingLogFilter)
            {
                return;
            }

            if (value is >= 0 and <= 2)
            {
                ApplyLogPreset(value);
                return;
            }

            SaveLogFilterSettings();
        }
    }

    /// <summary>日志关键字过滤内容（不区分大小写，即时生效）。</summary>
    public string LogKeyword
    {
        get => _logKeyword;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref _logKeyword, value))
            {
                return;
            }

            RefreshLogsView();
            SaveLogFilterSettings();
        }
    }

    private void RefreshLogsView() => LogsView.Refresh();

    /// <summary>ICollectionView 过滤谓词：等级多选 + 关键字（只匹配日志正文，不区分大小写）。</summary>
    private bool FilterLogEntry(object item)
    {
        if (item is not LogEntry entry)
        {
            return false;
        }

        bool levelVisible = entry.Level switch
        {
            AppLogLevel.Debug => LogFilterDebug,
            AppLogLevel.Info => LogFilterInfo,
            AppLogLevel.Warn => LogFilterWarn,
            AppLogLevel.Error => LogFilterError,
            _ => true
        };
        if (!levelVisible)
        {
            return false;
        }

        string keyword = (LogKeyword ?? string.Empty).Trim();


        return keyword.Length == 0 || entry.Message.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>根据当前勾选的等级反推快捷组合：全部 / 仅警告及以上 / 仅错误 / 自定义。</summary>
    private void SyncLogPresetFromFilters()
    {
        int preset = LogFilterDebug && LogFilterInfo && LogFilterWarn && LogFilterError ? 0
            : !LogFilterDebug && !LogFilterInfo && LogFilterWarn && LogFilterError ? 1
            : !LogFilterDebug && !LogFilterInfo && !LogFilterWarn && LogFilterError ? 2
            : 3;

        _updatingLogFilter = true;
        try
        {
            SelectedLogPresetIndex = preset;
        }
        finally
        {
            _updatingLogFilter = false;
        }
    }

    /// <summary>应用快捷组合：0 全部、1 仅警告及以上（WARN + ERROR）、2 仅错误（ERROR）。</summary>
    private void ApplyLogPreset(int preset)
    {
        _updatingLogFilter = true;
        try
        {
            LogFilterDebug = preset == 0;
            LogFilterInfo = preset == 0;
            LogFilterWarn = preset is 0 or 1;
            LogFilterError = true;
        }
        finally
        {
            _updatingLogFilter = false;
        }

        RefreshLogsView();
        SaveLogFilterSettings();
    }

    /// <summary>把当前筛选状态写入 config/settings.json（保留主题等其它设置不变）。</summary>
    private void SaveLogFilterSettings()
    {
        AppSettings settings = _appSettings.Current;
        settings.LogFilterDebug = LogFilterDebug;
        settings.LogFilterInfo = LogFilterInfo;
        settings.LogFilterWarn = LogFilterWarn;
        settings.LogFilterError = LogFilterError;
        settings.LogKeyword = LogKeyword;
        settings.LogFilterPreset = SelectedLogPresetIndex;
        _appSettings.Save();
    }

    // ---------------- 主题 ----------------

    /// <summary>主题下拉选项：深色 / 浅色 / 跟随系统。</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } = new[]
    {
        new ThemeOption("深色", AppThemeMode.Dark),
        new ThemeOption("浅色", AppThemeMode.Light),
        new ThemeOption("跟随系统", AppThemeMode.System)
    };

    private ThemeOption? _selectedThemeOption;
    public ThemeOption? SelectedThemeOption
    {
        get => _selectedThemeOption;
        set
        {
            if (SetProperty(ref _selectedThemeOption, value) && value is not null)
            {
                _themeService.Apply(value.Mode);
                AddLog($"界面主题已切换为：{value.DisplayName}", AppLogLevel.Info);
            }
        }
    }

    public string LatestLogText
    {
        get => _latestLogText;
        set => SetProperty(ref _latestLogText, value);
    }

    public AppLogLevel LatestLogLevel
    {
        get => _latestLogLevel;
        set => SetProperty(ref _latestLogLevel, value);
    }

    /// <summary>底部状态栏右侧：打印机、文档数量、打印状态与版本号汇总。</summary>
    public string StatusSummaryText
    {
        get => _statusSummaryText;
        set => SetProperty(ref _statusSummaryText, value);
    }

    /// <summary>窗口标题：软件名 · 英文名 · 版本号（随程序集版本自动更新）。</summary>
    public string WindowTitle => $"批量打印工具 · BatchPrinter · {AppVersion}";

    public string AppVersion
    {
        get
        {
            var raw = System.Reflection.Assembly.GetExecutingAssembly()
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
                .FirstOrDefault()?.InformationalVersion ?? "1.0.0";
            // 去掉 SourceLink 追加的 “+提交哈希” 构建元数据，只保留四段版本号
            var plusIndex = raw.IndexOf('+');
            return "v" + (plusIndex >= 0 ? raw[..plusIndex] : raw);
        }
    }

    private void UpdateStatusSummary()
    {
        var printerText = string.IsNullOrEmpty(SelectedPrinter) ? "未选择打印机" : SelectedPrinter;
        var selectedCount = Documents.Count(d => d.IsSelected);
        var stateText = IsPrinting ? "正在打印" : "空闲";
        StatusSummaryText = $"打印机 {printerText} · 文档 {Documents.Count} 个（已勾选 {selectedCount} 个） · {stateText} · {AppVersion}";
    }

    /// <summary>报销打印：勾选后，文件名含火车票/飞机票/专票关键字的文档自动打印 2 份。</summary>
    public bool IsReimbursePrint
    {
        get => _isReimbursePrint;
        set => SetProperty(ref _isReimbursePrint, value);
    }

    private static readonly string[] TrainKeywords = { "火车票", "铁路", "12306", "车票" };
    private static readonly string[] FlightKeywords = { "飞机票", "机票", "航空", "航班", "电子客票" };
    private static readonly string[] SpecialInvoiceKeywords = { "专票", "增值税专用发票", "专用发票" };

    private static readonly string[] InvoiceTextKeywords = { "增值税专用发票", "专用发票", "专票" };
    private static readonly string[] TrainTextKeywords = { "铁路电子客票", "火车票", "12306", "中国铁路", "铁路客票" };
    private static readonly string[] FlightTextKeywords = { "航空运输电子客票行程单", "电子客票", "民航", "机票", "飞机票", "航班" };

    /// <summary>根据文件名识别报销票据类型，返回 火车票 / 飞机票 / 专票，未命中返回 null。</summary>
    private static string? DetectReimburseTypeByFileName(string fileName)
    {
        if (TrainKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "火车票";
        if (FlightKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "飞机票";
        if (SpecialInvoiceKeywords.Any(k => fileName.Contains(k, StringComparison.OrdinalIgnoreCase))) return "专票";
        return null;
    }

    private static string? DetectReimburseTypeByText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        // 去掉所有空白，兼容 PDF 提取出的字符间带空格/换行的情况
        var compact = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "");
        if (InvoiceTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "专票";
        if (TrainTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "火车票";
        if (FlightTextKeywords.Any(k => compact.Contains(k, StringComparison.OrdinalIgnoreCase))) return "飞机票";
        return null;
    }

    /// <summary>优先扫描 PDF 文本内容识别火车票/飞机票/专票；非 PDF 或文本未命中时回退文件名关键字。</summary>
    private static async Task<string?> DetectReimburseTypeAsync(PrintJobItem item, CancellationToken ct)
    {
        if (PrintEngine.IsPdf(item.FilePath))
        {
            try
            {
                var text = await Task.Run(() => PdfTextExtractor.ExtractText(item.FilePath), ct).ConfigureAwait(false);
                var byText = DetectReimburseTypeByText(text);
                if (byText is not null) return byText + "（PDF内容）";
            }
            catch (OperationCanceledException) { throw; }
            catch { /* PDF 文本提取失败时回退文件名判断 */ }
        }
        return DetectReimburseTypeByFileName(item.FileName);
    }

    public RelayCommand ClearLogsCommand { get; }
    public RelayCommand ClearLogKeywordCommand { get; }
    public RelayCommand ApplyLogDirectoryCommand { get; }
    public RelayCommand SelectLogDirectoryCommand { get; }
    public RelayCommand ResetLogDirectoryCommand { get; }
    public RelayCommand OpenLogDirectoryCommand { get; }

    public string LogDirectoryText
    {
        get => _logDirectoryText;
        set => SetProperty(ref _logDirectoryText, value);
    }

    public string LogDirectoryModeText =>
        string.Equals(_logService.Directory, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase)
            ? "默认：软件目录"
            : "自定义目录";

    public string LogFilePathText
    {
        get
        {
            try
            {
                return _logService.CurrentFilePath;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    public void AddLog(string message, AppLogLevel level = AppLogLevel.Info)
    {
        // 日志先落盘（文件保留完整记录），界面最多保留最近 MaxLogLines 条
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
        while (Logs.Count > MaxLogLines) Logs.RemoveAt(0);

        LatestLogText = entry.DisplayText;
        LatestLogLevel = entry.Level;
    }

    // ---------------- 退出清理 ----------------

    /// <summary>关闭窗口时中止正在进行的打印任务并释放取消令牌。</summary>
    public void Shutdown()
    {
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // 退出阶段忽略取消失败
        }

        _cts?.Dispose();
        _cts = null;
    }

    private void ClearLogs()
    {
        Logs.Clear();
        AddLog("日志已清空。", AppLogLevel.Info);
    }

    private void SelectLogDirectory()
    {
        string? picked = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            ApplyLogDirectoryInput(picked);
        }
    }

    private void OpenLogDirectory()
    {
        try
        {
            string directory = _logService.Directory;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"") { UseShellExecute = true });
            AddLog($"已打开日志目录：{directory}", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            AddLog("打开日志目录失败：" + ex.Message, AppLogLevel.Error);
        }
    }

    private void ApplyLogDirectoryInput(string? directory, bool forceDefault = false)
    {
        string resolved;
        try
        {
            resolved = forceDefault ? _logService.DefaultDirectory : _logService.ResolveDirectory(directory);
        }
        catch (Exception ex)
        {
            AddLog("日志目录路径无效：" + ex.Message, AppLogLevel.Error);
            LogDirectoryText = _logService.Directory;
            return;
        }

        string previous = _logService.Directory;
        try
        {
            _logService.SetDirectory(forceDefault || string.Equals(resolved, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase)
                ? null
                : resolved);
        }
        catch (Exception ex)
        {
            AddLog($"日志目录不可用（{resolved}）：{ex.Message}", AppLogLevel.Error);
            LogDirectoryText = _logService.Directory;
            return;
        }

        LogDirectoryText = _logService.Directory;
        OnPropertyChanged(nameof(LogDirectoryModeText));
        OnPropertyChanged(nameof(LogFilePathText));
        if (!string.Equals(previous, _logService.Directory, StringComparison.OrdinalIgnoreCase))
        {
            AddLog($"日志存储目录已切换为：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}", AppLogLevel.Info);
        }
        else
        {
            AddLog($"日志存储目录保持不变：{_logService.Directory}（{LogDirectoryModeText}）。", AppLogLevel.Debug);
        }
    }

    
    public string? SelectedPrinter
    {
        get => _selectedPrinter;
        set
        {
            if (SetProperty(ref _selectedPrinter, value))
            {
                PrinterPropertiesCommand.RaiseCanExecuteChanged();
                _printCommand.RaiseCanExecuteChanged();
                UpdateStatusSummary();
            }
        }
    }

    public string CurrentProgressText
    {
        get => _currentProgressText;
        set => SetProperty(ref _currentProgressText, value);
    }

    public string ListCountText
    {
        get => _listCountText;
        set => SetProperty(ref _listCountText, value);
    }

    public bool IsPrinting
    {
        get => _isPrinting;
        private set
        {
            if (!SetProperty(ref _isPrinting, value)) return;
            StopCommand.RaiseCanExecuteChanged();
            _printCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(IsIdle));
            UpdateStatusSummary();
        }
    }

    public bool IsIdle => !IsPrinting;

    public ICommand AddDocumentsCommand { get; }
    public ICommand AddFolderCommand { get; }
    public RelayCommand PrinterPropertiesCommand { get; }
    public RelayCommand SettingsCommand { get; }
    public AsyncRelayCommand PrintCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand UnselectAllCommand { get; }
    public RelayCommand RemoveSelectedCommand { get; }
    public RelayCommand ClearAllCommand { get; }

    private void LoadPrinters()
    {
        Printers.Clear();
        var list = PrinterService.GetPrinters(out var defaultPrinter);
        foreach (var p in list) Printers.Add(p);
        SelectedPrinter = !string.IsNullOrEmpty(defaultPrinter) && Printers.Contains(defaultPrinter)
            ? defaultPrinter
            : Printers.FirstOrDefault();
        AddLog(Printers.Count == 0
            ? "未检测到可用打印机（请确认 Print Spooler 服务已启动）"
            : $"检测到 {Printers.Count} 台打印机，当前选择：{SelectedPrinter}",
            Printers.Count == 0 ? AppLogLevel.Warn : AppLogLevel.Info);
    }

    private void AddDocuments()
    {
        if (IsPrinting) return;
        var dlg = new OpenFileDialog
        {
            Title = "添加文档",
            Multiselect = true,
            Filter = PrintEngine.SupportedFilter
        };
        if (dlg.ShowDialog() == true)
        {
            AddFiles(dlg.FileNames, sourceFolder: null);
        }
    }

    private void AddFolder()
    {
        if (IsPrinting) return;
        var folders = _folderPicker.PickFolders("选择文件夹（可多选，自动包含子文件夹）", null, multiselect: true);
        if (folders.Count == 0) return;

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            ReturnSpecialDirectories = false
        };

        var all = new List<(string File, string? Folder)>();
        foreach (var folder in folders)
        {
            try
            {
                var files = Directory.EnumerateFiles(folder, "*", options)
                    .Where(PrintEngine.IsSupported)
                    .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                all.AddRange(files.Select(f => (f, (string?)folder)));
                AddLog($"扫描文件夹“{folder}”（含子文件夹）：找到 {files.Count} 个支持文档");
            }
            catch (Exception ex)
            {
                AddLog($"扫描文件夹“{folder}”失败：{ex.Message}", AppLogLevel.Error);
            }
        }

        if (all.Count == 0)
        {
            MessageBox.Show("所选文件夹及其子文件夹下没有支持的文档格式。", "添加文件夹", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        AddFiles(all);
    }

    private void AddFiles(IEnumerable<string> files, string? sourceFolder = null)
        => AddFiles(files.Select(f => (f, sourceFolder)));

    private void AddFiles(IEnumerable<(string File, string? Folder)> files)
    {
        var added = 0;
        foreach (var (file, folder) in files)
        {
            if (!File.Exists(file) || !PrintEngine.IsSupported(file)) continue;
            if (Documents.Any(d => string.Equals(d.FilePath, file, StringComparison.OrdinalIgnoreCase))) continue;
            Documents.Add(new PrintJobItem(file, folder));
            added++;
        }
        Renumber();
        if (added > 0)
        {
            if (!IsPrinting) CurrentProgressText = $"已添加 {added} 个文档，点击打印开始";
            AddLog($"添加 {added} 个文档，当前共 {Documents.Count} 个");
        }
    }

    private void OnDocumentsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
        {
            foreach (PrintJobItem item in e.NewItems) item.PropertyChanged += OnDocumentPropertyChanged;
        }
        if (e.OldItems is not null)
        {
            foreach (PrintJobItem item in e.OldItems) item.PropertyChanged -= OnDocumentPropertyChanged;
        }
        _printCommand.RaiseCanExecuteChanged();
        UpdateStatusSummary();
    }

    private void OnDocumentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrintJobItem.IsSelected))
        {
            _printCommand.RaiseCanExecuteChanged();
            UpdateStatusSummary();
        }
    }

    private void Renumber()
    {
        for (var i = 0; i < Documents.Count; i++) Documents[i].Index = i + 1;
        ListCountText = $"列表中有 {Documents.Count} 个文档";
        _printCommand.RaiseCanExecuteChanged();
        UpdateStatusSummary();
    }

    private void SetAllSelected(bool selected)
    {
        foreach (var d in Documents) d.IsSelected = selected;
        UpdateStatusSummary();
    }

    private void RemoveSelected()
    {
        if (IsPrinting) return;
        var removed = Documents.Where(d => d.IsSelected).ToList();
        foreach (var d in removed) Documents.Remove(d);
        Renumber();
        if (removed.Count > 0) AddLog($"移除 {removed.Count} 个文档，剩余 {Documents.Count} 个");
    }

    private void ClearAll()
    {
        if (IsPrinting) return;
        Documents.Clear();
        Renumber();
        CurrentProgressText = "就绪";
        AddLog("清空文档列表");
    }

    private void OpenPrinterProperties()
    {
        if (string.IsNullOrEmpty(SelectedPrinter)) return;
        try
        {
            AddLog($"打开打印机属性：{SelectedPrinter}");
            PrinterService.OpenPrinterProperties(SelectedPrinter);
        }
        catch (Exception ex) { MessageBox.Show($"打开打印机属性失败：{ex.Message}", "打印机属性", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenSettings()
    {
        if (IsPrinting) return;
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
                AddLog($"打印设置已更新：份数={Settings.Copies}，纸张={Settings.PaperSize}，方向={(Settings.Landscape ? "横向" : "纵向")}，双面={Settings.Duplex}");
            }
            win.DialogResult = ok;
        };
        win.ShowDialog();
    }

    private bool CanPrint() => !IsPrinting && !string.IsNullOrEmpty(SelectedPrinter) && Documents.Any(d => d.IsSelected);

    private void StopPrint() => _cts?.Cancel();

    private async Task PrintAsync()
    {
        var jobs = Documents.Where(d => d.IsSelected).ToList();
        if (jobs.Count == 0)
        {
            MessageBox.Show("请先添加并勾选需要打印的文档。", "打印", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrEmpty(SelectedPrinter))
        {
            MessageBox.Show("请先选择打印机。", "打印", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var printer = SelectedPrinter;
        var settings = Settings.Clone();

        IsPrinting = true;
        AddLog($"开始打印 {jobs.Count} 个文档 → {printer}（份数={settings.Copies}，纸张={settings.PaperSize}，{(settings.Landscape ? "横向" : "纵向")}，{settings.Duplex}）");
        var ok = 0;
        var fail = 0;
        foreach (var d in jobs) d.Status = PrintStatus.Pending;

        try
        {
            for (var i = 0; i < jobs.Count; i++)
            {
                if (ct.IsCancellationRequested) break;
                var item = jobs[i];
                CurrentProgressText = $"正在打印第 {i + 1} 个文档（共 {jobs.Count} 个）";
                item.Status = PrintStatus.Printing;
                try
                {
                    var itemSettings = settings;
                    if (IsReimbursePrint)
                    {
                        var reimburseType = await DetectReimburseTypeAsync(item, ct);
                        if (reimburseType is not null)
                        {
                            var twoCopies = settings.Clone();
                            twoCopies.Copies = 2;
                            itemSettings = twoCopies;
                            AddLog($"报销打印：{item.FileName} 识别为{reimburseType}，打印 2 份");
                        }
                    }
                    await _engine.PrintAsync(item.FilePath, printer, itemSettings, ct);
                    item.Status = PrintStatus.Printed;
                    ok++;
                    AddLog($"打印成功：{item.FileName}");
                }
                catch (OperationCanceledException)
                {
                    item.Status = PrintStatus.Pending;
                    break;
                }
                catch (Exception ex)
                {
                    item.Status = PrintStatus.Failed;
                    item.Message = ex.Message;
                    fail++;
                    AddLog($"打印失败：{item.FileName}，原因：{ex.Message}", AppLogLevel.Error);
                }

                // 分组插入空白分隔页：属于某个文件夹的文档打印完、且下一个待打印文档属于另一个文件夹时，插入一张空白纸
                if (!ct.IsCancellationRequested && i < jobs.Count - 1)
                {
                    var next = jobs[i + 1];
                    var curFolder = item.SourceFolder;
                    var nextFolder = next.SourceFolder;
                    var folderChanged = !string.Equals(curFolder, nextFolder, StringComparison.OrdinalIgnoreCase);
                    if (folderChanged && !string.IsNullOrEmpty(curFolder))
                    {
                        try
                        {
                            await _engine.PrintBlankSeparatorAsync(printer, settings, ct);
                            AddLog($"文件夹“{curFolder}”打印完成，已插入 1 张空白分隔页");
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex)
                        {
                            AddLog($"插入空白分隔页失败：{ex.Message}", AppLogLevel.Error);
                        }
                    }
                }
            }
        }
        finally
        {
            IsPrinting = false;
        }

        CurrentProgressText = ct.IsCancellationRequested
            ? $"已停止打印：成功 {ok} 个，失败 {fail} 个"
            : $"打印完成：成功 {ok} 个，失败 {fail} 个";
        AddLog(ct.IsCancellationRequested ? "用户停止打印" : "本次打印任务结束",
            ct.IsCancellationRequested ? AppLogLevel.Warn : AppLogLevel.Info);
    }
}