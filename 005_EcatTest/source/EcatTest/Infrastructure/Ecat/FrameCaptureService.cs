using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using EcatTest.Core.Models;
using EcatTest.Core.Parsing;
using EcatTest.Infrastructure.Ecat;
using EcatTest.Services;
using PacketDotNet;
using SharpPcap;
using SharpPcap.LibPcap;

namespace EcatTest.Infrastructure.Ecat;

/// <summary>
/// 报文监控服务：后台定时从原生环形缓冲抓取 TX/RX 帧，解析 EtherCAT 摘要并保留最近 N 条；
/// 监控开关只读原生抓帧钩子，不修改任何报文。
/// </summary>
public sealed class FrameCaptureService : IFrameCaptureService
{
    private const int DrainBatch = 128;
    private readonly object _listLock = new();
    private readonly object _drainLock = new();
    private readonly List<EcatFrameRecord> _retained = [];
    private readonly SoemNative.NativeFrame[] _drainBuffer = new SoemNative.NativeFrame[DrainBatch];
    private readonly long _qpcBase = Stopwatch.GetTimestamp();
    private readonly DateTime _wallBase = DateTime.Now;
    private Timer? _timer;
    private volatile bool _monitoring;
    private int _maxRetained = 5000;
    private long _nextSequence = 1;
    private long _droppedTotal;
    private long _clearVersion;

    public bool IsMonitoring => _monitoring;

    public int MaxRetained
    {
        get => _maxRetained;
        set
        {
            int clamped = Math.Clamp(value, 100, 100000);
            lock (_listLock)
            {
                _maxRetained = clamped;
                TrimNoLock();
            }
        }
    }

    public int RetainedCount
    {
        get
        {
            lock (_listLock)
            {
                return _retained.Count;
            }
        }
    }

    public long DroppedTotal
    {
        get
        {
            lock (_listLock)
            {
                return _droppedTotal;
            }
        }
    }

    public long ClearVersion
    {
        get
        {
            lock (_listLock)
            {
                return _clearVersion;
            }
        }
    }

    public void Start()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = new Timer(_ => DrainTick(), null, 25, 25);
    }

    public void Stop()
    {
        Timer? timer = _timer;
        _timer = null;
        timer?.Dispose();
    }

    public void SetMonitoring(bool enabled)
    {
        if (enabled)
        {
            try
            {
                SoemNative.ecat_capture_set_enabled(1);
                SoemNative.ecat_capture_clear();
            }
            catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
            {
                // 原生库未加载时监控无法工作，由 UI 给出错误提示
            }

            _monitoring = true;
        }
        else
        {
            _monitoring = false;
            try
            {
                SoemNative.ecat_capture_set_enabled(0);
            }
            catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
            {
            }
        }
    }

    public void Clear()
    {
        lock (_listLock)
        {
            _retained.Clear();
            _clearVersion++;
            _droppedTotal = 0;
        }

        try
        {
            SoemNative.ecat_capture_clear();
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
        }
    }

    public IReadOnlyList<EcatFrameRecord> GetAll()
    {
        lock (_listLock)
        {
            return _retained.ToList();
        }
    }

    public FrameCaptureDelta Pull(long afterSequence)
    {
        lock (_listLock)
        {
            var frames = new List<EcatFrameRecord>();
            if (_retained.Count > 0)
            {
                if (afterSequence < _retained[0].Sequence)
                {
                    frames.AddRange(_retained);
                }
                else
                {
                    int lo = 0, hi = _retained.Count;
                    while (lo < hi)
                    {
                        int mid = (lo + hi) / 2;
                        if (_retained[mid].Sequence <= afterSequence)
                        {
                            lo = mid + 1;
                        }
                        else
                        {
                            hi = mid;
                        }
                    }

                    for (int i = lo; i < _retained.Count; i++)
                    {
                        frames.Add(_retained[i]);
                    }
                }
            }

            return new FrameCaptureDelta
            {
                Frames = frames,
                OldestSequence = _retained.Count > 0 ? _retained[0].Sequence : 0,
                LastAssignedSequence = _nextSequence - 1,
                RetainedCount = _retained.Count,
                ClearVersion = _clearVersion,
                DroppedTotal = _droppedTotal
            };
        }
    }

    public int ExportPcap(string filePath, out string error)
    {
        error = "";
        List<EcatFrameRecord> frames;
        lock (_listLock)
        {
            frames = _retained.ToList();
        }

        if (frames.Count == 0)
        {
            error = "当前没有可导出的报文";
            return 0;
        }

        CaptureFileWriterDevice? writer = null;
        try
        {
            writer = new CaptureFileWriterDevice(filePath, FileMode.Create);
            writer.Open(new DeviceConfiguration
            {
                LinkLayerType = LinkLayers.Ethernet,
                Snaplen = 1600
            });

            foreach (EcatFrameRecord frame in frames)
            {
                if (frame.Bytes.Length == 0)
                {
                    continue;
                }

                var raw = new RawCapture(LinkLayers.Ethernet, new PosixTimeval(frame.Timestamp), frame.Bytes, frame.Bytes.Length);
                writer.Write(raw);
            }

            writer.Close();
            return frames.Count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PcapException or ArgumentException or InvalidOperationException)
        {
            error = ex.Message;
            try
            {
                writer?.Close();
            }
            catch (Exception)
            {
                // 关闭失败不覆盖原始错误
            }

            return 0;
        }
    }

    public void Dispose()
    {
        Stop();
        _monitoring = false;
        try
        {
            SoemNative.ecat_capture_set_enabled(0);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
        }
    }

    private void DrainTick()
    {
        if (!_monitoring || !Monitor.TryEnter(_drainLock))
        {
            return;
        }

        try
        {
            while (_monitoring)
            {
                int dropped = 0;
                int count;
                unsafe
                {
                    fixed (SoemNative.NativeFrame* p = _drainBuffer)
                    {
                        count = SoemNative.ecat_capture_drain(p, DrainBatch, &dropped);
                    }
                }

                if (dropped > 0)
                {
                    lock (_listLock)
                    {
                        _droppedTotal += dropped;
                    }
                }

                if (count <= 0)
                {
                    break;
                }

                var parsed = new List<EcatFrameRecord>(count);
                for (int i = 0; i < count; i++)
                {
                    parsed.Add(BuildRecord(_drainBuffer[i]));
                }

                lock (_listLock)
                {
                    _retained.AddRange(parsed);
                    TrimNoLock();
                }

                if (count < DrainBatch)
                {
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException or AccessViolationException)
        {
            _monitoring = false;
        }
        finally
        {
            Monitor.Exit(_drainLock);
        }
    }

    private void TrimNoLock()
    {
        int excess = _retained.Count - _maxRetained;
        if (excess > 0)
        {
            _retained.RemoveRange(0, excess);
        }
    }

    private EcatFrameRecord BuildRecord(SoemNative.NativeFrame raw)
    {
        int length = Math.Clamp(raw.Length, 0, 1600);
        byte[] bytes = new byte[length];
        unsafe
        {
            byte* pdata = raw.Data;
            if (length > 0)
            {
                Marshal.Copy((IntPtr)pdata, bytes, 0, length);
            }
        }

        var (isEthercat, etherType, datagrams) = EthercatFrameParser.Parse(bytes);
        string commandSummary = "—";
        string datagramSummary = "—";
        string wkcSummary = "—";
        string allCommands = "";
        if (isEthercat)
        {
            if (datagrams.Count > 0)
            {
                var distinct = datagrams.Select(d => d.CommandName).Distinct().ToList();
                allCommands = string.Join("+", distinct);
                commandSummary = distinct.Count > 1 ? $"{allCommands} ×{datagrams.Count}" : allCommands;
                datagramSummary = datagrams.Count == 1
                    ? datagrams[0].Summary
                    : $"{datagrams[0].Summary}  … 共 {datagrams.Count} 个数据报";
                wkcSummary = string.Join("/", datagrams.Select(d => d.Wkc));
            }
            else
            {
                commandSummary = "EtherCAT";
                datagramSummary = "无数据报";
                allCommands = "EtherCAT";
            }
        }
        else
        {
            commandSummary = "非 EtherCAT";
            allCommands = "非 EtherCAT";
        }

        long seq;
        lock (_listLock)
        {
            seq = _nextSequence++;
        }

        double ticks = (raw.Timestamp - _qpcBase) * (double)TimeSpan.TicksPerSecond / Stopwatch.Frequency;
        DateTime timestamp;
        try
        {
            timestamp = _wallBase.AddTicks((long)Math.Clamp(ticks, -TimeSpan.TicksPerDay * 365, TimeSpan.TicksPerDay * 365));
        }
        catch (ArgumentOutOfRangeException)
        {
            timestamp = DateTime.Now;
        }

        return new EcatFrameRecord
        {
            Sequence = seq,
            Timestamp = timestamp,
            IsTx = raw.Direction == 0,
            Length = length,
            Bytes = bytes,
            IsEthercat = isEthercat,
            EtherTypeText = etherType,
            SourceMac = EthercatFrameParser.Mac(bytes, 6),
            DestMac = EthercatFrameParser.Mac(bytes, 0),
            Datagrams = datagrams,
            CommandSummary = commandSummary,
            DatagramSummary = datagramSummary,
            WkcSummary = wkcSummary,
            AllCommandsText = allCommands
        };
    }
}