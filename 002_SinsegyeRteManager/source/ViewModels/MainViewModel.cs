using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renci.SshNet.Common;
using SinsegyeRteManager.Infrastructure;
using Tools.Wpf.Common.Logging;
using SinsegyeRteManager.Infrastructure.Settings;
using SinsegyeRteManager.Infrastructure.Theme;
using SinsegyeRteManager.Models;
using SinsegyeRteManager.Services;

namespace SinsegyeRteManager.ViewModels;

/// <summary>
/// 主窗口 ViewModel：连接管理 + RTE 服务操作 + 资产信息（SN / 产品型号）写入 + 运行日志。
/// </summary>
public partial class MainViewModel : ObservableObject
{
    /// <summary>重启 RTE 服务。</summary>
    public const string RestartRteScript = "sudo systemctl restart sinsegyerte.service";

    /// <summary>停止 RTE 服务。</summary>
    public const string StopRteScript = "sudo systemctl stop sinsegyerte.service";

    /// <summary>删除控制器上的应用程序目录。</summary>
    public const string DeleteApplicationScript = "sudo rm -rf /opt/SinsegyeRTE/PlcLogic/Application/Application.app";

    /// <summary>读取 DMI（系统 + 基板）信息。</summary>
    public const string ReadDmiScript =
        "echo '===SYSTEM==='; dmidecode -t 1; echo '===BASEBOARD==='; dmidecode -t 2";

    /// <summary>读取 CPU 核心数、GRUB 默认内核参数配置 + 当前已生效的内核参数。</summary>
    public const string ReadCpuConfigScript =
        "echo '===CORES==='; nproc --all 2>/dev/null || nproc; " +
        "echo '===GRUB 配置 (/etc/default/grub)==='; grep '^GRUB_CMDLINE_LINUX_DEFAULT=' /etc/default/grub; " +
        "echo '===当前生效参数 (/proc/cmdline)==='; cat /proc/cmdline";

    private const string SystemSection = "===SYSTEM===";
    private const string BaseboardSection = "===BASEBOARD===";
    private const int MaxLogLines = 2000;

    private readonly ISshService _sshService;
    private readonly IDialogService _dialogService;
    private readonly IClipboardService _clipboardService;
    private readonly IFileLogService _logService;
    private readonly IFolderPickerService _folderPicker;
    private readonly IThemeService _themeService;
    private readonly IAppSettingsService _appSettings;

    // 日志筛选状态：默认全部显示，持久化到 config/settings.json
    private bool _logFilterDebug = true;
    private bool _logFilterInfo = true;
    private bool _logFilterWarn = true;
    private bool _logFilterError = true;
    private int _selectedLogPresetIndex;
    private string _logKeyword = string.Empty;
    private bool _updatingLogFilter;

    public MainViewModel(
        ISshService sshService,
        IDialogService dialogService,
        IClipboardService clipboardService,
        IFileLogService logService,
        IFolderPickerService folderPicker,
        IThemeService themeService,
        IAppSettingsService appSettings)
    {
        _sshService = sshService;
        _dialogService = dialogService;
        _clipboardService = clipboardService;
        _logService = logService;
        _folderPicker = folderPicker;
        _themeService = themeService;
        _appSettings = appSettings;
        _logDirectoryText = _logService.Directory;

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

        // 断线自动重连：每 1 秒检查一次，按配置的间隔（最小 5 秒）发起一次重连尝试
        _reconnectTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _reconnectTimer.Tick += OnReconnectTimerTick;
        _reconnectTimer.Start();

        // 主题初始化由 App 启动时完成，这里只按当前主题选中下拉项（不触发保存）
        _selectedThemeOption = ThemeOptions.FirstOrDefault(o => o.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];

        AppendLog("软件启动。", AppLogLevel.Info);
        AppendLog($"日志存储目录：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}", AppLogLevel.Debug);
        AppendLog("就绪。请确认控制器地址与账号后点击“连接”。", AppLogLevel.Info);
    }

    // ---------------- 侧边栏与版本信息 ----------------

    /// <summary>侧边栏搜索关键字：匹配页面名称与关键词，命中项保留并高亮，未命中项隐藏。</summary>
    [ObservableProperty]
    private string _navSearchText = string.Empty;

    /// <summary>当前版本的发布日期（版本升级时同步修改）。</summary>
    public string VersionDateText { get; } = "2026-12-30";

    // ---------------- 断线自动重连状态 ----------------

    private readonly DispatcherTimer _reconnectTimer;
    private bool _reconnecting;
    private int _reconnectAttempts;
    private DateTime _lastReconnectAttemptUtc = DateTime.MinValue;
    private bool _reconnectSuppressed;

    /// <summary>用户主动连接后为 true（表示希望保持连接），手动断开或放弃重连后为 false。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    [NotifyPropertyChangedFor(nameof(IsConnectionSettingsEditable))]
    private bool _wantConnected;

    private async void OnReconnectTimerTick(object? sender, EventArgs e)
    {
        if (!WantConnected || _reconnecting || IsBusy || _sshService.IsConnected || !Settings.AutoReconnect || _reconnectSuppressed)
        {
            return;
        }

        var max = Math.Max(0, Settings.ReconnectMaxAttempts);
        if (max > 0 && _reconnectAttempts >= max)
        {
            _reconnectSuppressed = true;
            StatusText = $"自动重连已停止（已达 {max} 次），请手动连接";
            ConnectionState = "连接失败";
            AppendLog($"自动重连已达最大次数 {max}，已停止自动重试，请检查网络后手动连接。", AppLogLevel.Warn);
            return;
        }

        var interval = Math.Max(5, Settings.ReconnectIntervalSeconds);
        if ((DateTime.UtcNow - _lastReconnectAttemptUtc).TotalSeconds < interval)
        {
            return;
        }

        _lastReconnectAttemptUtc = DateTime.UtcNow;
        await DoAutoReconnectAttemptAsync(max);
    }

    /// <summary>执行一次自动重连尝试。</summary>
    private async Task DoAutoReconnectAttemptAsync(int maxAttempts)
    {
        _reconnecting = true;
        IsBusy = true;
        try
        {
            _reconnectAttempts++;
            var counter = maxAttempts > 0 ? $"{_reconnectAttempts}/{maxAttempts}" : _reconnectAttempts.ToString();
            ConnectionState = "连接中";
            StatusText = $"连接已断开，自动重连第 {counter} 次…";
            AppendLog($"检测到 SSH 连接已断开，自动重连 {Settings.Host}:{Settings.Port}（第 {counter} 次，间隔 {Math.Max(5, Settings.ReconnectIntervalSeconds)}s）…", AppLogLevel.Warn);

            try
            {
                await _sshService.ConnectAsync(Settings);
                IsConnected = true;
                _reconnectAttempts = 0;
                _reconnectSuppressed = false;
                _lastReconnectAttemptUtc = DateTime.MinValue;
                ConnectionState = "已连接";
                StatusText = $"已连接 {Settings.Host}:{Settings.Port}（已自动重连）";
                AppendLog("自动重连成功，SSH 会话已恢复。", AppLogLevel.Info);

                // 重连后刷新资产信息与 CPU 配置，界面数据保持最新
                await ReadAssetCoreAsync();
                await ReadCpuConfigCoreAsync();
            }
            catch (Exception ex)
            {
                IsConnected = false;
                ConnectionState = "连接失败";
                StatusText = "连接已断开，等待下次自动重连…";
                AppendLog($"自动重连第 {counter} 次失败：{Describe(ex)}", AppLogLevel.Error);
            }
        }
        finally
        {
            _reconnecting = false;
            IsBusy = false;
        }
    }

    /// <summary>操作前/操作中断线时的立即重连（单次尝试，成功后继续原操作）。</summary>
    private async Task<bool> TryReconnectAsync(string reason)
    {
        if (_sshService.IsConnected)
        {
            return true;
        }

        if (!WantConnected || !Settings.AutoReconnect || _reconnecting || !Settings.IsValid(out _))
        {
            return false;
        }

        _reconnecting = true;
        try
        {
            IsConnected = false;
            AppendLog($"{reason}，正在重连 {Settings.Host}:{Settings.Port} …", AppLogLevel.Warn);
            ConnectionState = "连接中";
            StatusText = "连接已断开，正在重连…";
            try
            {
                await _sshService.ConnectAsync(Settings);
                IsConnected = true;
                _reconnectAttempts = 0;
                _reconnectSuppressed = false;
                _lastReconnectAttemptUtc = DateTime.MinValue;
                ConnectionState = "已连接";
                StatusText = $"已连接 {Settings.Host}:{Settings.Port}（已自动重连）";
                AppendLog("重连成功，SSH 会话已恢复。", AppLogLevel.Info);
                return true;
            }
            catch (Exception ex)
            {
                IsConnected = false;
                ConnectionState = "连接失败";
                AppendLog("重连失败：" + Describe(ex), AppLogLevel.Error);
                return false;
            }
        }
        finally
        {
            _reconnecting = false;
        }
    }

    /// <summary>连接参数（默认 192.168.1.200:2224 / sinsegye）。</summary>
    public ConnectionSettings Settings { get; } = new();

    /// <summary>终端输出（带等级，界面按等级着色；最新在末尾）。</summary>
    public ObservableCollection<LogEntry> Logs { get; } = new();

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

    [RelayCommand]
    private void ClearLogKeyword() => LogKeyword = string.Empty;

    // ---------------- 主题 ----------------

    /// <summary>主题下拉选项：深色 / 浅色 / 跟随系统。</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } = new[]
    {
        new ThemeOption("深色", AppThemeMode.Dark),
        new ThemeOption("浅色", AppThemeMode.Light),
        new ThemeOption("跟随系统", AppThemeMode.System)
    };

    [ObservableProperty]
    private ThemeOption? _selectedThemeOption;

    [ObservableProperty]
    private string _latestLogText = string.Empty;

    [ObservableProperty]
    private AppLogLevel _latestLogLevel;

    partial void OnSelectedThemeOptionChanged(ThemeOption? value)
    {
        if (value is null)
        {
            return;
        }

        _themeService.Apply(value.Mode);
        AppendLog($"界面主题已切换为：{value.DisplayName}", AppLogLevel.Info);
    }

    // ---------------- 日志目录 ----------------

    [ObservableProperty]
    private string _logDirectoryText = string.Empty;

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

    // ---------------- 最近一次命令的退出码 ----------------

    /// <summary>终端标题栏的退出码文字：未执行过为 “—”，成功 “0”，失败为实际数字，异常为 “异常”。</summary>
    [ObservableProperty]
    private string _lastExitText = "—";

    /// <summary>最近一次命令是否成功；null 表示还没有执行过命令（标题栏徽标显示灰色）。</summary>
    [ObservableProperty]
    private bool? _lastExitOk;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestartRteCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopRteCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteApplicationCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallDebCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteSerialNumberCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteProductModelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReadAssetInfoCommand))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommandInputCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReadCpuConfigCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCpuProfileCommand))]
    [NotifyPropertyChangedFor(nameof(IsConnectionSettingsEditable))]
    private bool _isConnected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(DisconnectCommand))]
    [NotifyCanExecuteChangedFor(nameof(RestartRteCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopRteCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteApplicationCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallDebCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteSerialNumberCommand))]
    [NotifyCanExecuteChangedFor(nameof(WriteProductModelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReadAssetInfoCommand))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommandInputCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReadCpuConfigCommand))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCpuProfileCommand))]
    [NotifyPropertyChangedFor(nameof(StatusSummaryText))]
    [NotifyPropertyChangedFor(nameof(IsConnectionSettingsEditable))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusSummaryText))]
    private string _statusText = "未连接";

    /// <summary>连接状态（统一配色）：未连接 / 连接中 / 已连接 / 连接失败。</summary>
    [ObservableProperty]
    private string _connectionState = "未连接";

    /// <summary>
    /// SSH 连接参数是否可编辑：未连接时允许编辑；正在连接、连接成功（含保持会话的自动重连过程）时锁定为灰显不可修改，手动断开后恢复。
    /// </summary>
    public bool IsConnectionSettingsEditable => !IsConnected && !IsBusy && !WantConnected;

    /// <summary>底部状态栏右侧：连接状态、是否处理中与版本号汇总。</summary>
    public string StatusSummaryText => IsBusy ? $"{StatusText} · 处理中… · {AppVersion}" : $"{StatusText} · {AppVersion}";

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

    public string WindowTitle => $"Sinsegye RTE 控制器管理工具 · SinsegyeRteManager · {AppVersion}";

    // ---------------- 资产信息输入 ----------------

    /// <summary>待写入的 SN：输入框里写什么就原样写什么，不补任何前缀。</summary>
    [ObservableProperty]
    private string _serialNumber = string.Empty;

    /// <summary>待写入的产品型号（同时写入 /BP 基板型号与 /SP 系统型号）。</summary>
    [ObservableProperty]
    private string _productModel = string.Empty;

    /// <summary>amidelnx_64 在控制器上的位置（内部固定值，随程序自动部署，界面不再让用户填写）。</summary>
    private const string DefaultToolPath = "~/amidelnx_64";

    /// <summary>内嵌在程序里的 amidelnx_64 资源名（来自 DmiEditLnx64_5.22_66.zip，只取这一个可执行文件）。</summary>
    private const string EmbeddedToolResourceName = "SinsegyeRteManager.amidelnx_64";

    /// <summary>当前使用的 amidelnx_64 路径（控制器上缺工具时自动拷贝到此处）。</summary>
    private string _toolPath = DefaultToolPath;

    // ---------------- 资产信息回读 ----------------

    [ObservableProperty]
    private string _currentSerialNumber = "—";

    [ObservableProperty]
    private string _currentSystemModel = "—";

    [ObservableProperty]
    private string _currentBaseboardModel = "—";

    // ---------------- 连接 ----------------

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        if (!Settings.IsValid(out var error))
        {
            AppendLog(error!, AppLogLevel.Error);
            return;
        }

        IsBusy = true;
        ConnectionState = "连接中";
        StatusText = "正在连接…";
        AppendLog($"正在连接 {Settings.Host}:{Settings.Port}（用户 {Settings.UserName}）…");

        try
        {
            await _sshService.ConnectAsync(Settings);
            WantConnected = true;
            _reconnectAttempts = 0;
            _reconnectSuppressed = false;
            _lastReconnectAttemptUtc = DateTime.MinValue;
            IsConnected = true;
            ConnectionState = "已连接";
            StatusText = $"已连接 {Settings.Host}:{Settings.Port}";
            AppendLog("连接成功，SSH 会话已建立。", AppLogLevel.Info);

            // 连上后自动回读一次资产信息，方便核对当前 SN / 型号（输入框为空时才回填）
            await ReadAssetCoreAsync();

            // 同时读取 CPU 核心列表与当前 GRUB/内核参数，CPU 分配页直接可勾选
            await ReadCpuConfigCoreAsync();

            if (SerialNumber.Trim().Length == 0 && IsUsableValue(CurrentSerialNumber))
            {
                SerialNumber = CurrentSerialNumber;
            }

            if (ProductModel.Trim().Length == 0 && IsUsableValue(CurrentSystemModel))
            {
                ProductModel = CurrentSystemModel;
            }
        }
        catch (Exception ex)
        {
            // 只有首次连接失败才不算“保持连接”；已连上后仅后续步骤异常时不误关自动重连
            IsConnected = _sshService.IsConnected;
            if (!IsConnected)
            {
                WantConnected = false;
            }

            ConnectionState = IsConnected ? "已连接" : "连接失败";
            StatusText = IsConnected ? $"已连接 {Settings.Host}:{Settings.Port}" : "未连接";
            AppendLog("连接失败：" + Describe(ex), AppLogLevel.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanConnect() => !IsConnected && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanDisconnect))]
    private void Disconnect()
    {
        WantConnected = false;
        _reconnectAttempts = 0;
        _reconnectSuppressed = false;
        _lastReconnectAttemptUtc = DateTime.MinValue;
        _sshService.Disconnect();
        IsConnected = false;
        ConnectionState = "未连接";
        StatusText = "未连接";
        AppendLog("已断开 SSH 连接（已停止自动重连）。");
    }

    private bool CanDisconnect() => (IsConnected || WantConnected) && !IsBusy;

    // ---------------- CPU 分配（GRUB 内核参数，通用：读取核心 → 勾选实时核 → 写入） ----------------

    /// <summary>控制器上检测到的全部 CPU 核心，勾选的即实时核（isolcpus / nohz_full / rcu_nocbs）。</summary>
    public ObservableCollection<CpuCoreOption> CpuCores { get; } = new();

    [ObservableProperty]
    private string _cpuCoreSummary = "尚未读取";

    [ObservableProperty]
    private string _realtimeCoresText = "未选择";

    [ObservableProperty]
    private string _nonRealtimeCoresText = "—";

    /// <summary>根据勾选的实时核生成的 GRUB 内核参数预览。</summary>
    [ObservableProperty]
    private string _computedCpuParams = "—";

    /// <summary>勾选是否有效：至少 1 个实时核，且至少保留 1 个非实时核（irqaffinity 不能为空）。</summary>
    private bool _cpuSelectionValid;

    /// <summary>控制器当前已生效的内核参数摘要（isolcpus / nohz_full / rcu_nocbs / irqaffinity）。</summary>
    [ObservableProperty]
    private string _currentCpuParams = "—";

    private void OnCoreItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CpuCoreOption.IsRealtime))
        {
            UpdateCpuParamsFromSelection();
        }
    }

    private void UpdateCpuParamsFromSelection()
    {
        if (CpuCores.Count == 0)
        {
            RealtimeCoresText = "未选择";
            NonRealtimeCoresText = "—";
            ComputedCpuParams = "—";
            _cpuSelectionValid = false;
            ApplyCpuProfileCommand.NotifyCanExecuteChanged();
            return;
        }

        var realtime = CpuCores.Where(c => c.IsRealtime).Select(c => c.Index).OrderBy(i => i).ToList();
        var normal = CpuCores.Where(c => !c.IsRealtime).Select(c => c.Index).OrderBy(i => i).ToList();

        RealtimeCoresText = realtime.Count > 0 ? string.Join(",", realtime) : "未选择";
        NonRealtimeCoresText = normal.Count > 0 ? string.Join(",", normal) : "无";

        if (realtime.Count == 0)
        {
            ComputedCpuParams = "请至少勾选 1 个实时核";
            _cpuSelectionValid = false;
        }
        else if (normal.Count == 0)
        {
            ComputedCpuParams = "不能把所有核心都设为实时核，至少保留 1 个非实时核（irqaffinity）";
            _cpuSelectionValid = false;
        }
        else
        {
            var rt = string.Join(",", realtime);
            ComputedCpuParams = $"isolcpus={rt} nohz_full={rt} rcu_nocbs={rt} irqaffinity={string.Join(",", normal)}";
            _cpuSelectionValid = true;
        }

        ApplyCpuProfileCommand.NotifyCanExecuteChanged();
    }

    /// <summary>读取核心数、GRUB 配置与当前生效参数，并把当前 isolcpus 预勾选到核心列表里。</summary>
    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private Task ReadCpuConfigAsync() => RunIsolatedAsync(ReadCpuConfigCoreAsync);

    private async Task ReadCpuConfigCoreAsync()
    {
        var ok = await ExecuteAsync(ReadCpuConfigScript, "读取 CPU 核心与当前配置", useSudo: false);
        if (!ok || _lastResult is null)
        {
            return;
        }

        var lines = _lastResult.OutputLines;

        // 核心数：===CORES=== 后的第一行数字
        var coreCount = 0;
        var coresIdx = -1;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Contains("===CORES===", StringComparison.Ordinal))
            {
                coresIdx = i;
                break;
            }
        }

        if (coresIdx >= 0 && coresIdx + 1 < lines.Count)
        {
            int.TryParse(lines[coresIdx + 1].Trim(), out coreCount);
        }

        // 当前生效 cmdline：含 root= 或 BOOT_IMAGE= 的行
        var cmdline = lines.LastOrDefault(l => l.Contains("root=", StringComparison.Ordinal) || l.Contains("BOOT_IMAGE=", StringComparison.Ordinal))
                      ?? lines.LastOrDefault(l => l.Trim().Length > 0)
                      ?? string.Empty;

        CurrentCpuParams = string.Join("   ", CpuParamKeys.Select(key => ExtractKernelToken(cmdline, key) ?? $"{key}=未设置"));

        // 用当前生效的 isolcpus 作为默认勾选；没有则全部不勾
        var activeRealtime = new HashSet<int>();
        var activeIso = ExtractKernelToken(cmdline, "isolcpus");
        if (activeIso is not null)
        {
            foreach (var part in activeIso["isolcpus=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part.Trim(), out var n))
                {
                    activeRealtime.Add(n);
                }
            }
        }

        if (coreCount > 0)
        {
            foreach (var item in CpuCores)
            {
                item.PropertyChanged -= OnCoreItemChanged;
            }

            CpuCores.Clear();
            for (var i = 0; i < coreCount; i++)
            {
                var option = new CpuCoreOption(i, activeRealtime.Contains(i));
                option.PropertyChanged += OnCoreItemChanged;
                CpuCores.Add(option);
            }

            CpuCoreSummary = $"检测到 {coreCount} 个核心（CPU 0 ~ {coreCount - 1}），已按 isolcpus 预勾选：";
        }
        else
        {
            CpuCoreSummary = "未能解析核心数量（nproc --all 无输出），可查看终端输出排查。";
        }

        UpdateCpuParamsFromSelection();
    }

    private static readonly string[] CpuParamKeys = { "isolcpus", "nohz_full", "rcu_nocbs", "irqaffinity" };

    private static string? ExtractKernelToken(string cmdline, string key)
    {
        foreach (var token in cmdline.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.StartsWith(key + "=", StringComparison.Ordinal))
            {
                return token;
            }
        }

        return null;
    }

    private bool CanApplyCpuProfile() => IsConnected && !IsBusy && _cpuSelectionValid;

    /// <summary>把勾选的实时核生成的参数写入 /etc/default/grub（自动备份）并执行 update-grub。</summary>
    [RelayCommand(CanExecute = nameof(CanApplyCpuProfile))]
    private async Task ApplyCpuProfileAsync()
    {
        if (!_cpuSelectionValid)
        {
            return;
        }

        var parameters = ComputedCpuParams;
        var confirmed = _dialogService.Confirm(
            $"实时核（isolcpus / nohz_full / rcu_nocbs）：{RealtimeCoresText}\n非实时核（irqaffinity）：{NonRealtimeCoresText}\n\n将把以下内核参数写入 /etc/default/grub（原文件会自动备份为 grub.bak.时间戳）：\n{parameters}\n\n随后执行 sudo update-grub。\n修改完成后需要给控制器断电重启才会生效。\n是否继续？",
            "应用 CPU 分配");

        if (!confirmed)
        {
            AppendLog("已取消应用 CPU 分配。");
            return;
        }

        await RunIsolatedAsync(async () =>
        {
            AppendLog($"提示：实时核 = {RealtimeCoresText}，非实时核 = {NonRealtimeCoresText}", AppLogLevel.Warn);
            var ok = await ExecuteAsync(DmiScriptBuilder.BuildCpuProfileScript(parameters), "应用 CPU 分配（实时核 " + RealtimeCoresText + "）");
            if (ok)
            {
                AppendLog("GRUB 已更新，请给控制器断电重启后生效；重启后再点“读取核心与当前配置”核对 /proc/cmdline。", AppLogLevel.Warn);
            }
        });
    }

    // ---------------- RTE 操作 ----------------

    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private Task RestartRteAsync() => RunIsolatedAsync(() => ExecuteAsync(RestartRteScript, "重启 RTE 服务"));

    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private Task StopRteAsync() => RunIsolatedAsync(() => ExecuteAsync(StopRteScript, "停止 RTE 服务"));

    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private async Task DeleteApplicationAsync()
    {
        var confirmed = _dialogService.Confirm(
            "将从控制器删除应用程序目录：\n\n/opt/SinsegyeRTE/PlcLogic/Application/Application.app\n\n删除后 RTE 中将没有应用程序，需要重新从 CODESYS 下载。\n此操作不可恢复，是否继续？",
            "删除 Application.app");

        if (!confirmed)
        {
            AppendLog("已取消删除 Application.app。");
            return;
        }

        await RunIsolatedAsync(() => ExecuteAsync(DeleteApplicationScript, "删除 Application.app"));
    }

    private bool CanRunScript() => IsConnected && !IsBusy;

    // ---------------- 安装 DEB 包 ----------------

    /// <summary>本地选中的 .deb 安装包路径。</summary>
    [ObservableProperty]
    private string _debPackagePath = string.Empty;

    [RelayCommand]
    private void BrowseDebPackage()
    {
        var path = _dialogService.PickOpenFile(
            "选择要安装的 DEB 包",
            "Deb 安装包 (*.deb)|*.deb|所有文件 (*.*)|*.*");

        if (!string.IsNullOrEmpty(path))
        {
            DebPackagePath = path;
        }
    }

    /// <summary>上传本地 deb 包到控制器家目录，再执行 sudo dpkg -i 安装。</summary>
    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private async Task InstallDebAsync()
    {
        var local = DebPackagePath.Trim();
        if (local.Length == 0)
        {
            AppendLog("请先选择要安装的 .deb 包。", AppLogLevel.Warn);
            return;
        }

        if (!File.Exists(local))
        {
            AppendLog("本地文件不存在：" + local, AppLogLevel.Error);
            return;
        }

        var fileName = Path.GetFileName(local);
        if (!fileName.EndsWith(".deb", StringComparison.OrdinalIgnoreCase))
        {
            AppendLog("请选择 .deb 格式的安装包：" + fileName, AppLogLevel.Error);
            return;
        }

        var remoteDir = "/home/" + Settings.UserName;
        var remotePath = remoteDir + "/" + fileName;

        var confirmed = _dialogService.Confirm(
            $"将上传并安装 DEB 包：\n\n{fileName}\n\n上传到：{Settings.Host}:{remotePath}\n安装命令：sudo dpkg -i {fileName}（在 {remoteDir} 目录下执行）\n\n是否继续？",
            "安装 DEB 包");

        if (!confirmed)
        {
            AppendLog("已取消安装 DEB 包。");
            return;
        }

        await RunIsolatedAsync(async () =>
        {
            try
            {
                var sizeKb = Math.Max(1, new FileInfo(local).Length / 1024);
                AppendLog($"==> 上传 {fileName}（约 {sizeKb} KB）→ {Settings.Host}:{remotePath}");
                await UploadFileWithReconnectAsync(local, remotePath);
                AppendLog("    上传完成，远端大小校验一致。", AppLogLevel.Info);
            }
            catch (Exception ex)
            {
                AppendLog("    上传失败：" + Describe(ex), AppLogLevel.Error);
                LastExitText = "上传失败";
                LastExitOk = false;
                return;
            }

            var script = DmiScriptBuilder.BuildInstallDebScript(fileName);
            if (await ExecuteAsync(script, "安装 DEB 包"))
            {
                AppendLog($"DEB 包安装完成：{fileName}", AppLogLevel.Info);
            }
        });
    }

    // ---------------- 资产信息写入 / 回读 ----------------

    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private async Task WriteSerialNumberAsync()
    {
        var sn = SerialNumber.Trim();
        if (sn.Length == 0)
        {
            AppendLog("请先填写要写入的 SN。", AppLogLevel.Warn);
            return;
        }

        await RunIsolatedAsync(async () =>
        {
            // 工具不在控制器上时，自动从随程序分发的 zip 拷过去（无需手动上传/选目录）
            if (!await EnsureToolAsync())
            {
                return;
            }

            if (!DmiScriptBuilder.TryResolveTool(_toolPath, Settings.UserName, out var prefix, out var exe, out var error))
            {
                AppendLog(error!, AppLogLevel.Error);
                return;
            }

            var script = DmiScriptBuilder.BuildWriteSerialNumberScript(prefix, exe, sn);
            if (await ExecuteAsync(script, "写入 SN"))
            {
                await ReadAssetCoreAsync();
            }
        });
    }

    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private async Task WriteProductModelAsync()
    {
        var model = ProductModel.Trim();
        if (model.Length == 0)
        {
            AppendLog("请先填写要写入的产品型号。", AppLogLevel.Warn);
            return;
        }

        await RunIsolatedAsync(async () =>
        {
            if (!await EnsureToolAsync())
            {
                return;
            }

            if (!DmiScriptBuilder.TryResolveTool(_toolPath, Settings.UserName, out var prefix, out var exe, out var error))
            {
                AppendLog(error!, AppLogLevel.Error);
                return;
            }

            // 与现场文档一致：/BP 写基板型号（dmidecode -t 2 读取），/SP 写系统型号（dmidecode -t 1 读取）
            var script = DmiScriptBuilder.BuildWriteProductModelScript(prefix, exe, model);
            if (await ExecuteAsync(script, "写入产品型号"))
            {
                await ReadAssetCoreAsync();
            }
        });
    }

    // ---------------- 工具按需自动部署 ----------------

    /// <summary>
    /// 确保控制器上存在可执行的 amidelnx_64：
    /// 有就直接用；没有就把内嵌的 amidelnx_64 这一个文件拷到工具路径并 chmod +x。
    /// 只拷贝 amidelnx_64，不发 zip，也不发 pdf / readme 等其他文件。
    /// </summary>
    private async Task<bool> EnsureToolAsync()
    {
        var resolved = ResolveHomePath(_toolPath);

        // 已存在且可执行 → 不做任何拷贝
        if (await ToolExistsAsync(resolved))
        {
            return true;
        }

        AppendLog($"控制器上没有 {resolved}，自动拷贝 amidelnx_64 过去…", AppLogLevel.Warn);

        var slash = resolved.LastIndexOf('/');
        var remoteDir = slash > 0 ? resolved[..slash] : "/home/" + Settings.UserName;

        // 先确保目标目录存在（SFTP 上传不会自动建目录）
        if (!await ExecuteAsync(DmiScriptBuilder.BuildMakeDirectoryScript(remoteDir), "创建工具目录", useSudo: false))
        {
            return false;
        }

        string? tempFile = null;
        try
        {
            tempFile = ExtractEmbeddedToolToTemp();
            var sizeKb = Math.Max(1, new FileInfo(tempFile).Length / 1024);
            AppendLog($"    上传 amidelnx_64（约 {sizeKb} KB）→ {Settings.Host}:{resolved}");
            await UploadFileWithReconnectAsync(tempFile, resolved);
            AppendLog("    上传完成，远端大小校验一致。", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            AppendLog("    拷贝 amidelnx_64 失败：" + Describe(ex), AppLogLevel.Error);
            return false;
        }
        finally
        {
            if (tempFile is not null)
            {
                try
                {
                    File.Delete(tempFile);
                }
                catch
                {
                    // 临时文件清理失败不影响主流程
                }
            }
        }

        if (!await ExecuteAsync(DmiScriptBuilder.BuildChmodScript(resolved), "授予执行权限", useSudo: false))
        {
            return false;
        }

        if (!await ToolExistsAsync(resolved))
        {
            AppendLog("    工具仍不可执行，请检查文件权限。", AppLogLevel.Error);
            return false;
        }

        AppendLog($"    工具已就位：{resolved}", AppLogLevel.Info);
        return true;
    }

    /// <summary>把内嵌的 amidelnx_64 写到本地临时文件，供 SFTP 上传。</summary>
    private static string ExtractEmbeddedToolToTemp()
    {
        var assembly = typeof(MainViewModel).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedToolResourceName)
            ?? throw new InvalidOperationException("程序内缺少 amidelnx_64 资源：" + EmbeddedToolResourceName);

        var path = Path.Combine(Path.GetTempPath(), "SinsegyeRteManager_amidelnx_64");
        using var file = File.Create(path);
        stream.CopyTo(file);
        return path;
    }

    /// <summary>检查远端文件存在且带执行权限（静默探测，不写日志）。</summary>
    private async Task<bool> ToolExistsAsync(string absolutePath)
    {
        var probe = $"test -x {DmiScriptBuilder.Quote(absolutePath)} && echo TOOL_OK";
        AppendLog("$ " + probe, AppLogLevel.Debug);

        try
        {
            var result = await _sshService.RunAsync(probe, null);
            return result.Success && result.Output.Contains("TOOL_OK", StringComparison.Ordinal);
        }
        catch (Exception ex)
        {
            AppendLog("检查工具失败：" + Describe(ex), AppLogLevel.Error);
            IsConnected = _sshService.IsConnected;
            return false;
        }
    }

    /// <summary>手动读取控制器当前的 DMI 资产信息（系统 SN / 系统型号 / 基板型号）。</summary>
    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private Task ReadAssetInfoAsync() => RunIsolatedAsync(ReadAssetCoreAsync);

    // ---------------- 终端手动输入命令 ----------------

    /// <summary>终端底部输入框里的命令文本。</summary>
    [ObservableProperty]
    private string _commandInput = string.Empty;

    private readonly List<string> _commandHistory = new();
    private int _historyIndex;

    /// <summary>
    /// 提交终端里手动输入的命令：以 sudo 开头时自动走 sudo 密码管道（免 TTY），
    /// 其他命令按普通用户直接执行；输出与退出码同样显示在终端。
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRunScript))]
    private async Task SubmitCommandInputAsync()
    {
        var command = CommandInput.Trim();
        if (command.Length == 0)
        {
            return;
        }

        if (_commandHistory.Count == 0 || _commandHistory[^1] != command)
        {
            _commandHistory.Add(command);
        }

        _historyIndex = _commandHistory.Count;
        CommandInput = string.Empty;

        var useSudo = command.StartsWith("sudo ", StringComparison.Ordinal) || command == "sudo";
        await RunIsolatedAsync(() => ExecuteAsync(command, "手动命令", useSudo));
    }

    /// <summary>历史命令上翻（终端输入框按 ↑）。</summary>
    public void HistoryPrevious()
    {
        if (_commandHistory.Count == 0)
        {
            return;
        }

        if (_historyIndex > 0)
        {
            _historyIndex--;
        }

        CommandInput = _commandHistory[_historyIndex];
    }

    /// <summary>历史命令下翻（终端输入框按 ↓），到底后回到空输入。</summary>
    public void HistoryNext()
    {
        if (_commandHistory.Count == 0)
        {
            return;
        }

        if (_historyIndex < _commandHistory.Count - 1)
        {
            _historyIndex++;
            CommandInput = _commandHistory[_historyIndex];
        }
        else
        {
            _historyIndex = _commandHistory.Count;
            CommandInput = string.Empty;
        }
    }

    [RelayCommand]
    private void ApplyLogDirectory()
    {
        ApplyLogDirectoryInput(LogDirectoryText);
    }

    [RelayCommand]
    private void SelectLogDirectory()
    {
        string? picked = _folderPicker.PickFolder("选择日志存储目录", _logService.Directory);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            ApplyLogDirectoryInput(picked);
        }
    }

    [RelayCommand]
    private void ResetLogDirectory()
    {
        ApplyLogDirectoryInput(_logService.DefaultDirectory, forceDefault: true);
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        try
        {
            string directory = _logService.Directory;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"") { UseShellExecute = true });
            AppendLog($"已打开日志目录：{directory}", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            AppendLog("打开日志目录失败：" + ex.Message, AppLogLevel.Error);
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
            AppendLog("日志目录路径无效：" + ex.Message, AppLogLevel.Error);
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
            AppendLog($"日志目录不可用（{resolved}）：{ex.Message}", AppLogLevel.Error);
            LogDirectoryText = _logService.Directory;
            return;
        }

        LogDirectoryText = _logService.Directory;
        OnPropertyChanged(nameof(LogDirectoryModeText));
        OnPropertyChanged(nameof(LogFilePathText));
        if (!string.Equals(previous, _logService.Directory, StringComparison.OrdinalIgnoreCase))
        {
            AppendLog($"日志存储目录已切换为：{_logService.Directory}（{LogDirectoryModeText}），当前文件：{_logService.CurrentFilePath}", AppLogLevel.Info);
        }
        else
        {
            AppendLog($"日志存储目录保持不变：{_logService.Directory}（{LogDirectoryModeText}）。", AppLogLevel.Debug);
        }
    }

    // ---------------- 终端日志 ----------------

    [RelayCommand]
    private void ClearLog()
    {
        Logs.Clear();
        LastExitText = "—";
        LastExitOk = null;
        AppendLog("终端已清空。", AppLogLevel.Info);
    }

    [RelayCommand]
    private void CopyLog()
    {
        if (Logs.Count == 0)
        {
            return;
        }

        var text = string.Join(Environment.NewLine, Logs.Select(entry => entry.DisplayText));
        try
        {
            _clipboardService.SetText(text);
            AppendLog("已复制全部终端输出到剪贴板。", AppLogLevel.Info);
        }
        catch (Exception ex)
        {
            AppendLog("复制失败：" + Describe(ex), AppLogLevel.Error);
        }
    }

    // ---------------- 内部实现 ----------------

    private async Task ReadAssetCoreAsync()
    {
        await ExecuteAsync(ReadDmiScript, "读取 DMI 资产信息");

        var result = _lastResult;
        if (result is null)
        {
            return;
        }

        if (!result.Success)
        {
            AppendLog("提示：dmidecode 读取失败，请确认控制器上存在 dmidecode 且当前账号可 sudo。", AppLogLevel.Warn);
            return;
        }

        var text = result.Output;
        CurrentSerialNumber = ExtractField(text, SystemSection, "Serial Number") ?? "（未读到）";
        CurrentSystemModel = ExtractField(text, SystemSection, "Product Name") ?? "（未读到）";
        CurrentBaseboardModel = ExtractField(text, BaseboardSection, "Product Name") ?? "（未读到）";

        AppendLog($"当前 SN：{CurrentSerialNumber} ｜ 系统型号：{CurrentSystemModel} ｜ 基板型号：{CurrentBaseboardModel}");
    }

    /// <summary>把 ~ 按登录用户展开成绝对路径（sudo 下 ~ 会变成 /root，必须自己转换）。</summary>
    private string ResolveHomePath(string path)
    {
        var value = path.Trim();
        if (value.Length == 0)
        {
            return string.Empty;
        }

        if (value == "~")
        {
            return "/home/" + Settings.UserName;
        }

        return value.StartsWith("~/") ? "/home/" + Settings.UserName + value[1..] : value;
    }

    /// <summary>判断回读到的值是否可用于回填输入框。</summary>
    private static bool IsUsableValue(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value is not "—" and not "（未读到）";

    /// <summary>在 DMI 文本的指定小节里取字段值。</summary>
    private static string? ExtractField(string text, string section, string field)
    {
        var sectionStart = text.IndexOf(section, StringComparison.Ordinal);
        if (sectionStart < 0)
        {
            return null;
        }

        var bodyStart = sectionStart + section.Length;
        var nextSection = text.IndexOf("===", bodyStart, StringComparison.Ordinal);
        var body = nextSection < 0 ? text[bodyStart..] : text[bodyStart..nextSection];

        foreach (var raw in body.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var index = line.IndexOf(field, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                continue;
            }

            var value = line[(index + field.Length)..].Trim().TrimStart(':').Trim();
            if (value.Length > 0)
            {
                return value;
            }
        }

        return null;
    }

    private SshCommandResult? _lastResult;

    /// <summary>执行一条远程脚本并记录日志，返回是否成功（不改动 IsBusy）。</summary>
    private async Task<bool> ExecuteAsync(string script, string title, bool useSudo = true)
    {
        AppendLog($"==> {title}", AppLogLevel.Info);
        AppendLog("$ " + script, AppLogLevel.Debug);
        _lastResult = null;

        try
        {
            if (!_sshService.IsConnected && !await TryReconnectAsync("执行命令前检测到 SSH 连接已断开"))
            {
                LastExitText = "未连接";
                LastExitOk = false;
                AppendLog($"<== {title} 失败：SSH 未连接，自动重连失败（稍后会自动重试）。", AppLogLevel.Error);
                return false;
            }

            SshCommandResult result;
            try
            {
                result = await _sshService.RunAsync(script, useSudo ? Settings.Password : null);
            }
            catch (Exception ex) when (Settings.AutoReconnect && IsConnectionLoss(ex))
            {
                // 命令执行中途断线：自动重连后重试一次
                AppendLog("命令执行过程中连接断开：" + Describe(ex), AppLogLevel.Warn);
                if (!await TryReconnectAsync("命令执行过程中连接断开"))
                {
                    throw;
                }

                result = await _sshService.RunAsync(script, useSudo ? Settings.Password : null);
            }

            _lastResult = result;

            foreach (var line in result.OutputLines)
            {
                AppendLog("  " + line, AppLogLevel.Info);
            }

            // stderr 只有在退出码非 0 时才标红；成功时 update-grub 等命令的进度/警告也走 stderr，按普通输出显示
            var errorKind = result.Success ? AppLogLevel.Info : AppLogLevel.Error;
            foreach (var line in result.ErrorLines)
            {
                AppendLog("  " + line, errorKind);
            }

            if (result.Success)
            {
                LastExitText = "退出码 0";
                LastExitOk = true;
                AppendLog($"<== {title} 完成（退出码 0，耗时 {result.Duration.TotalSeconds:F1}s）", AppLogLevel.Info);
                // 命令完成但会话已掉线（网络闪断导致退出码/输出不完整）：触发一次自动重连
                if (!_sshService.IsConnected && WantConnected && Settings.AutoReconnect)
                {
                    AppendLog("检测到 SSH 连接已断开，正在自动重连…", AppLogLevel.Warn);
                    _ = TryReconnectAsync("命令完成后检测到连接断开");
                }
                return true;
            }

            if (!_sshService.IsConnected && WantConnected && Settings.AutoReconnect)
            {
                AppendLog("检测到 SSH 连接已断开，正在自动重连…", AppLogLevel.Warn);
                _ = TryReconnectAsync("命令执行后检测到连接断开");
            }

            var codeText = result.ExitCode < 0 ? "未取到" : result.ExitCode.ToString();
            LastExitText = "退出码 " + codeText;
            LastExitOk = false;
            AppendLog($"<== {title} 失败（退出码 {codeText}，耗时 {result.Duration.TotalSeconds:F1}s）", AppLogLevel.Error);
            AppendLog(BuildFailureHint(result), AppLogLevel.Warn);
            return false;
        }
        catch (Exception ex)
        {
            LastExitText = "异常";
            LastExitOk = false;
            AppendLog($"<== {title} 异常：" + Describe(ex), AppLogLevel.Error);
            return false;
        }
        finally
        {
            // 连接可能已因网络中断掉线，同步一次真实状态
            IsConnected = _sshService.IsConnected;
        }
    }

    /// <summary>统一管理 IsBusy 的一组操作（可包含多步）。</summary>
    private async Task RunIsolatedAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string BuildFailureHint(SshCommandResult result)
    {
        var text = result.Error + "\n" + result.Output;

        if (text.Contains("incorrect password", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Sorry, try again", StringComparison.OrdinalIgnoreCase))
        {
            return "提示：sudo 密码校验失败，请确认“密码”框中填写的是设备的 sudo 密码。";
        }

        if (text.Contains("No such file or directory", StringComparison.OrdinalIgnoreCase))
        {
            return "提示：找不到文件或目录，请检查上面的命令行输出（amidelnx_64 应位于 /home/用户名/ 下）。";
        }

        if (text.Contains("dmidecode: not found", StringComparison.OrdinalIgnoreCase)
            || text.Contains("command not found", StringComparison.OrdinalIgnoreCase))
        {
            return "提示：控制器上缺少命令（dmidecode / amidelnx_64），请确认路径与系统环境。";
        }

        if (text.Contains("Unit sinsegyerte.service not found", StringComparison.OrdinalIgnoreCase))
        {
            return "提示：控制器上不存在 sinsegyerte.service，请确认服务名或登录的控制器型号。";
        }

        return "提示：请根据上面的输出排查（退出码非 0）。";
    }

    /// <summary>供独立页面的子 ViewModel 写入同一份运行日志（落盘 + 日志页 + 底部最新日志）。</summary>
    public void ReportLog(string text, AppLogLevel level = AppLogLevel.Info) => AppendLog(text, level);

    private void AppendLog(string text, AppLogLevel level = AppLogLevel.Info)
    {
        // 日志先落盘（文件保留完整记录），界面最多保留最近 MaxLogLines 条，避免长会话内存膨胀
        _logService.Write(level, text);

        var entry = new LogEntry(DateTime.Now, level, text);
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
        while (Logs.Count > MaxLogLines)
        {
            Logs.RemoveAt(0);
        }

        LatestLogText = entry.DisplayText;
        LatestLogLevel = entry.Level;
    }

    /// <summary>关闭主窗口/退出程序时调用：停止重连定时器并断开 SSH。</summary>
    public void Shutdown()
    {
        _reconnectTimer.Stop();
        try
        {
            _sshService.Disconnect();
        }
        catch
        {
            // 退出阶段忽略断开异常
        }
    }

    /// <summary>判断异常是否属于连接丢失类（可自动重连后重试）。</summary>
    private static bool IsConnectionLoss(Exception ex) =>
        ex is SshConnectionException or SshOperationTimeoutException or SocketException or ObjectDisposedException
        || (ex is IOException and not FileNotFoundException and not DirectoryNotFoundException)
        || (ex is InvalidOperationException && ex.Message.Contains("断开", StringComparison.Ordinal));

    /// <summary>上传文件：断线时自动重连并重试一次。</summary>
    private async Task UploadFileWithReconnectAsync(string local, string remote)
    {
        if (!_sshService.IsConnected && !await TryReconnectAsync("上传文件前检测到 SSH 连接已断开"))
        {
            throw new InvalidOperationException("SSH 未连接，自动重连失败。");
        }

        try
        {
            await _sshService.UploadFileAsync(local, remote);
        }
        catch (Exception ex) when (Settings.AutoReconnect && IsConnectionLoss(ex))
        {
            AppendLog("上传过程中连接断开：" + Describe(ex), AppLogLevel.Warn);
            if (!await TryReconnectAsync("上传过程中连接断开"))
            {
                throw;
            }

            await _sshService.UploadFileAsync(local, remote);
        }
    }

    private static string Describe(Exception ex) => ex switch
    {
        SshAuthenticationException => "认证失败：" + ex.Message,
        SshConnectionException => "连接异常：" + ex.Message,
        SshOperationTimeoutException => "连接超时，请检查 IP、端口与网络连通性。",
        SocketException socket => $"网络不可达（{socket.SocketErrorCode}），请检查 IP、端口与网线连接。",
        TimeoutException => "操作超时。",
        ArgumentException argument => argument.Message,
        InvalidOperationException operation => operation.Message,
        _ => ex.GetType().Name + "：" + ex.Message
    };
}
