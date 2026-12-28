using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tools.Wpf.Common.Logging;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 公共“应用更新”控制器：检查更新、下载 / 安装新版本、三个更新开关、更新日志写入，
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

    private CancellationTokenSource? _updateCts;
    private CancellationTokenSource? _downloadCts;
    private string? _downloadedUpdatePath;
    private string? _latestVersion;
    private string? _updateReleaseUrl;
    private string? _updateAssetUrl;
    private string? _updateAssetName;
    private bool _startupAutoCheckStarted;

    public UpdateManager(UpdateAppOptions options)
    {
        _appOptions = options;
        CurrentVersion = string.IsNullOrWhiteSpace(options.CurrentVersion) ? ReadEntryVersion() : options.CurrentVersion!;
        _updateChecker = new GitHubUpdateChecker(options.Owner, options.Repository, options.TagPrefix, options.AppName);
        _updateDownloader = new UpdateDownloader(options.AppName);
        _notification = new TrayNotificationService(options.DisplayName);
        _optionsStore = new UpdateOptionsStore();

        _options = _optionsStore.Load();
        AutoCheckOnStartup = _options.AutoCheckOnStartup;
        AutoDownloadUpdate = _options.AutoDownloadUpdate;
        ShowUpdateNotification = _options.ShowUpdateNotification;

        UpdateSourceText = $"更新源：GitHub Releases（{_updateChecker.RepositoryText}）· 公开仓库匿名检查，无需令牌";
    }

    /// <summary>当前版本号（不含 v 前缀）。</summary>
    public string CurrentVersion { get; }

    /// <summary>当前版本显示文本，如 v1.1.4.1。</summary>
    public string VersionDisplayText => $"v{CurrentVersion}";

    /// <summary>更新源说明。</summary>
    public string UpdateSourceText { get; }

    // ===== 状态属性 =====

    [ObservableProperty]
    private string _updateStatusText = "尚未检查更新，点击“检查更新”获取最新发布版本。";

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

    // ===== 更新开关（持久化到 config\update-options.json） =====

    [ObservableProperty]
    private bool _autoCheckOnStartup;

    [ObservableProperty]
    private bool _autoDownloadUpdate;

    [ObservableProperty]
    private bool _showUpdateNotification;

    partial void OnAutoCheckOnStartupChanged(bool value) => SaveUpdateOptions();

    partial void OnAutoDownloadUpdateChanged(bool value) => SaveUpdateOptions();

    partial void OnShowUpdateNotificationChanged(bool value) => SaveUpdateOptions();

    private void SaveUpdateOptions()
    {
        _options.AutoCheckOnStartup = AutoCheckOnStartup;
        _options.AutoDownloadUpdate = AutoDownloadUpdate;
        _options.ShowUpdateNotification = ShowUpdateNotification;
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
    }

    partial void OnIsDownloadingUpdateChanged(bool value) => DownloadOrInstallCommand.NotifyCanExecuteChanged();

    partial void OnIsChangelogVisibleChanged(bool value) =>
        UpdateNotesToggleText = value ? "更新内容 ▴" : "更新内容 ▾";

    [RelayCommand]
    private void ToggleUpdateNotes() => IsChangelogVisible = !IsChangelogVisible;

    /// <summary>关于页首次加载后调用：勾选了“自动检查”时在后台检查一次更新。</summary>
    public async Task RunStartupAutoCheckAsync()
    {
        if (_startupAutoCheckStarted || !AutoCheckOnStartup)
        {
            return;
        }

        _startupAutoCheckStarted = true;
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
            DownloadOrInstallCommand.NotifyCanExecuteChanged();
            UpdateStatusText = "检查更新失败";
            SetUpdateDetail(result.ErrorMessage ?? "未知原因");
            UpdateLogHub.Write(AppLogLevel.Warn, "检查更新失败：" + (result.ErrorMessage ?? "未知原因"));
            return;
        }

        _updateReleaseUrl = result.ReleaseUrl;
        _updateAssetUrl = result.AssetDownloadUrl;
        _updateAssetName = result.AssetName;
        string published = result.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "未知";

        if (result.HasUpdate)
        {
            _latestVersion = result.LatestVersion ?? string.Empty;
            HasNewVersion = true;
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
        !IsDownloadingUpdate && (HasNewVersion || !string.IsNullOrEmpty(_downloadedUpdatePath));

    private async Task StartUpdateDownloadAsync()
    {
        if (string.IsNullOrWhiteSpace(_updateAssetUrl) || string.IsNullOrWhiteSpace(_updateAssetName))
        {
            return;
        }

        string version = _latestVersion ?? string.Empty;
        string assetName = _updateAssetName;
        string assetUrl = _updateAssetUrl;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = new CancellationTokenSource();
        CancellationToken cancellationToken = _downloadCts.Token;

        IsDownloadingUpdate = true;
        SetDownloadStatus($"正在后台下载 v{version}（{assetName}）… 0%", "正在下载 0%");
        UpdateLogHub.Write(AppLogLevel.Info, $"开始在后台下载新版本 v{version}：{assetName}");

        var progress = new Progress<double>(percent =>
        {
            string percentText = percent >= 0 ? $" {percent:0}%" : string.Empty;
            SetDownloadStatus($"正在后台下载 v{version}（{assetName}）…{percentText}", $"正在下载{percentText}");
        });

        UpdateDownloadResult result;
        try
        {
            result = await _updateDownloader.DownloadAsync(version, assetName, assetUrl, progress, cancellationToken);
        }
        catch (Exception ex)
        {
            result = UpdateDownloadResult.Fail("下载异常：" + ex.Message);
        }
        finally
        {
            IsDownloadingUpdate = false;
        }

        if (result.Succeeded && !string.IsNullOrEmpty(result.FilePath))
        {
            _downloadedUpdatePath = result.FilePath;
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
            SetDownloadStatus("后台下载失败：" + (result.ErrorMessage ?? "未知原因") + "；可点击“下载新版本”到发布页面手动下载。", "下载新版本");
            UpdateLogHub.Write(AppLogLevel.Warn, "后台下载失败：" + (result.ErrorMessage ?? "未知原因"));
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
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        (_notification as IDisposable)?.Dispose();
    }
}