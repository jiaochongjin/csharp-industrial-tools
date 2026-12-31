using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using System.Windows.Input;
using Avalonia.Threading;
using Fins.Core.Curves;
using Fins.Core.Fins;
using Fins.Core.Plc;
using Fins.Core.Sequencing;
using Fins.Core.Tags;
using Fins.AvaloniaApp.Infrastructure;
using Fins.AvaloniaApp.Infrastructure.Logging;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.Services;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>主窗口 ViewModel：连接管理、后台轮询、变量表、地址诊断、测试序列。</summary>
public sealed class MainViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions SettingsJson = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly OmronPlcChannel _channel;
    private readonly IFileLogService _logService;
    private readonly IFolderPickerService _folderPicker;
    private readonly IThemeService _themeService;
    private readonly ICpuAffinityService _cpuAffinity;
    private readonly PlcPollingService _polling;
    private readonly Dispatcher _dispatcher;
    private readonly string _configDirectory;
    private readonly string _tagsPath;
    private readonly string _settingsPath;
    private readonly string _curvePath;
    private readonly CurveConfig _curveConfig;
    private readonly Dictionary<string, TagRowViewModel> _rows;
    private readonly CurveViewModel _curveA;
    private readonly CurveViewModel _curveB;

    private string _lastPollError = string.Empty;
    private bool _isSequenceFullscreen;
    private double _editorCanvasWidth = 1080;
    private double _editorCanvasHeight = 520;

    /// <summary>是否处于「测试序列」全屏工作区（由主窗口切换，供页面按钮文字绑定）。</summary>
    public bool IsSequenceFullscreen
    {
        get => _isSequenceFullscreen;
        set
        {
            if (SetProperty(ref _isSequenceFullscreen, value))
            {
                // 全屏模式使用固定 1600×900 设计画布；普通模式由页面按可用区域计算，铺满内容区避免两侧留白。
                _editorCanvasWidth = value ? 1600 : 1080;
                _editorCanvasHeight = value ? 900 : 520;
                OnPropertyChanged(nameof(FullscreenButtonText));
                OnPropertyChanged(nameof(FullscreenButtonTip));
                OnPropertyChanged(nameof(EditorCanvasWidth));
                OnPropertyChanged(nameof(EditorCanvasHeight));
            }
        }
    }

    public string FullscreenButtonText => IsSequenceFullscreen ? "退出全屏 (Esc)" : "全屏";

    public string FullscreenButtonTip => IsSequenceFullscreen
        ? "退出测试序列编辑器全屏（Esc / F11）"
        : "测试序列编辑器全屏（不改变软件窗口大小；Esc / F11 退出）";

    /// <summary>测试序列编辑器的设计画布尺寸：全屏固定 1600×900；普通模式按可用视口等比缩放并铺满，避免侧边栏折叠/窗口变宽时两侧出现空白。</summary>
    public double EditorCanvasWidth => _editorCanvasWidth;

    public double EditorCanvasHeight => _editorCanvasHeight;

    /// <summary>普通模式下根据测试序列页的可用视口，等比缩放并让设计画布铺满宽高（内容区变宽时扩展画布宽度而不是居中留白）。</summary>
    public void FitEditorCanvasToViewport(double viewportWidth, double viewportHeight)
    {
        if (IsSequenceFullscreen || viewportWidth <= 1 || viewportHeight <= 1)
        {
            return;
        }

        const double baseWidth = 1080;
        const double baseHeight = 520;
        double scale = Math.Min(viewportWidth / baseWidth, viewportHeight / baseHeight);
        if (scale <= 0.01)
        {
            return;
        }

        double width = Math.Min(viewportWidth / scale, 4800);
        double height = Math.Min(viewportHeight / scale, 3000);
        if (Math.Abs(width - _editorCanvasWidth) < 0.5 && Math.Abs(height - _editorCanvasHeight) < 0.5)
        {
            return;
        }

        _editorCanvasWidth = width;
        _editorCanvasHeight = height;
        OnPropertyChanged(nameof(EditorCanvasWidth));
        OnPropertyChanged(nameof(EditorCanvasHeight));
    }

    // 实时曲线状态：与 002 性能监控一致，手动“开始监控 / 停止监控”，停止后保留曲线与监控时间；
    // 测试序列停止后继续监控 10 秒再自动停止，便于保留停止前后的曲线排查问题
    private int _curveAxisIndex;
    private bool _isCurveMonitoring;
    private bool _curveHasMonitored;
    private bool _curveAutoStopped;
    private DateTime? _curveAutoStopAt;
    private readonly Stopwatch _curveMonitorClock = new();
    private string _curveStatusText = "未连接";
    private string _curveMonitorTimeText = "监控时间 00:00:00";
    private CurveSeriesRowViewModel? _selectedCurveSeries;
    private CurveTagChoice? _selectedCurveTagChoice;
    private int _selectedCurveSlotIndex;

    // 变量监视“手动增删变量”表单（保存到 config/tags.json）
    private string _newTagName = string.Empty;
    private int _newTagTypeIndex = 5;
    private string _newTagAddress = string.Empty;
    private string _newTagArrayLengthText = "1";
    private int _newTagDirectionIndex;
    private int _newTagAreaIndex;
    private string _newTagDescription = string.Empty;
    private string _tagEditStatusText = "";
    private bool _isTagsQuickPanelExpanded;

    public IReadOnlyList<string> TagTypeOptions { get; } = new[] { "BOOL", "INT", "DINT", "WORD", "DWORD", "REAL", "LREAL" };

    public IReadOnlyList<string> TagDirectionOptions { get; } = new[] { "只读", "读写", "写 / 回读" };

    // 断线自动重连状态（间隔最小 5 秒；次数 0 表示一直尝试）
    private const int ReconnectFailThreshold = 3;   // 连续失败多少次判定为通讯中断
    private bool _wantConnected;                    // 连接成功后为 true；手动断开或首次连接失败为 false
    private bool _connecting;
    private bool _reconnecting;
    private bool _reconnectSuppressed;
    private int _reconnectAttempts;
    private DateTime _lastReconnectAttemptUtc = DateTime.MinValue;
    private readonly DispatcherTimer _reconnectTimer;
    private int _consecutivePollFailures;

    private string _host = "192.168.1.200";
    private string _portText = "9600";
    private int _protocolIndex;
    private string _destinationNodeText = "1";
    private string _sourceNodeText = "0";
    private string _periodText = "200";

    // 自动重连设置（界面可勾选/填写）
    private bool _autoReconnect = true;
    private int _reconnectIntervalSeconds = 5;
    private int _reconnectMaxAttempts = 0;
    private bool _isConnected;
    private bool _isPolling;
    private string _statusText = "未连接";
    private double _lastCycleMs;
    private int _errorCount;
    private TagRowViewModel? _selectedTag;
    private string _writeValueText = "0";
    private string _probeArea = "D 数据区";
    private string _probeWord = "6000";
    private string _probeCount = "12";
    private string _probeWriteValue = "0001";
    private string _probeResult = "—";
    private bool _isLogVisible = true;
    private bool _loadingSettings;
    private bool _loadingLogFilter;
    private bool _updatingLogFilter;
    private bool _logFilterDebug = true;
    private bool _logFilterInfo = true;
    private bool _logFilterWarn = true;
    private bool _logFilterError = true;
    private int _selectedLogPresetIndex;
    private string _logKeyword = string.Empty;
    private string _configuredLogDirectory = string.Empty;
    private string _logDirectoryText = string.Empty;

    // CPU 核心绑定（仅 Linux 界面显示并生效；默认绑定 2、3 核心，空 = 不限制）
    private static readonly int[] DefaultCpuCores = { 2, 3 };
    private int[] _configuredCpuCores = DefaultCpuCores.ToArray();
    private string _cpuCoresText = "2,3";
    private string _cpuAffinityStatusText = string.Empty;

    public MainViewModel(OmronPlcChannel channel, string configDirectory, IFileLogService logService, IFolderPickerService folderPicker, IThemeService themeService, ICpuAffinityService cpuAffinity)
    {
        _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        _folderPicker = folderPicker ?? throw new ArgumentNullException(nameof(folderPicker));
        _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));
        _cpuAffinity = cpuAffinity ?? throw new ArgumentNullException(nameof(cpuAffinity));
        _configDirectory = configDirectory;
        _tagsPath = Path.Combine(configDirectory, "tags.json");
        _settingsPath = Path.Combine(configDirectory, "connection.json");
        _curvePath = Path.Combine(configDirectory, "curve.json");
        _curveConfig = CurveConfig.LoadOrCreate(_curvePath, channel.Catalog);
        DefaultSequenceFiles.EnsureExists(Path.Combine(configDirectory, "test-sequence-axisA-once.json"), typeof(MainViewModel).Assembly);
        _dispatcher = Dispatcher.UIThread;
        _logDirectoryText = _logService.Directory;


        // 断线自动重连：每秒检查一次，按设定的间隔（最小 5 秒）发起重连
        _reconnectTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _reconnectTimer.Tick += OnReconnectTimerTick;
        _reconnectTimer.Start();

        _channel.Log += (_, message) => AppLogAuto(message);

        Tags = new ObservableCollection<TagRowViewModel>(channel.Catalog.Tags.Select(t => new TagRowViewModel(t)));
        TagNames = new ObservableCollection<string>(Tags.Select(t => t.Name));
        _rows = Tags.ToDictionary(r => r.Tag.Name, r => r, StringComparer.OrdinalIgnoreCase);

        AxisA = new AxisViewModel("A", channel, channel.Catalog, message => AppLogAuto(message));
        AxisB = new AxisViewModel("B", channel, channel.Catalog, message => AppLogAuto(message));

        _curveA = new CurveViewModel(_curveConfig.GetAxis("A"));
        _curveB = new CurveViewModel(_curveConfig.GetAxis("B"));

        _polling = new PlcPollingService(channel);
        _polling.Updated += OnPollUpdated;
        _polling.Log += (_, message) => AppLog(message, AppLogLevel.Info);

        // 测试序列库：每个序列持有独立脚本与执行器，卡片可直接运行/停止，右键“编辑”才显示流程图编辑画布
        Sequences.CollectionChanged += OnSequencesChanged;
        LoadSequenceLibrary();

        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => !IsConnected, ex => AppLog("连接异常：" + ex.Message, AppLogLevel.Error));
        DisconnectCommand = new AsyncRelayCommand(DisconnectAsync, () => IsConnected || _wantConnected, ex => AppLog("断开异常：" + ex.Message, AppLogLevel.Error));
        StartPollCommand = new RelayCommand(StartPolling, () => IsConnected && !IsPolling);
        StopPollCommand = new AsyncRelayCommand(StopPollingAsync, () => IsPolling, ex => AppLog("停止轮询异常：" + ex.Message, AppLogLevel.Error));
        ReadOnceCommand = new AsyncRelayCommand(ReadOnceAsync, () => IsConnected, ex => AppLog("读取异常：" + ex.Message, AppLogLevel.Error));
        WriteSelectedCommand = new AsyncRelayCommand(WriteSelectedAsync, () => IsConnected && SelectedTag is not null, ex => AppLog("写入异常：" + ex.Message, AppLogLevel.Error));
        PulseSelectedCommand = new AsyncRelayCommand(PulseSelectedAsync, () => IsConnected && SelectedTag is not null, ex => AppLog("脉冲异常：" + ex.Message, AppLogLevel.Error));
        SaveTagsCommand = new RelayCommand(SaveTags, onError: ex => AppLog("保存变量表异常：" + ex.Message, AppLogLevel.Error));
        AddTagCommand = new RelayCommand(AddTagFromForm, onError: ex => AppLog("添加变量异常：" + ex.Message, AppLogLevel.Error));
        DeleteSelectedTagCommand = new RelayCommand(DeleteSelectedTag, () => SelectedTag is not null, ex => AppLog("删除变量异常：" + ex.Message, AppLogLevel.Error));
        ToggleTagsQuickPanelCommand = new RelayCommand(ToggleTagsQuickPanel);
        AddCurveSeriesCommand = new RelayCommand(AddCurveSeries, onError: ex => AppLog("添加曲线变量异常：" + ex.Message, AppLogLevel.Error));
        RemoveCurveSeriesCommand = new RelayCommand(RemoveCurveSeries, () => SelectedCurveSeries is not null, ex => AppLog("删除曲线变量异常：" + ex.Message, AppLogLevel.Error));
        ProbeReadCommand = new AsyncRelayCommand(ProbeReadAsync, () => IsConnected, ex => AppLog("诊断读取异常：" + ex.Message, AppLogLevel.Error));
        ProbeWriteCommand = new AsyncRelayCommand(ProbeWriteAsync, () => IsConnected, ex => AppLog("诊断写入异常：" + ex.Message, AppLogLevel.Error));
        ProbeProtocolCommand = new AsyncRelayCommand(ProbeProtocolAsync, () => true, ex => AppLog("协议自检异常：" + ex.Message, AppLogLevel.Error));
        ClearLogsCommand = new RelayCommand(ClearLogs);
        ClearLogKeywordCommand = new RelayCommand(() => LogKeyword = string.Empty);
        ClearCurveCommand = new RelayCommand(ClearCurves);
        StartCurveMonitorCommand = new RelayCommand(StartCurveMonitoring, () => IsConnected && !IsCurveMonitoring);
        StopCurveMonitorCommand = new RelayCommand(StopCurveMonitoring, () => IsCurveMonitoring);
        ApplyLogDirectoryCommand = new RelayCommand(() => TryApplyLogDirectory(LogDirectoryText, saveSettings: true));
        SelectLogDirectoryCommand = new AsyncRelayCommand(SelectLogDirectoryAsync, onError: ex => AppLog("选择日志目录异常：" + ex.Message, AppLogLevel.Error));
        ResetLogDirectoryCommand = new RelayCommand(() => TryApplyLogDirectory(_logService.DefaultDirectory, saveSettings: true, forceDefault: true));
        OpenLogDirectoryCommand = new RelayCommand(OpenLogDirectory);
        ApplyCpuAffinityCommand = new RelayCommand(ApplyCpuAffinityFromUi);

        LoadSettings();
        RebuildCurveTagChoices();
        RebuildCurveSlotChoices();
        RefreshCurveSeriesRows();
        ApplyCpuAffinityOnStartup();
        AppLog($"应用启动：欧姆龙 FINS 变量测试台 v{AppVersion}", AppLogLevel.Info);
        AppLog($"日志存储目录：{_logService.Directory}（{LogDirectoryModeText}）；当前文件：{_logService.CurrentFilePath}", AppLogLevel.Debug);
        AppLog($"变量表已加载：{Tags.Count} 个变量（远程可读写 {Tags.Count(t => !t.Tag.IsInternal)} 个）。", AppLogLevel.Info);
        AppLog($"实时曲线配置已加载：{_curvePath}（{_curveConfig.CountSeries()} 个监控变量）。", AppLogLevel.Info);
        AppLog($"测试序列库已加载：{Sequences.Count} 个序列" +
               (Sequences.Count > 0 ? $"（{string.Join("、", Sequences.Select(s => s.Title))}）" : "（暂无，可新建或打开）"),
            AppLogLevel.Debug);
    }

    #region 视图模型属性

    public ObservableCollection<TagRowViewModel> Tags { get; }

    /// <summary>变量监视页变量表的变量名列表，供测试序列节点“变量名”下拉框实时选择；变量表增删时同步维护。</summary>
    public ObservableCollection<string> TagNames { get; }

    public ObservableCollection<LogEntry> Logs { get; } = new();

    /// <summary>日志列表的筛选视图（等级多选 + 关键字）：按条件重算 VisibleLogs，Logs 集合本身保持完整。</summary>
    public ObservableCollection<LogEntry> VisibleLogs { get; } = new();

    /// <summary>日志快捷筛选组合：0 全部 / 1 仅警告及以上 / 2 仅错误 / 3 自定义。</summary>
    public IReadOnlyList<string> LogPresetOptions { get; } = new[] { "全部", "仅警告及以上", "仅错误", "自定义" };

    public bool LogFilterDebug
    {
        get => _logFilterDebug;
        set
        {
            if (!SetProperty(ref _logFilterDebug, value) || _loadingLogFilter || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveSettings();
        }
    }

    public bool LogFilterInfo
    {
        get => _logFilterInfo;
        set
        {
            if (!SetProperty(ref _logFilterInfo, value) || _loadingLogFilter || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveSettings();
        }
    }

    public bool LogFilterWarn
    {
        get => _logFilterWarn;
        set
        {
            if (!SetProperty(ref _logFilterWarn, value) || _loadingLogFilter || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveSettings();
        }
    }

    public bool LogFilterError
    {
        get => _logFilterError;
        set
        {
            if (!SetProperty(ref _logFilterError, value) || _loadingLogFilter || _updatingLogFilter)
            {
                return;
            }

            SyncLogPresetFromFilters();
            RefreshLogsView();
            SaveSettings();
        }
    }

    /// <summary>快捷筛选下拉选中项；选择“全部 / 仅警告及以上 / 仅错误”时同步勾选等级复选框。</summary>
    public int SelectedLogPresetIndex
    {
        get => _selectedLogPresetIndex;
        set
        {
            if (!SetProperty(ref _selectedLogPresetIndex, value) || _loadingLogFilter || _updatingLogFilter)
            {
                return;
            }

            if (value is >= 0 and <= 2)
            {
                ApplyLogPreset(value);
                return;
            }

            SaveSettings();
        }
    }

    /// <summary>日志关键字过滤内容（不区分大小写，即时生效）。</summary>
    public string LogKeyword
    {
        get => _logKeyword;
        set
        {
            value ??= string.Empty;
            if (!SetProperty(ref _logKeyword, value) || _loadingLogFilter)
            {
                return;
            }

            RefreshLogsView();
            SaveSettings();
        }
    }

    public ICommand ClearLogKeywordCommand { get; }

    /// <summary>程序版本号（四段格式，取自程序集版本）。</summary>
    public static string AppVersion => typeof(MainViewModel).Assembly.GetName().Version?.ToString() ?? "1.2.0.0";

    /// <summary>窗口标题：软件名 · 英文名 · 版本号，随程序集版本自动更新。</summary>
    public string WindowTitle => $"欧姆龙 FINS 变量测试台 · OmronFinsTest · v{AppVersion}";

    /// <summary>关于页显示的当前版本号。</summary>
    public string CurrentVersionText => $"v{AppVersion}";

    /// <summary>关于页显示的当前版本发布日期（取更新记录中当前版本的实际发布日期）。</summary>
    public string CurrentReleaseDateText => ChangelogData.Entries.FirstOrDefault(e => e.IsCurrent)?.Date ?? string.Empty;

    /// <summary>日志目录输入框内容：可手动输入路径后点“应用”，也可通过“选择目录…”设置。</summary>
    public string LogDirectoryText
    {
        get => _logDirectoryText;
        set => SetProperty(ref _logDirectoryText, value);
    }

    /// <summary>当前正在写入的日志文件（按天滚动）。</summary>
    public string LogFilePathText => _logService.CurrentFilePath;

    /// <summary>日志目录来源说明：默认（软件目录）或自定义目录。</summary>
    public string LogDirectoryModeText => _configuredLogDirectory.Length == 0 ? "默认：软件目录" : "自定义目录";

    /// <summary>仅 Linux 版界面显示 CPU 核心绑定设置。</summary>
    public bool IsCpuAffinitySupported => _cpuAffinity.IsSupported;

    /// <summary>CPU 核心绑定输入：多个核心用逗号分隔（如 2,3），留空表示不限制。</summary>
    public string CpuCoresText
    {
        get => _cpuCoresText;
        set => SetProperty(ref _cpuCoresText, value);
    }

    /// <summary>CPU 核心绑定结果提示（已绑定 / 未生效原因），同时写入运行日志。</summary>
    public string CpuAffinityStatusText
    {
        get => _cpuAffinityStatusText;
        private set => SetProperty(ref _cpuAffinityStatusText, value);
    }

    /// <summary>应用并保存 CPU 核心绑定（Linux 版）。</summary>
    public ICommand ApplyCpuAffinityCommand { get; }

    /// <summary>可用核心与默认绑定说明，用于输入框 ToolTip。</summary>
    public string CpuAffinityHintText =>
        $"可用核心：{CpuAffinityService.FormatCoreRanges(_cpuAffinity.AvailableCores)}；多个用逗号分隔（如 2,3），留空 = 不限制；修改后点“应用”立即生效并保存到配置";

    /// <summary>是否显示底部运行日志面板（勾选/取消“显示日志”）。</summary>
    public bool IsLogVisible
    {
        get => _isLogVisible;
        set => SetProperty(ref _isLogVisible, value);
    }

    /// <summary>主题下拉选项：深色 / 浅色 / 跟随系统。</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } = new[]
    {
        new ThemeOption("深色", AppThemeMode.Dark),
        new ThemeOption("浅色", AppThemeMode.Light),
        new ThemeOption("跟随系统", AppThemeMode.System)
    };

    private ThemeOption? _selectedThemeOption;

    /// <summary>当前选中的主题模式；切换后立即应用 WPF-UI 主题与自定义配色，并写入连接设置文件。</summary>
    public ThemeOption? SelectedThemeOption
    {
        get => _selectedThemeOption;
        set
        {
            if (!SetProperty(ref _selectedThemeOption, value))
            {
                return;
            }

            if (value is null)
            {
                return;
            }

            _themeService.Apply(value.Mode);
            if (!_loadingSettings)
            {
                AppLog($"界面主题已切换为：{value.DisplayName}");
                SaveSettings();
            }
        }
    }

    public AxisViewModel AxisA { get; }

    public AxisViewModel AxisB { get; }

    public CurveViewModel CurveA => _curveA;

    public CurveViewModel CurveB => _curveB;

    public IReadOnlyList<string> CurveAxes { get; } = new[] { "轴 A", "轴 B" };

    /// <summary>曲线页当前显示的轴：0 = A 轴，1 = B 轴。</summary>
    public int CurveAxisIndex
    {
        get => _curveAxisIndex;
        set
        {
            if (SetProperty(ref _curveAxisIndex, value))
            {
                OnPropertyChanged(nameof(SelectedCurve));
                RebuildCurveSlotChoices();
                RefreshCurveSeriesRows();
                UpdateCurveMonitorTime();
            }
        }
    }

    public CurveViewModel SelectedCurve => CurveAxisIndex == 1 ? _curveB : _curveA;

    /// <summary>曲线是否正在监控采集（与 002 的“开始监控 / 停止监控”一致；停止后保留已采集曲线）。</summary>
    public bool IsCurveMonitoring
    {
        get => _isCurveMonitoring;
        private set
        {
            if (SetProperty(ref _isCurveMonitoring, value))
            {
                CommandRequery.Refresh();
            }
        }
    }

    /// <summary>当前曲线监控时长（HH:mm:ss；开始监控从 0 计时，停止后保留，清空曲线归零）。</summary>
    public string CurveMonitorTimeText
    {
        get => _curveMonitorTimeText;
        private set
        {
            if (SetProperty(ref _curveMonitorTimeText, value))
            {
                OnPropertyChanged(nameof(CurveMonitorTimeValueText));
            }
        }
    }

    /// <summary>仅显示 HH:mm:ss 的监控时长（用于曲线页大号展示，前缀“监控时间”由界面标签给出）。</summary>
    public string CurveMonitorTimeValueText =>
        _curveMonitorTimeText.StartsWith("监控时间 ", StringComparison.Ordinal)
            ? _curveMonitorTimeText["监控时间 ".Length..]
            : _curveMonitorTimeText;

    /// <summary>曲线状态说明（未连接 / 点击开始 / 监控中 / 已停止 / 序列停止后倒计时）。</summary>
    public string CurveStatusText
    {
        get => _curveStatusText;
        private set => SetProperty(ref _curveStatusText, value);
    }

    public IReadOnlyList<string> Areas { get; } = new[] { "D 数据区", "W 工作区", "CIO 区", "H 保持区", "A 辅助区" };

    // ---------- 实时曲线监控变量配置（config/curve.json，界面可添加/删除） ----------
    public ObservableCollection<CurveTagChoice> CurveTagChoices { get; } = new();

    public ObservableCollection<CurveSlotChoice> CurveSlotChoices { get; } = new();

    public ObservableCollection<CurveSeriesRowViewModel> CurveSeriesRows { get; } = new();

    public CurveTagChoice? SelectedCurveTagChoice
    {
        get => _selectedCurveTagChoice;
        set => SetProperty(ref _selectedCurveTagChoice, value);
    }

    public CurveSeriesRowViewModel? SelectedCurveSeries
    {
        get => _selectedCurveSeries;
        set => SetProperty(ref _selectedCurveSeries, value);
    }

    public int SelectedCurveSlotIndex
    {
        get => _selectedCurveSlotIndex;
        set => SetProperty(ref _selectedCurveSlotIndex, value);
    }

    public string CurveConfigPathText => _curvePath;

    // ---------- 变量监视手动增删变量（config/tags.json） ----------
    public string NewTagName
    {
        get => _newTagName;
        set => SetProperty(ref _newTagName, value);
    }

    public int NewTagTypeIndex
    {
        get => _newTagTypeIndex;
        set => SetProperty(ref _newTagTypeIndex, value);
    }

    public string NewTagAddress
    {
        get => _newTagAddress;
        set => SetProperty(ref _newTagAddress, value);
    }

    public string NewTagArrayLengthText
    {
        get => _newTagArrayLengthText;
        set => SetProperty(ref _newTagArrayLengthText, value);
    }

    public int NewTagDirectionIndex
    {
        get => _newTagDirectionIndex;
        set => SetProperty(ref _newTagDirectionIndex, value);
    }

    public int NewTagAreaIndex
    {
        get => _newTagAreaIndex;
        set => SetProperty(ref _newTagAreaIndex, value);
    }

    public string NewTagDescription
    {
        get => _newTagDescription;
        set => SetProperty(ref _newTagDescription, value);
    }

    public string TagEditStatusText
    {
        get => _tagEditStatusText;
        set => SetProperty(ref _tagEditStatusText, value);
    }

    /// <summary>变量监视页顶部“选中变量写入 / 脉冲（含新增变量）”卡片是否展开；默认折叠以给下方变量表留出更多空间。</summary>
    public bool IsTagsQuickPanelExpanded
    {
        get => _isTagsQuickPanelExpanded;
        private set
        {
            if (SetProperty(ref _isTagsQuickPanelExpanded, value))
            {
                OnPropertyChanged(nameof(TagsQuickPanelToggleText));
            }
        }
    }

    public string TagsQuickPanelToggleText => IsTagsQuickPanelExpanded ? "收起 ▴" : "展开 ▾";

    public IReadOnlyList<string> Protocols { get; } = new[] { "TCP（推荐）", "UDP" };

    public string Host
    {
        get => _host;
        set => SetProperty(ref _host, value);
    }

    public string PortText
    {
        get => _portText;
        set => SetProperty(ref _portText, value);
    }

    /// <summary>通讯中断后是否自动重连。</summary>
    public bool AutoReconnect
    {
        get => _autoReconnect;
        set => SetProperty(ref _autoReconnect, value);
    }

    /// <summary>自动重连间隔（秒），最小 5 秒。</summary>
    public int ReconnectIntervalSeconds
    {
        get => _reconnectIntervalSeconds;
        set
        {
            var clamped = value < 5 ? 5 : value;
            SetProperty(ref _reconnectIntervalSeconds, clamped);
        }
    }

    /// <summary>自动重连最大次数，0 表示一直尝试。</summary>
    public int ReconnectMaxAttempts
    {
        get => _reconnectMaxAttempts;
        set
        {
            var clamped = value < 0 ? 0 : value;
            SetProperty(ref _reconnectMaxAttempts, clamped);
        }
    }

    public int ProtocolIndex
    {
        get => _protocolIndex;
        set => SetProperty(ref _protocolIndex, value);
    }

    public string DestinationNodeText
    {
        get => _destinationNodeText;
        set => SetProperty(ref _destinationNodeText, value);
    }

    public string SourceNodeText
    {
        get => _sourceNodeText;
        set => SetProperty(ref _sourceNodeText, value);
    }

    public string PeriodText
    {
        get => _periodText;
        set => SetProperty(ref _periodText, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetProperty(ref _isConnected, value))
            {
                OnPropertyChanged(nameof(FooterText));
                OnPropertyChanged(nameof(ConnectionState));
                OnPropertyChanged(nameof(IsConnectionSettingsEditable));
                if (!value && IsCurveMonitoring)
                {
                    StopCurveMonitoringInternal("连接已断开，已停止监控（保留已采集曲线）", AppLogLevel.Warn);
                }

                if (!value)
                {
                    CancelRunningSequencesForDisconnect();
                }

                UpdateCurveStatus();
                CommandRequery.Refresh();
            }
        }
    }

    /// <summary>
    /// 连接参数是否可编辑：未连接时允许编辑；正在连接、连接成功（含保持会话的自动重连过程）时锁定为灰显不可修改，手动断开或首次连接失败后恢复。
    /// </summary>
    public bool IsConnectionSettingsEditable => !IsConnected && !_wantConnected && !_connecting;

    public bool IsPolling
    {
        get => _isPolling;
        private set
        {
            if (SetProperty(ref _isPolling, value))
            {
                OnPropertyChanged(nameof(FooterText));
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (SetProperty(ref _statusText, value))
            {
                OnPropertyChanged(nameof(ConnectionState));
            }
        }
    }

    /// <summary>连接状态统一视觉分类：已连接（绿）/ 未连接（灰）/ 连接中（黄）/ 连接失败、参数错误（红）。</summary>
    public string ConnectionState
    {
        get
        {
            if (IsConnected)
            {
                return "已连接";
            }

            if (_statusText.StartsWith("连接失败", StringComparison.Ordinal) ||
                _statusText.StartsWith("参数错误", StringComparison.Ordinal) ||
                _statusText.Contains("自动重连已停止", StringComparison.Ordinal))
            {
                return "连接失败";
            }

            if (_statusText.StartsWith("正在连接", StringComparison.Ordinal) ||
                _statusText.StartsWith("连接中", StringComparison.Ordinal) ||
                _statusText.Contains("自动重连", StringComparison.Ordinal) ||
                _statusText.Contains("通讯中断", StringComparison.Ordinal))
            {
                return "连接中";
            }

            return "未连接";
        }
    }

    /// <summary>配置目录（序列库与测试序列 JSON 的存放根目录）。</summary>
    public string ConfigDirectory => _configDirectory;

    /// <summary>测试序列库：可动态创建任意多个序列（A/B/C/D…），每个序列有独立运行器，卡片可直接运行/停止。</summary>
    public ObservableCollection<AxisSequenceViewModel> Sequences { get; } = new();

    public bool HasSequences => Sequences.Count > 0;

    public bool HasNoSequences => Sequences.Count == 0;

    /// <summary>卡片区域排列宽度：单个序列铺满一行，多个序列两列换行排列。</summary>
    public double SequenceCardWidth => Sequences.Count == 1 ? 1480 : 760;

    private AxisSequenceViewModel? _selectedSequence;

    /// <summary>当前下方流程图编辑画布正在编辑的序列；为空时默认只显示序列卡片列表（不显示编辑画布）。</summary>
    public AxisSequenceViewModel? SelectedSequence
    {
        get => _selectedSequence;
        private set
        {
            if (SetProperty(ref _selectedSequence, value))
            {
                foreach (var sequence in Sequences)
                {
                    sequence.IsSelected = ReferenceEquals(sequence, value);
                }

                OnPropertyChanged(nameof(IsEditingSequence));
                OnPropertyChanged(nameof(IsSequenceOverviewVisible));
            }
        }
    }

    public bool IsEditingSequence => SelectedSequence is not null;

    public bool IsSequenceOverviewVisible => HasSequences && SelectedSequence is null;

    private string _sequenceMessage = string.Empty;

    /// <summary>测试序列页卡片列表区域的状态/错误提示（打开失败、新建成功等）。</summary>
    public string SequenceMessage
    {
        get => _sequenceMessage;
        private set => SetProperty(ref _sequenceMessage, value);
    }

    private void OnSequencesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasSequences));
        OnPropertyChanged(nameof(HasNoSequences));
        OnPropertyChanged(nameof(SequenceCardWidth));
        OnPropertyChanged(nameof(IsSequenceOverviewVisible));
    }

    private AxisSequenceViewModel CreateSequenceViewModel(string axisCode)
    {
        string code = axisCode.Trim().ToUpperInvariant();
        var runner = new TestSequenceRunner(_channel, message =>
            _dispatcher.Post(new Action(() => AppLogAuto($"[轴 {code}] {message}"))));
        return new AxisSequenceViewModel(code, _configDirectory, runner, () => IsConnected, AppLog, _dispatcher,
            OnSequenceStarted, OnSequenceStopped, TagNames);
    }

    /// <summary>启动时恢复序列库：清单记录、config/sequences/ 新序列与旧版 config 下 test-sequence-A/B；只显示卡片，不自动打开编辑画布。</summary>
    private void LoadSequenceLibrary()
    {
        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddCandidate(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                string full = Path.GetFullPath(path);
                if (seen.Add(full) && File.Exists(full))
                {
                    candidates.Add(full);
                }
            }
            catch
            {
                // 非法路径忽略
            }
        }

        string sequencesDirectory = SequenceLibraryStore.GetSequencesDirectory(_configDirectory);
        foreach (string path in SequenceLibraryStore.LoadPaths(_configDirectory))
        {
            AddCandidate(path);
        }

        if (Directory.Exists(sequencesDirectory))
        {
            foreach (string path in Directory.GetFiles(sequencesDirectory, "*.json").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                AddCandidate(path);
            }
        }

        IEnumerable<string> legacyFiles = Directory.Exists(_configDirectory)
            ? Directory.GetFiles(_configDirectory, "test-sequence-*.json").OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            : Enumerable.Empty<string>();
        foreach (string path in legacyFiles)
        {
            string fileName = Path.GetFileName(path);
            if (fileName.Equals("test-sequence-axisA-once.json", StringComparison.OrdinalIgnoreCase)
                || fileName.Equals(SequenceLibraryStore.IndexFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AddCandidate(path);
        }

        foreach (string path in candidates)
        {
            string code = SequenceLibraryStore.NextAxisCode(Sequences.Select(s => s.Axis));
            var viewModel = CreateSequenceViewModel(code);
            if (!viewModel.OpenSequence(path, fromLibrary: true))
            {
                AppLog($"测试序列库跳过无法解析的文件：{path}（{viewModel.EditorMessage}）", AppLogLevel.Warn);
                continue;
            }

            Sequences.Add(viewModel);
        }

        SaveSequenceLibraryIndex();
    }

    private void SaveSequenceLibraryIndex()
    {
        try
        {
            SequenceLibraryStore.SavePaths(_configDirectory, Sequences.Select(s => s.FilePath));
        }
        catch (Exception ex)
        {
            AppLog("保存测试序列库清单失败：" + ex.Message, AppLogLevel.Warn);
        }
    }

    /// <summary>新建序列对话框的默认名称：取下一个未占用轴代号，如已有 A/B 则建议“轴 C 测试序列”。</summary>
    public string SuggestNextSequenceName() => $"轴 {SequenceLibraryStore.NextAxisCode(Sequences.Select(s => s.Axis))} 测试序列";

    /// <summary>创建新的空白测试序列并立即写入序列库（不自动打开编辑画布，可在卡片上直接运行或右键“编辑”）。</summary>
    public AxisSequenceViewModel? CreateSequence(string title)
    {
        string name = string.IsNullOrWhiteSpace(title) ? SuggestNextSequenceName() : title.Trim();
        string code = SequenceLibraryStore.NextAxisCode(Sequences.Select(s => s.Axis));
        string path = SequenceLibraryStore.CreateSequenceFilePath(_configDirectory, code, name, Sequences.Select(s => s.FilePath));
        var viewModel = CreateSequenceViewModel(code);
        if (!viewModel.InitializeNewSequence(name, path))
        {
            SequenceMessage = viewModel.EditorMessage;
            return null;
        }

        Sequences.Add(viewModel);
        SaveSequenceLibraryIndex();
        SequenceMessage = $"已创建「{name}」";
        AppLog($"测试序列已创建：{name}（轴 {code}，{path}）。", AppLogLevel.Info);
        return viewModel;
    }

    /// <summary>打开外部 JSON 测试序列并加入序列库卡片列表；不自动打开编辑画布。</summary>
    public bool OpenSequenceFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            SequenceMessage = "打开失败：" + ex.Message;
            return false;
        }

        var existing = Sequences.FirstOrDefault(s => string.Equals(s.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            SequenceMessage = $"序列已存在：{existing.Title}";
            return true;
        }

        string code = SequenceLibraryStore.NextAxisCode(Sequences.Select(s => s.Axis));
        var viewModel = CreateSequenceViewModel(code);
        if (!viewModel.OpenSequence(fullPath))
        {
            SequenceMessage = viewModel.EditorMessage;
            return false;
        }

        Sequences.Add(viewModel);
        SaveSequenceLibraryIndex();
        SequenceMessage = $"已添加到序列列表：{viewModel.Title}";
        return true;
    }

    /// <summary>右键卡片选择“编辑”后标记为当前编辑序列并弹出独立编辑窗口。</summary>
    public void EditSequence(AxisSequenceViewModel sequence)
    {
        if (!Sequences.Contains(sequence))
        {
            return;
        }

        SelectedSequence = sequence;
    }

    /// <summary>关闭独立编辑窗口后清除当前编辑状态。</summary>
    public void CloseSequenceEditor()
    {
        SelectedSequence = null;
        SequenceMessage = string.Empty;
    }

    /// <summary>右键卡片“删除”：从序列库移除并删除对应 JSON 文件；运行中禁止删除。</summary>
    public bool DeleteSequence(AxisSequenceViewModel sequence)
    {
        if (sequence is null || !Sequences.Contains(sequence))
        {
            return false;
        }

        if (sequence.IsRunning)
        {
            SequenceMessage = "运行中，无法删除";
            return false;
        }

        string title = sequence.Title;
        string path = sequence.FilePath;
        Sequences.Remove(sequence);
        if (ReferenceEquals(SelectedSequence, sequence))
        {
            SelectedSequence = null;
        }

        bool fileDeleteFailed = false;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                fileDeleteFailed = true;
                SequenceMessage = $"已从列表移除，但删除文件失败：{ex.Message}";
                AppLog($"测试序列已删除但文件删除失败：{title}（{path}）：{ex.Message}", AppLogLevel.Warn);
            }
        }

        SaveSequenceLibraryIndex();
        if (!fileDeleteFailed)
        {
            SequenceMessage = $"已删除「{title}」";
            AppLog($"测试序列已删除：{title}（{path}）。", AppLogLevel.Info);
        }

        return true;
    }

    /// <summary>右键卡片“重命名”：修改序列名称并保存到对应 JSON 文件。</summary>
    public bool RenameSequence(AxisSequenceViewModel sequence, string newTitle)
    {
        if (sequence is null || !Sequences.Contains(sequence))
        {
            return false;
        }

        if (!sequence.RenameSequence(newTitle))
        {
            SequenceMessage = string.IsNullOrWhiteSpace(sequence.EditorMessage) ? "重命名失败" : sequence.EditorMessage;
            return false;
        }

        SequenceMessage = $"已重命名为「{sequence.Title}」";
        AppLog($"测试序列已重命名：{sequence.Title}（轴 {sequence.Axis}，{sequence.FilePath}）。", AppLogLevel.Info);
        return true;
    }

    public double LastCycleMs
    {
        get => _lastCycleMs;
        private set
        {
            if (SetProperty(ref _lastCycleMs, value))
            {
                OnPropertyChanged(nameof(FooterText));
            }
        }
    }

    public int ErrorCount
    {
        get => _errorCount;
        private set
        {
            if (SetProperty(ref _errorCount, value))
            {
                OnPropertyChanged(nameof(FooterText));
            }
        }
    }

    public string FooterText =>
        $"{(IsConnected ? "在线" : "离线")} · {(IsPolling ? "轮询中" : "未轮询")} · 周期 {LastCycleMs:F0} ms · " +
        $"通讯错误 {ErrorCount} 次 · 变量 {Tags.Count} 个 · {_channel.Options.EndpointText}";

    public string ConfigPathText => _settingsPath;

    private string _latestLogText = string.Empty;

    private AppLogLevel _latestLogLevel;

    /// <summary>底部状态栏展示的最新一条日志文本（按等级着色）。</summary>
    public string LatestLogText
    {
        get => _latestLogText;
        private set => SetProperty(ref _latestLogText, value);
    }

    /// <summary>最新一条日志的等级，供状态栏取色。</summary>
    public AppLogLevel LatestLogLevel
    {
        get => _latestLogLevel;
        private set => SetProperty(ref _latestLogLevel, value);
    }

    public TagRowViewModel? SelectedTag
    {
        get => _selectedTag;
        set => SetProperty(ref _selectedTag, value);
    }

    public string WriteValueText
    {
        get => _writeValueText;
        set => SetProperty(ref _writeValueText, value);
    }

    public string ProbeArea
    {
        get => _probeArea;
        set => SetProperty(ref _probeArea, value);
    }

    public string ProbeWord
    {
        get => _probeWord;
        set => SetProperty(ref _probeWord, value);
    }

    public string ProbeCount
    {
        get => _probeCount;
        set => SetProperty(ref _probeCount, value);
    }

    public string ProbeWriteValue
    {
        get => _probeWriteValue;
        set => SetProperty(ref _probeWriteValue, value);
    }

    public string ProbeResult
    {
        get => _probeResult;
        private set => SetProperty(ref _probeResult, value);
    }

    #endregion

    #region 命令

    public ICommand ConnectCommand { get; }

    public ICommand DisconnectCommand { get; }

    public ICommand StartPollCommand { get; }

    public ICommand StopPollCommand { get; }

    public ICommand ReadOnceCommand { get; }

    public ICommand WriteSelectedCommand { get; }

    public ICommand PulseSelectedCommand { get; }

    public ICommand SaveTagsCommand { get; }

    public ICommand AddTagCommand { get; }

    public ICommand DeleteSelectedTagCommand { get; }

    public ICommand ToggleTagsQuickPanelCommand { get; }

    public ICommand AddCurveSeriesCommand { get; }

    public ICommand RemoveCurveSeriesCommand { get; }

    public ICommand ProbeReadCommand { get; }

    public ICommand ProbeWriteCommand { get; }

    /// <summary>区域自检：逐个试 D / W / CIO / H / A，找出 %M 实际落在哪个区。</summary>
    public ICommand ProbeProtocolCommand { get; }

    public ICommand ClearLogsCommand { get; }

    public ICommand ClearCurveCommand { get; }

    public ICommand StartCurveMonitorCommand { get; }

    public ICommand StopCurveMonitorCommand { get; }

    public ICommand ApplyLogDirectoryCommand { get; }

    public ICommand SelectLogDirectoryCommand { get; }

    public ICommand ResetLogDirectoryCommand { get; }

    public ICommand OpenLogDirectoryCommand { get; }

    #endregion

    #region 连接与轮询

    private async Task ConnectAsync()
    {
        if (!TryBuildOptions(out var options, out string error))
        {
            StatusText = "参数错误";
            AppLog("连接参数错误：" + error, AppLogLevel.Warn);
            return;
        }

        ApplyOptions(options);
        SaveSettings();

        if (_reconnecting)
        {
            AppLog("正在自动重连中，请稍候…", AppLogLevel.Warn);
            return;
        }

        if (ReconnectIntervalSeconds < 5)
        {
            ReconnectIntervalSeconds = 5;
        }

        if (ReconnectMaxAttempts < 0)
        {
            ReconnectMaxAttempts = 0;
        }

        _wantConnected = false;   // 首次连接成功后才允许断线自动重连
        OnPropertyChanged(nameof(IsConnectionSettingsEditable));
        _reconnectSuppressed = false;
        _reconnectAttempts = 0;
        _lastReconnectAttemptUtc = DateTime.MinValue;
        _consecutivePollFailures = 0;
        _connecting = true;
        OnPropertyChanged(nameof(IsConnectionSettingsEditable));
        StatusText = "正在连接…";

        try
        {
            await _channel.ConnectAsync();
            _wantConnected = true;   // 连接成功后才进入“保持连接/异常断开可重连”状态
            OnPropertyChanged(nameof(IsConnectionSettingsEditable));
            IsConnected = true;
            StatusText = $"已连接 {options.EndpointText}（源节点 {_channel.Client.SourceNodeInUse}）";
            StartPolling();
            await ReadOnceAsync();
        }
        catch (Exception ex)
        {
            _wantConnected = false;
            OnPropertyChanged(nameof(IsConnectionSettingsEditable));
            IsConnected = false;
            StatusText = "连接失败";
            AppLog("连接失败：" + ex.Message, AppLogLevel.Error);
        }
        finally
        {
            _connecting = false;
            OnPropertyChanged(nameof(IsConnectionSettingsEditable));
        }
    }

    private async Task DisconnectAsync()
    {
        _wantConnected = false;
        OnPropertyChanged(nameof(IsConnectionSettingsEditable));
        _reconnectSuppressed = false;
        _reconnectAttempts = 0;
        _lastReconnectAttemptUtc = DateTime.MinValue;
        CancelRunningSequencesForDisconnect();
        await StopPollingAsync();
        await _channel.DisconnectAsync();
        IsConnected = false;
        StatusText = "已断开";
    }

    /// <summary>连接断开时直接取消所有正在运行的测试序列（重连后不会自动恢复，需手动再次点击运行）。</summary>
    private void CancelRunningSequencesForDisconnect()
    {
        foreach (var sequence in Sequences)
        {
            sequence.CancelForDisconnect();
        }
    }

    /// <summary>自动重连定时检查：按设定间隔（最小 5 秒）和次数（0=一直尝试）发起重连。</summary>
    private async void OnReconnectTimerTick(object? sender, EventArgs e)
    {
        UpdateCurveAutoStop();
        UpdateCurveMonitorTime();

        if (!_wantConnected || !AutoReconnect || _reconnecting || _connecting || IsConnected || _reconnectSuppressed)
        {
            return;
        }

        var max = Math.Max(0, ReconnectMaxAttempts);
        if (max > 0 && _reconnectAttempts >= max)
        {
            _reconnectSuppressed = true;
            StatusText = $"自动重连已停止（{max} 次）";
            AppLog($"自动重连已达最大次数 {max}，已停止自动重试。", AppLogLevel.Warn);
            return;
        }

        var interval = Math.Max(5, ReconnectIntervalSeconds);
        if ((DateTime.UtcNow - _lastReconnectAttemptUtc).TotalSeconds < interval)
        {
            return;
        }

        _lastReconnectAttemptUtc = DateTime.UtcNow;
        await AttemptReconnectOnceAsync(max);
    }

    /// <summary>执行一次自动重连尝试。</summary>
    private async Task AttemptReconnectOnceAsync(int maxAttempts)
    {
        _reconnecting = true;
        try
        {
            _reconnectAttempts++;
            var counter = maxAttempts > 0 ? $"{_reconnectAttempts}/{maxAttempts}" : _reconnectAttempts.ToString();
            StatusText = $"重连第 {counter} 次…";
            AppLog($"自动重连 {_channel.Options.EndpointText}（第 {counter} 次，间隔 {Math.Max(5, ReconnectIntervalSeconds)}s）…", AppLogLevel.Warn);

            try
            {
                // 重连前确保轮询完全停止，避免重连过程中还在循环读取数据干扰连接
                await StopPollingAsync();
                await _channel.DisconnectAsync();
                await _channel.ConnectAsync();

                // 握手成功后再试读一轮，读不通不算重连成功，继续下一次重试
                var verify = await _channel.ReadAllAsync();
                if (verify.Count > 0 && verify.All(s => !s.Ok))
                {
                    await _channel.DisconnectAsync();
                    throw new FinsException("重连握手成功但读取变量全部失败");
                }

                _consecutivePollFailures = 0;
                _lastPollError = string.Empty;
                _reconnectAttempts = 0;
                _reconnectSuppressed = false;
                _lastReconnectAttemptUtc = DateTime.MinValue;
                IsConnected = true;
                StatusText = $"已重连 {_channel.Options.EndpointText}（源节点 {_channel.Client.SourceNodeInUse}）";
                AppLog("重连成功，已恢复通讯与轮询。");
                StartPolling();
                ApplySnapshots(verify, 0);
            }
            catch (Exception ex)
            {
                IsConnected = false;
                StatusText = "等待重连…";
                AppLog($"重连失败（第 {counter} 次）：{ex.Message}", AppLogLevel.Error);
            }
        }
        finally
        {
            _reconnecting = false;
        }
    }

    private void StartPolling()
    {
        if (!IsConnected || IsPolling)
        {
            return;
        }

        _polling.PeriodMs = ParseInt(PeriodText, 200);
        _polling.Start();
        IsPolling = true;
        AppLog($"开始后台轮询，周期 {_polling.PeriodMs} ms。");
    }

    private async Task StopPollingAsync()
    {
        if (!IsPolling)
        {
            return;
        }

        await _polling.StopAsync();
        IsPolling = false;
        AppLog("后台轮询已停止。");
    }

    private void OnPollUpdated(object? sender, PollResult result)
    {
        _dispatcher.Post(new Action(() =>
        {
            // 已断开或正在重连时忽略残留的轮询结果
            if (_reconnecting || !_wantConnected)
            {
                return;
            }

            // ReadTagAsync 会把通讯异常转换成失败快照，ReadAllAsync 不会抛异常，
            // 因此 PollResult.Error 为空并不代表本轮通讯成功，必须结合快照失败情况判断。
            var allFailed = result.Snapshots.Count == 0 || result.FailCount >= result.Snapshots.Count;
            if (result.Success && !allFailed)
            {
                _consecutivePollFailures = 0;
                ApplySnapshots(result.Snapshots, result.CycleMs);
                return;
            }

            ErrorCount++;
            var pollError = result.Error
                ?? result.Snapshots.FirstOrDefault(s => !s.Ok)?.Error
                ?? "本轮变量读取全部失败";
            if (!string.Equals(_lastPollError, pollError, StringComparison.Ordinal))
            {
                _lastPollError = pollError;
                AppLog("轮询失败：" + pollError, AppLogLevel.Error);
            }

            // 只有全部变量读取失败才累计通讯失败次数；个别变量地址/类型错误不算断线
            if (allFailed)
            {
                _consecutivePollFailures++;
            }

            if (_wantConnected && !_reconnecting &&
                (!_channel.IsConnected || _consecutivePollFailures >= ReconnectFailThreshold))
            {
                IsConnected = false;
                if (IsPolling)
                {
                    _ = StopPollingAsync();
                }

                _lastReconnectAttemptUtc = DateTime.MinValue;
                if (AutoReconnect)
                {
                    StatusText = "准备重连…";
                    AppLog($"连续 {Math.Max(1, _consecutivePollFailures)} 次轮询失败，判定通讯中断，开始自动重连。", AppLogLevel.Warn);
                }
                else
                {
                    StatusText = "通讯中断";
                    AppLog($"连续 {Math.Max(1, _consecutivePollFailures)} 次轮询失败，通讯中断；未勾选自动重连。", AppLogLevel.Error);
                }
            }
        }));
    }

    private async Task ReadOnceAsync()
    {
        if (!IsConnected)
        {
            AppLog("未连接 PLC，无法读取。", AppLogLevel.Warn);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var snapshots = await _channel.ReadAllAsync();
        stopwatch.Stop();
        ApplySnapshots(snapshots, stopwatch.Elapsed.TotalMilliseconds);
    }

    /// <summary>把一轮快照分发到变量表与两个轴面板。</summary>
    private void ApplySnapshots(IReadOnlyList<TagSnapshot> snapshots, double cycleMs)
    {
        LastCycleMs = cycleMs;
        var map = new Dictionary<string, TagSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var snapshot in snapshots)
        {
            map[snapshot.Tag.Name] = snapshot;
            if (_rows.TryGetValue(snapshot.Tag.Name, out var row))
            {
                row.Apply(snapshot);
            }
        }

        AxisA.Apply(map);
        AxisB.Apply(map);
        RecordCurveSamples(map);
    }

    #endregion

    #region 实时曲线

    private void RecordCurveSamples(Dictionary<string, TagSnapshot> map)
    {
        if (!IsCurveMonitoring)
        {
            return;
        }

        var now = DateTime.Now;
        _curveA.Append(map, now);
        _curveB.Append(map, now);
    }

    private void RebuildCurveTagChoices()
    {
        CurveTagChoices.Clear();
        foreach (var tag in _channel.Catalog.Snapshot())
        {
            if (tag.IsInternal)
            {
                continue;
            }

            int count = tag.IsArray ? Math.Max(1, tag.ArrayLength) : 1;
            for (int i = 0; i < count; i++)
            {
                string indexText = tag.IsArray ? $"[{i}]" : string.Empty;
                string desc = string.IsNullOrWhiteSpace(tag.Description) ? tag.Name : tag.Description;
                string format = tag.DataType is PlcDataType.Bool or PlcDataType.Int16 or PlcDataType.Int32 or PlcDataType.Word or PlcDataType.DWord ? "0" : "0.###";
                CurveTagChoices.Add(new CurveTagChoice
                {
                    TagName = tag.Name,
                    ElementIndex = i,
                    DefaultLabel = tag.IsArray ? $"{tag.Name}[{i}]" : tag.Name,
                    DefaultFormat = format,
                    DisplayText = $"{tag.Name}{indexText} · {desc}"
                });
            }
        }

        SelectedCurveTagChoice = CurveTagChoices.FirstOrDefault();
    }

    private void RebuildCurveSlotChoices()
    {
        var axis = _curveConfig.GetAxis(CurveAxisIndex == 1 ? "B" : "A");
        int previous = SelectedCurveSlotIndex;
        CurveSlotChoices.Clear();
        for (int i = 0; i < axis.Slots.Count && i < 4; i++)
        {
            CurveSlotChoices.Add(new CurveSlotChoice
            {
                Index = i,
                DisplayText = $"图 {i + 1} · {axis.Slots[i].Title}"
            });
        }

        SelectedCurveSlotIndex = previous >= 0 && previous < CurveSlotChoices.Count ? previous : 0;
    }

    private void RefreshCurveSeriesRows()
    {
        var axis = _curveConfig.GetAxis(CurveAxisIndex == 1 ? "B" : "A");
        CurveSeriesRows.Clear();
        for (int slotIndex = 0; slotIndex < axis.Slots.Count && slotIndex < 4; slotIndex++)
        {
            var slot = axis.Slots[slotIndex];
            foreach (var series in slot.Series)
            {
                string label = string.IsNullOrWhiteSpace(series.Label)
                    ? (series.ElementIndex > 0 ? $"{series.TagName}[{series.ElementIndex}]" : series.TagName)
                    : series.Label;
                string indexText = series.ElementIndex > 0 ? $"[{series.ElementIndex}]" : string.Empty;
                CurveSeriesRows.Add(new CurveSeriesRowViewModel
                {
                    AxisPrefix = axis.Prefix,
                    SlotIndex = slotIndex,
                    Series = series,
                    DisplayText = $"图{slotIndex + 1} {slot.Title} · {label} ← {series.TagName}{indexText}"
                });
            }
        }

        SelectedCurveSeries = null;
    }

    private void AddCurveSeries()
    {
        if (SelectedCurveTagChoice is not { } choice)
        {
            AppLog("请先在“变量”下拉中选择要添加到曲线的变量。", AppLogLevel.Warn);
            return;
        }

        var axis = _curveConfig.GetAxis(CurveAxisIndex == 1 ? "B" : "A");
        int slotIndex = Math.Clamp(SelectedCurveSlotIndex, 0, Math.Min(3, axis.Slots.Count - 1));
        var slot = axis.Slots[slotIndex];
        if (slot.Series.Any(s => string.Equals(s.TagName, choice.TagName, StringComparison.OrdinalIgnoreCase) && s.ElementIndex == choice.ElementIndex))
        {
            AppLog($"实时曲线「{axis.Title} · {slot.Title}」已包含变量 {choice.TagName}[{choice.ElementIndex}]，无需重复添加。", AppLogLevel.Warn);
            return;
        }

        slot.Series.Add(new CurveSeriesConfig
        {
            TagName = choice.TagName,
            ElementIndex = choice.ElementIndex,
            Label = choice.DefaultLabel,
            Format = choice.DefaultFormat
        });
        SaveCurveConfig();
        ApplyCurveConfig(resetMonitorClock: true);
        AppLog($"已添加曲线监控变量：{axis.Title} · {slot.Title} ← {choice.TagName}[{choice.ElementIndex}]（已保存到 config/curve.json）。", AppLogLevel.Info);
    }

    private void RemoveCurveSeries()
    {
        if (SelectedCurveSeries is not { } row)
        {
            AppLog("请先在曲线变量列表中选中要删除的变量。", AppLogLevel.Warn);
            return;
        }

        var axis = _curveConfig.GetAxis(row.AxisPrefix);
        bool removed = row.SlotIndex >= 0 && row.SlotIndex < axis.Slots.Count &&
                       axis.Slots[row.SlotIndex].Series.Remove(row.Series);
        if (!removed)
        {
            AppLog("未找到要删除的曲线变量（配置可能已被修改），已刷新列表。", AppLogLevel.Warn);
            RefreshCurveSeriesRows();
            return;
        }

        SaveCurveConfig();
        ApplyCurveConfig(resetMonitorClock: true);
        AppLog($"已删除曲线监控变量：轴 {axis.Prefix} · {row.DisplayText}（已保存到 config/curve.json）。", AppLogLevel.Info);
    }

    private void SaveCurveConfig() => _curveConfig.Save(_curvePath);

    private void ApplyCurveConfig(bool resetMonitorClock)
    {
        _curveA.ApplyConfig(_curveConfig.GetAxis("A"));
        _curveB.ApplyConfig(_curveConfig.GetAxis("B"));
        if (resetMonitorClock)
        {
            if (IsCurveMonitoring)
            {
                _curveMonitorClock.Restart();
            }
            else
            {
                _curveMonitorClock.Reset();
            }

            UpdateCurveMonitorTime();
        }

        RebuildCurveSlotChoices();
        RefreshCurveSeriesRows();
    }

    private void StartCurveMonitoring()
    {
        if (!IsConnected)
        {
            CurveStatusText = "未连接";
            AppLog("尚未连接 PLC，无法开始实时曲线监控。", AppLogLevel.Warn);
            return;
        }

        if (IsCurveMonitoring)
        {
            return;
        }

        _curveA.Clear();
        _curveB.Clear();
        _curveA.AutoFollow = true;
        _curveB.AutoFollow = true;
        _curveAutoStopAt = null;
        _curveAutoStopped = false;
        _curveHasMonitored = true;
        IsCurveMonitoring = true;
        _curveMonitorClock.Restart();
        UpdateCurveMonitorTime();
        UpdateCurveStatus();
        AppLog("开始实时曲线监控（已清空旧曲线，监控时间从 00:00:00 重新计时）。");
    }

    private void StopCurveMonitoring()
    {
        if (!IsCurveMonitoring)
        {
            return;
        }

        _curveAutoStopped = false;
        StopCurveMonitoringInternal("已停止监控（保留已采集曲线）", AppLogLevel.Info);
    }

    private void StopCurveMonitoringInternal(string statusText, AppLogLevel logLevel)
    {
        if (!IsCurveMonitoring)
        {
            UpdateCurveStatus();
            return;
        }

        IsCurveMonitoring = false;
        _curveMonitorClock.Stop();
        _curveAutoStopAt = null;
        CurveStatusText = statusText;
        UpdateCurveMonitorTime();
        AppLog(statusText, logLevel);
    }

    private void ClearCurves()
    {
        _curveA.Clear();
        _curveB.Clear();
        if (IsCurveMonitoring)
        {
            _curveMonitorClock.Restart();
            CurveStatusText = "监控中 · 已清空曲线";
        }
        else
        {
            _curveMonitorClock.Reset();
            CurveStatusText = "已清空曲线数据";
        }

        _curveAutoStopped = false;
        UpdateCurveMonitorTime();
        AppLog("已清空实时曲线数据。", AppLogLevel.Debug);
    }

    /// <summary>测试序列开始时恢复因序列停止而自动停止的监控；手动停止或从未开始时不自动恢复。</summary>
    private void ResumeCurveForSequence()
    {
        _curveAutoStopAt = null;
        if (_curveAutoStopped && !IsCurveMonitoring)
        {
            _curveAutoStopped = false;
            IsCurveMonitoring = true;
            _curveMonitorClock.Start();
            UpdateCurveStatus();
            UpdateCurveMonitorTime();
            AppLog("测试序列开始，恢复实时曲线监控。", AppLogLevel.Info);
            return;
        }

        UpdateCurveStatus();
        UpdateCurveMonitorTime();
    }

    /// <summary>测试序列停止后，曲线继续监控 10 秒再自动停止。</summary>
    private void BeginCurveAutoStopCountdown()
    {
        if (!IsCurveMonitoring)
        {
            UpdateCurveStatus();
            return;
        }

        _curveAutoStopped = false;
        _curveAutoStopAt = DateTime.Now.AddSeconds(10);
        UpdateCurveStatus();
        AppLog("测试序列已停止，曲线继续监控 10 秒后自动停止（保留波形便于排查）。");
    }

    private void UpdateCurveAutoStop()
    {
        if (_curveAutoStopAt is not DateTime stopAt)
        {
            return;
        }

        if (DateTime.Now < stopAt)
        {
            UpdateCurveStatus();
            return;
        }

        _curveAutoStopAt = null;
        _curveAutoStopped = true;
        if (IsCurveMonitoring)
        {
            IsCurveMonitoring = false;
            _curveMonitorClock.Stop();
        }

        CurveStatusText = "已停止（序列结束）";
        UpdateCurveMonitorTime();
        AppLog("实时曲线监控已自动停止（测试序列停止满 10 秒，保留已采集曲线）。");
    }

    private void UpdateCurveMonitorTime()
    {
        int totalSeconds = (int)Math.Floor(Math.Max(0, _curveMonitorClock.Elapsed.TotalSeconds));
        string text = $"监控时间 {totalSeconds / 3600:00}:{totalSeconds % 3600 / 60:00}:{totalSeconds % 60:00}";
        if (!string.Equals(_curveMonitorTimeText, text, StringComparison.Ordinal))
        {
            CurveMonitorTimeText = text;
        }
    }

    private void UpdateCurveStatus()
    {
        if (IsCurveMonitoring)
        {
            if (_curveAutoStopAt is DateTime stopAt)
            {
                int remain = Math.Max(0, (int)Math.Ceiling((stopAt - DateTime.Now).TotalSeconds));
                CurveStatusText = $"监控中 · {remain} 秒后停止";
            }
            else
            {
                CurveStatusText = "监控中";
            }
        }
        else if (!IsConnected)
        {
            CurveStatusText = "未连接";
        }
        else if (_curveAutoStopped)
        {
            CurveStatusText = "已停止（序列结束）";
        }
        else
        {
            CurveStatusText = _curveHasMonitored ? "已停止" : "已连接";
        }
    }

    #endregion

    #region 变量写入与诊断

    private async Task WriteSelectedAsync()
    {
        if (SelectedTag is null)
        {
            AppLog("请先在变量表中选择一个变量。", AppLogLevel.Warn);
            return;
        }

        if (!SelectedTag.Tag.IsWritable)
        {
            AppLog($"{SelectedTag.Tag.Name} 是只读变量。", AppLogLevel.Warn);
            return;
        }

        try
        {
            await _channel.WriteByNameAsync(SelectedTag.Tag.Name, WriteValueText);
            var check = await _channel.ReadTagAsync(SelectedTag.Tag);
            SelectedTag.Apply(check);
            AppLog(check.Ok
                ? $"写入 {SelectedTag.Tag.Name} = {WriteValueText} 成功，回读 = {check.Text}。"
                : $"写入 {SelectedTag.Tag.Name} = {WriteValueText} 成功，但回读失败：{check.Error}。", check.Ok ? AppLogLevel.Info : AppLogLevel.Error);
            if (!IsPolling)
            {
                await ReadOnceAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog($"写入 {SelectedTag.Tag.Name} 失败：{ex.Message}", AppLogLevel.Error);
        }
    }

    private async Task PulseSelectedAsync()
    {
        if (SelectedTag is null)
        {
            AppLog("请先在变量表中选择一个变量。", AppLogLevel.Warn);
            return;
        }

        var tag = SelectedTag.Tag;
        if (tag.DataType != PlcDataType.Bool)
        {
            AppLog($"{tag.Name} 不是 BOOL 变量，无法脉冲。", AppLogLevel.Warn);
            return;
        }

        try
        {
            await _channel.PulseAsync(tag, 200);
            var check = await _channel.ReadTagAsync(tag);
            SelectedTag.Apply(check);
            AppLog($"脉冲 {tag.Name}（TRUE 200 ms → FALSE），回读 = {check.Text}。", check.Ok ? AppLogLevel.Info : AppLogLevel.Warn);
            if (!IsPolling)
            {
                await ReadOnceAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog($"脉冲 {tag.Name} 失败：{ex.Message}", AppLogLevel.Error);
        }
    }

    private async Task ProbeReadAsync()
    {
        try
        {
            var area = ParseArea(ProbeArea);
            int word = ParseInt(ProbeWord, 0);
            int count = ParseInt(ProbeCount, 8);
            var (words, hex) = await _channel.ReadRawAsync(area, word, count);
            ProbeResult = $"{area.ToDisplayName()} 字地址 {word} 起 {count} 字读取成功：{Environment.NewLine}{hex}";
            AppLog($"诊断读取 {area}/{word} × {count}：{hex}");
        }
        catch (Exception ex)
        {
            ProbeResult = "读取失败：" + ex.Message;
            AppLog("诊断读取失败：" + ex.Message, AppLogLevel.Error);
        }
    }

    private async Task ProbeWriteAsync()
    {
        try
        {
            var area = ParseArea(ProbeArea);
            int word = ParseInt(ProbeWord, 0);
            ushort value = Convert.ToUInt16(ProbeWriteValue.Trim(), 16);
            await _channel.WriteRawWordAsync(area, word, value);
            ProbeResult = $"{area.ToDisplayName()} 字地址 {word} 写入 0x{value:X4} 成功。";
            AppLog($"诊断写入 {area}/{word} = 0x{value:X4}");
        }
        catch (Exception ex)
        {
            ProbeResult = "写入失败：" + ex.Message;
            AppLog("诊断写入失败：" + ex.Message, AppLogLevel.Error);
        }
    }

    /// <summary>
    /// 区域自检：用开源库分别读 D / W / CIO / H / A 五个区的字 0，
    /// 哪个区读得通，就把变量表的区域改成它并重连（解决 %M 到底落在哪个区的问题）。
    /// </summary>
    private async Task ProbeProtocolAsync()
    {
        if (!TryBuildOptions(out var options, out string error))
        {
            ProbeResult = "参数错误：" + error;
            AppLog("协议自检：连接参数错误 " + error, AppLogLevel.Warn);
            return;
        }

        ProbeResult = "自检中，请稍候…";
        AppLog("开始区域自检：D / W / CIO / H / A 五个区各读字 0。");

        // 先断开当前连接：不少 PLC 的 FINS/TCP 允许的连接数有限，自检要独占一条链路
        await DisconnectAsync();

        var (attempts, winner) = await ProtocolProbe.RunAsync(options, message => AppLogAuto(message));
        if (winner is null)
        {
            ProbeResult = "自检未找到能读通的区域：" + Environment.NewLine +
                          string.Join(Environment.NewLine, attempts.Select(a => $"{a.AreaName} → {a.Detail}"));
            AppLog("区域自检失败：五个区都读不通，请把上面的 [自检] 行发出来。", AppLogLevel.Error);
            return;
        }

        ProbeResult = $"自检通过：{winner.AreaName}（首字 0x{winner.Value:X4}，已切换并重连）";
        AppLog($"区域自检通过：{winner.AreaName} → {winner.Detail}");

        var area = ParseAreaName(winner.AreaName);
        foreach (var tag in _channel.Catalog.Tags)
        {
            tag.Area = area;
        }

        _channel.Catalog.Save(_tagsPath);
        SaveSettings();

        await ConnectAsync();
    }

    private void SaveTags()
    {
        _channel.Catalog.Save(_tagsPath);
        AppLog($"变量表已保存：{_tagsPath}");
    }

    /// <summary>从变量监视页表单添加变量并保存到 config/tags.json。</summary>
    private void AddTagFromForm()
    {
        string name = NewTagName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TagEditStatusText = "添加失败：变量名不能为空。";
            AppLog("添加变量失败：变量名不能为空。", AppLogLevel.Warn);
            return;
        }

        if (_channel.Catalog.Find(name) is not null)
        {
            TagEditStatusText = $"添加失败：变量 {name} 已存在。";
            AppLog($"添加变量失败：变量 {name} 已存在。", AppLogLevel.Warn);
            return;
        }

        string address = NewTagAddress.Trim();
        if (string.IsNullOrWhiteSpace(address))
        {
            TagEditStatusText = "CODESYS 地址不能为空";
            AppLog("添加变量失败：CODESYS 地址不能为空。", AppLogLevel.Warn);
            return;
        }

        if (!int.TryParse(NewTagArrayLengthText.Trim(), out int arrayLength) || arrayLength < 1 || arrayLength > 1024)
        {
            TagEditStatusText = "添加失败：数组长度需为 1~1024 的整数。";
            AppLog("添加变量失败：数组长度需为 1~1024 的整数。", AppLogLevel.Warn);
            return;
        }

        int typeIndex = Math.Clamp(NewTagTypeIndex, 0, TagTypeOptions.Count - 1);
        PlcDataType dataType = PlcDataTypeText.Parse(TagTypeOptions[typeIndex]);
        TagDirection direction = NewTagDirectionIndex switch
        {
            0 => TagDirection.Read,
            1 => TagDirection.ReadWrite,
            _ => TagDirection.Write
        };
        var area = ParseAreaName(Areas[Math.Clamp(NewTagAreaIndex, 0, Areas.Count - 1)]);

        var tag = new PlcTag
        {
            Name = name,
            DataType = dataType,
            CodesysAddress = address,
            Area = area,
            ArrayLength = arrayLength,
            Direction = direction,
            Description = NewTagDescription.Trim()
        };
        tag.Refresh();
        if (!string.IsNullOrWhiteSpace(tag.AddressError))
        {
            TagEditStatusText = $"添加失败：{tag.AddressError}";
            AppLog($"添加变量失败：{tag.AddressError}", AppLogLevel.Warn);
            return;
        }

        _channel.Catalog.Add(tag);
        var row = new TagRowViewModel(tag);
        Tags.Add(row);
        TagNames.Add(tag.Name);
        _rows[tag.Name] = row;
        _channel.Catalog.Save(_tagsPath);
        RebuildCurveTagChoices();

        NewTagName = string.Empty;
        NewTagAddress = string.Empty;
        NewTagArrayLengthText = "1";
        NewTagDescription = string.Empty;
        TagEditStatusText = $"已添加 {tag.Name}（{tag.FinsAddressText}）";
        AppLog($"变量监视已添加变量：{tag.Name}（{tag.DataType.ToDisplayName()}，{tag.CodesysAddress} → {tag.FinsAddressText}），已保存：{_tagsPath}", AppLogLevel.Info);
    }

    private void ToggleTagsQuickPanel()
    {
        IsTagsQuickPanelExpanded = !IsTagsQuickPanelExpanded;
    }

    /// <summary>删除变量监视中选中的变量，并从 config/tags.json 和 config/curve.json 中移除引用。</summary>
    private void DeleteSelectedTag()
    {
        if (SelectedTag is not { } selected)
        {
            AppLog("请先选中要删除的变量。", AppLogLevel.Warn);
            return;
        }

        string name = selected.Name;
        var removed = _channel.Catalog.Remove(name);
        if (removed is null)
        {
            TagEditStatusText = $"删除失败：未找到变量 {name}。";
            return;
        }

        Tags.Remove(selected);
        TagNames.Remove(name);
        _rows.Remove(name);
        SelectedTag = null;
        _channel.Catalog.Save(_tagsPath);
        RebuildCurveTagChoices();

        bool curveChanged = false;
        foreach (var axis in _curveConfig.Axes)
        {
            foreach (var slot in axis.Slots)
            {
                int count = slot.Series.RemoveAll(s => string.Equals(s.TagName, name, StringComparison.OrdinalIgnoreCase));
                curveChanged |= count > 0;
            }
        }

        if (curveChanged)
        {
            SaveCurveConfig();
            ApplyCurveConfig(resetMonitorClock: true);
        }

        TagEditStatusText = curveChanged
            ? $"已删除变量 {name}，并同步移除曲线中的引用。"
            : $"已删除变量 {name}。";
        AppLog($"变量监视已删除变量：{name}（已保存：{_tagsPath}）" + (curveChanged ? "，并同步更新 config/curve.json。" : "。"), AppLogLevel.Warn);
    }

    #endregion

    #region 测试序列

    /// <summary>任一轴启动序列时恢复曲线监控（若之前因序列结束进入倒计时）。</summary>
    private void OnSequenceStarted()
    {
        ResumeCurveForSequence();
    }

    /// <summary>序列库中所有正在运行的序列全部停止后，才开始曲线自动停止倒计时并刷新一次变量。</summary>
    private void OnSequenceStopped()
    {
        if (Sequences.Any(s => s.IsRunning))
        {
            return;
        }

        BeginCurveAutoStopCountdown();
        if (IsConnected)
        {
            _ = RefreshAfterSequenceAsync();
        }
    }

    private async Task RefreshAfterSequenceAsync()
    {
        try
        {
            await ReadOnceAsync();
        }
        catch
        {
            // 序列结束后刷新失败不影响序列结果
        }
    }

    #endregion

    #region 设置持久化

    private bool TryBuildOptions(out FinsOptions options, out string error)
    {
        options = new FinsOptions();
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(Host))
        {
            error = "IP 地址不能为空。";
            return false;
        }

        options.Host = Host.Trim();
        options.Port = ParseInt(PortText, 9600);
        options.Transport = ProtocolIndex == 1 ? FinsTransport.Udp : FinsTransport.Tcp;
        options.DestinationNode = (byte)Math.Clamp(ParseInt(DestinationNodeText, 1), 0, 255);
        options.SourceNode = (byte)Math.Clamp(ParseInt(SourceNodeText, 0), 0, 255);
        options.TimeoutMs = 2000;

        if (options.Port <= 0 || options.Port > 65535)
        {
            error = "端口号应在 1..65535 之间。";
            return false;
        }

        return true;
    }

    private void ApplyOptions(FinsOptions source)
    {
        var target = _channel.Options;
        target.Host = source.Host;
        target.Port = source.Port;
        target.Transport = source.Transport;
        target.DestinationNode = source.DestinationNode;
        target.SourceNode = source.SourceNode;
        target.TimeoutMs = source.TimeoutMs;
        OnPropertyChanged(nameof(FooterText));
    }

    private void LoadSettings()
    {
        _loadingSettings = true;
        _loadingLogFilter = true;
        try
        {
            if (!File.Exists(_settingsPath))
            {
                SelectedThemeOption = ThemeOptions.First(o => o.Mode == AppThemeMode.System);
                return;
            }

            var settings = JsonSerializer.Deserialize<ConnectionSettings>(File.ReadAllText(_settingsPath), SettingsJson);
            if (settings is null)
            {
                SelectedThemeOption = ThemeOptions.First(o => o.Mode == AppThemeMode.System);
                return;
            }

            Host = settings.Fins.Host;
            PortText = settings.Fins.Port.ToString();
            ProtocolIndex = settings.Fins.Transport == FinsTransport.Udp ? 1 : 0;
            DestinationNodeText = settings.Fins.DestinationNode.ToString();
            SourceNodeText = settings.Fins.SourceNode.ToString();
            PeriodText = settings.PeriodMs.ToString();
            AutoReconnect = settings.AutoReconnect;
            ReconnectIntervalSeconds = settings.ReconnectIntervalSeconds;
            ReconnectMaxAttempts = settings.ReconnectMaxAttempts;
            ApplyOptions(settings.Fins);
            TryApplyLogDirectory(settings.LogDirectory, saveSettings: false);

            AppThemeMode mode = ParseThemeMode(settings.Theme, settings.LightTheme);
            SelectedThemeOption = ThemeOptions.First(o => o.Mode == mode);

            LogFilterDebug = settings.LogFilterDebug;
            LogFilterInfo = settings.LogFilterInfo;
            LogFilterWarn = settings.LogFilterWarn;
            LogFilterError = settings.LogFilterError;
            LogKeyword = settings.LogKeyword ?? string.Empty;
            SelectedLogPresetIndex = settings.LogFilterPreset is >= 0 and <= 3 ? settings.LogFilterPreset : 0;

            // CPU 核心绑定：旧配置无 CpuCores 字段时默认绑定 2,3；空数组表示不限制
            int[] configuredCores = (settings.CpuCores ?? DefaultCpuCores)
                .Where(c => c >= 0)
                .Distinct()
                .OrderBy(c => c)
                .ToArray();
            _configuredCpuCores = configuredCores;
            CpuCoresText = configuredCores.Length == 0 ? string.Empty : CpuAffinityService.FormatCores(configuredCores);
        }
        catch (Exception ex)
        {
            AppLog("读取连接设置失败，使用默认值：" + ex.Message, AppLogLevel.Warn);
        }
        finally
        {
            _loadingLogFilter = false;
            RefreshLogsView();
            _loadingSettings = false;
        }
    }

    private void SaveSettings()
    {
        try
        {
            var settings = new ConnectionSettings
            {
                Fins = _channel.Options.Clone(),
                PeriodMs = ParseInt(PeriodText, 200),
                AutoReconnect = AutoReconnect,
                ReconnectIntervalSeconds = ReconnectIntervalSeconds,
                ReconnectMaxAttempts = ReconnectMaxAttempts,
                Theme = SelectedThemeOption?.Mode.ToString() ?? nameof(AppThemeMode.System),
                LogDirectory = _configuredLogDirectory,
                LogFilterDebug = LogFilterDebug,
                LogFilterInfo = LogFilterInfo,
                LogFilterWarn = LogFilterWarn,
                LogFilterError = LogFilterError,
                LogKeyword = LogKeyword,
                LogFilterPreset = SelectedLogPresetIndex,
                CpuCores = _configuredCpuCores.ToArray()
            };
            Directory.CreateDirectory(_configDirectory);
            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, SettingsJson));
        }
        catch (Exception ex)
        {
            AppLog("保存连接设置失败：" + ex.Message, AppLogLevel.Error);
        }
    }

    #endregion

    #region 日志与日志目录

    /// <summary>按当前筛选条件重算日志视图（不修改 Logs 集合本身）。</summary>
    private void RefreshLogsView()
    {
        VisibleLogs.Clear();
        foreach (LogEntry entry in Logs)
        {
            if (FilterLogEntry(entry))
            {
                VisibleLogs.Add(entry);
            }
        }
    }

    private void ClearLogs()
    {
        Logs.Clear();
        VisibleLogs.Clear();
    }

    /// <summary>日志过滤谓词：等级多选 + 关键字（只匹配日志正文，不区分大小写）。</summary>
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
        SaveSettings();
    }

    /// <summary>选择日志存储目录（跨平台文件夹选择器），选择后立即生效并写入配置。</summary>
    private async Task SelectLogDirectoryAsync()
    {
        string? picked = await _folderPicker.PickFolderAsync("选择日志存储目录", _logService.Directory);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            TryApplyLogDirectory(picked, saveSettings: true);
        }
    }

    private void OpenLogDirectory()
    {
        try
        {
            string directory = _logService.Directory;
            Directory.CreateDirectory(directory);
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"") { UseShellExecute = true });
            }
            else if (OperatingSystem.IsMacOS())
            {
                Process.Start(new ProcessStartInfo("open", $"\"{directory}\"") { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo("xdg-open", $"\"{directory}\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            AppLog("打开日志目录失败：" + ex.Message, AppLogLevel.Error);
        }
    }

    /// <summary>
    /// 切换日志目录：空白或与软件目录相同即视为默认；目录不可创建/不可写时保留原目录并报错。
    /// </summary>
    private void TryApplyLogDirectory(string? directory, bool saveSettings, bool forceDefault = false)
    {
        string resolved;
        try
        {
            resolved = _logService.ResolveDirectory(directory);
        }
        catch (Exception ex)
        {
            AppLog("日志目录路径无效：" + ex.Message, AppLogLevel.Error);
            LogDirectoryText = _logService.Directory;
            return;
        }

        if (forceDefault)
        {
            resolved = _logService.DefaultDirectory;
        }

        bool isDefault = string.Equals(resolved, _logService.DefaultDirectory, StringComparison.OrdinalIgnoreCase);
        string previousDirectory = _logService.Directory;
        bool changed = !string.Equals(previousDirectory, resolved, StringComparison.OrdinalIgnoreCase);

        try
        {
            _logService.SetDirectory(isDefault ? null : resolved);
        }
        catch (Exception ex)
        {
            AppLog($"日志目录不可用（{resolved}）：{ex.Message}", AppLogLevel.Error);
            LogDirectoryText = _logService.Directory;
            return;
        }

        _configuredLogDirectory = isDefault ? string.Empty : resolved;
        LogDirectoryText = _logService.Directory;
        OnPropertyChanged(nameof(LogDirectoryModeText));
        OnPropertyChanged(nameof(LogFilePathText));

        if (saveSettings && !_loadingSettings)
        {
            SaveSettings();
        }

        if (changed)
        {
            AppLog($"日志存储目录已切换为：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}。", AppLogLevel.Info);
        }
        else if (saveSettings)
        {
            AppLog($"日志存储目录保持不变：{_logService.Directory}（{LogDirectoryModeText}）。", AppLogLevel.Debug);
        }
    }

    /// <summary>启动时按配置应用 CPU 核心绑定（Linux）；失败只记录警告，不阻止软件启动。</summary>
    private void ApplyCpuAffinityOnStartup()
    {
        if (!_cpuAffinity.IsSupported)
        {
            return;
        }

        if (!TryParseCpuCores(CpuCoresText, out List<int> cores, out string parseError))
        {
            CpuAffinityStatusText = "配置无效";
            AppLog($"CPU 核心绑定配置无效（{CpuCoresText}）：{parseError}，按不限制运行。", AppLogLevel.Warn);
            return;
        }

        if (_cpuAffinity.TryBind(cores, out string message))
        {
            CpuAffinityStatusText = message;
            AppLog($"CPU 核心绑定：{message}。", AppLogLevel.Info);
        }
        else
        {
            CpuAffinityStatusText = "未生效：" + message;
            AppLog($"CPU 核心绑定未生效（配置：{CpuCoresText}）：{message}。", AppLogLevel.Warn);
        }
    }

    /// <summary>界面点击“应用”：校验输入，立即绑定到指定核心并保存到 connection.json；无效输入不覆盖配置。</summary>
    private void ApplyCpuAffinityFromUi()
    {
        if (!_cpuAffinity.IsSupported)
        {
            return;
        }

        if (!TryParseCpuCores(CpuCoresText, out List<int> cores, out string parseError))
        {
            CpuAffinityStatusText = "格式错误";
            AppLog($"CPU 核心绑定格式错误（{CpuCoresText}）：{parseError}", AppLogLevel.Warn);
            return;
        }

        if (!_cpuAffinity.TryBind(cores, out string message))
        {
            CpuAffinityStatusText = "未生效：" + message;
            AppLog($"CPU 核心绑定未生效（配置：{CpuCoresText}）：{message}", AppLogLevel.Warn);
            return;
        }

        _configuredCpuCores = cores.ToArray();
        CpuCoresText = cores.Count == 0 ? string.Empty : CpuAffinityService.FormatCores(cores);
        CpuAffinityStatusText = message;
        AppLog($"CPU 核心绑定：{message}（已保存到配置）。", AppLogLevel.Info);
        SaveSettings();
    }

    /// <summary>解析核心列表文本：逗号/中文逗号/空格/分号分隔；空文本表示不限制（返回空列表）。</summary>
    private static bool TryParseCpuCores(string? text, out List<int> cores, out string error)
    {
        cores = new List<int>();
        error = string.Empty;
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return true;
        }

        string[] tokens = trimmed.Split(new[] { ',', '，', ';', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string token in tokens)
        {
            if (!int.TryParse(token.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int core) || core < 0)
            {
                error = "请输入非负整数核心编号，多个核心用逗号分隔（如 2,3）";
                cores.Clear();
                return false;
            }

            if (!cores.Contains(core))
            {
                cores.Add(core);
            }
        }

        cores.Sort();
        return true;
    }

    /// <summary>写日志：按等级格式化并落盘（Serilog），后台线程调用时切回 UI 线程更新日志列表。</summary>
    private void AppLog(string message, AppLogLevel level = AppLogLevel.Info)
    {
        var timestamp = DateTime.Now;
        _logService.Write(level, message);

        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.Post(new Action(() => AppendLogEntry(new LogEntry(timestamp, level, message))));
            return;
        }

        AppendLogEntry(new LogEntry(timestamp, level, message));
    }

    private void AppendLogEntry(LogEntry entry)
    {
        Logs.Add(entry);
        while (Logs.Count > 1000)
        {
            Logs.RemoveAt(0);
        }

        if (FilterLogEntry(entry))
        {
            VisibleLogs.Add(entry);
            while (VisibleLogs.Count > 1000)
            {
                VisibleLogs.RemoveAt(0);
            }
        }

        LatestLogText = entry.DisplayText;
        LatestLogLevel = entry.Level;
    }

    /// <summary>按日志文本自动判定等级：核心库/轴/序列回调只有文本，按关键词区分 ERROR / WARN / INFO。</summary>
    private void AppLogAuto(string message)
    {
        AppLog(message, ClassifyLogLevel(message));
    }

    private static AppLogLevel ClassifyLogLevel(string message)
    {
        if (message.Contains("失败", StringComparison.Ordinal) ||
            message.Contains("异常", StringComparison.Ordinal) ||
            message.Contains("错误", StringComparison.Ordinal) ||
            message.Contains("读不通", StringComparison.Ordinal) ||
            message.Contains("无法", StringComparison.Ordinal))
        {
            return AppLogLevel.Error;
        }

        if (message.Contains("超时", StringComparison.Ordinal) ||
            message.Contains("取消", StringComparison.Ordinal) ||
            message.Contains("中断", StringComparison.Ordinal) ||
            message.Contains("未连接", StringComparison.Ordinal) ||
            message.Contains("请先", StringComparison.Ordinal) ||
            message.Contains("只读", StringComparison.Ordinal) ||
            message.Contains("重连", StringComparison.Ordinal) ||
            message.Contains("未勾选", StringComparison.Ordinal))
        {
            return AppLogLevel.Warn;
        }

        return AppLogLevel.Info;
    }

    #endregion

    private static int ParseInt(string text, int fallback) =>
        int.TryParse(text?.Trim(), out int value) ? value : fallback;

    private static FinsMemoryArea ParseArea(string text) => text switch
    {
        "W 工作区" => FinsMemoryArea.Work,
        "CIO 区" => FinsMemoryArea.Cio,
        "H 保持区" => FinsMemoryArea.Holding,
        "A 辅助区" => FinsMemoryArea.Auxiliary,
        _ => FinsMemoryArea.Dm
    };

    /// <summary>把自检结果里的显示名（“D 数据区”等）转回区域枚举。</summary>
    private static FinsMemoryArea ParseAreaName(string displayName) => displayName switch
    {
        var s when s.StartsWith('W') => FinsMemoryArea.Work,
        var s when s.StartsWith("CIO") => FinsMemoryArea.Cio,
        var s when s.StartsWith('H') => FinsMemoryArea.Holding,
        var s when s.StartsWith('A') => FinsMemoryArea.Auxiliary,
        _ => FinsMemoryArea.Dm
    };

    /// <summary>窗口关闭时释放后台任务与连接。</summary>
    public void Shutdown()
    {
        try
        {
            AppLog("应用关闭。", AppLogLevel.Info);
            foreach (var sequence in Sequences)
            {
                sequence.CancelForShutdown();
            }
            _polling.Stop();
            _channel.Disconnect();
            _channel.Dispose();
        }
        catch
        {
            // 关闭阶段的异常不弹出
        }
    }

    private sealed class ConnectionSettings
    {
        public FinsOptions Fins { get; set; } = new();

        public int PeriodMs { get; set; } = 200;

        public bool AutoReconnect { get; set; } = true;

        public int ReconnectIntervalSeconds { get; set; } = 5;

        public int ReconnectMaxAttempts { get; set; } = 0;

        /// <summary>主题模式（深色 / 浅色 / 跟随系统）；首次无配置默认跟随系统。</summary>
        public string Theme { get; set; } = nameof(AppThemeMode.System);

        /// <summary>旧版布尔主题字段，仅用于兼容历史设置文件，不再写入。</summary>
        public bool LightTheme { get; set; } = false;

        /// <summary>日志存储目录；空字符串表示默认目录（软件所在目录）。</summary>
        public string LogDirectory { get; set; } = string.Empty;

        /// <summary>日志筛选：是否显示 DEBUG 等级。</summary>
        public bool LogFilterDebug { get; set; } = true;

        /// <summary>日志筛选：是否显示 INFO 等级。</summary>
        public bool LogFilterInfo { get; set; } = true;

        /// <summary>日志筛选：是否显示 WARN 等级。</summary>
        public bool LogFilterWarn { get; set; } = true;

        /// <summary>日志筛选：是否显示 ERROR 等级。</summary>
        public bool LogFilterError { get; set; } = true;

        /// <summary>日志筛选关键字（不区分大小写）。</summary>
        public string LogKeyword { get; set; } = string.Empty;

        /// <summary>日志快捷筛选组合：0 全部 / 1 仅警告及以上 / 2 仅错误 / 3 自定义。</summary>
        public int LogFilterPreset { get; set; }

        /// <summary>Linux 版 CPU 核心绑定列表；空数组表示不限制，缺省（旧配置）默认绑定 2,3。</summary>
        public int[]? CpuCores { get; set; } = DefaultCpuCores.ToArray();
    }

    /// <summary>解析主题模式；优先新字段 Theme，缺失时回退旧布尔 LightTheme。</summary>
    private static AppThemeMode ParseThemeMode(string? theme, bool legacyLightTheme)
    {
        if (!string.IsNullOrWhiteSpace(theme) &&
            Enum.TryParse(theme, ignoreCase: true, out AppThemeMode mode))
        {
            return mode;
        }

        return legacyLightTheme ? AppThemeMode.Light : AppThemeMode.Dark;
    }
}
