using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Services;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 活跃 IP 探测分两阶段执行：
/// 1) 高并发异步 ICMP Ping（快速发现常规在线设备）；
/// 2) 对 Ping 无响应的地址，用独立工作线程并发调用 Windows SendARP 补充探测（发现禁 ping 设备）。
/// ARP 是同步阻塞调用，无响应地址单次约 3~4 秒，因此单独用固定数量的专用线程并发处理，避免阻塞线程池。
/// </summary>
public sealed class HostScanService : IHostScanService
{
    private const int MaxHostCount = 65534;
    private const int MaxArpWorkers = 256;

    public async Task<IReadOnlyList<ActiveDevice>> ScanAsync(
        NetworkAdapterInfo adapter,
        HostScanOptions options,
        IProgress<HostScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (adapter.UsableHostCount <= 0)
        {
            throw new InvalidOperationException("所选网卡没有可扫描的主机地址");
        }

        if (adapter.UsableHostCount > MaxHostCount)
        {
            throw new InvalidOperationException(
                $"网段过大（{adapter.UsableHostCount:N0} 个地址，仅支持不超过 /16 的网段），请选择掩码更大的网卡或缩小网段");
        }

        int timeoutMs = Math.Clamp(options.PingTimeoutMs, 100, 5000);
        int concurrency = Math.Clamp(options.Concurrency, 1, 512);
        int hostNameTimeoutMs = Math.Clamp(options.HostNameTimeoutMs, 100, 3000);

        IPAddress[] hosts = EnumerateHosts(adapter).ToArray();
        int total = hosts.Length;
        bool arpEnabled = options.UseArpFallback;
        int overallTotal = arpEnabled ? total * 2 : total;

        var pingAlive = new bool[total];
        var latency = new long?[total];
        var macs = new string?[total];
        var devices = new ActiveDevice?[total];

        int pingDone = 0;
        int activeCount = 0;
        long lastReportTicks = Environment.TickCount64;

        void ReportThrottled(Func<HostScanProgress> create, bool force = false)
        {
            long now = Environment.TickCount64;
            long previous = Interlocked.Read(ref lastReportTicks);
            if (!force && now - previous < 80)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref lastReportTicks, now, previous) != previous)
            {
                return;
            }

            progress?.Report(create());
        }

        // ===== 阶段 1：并发 ICMP Ping =====
        var pingOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = concurrency,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(Enumerable.Range(0, total), pingOptions, async (i, token) =>
        {
            (bool alive, long? rtt) = await PingAsync(hosts[i], timeoutMs, token).ConfigureAwait(false);
            if (alive)
            {
                pingAlive[i] = true;
                latency[i] = rtt;
                Interlocked.Increment(ref activeCount);
            }

            int current = Interlocked.Increment(ref pingDone);
            if (current == total)
            {
                ReportThrottled(
                    () => new HostScanProgress(total, overallTotal, "ICMP", total, total, Volatile.Read(ref activeCount), null),
                    force: true);
            }
            else
            {
                ReportThrottled(
                    () => new HostScanProgress(current, overallTotal, "ICMP", current, total, Volatile.Read(ref activeCount), null));
            }
        }).ConfigureAwait(false);

        // ===== 解析 Ping 活跃设备的 MAC 与主机名（并发，边解析边上报） =====
        List<int> pingAliveIndices = new();
        for (int i = 0; i < total; i++)
        {
            if (pingAlive[i])
            {
                pingAliveIndices.Add(i);
            }
        }

        int pingAliveCount = pingAliveIndices.Count;
        if (pingAliveCount > 0)
        {
            ReportThrottled(
                () => new HostScanProgress(total, overallTotal, "RESOLVE", pingAliveCount, pingAliveCount, pingAliveCount, null),
                force: true);

            var resolveOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Min(concurrency, 256),
                CancellationToken = cancellationToken
            };

            await Parallel.ForEachAsync(pingAliveIndices, resolveOptions, async (i, token) =>
            {
                ActiveDevice device = await BuildDeviceAsync(
                    i, hosts[i], adapter, "ICMP", latency[i], macs, options.ResolveHostName, hostNameTimeoutMs, token).ConfigureAwait(false);
                devices[i] = device;
                progress?.Report(new HostScanProgress(total, overallTotal, "RESOLVE", pingAliveCount, pingAliveCount, pingAliveCount, device));
            }).ConfigureAwait(false);
        }

        // ===== 阶段 2：ARP 补充探测（仅处理 Ping 无响应的地址） =====
        if (arpEnabled)
        {
            List<int> arpTargets = new();
            for (int i = 0; i < total; i++)
            {
                if (!pingAlive[i])
                {
                    arpTargets.Add(i);
                }
            }

            int arpTargetCount = arpTargets.Count;
            int pingAliveUnits = total - arpTargetCount;
            int arpOverallBase = total + pingAliveUnits;

            if (arpTargetCount > 0)
            {
                ReportThrottled(
                    () => new HostScanProgress(arpOverallBase, overallTotal, "ARP", 0, arpTargetCount, Volatile.Read(ref activeCount), null),
                    force: true);

                var arpAliveIndices = new ConcurrentBag<int>();
                int arpProcessed = 0;
                int cursor = -1;
                int workerCount = Math.Min(arpTargetCount, Math.Min(MaxArpWorkers, Math.Max(32, concurrency * 2)));
                Task[] workers = new Task[workerCount];

                for (int w = 0; w < workerCount; w++)
                {
                    workers[w] = Task.Factory.StartNew(
                        () =>
                        {
                            while (true)
                            {
                                cancellationToken.ThrowIfCancellationRequested();

                                int position = Interlocked.Increment(ref cursor);
                                if (position >= arpTargetCount)
                                {
                                    break;
                                }

                                int index = arpTargets[position];
                                string? resolvedMac = ArpHelper.ResolveMac(hosts[index]);
                                if (!string.IsNullOrEmpty(resolvedMac))
                                {
                                    macs[index] = resolvedMac;
                                    arpAliveIndices.Add(index);
                                    Interlocked.Increment(ref activeCount);
                                }

                                int processed = Interlocked.Increment(ref arpProcessed);
                                if (processed == arpTargetCount)
                                {
                                    ReportThrottled(
                                        () => new HostScanProgress(arpOverallBase + arpTargetCount, overallTotal, "ARP", arpTargetCount, arpTargetCount, Volatile.Read(ref activeCount), null),
                                        force: true);
                                }
                                else
                                {
                                    ReportThrottled(
                                        () => new HostScanProgress(arpOverallBase + processed, overallTotal, "ARP", processed, arpTargetCount, Volatile.Read(ref activeCount), null));
                                }
                            }
                        },
                        cancellationToken,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default);
                }

                await Task.WhenAll(workers).ConfigureAwait(false);

                // 对 ARP 新发现的禁 ping 设备解析主机名并上报
                if (!arpAliveIndices.IsEmpty)
                {
                    int arpAliveCount = arpAliveIndices.Count;
                    ReportThrottled(
                        () => new HostScanProgress(overallTotal, overallTotal, "RESOLVE", arpAliveCount, arpAliveCount, Volatile.Read(ref activeCount), null),
                        force: true);

                    var resolveOptions = new ParallelOptions
                    {
                        MaxDegreeOfParallelism = Math.Min(concurrency, 128),
                        CancellationToken = cancellationToken
                    };

                    await Parallel.ForEachAsync(arpAliveIndices, resolveOptions, async (i, token) =>
                    {
                        ActiveDevice device = await BuildDeviceAsync(
                            i, hosts[i], adapter, "ARP", null, macs, options.ResolveHostName, hostNameTimeoutMs, token).ConfigureAwait(false);
                        devices[i] = device;
                        progress?.Report(new HostScanProgress(overallTotal, overallTotal, "RESOLVE", arpAliveCount, arpAliveCount, Volatile.Read(ref activeCount), device));
                    }).ConfigureAwait(false);
                }
            }
        }

        progress?.Report(new HostScanProgress(overallTotal, overallTotal, "DONE", total, total, Volatile.Read(ref activeCount), null));

        return devices
            .Where(d => d is not null)
            .Select(d => d!)
            .OrderBy(d => d.AddressValue)
            .ToList();
    }

    private static async Task<ActiveDevice> BuildDeviceAsync(
        int index,
        IPAddress ip,
        NetworkAdapterInfo adapter,
        string method,
        long? latencyMs,
        string?[] macs,
        bool resolveHostName,
        int hostNameTimeoutMs,
        CancellationToken cancellationToken)
    {
        bool isLocal = ip.Equals(adapter.IPv4Address);

        string? mac = macs[index];
        if (string.IsNullOrEmpty(mac))
        {
            mac = await ArpHelper.ResolveMacAsync(ip, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(mac))
            {
                macs[index] = mac;
            }
        }

        if (string.IsNullOrEmpty(mac) && isLocal && adapter.MacAddress != "—")
        {
            mac = adapter.MacAddress;
        }

        string hostName = "—";
        if (resolveHostName)
        {
            hostName = isLocal
                ? Environment.MachineName
                : await HostNameResolver.ResolveAsync(ip, hostNameTimeoutMs, cancellationToken).ConfigureAwait(false);
        }

        return new ActiveDevice
        {
            AddressValue = SubnetCalculator.ToUInt32(ip),
            IPAddress = ip.ToString(),
            MacAddress = string.IsNullOrEmpty(mac) ? "—" : mac,
            HostName = string.IsNullOrWhiteSpace(hostName) ? "—" : hostName,
            LatencyMs = latencyMs,
            DetectionMethod = method,
            IsLocal = isLocal
        };
    }

    private static async Task<(bool Alive, long? Rtt)> PingAsync(IPAddress ip, int timeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            using var ping = new Ping();
            PingReply reply = await ping.SendPingAsync(ip, timeoutMs)
                .WaitAsync(TimeSpan.FromMilliseconds(timeoutMs + 1000), cancellationToken)
                .ConfigureAwait(false);
            if (reply.Status == IPStatus.Success)
            {
                return (true, reply.RoundtripTime);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Ping 超时、ICMP 被防火墙拦截或目标不可达：交给后续 ARP 阶段判断
        }

        return (false, null);
    }

    private static IEnumerable<IPAddress> EnumerateHosts(NetworkAdapterInfo adapter)
    {
        uint start = adapter.PrefixLength >= 31
            ? adapter.NetworkAddressValue
            : adapter.NetworkAddressValue + 1;
        uint end = adapter.PrefixLength >= 31
            ? adapter.BroadcastAddressValue
            : adapter.BroadcastAddressValue - 1;

        for (uint value = start; ; value++)
        {
            yield return SubnetCalculator.FromUInt32(value);
            if (value == end)
            {
                break;
            }
        }
    }
}