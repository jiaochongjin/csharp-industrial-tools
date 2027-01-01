# NetPortDebug 网口调试工具 · 源码分发包

- 版本：v1.0.1.3
- 发布日期：2027-01-01
- 本次更新（v1.0.1.3，测试版 · Bug 更新）：按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；环境光同步强调色，保留柔和卡片阴影；参数表单、日志与表格维持紧凑布局。
- 状态：**测试版本**（Debug / Release 编译 0 error / 0 warning，已完成 125 项无界面自测与豆包虚拟桌面逐页界面复核，各协议实机联调尚未完成；测试版标记见发布说明）
- 上一版更新（v1.0.1.2，测试版 · Bug 更新）：按《项目说明》第 4 章「连接设置 / 参数卡片统一版式（多协议通用）」统一整改 12 个协议页与 Modbus 从站数据区弹窗——连接设置及读写 / 发送 / 订阅发布 / HTTP 请求 / WALK / 从站配置等参数卡片全部改为显式分组 Grid / StackPanel（不再由 WrapPanel 随机折行），连接 / 断开等按钮成组相邻、右对齐同一行，标签与控件同一基线、高 26px、间距统一，默认 1280 与最大化 1920 窗口均整齐无挤压；无内容的状态 / 结果 / 错误 / 提示条一律 Collapsed（修复 FINS 握手空条、Modbus 空结果条、MC / S7 / ADS / EtherNet/IP / BACnet / OPC UA / MQTT 空结果与空错误占位，Modbus 从站客户端空态提示不再压住表头）；ADS 重构为符号名 / 索引组两张独立卡片并补「组号」标签；修复 HTTP 响应头 / 响应体行错位并预留响应体高度，补齐 WebSocket「发送内容」标签与按钮右对齐；重做 CheckBox 主题模板（16px 圆角方框 + 白色对勾，修复未勾选仅显细竖线的问题）；保留侧边栏搜索青蓝高亮规则。
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 界面库：WPF-UI 4.3.0　MVVM：CommunityToolkit.Mvvm 8.4.2　依赖注入：Microsoft.Extensions.DependencyInjection 11.0.1　日志：公共库 `Tools.Wpf.Common`（Serilog 4.4.2）
- 协议库：FluentModbus 5.3.2（Modbus TCP 主站/从站）、S7netplus 0.20.0（西门子 S7）、POmronFinsTCP.Net 3.4.1（欧姆龙 FINS）、McpX 0.13.0（三菱 MC）、OPCFoundation.NetStandard.Opc.Ua.Client 1.5.378.156（OPC UA）、MQTTnet 5.2.0.1603（MQTT）、libplctag 1.6.0（EtherNet/IP CIP，含欧姆龙 NJ/NX）、Beckhoff.TwinCAT.Ads 8.0.123（TwinCAT ADS）、BACnet 4.0.0（BACnet/IP）、Lextm.SharpSnmpLib 13.0.0（SNMP）；HTTP / WebSocket 使用 .NET 内置 `HttpClient` / `ClientWebSocket`

## 一、功能概览

| 页面 | 主要能力 |
| --- | --- |
| 通用 TCP/UDP | TCP 客户端 / TCP 服务器 / UDP 收发，HEX 或文本发送与收发记录；TCP 服务器支持向单个已连接客户端定向发送或广播，客户端列表实时显示发送目标并支持行内 / 右键快捷定向发送；收发记录按时间 / TX·RX / 目标 / 长度 / HEX / ASCII 分段着色 |
| Modbus TCP | 主站读写 01/02/03/04/05/06/0F/10 功能码，0 基与 PLC 基地址切换，Bool/整型/浮点/字符串 + 4 种字节序，监控表周期轮询；内置从站模拟（监听端口、四区容量、测试值、访问统计），从站数据区（线圈 / 离散输入 / 保持寄存器 / 输入寄存器）通过「查看数据区 / 地址值」按钮打开独立弹窗表格实时查看与编辑（每实例独立窗口） |
| 西门子 S7 | S7-200/300/400/1200/1500，Rack/Slot，DB/M/I/Q/V/T/C 地址（DB1.DBD0、MW10、M0.0 等），Bool/Byte/Word/DWord/Int/DInt/Real/String 读写与监控表 |
| 欧姆龙 FINS | FINS/TCP（端口 9600），CIO/W/H/A/D 区，字/位/整型/浮点/字符串/Hex 读写，握手节点号显示，监控表 |
| 三菱 MC | 3E/4E 帧、TCP/UDP、Binary/ASCII，X/Y/M/L/F/V/B/D/W/T/C/ST 等设备，单点/批量读写、监控表，RUN/STOP/PAUSE/复位（二次确认） |
| OPC UA | 端点发现、安全策略/模式/匿名或用户名认证、自动生成/使用 `config\pki\` 证书，地址空间懒加载浏览，节点读写，订阅监视 |
| MQTT | 3.1.1 / 5.0、TLS（可忽略证书校验）、用户名密码、Clean Start、订阅/取消订阅（连接后自动重放）、发布（QoS/Retain/HEX）、消息记录过滤与暂停 |
| EtherNet/IP | Allen-Bradley ControlLogix / CompactLogix 与欧姆龙 NJ/NX（`Protocol.ab_eip` + `PlcType.Omron`）CIP 标签读写、AB `@tags` 标签列表、监控表 |
| TwinCAT ADS | 目标/源 AMS NetId 与端口（851），Ads 状态读取，按符号名读写（自动解析类型/长度），按 Group/Offset/Size 地址读写，监控表 |
| BACnet/IP | 选择本地网卡与 UDP 端口（47808），Who-Is 设备发现，Analog/Binary/MultiState/Device 等对象属性读（ReadProperty）与写（WriteProperty） |
| SNMP | v1/v2c，GET（最多 10 个 OID）、WALK（上限 1000 条，可取消），常用系统 OID 预设，结果表 |
| HTTP / WebSocket | HTTP GET/POST/PUT/DELETE/PATCH（Headers 多行、Body、超时、取消、JSON 格式化）；WebSocket 连接/断开、文本或 HEX 二进制收发与消息记录 |
| 帧抓包 | 各协议上报的 TX/RX 真实报文与信息统一查看（支持抓包开关、清空） |
| 运行日志 | 分级日志（DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红）、关键字与级别筛选、另设日志目录 |
| 关于 | 版本号与更新记录、应用更新（公共库 `Tools.Wpf.Common` 提供，GitHub Releases，资产 `NetPortDebug.exe`） |

统一约定：

- **多实例会话**：全部 12 个通讯协议页（Modbus TCP、S7、FINS、NJ/NX 标签 / EtherNet/IP、三菱 MC、OPC UA、MQTT、TwinCAT ADS、BACnet/IP、SNMP、HTTP/WebSocket、通用 TCP/UDP）统一为“会话标签栏 + 会话内容”结构：页内通过标签 / 标签栏空白处右键「新增」新建多个调试会话（默认保留 1 个，不再显示「＋ 新建会话」大按钮）；每个会话拥有独立连接参数、连接状态、收发记录与实例标识（如 G1/G2、M1/M2、S7 1、HTTP 1）；协议 ViewModel 不再注册为 DI 单例，由页面会话宿主按会话创建；协议适配器由 DI 注入的 `IProtocolServiceFactory` 经 `Services\Contracts` 的 `I*Service` 接口传入 ViewModel；抓包与日志标注所属实例。
- **会话标签栏（v1.0.0.2 改版）**：标签自动换行（WrapPanel），会话较多时自动折行，不挤在一起或横向溢出；每个标签只显示“实例标识 + 会话名称”，不常显关闭 / 删除按钮，点击标签切换会话；右键标签弹出上下文菜单——「新增」（新建一个该协议会话并切换过去，标签栏空白处右键同样可新增）、「重命名」（就地编辑，回车/失焦确认、Esc 取消，编辑完即隐藏输入框）、「删除」（关闭并释放该会话连接，存在 ≥2 个会话时可用，删除当前会话后直接切换到剩余会话）。**始终至少保留当前这一个会话**：仅剩 1 个会话时右键「删除」禁用并提示「至少保留一个会话」，不会自动新建会话。
- **左侧导航栏右键菜单**：在左侧导航栏对任意协议项右键 →「新建实例」即为该协议创建一个新的通讯实例并进入该实例（同一协议可重复新建）；右键 →「切换实例」列出该协议已创建的全部实例（● 为当前激活），点击即跳转到该协议并选中对应实例；新建/关闭实例自动断开并释放该实例资源；实例列表与激活状态由宿主（单例）持有，跨页面切换保留。
- **服务器实例客户端可见**：通用 TCP 服务器会话在页面上显示“已连接客户端”卡片——已连接数量 + 客户端列表（远端 IP:端口、连接时间、接收/发送字节数、最近活动，实时增删，多客户端同时连接逐一列出）；Modbus TCP 从站会话显示已连接主站客户端数量与列表（对端地址、连接时间，定时轮询 `ModbusTcpServer` 连接状态并对端地址跟踪）。其余 10 个协议页为客户端型，无服务器/监听模式。
- **Modbus 从站四类数据区表格**：从站页可切换 线圈（Coils）/ 离散输入（Discrete Inputs）/ 保持寄存器（Holding Registers）/ 输入寄存器（Input Registers），按“起始地址 + 显示行数（1–128，默认 0 起 32 行）”以表格逐行展示：地址（0x 如 0x0000 / 十进制）、当前值（十进制或 ON/OFF 开关状态，另附 0x 十六进制列）、修改值列（寄存器支持十进制或 0x 十六进制；位区支持 ON/OFF、1/0、true/false；回车或失焦生效，立即回显并写入从站缓冲区供主站读到最新值）；主站写入后对应行实时刷新（200–500 ms 轮询 + 写入事件触发，DataGrid 启用虚拟化与滚动）；各从站实例各自独立显示自己的地址值。
- **本地互通自测**：同一页可同时建立客户端与服务器实例互连——通用 TCP 在 127.0.0.1 上由 TCP 服务器会话被多个 TCP 客户端会话连接、双向收发；Modbus TCP 从站会话与多个主站会话同时运行，主站可读/写单寄存器、多寄存器、单线圈、多线圈并读到从站手工修改值，从站数据区实时显示；端口被占用时（TCP 监听 / Modbus 从站）给出明确中文报错。
- **紧凑可折叠分区卡片（v1.0.0.2 重做）**：各协议页功能分区统一为 Expander 卡片（连接设置、读写 / 发送、已连接客户端 / 主站客户端列表、从站数据区等默认展开；监控表、收发记录 / 消息记录、响应 / 结果等次要或低频区块默认折叠），点击标题行展开 / 折叠；页面整体可滚动，长表格限制高度并内部滚动或折叠。
- **TCP 服务器定向发送（v1.0.1.0 新增）**：通用 TCP 服务器会话发送区提供「发送目标」下拉，默认「广播（全部客户端）」，并动态列出全部已连接客户端（如 `127.0.0.1:49198`）；选中客户端后仅向该连接发送、其他客户端收不到；客户端实时增删时选项同步更新，选中的客户端断开时提示并自动回退到广播。已连接客户端列表新增「发送目标」标识与「发送数据到该客户端」行内按钮 / 右键菜单：选中行与发送目标双向联动、当前定向目标整行高亮。收发记录/日志明确区分 `广播 N 个客户端` 与 `→ 对端地址`；只有目标客户端的发送字节数与最近活动更新。其余协议无多客户端服务器发送模型。
- **收发记录语义着色（v1.0.1.0 新增）**：收发记录按语义分段着色且深浅主题各一套高对比度 token——时间戳次级灰；TX 蓝色加粗、RX 绿色加粗；系统事件（开始监听 / 客户端连接 / 断开）次级灰、错误红色 `ERR`；长度（如 `19 B`）琥珀色；HEX 与 ASCII 使用两种独立颜色；目标地址紫色（定向 `→ 对端` 加粗，广播 `广播 N 个客户端` 为普通紫色）；服务器会话同样完整记录客户端发来的数据为 RX 并着色。MQTT 与 WebSocket 消息记录表同步按时间 / 方向 / 长度 / 内容 / HEX 着色。
- **页面纵向滚动与滚动条（v1.0.1.0 新增）**：协议页/弹窗/日志统一使用清晰可用的 14px 常显滚动条（可拖动滑块、点击轨道翻页、支持 PageUp / PageDown / Home / End）；`PageWheelBehavior` 让滚轮先滚动鼠标下的内层可滚动控件，到达顶部/底部后同一次滚轮继续交还外层页面，避免内层吞掉滚轮；页面加载自动复位到顶部，大标题完整不被标签栏裁切；滚到底可完整查看最后一张卡片。
- **架构分层（v1.0.1.1 整改）**：`Views → ViewModels → Services / Core → Infrastructure`；ViewModel 只依赖 `Services\Contracts` 的 `I*Service` 接口与 `IProtocolServiceFactory`（由 DI 注入会话宿主），不引用 `Infrastructure.Protocols.*`，不直接 new 适配器；配置模型位于 `Core\Models\AppSettings`，`MainViewModel` 仅依赖 `IAppSettingsService` / `IThemeService` / `IAppLogService` 等接口；协议适配器位于 `Infrastructure\Protocols\<协议>\` 并实现对应 Service 接口，由 `ProtocolServiceFactory` 创建。
- 连接成功后连接参数灰显锁定；监控表周期下限 50 ms（Modbus）/100 ms（其余协议），低于下限自动纠正并记 WARN；错误信息为中文「原因 + 修复建议」；会话由页面宿主（单例）持有，切换页面后连接与收发状态继续保留。

## 二、包内结构

```text
NetPortDebug-源码分发包/
├─ README.md                         本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/              公共库（多软件共用，必须与 NetPortDebug 同级）
└─ NetPortDebug/
   ├─ 软件功能说明.html               软件功能说明（可离线浏览器打开，浅色 / 深色适配）
   └─ source/                        主程序工程（MVVM 分层）
      ├─ NetPortDebug.sln            解决方案（经典格式，含主程序 + 公共库 2 个项目）
      ├─ NetPortDebug.csproj
      ├─ App.xaml / App.xaml.cs      启动、依赖注入、主题初始化
      ├─ Assets/app.ico              应用图标
      ├─ Views/                      MainWindow、各协议页面、运行日志、关于、帧抓包
      ├─ ViewModels/                 ProtocolViewModelBase + 各协议 ViewModel + MainViewModel
      ├─ Services/                   Contracts（I*Service 接口、IProtocolServiceFactory）、日志与主题服务、Protocols（协议 DTO 模型）
      ├─ Core/                       模型（AppSettings 等）、值编解码（ValueCodec）
      └─ Infrastructure/             协议适配器实现（Protocols\*）、配置、日志、主题、导航行为
```

> `NetPortDebug/source/NetPortDebug.csproj` 通过相对路径 `..\..\000_Shared\Tools.Wpf.Common\Tools.Wpf.Common.csproj` 引用公共库，**`000_Shared` 与 `NetPortDebug` 必须保持在同一级目录**，单独拷走无法编译。

## 三、直接运行（免安装）

免安装程序位于软件目录下的 `NetPortDebug-v1.0.1.3\` 文件夹：`NetPortDebug.exe`（自包含单文件，约 85 MB）双击即用，无需安装 .NET 运行时；首次运行会在 exe 同目录生成 `config\` 与日志文件。整个版本文件夹拷走即可运行。

## 四、源码编译

环境要求：Windows 10/11 + .NET 10 SDK。在解压后的 `NetPortDebug-源码分发包` 目录执行：

```powershell
# 还原 + 编译（Release）
dotnet build .\NetPortDebug\source\NetPortDebug.sln -c Release

# 生成免安装单文件版（推荐分发给其它机器）
dotnet publish .\NetPortDebug\source\NetPortDebug.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None
```

编译产物：`NetPortDebug\source\bin\Release\net10.0-windows\`（发布产物在 `publish\`）。Release 构建 0 error / 0 warning。

## 五、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（主题、日志目录等） | `<软件目录>\config\settings.json`（首次运行/首次保存时生成） |
| OPC UA 应用证书与信任列表 | `<软件目录>\config\pki\`（首次连接时自动生成） |
| 应用更新选项 | `<软件目录>\config\update-options.json`（公共库统一管理） |
| 运行日志（按天滚动，保留最近 31 天） | `<软件目录>\NetPortDebug-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不写注册表、不依赖固定安装路径。

## 六、使用前提与限制

- 本工具面向**已获授权**的工业现场与本地网络调试；PLC 远程 RUN/STOP/PAUSE/复位需二次确认，请确认现场安全后再执行。
- 各协议均通过成熟开源库实现：
  - Modbus 从站模拟的缓冲区规模由 FluentModbus 固定，页面中的四区数量为参考值，保持寄存器数量用于生成测试值；从站仅统计写入变更事件与连接数，读取请求不计入统计。
  - S7 的 V 区按 M 区（Memory）访问；S7-1200/1500 需在博途中允许 PUT/GET；String 按 UTF-8 编解码。
  - 欧姆龙 FINS 首期仅 FINS/TCP 与 CIO/W/H/A/D 五区；NJ/NX 标签通讯（EtherNet/IP CIP，libplctag `Protocol.ab_eip` + `PlcType.Omron`）在 EtherNet/IP 页，变量需在 Sysmac Studio 将 Network Publish 设为 输入/输出。
  - 三菱 MC 的 McpX 0.13.0 未暴露站号/网络号/PC 号/IO 号路由参数；字符串批量读取需改用单点读取。
  - OPC UA 使用 1.5.378.156（2.x API 不兼容），内网调试默认接受不受信任证书；每个监视项使用独立订阅。
  - MQTT 不内置自动重连（掉线后手动重连，已订阅主题在重连成功后自动重放）；密码输入框为普通文本框。
  - EtherNet/IP 的端口由 libplctag 固定 44818；`UInt` 系列 mapper 1.6.0 未提供；NJ/NX 不支持 `@tags` 列表。
  - TwinCAT ADS 8.x 连接不接受源 AMS NetId（由本机路由分配），界面保留该字段但不下发。
  - BACnet 仅支持标量属性读写（不含数组/优先级数组/BitString 编辑、COV、ReadPropertyMultiple、BBMD）。
  - SNMP 为无连接 UDP，“连接”即参数校验 + sysDescr 探测；SharpSnmpLib 同步调用无法中途强杀，取消在请求返回后生效。
- 当前版本（v1.0.1.3）为**测试版本**：已完成干净编译（Debug / Release 均 0 error / 0 warning）、125 项无界面自测与源码分发包解压编译验证，并在豆包虚拟桌面完成浅色 / 深色、默认窗口 / 最大化逐页界面复核；**尚未完成各协议实机设备联调**，在实机测试通过前发布说明与标签均保留「测试版」标记。
- 修正：Modbus TCP 主站「写多寄存器（10 功能码）」原先受 FluentModbus 按小端解析每个寄存器字节的影响导致写入值高低字节颠倒（如 111 被写成 28416），现已在主站适配器逐寄存器交换字节后下发，并与从站实时值互测通过。
