using System.Windows;
using System.Windows.Media;
using BatchPrinter.Core.Models;
using BatchPrinter.Infrastructure.Settings;
using BatchPrinter.Services;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace BatchPrinter.Infrastructure.Theme;

/// <summary>
/// 主题服务：调用 WPF-UI 切换 Fluent 控件主题，同时刷新自定义画刷；
/// 支持深色 / 浅色 / 跟随系统，选择持久化到 config/settings.json，首次无配置默认跟随系统；
/// 跟随系统时用 SystemThemeWatcher 监听系统主题切换，Windows 开启高对比度时改用系统语义色并关闭 Mica。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private readonly IAppSettingsService _settings;
    private Window? _window;
    private bool _initialized;
    private bool _isWatchingSystemTheme;
    private bool _highContrastActive;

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
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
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
                StartWatching();
            }
            else
            {
                StopWatching();
            }
        }

        ApplyResolved(mode, persist: false);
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

    private void ApplyResolved(AppThemeMode mode, bool persist)
    {
        ApplicationTheme resolved;
        if (SystemParameters.HighContrast)
        {
            // Windows 高对比度（增强对比度）：交给 WPF-UI 高对比主题 + 系统语义色画刷，并关闭 Mica 半透明背景
            _highContrastActive = true;
            ApplicationThemeManager.Apply(ApplicationTheme.HighContrast, WindowBackdropType.None, true);
            resolved = ApplicationTheme.HighContrast;
            SetWindowBackdrop(WindowBackdropType.None);
        }
        else
        {
            if (_highContrastActive)
            {
                _highContrastActive = false;
                SetWindowBackdrop(WindowBackdropType.Mica);
            }

            if (mode == AppThemeMode.System)
            {
                // 跟随系统（含首次无配置）：交给 WPF-UI 按系统主题应用，并由 SystemThemeWatcher 监听系统切换
                ApplicationThemeManager.ApplySystemTheme();
                resolved = ApplicationThemeManager.GetAppTheme();
            }
            else
            {
                resolved = mode == AppThemeMode.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
                ApplicationThemeManager.Apply(resolved, WindowBackdropType.Mica, true);
            }
        }

        ThemePalette.Apply(resolved == ApplicationTheme.Light);

        if (persist)
        {
            _settings.Current.Theme = mode.ToString();
            _settings.Save();
        }
    }

    private void SetWindowBackdrop(WindowBackdropType backdrop)
    {
        if (_window is FluentWindow fluent)
        {
            fluent.WindowBackdropType = backdrop;
        }
    }

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            ApplyResolved(CurrentMode, persist: false);
            return;
        }

        if (_highContrastActive || SystemParameters.HighContrast)
        {
            ApplyResolved(CurrentMode, persist: false);
        }
    }

    private void OnWpfThemeChanged(ApplicationTheme theme, Color accent)
    {
        ThemePalette.Apply(theme == ApplicationTheme.Light);
    }

    private static AppThemeMode ParseMode(string? text)
    {
        return Enum.TryParse(text, ignoreCase: true, out AppThemeMode mode) ? mode : AppThemeMode.System;
    }
}