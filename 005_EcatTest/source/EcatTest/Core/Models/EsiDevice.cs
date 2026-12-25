using System.IO;
using Dahlke.EtherCAT.Esi;

namespace EcatTest.Core.Models;

/// <summary>ESI 导入后的设备模型（来自 Dahlke.EtherCAT.Esi 的 EsiDevice 转换）。</summary>
public sealed class EsiDevice
{
    public uint VendorId { get; init; }

    public uint ProductCode { get; init; }

    public uint Revision { get; init; }

    public string VendorName { get; init; } = "";

    public string Name { get; init; } = "";

    public string TypeName { get; init; } = "";

    public string Group { get; init; } = "";

    public string SourceFile { get; init; } = "";

    public string DcModes { get; init; } = "";

    public IReadOnlyList<EsiObject> Objects { get; init; } = Array.Empty<EsiObject>();

    public IReadOnlyList<EsiPdo> Pdos { get; init; } = Array.Empty<EsiPdo>();

    public string SourceFileName => Path.GetFileName(SourceFile);

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? TypeName : $"{Name} · {TypeName}";

    public string DisplayText => $"{DisplayName}  [0x{VendorId:X8}:0x{ProductCode:X8}:0x{Revision:X8}]";

    public string PdoSummary
    {
        get
        {
            var tx = Pdos.Where(p => p.Direction == EsiPdoDirection.Transmit).Select(p => p.Name).Where(n => n.Length > 0).ToList();
            var rx = Pdos.Where(p => p.Direction == EsiPdoDirection.Receive).Select(p => p.Name).Where(n => n.Length > 0).ToList();
            return $"RxPDO：{(rx.Count > 0 ? string.Join(", ", rx) : "—")}\nTxPDO：{(tx.Count > 0 ? string.Join(", ", tx) : "—")}";
        }
    }
}

public sealed class EsiObject
{
    public ushort Index { get; init; }

    public string Name { get; init; } = "";

    public string DataType { get; init; } = "";

    public int? BitSize { get; init; }

    public string Access { get; init; } = "";

    public string DefaultValue { get; init; } = "";

    public IReadOnlyList<EsiSubObject> SubItems { get; init; } = Array.Empty<EsiSubObject>();
}

public sealed class EsiSubObject
{
    public byte? SubIndex { get; init; }

    public string Name { get; init; } = "";

    public string DataType { get; init; } = "";

    public int? BitSize { get; init; }

    public string Access { get; init; } = "";

    public string DefaultValue { get; init; } = "";
}

/// <summary>对象字典树节点：对象头（SubIndex=0）或子项（SubIndex 实际值）。</summary>
public sealed class EsiObjectNode
{
    public ushort Index { get; init; }

    public byte SubIndex { get; init; }

    public string Name { get; init; } = "";

    public string DataType { get; init; } = "";

    public int? BitSize { get; init; }

    public string Access { get; init; } = "";

    public string DefaultValue { get; init; } = "";

    public bool IsSubItem { get; init; }

    public IReadOnlyList<EsiObjectNode> Children { get; init; } = Array.Empty<EsiObjectNode>();

    public string SubIndexText => IsSubItem ? $"{SubIndex:X2}" : "—";

    public string Header => IsSubItem
        ? $"0x{Index:X4}:{SubIndex:X2}  {Name}  [{DataType}]"
        : $"0x{Index:X4}  {Name}  [{DataType}]";

    public string AccessText => string.IsNullOrWhiteSpace(Access) ? "—" : Access;
}

public sealed class EsiPdo
{
    public EsiPdoDirection Direction { get; init; }

    public ushort Index { get; init; }

    public string Name { get; init; } = "";

    public int? SyncManager { get; init; }

    public bool? Fixed { get; init; }

    public bool? Mandatory { get; init; }

    public IReadOnlyList<EsiPdoEntry> Entries { get; init; } = Array.Empty<EsiPdoEntry>();

    public string DirectionText => Direction == EsiPdoDirection.Receive ? "RxPDO（主站 → 从站，输出）" : "TxPDO（从站 → 主站，输入）";

    public string Header => $"0x{Index:X4}  {Name}  ·  {Entries.Count} 项  ·  SM {SyncManager?.ToString() ?? "—"}";

    public string EntriesText => Entries.Count == 0
        ? "（无条目）"
        : string.Join("\n", Entries.Select(e => e.DisplayText));
}

public sealed class EsiPdoEntry
{
    public ushort Index { get; init; }

    public byte? SubIndex { get; init; }

    public int BitLength { get; init; }

    public string Name { get; init; } = "";

    public string DataType { get; init; } = "";

    public string DisplayText => $"0x{Index:X4}:{(SubIndex.HasValue ? SubIndex.Value.ToString("X2") : "--")}  {Name}  ({BitLength} bit, {DataType})";
}

public sealed class EsiImportResult
{
    public int AddedFiles { get; init; }

    public int AddedDevices { get; init; }

    public int ReplacedFiles { get; init; }

    public List<string> Errors { get; init; } = [];

    public string BuildSummary()
    {
        if (AddedFiles == 0 && Errors.Count == 0)
        {
            return "未发现可导入的 ESI XML 文件";
        }

        string text = $"导入 {AddedFiles} 个文件（覆盖 {ReplacedFiles} 个），解析 {AddedDevices} 个设备";
        return Errors.Count > 0 ? $"{text}，{Errors.Count} 项失败：{string.Join("；", Errors.Take(3))}" : text;
    }
}