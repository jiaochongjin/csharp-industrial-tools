using Tools.Wpf.Common.Updates;

namespace NetPortDebug;

/// <summary>版本更新记录（关于页“更新内容”展示）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } = new[]
    {
        new ChangelogEntry
        {
            Version = "1.0.1.3",
            Date = "2027-01-01",
            Type = "测试版 · Bug 更新",
            IsCurrent = true,
            Items = new[]
            {
                new ChangelogItem { Category = "视觉规范", Text = "按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；预着色环境光同步强调色，保留柔和卡片阴影，不引入装饰性渐变；参数表单、日志与表格维持紧凑布局。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.1.2",
            Date = "2027-01-01",
            Type = "测试版 · Bug 更新",
            IsCurrent = false,
            Items = new[]
            {
                new ChangelogItem { Category = "界面统一版式", Text = "按《项目说明》第 4 章「连接设置 / 参数卡片统一版式（多协议通用）」整改全部 12 个协议页及 Modbus 数据区弹窗：连接设置与读写 / 发送 / 订阅发布 / HTTP 请求 / WALK / 从站配置等参数卡片全部改用显式分组 Grid / StackPanel，取消 WrapPanel 随机折行；连接 / 断开等操作按钮成组相邻、统一右对齐同一行，不再出现单个按钮孤立折行；标签与输入控件同一基线、控件高度 26px、间距统一，默认 1280 窗口与 1920 最大化下均整齐无挤压、无截断。" },
                new ChangelogItem { Category = "空条与占位", Text = "已无内容的状态 / 结果 / 错误 / 提示条一律 Collapsed，不渲染空白圆角条与空标签：修复 FINS 握手信息空条、Modbus 空读取结果条、MC 空读取结果与批量读取空框、S7 / ADS / EtherNet/IP / BACnet / OPC UA / MQTT 空结果与空错误文本；OPC UA 树与监视表、BACnet 设备表、MC 批量列表无数据时显示居中占位文案；Modbus 从站客户端列表空态提示下移不再压住表头。" },
                new ChangelogItem { Category = "页面专项修复", Text = "TwinCAT ADS 重构为「按符号名读写」「按索引组地址读写」两张独立卡片，补全自定义「组号」标签并调整 Group / 组号 / Offset / Size / 类型宽度，连接后设备状态无内容时自动折叠；HTTP / WebSocket 修复 HTTP 响应头 / 响应体 Grid 行错位并给响应体预留最小高度，WebSocket 补齐「发送内容」标签、HEX 与发送按钮右对齐；OPC UA、MQTT、SNMP、S7、EtherNet/IP、Modbus 从站等卡片完成显式分行与按钮右对齐。" },
                new ChangelogItem { Category = "复选框与控件", Text = "重做 CheckBox 主题模板：自绘 16px 圆角方框与白色对勾，修复浅色 / 深色主题下未勾选复选框仅显示一条细竖线、勾选态不清晰的问题；全选框（日志等级筛选、HEX / TLS / 清洁会话 / Retain / JSON 格式化等）在浅色与深色下均清晰可辨。" },
                new ChangelogItem { Category = "侧边栏搜索", Text = "侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字、深色深青蓝底亮青字，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。" },
                new ChangelogItem { Category = "界面复核", Text = "在豆包虚拟桌面实际启动软件并逐页点击 12 个协议页、运行日志、帧抓包、关于及 WebSocket / HTTP 响应 / Modbus 从站弹窗，完成浅色与深色主题、默认窗口与最大化截图复核；运行日志工具栏与筛选行改自适应 Grid，关键字筛选与黄色高亮保持正常。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.1.1",
            Date = "2027-01-01",
            Type = "测试版 · 合规整改",
            IsCurrent = false,
            Items = new[]
            {
                new ChangelogItem { Category = "架构分层", Text = "整改分层边界：新增 Services\\Contracts\\ProtocolServices.cs（IAdsService / IBacnetService / IEtherNetIpService / IFinsService / IHttpService / IWebSocketService / IMcService / IModbusMasterService / IModbusServerService / IMqttService / IOpcUaService / IS7Service / ISnmpService 与 IProtocolServiceFactory），协议 DTO 移入 Services\\Protocols；协议适配器实现 Service 接口由 ProtocolServiceFactory 经 DI 注入各会话宿主，11 个协议 ViewModel 不再引用 Infrastructure.Protocols.* 也不再直接 new 适配器；MainViewModel 仅依赖 IAppSettingsService 与 Core.Models.AppSettings；AppSettingsService / ThemeService 仍由 Infrastructure 内部实现。" },
                new ChangelogItem { Category = "文档", Text = "新增《软件功能说明.html》：覆盖软件定位与技术栈、12 个协议页功能、多实例会话与标签栏、TCP 服务器定向发送、Modbus 数据区弹窗、收发记录语义着色、帧抓包、运行日志、主题与可访问性、关于与联网更新、已知限制与版本记录；Apple 风格卡片页面并适配浅色 / 深色。" },
                new ChangelogItem { Category = "源码分包", Text = "源码分发包按规范调整为 NetPortDebug-源码分发包/NetPortDebug/软件功能说明.html 与 NetPortDebug/source 结构，README 补全包内结构、架构分层说明、日志保留 31 天与构建验证（解压后 dotnet build 0 error）。" },
                new ChangelogItem { Category = "关于与界面", Text = "关于页补充技术栈（.NET 10 · WPF · MVVM · WPF-UI）；当前版本发布日期改为从 ChangelogData 当前版本条目派生避免与更新记录不一致；底部状态栏右侧显示版本号与当前日志条数。" },
                new ChangelogItem { Category = "构建与文档", Text = "移除未使用的 MainViewModel.NavigationRequested 事件订阅，编译 0 error / 0 warning；修正 README 段落粘连并更新目录结构说明。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.1.0",
            Date = "2027-01-01",
            Type = "测试版 · 功能新增",
            IsCurrent = false,
            Items = new[]
            {
                new ChangelogItem { Category = "通用调试", Text = "TCP 服务器会话新增定向发送：发送区提供「发送目标」下拉，默认「广播（全部客户端）」并动态列出全部已连接客户端；选中某客户端后仅该客户端收到数据，其余客户端收不到。" },
                new ChangelogItem { Category = "通用调试", Text = "已连接客户端列表新增「发送目标」标识与「发送数据到该客户端」行内按钮 / 右键菜单；选中列表行与发送目标双向联动、当前定向目标整行高亮；客户端断开时提示并自动回退到广播，下拉选项同步移除。" },
                new ChangelogItem { Category = "通用调试", Text = "收发记录明确区分广播与定向发送：广播记为「广播 N 个客户端」，定向记为「→ 对端地址」；只有目标客户端的发送字节数与最近活动更新。" },
                new ChangelogItem { Category = "收发记录", Text = "收发记录按语义分段着色（深浅主题各一套高对比度 token）：时间戳次级灰、TX 蓝色加粗、RX 绿色加粗、系统事件次级灰、错误红色 ERR、长度琥珀色、HEX 与 ASCII 分别使用独立颜色、目标地址紫色（定向加粗）；数据收发条目采用轻量分段模型，不重建元素、保持列表虚拟化流畅；MQTT 与 WebSocket 消息记录表同步按方向 / 长度 / 内容 / HEX 着色。" },
                new ChangelogItem { Category = "界面滚动", Text = "新增页面级滚轮行为 PageWheelBehavior：鼠标悬停在卡片、表格、多行输入框、收发记录等内层可滚动控件上时先滚内层，到顶 / 底后同一次滚轮交还外层页面，不再吞滚轮；页面加载自动复位到顶部，修复大标题被标签栏 / 滚动区域裁切一半的问题。" },
                new ChangelogItem { Category = "界面滚动", Text = "全局滚动条样式对齐 004_NetScan 等旧软件：14px 常显轨道与高对比滑块、可拖动滑块、点击轨道翻页（PageUp / PageDown）、支持 PageUp / PageDown / Home / End；浅色与深色主题分别使用清晰可见的滑轨 / 滑块配色，Modbus 从站数据弹窗、帧抓包与运行日志长列表滚动正常。" },
                new ChangelogItem { Category = "界面修复", Text = "修复 TCP 服务器客户端列表空态提示「暂无客户端连接」压住表头的问题；修复深色主题下 DataGrid 行（交替行）默认白底导致文字看不清的问题（统一使用主题 DataGridRow 样式与控件模板）。" }
            }
        },
        new ChangelogEntry
        {
            Version = "1.0.0.2",
            Date = "2027-01-01",
            Type = "测试版 · 界面重做",
            IsCurrent = false,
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
