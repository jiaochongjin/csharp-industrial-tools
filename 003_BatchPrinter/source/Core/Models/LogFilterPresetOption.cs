namespace BatchPrinter.Core.Models;

/// <summary>日志筛选快捷组合选项：一组等级勾选状态的命名组合，“自定义”不参与匹配。</summary>
public sealed record LogFilterPresetOption(string Name, bool Debug, bool Info, bool Warn, bool Error, bool IsCustom = false)
{
    public bool Matches(bool debug, bool info, bool warn, bool error) =>
        !IsCustom && Debug == debug && Info == info && Warn == warn && Error == error;
}