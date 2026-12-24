using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Services;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 基于 .NET TcpClient 的 TCP connect 扫描：对目标 IP 的指定端口发起连接，
/// 能够建立连接即判定为开放；不发送任何应用层数据，不构造原始数据包。
/// </summary>
public sealed class PortScanService : IPortScanService
{
    public async Task<IReadOnlyList<PortScanResult>> ScanAsync(
        string targetIp,
        IReadOnlyList<int> ports,
        PortScanOptions options,
        IProgress<PortScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (!IPAddress.TryParse(targetIp, out IPAddress? target))
        {
            throw new ArgumentException($"无效的目标 IP 地址：{targetIp}", nameof(targetIp));
        }

        List<int> orderedPorts = ports
            .Where(p => p is >= 1 and <= 65535)
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        if (orderedPorts.Count == 0)
        {
            throw new ArgumentException("待扫描端口列表为空", nameof(ports));
        }

        int timeoutMs = Math.Clamp(options.TimeoutMs, 50, 5000);
        int concurrency = Math.Clamp(options.Concurrency, 1, 1024);
        int total = orderedPorts.Count;
        var results = new ConcurrentBag<PortScanResult>();
        int scanned = 0;
        long lastReportTicks = Environment.TickCount64;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = concurrency,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(orderedPorts, parallelOptions, async (port, token) =>
        {
            token.ThrowIfCancellationRequested();

            PortScanResult? open = null;
            try
            {
                using var client = new TcpClient();
                client.NoDelay = true;

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeoutCts.CancelAfter(timeoutMs);

                var stopwatch = Stopwatch.StartNew();
                await client.ConnectAsync(target, port, timeoutCts.Token).ConfigureAwait(false);
                stopwatch.Stop();

                open = new PortScanResult
                {
                    Port = port,
                    Service = PortCatalog.GetServiceName(port),
                    Protocol = "TCP",
                    State = "开放",
                    ConnectMs = stopwatch.ElapsedMilliseconds
                };
                results.Add(open);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // 连接超时、被拒绝、不可达或过滤：均视为非开放端口
            }

            int current = Interlocked.Increment(ref scanned);
            if (open is not null)
            {
                progress?.Report(new PortScanProgress(current, total, results.Count, open));
                Interlocked.Exchange(ref lastReportTicks, Environment.TickCount64);
            }
            else if (current == total || Environment.TickCount64 - Interlocked.Read(ref lastReportTicks) >= 80)
            {
                long previous = Interlocked.Exchange(ref lastReportTicks, Environment.TickCount64);
                if (current == total || Environment.TickCount64 - previous >= 80)
                {
                    progress?.Report(new PortScanProgress(current, total, results.Count, null));
                }
            }
        }).ConfigureAwait(false);

        progress?.Report(new PortScanProgress(total, total, results.Count, null));
        return results.OrderBy(r => r.Port).ToList();
    }
}