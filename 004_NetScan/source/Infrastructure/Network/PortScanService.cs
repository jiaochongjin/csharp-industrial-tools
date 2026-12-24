using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using NetScan.Core.Models;
using NetScan.Core.Network;
using NetScan.Services;

namespace NetScan.Infrastructure.Network;

/// <summary>
/// 端口扫描服务：
/// TCP 使用 .NET TcpClient connect 扫描，能建立连接即判定为开放；
/// UDP 使用 Socket 发送空数据报探测：收到 UDP 应答判定为开放，收到 ICMP 端口不可达（ConnectionReset）判定为关闭，
/// 超时无应答判定为“开放或过滤”。不构造原始数据包，不发送应用层数据。
/// </summary>
public sealed class PortScanService : IPortScanService
{
    public async Task<PortScanReport> ScanAsync(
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

        PortScanProtocol protocol = options.Protocol;
        int timeoutMs = Math.Clamp(options.TimeoutMs, 50, 5000);
        int concurrency = Math.Clamp(options.Concurrency, 1, 1024);
        int maxFilteredResults = Math.Clamp(options.MaxOpenOrFilteredResults, 0, 10000);
        int total = orderedPorts.Count;
        var results = new ConcurrentBag<PortScanResult>();
        int scanned = 0;
        int confirmedOpen = 0;
        int filteredCount = 0;
        int closedCount = 0;
        int shownFiltered = 0;
        long lastReportTicks = Environment.TickCount64;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = concurrency,
            CancellationToken = cancellationToken
        };

        await Parallel.ForEachAsync(orderedPorts, parallelOptions, async (port, token) =>
        {
            token.ThrowIfCancellationRequested();

            PortScanResult? result = protocol == PortScanProtocol.Udp
                ? await ProbeUdpAsync(target, port, timeoutMs, token).ConfigureAwait(false)
                : await ProbeTcpAsync(target, port, timeoutMs, token).ConfigureAwait(false);

            PortScanResult? newlyOpened = null;
            if (result is not null && result.State == "开放")
            {
                results.Add(result);
                Interlocked.Increment(ref confirmedOpen);
                newlyOpened = result;
            }
            else if (result is not null)
            {
                // UDP 超时无应答：开放或过滤；默认只统计，勾选后按上限加入结果列表
                Interlocked.Increment(ref filteredCount);
                if (options.ShowOpenOrFiltered && maxFilteredResults > 0)
                {
                    int slot = Interlocked.Increment(ref shownFiltered);
                    if (slot <= maxFilteredResults)
                    {
                        results.Add(result);
                    }
                }
            }
            else if (protocol == PortScanProtocol.Udp)
            {
                // UDP 收到 ICMP 端口不可达（关闭）
                Interlocked.Increment(ref closedCount);
            }

            int current = Interlocked.Increment(ref scanned);
            if (newlyOpened is not null)
            {
                progress?.Report(new PortScanProgress(current, total, Volatile.Read(ref confirmedOpen), Volatile.Read(ref filteredCount), newlyOpened));
                Interlocked.Exchange(ref lastReportTicks, Environment.TickCount64);
            }
            else if (current == total || Environment.TickCount64 - Interlocked.Read(ref lastReportTicks) >= 80)
            {
                long previous = Interlocked.Exchange(ref lastReportTicks, Environment.TickCount64);
                if (current == total || Environment.TickCount64 - previous >= 80)
                {
                    progress?.Report(new PortScanProgress(current, total, Volatile.Read(ref confirmedOpen), Volatile.Read(ref filteredCount), null));
                }
            }
        }).ConfigureAwait(false);

        int finalOpen = Volatile.Read(ref confirmedOpen);
        int finalFiltered = Volatile.Read(ref filteredCount);
        int finalClosed = Volatile.Read(ref closedCount);
        progress?.Report(new PortScanProgress(total, total, finalOpen, finalFiltered, null));

        List<PortScanResult> orderedResults = results
            .OrderByDescending(r => r.State == "开放")
            .ThenBy(r => r.Port)
            .ToList();
        return new PortScanReport(orderedResults, total, finalOpen, finalFiltered, protocol == PortScanProtocol.Udp ? finalClosed : 0);
    }

    private static async Task<PortScanResult?> ProbeTcpAsync(IPAddress target, int port, int timeoutMs, CancellationToken token)
    {
        try
        {
            using var client = new TcpClient();
            client.NoDelay = true;

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(timeoutMs);

            var stopwatch = Stopwatch.StartNew();
            await client.ConnectAsync(target, port, timeoutCts.Token).ConfigureAwait(false);
            stopwatch.Stop();

            return new PortScanResult
            {
                Port = port,
                Service = PortCatalog.GetServiceName(port),
                Protocol = "TCP",
                State = "开放",
                Description = $"TCP {port} 可建立连接",
                ConnectMs = stopwatch.ElapsedMilliseconds
            };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // 连接超时、被拒绝、不可达或过滤：均视为非开放端口
            return null;
        }
    }

    private static async Task<PortScanResult?> ProbeUdpAsync(IPAddress target, int port, int timeoutMs, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var socket = new Socket(target.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(target, port);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeoutCts.CancelAfter(timeoutMs);

            // 发送空 UDP 数据报，不携带任何应用层数据
            await socket.SendAsync(ReadOnlyMemory<byte>.Empty, SocketFlags.None, timeoutCts.Token).ConfigureAwait(false);

            byte[] buffer = new byte[512];
            int received = await socket.ReceiveAsync(buffer.AsMemory(), SocketFlags.None, timeoutCts.Token).ConfigureAwait(false);
            stopwatch.Stop();

            return new PortScanResult
            {
                Port = port,
                Service = PortCatalog.GetServiceName(port),
                Protocol = "UDP",
                State = "开放",
                Description = received > 0 ? "收到 UDP 应答报文" : "收到 UDP 应答（空报文）",
                ConnectMs = stopwatch.ElapsedMilliseconds
            };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            // 响应超时无应答：无法区分开放还是被防火墙过滤
            stopwatch.Stop();
            return CreateUdpOpenOrFiltered(port, timeoutMs);
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionRefused)
        {
            // Windows 在收到 ICMP 端口不可达时返回 WSAECONNRESET：端口关闭，不列入结果
            return null;
        }
        catch (SocketException)
        {
            // 其他套接字错误按无有效应答处理
            stopwatch.Stop();
            return CreateUdpOpenOrFiltered(port, timeoutMs);
        }
        catch
        {
            return null;
        }
    }

    private static PortScanResult CreateUdpOpenOrFiltered(int port, long elapsedMs) => new()
    {
        Port = port,
        Service = PortCatalog.GetServiceName(port),
        Protocol = "UDP",
        State = "开放或过滤",
        Description = "无应答，可能开放或被防火墙过滤",
        ConnectMs = elapsedMs
    };
}