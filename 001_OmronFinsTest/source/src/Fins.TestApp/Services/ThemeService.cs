using System.Windows;
using Fins.TestApp.Infrastructure;
using Fins.TestApp.Infrastructure.Theme;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Services;

/// <summary>
/// 主题服务：调用 WPF-UI 切换 Fluent 控件主题，同时刷新自定义画刷；
/// 支持深色 / 浅色 / 跟随系统。主题选择的持久化由调用方（ViewModel / 设置文件）负责。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private Window? _window;
    private bool _initialized;
    private bool _isWatchingSystemTheme;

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
                StartWatching();
            }
            else
            {
                StopWatching();
            }
        }

        ThemeManager.Apply(mode);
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
}