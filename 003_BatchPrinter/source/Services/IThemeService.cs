using System.Windows;
using BatchPrinter.Infrastructure.Theme;

namespace BatchPrinter.Services;

/// <summary>深色 / 浅色 / 跟随系统主题应用、持久化与系统主题监听。</summary>
public interface IThemeService
{
    AppThemeMode CurrentMode { get; }

    void Initialize();

    void Apply(AppThemeMode mode);

    void AttachWindow(Window window);

    void DetachWindow();
}
