using System.Windows;
using System.Windows.Media;
using SinsegyeRteManager.Infrastructure.Settings;
using SinsegyeRteManager.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 主题服务：调用 WPF-UI 切换 Fluent 控件主题，同时刷新自定义画刷；
/// 支持深色 / 浅色 / 跟随系统，选择持久化到 config/settings.json，首次启动默认深色。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private readonly IAppSettingsService _settings;
    private Window? _window;
    private bool _initialized;
    private bool _isWatchingSystemTheme;

    public ThemeService(IAppSettingsService settings)
    {
        _settings = settings;
    }

    public AppThemeMode CurrentMode { get; private set; } = AppThemeMode.Dark;

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ApplicationThemeManager.Changed += OnWpfThemeChanged;
        CurrentMode = ParseMode(_settings.Current.Theme);
        ApplyResolved(CurrentMode);
    }

    public void Apply(AppThemeMode mode)
    {
        CurrentMode = mode;
        _settings.Current.Theme = mode.ToString();
        _settings.Save();

        if (_window is not null)
        {
            if (mode == AppThemeMode.System)
            {
                StartWatching();
            }
            else
            {
                StopWatching();
            }
        }

        ApplyResolved(mode);
    }

    public void AttachWindow(Window window)
    {
        _window = window;
        if (CurrentMode == AppThemeMode.System)
        {
            StartWatching();
        }
    }

    public void DetachWindow()
    {
        StopWatching();
        _window = null;
    }

    private void StartWatching()
    {
        if (_window is null)
        {
            return;
        }

        try
        {
            SystemThemeWatcher.Watch(_window, WindowBackdropType.Mica, true);
            _isWatchingSystemTheme = true;
        }
        catch (InvalidOperationException)
        {
            // 窗口句柄尚未就绪或已销毁时忽略，避免影响启动 / 关闭
            _isWatchingSystemTheme = false;
        }
    }

    private void StopWatching()
    {
        if (_window is null || !_isWatchingSystemTheme)
        {
            return;
        }

        try
        {
            SystemThemeWatcher.UnWatch(_window);
        }
        catch (InvalidOperationException)
        {
            // 窗口已关闭、句柄已销毁时忽略
        }
        finally
        {
            _isWatchingSystemTheme = false;
        }
    }

    private void ApplyResolved(AppThemeMode mode)
    {
        ApplicationTheme theme = mode switch
        {
            AppThemeMode.Light => ApplicationTheme.Light,
            AppThemeMode.Dark => ApplicationTheme.Dark,
            AppThemeMode.System => ResolveSystemTheme(),
            _ => ApplicationTheme.Dark
        };

        ApplicationThemeManager.Apply(theme, WindowBackdropType.Mica, true);
        ThemePalette.Apply(theme == ApplicationTheme.Light);
    }

    private void OnWpfThemeChanged(ApplicationTheme theme, Color accent)
    {
        ThemePalette.Apply(theme == ApplicationTheme.Light);
    }

    private static ApplicationTheme ResolveSystemTheme()
    {
        SystemTheme system = ApplicationThemeManager.GetSystemTheme();
        return system == SystemTheme.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
    }

    private static AppThemeMode ParseMode(string? text)
    {
        return Enum.TryParse(text, ignoreCase: true, out AppThemeMode mode) ? mode : AppThemeMode.Dark;
    }
}