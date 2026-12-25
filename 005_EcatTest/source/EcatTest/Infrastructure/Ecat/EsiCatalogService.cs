using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using Dahlke.EtherCAT.Esi;
using EcatTest.Core.Models;
using EcatTest.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using EsiDeviceModel = EcatTest.Core.Models.EsiDevice;
using EsiObjectModel = EcatTest.Core.Models.EsiObject;
using EsiSubObjectModel = EcatTest.Core.Models.EsiSubObject;
using EsiDeviceSrc = Dahlke.EtherCAT.Esi.EsiDevice;

namespace EcatTest.Infrastructure.Ecat;

/// <summary>
/// ESI 导入/目录管理：XML 元数据由 System.Xml.Linq 读取标识与 DC 信息，
/// 对象字典与 PDO 明细由成熟库 Dahlke.EtherCAT.Esi 解析；按 Vendor/Product/Revision 匹配在线从站。
/// </summary>
public sealed class EsiCatalogService : IEsiCatalogService
{
    private sealed record DeviceMeta(
        uint VendorId, uint ProductCode, uint Revision, string TypeName,
        string Name, string Group, string DcModes, string SourceFile);

    private readonly object _sync = new();
    private List<EsiDeviceModel> _devices = [];
    private List<string> _errors = [];

    public EsiCatalogService()
    {
        EsiDirectory = Path.Combine(AppContext.BaseDirectory, "esi");
        Directory.CreateDirectory(EsiDirectory);
        ReloadInternal();
    }

    public string EsiDirectory { get; }

    public IReadOnlyList<EsiDeviceModel> Devices
    {
        get
        {
            lock (_sync)
            {
                return _devices.ToList();
            }
        }
    }

    public IReadOnlyList<string> LoadErrors
    {
        get
        {
            lock (_sync)
            {
                return _errors.ToList();
            }
        }
    }

    public event Action? CatalogChanged;

    public EsiImportResult Reload()
    {
        EsiImportResult result = ReloadInternal();
        CatalogChanged?.Invoke();
        return result;
    }

    public EsiImportResult ImportPaths(IEnumerable<string> paths)
    {
        int added = 0, replaced = 0, devices = 0;
        var errors = new List<string>();
        var files = new List<string>();
        foreach (string raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (Directory.Exists(raw))
            {
                files.AddRange(Directory.EnumerateFiles(raw, "*.xml", SearchOption.AllDirectories));
            }
            else if (File.Exists(raw))
            {
                if (raw.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                {
                    files.Add(raw);
                }
                else
                {
                    errors.Add($"{Path.GetFileName(raw)} 不是 XML 文件");
                }
            }
            else
            {
                errors.Add($"路径不存在：{raw}");
            }
        }

        var distinct = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0)
        {
            return new EsiImportResult { Errors = errors };
        }

        Directory.CreateDirectory(EsiDirectory);
        foreach (string src in distinct)
        {
            try
            {
                string dest = Path.Combine(EsiDirectory, Path.GetFileName(src));
                bool same = string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase);
                if (same)
                {
                    continue;
                }

                bool exists = File.Exists(dest);
                File.Copy(src, dest, overwrite: true);
                if (exists)
                {
                    replaced++;
                }
                else
                {
                    added++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                errors.Add($"{Path.GetFileName(src)}：{ex.Message}");
            }
        }

        EsiImportResult reload = ReloadInternal();
        devices = reload.AddedDevices;
        errors.AddRange(reload.Errors);
        CatalogChanged?.Invoke();
        return new EsiImportResult
        {
            AddedFiles = added,
            ReplacedFiles = replaced,
            AddedDevices = devices,
            Errors = errors
        };
    }

    public void RemoveFile(string sourceFile)
    {
        if (string.IsNullOrWhiteSpace(sourceFile))
        {
            return;
        }

        string full = Path.GetFullPath(sourceFile);
        string root = Path.GetFullPath(EsiDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
        {
            try
            {
                File.Delete(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lock (_sync)
                {
                    _errors = [.. _errors, $"删除 {Path.GetFileName(full)} 失败：{ex.Message}"];
                }

                return;
            }

            ReloadInternal();
            CatalogChanged?.Invoke();
        }
    }

    public void ApplyMatches(IEnumerable<EcatSlaveInfo> slaves)
    {
        List<EsiDeviceModel> devices;
        lock (_sync)
        {
            devices = _devices.ToList();
        }

        foreach (EcatSlaveInfo slave in slaves)
        {
            List<EsiDeviceModel> candidates = devices
                .Where(d => d.VendorId == slave.VendorId && d.ProductCode == slave.ProductCode)
                .ToList();
            EsiDeviceModel? exact = candidates.FirstOrDefault(d => d.Revision == slave.Revision);
            if (exact is not null)
            {
                slave.EsiDevice = exact;
                slave.EsiExactRevision = true;
            }
            else if (candidates.Count > 0)
            {
                slave.EsiDevice = candidates[0];
                slave.EsiExactRevision = false;
            }
            else
            {
                slave.EsiDevice = null;
                slave.EsiExactRevision = true;
            }
        }
    }

    private EsiImportResult ReloadInternal()
    {
        var errors = new List<string>();
        var devices = new List<EsiDeviceModel>();
        var metas = new List<DeviceMeta>();

        if (!Directory.Exists(EsiDirectory))
        {
            Directory.CreateDirectory(EsiDirectory);
        }

        foreach (string file in Directory.EnumerateFiles(EsiDirectory, "*.xml", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                ParseXmlMeta(file, metas, errors);
            }
            catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
            {
                errors.Add($"{Path.GetFileName(file)} 解析失败：{ex.Message}");
            }
        }

        if (metas.Count > 0)
        {
            try
            {
                var config = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Directory"] = EsiDirectory,
                        ["LookupBudgetMs"] = "2000"
                    })
                    .Build();
                var services = new ServiceCollection();
                services.AddLogging();
                services.AddEsiCatalog(config);
                using ServiceProvider provider = services.BuildServiceProvider();
                IEsiCatalog catalog = provider.GetRequiredService<IEsiCatalog>();

                foreach (DeviceMeta meta in metas)
                {
                    EsiDeviceModel device = BuildFromCatalog(catalog, meta, errors);
                    devices.Add(device);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                errors.Add($"ESI 库解析异常：{ex.Message}");
                foreach (DeviceMeta meta in metas)
                {
                    devices.Add(BuildFallback(meta));
                }
            }
        }

        lock (_sync)
        {
            _devices = devices;
            _errors = errors;
        }

        return new EsiImportResult
        {
            AddedFiles = Directory.EnumerateFiles(EsiDirectory, "*.xml").Count(),
            AddedDevices = devices.Count,
            Errors = errors
        };
    }

    private static void ParseXmlMeta(string file, List<DeviceMeta> metas, List<string> errors)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        XDocument doc;
        using (XmlReader reader = XmlReader.Create(file, settings))
        {
            doc = XDocument.Load(reader);
        }

        XElement? vendor = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Vendor");
        string vendorName = vendor?.Elements().FirstOrDefault(e => e.Name.LocalName == "Name")?.Value.Trim() ?? "";
        uint vendorId = ParseUInt(vendor?.Elements().FirstOrDefault(e => e.Name.LocalName == "Id")?.Value);

        var groups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        XElement? groupsEl = doc.Descendants().FirstOrDefault(e => e.Name.LocalName == "Groups");
        if (groupsEl is not null)
        {
            foreach (XElement g in groupsEl.Elements().Where(e => e.Name.LocalName == "Group"))
            {
                string type = g.Elements().FirstOrDefault(e => e.Name.LocalName == "Type")?.Value.Trim() ?? "";
                string name = g.Elements().FirstOrDefault(e => e.Name.LocalName == "Name")?.Value.Trim() ?? "";
                if (type.Length > 0)
                {
                    groups[type] = name;
                }
            }
        }

        foreach (XElement dev in doc.Descendants().Where(e => e.Name.LocalName == "Device"))
        {
            XElement? typeEl = dev.Elements().FirstOrDefault(e => e.Name.LocalName == "Type");
            if (typeEl is null)
            {
                continue;
            }

            uint product = ParseUInt(Attr(typeEl, "ProductCode"));
            uint revision = ParseUInt(Attr(typeEl, "RevisionNo"));
            string typeName = typeEl.Value.Trim();
            string name = PickName(dev);
            if (name.Length == 0)
            {
                name = typeName;
            }

            string groupName = "";
            XElement? groupEl = dev.Elements().FirstOrDefault(e => e.Name.LocalName == "Group");
            if (groupEl is not null)
            {
                string gt = groupEl.Value.Trim();
                groupName = groups.TryGetValue(gt, out string? gn) && gn.Length > 0 ? gn : gt;
            }

            string dc = ParseDcModes(dev);
            metas.Add(new DeviceMeta(vendorId, product, revision, typeName, name, groupName, dc, file));
        }

        if (metas.Count == 0)
        {
            errors.Add($"{Path.GetFileName(file)} 未包含 Device 定义");
        }
    }

    private static string PickName(XElement dev)
    {
        List<XElement> nameEls = dev.Elements().Where(e => e.Name.LocalName == "Name").ToList();
        if (nameEls.Count == 0)
        {
            return "";
        }

        XElement? en = nameEls.FirstOrDefault(e => Attr(e, "LcId") == "1033")
                       ?? nameEls.FirstOrDefault(e => e.Elements().Any(c => c.Name.LocalName == "LcId" && c.Value.Trim() == "1033"));
        XElement picked = en ?? nameEls[0];
        string own = OwnText(picked);
        return own.Length > 0 ? own : picked.Value.Trim();
    }

    private static string OwnText(XElement el)
    {
        return string.Concat(el.Nodes().OfType<XText>().Select(t => t.Value)).Trim();
    }

    private static string ChildText(XElement parent, string localName)
    {
        XElement? child = parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName);
        if (child is null)
        {
            return "";
        }

        string own = OwnText(child);
        return own.Length > 0 ? own : child.Value.Trim();
    }

    private static int? ParseNullableInt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string t = text.Trim();
        if (t.StartsWith("#x", StringComparison.OrdinalIgnoreCase) || t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return (int)ParseUInt(t);
        }

        return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
    }

    private static List<EsiObjectModel> ParseObjectsFromXml(DeviceMeta meta)
    {
        var result = new List<EsiObjectModel>();
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            XDocument doc;
            using (XmlReader reader = XmlReader.Create(meta.SourceFile, settings))
            {
                doc = XDocument.Load(reader);
            }

            List<XElement> devices = doc.Descendants().Where(e => e.Name.LocalName == "Device").ToList();
            XElement? dev = devices.FirstOrDefault(d =>
            {
                XElement? typeEl = d.Elements().FirstOrDefault(e => e.Name.LocalName == "Type");
                return typeEl is not null
                       && ParseUInt(Attr(typeEl, "ProductCode")) == meta.ProductCode
                       && ParseUInt(Attr(typeEl, "RevisionNo")) == meta.Revision;
            }) ?? devices.FirstOrDefault();
            XElement? objectsEl = dev?.Descendants().FirstOrDefault(e => e.Name.LocalName == "Objects");
            if (objectsEl is null)
            {
                return result;
            }

            foreach (XElement obj in objectsEl.Elements().Where(e => e.Name.LocalName == "Object"))
            {
                XElement? info = obj.Elements().FirstOrDefault(e => e.Name.LocalName == "Info");
                var subItems = new List<EsiSubObjectModel>();
                if (info is not null)
                {
                    foreach (XElement si in info.Elements().Where(e => e.Name.LocalName == "SubItem"))
                    {
                        subItems.Add(new EsiSubObjectModel
                        {
                            SubIndex = (byte)Math.Min(255u, ParseUInt(ChildText(si, "SubIndex"))),
                            Name = ChildText(si, "Name"),
                            DataType = ChildText(si, "Type"),
                            BitSize = ParseNullableInt(ChildText(si, "BitSize")),
                            Access = ChildText(si, "Access"),
                            DefaultValue = si.Elements().FirstOrDefault(e => e.Name.LocalName == "DefaultData")?.Value.Trim() ?? ""
                        });
                    }
                }

                result.Add(new EsiObjectModel
                {
                    Index = (ushort)Math.Min(65535u, ParseUInt(ChildText(obj, "Index"))),
                    Name = ChildText(obj, "Name"),
                    DataType = ChildText(obj, "Type"),
                    BitSize = ParseNullableInt(ChildText(obj, "BitSize")),
                    Access = info?.Elements().FirstOrDefault(e => e.Name.LocalName == "Access")?.Value.Trim() ?? "",
                    DefaultValue = info?.Elements().FirstOrDefault(e => e.Name.LocalName == "DefaultData")?.Value.Trim() ?? "",
                    SubItems = subItems
                });
            }
        }
        catch (Exception ex) when (ex is XmlException or IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
        {
            // 对象字典回退解析失败时保持空列表，不影响其余 ESI 信息。
        }

        return result;
    }

    private static string ParseDcModes(XElement dev)
    {
        XElement? dc = dev.Elements().FirstOrDefault(e => e.Name.LocalName == "Dc");
        if (dc is null)
        {
            return "不支持 DC";
        }

        var modes = new List<string>();
        foreach (XElement op in dc.Descendants().Where(e => e.Name.LocalName == "OpMode"))
        {
            string name = op.Elements().FirstOrDefault(e => e.Name.LocalName == "Name")?.Value.Trim() ?? "";
            string desc = op.Elements().FirstOrDefault(e => e.Name.LocalName == "Desc")?.Value.Trim() ?? "";
            string assign = op.Elements().FirstOrDefault(e => e.Name.LocalName == "AssignActivate")?.Value.Trim() ?? "";
            string cycle = op.Elements().FirstOrDefault(e => e.Name.LocalName == "CycleTimeSync0")?.Value.Trim() ?? "";
            string text = string.Join(" · ", new[] { name, desc, assign.Length > 0 ? $"AssignActivate={assign}" : "", cycle.Length > 0 ? $"Sync0={cycle}" : "" }.Where(s => s.Length > 0));
            if (text.Length > 0)
            {
                modes.Add(text);
            }
        }

        return modes.Count > 0 ? string.Join("；", modes.Distinct()) : "支持 DC（未列出 OpMode）";
    }

    private static EsiDeviceModel BuildFromCatalog(IEsiCatalog catalog, DeviceMeta meta, List<string> errors)
    {
        try
        {
            EsiLookupResult result = catalog.LookupAsync(new EsiKey(meta.VendorId, meta.ProductCode, meta.Revision), meta.TypeName)
                .GetAwaiter().GetResult();
            if (result.Status == EsiStatus.Resolved && result.Device is not null)
            {
                EsiDeviceModel device = ConvertDevice(result.Device, meta);
                if (device.Objects.Count == 0)
                {
                    // Dahlke 库对部分旧格式或精简 ESI 的 <Dictionary><Objects> 解析为空，回退到原始 XML 读取对象字典。
                    List<EsiObjectModel> rawObjects = ParseObjectsFromXml(meta);
                    if (rawObjects.Count > 0)
                    {
                        device = ConvertDevice(result.Device, meta, rawObjects);
                    }
                }

                return device;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            errors.Add($"{Path.GetFileName(meta.SourceFile)} / {meta.Name}：{ex.Message}");
        }

        return BuildFallback(meta);
    }

    private static EsiDeviceModel BuildFallback(DeviceMeta meta)
    {
        return new EsiDeviceModel
        {
            VendorId = meta.VendorId,
            ProductCode = meta.ProductCode,
            Revision = meta.Revision,
            VendorName = "",
            Name = meta.Name,
            TypeName = meta.TypeName,
            Group = meta.Group,
            SourceFile = meta.SourceFile,
            DcModes = meta.DcModes
        };
    }

    private static EsiDeviceModel ConvertDevice(EsiDeviceSrc src, DeviceMeta meta, List<EsiObjectModel>? rawObjects = null)
    {
        var objects = new List<EsiObjectModel>();
        if (src.ObjectDictionary?.Objects is { } srcObjects)
        {
            foreach (Dahlke.EtherCAT.Esi.EsiObject so in srcObjects)
            {
                objects.Add(new EsiObjectModel
                {
                    Index = so.Index,
                    Name = so.Name ?? "",
                    DataType = so.DataType ?? "",
                    BitSize = so.BitSize,
                    Access = so.Access?.ToString() ?? so.AccessRaw ?? "",
                    DefaultValue = so.DefaultValue ?? "",
                    SubItems = so.SubItems?.Select(si => new EsiSubObjectModel
                    {
                        SubIndex = si.SubIndex,
                        Name = si.Name ?? "",
                        DataType = si.DataType ?? "",
                        BitSize = si.BitSize,
                        Access = si.Access?.ToString() ?? si.AccessRaw ?? "",
                        DefaultValue = ""
                    }).ToList() ?? []
                });
            }
        }

        if (objects.Count == 0 && rawObjects is { Count: > 0 })
        {
            objects.AddRange(rawObjects);
        }

        var pdos = new List<Core.Models.EsiPdo>();
        if (src.ProcessData?.Pdos is { } srcPdos)
        {
            foreach (Dahlke.EtherCAT.Esi.EsiPdo sp in srcPdos)
            {
                pdos.Add(new Core.Models.EsiPdo
                {
                    Direction = sp.Direction,
                    Index = sp.Index,
                    Name = sp.Name ?? "",
                    SyncManager = sp.SyncManager,
                    Fixed = sp.Fixed,
                    Mandatory = sp.Mandatory,
                    Entries = sp.Entries?.Select(e => new Core.Models.EsiPdoEntry
                    {
                        Index = e.Index,
                        SubIndex = e.SubIndex,
                        BitLength = e.BitLength,
                        Name = e.Name ?? "",
                        DataType = e.DataType ?? ""
                    }).ToList() ?? []
                });
            }
        }

        return new EsiDeviceModel
        {
            VendorId = meta.VendorId,
            ProductCode = meta.ProductCode,
            Revision = meta.Revision,
            VendorName = src.VendorName ?? "",
            Name = meta.Name.Length > 0 ? meta.Name : src.NameEn ?? src.NameDe ?? meta.TypeName,
            TypeName = meta.TypeName,
            Group = meta.Group.Length > 0 ? meta.Group : src.Group ?? "",
            SourceFile = meta.SourceFile,
            DcModes = meta.DcModes,
            Objects = objects,
            Pdos = pdos
        };
    }

    private static string? Attr(XElement el, string name)
    {
        return el.Attributes().FirstOrDefault(a => string.Equals(a.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))?.Value;
    }

    private static uint ParseUInt(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        string t = text.Trim();
        if (t.StartsWith("#x", StringComparison.OrdinalIgnoreCase) || t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            t = t[2..];
            return uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex) ? hex : 0;
        }

        return uint.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint dec)
            ? dec
            : uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint h) ? h : 0;
    }
}

