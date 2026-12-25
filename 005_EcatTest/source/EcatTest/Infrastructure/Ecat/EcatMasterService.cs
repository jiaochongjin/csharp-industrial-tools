using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using EcatTest.Core.Models;
using EcatTest.Infrastructure.Ecat;
using EcatTest.Services;

namespace EcatTest.Infrastructure.Ecat;

/// <summary>
/// SOEM 1.4.0 主站服务（通过 soem_bridge.dll）。
/// 所有 SOEM 调用由 _soemLock 串行化；周期收发线程与 UI 刷新解耦，UI 通过 GetCycleSnapshot 拉取统计。
/// </summary>
public sealed class EcatMasterService : IEcatMasterService
{
    private const int ErrCap = 1024;
    private readonly object _soemLock = new();
    private readonly object _dataLock = new();
    private readonly object _statsLock = new();
    private readonly bool _nativeAvailable;
    private readonly string _nativeVersion;

    private bool _isOpen;
    private bool _mapped;
    private int _slaveCount;
    private EcatPdoInfo? _lastPdoInfo;
    private byte[] _outputBuffer = Array.Empty<byte>();
    private byte[] _statsInputs = Array.Empty<byte>();
    private byte[] _statsOutputs = Array.Empty<byte>();
    private long _statsCycleCount;
    private long _statsErrorCount;
    private int _statsLastWkc;
    private int _statsExpectedWkc;
    private double _statsMinUs = double.MaxValue;
    private double _statsMaxUs;
    private double _statsSumUs;
    private long _statsTargetUs;
    private string _statsLastError = "";

    private Thread? _cycleThread;
    private volatile bool _stopCycle;
    private bool _cyclicRunning;
    private string _lastMapError = "";

    public EcatMasterService()
    {
        try
        {
            IntPtr ptr = SoemNative.ecat_bridge_version();
            _nativeVersion = Marshal.PtrToStringUTF8(ptr) ?? "soem_bridge";
            _nativeAvailable = true;
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            _nativeVersion = "soem_bridge.dll 未加载：" + ex.Message;
            _nativeAvailable = false;
        }
    }

    public bool IsNativeLoaded => _nativeAvailable;

    public string NativeVersionText => _nativeVersion;

    public bool IsOpen => _isOpen;

    public bool IsCyclicRunning => _cyclicRunning;

    public EcatPdoInfo? CurrentPdoInfo => _lastPdoInfo;

    public IReadOnlyList<EcatAdapterInfo> GetAdapters()
    {
        if (!_nativeAvailable)
        {
            return Array.Empty<EcatAdapterInfo>();
        }

        byte[] buffer = new byte[65536];
        int len;
        unsafe
        {
            fixed (byte* p = buffer)
            {
                len = SoemNative.ecat_list_adapters(p, buffer.Length);
            }
        }

        if (len <= 0)
        {
            return Array.Empty<EcatAdapterInfo>();
        }

        string text = Encoding.UTF8.GetString(buffer, 0, Math.Min(len, buffer.Length - 1));
        var nics = NetworkInterface.GetAllNetworkInterfaces()
            .GroupBy(n => n.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var list = new List<EcatAdapterInfo>();
        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = line.TrimEnd('\r');
            int tab = trimmed.IndexOf('\t');
            string name = tab >= 0 ? trimmed[..tab] : trimmed;
            string desc = tab >= 0 ? trimmed[(tab + 1)..] : "";
            if (name.Length == 0)
            {
                continue;
            }

            string guid = ExtractGuid(name);
            nics.TryGetValue(guid, out NetworkInterface? nic);
            list.Add(BuildAdapterInfo(name, desc, nic));
        }

        return list;
    }

    public EcatScanResult Scan(EcatAdapterInfo adapter)
    {
        if (!_nativeAvailable)
        {
            throw new InvalidOperationException("未找到 soem_bridge.dll（请确认它与 EcatTest.exe 位于同一目录）");
        }

        if (adapter is null || string.IsNullOrWhiteSpace(adapter.Name))
        {
            throw new InvalidOperationException("请先选择网卡");
        }

        if (_cyclicRunning)
        {
            throw new InvalidOperationException("周期收发运行中，请先停止周期再扫描");
        }

        Stopwatch sw = Stopwatch.StartNew();
        lock (_soemLock)
        {
            if (_isOpen)
            {
                SoemNative.ecat_close();
                _isOpen = false;
                _mapped = false;
                _slaveCount = 0;
                _lastPdoInfo = null;
            }

            byte[] nameBytes = SoemNative.Utf8z(adapter.Name);
            byte[] err = new byte[ErrCap];
            int opened;
            unsafe
            {
                fixed (byte* pname = nameBytes)
                fixed (byte* perr = err)
                {
                    opened = SoemNative.ecat_open(pname, perr, err.Length);
                }
            }

            if (opened <= 0)
            {
                string error = SoemNative.DecodeUtf8(err);
                throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "打开网口失败（ecx_init 返回 0）" : error);
            }

            _isOpen = true;
            int count;
            unsafe
            {
                fixed (byte* perr = err)
                {
                    count = SoemNative.ecat_scan(perr, err.Length);
                }
            }

            if (count < 0)
            {
                string error = SoemNative.DecodeUtf8(err);
                SoemNative.ecat_close();
                _isOpen = false;
                throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "扫描从站失败" : error);
            }

            _slaveCount = count;
            EcatPdoInfo? pdo = null;
            string pdoError = "";
            if (count > 0)
            {
                try
                {
                    pdo = MapPdoNoLock(out pdoError);
                }
                catch (Exception ex)
                {
                    pdoError = ex.Message;
                }
            }

            sw.Stop();
            return new EcatScanResult
            {
                SlaveCount = count,
                AdapterName = adapter.FriendlyName,
                AdapterPath = adapter.Name,
                ElapsedMs = sw.Elapsed.TotalMilliseconds,
                PdoInfo = pdo,
                PdoError = pdoError
            };
        }
    }

    public void CloseMaster()
    {
        StopCyclic();
        lock (_soemLock)
        {
            if (_nativeAvailable && _isOpen)
            {
                SoemNative.ecat_close();
            }

            _isOpen = false;
            _mapped = false;
            _slaveCount = 0;
            _lastPdoInfo = null;
            lock (_dataLock)
            {
                _outputBuffer = Array.Empty<byte>();
            }
        }
    }

    public IReadOnlyList<EcatSlaveInfo> ReadSlaves(bool readStates)
    {
        if (!_nativeAvailable)
        {
            return Array.Empty<EcatSlaveInfo>();
        }

        lock (_soemLock)
        {
            if (!_isOpen || _slaveCount <= 0)
            {
                return Array.Empty<EcatSlaveInfo>();
            }

            if (readStates)
            {
                byte[] err = new byte[ErrCap];
                unsafe
                {
                    fixed (byte* perr = err)
                    {
                        SoemNative.ecat_read_states(perr, err.Length);
                    }
                }
            }

            var list = new List<EcatSlaveInfo>(_slaveCount);
            for (int i = 1; i <= _slaveCount; i++)
            {
                SoemNative.NativeSlaveInfo info = default;
                unsafe
                {
                    SoemNative.ecat_get_slave(i, &info);
                }

                if (info.Index != i)
                {
                    continue;
                }

                string name = "";
                unsafe
                {
                    byte* pname = info.Name;
                    int n = 0;
                    while (n < 64 && pname[n] != 0)
                    {
                        n++;
                    }

                    if (n > 0)
                    {
                        name = Encoding.UTF8.GetString(pname, n).Trim();
                    }
                }

                list.Add(new EcatSlaveInfo
                {
                    Index = info.Index,
                    Name = name,
                    VendorId = info.VendorId,
                    ProductCode = info.ProductCode,
                    Revision = info.Revision,
                    ConfigAddress = info.ConfigAddress,
                    AliasAddress = info.AliasAddress,
                    State = (ushort)(info.State & 0x0F),
                    AlStatusCode = info.AlStatus,
                    HasDc = info.HasDc != 0,
                    DcActive = info.DcActive != 0,
                    OutputBits = info.OutputBits,
                    InputBits = info.InputBits,
                    OutputOffset = info.OutputOffset,
                    InputOffset = info.InputOffset,
                    MbxWriteLength = info.MbxWriteLength,
                    MbxReadLength = info.MbxReadLength
                });
            }

            return list;
        }
    }

    public EcatStateChangeResult SetState(int slaveIndex, int targetState, int timeoutMs)
    {
        Stopwatch sw = Stopwatch.StartNew();
        lock (_soemLock)
        {
            if (!_nativeAvailable || !_isOpen)
            {
                return new EcatStateChangeResult { Success = false, Error = "主站尚未打开网口" };
            }

            byte[] err = new byte[ErrCap];
            int actual = 0;
            int al = 0;
            int ok;
            unsafe
            {
                fixed (byte* perr = err)
                {
                    ok = SoemNative.ecat_set_state(slaveIndex, targetState, timeoutMs, &actual, &al, perr, err.Length);
                }
            }

            sw.Stop();
            string error = ok == 1 ? "" : SoemNative.DecodeUtf8(err);
            EcatPdoInfo? pdo = null;
            if (ok == 1)
            {
                pdo = GetPdoInfoNoLock();
                if (pdo is not null)
                {
                    _lastPdoInfo = pdo;
                    _mapped = pdo.Mapped;
                    if (pdo.Mapped)
                    {
                        EnsureBuffersNoLock(pdo);
                    }
                }
            }

            return new EcatStateChangeResult
            {
                Success = ok == 1,
                ActualState = actual,
                AlStatusCode = (ushort)al,
                Error = error,
                ElapsedMs = sw.Elapsed.TotalMilliseconds,
                PdoInfo = pdo
            };
        }
    }

    public SdoResult SdoRead(int slaveIndex, ushort index, byte subIndex, int timeoutMs)
    {
        Stopwatch sw = Stopwatch.StartNew();
        lock (_soemLock)
        {
            if (!_nativeAvailable || !_isOpen)
            {
                return new SdoResult { Success = false, Error = "主站尚未打开网口" };
            }

            byte[] data = new byte[1500];
            byte[] err = new byte[ErrCap];
            int size = 0;
            uint abort = 0;
            int ok;
            unsafe
            {
                fixed (byte* pdata = data)
                fixed (byte* perr = err)
                {
                    ok = SoemNative.ecat_sdo_read(slaveIndex, index, subIndex, timeoutMs, pdata, data.Length, &size, &abort, perr, err.Length);
                }
            }

            sw.Stop();
            byte[] result = new byte[Math.Clamp(size, 0, data.Length)];
            Buffer.BlockCopy(data, 0, result, 0, result.Length);
            return new SdoResult
            {
                Success = ok == 1,
                Data = result,
                Length = result.Length,
                AbortCode = abort,
                Error = ok == 1 ? "" : NormalizeSdoError(SoemNative.DecodeUtf8(err), abort),
                ElapsedMs = sw.Elapsed.TotalMilliseconds
            };
        }
    }

    public SdoResult SdoWrite(int slaveIndex, ushort index, byte subIndex, byte[] data, int timeoutMs)
    {
        Stopwatch sw = Stopwatch.StartNew();
        lock (_soemLock)
        {
            if (!_nativeAvailable || !_isOpen)
            {
                return new SdoResult { Success = false, Error = "主站尚未打开网口" };
            }

            byte[] err = new byte[ErrCap];
            uint abort = 0;
            int ok;
            unsafe
            {
                fixed (byte* pdata = data)
                fixed (byte* perr = err)
                {
                    ok = SoemNative.ecat_sdo_write(slaveIndex, index, subIndex, timeoutMs, pdata, data.Length, &abort, perr, err.Length);
                }
            }

            sw.Stop();
            return new SdoResult
            {
                Success = ok == 1,
                AbortCode = abort,
                Error = ok == 1 ? "" : NormalizeSdoError(SoemNative.DecodeUtf8(err), abort),
                ElapsedMs = sw.Elapsed.TotalMilliseconds
            };
        }
    }

    public CyclicStartResult StartCyclic(long cycleUs)
    {
        if (cycleUs <= 0)
        {
            return new CyclicStartResult { Success = false, Error = "周期必须是大于 0 的整数（单位 µs）" };
        }

        if (!_nativeAvailable)
        {
            return new CyclicStartResult { Success = false, Error = "soem_bridge.dll 未加载" };
        }

        lock (_soemLock)
        {
            if (!_isOpen)
            {
                return new CyclicStartResult { Success = false, Error = "主站尚未打开网口，请先扫描从站" };
            }

            if (_cyclicRunning)
            {
                return new CyclicStartResult { Success = false, Error = "周期收发已在运行" };
            }

            if (!_mapped)
            {
                try
                {
                    MapPdoNoLock(out string mapErr);
                    if (!_mapped)
                    {
                        return new CyclicStartResult { Success = false, Error = mapErr.Length > 0 ? mapErr : "PDO 映射失败" };
                    }
                }
                catch (Exception ex)
                {
                    return new CyclicStartResult { Success = false, Error = "PDO 映射失败：" + ex.Message };
                }
            }

            EcatPdoInfo? pdo = GetPdoInfoNoLock();
            if (pdo is null || !pdo.Mapped)
            {
                return new CyclicStartResult { Success = false, Error = "PDO 尚未映射" };
            }

            _lastPdoInfo = pdo;
            EnsureBuffersNoLock(pdo);

            string warning = "";
            byte[] err = new byte[ErrCap];
            int actual = 0;
            int al = 0;
            int ok;
            unsafe
            {
                fixed (byte* perr = err)
                {
                    ok = SoemNative.ecat_set_state(0, EcatStateHelper.Op, 2000, &actual, &al, perr, err.Length);
                }
            }

            if (ok != 1)
            {
                string errText = SoemNative.DecodeUtf8(err);
                warning = $"切换到 OP 失败：{(errText.Length > 0 ? errText : $"实际状态 0x{actual:X}")}；周期仍继续，WKC 可能异常";
            }

            pdo = GetPdoInfoNoLock() ?? pdo;
            _lastPdoInfo = pdo;

            lock (_statsLock)
            {
                _statsCycleCount = 0;
                _statsErrorCount = 0;
                _statsLastWkc = 0;
                _statsExpectedWkc = pdo.ExpectedWkc;
                _statsMinUs = double.MaxValue;
                _statsMaxUs = 0;
                _statsSumUs = 0;
                _statsTargetUs = cycleUs;
                _statsLastError = "";
                _statsInputs = new byte[pdo.InputBytes];
                _statsOutputs = new byte[pdo.OutputBytes];
            }

            _stopCycle = false;
            _cyclicRunning = true;
            Thread thread = new(() => CycleLoop(cycleUs, pdo))
            {
                IsBackground = true,
                Name = "EcatCyclicThread",
                Priority = ThreadPriority.Highest
            };
            _cycleThread = thread;
            thread.Start();

            return new CyclicStartResult { Success = true, Warning = warning, PdoInfo = pdo };
        }
    }

    public void StopCyclic()
    {
        _stopCycle = true;
        Thread? thread = _cycleThread;
        _cycleThread = null;
        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
        {
            thread.Join(2000);
        }

        _cyclicRunning = false;
        lock (_statsLock)
        {
            // Running 状态由 _cyclicRunning 表达，统计值保留供界面查看
        }
    }

    public void UpdateOutputs(byte[] outputs)
    {
        lock (_dataLock)
        {
            if (_outputBuffer.Length == 0)
            {
                return;
            }

            Array.Clear(_outputBuffer);
            Buffer.BlockCopy(outputs, 0, _outputBuffer, 0, Math.Min(outputs.Length, _outputBuffer.Length));
        }
    }

    public CycleSnapshot GetCycleSnapshot()
    {
        lock (_statsLock)
        {
            double avg = _statsCycleCount > 0 ? _statsSumUs / _statsCycleCount : 0;
            double min = _statsMinUs == double.MaxValue ? 0 : _statsMinUs;
            double jitter = _statsMaxUs > 0 ? _statsMaxUs - min : 0;
            return new CycleSnapshot
            {
                Running = _cyclicRunning,
                CycleCount = _statsCycleCount,
                ErrorCycleCount = _statsErrorCount,
                LastWkc = _statsLastWkc,
                ExpectedWkc = _statsExpectedWkc,
                AvgCycleUs = avg,
                MaxCycleUs = _statsMaxUs,
                MinCycleUs = min,
                JitterUs = jitter,
                TargetCycleUs = _statsTargetUs,
                LastError = _statsLastError,
                Inputs = (byte[])_statsInputs.Clone(),
                Outputs = (byte[])_statsOutputs.Clone(),
                PdoInfo = _lastPdoInfo
            };
        }
    }

    public void Dispose()
    {
        StopCyclic();
        CloseMaster();
    }

    private void CycleLoop(long cycleUs, EcatPdoInfo pdo)
    {
        long freq = Stopwatch.Frequency;
        long periodTicks = Math.Max(1, (long)(cycleUs * (double)freq / 1_000_000.0));
        int timeoutUs = (int)Math.Clamp(cycleUs, 20, 5000);
        int outLen = pdo.OutputBytes;
        int inLen = pdo.InputBytes;
        byte[] outCopy = new byte[outLen];
        byte[] inTemp = new byte[inLen];
        long nextStart = Stopwatch.GetTimestamp();
        long lastStart = 0;
        bool first = true;

        while (!_stopCycle)
        {
            long start = Stopwatch.GetTimestamp();
            int wkc = 0;
            bool callOk;
            lock (_soemLock)
            {
                if (!_isOpen || !_mapped)
                {
                    lock (_statsLock)
                    {
                        _statsLastError = "主站已关闭或 PDO 未映射，周期线程退出";
                        _statsErrorCount++;
                    }

                    break;
                }

                lock (_dataLock)
                {
                    if (_outputBuffer.Length >= outLen)
                    {
                        Buffer.BlockCopy(_outputBuffer, 0, outCopy, 0, outLen);
                    }
                    else
                    {
                        Array.Clear(outCopy);
                    }
                }

                unsafe
                {
                    fixed (byte* pout = outCopy)
                    fixed (byte* pin = inTemp)
                    {
                        int nativeInLen = 0;
                        byte* pOutArg = outCopy.Length > 0 ? pout : null;
                        byte* pInArg = inTemp.Length > 0 ? pin : null;
                        callOk = SoemNative.ecat_cycle(pOutArg, outCopy.Length, timeoutUs, pInArg, inTemp.Length, &nativeInLen, &wkc) == 1;
                    }
                }
            }

            long now = Stopwatch.GetTimestamp();
            double elapsedUs = first ? 0 : (start - lastStart) * 1_000_000.0 / freq;
            lastStart = start;
            first = false;

            lock (_statsLock)
            {
                _statsCycleCount++;
                _statsLastWkc = wkc;
                if (elapsedUs > 0)
                {
                    _statsSumUs += elapsedUs;
                    if (elapsedUs < _statsMinUs)
                    {
                        _statsMinUs = elapsedUs;
                    }

                    if (elapsedUs > _statsMaxUs)
                    {
                        _statsMaxUs = elapsedUs;
                    }
                }

                bool wkcBad = callOk && _statsExpectedWkc > 0 && wkc < _statsExpectedWkc;
                if (!callOk || wkcBad)
                {
                    _statsErrorCount++;
                    _statsLastError = !callOk
                        ? "周期调用失败（主站未打开或未映射）"
                        : $"WKC 不足：{wkc} / 期望 {_statsExpectedWkc}（接收超时或无响应）";
                }

                if (_statsInputs.Length != inTemp.Length)
                {
                    _statsInputs = new byte[inTemp.Length];
                }

                Buffer.BlockCopy(inTemp, 0, _statsInputs, 0, inTemp.Length);
                if (_statsOutputs.Length != outCopy.Length)
                {
                    _statsOutputs = new byte[outCopy.Length];
                }

                Buffer.BlockCopy(outCopy, 0, _statsOutputs, 0, outCopy.Length);
            }

            nextStart += periodTicks;
            now = Stopwatch.GetTimestamp();
            if (nextStart < now)
            {
                nextStart = now;
            }

            while (!_stopCycle)
            {
                now = Stopwatch.GetTimestamp();
                if (now >= nextStart)
                {
                    break;
                }

                double remainingMs = (nextStart - now) * 1000.0 / freq;
                if (remainingMs > 2.0)
                {
                    Thread.Sleep(1);
                }
                else if (remainingMs > 0.15)
                {
                    Thread.Yield();
                }
                else
                {
                    Thread.SpinWait(25);
                }
            }
        }

        _cyclicRunning = false;
    }

    private EcatPdoInfo? MapPdoNoLock(out string error)
    {
        error = "";
        byte[] err = new byte[ErrCap];
        SoemNative.NativePdoInfo info = default;
        int size;
        unsafe
        {
            fixed (byte* perr = err)
            {
                size = SoemNative.ecat_map_pdo(&info, perr, err.Length);
            }
        }

        if (size < 0)
        {
            error = SoemNative.DecodeUtf8(err);
            _mapped = false;
            _lastMapError = error;
            _lastPdoInfo = new EcatPdoInfo { Mapped = false, SlaveCount = _slaveCount };
            return null;
        }

        _mapped = true;
        EcatPdoInfo pdo = ToPdoInfo(info);
        _lastPdoInfo = pdo;
        EnsureBuffersNoLock(pdo);
        return pdo;
    }

    private EcatPdoInfo? GetPdoInfoNoLock()
    {
        SoemNative.NativePdoInfo info = default;
        int ok;
        unsafe
        {
            ok = SoemNative.ecat_get_pdo_info(&info);
        }

        return ok == 1 ? ToPdoInfo(info) : null;
    }

    private static EcatPdoInfo ToPdoInfo(SoemNative.NativePdoInfo info)
    {
        return new EcatPdoInfo
        {
            Mapped = info.Mapped != 0,
            IoSize = info.IoSize,
            OutputBytes = info.OutputBytes,
            InputBytes = info.InputBytes,
            OutputsWkc = info.OutputsWkc,
            InputsWkc = info.InputsWkc,
            ExpectedWkc = info.ExpectedWkc,
            SlaveCount = info.SlaveCount,
            HasDcCount = info.HasDcCount,
            DcActiveCount = info.DcActiveCount,
            DcTimeNs = info.DcTimeNs
        };
    }

    private void EnsureBuffersNoLock(EcatPdoInfo pdo)
    {
        lock (_dataLock)
        {
            if (_outputBuffer.Length != pdo.OutputBytes)
            {
                _outputBuffer = new byte[Math.Max(0, pdo.OutputBytes)];
            }
        }

        lock (_statsLock)
        {
            if (_statsInputs.Length != pdo.InputBytes)
            {
                _statsInputs = new byte[Math.Max(0, pdo.InputBytes)];
            }

            if (_statsOutputs.Length != pdo.OutputBytes)
            {
                _statsOutputs = new byte[Math.Max(0, pdo.OutputBytes)];
            }
        }
    }

    private static string NormalizeSdoError(string error, uint abort)
    {
        if (abort != 0)
        {
            return SdoValueCodec.DescribeAbort(abort);
        }

        return string.IsNullOrWhiteSpace(error) ? "SDO 传输失败（从站无响应或超时）" : error;
    }

    private static string ExtractGuid(string npfName)
    {
        int start = npfName.IndexOf('{');
        int end = npfName.IndexOf('}', start + 1);
        return start >= 0 && end > start ? npfName[start..(end + 1)] : "";
    }

    private static EcatAdapterInfo BuildAdapterInfo(string npfName, string desc, NetworkInterface? nic)
    {
        string friendly = nic?.Name ?? (string.IsNullOrWhiteSpace(desc) ? "未知网口" : desc);
        string typeText;
        bool isPhysical;
        string lower = desc.ToLowerInvariant();
        string friendlyLower = friendly.ToLowerInvariant();
        bool looksBluetooth = lower.Contains("bluetooth") || desc.Contains("蓝牙") || friendlyLower.Contains("bluetooth") || friendly.Contains("蓝牙");
        bool looksVirtual = lower.Contains("vmware") || lower.Contains("virtual") || lower.Contains("hyper-v") || lower.Contains("loopback") || lower.Contains("tap-") || lower.Contains("vpn") || desc.Contains("虚拟")
            || friendlyLower.Contains("vmware") || friendlyLower.Contains("virtual") || friendlyLower.Contains("hyper-v") || friendlyLower.Contains("loopback") || friendlyLower.Contains("vpn") || friendly.Contains("虚拟");
        bool looksWireless = nic?.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
            || lower.Contains("wlan") || lower.Contains("wi-fi") || lower.Contains("wireless") || desc.Contains("无线")
            || friendlyLower.Contains("wlan") || friendlyLower.Contains("wi-fi") || friendlyLower.Contains("wireless") || friendly.Contains("无线");
        if (looksBluetooth)
        {
            typeText = "蓝牙";
            isPhysical = false;
        }
        else if (looksVirtual || nic?.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
        {
            typeText = "虚拟网卡";
            isPhysical = false;
        }
        else if (looksWireless)
        {
            typeText = "无线网卡";
            isPhysical = false;
        }
        else if (nic?.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx
                 || lower.Contains("ethernet") || lower.Contains("gbe") || lower.Contains("pcie gbe"))
        {
            typeText = "以太网卡";
            isPhysical = true;
        }
        else
        {
            typeText = "其他网卡";
            isPhysical = false;
        }

        string linkText = "未知";
        if (nic is not null)
        {
            linkText = nic.OperationalStatus switch
            {
                OperationalStatus.Up => "已连接",
                OperationalStatus.Down => "未连接",
                OperationalStatus.Dormant => "休眠",
                OperationalStatus.LowerLayerDown => "链路断开",
                OperationalStatus.NotPresent => "未插入",
                OperationalStatus.Testing => "测试中",
                _ => nic.OperationalStatus.ToString()
            };
        }

        string mac = "—";
        if (nic is not null)
        {
            byte[] bytes = nic.GetPhysicalAddress().GetAddressBytes();
            if (bytes.Length == 6)
            {
                mac = string.Join(":", bytes.Select(b => b.ToString("X2")));
            }
        }

        return new EcatAdapterInfo
        {
            Name = npfName,
            Description = desc,
            FriendlyName = friendly,
            GuidText = ExtractGuid(npfName),
            TypeText = typeText,
            IsPhysical = isPhysical,
            LinkStateText = linkText,
            MacAddress = mac
        };
    }
}