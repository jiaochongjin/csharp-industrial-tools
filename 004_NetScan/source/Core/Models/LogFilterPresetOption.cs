namespace NetScan.Core.Models;

/// <summary>日志筛选快捷组合选项。</summary>
public sealed record LogFilterPresetOption(string Name, bool Debug, bool Info, bool Warn, bool Error, bool IsCustom = false)
{
    public bool Matches(bool debug, bool info, bool warn, bool error) =>
        !IsCustom && Debug == debug && Info == info && Warn == warn && Error == error;
}