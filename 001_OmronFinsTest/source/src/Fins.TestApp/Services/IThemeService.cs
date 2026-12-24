using System.Windows;
using Fins.TestApp.Infrastructure.Theme;

namespace Fins.TestApp.Services;

/// <summary>深色 / 浅色 / 跟随系统主题应用、持久化与系统主题监听。</summary>
public interface IThemeService
{
    AppThemeMode CurrentMode { get; }

    void Initialize();

    void Apply(AppThemeMode mode);

    void AttachWindow(Window window);

    void DetachWindow();
}
