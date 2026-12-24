using NetScan.Core.Models;

namespace NetScan.Services;

/// <summary>枚举本机可用的 IPv4 网络适配器并计算网段信息。</summary>
public interface INetworkAdapterService
{
    IReadOnlyList<NetworkAdapterInfo> GetAdapters();
}