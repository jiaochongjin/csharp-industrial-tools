using System.Text.Json;
using System.Text.Json.Serialization;
using Fins.Core.Fins;

namespace Fins.Core.Tags;

/// <summary>
/// 变量表。默认内容来自 GVL_Fins（CODESYS）中的 A/B 两轴变量，
/// 首次运行会生成 config/tags.json，之后可直接编辑该文件调整区域、地址或新增变量。
/// </summary>
public sealed class TagCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public string Note { get; set; } =
        "FINS 地址默认按 CODESYS 直接地址的字节偏移 ÷ 2 换算（%MX100.0 → 字 50 位 0，%ML1500 → 字 6000），" +
        "并按 D 数据区访问。若控制器把 %M 映射到其他区域，请修改每个变量的 Area 或 WordAddressOverride。";

    private readonly object _sync = new();

    public List<PlcTag> Tags { get; set; } = new();

    public PlcTag? Find(string name)
    {
        lock (_sync)
        {
            return Tags.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>全部有 FINS 地址的变量（含写方向命令变量，写入后回读实际值供监视）；返回快照，避免轮询时界面增删变量导致枚举异常。</summary>
    [JsonIgnore]
    public IEnumerable<PlcTag> ReadableTags
    {
        get
        {
            lock (_sync)
            {
                return Tags.Where(t => !t.IsInternal).ToArray();
            }
        }
    }

    [JsonIgnore]
    public IEnumerable<PlcTag> WritableTags
    {
        get
        {
            lock (_sync)
            {
                return Tags.Where(t => t.IsWritable && !t.IsInternal).ToArray();
            }
        }
    }

    /// <summary>重新计算全部变量的 FINS 地址。</summary>
    public void Refresh()
    {
        lock (_sync)
        {
            foreach (var tag in Tags)
            {
                tag.Refresh();
            }
        }
    }

    /// <summary>添加变量（界面手动新增，调用方负责校验重名与地址）。</summary>
    public void Add(PlcTag tag)
    {
        lock (_sync)
        {
            tag.Refresh();
            Tags.Add(tag);
        }
    }

    /// <summary>按变量名删除变量；返回被删除的变量定义，未找到返回 null。</summary>
    public PlcTag? Remove(string name)
    {
        lock (_sync)
        {
            var tag = Tags.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (tag is not null)
            {
                Tags.Remove(tag);
            }

            return tag;
        }
    }

    /// <summary>获取全部变量的快照（界面展示、曲线变量下拉使用）。</summary>
    public IReadOnlyList<PlcTag> Snapshot()
    {
        lock (_sync)
        {
            return Tags.ToArray();
        }
    }

    public static TagCatalog CreateDefault()
    {
        var catalog = new TagCatalog();
        catalog.Tags.AddRange(new[]
        {
            // ---------- 轴 A 命令（上位机 → PLC） ----------
            Tag("xAAxisPowerBtn", PlcDataType.Bool, "%MX100.0", "上电/使能按钮（切换开关：当前0写1，当前1写0）", TagDirection.Write),
            Tag("xAAxisStop", PlcDataType.Bool, "%MX100.1", "停止按钮", TagDirection.Write),
            Tag("xAAxisReset", PlcDataType.Bool, "%MX10.2", "复位按钮", TagDirection.Write),
            Tag("xAAxisSetPosition", PlcDataType.Bool, "%MX100.3", "设定当前位置按钮", TagDirection.Write),
            Tag("xAAxisMovePosition", PlcDataType.Bool, "%MX100.4", "移动到目标位置按钮", TagDirection.Write),
            Tag("fAAxisTargetPosition", PlcDataType.LReal, "%ML1001", "轴 A 目标位置"),
            Tag("fAAxisTargetVelocity", PlcDataType.LReal, "%ML1002", "轴 A 目标速度"),

            // ---------- 轴 A 反馈（PLC → 上位机） ----------
            Tag("xAAxisPowerON", PlcDataType.Bool, "%MX150.0", "轴 A 使能完成反馈", TagDirection.Read),
            Tag("xAAxisError", PlcDataType.Bool, "%MX150.1", "轴 A 故障反馈", TagDirection.Read),
            Tag("fAAxisFeedbackPosition", PlcDataType.LReal, "%ML1500", "轴 A 位置反馈 [0..2]", TagDirection.Read, 3),
            Tag("fAAxisFeedbackTorque", PlcDataType.LReal, "%ML1510", "轴 A 转矩反馈 [0..2]", TagDirection.Read, 3),
            Tag("fAAxisFeedbackVelocity", PlcDataType.LReal, "%ML1520", "轴 A 速度反馈 [0..2]", TagDirection.Read, 3),
            Tag("iAAxisFeedbackState", PlcDataType.Int16, "%ML1530", "轴 A 状态字 [0..2]", TagDirection.Read, 3),
            Tag("iAAxisRunStep", PlcDataType.Int16, string.Empty, "轴 A 运行步（无 AT 地址，FINS 不可访问）", TagDirection.Read),

            // ---------- 轴 B 命令 ----------
            Tag("xBAxisPowerBtn", PlcDataType.Bool, "%MX200.0", "上电/使能按钮（切换开关：当前0写1，当前1写0）", TagDirection.Write),
            Tag("xBAxisStop", PlcDataType.Bool, "%MX200.1", "停止按钮", TagDirection.Write),
            Tag("xBAxisReset", PlcDataType.Bool, "%MX200.2", "复位按钮", TagDirection.Write),
            Tag("xBAxisSetPosition", PlcDataType.Bool, "%MX200.3", "设定当前位置按钮", TagDirection.Write),
            Tag("xBAxisMovePosition", PlcDataType.Bool, "%MX200.4", "移动到目标位置按钮", TagDirection.Write),
            Tag("xBAxisInGearBtn", PlcDataType.Bool, "%MX200.5", "轴 B 进入齿轮/同步按钮（切换开关：当前0写1，当前1写0）", TagDirection.Write),
            Tag("fBAxisTargetPosition", PlcDataType.LReal, "%ML2001", "轴 B 目标位置"),
            Tag("fBAxisTargetVelocity", PlcDataType.LReal, "%ML2002", "轴 B 目标速度"),

            // ---------- 轴 B 反馈 ----------
            Tag("xBAxisPowerON", PlcDataType.Bool, "%MX250.0", "轴 B 使能完成反馈", TagDirection.Read),
            Tag("xBAxisError", PlcDataType.Bool, "%MX250.1", "轴 B 故障反馈", TagDirection.Read),
            Tag("xBAxisInGear", PlcDataType.Bool, "%MX250.2", "轴 B 齿轮同步中反馈", TagDirection.Read),
            Tag("fBAxisFeedbackPosition", PlcDataType.LReal, "%ML2500", "轴 B 位置反馈 [0..3]", TagDirection.Read, 4),
            Tag("fBAxisFeedbackTorque", PlcDataType.LReal, "%ML2510", "轴 B 转矩反馈 [0..3]", TagDirection.Read, 4),
            Tag("fBAxisFeedbackVelocity", PlcDataType.LReal, "%ML2520", "轴 B 速度反馈 [0..3]", TagDirection.Read, 4),
            Tag("iBAxisFeedbackState", PlcDataType.Int16, "%ML2530", "轴 B 状态字 [0..3]", TagDirection.Read, 4),
            Tag("iBAxisRunStep", PlcDataType.Int16, string.Empty, "轴 B 运行步（无 AT 地址，FINS 不可访问）", TagDirection.Read)
        });

        catalog.Refresh();
        return catalog;
    }

    private static PlcTag Tag(
        string name,
        PlcDataType type,
        string address,
        string description,
        TagDirection direction = TagDirection.Write,
        int arrayLength = 1,
        FinsMemoryArea area = FinsMemoryArea.Dm) => new()
    {
        Name = name,
        DataType = type,
        CodesysAddress = address,
        Description = description,
        Direction = direction,
        ArrayLength = arrayLength,
        Area = area
    };

    /// <summary>读取变量表；文件不存在时生成默认文件。</summary>
    public static TagCatalog LoadOrCreate(string path, Action<string>? log = null)
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<TagCatalog>(json, JsonOptions);
                if (loaded is { Tags.Count: > 0 })
                {
                    loaded.Refresh();
                    log?.Invoke($"已加载变量表：{path}（{loaded.Tags.Count} 个变量）");
                    return loaded;
                }

                log?.Invoke($"变量表为空，已按 GVL_Fins 重建：{path}");
            }

            var catalog = CreateDefault();
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, JsonSerializer.Serialize(catalog, JsonOptions));
            log?.Invoke($"已生成默认变量表：{path}（{catalog.Tags.Count} 个变量）");
            return catalog;
        }
        catch (Exception ex)
        {
            log?.Invoke($"变量表读取失败，使用内置默认值：{ex.Message}");
            var fallback = CreateDefault();
            fallback.Refresh();
            return fallback;
        }
    }

    public void Save(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        lock (_sync)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
    }

    public static string Serialize(TagCatalog catalog) => JsonSerializer.Serialize(catalog, JsonOptions);

    public static TagCatalog Deserialize(string json) =>
        JsonSerializer.Deserialize<TagCatalog>(json, JsonOptions) ?? CreateDefault();
}
