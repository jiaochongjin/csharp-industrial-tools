namespace NetPortDebug.Core.Models;

/// <summary>应用配置：config/settings.json（位于软件目录下），主题、日志目录与日志筛选持久化。</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = nameof(AppThemeMode.System);
    public string LogDirectory { get; set; } = string.Empty;
    public bool LogFilterDebug { get; set; } = true;
    public bool LogFilterInfo { get; set; } = true;
    public bool LogFilterWarn { get; set; } = true;
    public bool LogFilterError { get; set; } = true;
    public string LogFilterKeyword { get; set; } = string.Empty;
}