using NetScan.Core.Models;

namespace NetScan.Services;

/// <summary>
/// 对指定 IP 的端口进行探测：TCP 为 connect 扫描（仅返回开放端口）；
/// UDP 发送空数据报探测，统计“开放”（收到应答）、“开放或过滤”（超时无应答）与“关闭”（ICMP 端口不可达）数量，
/// 默认结果只包含确认开放端口，可选列出“开放或过滤”端口（受 MaxOpenOrFilteredResults 限制）。
/// </summary>
public interface IPortScanService
{
    Task<PortScanReport> ScanAsync(
        string targetIp,
        IReadOnlyList<int> ports,
        PortScanOptions options,
        IProgress<PortScanProgress>? progress,
        CancellationToken cancellationToken);
}