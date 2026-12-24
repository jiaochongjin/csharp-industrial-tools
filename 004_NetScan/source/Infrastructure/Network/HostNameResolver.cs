using System.Net;

namespace NetScan.Infrastructure.Network;

/// <summary>反向 DNS 解析主机名，带超时保护，失败返回 “—”。</summary>
internal static class HostNameResolver
{
    public static async Task<string> ResolveAsync(IPAddress ip, int timeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            Task<IPHostEntry> task = Dns.GetHostEntryAsync(ip);
            IPHostEntry entry = await task
                .WaitAsync(TimeSpan.FromMilliseconds(Math.Clamp(timeoutMs, 200, 3000)), cancellationToken)
                .ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(entry.HostName) || entry.HostName == ip.ToString()
                ? "—"
                : entry.HostName;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return "—";
        }
    }
}