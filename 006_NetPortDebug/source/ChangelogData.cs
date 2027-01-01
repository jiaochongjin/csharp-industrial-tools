using Tools.Wpf.Common.Updates;

namespace NetPortDebug;

/// <summary>版本更新记录（关于页“更新内容”展示）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } = new[]
    {
        new ChangelogEntry
        {
            Version = "1.0.0.0",
            Date = "2027-01-01",
            Type = "测试版 · 功能新增",
            IsCurrent = true,
            Items = new[]
            {
                new ChangelogItem { Category = "通用调试", Text = "TCP 客户端/服务器、UDP 收发，十六进制/ASCII 收发与连接生命周期管理。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "客户端（主站）读写线圈/离散输入/保持寄存器/输入寄存器；服务器（从站模拟）寄存器区实时修改。" },
                new ChangelogItem { Category = "PLC 协议", Text = "西门子 S7、欧姆龙 FINS 与 NJ/NX 标签（EtherNet/IP CIP）、三菱 MC 3E/4E、EtherNet/IP、倍福 ADS。" },
                new ChangelogItem { Category = "标准协议", Text = "OPC UA、MQTT、BACnet/IP、SNMP、HTTP/WebSocket 调试。" },
                new ChangelogItem { Category = "公共能力", Text = "统一帧日志抓包页、分级彩色运行日志（落文件、筛选、关键字高亮）、配置持久化与版本更新检查。" }
            }
        }
    };
}
