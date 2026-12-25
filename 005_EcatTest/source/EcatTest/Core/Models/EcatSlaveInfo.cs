using Dahlke.EtherCAT.Esi;

namespace EcatTest.Core.Models;

/// <summary>在线从站信息（UI 绑定用，支持状态刷新）。</summary>
public sealed partial class EcatSlaveInfo : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(StateCode))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(StateName))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(StateText))]
    private ushort _state;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(AlStatusText))]
    private ushort _alStatusCode;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(DcText))]
    private bool _dcActive;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(OutputOffsetText))]
    private int _outputOffset = -1;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(InputOffsetText))]
    private int _inputOffset = -1;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(OutputBytes))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(InputBytes))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IoText))]
    private ushort _outputBits;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(InputBytes))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IoText))]
    private ushort _inputBits;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(IsEsiMatched))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(EsiMatchText))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(EsiTypeName))]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(EsiPdoSummary))]
    private EsiDevice? _esiDevice;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    [CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedFor(nameof(EsiMatchText))]
    private bool _esiExactRevision = true;

    public int Index { get; init; }

    public string Name { get; init; } = "";

    public uint VendorId { get; init; }

    public uint ProductCode { get; init; }

    public uint Revision { get; init; }

    public ushort ConfigAddress { get; init; }

    public ushort AliasAddress { get; init; }

    public bool HasDc { get; init; }

    public uint MbxWriteLength { get; init; }

    public uint MbxReadLength { get; init; }

    public int StateCode => State & 0x0F;

    public string StateName => EcatStateHelper.StateName(StateCode);

    public string StateText => $"{StateName} (0x{StateCode:X})";

    public string VendorIdText => $"0x{VendorId:X8}";

    public string ProductCodeText => $"0x{ProductCode:X8}";

    public string RevisionText => $"0x{Revision:X8}";

    public string ConfigAddressText => $"0x{ConfigAddress:X4}";

    public string AliasAddressText => AliasAddress == 0 ? "0x0000" : $"0x{AliasAddress:X4}";

    public string AlStatusText => AlStatusCode == 0 ? "0x0000 无错误" : $"0x{AlStatusCode:X4} {EcatAlStatusCodes.Describe(AlStatusCode)}";

    public string DcText => !HasDc ? "不支持" : (DcActive ? "支持 / 已激活" : "支持 / 未激活");

    public uint OutputBytes => (uint)Math.Ceiling(OutputBits / 8.0);

    public uint InputBytes => (uint)Math.Ceiling(InputBits / 8.0);

    public string IoText => $"输出 {OutputBytes} B / 输入 {InputBytes} B";

    public string OutputOffsetText => OutputOffset < 0 ? "—" : OutputOffset.ToString();

    public string InputOffsetText => InputOffset < 0 ? "—" : InputOffset.ToString();

    public string NameText => string.IsNullOrWhiteSpace(Name) ? "（未命名从站）" : Name;

    public string DisplayTitle => $"#{Index} · {NameText} · 0x{VendorId:X4}:0x{ProductCode:X4}";

    public string DisplayRow => $"#{Index}  {NameText}  [{StateName}]  0x{VendorId:X4}:0x{ProductCode:X4}";

    public bool IsEsiMatched => EsiDevice is not null;

    public string EsiTypeName => EsiDevice?.Name ?? "—";

    public string EsiPdoSummary => EsiDevice is null
        ? "—"
        : $"RxPDO {EsiDevice.Pdos.Count(p => p.Direction == EsiPdoDirection.Receive)} / TxPDO {EsiDevice.Pdos.Count(p => p.Direction == EsiPdoDirection.Transmit)}";

    public string EsiMatchText
    {
        get
        {
            if (EsiDevice is null)
            {
                return "未匹配";
            }

            string vendor = string.IsNullOrWhiteSpace(EsiDevice.VendorName) ? "" : $" · {EsiDevice.VendorName}";
            return EsiExactRevision
                ? $"{EsiDevice.Name}{vendor}（修订号精确匹配）"
                : $"{EsiDevice.Name}{vendor}（同型号近似匹配，修订号不同）";
        }
    }

    public string DetailText =>
        $"位置 {Index} ｜ 配置地址 {ConfigAddressText} ｜ 别名 {AliasAddressText} ｜ 状态 {StateText} ｜ AL 状态码 {AlStatusText}\n" +
        $"Vendor ID {VendorIdText} ｜ Product Code {ProductCodeText} ｜ Revision {RevisionText} ｜ DC {DcText}\n" +
        $"I/O：{IoText} ｜ SM：输出 {OutputBits} bit / 输入 {InputBits} bit ｜ 邮箱：写 {MbxWriteLength} B / 读 {MbxReadLength} B\n" +
        $"ESI：{EsiMatchText}" + (EsiDevice is null ? "" : $" ｜ {EsiPdoSummary} ｜ 对象字典 {EsiDevice.Objects.Count} 项");
}