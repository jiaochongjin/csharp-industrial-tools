using System.Diagnostics;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tools.Wpf.Common.Logging;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 公共“应用更新”控制器：检查更新、下载 / 安装新版本、更新开关与下载目录、更新日志写入，
/// 与界面无关；各软件的关于页通过公共控件 <see cref="AboutUpdatePanel"/> 直接绑定本类。
/// </summary>
public sealed partial class UpdateManager : ObservableObject, IDisposable
{
    private readonly UpdateAppOptions _appOptions;
    private readonly GitHubUpdateChecker _updateChecker;
    private readonly UpdateDownloader _updateDownloader;
    private readonly INotificationService _notification;
    private readonly UpdateOptionsStore _optionsStore;
    private readonly UpdateOptions _options;
    private bool _isInitializingUpdateOptions;

    private CancellationTokenSource? _updateCts;
    private CancellationTokenSource? _downloadCts;
    private string? _downloadedUpdatePath;
    private string? _latestVersion;
    private string? _updateReleaseUrl;
    private string? _updateAssetUrl;
    private string? _updateAssetName;
    private string? _updateAssetSha256;
    private bool _startupAutoCheckStarted;
    private bool _disposed;

    private static readonly object SharedGate = new();
    private static readonly Dictionary<string, UpdateManager> SharedManagers = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 取得全局共享的更新管理器：检查结果、下载任务、进度与完成状态由它持有，跨页面保持，
    /// 不随“关于”页面实例重建或切换页面而丢失。同一进程内同一软件只创建一个实例。
    /// </summary>
    public static UpdateManager GetShared(UpdateAppOptions options)
    {
        string key = string.IsNullOrWhiteSpace(options.AppName) ? "App" : options.AppName.Trim();
        lock (SharedGate)
        {
            if (!SharedManagers.TryGetValue(key, out UpdateManager? manager))
            {
                manager = new UpdateManager(options);
                SharedManagers[key] = manager;
            }

            return manager;
        }
    }

    /// <summary>应用退出时释放全局共享的更新管理器（取消后台检查/下载并释放通知服务）。</summary>
    public static void DisposeShared()
    {
        List<UpdateManager> managers;
        lock (SharedGate)
        {
            managers = SharedManagers.Values.ToList();
            SharedManagers.Clear();
        }

        foreach (UpdateManager manager in managers)
        {
            manager.Dispose();
        }
    }

    public UpdateManager(UpdateAppOptions options)
    {
        _appOptions = options;
        CurrentVersion = string.IsNullOrWhiteSpace(options.CurrentVersion) ? ReadEntryVersion() : options.CurrentVersion!;
        _updateChecker = new GitHubUpdateChecker(options.Owner, options.Repository, options.TagPrefix, options.AppName);
        _updateDownloader = new UpdateDownloader(options.AppName);
        _notification = new TrayNotificationService(options.DisplayName);
        _optionsStore = new UpdateOptionsStore();

        _options = _optionsStore.Load();
        _isInitializingUpdateOptions = true;
        try
        {
            AutoCheckOnStartup = _options.AutoCheckOnStartup;
            AutoDownloadUpdate = _options.AutoDownloadUpdate;
            ShowUpdateNotification = _options.ShowUpdateNotification;
            DownloadDirectory = _options.DownloadDirectory ?? string.Empty;
        }
        finally
        {
            _isInitializingUpdateOptions = false;
        }

        // 首次运行且尚无更新选项文件时，立即把默认开启的三个开关落盘，避免界面显示默认值与磁盘不一致。
        try
        {
            if (!File.Exists(_optionsStore.FilePath))
            {
                SaveUpdateOptions();
            }
        }
        catch
        {
            // 更新选项写入失败不影响启动
        }

        UpdateSourceText = $"更新源：GitHub Releases（{_updateChecker.RepositoryText}）";
    }

    /// <summary>当前版本号（不含 v 前缀）。</summary>
    public string CurrentVersion { get; }

    /// <summary>当前版本显示文本，如 v1.1.4.1。</summary>
    public string VersionDisplayText => $"v{CurrentVersion}";

    /// <summary>更新源说明。</summary>
    public string UpdateSourceText { get; }

    /// <summary>最近一次检查到的最新版本号（不含 v 前缀）。</summary>
    public string? LatestVersion => _latestVersion;

    // ===== 状态属性 =====

    [ObservableProperty]
    private string _updateStatusText = "尚未检查";

    [ObservableProperty]
    private string _updateDetailText = string.Empty;

    [ObservableProperty]
    private bool _hasUpdateDetail;

    [ObservableProperty]
    private bool _isCheckingUpdate;

    [ObservableProperty]
    private bool _hasNewVersion;

    [ObservableProperty]
    private bool _isChangelogVisible = true;

    [ObservableProperty]
    private string _updateNotesToggleText = "更新内容 ▴";

    [ObservableProperty]
    private string _downloadStatusText = string.Empty;

    [ObservableProperty]
    private bool _hasDownloadStatus;

    [ObservableProperty]
    private string _updateActionText = "下载新版本";

    [ObservableProperty]
    private bool _isDownloadingUpdate;

    [ObservableProperty]
    private bool _isUpdateReadyToInstall;

    [ObservableProperty]
    private double _downloadProgressPercent = -1;

    [ObservableProperty]
    private bool _hasDownloadFailed;

    /// <summary>侧边栏“关于”旁是否需要显示更新状态提示（发现新版本 / 正在下载 / 已下载待安装）。</summary>
    public bool HasUpdateNavIndicator => HasNewVersion || IsDownloadingUpdate || IsUpdateReadyToInstall;

    /// <summary>侧边栏“关于”提示文字（同时用于 Tooltip 与无障碍名称）：发现新版本 vX / 正在下载 45% / 可安装新版本。</summary>
    public string UpdateNavStateText
    {
        get
        {
            if (IsDownloadingUpdate)
            {
                return DownloadProgressPercent >= 0
                    ? $"正在下载新版本 {DownloadProgressPercent:0}%"
                    : "正在下载新版本…";
            }

            if (IsUpdateReadyToInstall)
            {
                return string.IsNullOrWhiteSpace(_latestVersion) ? "可安装新版本" : $"可安装新版本 v{_latestVersion}";
            }

            if (HasNewVersion)
            {
                return string.IsNullOrWhiteSpace(_latestVersion) ? "发现新版本" : $"发现新版本 v{_latestVersion}";
            }

            return string.Empty;
        }
    }

    // ===== 更新开关（持久化到 config\update-options.json） =====

    [ObservableProperty]
    private bool _autoCheckOnStartup;

    [ObservableProperty]
    private bool _autoDownloadUpdate;

    [ObservableProperty]
    private bool _showUpdateNotification;

    /// <summary>用户选择的下载目录；为空表示使用默认的 %LOCALAPPDATA%\{AppName}\updates\v版本\。</summary>
    [ObservableProperty]
    private string _downloadDirectory = string.Empty;

    partial void OnAutoCheckOnStartupChanged(bool value) => SaveUpdateOptions();

    partial void OnAutoDownloadUpdateChanged(bool value) => SaveUpdateOptions();

    partial void OnShowUpdateNotificationChanged(bool value) => SaveUpdateOptions();

    partial void OnDownloadDirectoryChanged(string value)
    {
        SaveUpdateOptions();
        OnPropertyChanged(nameof(HasCustomDownloadDirectory));
        OnPropertyChanged(nameof(DownloadDirectoryDisplayText));
        if (_isInitializingUpdateOptions)
        {
            return;
        }

        UpdateLogHub.Write(
            AppLogLevel.Info,
            HasCustomDownloadDirectory
                ? $"更新下载目录已设置：{DownloadDirectoryDisplayText}"
                : "更新下载目录已恢复默认");

        // 修改下载目录后，旧的已下载文件/失败状态不再对应新目录：允许重新下载到新目录。
        if (IsUpdateReadyToInstall || !string.IsNullOrEmpty(_downloadedUpdatePath) || HasDownloadFailed)
        {
            _downloadedUpdatePath = null;
            IsUpdateReadyToInstall = false;
            HasDownloadFailed = false;
            DownloadProgressPercent = -1;
            if (HasNewVersion)
            {
                SetDownloadStatus($"下载目录已改为：{DownloadDirectoryDisplayText}", "下载新版本");
            }
            else
            {
                SetDownloadStatus(string.Empty, "下载新版本");
            }
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>是否使用用户自定义下载目录（false 时使用默认 LocalAppData 目录）。</summary>
    public bool HasCustomDownloadDirectory => !string.IsNullOrWhiteSpace(DownloadDirectory);

    /// <summary>下载中禁止切换下载目录，避免同一任务写入位置变化。</summary>
    public bool IsDownloadDirectoryEditable => !IsDownloadingUpdate;

    /// <summary>界面显示的当前下载目录：自定义目录原样显示，默认目录展开为完整本地路径。</summary>
    public string DownloadDirectoryDisplayText
    {
        get
        {
            if (HasCustomDownloadDirectory)
            {
                return DownloadDirectory.Trim();
            }

            string version = string.IsNullOrWhiteSpace(_latestVersion) ? "v<版本>" : $"v{_latestVersion}";
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                _appOptions.AppName,
                "updates",
                version) + Path.DirectorySeparatorChar;
        }
    }

    /// <summary>下载目录选择框的初始目录：自定义目录存在时用自定义目录，否则用默认更新根目录。</summary>
    public string GetInitialDownloadDirectoryForPicker()
    {
        if (HasCustomDownloadDirectory && Directory.Exists(DownloadDirectory.Trim()))
        {
            return DownloadDirectory.Trim();
        }

        string root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            _appOptions.AppName,
            "updates");
        if (Directory.Exists(root))
        {
            return root;
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Directory.Exists(localAppData) ? localAppData : AppContext.BaseDirectory;
    }

    /// <summary>设置用户自定义下载目录；传空字符串表示恢复默认目录。下载进行中忽略修改。</summary>
    public void SetDownloadDirectory(string? directory)
    {
        if (IsDownloadingUpdate)
        {
            return;
        }

        string normalized = string.IsNullOrWhiteSpace(directory) ? string.Empty : directory.Trim();
        if (!string.Equals(DownloadDirectory, normalized, StringComparison.Ordinal))
        {
            DownloadDirectory = normalized;
        }
    }

    /// <summary>恢复默认下载目录（%LOCALAPPDATA%\{AppName}\updates\v版本\）。</summary>
    public void ResetDownloadDirectory() => SetDownloadDirectory(string.Empty);

    private void SaveUpdateOptions()
    {
        if (_isInitializingUpdateOptions)
        {
            return;
        }

        _options.AutoCheckOnStartup = AutoCheckOnStartup;
        _options.AutoDownloadUpdate = AutoDownloadUpdate;
        _options.ShowUpdateNotification = ShowUpdateNotification;
        _options.DownloadDirectory = DownloadDirectory?.Trim() ?? string.Empty;
        if (!_optionsStore.Save(_options))
        {
            UpdateLogHub.Write(AppLogLevel.Warn, "保存更新设置失败：" + _optionsStore.FilePath);
        }
    }

    partial void OnIsCheckingUpdateChanged(bool value) => CheckUpdateCommand.NotifyCanExecuteChanged();

    partial void OnHasNewVersionChanged(bool value)
    {
        OpenReleasePageCommand.NotifyCanExecuteChanged();
        DownloadOrInstallCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(DownloadDirectoryDisplayText));
        NotifyNavStateChanged();
    }

    partial void OnIsDownloadingUpdateChanged(bool value)
    {
        DownloadOrInstallCommand.NotifyCanExecuteChanged();
        RetryDownloadCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsDownloadDirectoryEditable));
        NotifyNavStateChanged();
    }

    partial void OnIsUpdateReadyToInstallChanged(bool value)
    {
        DownloadOrInstallCommand.NotifyCanExecuteChanged();
        NotifyNavStateChanged();
    }

    partial void OnDownloadProgressPercentChanged(double value) => OnPropertyChanged(nameof(UpdateNavStateText));

    partial void OnHasDownloadFailedChanged(bool value) => RetryDownloadCommand.NotifyCanExecuteChanged();

    private void NotifyNavStateChanged()
    {
        OnPropertyChanged(nameof(HasUpdateNavIndicator));
        OnPropertyChanged(nameof(UpdateNavStateText));
    }

    partial void OnIsChangelogVisibleChanged(bool value) =>
        UpdateNotesToggleText = value ? "更新内容 ▴" : "更新内容 ▾";

    [RelayCommand]
    private void ToggleUpdateNotes() => IsChangelogVisible = !IsChangelogVisible;

    /// <summary>关于页首次加载后调用：勾选了“自动检查”时在后台检查一次更新。</summary>
    public async Task RunStartupAutoCheckAsync()
    {
        // 启动检查只评估一次：当时“自动检查”关闭则之后进入关于页也不会自动联网检查
        if (_startupAutoCheckStarted)
        {
            return;
        }

        _startupAutoCheckStarted = true;
        if (!AutoCheckOnStartup)
        {
            return;
        }

        UpdateLogHub.Write(AppLogLevel.Info, "已开启“自动检查”，启动后在后台自动检查一次更新");
        await CheckUpdateAsync();
    }

    [RelayCommand(CanExecute = nameof(CanCheckUpdate))]
    private async Task CheckUpdateAsync()
    {
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        CancellationToken token = _updateCts.Token;

        // 新一轮检查：取消上一轮未完成的下载，重置下载状态
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        _downloadedUpdatePath = null;
        IsDownloadingUpdate = false;
        IsUpdateReadyToInstall = false;
        HasDownloadFailed = false;
        DownloadProgressPercent = -1;
        SetDownloadStatus(string.Empty, "下载新版本");

        IsCheckingUpdate = true;
        UpdateStatusText = "正在检查最新版本…";
        SetUpdateDetail(string.Empty);
        UpdateLogHub.Write(AppLogLevel.Info, $"开始检查更新（当前版本 v{CurrentVersion}），{UpdateSourceText}");

        UpdateCheckResult result;
        try
        {
            result = await _updateChecker.CheckAsync(CurrentVersion, token);
        }
        catch (Exception ex)
        {
            result = UpdateCheckResult.Fail("检查更新异常：" + ex.Message);
        }
        finally
        {
            IsCheckingUpdate = false;
        }

        if (!result.Succeeded)
        {
            HasNewVersion = false;
            _updateReleaseUrl = null;
            _updateAssetUrl = null;
            _updateAssetName = null;
            _updateAssetSha256 = null;
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
            UpdateStatusText = "检查更新失败";
            SetUpdateDetail(result.ErrorMessage ?? "未知原因");
            UpdateLogHub.Write(AppLogLevel.Warn, "检查更新失败：" + (result.ErrorMessage ?? "未知原因"));
            return;
        }

        _updateReleaseUrl = result.ReleaseUrl;
        _updateAssetUrl = result.AssetDownloadUrl;
        _updateAssetName = result.AssetName;
        _updateAssetSha256 = result.AssetSha256;
        string published = result.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "未知";

        if (result.HasUpdate)
        {
            _latestVersion = result.LatestVersion ?? string.Empty;
            OnPropertyChanged(nameof(DownloadDirectoryDisplayText));
            HasNewVersion = true;
            NotifyNavStateChanged();
            UpdateStatusText = $"发现新版本 v{_latestVersion}（发布日期：{published}）· 当前版本 v{CurrentVersion}";
            SetUpdateDetail(string.IsNullOrWhiteSpace(result.Notes)
                ? "点击“下载新版本”打开 GitHub 发布页面；各版本改动见下方“更新内容”。"
                : TrimReleaseNotes(result.Notes));
            UpdateLogHub.Write(AppLogLevel.Info, $"检查到新版本 v{_latestVersion}（发布日期：{published}），当前版本 v{CurrentVersion}");
            IsChangelogVisible = true;
            DownloadOrInstallCommand.NotifyCanExecuteChanged();

            NotifyNewVersionOnce(_latestVersion, published);

            if (AutoDownloadUpdate)
            {
                if (!string.IsNullOrWhiteSpace(_updateAssetUrl) && !string.IsNullOrWhiteSpace(_updateAssetName))
                {
                    if (MeteredNetworkHelper.IsMeteredConnection())
                    {
                        SetDownloadStatus("当前网络按流量计费，已跳过自动下载；需要时请点击“下载新版本”手动下载。", "下载新版本");
                        UpdateLogHub.Write(AppLogLevel.Info, "当前网络按流量计费，已跳过自动下载更新");
                    }
                    else
                    {
                        // 后台下载，不阻塞界面；按钮状态与进度同步刷新
                        await StartUpdateDownloadAsync();
                    }
                }
                else
                {
                    SetDownloadStatus("该版本发布未附带可下载的安装包，请点击“下载新版本”打开发布页面手动下载。", "下载新版本");
                }
            }
        }
        else
        {
            HasNewVersion = false;
            _latestVersion = result.LatestVersion ?? string.Empty;
            NotifyNavStateChanged();
            UpdateStatusText = $"已是最新版本 v{CurrentVersion}（检查于 {DateTime.Now:HH:mm:ss}）";
            SetUpdateDetail($"GitHub 上最新的 {_appOptions.DisplayName} 发布为 v{result.LatestVersion}（发布日期：{published}）。");
            UpdateLogHub.Write(AppLogLevel.Info, $"已是最新版本 v{CurrentVersion}，GitHub 最新发布 v{result.LatestVersion}");
        }
    }

    private bool CanCheckUpdate() => !IsCheckingUpdate;

    /// <summary>发现新版本时弹一次系统通知（同一版本只通知一次，避免每次启动重复打扰）。</summary>
    private void NotifyNewVersionOnce(string version, string published)
    {
        if (!ShowUpdateNotification)
        {
            return;
        }

        if (string.Equals(_options.LastNotifiedUpdateVersion, version, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _options.LastNotifiedUpdateVersion = version;
        _optionsStore.Save(_options);
        _notification.Notify(
            "发现新版本",
            $"{_appOptions.DisplayName} v{version} 已发布（{published}），当前版本 v{CurrentVersion}。点击查看更新。",
            OpenReleasePage);
    }

    /// <summary>“下载新版本 / 安装新版本”按钮：已下载则启动安装包，否则有安装资产就直接下载，没有就打开浏览器发布页。</summary>
    [RelayCommand(CanExecute = nameof(CanDownloadOrInstall))]
    private async Task DownloadOrInstallAsync()
    {
        if (!string.IsNullOrEmpty(_downloadedUpdatePath))
        {
            InstallDownloadedUpdate();
            return;
        }

        if (IsDownloadingUpdate)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_updateAssetUrl) && !string.IsNullOrWhiteSpace(_updateAssetName))
        {
            await StartUpdateDownloadAsync();
        }
        else
        {
            OpenReleasePage();
        }
    }

    private bool CanDownloadOrInstall() =>
        !IsDownloadingUpdate && (HasNewVersion || IsUpdateReadyToInstall || !string.IsNullOrEmpty(_downloadedUpdatePath));

    /// <summary>下载失败后的“重试”：沿用当前版本与下载地址/上下文重试，不重复走检查更新流程。</summary>
    [RelayCommand(CanExecute = nameof(CanRetryDownload))]
    private async Task RetryDownloadAsync()
    {
        await StartUpdateDownloadAsync();
    }

    private bool CanRetryDownload() =>
        HasDownloadFailed
        && !IsDownloadingUpdate
        && !string.IsNullOrWhiteSpace(_updateAssetUrl)
        && !string.IsNullOrWhiteSpace(_updateAssetName);

    private async Task StartUpdateDownloadAsync()
    {
        if (string.IsNullOrWhiteSpace(_updateAssetUrl) || string.IsNullOrWhiteSpace(_updateAssetName))
        {
            return;
        }

        if (IsDownloadingUpdate)
        {
            return;
        }

        string version = _latestVersion ?? string.Empty;
        string assetName = _updateAssetName;
        string assetUrl = _updateAssetUrl;
        string? expectedSha256 = _updateAssetSha256;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _downloadCts = cts;
        CancellationToken cancellationToken = cts.Token;

        HasDownloadFailed = false;
        IsUpdateReadyToInstall = false;
        DownloadProgressPercent = 0;
        IsDownloadingUpdate = true;
        SetDownloadStatus($"正在后台下载 v{version}（{assetName}）… 0%", "正在下载 0%");
        UpdateLogHub.Write(AppLogLevel.Info, $"开始在后台下载新版本 v{version}：{assetName}");

        var progress = new Progress<double>(percent =>
        {
            if (!ReferenceEquals(_downloadCts, cts) || cancellationToken.IsCancellationRequested || !IsDownloadingUpdate)
            {
                return;
            }

            DownloadProgressPercent = percent;
            string percentText = percent >= 0 ? $" {percent:0}%" : string.Empty;
            SetDownloadStatus($"正在后台下载 v{version}（{assetName}）…{percentText}", $"正在下载{percentText}");
        });

        UpdateDownloadResult result;
        try
        {
            result = await _updateDownloader.DownloadAsync(
                version,
                assetName,
                assetUrl,
                progress,
                cancellationToken,
                expectedSha256,
                DownloadDirectory);
        }
        catch (Exception ex)
        {
            result = UpdateDownloadResult.Fail("下载异常：" + ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_downloadCts, cts))
            {
                IsDownloadingUpdate = false;
            }
        }

        // 被新一轮检查取消 / 已被新的下载任务取代：保持临时文件，不覆盖新状态
        if (!ReferenceEquals(_downloadCts, cts) || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (result.Succeeded && !string.IsNullOrEmpty(result.FilePath))
        {
            if (result.ResumedFromBytes > 0)
            {
                UpdateLogHub.Write(AppLogLevel.Info, $"已从 {result.ResumedFromBytes} 字节处断点续传 v{version}");
            }
            else if (result.RestartedFromScratch)
            {
                UpdateLogHub.Write(AppLogLevel.Warn, $"服务器不支持断点续传，v{version} 已从头开始下载");
            }

            _downloadedUpdatePath = result.FilePath;
            DownloadProgressPercent = 100;
            IsUpdateReadyToInstall = true;
            SetDownloadStatus($"新版本 v{version} 已下载完成：{result.FilePath}", "安装新版本");
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
            UpdateLogHub.Write(AppLogLevel.Info, $"新版本 v{version} 下载完成：{result.FilePath}");

            if (ShowUpdateNotification)
            {
                _notification.Notify("更新下载完成", $"{_appOptions.DisplayName} v{version} 已下载完成，点击安装。", InstallDownloadedUpdate);
            }
        }
        else
        {
            string reason = result.ErrorMessage ?? "未知原因";
            HasDownloadFailed = true;
            DownloadProgressPercent = -1;
            SetDownloadStatus($"后台下载失败：{reason}。可点击“重试”继续下载（支持断点续传；校验失败会清理损坏的临时文件）。", "下载新版本");
            UpdateLogHub.Write(AppLogLevel.Warn, $"后台下载失败：{reason}");
        }
    }

    private void InstallDownloadedUpdate()
    {
        if (string.IsNullOrEmpty(_downloadedUpdatePath))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_downloadedUpdatePath) { UseShellExecute = true });
            UpdateLogHub.Write(AppLogLevel.Info, "已启动新版本安装包：" + _downloadedUpdatePath);
        }
        catch (Exception ex)
        {
            UpdateLogHub.Write(AppLogLevel.Error, "启动新版本安装包失败：" + ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenReleasePage))]
    private void OpenReleasePage()
    {
        if (string.IsNullOrWhiteSpace(_updateReleaseUrl))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_updateReleaseUrl) { UseShellExecute = true });
            UpdateLogHub.Write(AppLogLevel.Info, "已在浏览器打开新版本发布页面：" + _updateReleaseUrl);
        }
        catch (Exception ex)
        {
            UpdateLogHub.Write(AppLogLevel.Error, "打开发布页面失败：" + ex.Message);
        }
    }

    private bool CanOpenReleasePage() => HasNewVersion && !string.IsNullOrWhiteSpace(_updateReleaseUrl);

    private void SetUpdateDetail(string text)
    {
        UpdateDetailText = text;
        HasUpdateDetail = !string.IsNullOrWhiteSpace(text);
    }

    private void SetDownloadStatus(string text, string actionText)
    {
        DownloadStatusText = text ?? string.Empty;
        HasDownloadStatus = !string.IsNullOrWhiteSpace(text);
        UpdateActionText = actionText;
    }

    /// <summary>发布说明过长时截断，避免卡片撑爆；完整说明在浏览器发布页里看。</summary>
    private static string TrimReleaseNotes(string notes)
    {
        string text = notes.Trim();
        const int maxLength = 400;
        return text.Length <= maxLength
            ? "发布说明：" + text
            : "发布说明：" + text[..maxLength] + "…（完整说明请点击“下载新版本”在浏览器查看）";
    }

    private static string ReadEntryVersion()
    {
        Assembly assembly = Assembly.GetEntryAssembly() ?? typeof(UpdateManager).Assembly;
        string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            int plusIndex = informational.IndexOf('+');
            return plusIndex > 0 ? informational[..plusIndex] : informational;
        }

        Version? version = assembly.GetName().Version;
        return version is null ? "1.0.0.0" : version.ToString(4);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        lock (SharedGate)
        {
            foreach (string key in SharedManagers.Where(pair => ReferenceEquals(pair.Value, this)).Select(pair => pair.Key).ToList())
            {
                SharedManagers.Remove(key);
            }
        }

        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = null;
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        (_notification as IDisposable)?.Dispose();
    }
}