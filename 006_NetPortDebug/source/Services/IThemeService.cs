using System.Windows;
using NetPortDebug.Core.Models;

namespace NetPortDebug.Services;

/// <summary>主题服务：深色 / 浅色 / 跟随系统切换与持久化。</summary>
public interface IThemeService
{
    AppThemeMode CurrentMode { get; }

    void Initialize();

    void Apply(AppThemeMode mode);

    void AttachWindow(Window window);

    void DetachWindow();
}
