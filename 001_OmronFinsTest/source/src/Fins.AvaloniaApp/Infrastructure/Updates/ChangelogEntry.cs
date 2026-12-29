namespace Fins.AvaloniaApp.Infrastructure.Updates;

/// <summary>一个版本的更新内容条目模型：关于页与“更新内容”弹窗使用。</summary>
public sealed class ChangelogEntry
{
    public string Version { get; init; } = string.Empty;

    public string Date { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    public bool IsCurrent { get; init; }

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

public sealed class ChangelogItem
{
    public string Category { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    public bool HasCategory => !string.IsNullOrWhiteSpace(Category);
}