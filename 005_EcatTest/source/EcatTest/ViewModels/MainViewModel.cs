using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using EcatTest.Core;
using EcatTest.Core.Models;
using EcatTest.Services;

namespace EcatTest.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IEcatSessionService _session;
    private readonly IThemeService _themeService;
    private bool _suppressTheme;

    [ObservableProperty]
    private ThemeOption? _selectedThemeOption;

    [ObservableProperty]
    private string _statusSummaryText = "";

    public MainViewModel(IEcatSessionService session, IThemeService themeService, LogViewModel log)
    {
        _session = session;
        _themeService = themeService;
        Log = log;

        ThemeOptions =
        [
            new ThemeOption("深色", AppThemeMode.Dark),
            new ThemeOption("浅色", AppThemeMode.Light),
            new ThemeOption("跟随系统", AppThemeMode.System)
        ];

        _suppressTheme = true;
        SelectedThemeOption = ThemeOptions.FirstOrDefault(o => o.Mode == _themeService.CurrentMode) ?? ThemeOptions[0];
        _suppressTheme = false;

        _session.PropertyChanged += OnSessionPropertyChanged;
        _session.Slaves.CollectionChanged += OnSlavesChanged;
        UpdateStatusSummary();
    }

    public string WindowTitle => AppInfo.Title;

    public string VersionText => AppInfo.Version;

    public string HeaderSubtitle => $"{AppInfo.Description}  ·  v{AppInfo.Version}";

    public IReadOnlyList<ThemeOption> ThemeOptions { get; }

    public LogViewModel Log { get; }

    public string AdapterSummary => _session.SelectedAdapter?.FriendlyName ?? "未选择";

    partial void OnSelectedThemeOptionChanged(ThemeOption? value)
    {
        if (_suppressTheme || value is null)
        {
            return;
        }

        _themeService.Apply(value.Mode);
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        UpdateStatusSummary();
        if (e.PropertyName == nameof(IEcatSessionService.SelectedAdapter))
        {
            OnPropertyChanged(nameof(AdapterSummary));
        }
    }

    private void OnSlavesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateStatusSummary();
    }

    private void UpdateStatusSummary()
    {
        string adapter = _session.SelectedAdapter?.FriendlyName ?? "未选择";
        string bus = _session.IsCyclicRunning ? "周期运行中" : (_session.IsMasterOpen ? "主站已打开" : "未打开");
        StatusSummaryText = $"网口：{adapter}  ｜  从站：{_session.SlaveCount}  ｜  周期：{_session.CycleUs} µs  ｜  主站：{bus}  ｜  v{AppInfo.Version}";
    }
}