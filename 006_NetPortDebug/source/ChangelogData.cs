using Tools.Wpf.Common.Updates;

namespace NetPortDebug;

/// <summary>版本更新记录（关于页“更新内容”展示）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } = new[]
    {
        new ChangelogEntry
        {
            Version = "1.0.0.2",
            Date = "2027-01-01",
            Type = "测试版 · 界面重做",
            IsCurrent = true,
                        Items = new[]
            {
                new ChangelogItem { Category = "界面布局", Text = "重做 12 个协议页布局：统一为紧凑折叠卡片（折叠头约 52px、卡片圆角 28、卡片间距 20px、内边距 24px），整页由单一 ScrollViewer 纵向滚动、内容按需占高，去除整页大片空白与拉伸。" },
                new ChangelogItem { Category = "界面布局", Text = "按「渐进披露」修正默认折叠策略：连接设置、发送 / 读写请求、Modbus 从站数据入口、已连接客户端、设备发现 / 属性读写等核心区块默认展开；仅监控表、收发记录、消息记录、HTTP 响应、结果等次要 / 历史区块默认折叠。" },
                new ChangelogItem { Category = "界面布局", Text = "折叠头保持简洁（图标 + 标题 + 状态胶囊 / 计数 + 展开箭头），「清空记录」等操作按钮移入展开内容顶部工具条；连接设置卡片头部重复的状态文字去除，仅保留一处规范状态胶囊（已连接绿 / 未连接灰 / 连接中黄 / 失败红）。" },
                new ChangelogItem { Category = "会话标签栏", Text = "去掉标签栏右侧常显的「＋ 新建会话」大按钮，标签栏改为紧凑轻量的单行；新增 / 重命名 / 删除继续由标签与标签栏空白处右键菜单提供，左侧导航栏右键「新建实例 / 切换实例」保持不变。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "从站数据区（线圈 / 离散输入 / 保持寄存器 / 输入寄存器）改为独立弹窗表格式展示：可调整大小、宽表多行、数据区切换、起始地址与显示行数可调，表内实时刷新并可直接编辑修改回显；每个从站会话拥有独立数据窗口，切换会话或页面时窗口仍保持所属实例。协议页仅保留精简入口与「查看数据区 / 地址值」按钮。" },
                new ChangelogItem { Category = "界面修复", Text = "修复 HTTP / WebSocket 页「HTTP 响应」折叠卡片标题为空的问题；深色 / 浅色主题均使用动态资源 token 对齐其余工具（004_NetScan 等同款 Apple 浅色卡片、内嵌分组、胶囊与按钮样式）。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.0.1",
            Date = "2027-01-01",
            Type = "测试版 · 界面优化",
            IsCurrent = false,
            Items = new[]
            {
                new ChangelogItem { Category = "会话标签栏", Text = "标签栏改为自动换行（WrapPanel），会话增多自动折行，不再单行挤压或横向溢出。" },
                new ChangelogItem { Category = "会话标签栏", Text = "精简标签内容：仅显示实例标识 + 会话名称，不常显关闭 / 删除按钮与重命名输入框；单击标签切换会话。" },
                new ChangelogItem { Category = "会话标签栏", Text = "右键标签弹出菜单：新增（新建该协议会话并切换过去）、重命名（就地编辑，回车/失焦确认、Esc 取消，编辑完即隐藏）、删除（关闭并释放连接，切换到剩余会话）；标签栏空白处右键同样可新增。" },
                new ChangelogItem { Category = "会话标签栏", Text = "至少保留 1 个会话：仅剩 1 个时右键「删除」禁用并提示「至少保留一个会话」，不再自动新建会话；≥2 个时才可关闭/删除。" },
                new ChangelogItem { Category = "多实例", Text = "左侧导航栏右键「新建实例 / 切换实例」保持不变，12 个协议页统一应用新标签栏样式。" },
                new ChangelogItem { Category = "界面布局", Text = "12 个协议页的功能分区统一改为可折叠卡片（Expander）：连接设置、读写 / 发送、服务器客户端列表等关键区块默认展开，监控表、收发 / 消息记录、结果等次要区块默认折叠；点击标题即可展开 / 折叠，整页可滚动，不再平铺挤压。" },
                new ChangelogItem { Category = "通用调试", Text = "TCP 服务器会话新增「已连接客户端」卡片：显示已连接数量与客户端列表（远端 IP:端口、连接时间、接收/发送字节、最近活动），多客户端同时连接实时增删。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "从站会话新增已连接主站客户端数量与列表（对端地址、连接时间，定时轮询刷新）。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "从站会话以表格展示四类数据区（线圈 / 离散输入 / 保持寄存器 / 输入寄存器）：地址（0x / 十进制）、当前值（十进制或 ON/OFF 开关状态 / 0x）、修改值列（回车或失焦生效）；可切换数据区、设置起始地址与显示行数（1–128），主站写入后对应行实时刷新。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "修复主站「写多寄存器（10 功能码）」字节序：逐寄存器交换后下发，避免写入值高低字节颠倒（如 111 被写成 28416）。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.0.0",
            Date = "2027-01-01",
            Type = "测试版 · 功能新增",
            IsCurrent = false,
            Items = new[]
            {
                new ChangelogItem { Category = "通用调试", Text = "TCP 客户端/服务器、UDP 收发，十六进制/ASCII 收发与连接生命周期管理。" },
                new ChangelogItem { Category = "Modbus TCP", Text = "客户端（主站）读写线圈/离散输入/保持寄存器/输入寄存器；服务器（从站模拟）寄存器区实时修改。" },
                new ChangelogItem { Category = "PLC 协议", Text = "西门子 S7、欧姆龙 FINS 与 NJ/NX 标签（EtherNet/IP CIP）、三菱 MC 3E/4E、EtherNet/IP、倍福 ADS。" },
                new ChangelogItem { Category = "标准协议", Text = "OPC UA、MQTT、BACnet/IP、SNMP、HTTP/WebSocket 调试。" },
                new ChangelogItem { Category = "公共能力", Text = "统一帧日志抓包页、分级彩色运行日志（落文件、筛选、关键字高亮）、配置持久化与版本更新检查。" },
                new ChangelogItem { Category = "多实例", Text = "12 个协议页统一支持多实例会话（新建/关闭/切换/重命名）、左侧导航栏右键新建/切换实例、抓包与日志标注实例；修复 Modbus 单寄存器写入字节序。" }
            }
        }
    };
}
