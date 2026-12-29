# EcatTest EtherCAT 测试工具 · 源码分发包

- 版本：v1.0.3.0
- 发布日期：2026-12-29
- 本次更新（v1.0.3.0）：按最新项目说明的 Apple Design Skill 强化规范整体升级界面框架：半透明材质窗口与预着色径向环境光、卡片小半径阴影、内嵌分组与图标芯片、胶囊摘要与统一控件尺寸；主窗口与六个页面全部重构，侧边栏 216px 并支持折叠搜索与 Ctrl+F、页面缓存与 0.30 秒淡入轻上移动效；网口链路状态接入连接状态统一配色（已连接=绿、未连接=灰、连接中=黄、连接失败=红）；清空报文/清空日志统一为红色危险按钮。
- 关于页与联网更新：侧边栏末项改为“关于”页（应用图标、软件名、当前版本与发布日期）；新增“应用更新”联网更新（公共库 Tools.Wpf.Common 统一提供：检查更新 / 后台下载安装 / 三个更新开关 / 更新内容，公开仓库匿名检查无需令牌，开关存 config\update-options.json）；新增侧边栏“搜索页面”过滤并高亮命中，回车进入第一个匹配页、Esc 清空；点击“更新内容”按钮弹出窗口，可在顶部下拉框选择不同版本查看各版本更新内容；三个更新开关折叠在“应用更新”卡片的“更新选项”中，默认收起。
- 目标框架：.NET 10（`net10.0-windows`，WPF，x64）
- 界面库：WPF-UI 4.3.0　MVVM：CommunityToolkit.Mvvm 8.4.2　EtherCAT 主站：SOEM 1.4.0（原生 `soem_bridge.dll`）
- ESI 解析：Dahlke.EtherCAT.Esi 0.12.1　抓包 / PCAP：SharpPcap 6.3.1　日志：Tools.Wpf.Common + Serilog 4.4.2

## 一、包内结构

```text
EcatTest-源码分发包/
├─ README.md                              本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/                   公共库（滚轮跟随、日志、关键字高亮、公共主题色）
└─ EcatTest/
   ├─ soem_bridge.dll                     原生 SOEM 桥接（预编译 x64，供编译输出引用）
   ├─ 软件功能说明.html                    功能与程序框架说明
   └─ source/
      ├─ EcatTest.sln                     经典格式解决方案（含 EcatTest 与 Tools.Wpf.Common）
      ├─ EcatTest/                        主程序工程（MVVM 分层）
      │  ├─ EcatTest.csproj
      │  ├─ App.xaml / App.xaml.cs        启动、依赖注入、主题、单文件目录定位
      │  ├─ Assets/app.ico                应用图标占位（同名覆盖即可替换）
      │  ├─ Views/                        主窗口与六个页面
      │  ├─ ViewModels/                   页面状态与命令
      │  ├─ Services/                     服务接口
      │  ├─ Core/                         模型、EtherCAT 报文解析、ESI 模型
      │  └─ Infrastructure/               SOEM 互操作、主站、ESI 目录、抓帧、配置、主题、日志
      └─ EcatNative/                      原生桥接源码与构建脚本（C + SOEM 1.4.0）
         ├─ soem_bridge.c / soem_bridge.h
         ├─ build_native.ps1
         └─ soem-1.4.0/                   vendored SOEM 1.4.0 源码
```

> `EcatTest/source/EcatTest/EcatTest.csproj` 通过相对路径 `..\..\..\000_Shared\Tools.Wpf.Common\Tools.Wpf.Common.csproj` 引用公共库，因此 **`000_Shared` 与 `EcatTest` 必须保持在同一级目录**，单独拷走 `EcatTest` 会编译失败。
> `EcatTest.csproj` 通过 `..\..\soem_bridge.dll` 引用原生桥接，因此 `EcatTest\soem_bridge.dll` 不能删除；重新编译原生桥接后覆盖该文件即可。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `EcatTest-v1.0.3.0\` 文件夹：`EcatTest.exe`（自包含单文件）与运行依赖 `soem_bridge.dll` 同放，双击即用，无需安装 .NET 运行时。首次运行会在 exe 同目录（版本文件夹内）生成 `config\`、`esi\` 与 `EcatTest-yyyyMMdd.log`。整个版本文件夹拷走即可运行。

运行前提：

- 64 位 Windows 10/11，已安装 **64 位 Npcap**（WinPcap 兼容驱动）；SOEM 通过 Npcap 收发原始以太网帧。
- 选择一个物理以太网口（有线网卡）；无线网卡、蓝牙、虚拟网卡无法用于 EtherCAT 主站。
- 一个网口同一时间只能被一个主站 / 抓包程序占用；若被占用或抓包权限不足，请关闭占用程序或以管理员身份运行。

## 三、源码编译

环境要求：Windows 10/11 + .NET 10 SDK（`dotnet --version` ≥ 10.0）。

```powershell
# 还原 + 编译（Release）
dotnet build .\EcatTest\source\EcatTest.sln -c Release

# 生成免安装单文件版（自包含，soem_bridge.dll 一并嵌入）
dotnet publish .\EcatTest\source\EcatTest\EcatTest.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true `
  -p:DebugType=None -p:DebugSymbols=false
```

编译产物：`EcatTest\source\EcatTest\bin\Release\net10.0-windows\`。

> 单文件发布使用 `IncludeAllContentForSelfExtract=true` 将 `soem_bridge.dll` 一并打包；程序启动时会把基础目录改回 exe 所在目录，保证配置、日志与 ESI 文件落在软件目录而不是临时解压目录。

### 原生桥接（可选重新编译）

`EcatNative\soem_bridge.dll` 为编译产物，不随源码包提供；使用 `EcatNative\soem_bridge.c` + `soem-1.4.0` 可重新生成 x64 桥接：

```powershell
# 在 EcatNative 目录下执行，需要 Zig（自带 clang）或改用 VS x64 Native Tools 按脚本注释编译
powershell -ExecutionPolicy Bypass -File .\EcatNative\build_native.ps1 -ZigPath "C:\path\to\zig.exe"
```

生成的 `soem_bridge.dll` 覆盖到 `EcatTest\soem_bridge.dll` 后再编译 WPF 工程；导出函数约定见 `soem_bridge.h`。

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（主题、网口、周期、ESI / 报文 / 日志筛选参数） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\EcatTest-yyyyMMdd.log`，可在“运行日志”页另设目录 |
| ESI 设备描述文件（自动加载 `*.xml` / `*.esi`） | `<软件目录>\esi\`，可在“从站与 SDO”页导入 XML / 文件夹 |

程序不写注册表、不依赖固定安装路径，整个目录拷走即可在其它机器运行。

## 五、主要功能

- **适配器与扫描**：枚举 NPF 网口（类型 / 链路 / MAC / 描述），选择网口后扫描 EtherCAT 从站，显示 Vendor / Product / Revision / 状态 / AL 状态码 / DC / IO，自动配置 PDO 映射；扫描完成后可释放网卡。
- **从站与 SDO**：选择在线从站切换状态（INIT / PRE-OP / SAFE-OP / OP，单站或全部）；SDO 读写（UINT8 / INT8 / UINT16 / INT16 / UINT32 / INT32 / REAL / BOOLEAN / VISIBLE_STRING / OCTET_STRING，Abort Code 解释，快捷读取 0x1000 / 0x1008 / 0x1018 / 0x1C12 / 0x1C13）；ESI XML / 文件夹导入、拖拽导入、设备自动匹配与删除，对象字典树双击 / 按钮填入 SDO 表单（未选在线从站时预览已导入 ESI 的对象字典）。
- **过程数据**：按设定周期（µs 自由输入正整数，预设 125 / 250 / 500 / 1000 / 2000 / 5000 / 10000）在后台线程收发过程数据；输出十六进制下发 / 清零；输入十六进制实时刷新（可暂停）；WKC、周期计数、耗时、抖动与错误周期统计。
- **报文监控**：通过 SOEM 抓帧钩子采集 TX / RX 原始以太网帧，支持仅 EtherCAT、方向、命令过滤，保留条数设置，选中帧查看十六进制与 EtherCAT 数据报解析，导出 PCAP（SharpPcap）。
- **运行日志**：DEBUG 灰 / INFO 浅 / WARN 黄 / ERROR 红，最新在底部并自动滚动；等级多选、快捷组合、关键字筛选与命中高亮，筛选条件持久化；日志目录可修改、恢复默认、打开目录。
- **界面风格**：Apple 风格强化规范（深色默认 + 浅色/跟随系统，预着色径向环境光、半透明 Chrome 层、28px 圆角卡片与内嵌 18px 分组、32px 图标芯片、胶囊状态标签）；按钮/输入框/下拉框/复选框统一 26px 高度与 10px 圆角；网口链路状态按统一配色（已连接绿 / 未连接灰 / 链路断开红 / 连接中黄）。
- **关于**：版本号格式 `主版本.框架更新.功能新增.Bug更新`，每个版本标注发布日期。

## 六、使用限制

- 本工具仅用于**已获授权**的 EtherCAT 总线测试与诊断；SDO 写入与状态切换会改变从站配置，请确认从站手册后谨慎操作。
- 周期收发精度受操作系统调度、网卡驱动与硬件性能影响，界面显示的是实测周期耗时与抖动。
- 当前交付环境无真实 EtherCAT 从站，从站扫描 / 对象字典 / 报文 / PCAP / 日志 / 主题等已在本机验证；连接真实从站后的 PDO 收发、RX 抓帧与 SDO 读写需在设备现场联调确认。
- 原生桥接仅提供 x64 版本（`soem_bridge.dll`），目标系统需为 64 位。