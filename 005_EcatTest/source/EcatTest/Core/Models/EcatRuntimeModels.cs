namespace EcatTest.Core.Models;

/// <summary>PDO 映射摘要（来自 SOEM ecx_config_map_group）。</summary>
public sealed class EcatPdoInfo
{
    public bool Mapped { get; init; }

    public int IoSize { get; init; }

    public int OutputBytes { get; init; }

    public int InputBytes { get; init; }

    public int OutputsWkc { get; init; }

    public int InputsWkc { get; init; }

    public int ExpectedWkc { get; init; }

    public int SlaveCount { get; init; }

    public int HasDcCount { get; init; }

    public int DcActiveCount { get; init; }

    public long DcTimeNs { get; init; }

    public string SummaryText => Mapped
        ? $"输入 {InputBytes} B / 输出 {OutputBytes} B / 总 IO {IoSize} B ｜ OutputsWKC {OutputsWkc} / InputsWKC {InputsWkc} / 预期 WKC {ExpectedWkc} ｜ 从站 {SlaveCount} ｜ DC 支持 {HasDcCount}（激活 {DcActiveCount}）"
        : "尚未映射 PDO（请先在“适配器与扫描”页扫描从站）";
}

/// <summary>周期收发的瞬时快照（UI 约 100 ms 拉取一次）。</summary>
public sealed class CycleSnapshot
{
    public bool Running { get; init; }

    public long CycleCount { get; init; }

    public long ErrorCycleCount { get; init; }

    public int LastWkc { get; init; }

    public int ExpectedWkc { get; init; }

    public double AvgCycleUs { get; init; }

    public double MaxCycleUs { get; init; }

    public double MinCycleUs { get; init; }

    public double JitterUs { get; init; }

    public long TargetCycleUs { get; init; }

    public string LastError { get; init; } = "";

    public byte[] Inputs { get; init; } = Array.Empty<byte>();

    public byte[] Outputs { get; init; } = Array.Empty<byte>();

    public EcatPdoInfo? PdoInfo { get; init; }
}

public sealed class EcatStateChangeResult
{
    public bool Success { get; init; }

    public int ActualState { get; init; }

    public ushort AlStatusCode { get; init; }

    public string Error { get; init; } = "";

    public double ElapsedMs { get; init; }

    public EcatPdoInfo? PdoInfo { get; init; }
}

public sealed class SdoResult
{
    public bool Success { get; init; }

    public byte[] Data { get; init; } = Array.Empty<byte>();

    public int Length { get; init; }

    public uint AbortCode { get; init; }

    public string Error { get; init; } = "";

    public double ElapsedMs { get; init; }
}

public sealed class EcatScanResult
{
    public int SlaveCount { get; init; }

    public string AdapterName { get; init; } = "";

    public string AdapterPath { get; init; } = "";

    public double ElapsedMs { get; init; }

    public EcatPdoInfo? PdoInfo { get; init; }

    public string PdoError { get; init; } = "";
}

public sealed class CyclicStartResult
{
    public bool Success { get; init; }

    public string Error { get; init; } = "";

    public string Warning { get; init; } = "";

    public EcatPdoInfo? PdoInfo { get; init; }
}

public sealed class FrameCaptureDelta
{
    public IReadOnlyList<EcatFrameRecord> Frames { get; init; } = Array.Empty<EcatFrameRecord>();

    public long OldestSequence { get; init; }

    public long LastAssignedSequence { get; init; }

    public int RetainedCount { get; init; }

    public long ClearVersion { get; init; }

    public long DroppedTotal { get; init; }
}