namespace NetScan.Core.Models;

/// <summary>端口扫描协议。</summary>
public enum PortScanProtocol
{
    Tcp,
    Udp
}

/// <summary>协议下拉选项。</summary>
public sealed record PortProtocolOption(string DisplayName, string ShortName, PortScanProtocol Protocol);