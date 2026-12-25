using System.Runtime.InteropServices;
using System.Text;

namespace EcatTest.Infrastructure.Ecat;

internal static unsafe class SoemNative
{
    private const string Dll = "soem_bridge";

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeSlaveInfo
    {
        public int Index;
        public ushort State;
        public ushort AlStatus;
        public ushort ConfigAddress;
        public ushort AliasAddress;
        public uint VendorId;
        public uint ProductCode;
        public uint Revision;
        public ushort OutputBits;
        public ushort InputBits;
        public uint OutputBytes;
        public uint InputBytes;
        public int OutputOffset;
        public int InputOffset;
        public ushort HasDc;
        public ushort DcActive;
        public uint MbxWriteLength;
        public uint MbxReadLength;
        public fixed byte Name[64];
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePdoInfo
    {
        public int Mapped;
        public int IoSize;
        public int OutputBytes;
        public int InputBytes;
        public int OutputsWkc;
        public int InputsWkc;
        public int ExpectedWkc;
        public int SlaveCount;
        public int HasDcCount;
        public int DcActiveCount;
        public long DcTimeNs;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeFrame
    {
        public int Direction;
        public int Length;
        public long Timestamp;
        public fixed byte Data[1600];
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern IntPtr ecat_bridge_version();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_list_adapters(byte* buffer, int bufferSize);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_open(byte* ifname, byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void ecat_close();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_is_open();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_scan(byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_read_states(byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_get_slave(int index, NativeSlaveInfo* info);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_map_pdo(NativePdoInfo* info, byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_get_pdo_info(NativePdoInfo* info);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_set_state(int slave, int targetState, int timeoutMs, int* actualState, int* alStatus, byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_cycle(byte* outputs, int outputLen, int timeoutUs, byte* inputs, int inputCap, int* inputLen, int* wkc);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_sdo_read(int slave, ushort index, byte subIndex, int timeoutMs, byte* data, int dataCap, int* size, uint* abortCode, byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_sdo_write(int slave, ushort index, byte subIndex, int timeoutMs, byte* data, int size, uint* abortCode, byte* err, int errCap);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void ecat_capture_set_enabled(int enabled);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_capture_is_enabled();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern void ecat_capture_clear();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    internal static extern int ecat_capture_drain(NativeFrame* frames, int maxFrames, int* dropped);

    internal static byte[] Utf8z(string text)
    {
        byte[] raw = Encoding.UTF8.GetBytes(text);
        byte[] result = new byte[raw.Length + 1];
        Buffer.BlockCopy(raw, 0, result, 0, raw.Length);
        return result;
    }

    internal static string DecodeUtf8(byte[] buffer)
    {
        int len = Array.IndexOf(buffer, (byte)0);
        if (len < 0)
        {
            len = buffer.Length;
        }

        return Encoding.UTF8.GetString(buffer, 0, len).Trim();
    }
}