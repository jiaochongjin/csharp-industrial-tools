namespace EcatTest.Core.Models;

/// <summary>报文缓存中的一帧以太网报文（TX=主站发出，RX=主站收到）。</summary>
public sealed class EcatFrameRecord
{
    public long Sequence { get; init; }

    public DateTime Timestamp { get; init; }

    public bool IsTx { get; init; }

    public bool IsRx => !IsTx;

    public int Length { get; init; }

    public byte[] Bytes { get; init; } = Array.Empty<byte>();

    public bool IsEthercat { get; init; }

    public string EtherTypeText { get; init; } = "—";

    public string SourceMac { get; init; } = "—";

    public string DestMac { get; init; } = "—";

    public IReadOnlyList<EcatDatagramInfo> Datagrams { get; init; } = Array.Empty<EcatDatagramInfo>();

    public string CommandSummary { get; init; } = "—";

    public string DatagramSummary { get; init; } = "—";

    public string WkcSummary { get; init; } = "—";

    public string DirectionText => IsTx ? "TX" : "RX";

    public string TimeText => Timestamp.ToString("HH:mm:ss.ffffff");

    public string AllCommandsText { get; init; } = "";
}

/// <summary>EtherCAT 数据报摘要（仅解析展示，不修改报文）。</summary>
public sealed class EcatDatagramInfo
{
    public byte CommandCode { get; init; }

    public string CommandName { get; init; } = "";

    public byte Index { get; init; }

    public uint Address { get; init; }

    public int Length { get; init; }

    public ushort Interrupt { get; init; }

    public ushort Wkc { get; init; }

    public int DataOffset { get; init; }

    public int DataLength { get; init; }

    public bool MoreFlag { get; init; }

    public string Summary => $"{CommandName}  addr=0x{Address:X8}  len={Length}  WKC={Wkc}";
}