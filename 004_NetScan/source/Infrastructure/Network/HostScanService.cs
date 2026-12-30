using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Services;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 活跃 IP 探测分两阶段执行：
/// 1) 高并发异步 ICMP Ping（通过 IcmpSendEcho2Ex 绑定所选网卡的源 IPv4，快速发现常规在线设备）；
/// 2) 对 Ping 无响应的地址，用独立工作线程并发调用 Windows SendARP（同样绑定所选网卡源 IPv4）补充探测（发现禁 ping 设备）。
/// ARP 是同步阻塞调用，无响应地址单次约 3~4 秒，因此单独用固定数量的专用线程并发处理，避免阻塞线程池。
/// 每发现一台设备（Ping 应答或 ARP 返回 MAC）立即解析其 MAC/主机名，并当场上报 NewDevice，界面随即显示该行。
/// </summary>
public sealed class HostScanService : IHostScanService
{
    private const int MaxHostCount = 65534;
    private const int MaxArpWorkers = 256;

    public async Task<IReadOnlyList<ActiveDevice>> ScanAsync(
        NetworkAdapterInfo adapter,
        ScanTargetInfo target,
        HostScanOptions options,
        IProgress<HostScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (target.HostCount <= 0)
        {
            throw new InvalidOperationException("目标范围没有可扫描的主机地址");
        }

        if (target.HostCount > MaxHostCount)
        {
            throw new InvalidOperationException(
                $"目标范围过大（{target.HostCount:N0} 个地址，仅支持不超过 /16 的网段），请缩小目标范围");
        }

        int timeoutMs = Math.Clamp(options.PingTimeoutMs, 100, 5000);
        int concurrency = Math.Clamp(options.Concurrency, 1, 512);
        int hostNameTimeoutMs = Math.Clamp(options.HostNameTimeoutMs, 100, 3000);

        IPAddress[] hosts = EnumerateHosts(target).ToArray();
        int total = hosts.Length;
        bool arpEnabled = options.UseArpFallback;
        int overallTotal = arpEnabled ? total * 2 : total;

        var pingAlive = new bool[total];
        var macs = new string?[total];
        var devices = new ActiveDevice?[total];
        IReadOnlyDictionary<string, LocalInterfaceInfo> localInterfaces = LocalInterfaceProvider.GetLocalIPv4Interfaces();
        IPAddress sourceAddress = adapter.IPv4Address;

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

        // ===== 阶段 1：并发 ICMP Ping（绑定所选网卡源 IPv4） =====
        var pingOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = concurrency,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(Enumerable.Range(0, total), pingOptions, async (i, token) =>
        {
            (bool alive, long? rtt) = await PingAsync(sourceAddress, hosts[i], timeoutMs, token).ConfigureAwait(false);
            if (alive)
            {
                pingAlive[i] = true;
            }

            int current = Interlocked.Increment(ref pingDone);
            if (alive)
            {
                // 一旦 Ping 应答立即解析该设备的 MAC/主机名并当场上报，界面发现一台显示一台（不再等整个 Ping 阶段结束）
                ActiveDevice device = await BuildDeviceAsync(
                    i, hosts[i], adapter, localInterfaces, "ICMP", rtt, macs, options.ResolveHostName, hostNameTimeoutMs, token).ConfigureAwait(false);
                devices[i] = device;
                int active = Interlocked.Increment(ref activeCount);
                int shown = Volatile.Read(ref pingDone);
                progress?.Report(new HostScanProgress(shown, overallTotal, "ICMP", shown, total, active, device));
            }
            else
            {
                ReportThrottled(
                    () => new HostScanProgress(current, overallTotal, "ICMP", current, total, Volatile.Read(ref activeCount), null),
                    force: current == total);
            }
        }).ConfigureAwait(false);

        // ===== 阶段 2：ARP 补充探测（仅处理 Ping 无响应的地址） =====
        if (arpEnabled)
        {
            List<int> arpTargets = new();
            for (int i = 0; i < total; i++)
            {
                // ARP 只能解析本机网卡同网段（同一广播域）的地址；跨网段自定义目标只做 Ping 探测
                if (!pingAlive[i] && IsOnLink(adapter, hosts[i]))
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

                int arpProcessed = 0;
                int cursor = -1;
                int workerCount = Math.Min(arpTargetCount, Math.Min(MaxArpWorkers, Math.Max(32, concurrency * 2)));
                Task[] workers = new Task[workerCount];
                ConcurrentBag<Task> arpDeviceTasks = new();

                async Task BuildAndReportArpDeviceAsync(int index)
                {
                    ActiveDevice device = await BuildDeviceAsync(
                            index, hosts[index], adapter, localInterfaces, "ARP", null, macs, options.ResolveHostName, hostNameTimeoutMs, cancellationToken)
                        .ConfigureAwait(false);
                    devices[index] = device;
                    int active = Interlocked.Increment(ref activeCount);
                    int shown = Volatile.Read(ref arpProcessed);
                    progress?.Report(new HostScanProgress(arpOverallBase + shown, overallTotal, "ARP", shown, arpTargetCount, active, device));
                }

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
                                string? resolvedMac = ArpHelper.ResolveMac(hosts[index], sourceAddress);
                                if (!string.IsNullOrEmpty(resolvedMac))
                                {
                                    // 禁 ping 设备一旦 ARP 返回 MAC 即异步解析主机名并当场上报，不阻塞专用 ARP 工作线程。
                                    macs[index] = resolvedMac;
                                    arpDeviceTasks.Add(BuildAndReportArpDeviceAsync(index));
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
                await Task.WhenAll(arpDeviceTasks).ConfigureAwait(false);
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
        IReadOnlyDictionary<string, LocalInterfaceInfo> localInterfaces,
        string method,
        long? latencyMs,
        string?[] macs,
        bool resolveHostName,
        int hostNameTimeoutMs,
        CancellationToken cancellationToken)
    {
        bool isLocal = localInterfaces.TryGetValue(ip.ToString(), out LocalInterfaceInfo? localInterface);
        bool isOnLink = IsOnLink(adapter, ip);
        string localNote = string.Empty;
        if (isLocal && localInterface is not null)
        {
            localNote = ip.Equals(adapter.IPv4Address)
                ? "本机"
                : $"本机（{localInterface.Name}）";
        }

        string? mac = macs[index];
        if (string.IsNullOrEmpty(mac) && isOnLink)
        {
            mac = await ArpHelper.ResolveMacAsync(ip, adapter.IPv4Address, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(mac))
            {
                macs[index] = mac;
            }
        }

        if (string.IsNullOrEmpty(mac) && isLocal && localInterface is not null && localInterface.MacAddress != "—")
        {
            mac = localInterface.MacAddress;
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
            IsLocal = isLocal,
            LocalNote = localNote
        };
    }

    private static async Task<(bool Alive, long? Rtt)> PingAsync(
        IPAddress sourceAddress,
        IPAddress ip,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(
                    () => AdapterPingHelper.Ping(sourceAddress, ip, timeoutMs),
                    cancellationToken)
                .WaitAsync(TimeSpan.FromMilliseconds(timeoutMs + 1000), cancellationToken)
                .ConfigureAwait(false);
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

    private static bool IsOnLink(NetworkAdapterInfo adapter, IPAddress ip)
    {
        uint mask = SubnetCalculator.ToUInt32(adapter.SubnetMask);
        return (SubnetCalculator.ToUInt32(ip) & mask) == adapter.NetworkAddressValue;
    }

    private static IEnumerable<IPAddress> EnumerateHosts(ScanTargetInfo target)
    {
        uint start = target.StartValue;
        uint end = target.EndValue;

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