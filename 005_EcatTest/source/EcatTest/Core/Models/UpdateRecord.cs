namespace EcatTest.Core.Models;

public sealed class UpdateItem
{
    public UpdateItem(string category, string content)
    {
        Category = category;
        Content = content;
    }

    public string Category { get; }

    public string Content { get; }
}

public sealed class UpdateRecord
{
    public UpdateRecord(string version, string releaseDate, IReadOnlyList<UpdateItem> items)
    {
        Version = version;
        ReleaseDate = releaseDate;
        Items = items;
    }

    public string Version { get; }

    public string ReleaseDate { get; }

    public string DateText => $"发布日期：{ReleaseDate}";

    public string VersionTitle => $"v{Version}";

    public IReadOnlyList<UpdateItem> Items { get; }
}