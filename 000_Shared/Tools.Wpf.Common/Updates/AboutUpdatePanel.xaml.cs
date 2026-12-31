using System.ComponentModel;
using System.Windows;
using Microsoft.Win32;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 公共“应用更新”面板：放在各软件关于页的软件信息卡片下方即可复用整套联网更新功能。
/// 用法：
/// <c>&lt;upd:AboutUpdatePanel x:Name="UpdatePanel" AppName="NetScan" DisplayName="局域网扫描工具"
/// TagPrefix="NetScan" AssetFileName="NetScan.exe" /&gt;</c>
/// 宿主关于页在代码里设置 <see cref="ChangelogEntries"/>（各版本更新内容），点击“更新内容”按钮弹出窗口按版本查看；
/// 三个更新开关与下载目录选择默认折叠在卡片内的“更新选项”中。
/// </summary>
public partial class AboutUpdatePanel : System.Windows.Controls.UserControl
{
    private UpdateManager? _manager;

    public AboutUpdatePanel()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>
    /// 全局共享的更新管理器（由宿主在启动时创建并注入）：跨页面保持检查结果、下载任务、进度与完成状态。
    /// 未显式设置时，首次加载自动从 <see cref="UpdateManager.GetShared"/> 获取同一实例。
    /// </summary>
    public UpdateManager? Manager { get; set; }

    /// <summary>各版本更新内容（宿主关于页提供），点击“更新内容”时在弹窗中按版本选择显示。</summary>
    public IReadOnlyList<ChangelogEntry> ChangelogEntries { get; set; } = Array.Empty<ChangelogEntry>();

    /// <summary>是否显示说明性文字与按钮悬停提示；宿主可设为 false 获得仅保留必要信息的紧凑界面。</summary>
    public static readonly DependencyProperty ShowHintsProperty = DependencyProperty.Register(
        nameof(ShowHints), typeof(bool), typeof(AboutUpdatePanel), new PropertyMetadata(true));

    public bool ShowHints
    {
        get => (bool)GetValue(ShowHintsProperty);
        set => SetValue(ShowHintsProperty, value);
    }

    /// <summary>软件英文名 / exe 名（不含扩展名），如 NetScan。</summary>
    public static readonly DependencyProperty AppNameProperty = DependencyProperty.Register(
        nameof(AppName), typeof(string), typeof(AboutUpdatePanel), new PropertyMetadata(string.Empty));

    /// <summary>软件中文显示名，如“局域网扫描工具”。</summary>
    public static readonly DependencyProperty DisplayNameProperty = DependencyProperty.Register(
        nameof(DisplayName), typeof(string), typeof(AboutUpdatePanel), new PropertyMetadata(string.Empty));

    /// <summary>GitHub 发布 tag 前缀，如 NetScan（对应 tag：NetScan-v1.1.4.1）。</summary>
    public static readonly DependencyProperty TagPrefixProperty = DependencyProperty.Register(
        nameof(TagPrefix), typeof(string), typeof(AboutUpdatePanel), new PropertyMetadata(string.Empty));

    /// <summary>发布里首选的安装包资产文件名，如 NetScan.exe。</summary>
    public static readonly DependencyProperty AssetFileNameProperty = DependencyProperty.Register(
        nameof(AssetFileName), typeof(string), typeof(AboutUpdatePanel), new PropertyMetadata(string.Empty));

    /// <summary>保留兼容：原内嵌“更新内容”区域的展开状态（现更新内容改为弹窗显示）。</summary>
    public static readonly DependencyProperty IsChangelogExpandedProperty = DependencyProperty.Register(
        nameof(IsChangelogExpanded), typeof(bool), typeof(AboutUpdatePanel), new PropertyMetadata(false));

    public string AppName
    {
        get => (string)GetValue(AppNameProperty);
        set => SetValue(AppNameProperty, value);
    }

    public string DisplayName
    {
        get => (string)GetValue(DisplayNameProperty);
        set => SetValue(DisplayNameProperty, value);
    }

    public string TagPrefix
    {
        get => (string)GetValue(TagPrefixProperty);
        set => SetValue(TagPrefixProperty, value);
    }

    public string AssetFileName
    {
        get => (string)GetValue(AssetFileNameProperty);
        set => SetValue(AssetFileNameProperty, value);
    }

    public bool IsChangelogExpanded
    {
        get => (bool)GetValue(IsChangelogExpandedProperty);
        set => SetValue(IsChangelogExpandedProperty, value);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_manager is null)
        {
            var options = new UpdateAppOptions
            {
                AppName = string.IsNullOrWhiteSpace(AppName) ? "App" : AppName.Trim(),
                DisplayName = string.IsNullOrWhiteSpace(DisplayName) ? AppName : DisplayName.Trim(),
                TagPrefix = string.IsNullOrWhiteSpace(TagPrefix) ? AppName : TagPrefix.Trim(),
                AssetFileName = string.IsNullOrWhiteSpace(AssetFileName) ? null : AssetFileName.Trim()
            };

            // 使用全局共享实例：进入/返回关于页只显示已有缓存结果，不重建管理器、不重复检查
            _manager = Manager ?? UpdateManager.GetShared(options);
            _manager.PropertyChanged += OnManagerPropertyChanged;
            DataContext = _manager;
        }

        // 自动检查只会在全局 UpdateManager 中执行一次（通常已在 App 启动时触发）；已在运行/已完成则直接跳过
        _ = _manager.RunStartupAutoCheckAsync();
    }

    private void OnManagerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 保留兼容处理，无必须同步的状态
    }

    private void OnChangelogButtonClick(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        ChangelogDialog.Show(owner, DisplayName, ChangelogEntries);
    }

    private void OnChooseDownloadDirectoryClick(object sender, RoutedEventArgs e)
    {
        if (_manager is null || !_manager.IsDownloadDirectoryEditable)
        {
            return;
        }

        var dialog = new OpenFolderDialog
        {
            Title = "选择更新下载目录",
            Multiselect = false,
            InitialDirectory = _manager.GetInitialDownloadDirectoryForPicker()
        };
        Window? owner = Window.GetWindow(this);
        bool? accepted = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (accepted == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            _manager.SetDownloadDirectory(dialog.FolderName);
        }
    }

    private void OnResetDownloadDirectoryClick(object sender, RoutedEventArgs e)
    {
        _manager?.ResetDownloadDirectory();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        // 页面实例为 Transient，离开页面时不销毁更新器（后台下载可能仍在进行）；仅随进程退出释放
    }
}