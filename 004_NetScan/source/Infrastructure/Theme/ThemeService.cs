using System.Windows;
using System.Windows.Media;
using NetScan.Core.Models;
using NetScan.Infrastructure.Settings;
using NetScan.Services;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace NetScan.Infrastructure.Theme;

/// <summary>
/// 主题服务：调用 WPF-UI 切换 Fluent 控件主题，同时刷新自定义画刷；
/// 支持深色 / 浅色 / 跟随系统，选择持久化到 config/settings.json。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private readonly IAppSettingsService _settings;
    private Window? _window;
    private bool _initialized;

    public ThemeService(IAppSettingsService settings)
    {
        _settings = settings;
    }

    public AppThemeMode CurrentMode { get; private set; } = AppThemeMode.System;

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ApplicationThemeManager.Changed += OnWpfThemeChanged;
        CurrentMode = ParseMode(_settings.Current.Theme);
        ApplyResolved(CurrentMode, persist: false);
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
                SystemThemeWatcher.Watch(_window, WindowBackdropType.Mica, true);
            }
            else
            {
                SystemThemeWatcher.UnWatch(_window);
            }
        }

        ApplyResolved(mode, persist: false);
    }

    public void AttachWindow(Window window)
    {
        _window = window;
        if (CurrentMode == AppThemeMode.System)
        {
            SystemThemeWatcher.Watch(window, WindowBackdropType.Mica, true);
        }
    }

    public void DetachWindow()
    {
        if (_window is not null)
        {
            SystemThemeWatcher.UnWatch(_window);
            _window = null;
        }
    }

    private void ApplyResolved(AppThemeMode mode, bool persist)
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

        if (persist)
        {
            _settings.Current.Theme = mode.ToString();
            _settings.Save();
        }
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
        return Enum.TryParse(text, ignoreCase: true, out AppThemeMode mode) ? mode : AppThemeMode.System;
    }
}