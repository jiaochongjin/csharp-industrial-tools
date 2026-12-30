using System.Text.Json;
using Fins.Core.Tags;

namespace Fins.Core.Curves;

/// <summary>
/// 实时曲线配置文件（config/curve.json）。按轴保存 4 个子图及每个子图要监控的变量列表，
/// 变量来自 config/tags.json；界面可手动添加/删除监控变量，也可直接编辑本文件。
/// </summary>
public sealed class CurveConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] DefaultSlotTitles = { "定位按钮（回读）", "位置", "反馈速度", "轴状态" };

    public string Note { get; set; } =
        "实时曲线配置文件：Axes 按轴保存 4 个子图（Slots），每个子图可配置多个监控变量（Series）。" +
        "TagName 对应 tags.json 中的变量名，ElementIndex 为数组下标（标量填 0），Label 为图例文字，Format 为数值格式。";

    public List<CurveAxisConfig> Axes { get; set; } = new();

    public CurveAxisConfig GetAxis(string prefix)
    {
        string key = prefix.Trim();
        CurveAxisConfig? axis = Axes.FirstOrDefault(a => string.Equals(a.Prefix, key, StringComparison.OrdinalIgnoreCase));
        if (axis is not null)
        {
            return axis;
        }

        axis = new CurveAxisConfig { Prefix = key, Title = $"轴 {key}" };
        NormalizeAxis(axis);
        Axes.Add(axis);
        return axis;
    }

    public static CurveConfig CreateDefault(TagCatalog catalog)
    {
        var config = new CurveConfig();
        config.Axes.Add(CreateDefaultAxis(catalog, "A"));
        config.Axes.Add(CreateDefaultAxis(catalog, "B"));
        return config;
    }

    private static CurveAxisConfig CreateDefaultAxis(TagCatalog catalog, string prefix)
    {
        int channels = Math.Max(1, catalog.Find($"f{prefix}AxisFeedbackPosition")?.ArrayLength ?? 1);
        var axis = new CurveAxisConfig { Prefix = prefix, Title = $"轴 {prefix}" };

        axis.Slots.Add(new CurveSlotConfig
        {
            Title = DefaultSlotTitles[0],
            Series = { Series($"x{prefix}AxisMovePosition", 0, "回读", "0") }
        });

        var positionSlot = new CurveSlotConfig { Title = DefaultSlotTitles[1] };
        positionSlot.Series.Add(Series($"f{prefix}AxisTargetPosition", 0, "命令位置", "0.###"));
        for (int i = 0; i < channels; i++)
        {
            positionSlot.Series.Add(Series($"f{prefix}AxisFeedbackPosition", i, $"反馈位置[{i}]", "0.###"));
        }

        axis.Slots.Add(positionSlot);

        var velocitySlot = new CurveSlotConfig { Title = DefaultSlotTitles[2] };
        for (int i = 0; i < channels; i++)
        {
            velocitySlot.Series.Add(Series($"f{prefix}AxisFeedbackVelocity", i, $"反馈速度[{i}]", "0.###"));
        }

        axis.Slots.Add(velocitySlot);

        var stateSlot = new CurveSlotConfig { Title = DefaultSlotTitles[3] };
        for (int i = 0; i < channels; i++)
        {
            stateSlot.Series.Add(Series($"i{prefix}AxisFeedbackState", i, $"状态字[{i}]", "0"));
        }

        axis.Slots.Add(stateSlot);
        return axis;

        static CurveSeriesConfig Series(string tag, int index, string label, string format) => new()
        {
            TagName = tag,
            ElementIndex = index,
            Label = label,
            Format = format
        };
    }

    /// <summary>读取曲线配置；文件不存在时按当前变量表生成默认配置（与旧版 A/B 轴 2×2 曲线一致）。</summary>
    public static CurveConfig LoadOrCreate(string path, TagCatalog catalog, Action<string>? log = null)
    {
        CurveConfig? loaded = null;
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                loaded = JsonSerializer.Deserialize<CurveConfig>(json, JsonOptions);
                if (loaded is { Axes.Count: > 0 })
                {
                    loaded.Normalize(catalog);
                    log?.Invoke($"已加载实时曲线配置：{path}（{loaded.CountSeries()} 个监控变量）");
                    return loaded;
                }

                log?.Invoke($"实时曲线配置为空，已按变量表重建：{path}");
            }

            var created = CreateDefault(catalog);
            SaveTo(created, path);
            log?.Invoke($"已生成默认实时曲线配置：{path}（{created.CountSeries()} 个监控变量）");
            return created;
        }
        catch (Exception ex)
        {
            if (loaded is not null)
            {
                loaded.Normalize(catalog);
                log?.Invoke($"实时曲线配置读取异常，已使用现有内容并补齐默认项：{ex.Message}");
                return loaded;
            }

            log?.Invoke($"实时曲线配置读取失败，使用内置默认配置：{ex.Message}");
            return CreateDefault(catalog);
        }
    }

    public void Save(string path) => SaveTo(this, path);

    private static void SaveTo(CurveConfig config, string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(config, JsonOptions));
    }

    public static string Serialize(CurveConfig config) => JsonSerializer.Serialize(config, JsonOptions);

    public static CurveConfig Deserialize(string json) =>
        JsonSerializer.Deserialize<CurveConfig>(json, JsonOptions) ?? new CurveConfig();

    public int CountSeries() => Axes.Sum(a => a.Slots.Sum(s => s.Series.Count));

    /// <summary>确保 A/B 轴与 4 个子图结构完整，保留用户已有配置。</summary>
    public void Normalize(TagCatalog catalog)
    {
        var defaults = CreateDefault(catalog);
        foreach (var defaultAxis in defaults.Axes)
        {
            var existing = Axes.FirstOrDefault(a => string.Equals(a.Prefix, defaultAxis.Prefix, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                Axes.Add(defaultAxis);
                continue;
            }

            NormalizeAxis(existing);
            if (string.IsNullOrWhiteSpace(existing.Title))
            {
                existing.Title = defaultAxis.Title;
            }
        }

        foreach (var axis in Axes)
        {
            NormalizeAxis(axis);
        }
    }

    private static void NormalizeAxis(CurveAxisConfig axis)
    {
        axis.Prefix = string.IsNullOrWhiteSpace(axis.Prefix) ? "A" : axis.Prefix.Trim();
        axis.Title = string.IsNullOrWhiteSpace(axis.Title) ? $"轴 {axis.Prefix}" : axis.Title.Trim();
        axis.Slots ??= new List<CurveSlotConfig>();

        while (axis.Slots.Count < 4)
        {
            int index = axis.Slots.Count;
            axis.Slots.Add(new CurveSlotConfig { Title = index < DefaultSlotTitles.Length ? DefaultSlotTitles[index] : $"子图 {index + 1}" });
        }

        if (axis.Slots.Count > 4)
        {
            axis.Slots.RemoveRange(4, axis.Slots.Count - 4);
        }

        for (int i = 0; i < axis.Slots.Count; i++)
        {
            var slot = axis.Slots[i];
            slot.Title = string.IsNullOrWhiteSpace(slot.Title)
                ? (i < DefaultSlotTitles.Length ? DefaultSlotTitles[i] : $"子图 {i + 1}")
                : slot.Title.Trim();
            slot.Series ??= new List<CurveSeriesConfig>();
            foreach (var series in slot.Series)
            {
                series.TagName = (series.TagName ?? string.Empty).Trim();
                series.ElementIndex = Math.Max(0, series.ElementIndex);
                series.Label = (series.Label ?? string.Empty).Trim();
                series.Format = string.IsNullOrWhiteSpace(series.Format) ? "0.###" : series.Format.Trim();
            }

            slot.Series.RemoveAll(s => string.IsNullOrWhiteSpace(s.TagName));
        }
    }

    /// <summary>生成供曲线控件和界面列表使用的不可变定义（SeriesIndex 在所有子图间连续编号）。</summary>
    public IReadOnlyList<CurveSlotDefinition> BuildSlotDefinitions(string prefix)
    {
        var axis = GetAxis(prefix);
        var result = new List<CurveSlotDefinition>(4);
        int seriesIndex = 0;
        for (int i = 0; i < axis.Slots.Count; i++)
        {
            var slot = axis.Slots[i];
            var definitions = new List<CurveSeriesDefinition>();
            foreach (var series in slot.Series)
            {
                string label = string.IsNullOrWhiteSpace(series.Label)
                    ? (series.ElementIndex > 0 ? $"{series.TagName}[{series.ElementIndex}]" : series.TagName)
                    : series.Label;
                definitions.Add(new CurveSeriesDefinition
                {
                    SlotIndex = i,
                    SeriesIndex = seriesIndex++,
                    TagName = series.TagName.Trim(),
                    ElementIndex = Math.Max(0, series.ElementIndex),
                    Label = label,
                    Format = string.IsNullOrWhiteSpace(series.Format) ? "0.###" : series.Format
                });
            }

            result.Add(new CurveSlotDefinition
            {
                Index = i,
                Title = string.IsNullOrWhiteSpace(slot.Title) ? $"子图 {i + 1}" : slot.Title,
                Series = definitions
            });
        }

        return result;
    }
}

public sealed class CurveAxisConfig
{
    public string Prefix { get; set; } = "A";

    public string Title { get; set; } = "轴 A";

    public List<CurveSlotConfig> Slots { get; set; } = new();
}

public sealed class CurveSlotConfig
{
    public string Title { get; set; } = string.Empty;

    public List<CurveSeriesConfig> Series { get; set; } = new();
}

public sealed class CurveSeriesConfig
{
    public string TagName { get; set; } = string.Empty;

    /// <summary>数组元素下标；标量填 0。</summary>
    public int ElementIndex { get; set; }

    /// <summary>图例显示文字；留空时使用“变量名[下标]”。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>数值格式，例如 0.###、0.000、0。</summary>
    public string Format { get; set; } = "0.###";

    public CurveSeriesConfig Clone() => (CurveSeriesConfig)MemberwiseClone();
}

public sealed class CurveSlotDefinition
{
    public int Index { get; init; }

    public string Title { get; init; } = string.Empty;

    public IReadOnlyList<CurveSeriesDefinition> Series { get; init; } = Array.Empty<CurveSeriesDefinition>();
}

public sealed class CurveSeriesDefinition
{
    public int SlotIndex { get; init; }

    public int SeriesIndex { get; init; }

    public string TagName { get; init; } = string.Empty;

    public int ElementIndex { get; init; }

    public string Label { get; init; } = string.Empty;

    public string Format { get; init; } = "0.###";
}