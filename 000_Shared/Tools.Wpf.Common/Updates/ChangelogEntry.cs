namespace Tools.Wpf.Common.Updates;

/// <summary>一个版本的更新内容条目模型：供“更新内容”弹窗按版本选择展示。</summary>
public sealed class ChangelogEntry
{
    /// <summary>版本号（可带或不带前缀 v），如 1.2.4.0。</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>发布日期 YYYY-MM-DD。</summary>
    public string Date { get; init; } = string.Empty;

    /// <summary>版本类型：功能新增 / Bug 更新 / 框架更新 等。</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>是否为当前运行版本。</summary>
    public bool IsCurrent { get; init; }

    /// <summary>该版本的更新条目（Category 可空，为空时只显示正文）。</summary>
    public IReadOnlyList<ChangelogItem> Items { get; init; } = Array.Empty<ChangelogItem>();

    public string VersionTitle => Version.StartsWith('v') || Version.StartsWith('V') ? Version : "v" + Version;

    public string MetaText
    {
        get
        {
            var parts = new List<string>(3);
            if (!string.IsNullOrWhiteSpace(Date))
            {
                parts.Add("发布日期：" + Date.Trim());
            }

            if (IsCurrent)
            {
                parts.Add("当前版本");
            }

            if (!string.IsNullOrWhiteSpace(Type))
            {
                parts.Add(Type.Trim());
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>下拉框里显示的文本：v1.2.4.0 · 2026-12-28 · 功能新增 · 当前版本。</summary>
    public string DisplayLabel
    {
        get
        {
            var parts = new List<string>(4) { VersionTitle };
            if (!string.IsNullOrWhiteSpace(Date))
            {
                parts.Add(Date.Trim());
            }

            if (!string.IsNullOrWhiteSpace(Type))
            {
                parts.Add(Type.Trim());
            }

            if (IsCurrent)
            {
                parts.Add("当前版本");
            }

            return string.Join(" · ", parts);
        }
    }
}

/// <summary>更新内容中的一条说明。</summary>
public sealed class ChangelogItem
{
    public string Category { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public bool HasCategory => !string.IsNullOrWhiteSpace(Category);
}