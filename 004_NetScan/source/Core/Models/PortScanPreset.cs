namespace NetScan.Core.Models;

/// <summary>界面主题模式。</summary>
public enum AppThemeMode
{
    Dark,
    Light,
    System
}

/// <summary>主题下拉选项。</summary>
public sealed record ThemeOption(string DisplayName, AppThemeMode Mode);

/// <summary>端口扫描预设。</summary>
public sealed class PortScanPreset
{
    public string Name { get; init; } = string.Empty;

    /// <summary>内置端口列表（常用端口预设使用）。</summary>
    public IReadOnlyList<int>? Ports { get; init; }

    /// <summary>范围表达式（如 1-1024）。</summary>
    public string? RangeText { get; init; }

    public bool IsCustom { get; init; }

    /// <summary>显示在端口输入框中的说明。</summary>
    public string DisplayText { get; init; } = string.Empty;

    public string ToolTipText { get; init; } = string.Empty;
}