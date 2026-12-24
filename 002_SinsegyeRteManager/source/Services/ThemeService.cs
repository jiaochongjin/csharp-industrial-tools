using System.Windows;
using SinsegyeRteManager.Infrastructure;
using SinsegyeRteManager.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Services;

/// <summary>
/// 主题服务：调用 WPF-UI 切换 Fluent 控件主题，同时刷新自定义画刷；
/// 支持深色 / 浅色 / 跟随系统。主题选择的持久化由调用方（ViewModel / 设置文件）负责。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private Window? _window;
    private bool _initialized;

    public ThemeService(AppThemeMode initialMode)
    {
        CurrentMode = initialMode;
    }

    public AppThemeMode CurrentMode { get; private set; }

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ThemeManager.Apply(CurrentMode);
    }

    public void Apply(AppThemeMode mode)
    {
        CurrentMode = mode;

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

        ThemeManager.Apply(mode);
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
}
