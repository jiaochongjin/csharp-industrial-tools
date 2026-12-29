namespace EcatTest.Core.Models;

/// <summary>主题模式选项。</summary>
public enum AppThemeMode
{
    Dark,
    Light,
    System
}

public sealed record ThemeOption(string Name, AppThemeMode Mode)
{
    public override string ToString() => Name;
}

/// <summary>日志筛选快捷组合。</summary>
public sealed record LogFilterPresetOption(string Name, bool Debug, bool Info, bool Warn, bool Error)
{
    public bool Matches(bool debug, bool info, bool warn, bool error)
    {
        return Debug == debug && Info == info && Warn == warn && Error == error;
    }

    public override string ToString() => Name;
}

/// <summary>持久化配置（config/settings.json）。</summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = nameof(AppThemeMode.System);

    public string LogDirectory { get; set; } = "";

    public bool LogFilterDebug { get; set; } = true;

    public bool LogFilterInfo { get; set; } = true;

    public bool LogFilterWarn { get; set; } = true;

    public bool LogFilterError { get; set; } = true;

    public string LogKeyword { get; set; } = "";

    public string LastAdapterName { get; set; } = "";

    public long CycleUs { get; set; } = 1000;

    public int SdoTimeoutMs { get; set; } = 1000;

    public int FrameMaxRetained { get; set; } = 5000;

    public bool FrameShowEthercatOnly { get; set; } = true;

    public int FrameDirectionFilter { get; set; }

    public string FrameCommandFilter { get; set; } = "全部";

    public bool FrameAutoScroll { get; set; } = true;
}