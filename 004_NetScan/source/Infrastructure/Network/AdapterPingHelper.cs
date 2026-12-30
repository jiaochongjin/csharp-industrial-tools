using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 使用 Windows 自带 iphlpapi!IcmpSendEcho2Ex 发送 ICMP Echo，并把源地址固定为所选网卡的 IPv4。
/// 这样多网卡处于同一网段时，Ping 也会从所选网卡发出，而不是由系统按默认路由挑选网卡。
/// </summary>
internal static class AdapterPingHelper
{
    private const uint IpSuccess = 0;
    private const int RequestDataSize = 32;
    private const int ReplyBufferSize = 256;

    [StructLayout(LayoutKind.Sequential)]
    private struct IcmpEchoReply
    {
        public uint Address;
        public uint Status;
        public uint RoundTripTime;
        public ushort DataSize;
        public ushort Reserved;
        public IntPtr Data;
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr IcmpCreateFile();

    [DllImport("iphlpapi.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IcmpCloseHandle(IntPtr icmpHandle);

    [DllImport("iphlpapi.dll", ExactSpelling = true, SetLastError = true)]
    private static extern uint IcmpSendEcho2Ex(
        IntPtr icmpHandle,
        IntPtr Event,
        IntPtr ApcRoutine,
        IntPtr ApcContext,
        uint SourceAddress,
        uint DestinationAddress,
        byte[] RequestData,
        ushort RequestSize,
        IntPtr RequestOptions,
        IntPtr ReplyBuffer,
        uint ReplySize,
        uint Timeout);

    public static (bool Alive, long? RttMs) Ping(IPAddress sourceAddress, IPAddress destinationAddress, int timeoutMs)
    {
        if (sourceAddress.AddressFamily != AddressFamily.InterNetwork
            || destinationAddress.AddressFamily != AddressFamily.InterNetwork)
        {
            return (false, null);
        }

        IntPtr handle = IcmpCreateFile();
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            return (false, null);
        }

        IntPtr replyBuffer = IntPtr.Zero;
        try
        {
            replyBuffer = Marshal.AllocHGlobal(ReplyBufferSize);
            byte[] requestData = new byte[RequestDataSize];

            // IPAddr 为网络字节序；按内存小端布局转成 uint 传给 Windows API
            uint source = BitConverter.ToUInt32(sourceAddress.GetAddressBytes(), 0);
            uint destination = BitConverter.ToUInt32(destinationAddress.GetAddressBytes(), 0);

            uint replyCount = IcmpSendEcho2Ex(
                handle,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                source,
                destination,
                requestData,
                (ushort)requestData.Length,
                IntPtr.Zero,
                replyBuffer,
                (uint)ReplyBufferSize,
                (uint)Math.Clamp(timeoutMs, 50, 60000));

            if (replyCount == 0)
            {
                return (false, null);
            }

            IcmpEchoReply reply = Marshal.PtrToStructure<IcmpEchoReply>(replyBuffer);
            if (reply.Status != IpSuccess)
            {
                return (false, null);
            }

            return (true, reply.RoundTripTime);
        }
        catch
        {
            return (false, null);
        }
        finally
        {
            if (replyBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(replyBuffer);
            }

            if (handle != IntPtr.Zero && handle != new IntPtr(-1))
            {
                IcmpCloseHandle(handle);
            }
        }
    }
}