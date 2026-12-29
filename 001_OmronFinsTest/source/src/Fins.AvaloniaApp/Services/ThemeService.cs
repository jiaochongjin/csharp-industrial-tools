using Avalonia;
using Avalonia.Styling;
using Fins.AvaloniaApp.Infrastructure.Theme;

namespace Fins.AvaloniaApp.Services;

/// <summary>深色 / 浅色 / 跟随系统主题应用与系统主题监听（跨平台，无 WPF 依赖）。</summary>
public interface IThemeService
{
    AppThemeMode CurrentMode { get; }

    void Initialize();

    void Apply(AppThemeMode mode);
}

public sealed class ThemeService : IThemeService
{
    private bool _initialized;
    private bool _listening;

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
        var app = Application.Current;
        if (app is not null)
        {
            app.ActualThemeVariantChanged += OnActualThemeVariantChanged;
            _listening = true;
        }

        Apply(CurrentMode);
    }

    public void Apply(AppThemeMode mode)
    {
        CurrentMode = mode;
        var app = Application.Current;
        if (app is null)
        {
            ThemeManager.Apply(mode != AppThemeMode.Dark);
            return;
        }

        app.RequestedThemeVariant = mode switch
        {
            AppThemeMode.Dark => ThemeVariant.Dark,
            AppThemeMode.Light => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };

        bool light = mode switch
        {
            AppThemeMode.Dark => false,
            AppThemeMode.Light => true,
            _ => app.ActualThemeVariant == ThemeVariant.Light
        };
        ThemeManager.Apply(light);
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        if (!_listening || CurrentMode != AppThemeMode.System)
        {
            return;
        }

        var app = Application.Current;
        ThemeManager.Apply(app?.ActualThemeVariant == ThemeVariant.Light);
    }
}