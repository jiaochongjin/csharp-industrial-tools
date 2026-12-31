# 欧姆龙 FINS 变量测试台（C# / WPF + Avalonia / MVVM）

用于按 CODESYS `GVL_Fins` 变量表读写欧姆龙 PLC（NJ/NX 或带 FINS 服务的控制器），包含**图形测试界面**与**配套后台控制程序**，共用同一套 FINS 协议栈与测试序列引擎。当前版本 **v1.4.7.2（测试版本）**：v1.4.7.2 随包 A/B 轴测试序列配置迁移到 `config/sequences/`（`轴A 0-100 往返循环.json`、`轴B 0-100 往返循环.json`）并统一由 `config/test-sequence-library.json` 清单加载，与新建的 C/D… 序列保持一致，A/B 脚本规范化为当前流程图 JSON 格式，根目录旧版 `test-sequence-A/B.json` 不再随包保留；序列库清单统一保存正斜杠相对路径，跨平台路径解析一致（Windows WPF 与 Linux Avalonia 双端同步）；v1.4.7.1 测试序列页未编辑时不再显示占位卡片，页边距/标题间距与其他页面统一；序列卡片右键支持“编辑 / 重命名 / 删除”（编辑弹出独立流程编辑窗口，支持 F11 全屏、Esc 关闭；重命名写回 JSON；删除确认后移除卡片并删除文件）；卡片与编辑窗口“停止”后显示运行次数和当前步骤；v1.4.7.0 测试序列改为动态卡片库（Windows WPF 与 Linux Avalonia 双端同步）——可点击顶部“新建序列”输入自定义名称创建任意多个序列（自动分配 A/B/C/D… 轴代号），也可“打开序列”把已有 JSON 加入列表；新建序列保存到 `config/sequences/`，清单保存到 `config/test-sequence-library.json`，启动时自动恢复卡片（旧版 `config/test-sequence-A/B.json` 自动显示为卡片）；卡片上直接提供“运行 / 停止”，默认只显示卡片列表不显示流程图画布，右键点击卡片选择“编辑”才展开对应编辑器（“返回列表”可收起）；v1.4.6.0 测试序列页默认不显示、不自动加载任何测试序列（轴 A / 轴 B 初始为空状态），新增“新建 / 打开 / 保存”：可创建空白测试序列、打开已有 JSON 文件、首次保存选择文件名与位置并后续直接写回当前文件，已有测试序列 JSON 继续可用；v1.4.5.5（Windows WPF）应用更新下载目录支持两种选择——默认仍下载到原目录 `%LOCALAPPDATA%\OmronFinsTest\updates\v版本\`，也可在“更新选项”中点击“选择目录…”自选文件夹，更新包直接保存到所选目录并支持“恢复默认”，选择结果持久化到 `config\update-options.json`，下载过程中禁止切换目录；v1.4.5.4 连接成功后连接参数灰显锁定（Windows WPF 与 Linux Avalonia 双端同步：服务器 IP、端口、协议、节点号、轮询周期、自动重连及重连间隔/次数在连接中/已连接期间灰显不可修改，断开或失败后恢复）；Windows 版使用 WPF 界面（`Fins.TestApp`），Linux 版使用 Avalonia 跨平台界面（`Fins.AvaloniaApp`），两版本共用 `Fins.Core` 核心库与同一份更新记录。v1.4.5.1 修复侧边栏折叠后搜索图标消失（折叠态保留 36×36 搜索图标按钮，点击展开并自动聚焦搜索框，补充 Ctrl+F；展开态占位文字统一为“搜索”），并修复测试序列页普通模式固定 1080×520 画布居中出现两侧大块空白的问题（改为按页面可用区域动态等比缩放并铺满宽高，窗口缩放/侧边栏展开折叠自动贴合内容区并重新适应视图，控件仍随窗口等比缩小，编辑器全屏保持 1600×900），Windows WPF 与 Linux Avalonia 双端同步；v1.4.5.0 双端同步：测试序列支持右键节点/连线弹出删除菜单、节点属性「变量名」改为从变量监视页变量表下拉选择（不再手输）、写变量节点支持一次写入多个变量（`writes` 列表，属性面板逐行添加/删除，执行器逐项写入并回读校验，兼容旧版单变量字段）；v1.4.4.1（Windows）接入全局共享更新管理器、关于页更新状态提示与日志接入，并修复双输出分支端口拖动连线被误判为“节点不能连接自身”；v1.4.4.0 双端同步：测试序列页新增软件内“全屏”按钮（隐藏连接设置卡、侧边栏导航与状态栏，仅保留标题栏，编辑器画布 1600×900 整体放大，Esc/F11 退出恢复）；流程改为竖向紧凑布局（3 列 × 7 行列优先，输入在顶部、输出在底部，连线底部输出 → 下一节点顶部输入，端口命中区 24px），连线完成改用 Nodify 官方 StartedCommand / CompletedCommand 参数直接传递源/目标端口，修复拖动连线提示“节点不能连接自身”而连不上的问题；等待条件（waitUntil）节点升级为 1 进 2 出（底部左绿点满足 / 右红点超时双输出，超时 ms=0 表示一直等待直到条件满足或取消），与判定节点统一按分支节点校验和执行；旧测试序列 JSON 自动迁移横向布局和等待条件 out 到满足端口并规范化。 v1.4.3.0 将测试序列页重做为可拖拽节点 + 连线的 Nodify 流程图编辑器（4 列 × 5 行网格、判定 1 进 2 出）；v1.4.2.1 变量监视页顶部卡片默认折叠；v1.4.2.0 新增变量监视界面增删变量（config/tags.json）与实时曲线监控变量配置（config/curve.json）；v1.4.1.0 仅 Linux 版新增 CPU 核心绑定（默认 2,3）；v1.4.0.0 已对齐 Apple 强化界面基线与连接状态统一配色，默认连接 IP 为 192.168.1.200。

![轴控制页](docs/wpfui-axis.png)

## 1. 目录结构

```
OmronFinsTest.sln
src/Fins.Core            协议与业务核心库（无 UI 依赖，net10.0）
    Fins/                FINS 帧编解码、TCP/UDP 传输、错误码
    Tags/                变量模型、线程安全变量目录、默认变量表、值格式化
    Curves/              实时曲线配置文件模型（config/curve.json 加载/保存/默认配置）
    Plc/                 OmronPlcChannel（读写/脉冲/批量）、PlcPollingService（后台轮询）
    Control/             AxisControlService（按 A/B 轴语义封装命令）
    Sequencing/          测试序列模型与执行器（可扩展步骤）
src/Fins.TestApp         WPF MVVM 测试界面（net10.0-windows）
    ViewModels/          MainViewModel / AxisViewModel / TagRowViewModel
    Views/               MainWindow / AxisPanel
    Infrastructure/      ObservableObject / RelayCommand / AsyncRelayCommand / 转换器
                         ThemeManager（深浅主题） / Logging（LogEntry、FileLogService · Serilog）
                         FolderPickerService（日志目录选择）
src/Fins.BackendHost     控制台后台程序（net10.0），脚本模式 + 交互命令行
src/Fins.AvaloniaApp     Linux / 跨平台 Avalonia MVVM 测试界面（net10.0，输出 OmronFinsTest）
    ViewModels/          Main / Axis / TagRow / Curve / AxisSequence（复用 Fins.Core）
    Views/               MainWindow + Pages（Axis / Curve / Tags / Probe / Sequence / Log / About）
    Controls/            TrendChart（ScottPlot.Avalonia 2×2 子图）
    Infrastructure/      Mvvm / Converters / ThemeManager / Logging / FolderPickerService / Updates
    Assets/app.ico、config/*.json
docs/                    界面截图
```

界面采用开源组件库 **WPF-UI 4.3.0（MIT）** 的 Fluent 主题，支持在标题栏一键切换**深色 / 浅色模式**（切换后卡片、页签、表格与 ScottPlot 曲线配色同步变化，选择记入 `connection.json` 的 `LightTheme`）；按钮/输入框/下拉框/复选框统一 26px 高度，输入框/下拉框右侧与控件组间统一 12px、标签与输入框 6px、按钮之间至少 8px 间隙。按钮自定义模板区分普通/悬停/按下/禁用状态：悬停颜色稍浅、按下更深（主按钮悬停浅蓝、按下深蓝）；禁用态文字在深浅模式下均清晰可见，浅色模式不再出现白字看不清。运行日志分 DEBUG / INFO / WARN / ERROR 四级并按等级着色，基于 Serilog 写入按天滚动的 `FinsTest-yyyyMMdd.log`（保留 31 天，默认软件目录，可在“运行日志”页单独设置存储目录）；版本号采用 `主.框架.功能.Bug` 四段格式并在“更新记录”页展示变更。第三方库包括 POmronFinsTCP.Net 3.4.1（FINS）、ScottPlot.WPF 5.1.59（实时曲线）、WPF-UI 4.3.0、Serilog 4.4.2 + Serilog.Sinks.File 8.0.0。

## 2. 构建与运行

```powershell
cd OmronFinsTest
dotnet build OmronFinsTest.sln
```

界面：

```powershell
src\Fins.TestApp\bin\Debug\net10.0-windows\Fins.TestApp.exe
```

后台程序：

```powershell
src\Fins.BackendHost\bin\Debug\net10.0\Fins.BackendHost.exe --host 192.168.250.1 --node 1
```

首次运行会在程序同级 `config/` 下生成 `tags.json`（变量表）、`curve.json`（实时曲线监控变量配置）与 `connection.json`（界面连接参数记忆）。

### Linux 版本（Avalonia）

```bash
# 编译（.NET 10 SDK）
dotnet build src/Fins.AvaloniaApp/Fins.AvaloniaApp.csproj -c Release -r linux-x64

# 发布 linux-x64 自包含单文件（无需安装 .NET 运行时）
dotnet publish src/Fins.AvaloniaApp/Fins.AvaloniaApp.csproj -c Release -r linux-x64 \
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o dist/linux-x64

# 运行（需图形桌面 X11 / Wayland 与中文字体，如 Noto CJK）
cd dist/linux-x64 && chmod +x OmronFinsTest && ./OmronFinsTest
```

随包附带的测试序列样例 `config/sequences/轴A 0-100 往返循环.json`、`config/sequences/轴B 0-100 往返循环.json` 由 `config/test-sequence-library.json` 清单登记，启动后自动显示为 A/B 卡片；`test-sequence-axisA-once.json` 不自动入列，可在“打开序列”中手动选择，它仍作为内嵌资源在缺失时生成到 config 供后台点检参考（已有文件不覆盖）。新建序列保存在 `config/sequences/`，卡片清单保存在 `config/test-sequence-library.json`。界面技术栈：Avalonia 12.1.2 + ScottPlot.Avalonia 5.1.59 + Nodify.Avalonia 2.0.0（MIT，测试序列流程图）+ Avalonia.Controls.DataGrid + Microsoft.Extensions.DependencyInjection + Serilog；主题配色、日志落盘、曲线与序列逻辑与 WPF 版一致。

**CPU 核心绑定（仅 Linux 版界面）**：主界面“连接设置”卡片右下角有“CPU 核心”输入框和“应用”按钮。默认 `2,3`（启动时自动绑定到 2、3 号核心），支持单核（如 `2`）或多核（如 `2,3`），多个核心用逗号分隔，留空表示不限制（恢复进程启动时继承的全部可用核心）。修改后点“应用”立即通过 `sched_setaffinity` 设置整个进程（含界面线程、轮询、曲线采集等全部线程）的 CPU 亲和性，并保存到 `config/connection.json` 的 `CpuCores` 数组；旧配置缺少该字段时同样默认绑定 `2,3`。核心不存在、格式错误、权限受限或容器 cpuset 限制导致绑定失败时，保持原有亲和性不变，并在界面状态与运行日志中记录原因；Windows 版不显示该设置。也可在启动前用 `taskset -c 2 ./OmronFinsTest` 临时指定。

## 3. 界面

| 页签 | 用途 |
| --- | --- |
| 轴控制 | 轴 A / 轴 B 两张等宽卡片，界面结构一致：使能 / 故障 / 齿轮状态灯、目标位置 / 目标速度 / 下发目标值、2 行 × 3 列等宽按钮（使能、停止、复位、设定位置、移动到位置、齿轮同步）、反馈表（位置/转矩/速度/状态字）实时刷新；齿轮同步为切换开关（当前 0 写 1、当前 1 写 0），未配置该轴 InGear 变量（如 A 轴）时按钮置灰并提示原因 |
| 变量监视 | 变量的 CODESYS 地址 → FINS 地址对照、方向、当前值、更新时间；轮询会回读所有带 FINS 地址的变量（含写方向命令变量），写入后能看到实际值；可选中写入或脉冲；页面顶部“新增变量”表单可填写变量名 / 类型 / CODESYS 地址 / 数组长度 / 方向 / 区域 / 说明手动添加变量并保存到 `config/tags.json`，“删除选中”从变量表和 `config/curve.json` 同步移除该变量 |
| 地址诊断 | 任意区域 + 字地址读/写原始字，用于核对 PLC 实际内存映射 |
| 测试序列 | 动态测试序列卡片库：可创建任意多个序列（A/B/C/D… 轴代号，自定义名称）；卡片上直接“运行 / 停止”，无需进入编辑器；默认只显示卡片列表，右键卡片选择“编辑”才展开流程图画布（“返回列表”可收起）；可设「轮数」（1=一遍，0=一直循环，N=N 轮），状态显示当前轮次，多个序列的运行按钮互不锁定，可同时并行运行 |
| 运行日志 | 通讯与操作日志（后台线程日志统一封送到 UI 线程），分 DEBUG/INFO/WARN/ERROR 分级着色、最新在底部并自动滚动；可配置日志存储目录（默认软件目录，按天滚动保留 31 天） |
| 更新记录 | 按四段版本号展示每次功能新增、框架更新与 Bug 修复原因 |

连接区的按钮状态与顶部状态灯、"轮询周期/通讯错误/变量数"状态栏由 ViewModel 驱动，视图无代码逻辑。

## 4. GVL_Fins → FINS 地址映射

规则：CODESYS 直接地址按**字节偏移**编址，字地址 = 字节偏移 ÷ 2；落在奇数字节则该变量的位号 + 8。默认访问 **D 数据区（0x05）**。

| 变量 | CODESYS | FINS（D 区） | 类型 | 字数 |
| --- | --- | --- | --- | --- |
| xAAxisPowerBtn | %MX100.0 | D50.00 | BOOL | - |
| xAAxisStop | %MX100.1 | D50.01 | BOOL | - |
| xAAxisReset | %MX10.2 | D5.02 | BOOL | - |
| xAAxisSetPosition | %MX100.3 | D50.03 | BOOL | - |
| xAAxisMovePosition | %MX100.4 | D50.04 | BOOL | - |
| fAAxisTargetPosition | %ML1001 | D4004 | LREAL | 4 |
| fAAxisTargetVelocity | %ML1002 | D4008 | LREAL | 4 |
| xAAxisPowerON | %MX150.0 | D75.00 | BOOL | - |
| xAAxisError | %MX150.1 | D75.01 | BOOL | - |
| fAAxisFeedbackPosition[0..2] | %ML1500 | D6000 | LREAL×3 | 12 |
| fAAxisFeedbackTorque[0..2] | %ML1510 | D6040 | LREAL×3 | 12 |
| fAAxisFeedbackVelocity[0..2] | %ML1520 | D6080 | LREAL×3 | 12 |
| iAAxisFeedbackState[0..2] | %ML1530 | D6120 | INT×3 | 3 |
| iAAxisRunStep | 无 AT 地址 | 内部变量，不可读写 | INT | - |
| xBAxisPowerBtn … xBAxisInGearBtn | %MX200.0…%MX200.5 | D100.00…D100.05 | BOOL | - |
| fBAxisTargetPosition / Velocity | %ML2001 / %ML2002 | D8004 / D8008 | LREAL | 4 |
| xBAxisPowerON / Error / InGear | %MX250.0/.1/.2 | D125.00/.01/.02 | BOOL | - |
| fBAxisFeedbackPosition[0..3] | %ML2500 | D10000 | LREAL×4 | 16 |
| fBAxisFeedbackTorque[0..3] | %ML2510 | D10040 | LREAL×4 | 16 |
| fBAxisFeedbackVelocity[0..3] | %ML2520 | D10080 | LREAL×4 | 16 |
| iBAxisFeedbackState[0..3] | %ML2530 | D10120 | INT×4 | 4 |

两点必须按现场核对：

1. **`xAAxisReset` 写的是 `%MX10.2`**，和相邻按钮的 `%MX100.x` 差了两个数量级，很可能是 GVL 里的笔误。程序按原图原样处理，若确认为 `%MX100.2`，改 `config\tags.json` 里的 `CodesysAddress` 即可。
2. **`%M` 区在控制器里的落点**。CODESYS 的 `%M` 通常映射到 `%MW`（FINS W 工作区）；这里的默认表按 D 区换算，若你的控制器把 `%M` 映射到 W 区，把 `Area` 改成 `Work`（或用"地址诊断"页分别读 D/W 同一字地址，看哪个和 PLC 在线值一致）。区域可选 `Cio / Work / Holding / Auxiliary / Dm / Em0…EmF`。

## 5. tags.json

```json
{
  "Note": "说明文字，仅提示用",
  "Tags": [
    {
      "Name": "fAAxisTargetPosition",
      "DataType": "LReal",          // Bool / Int16 / Int32 / Real / LReal / String
      "CodesysAddress": "%ML1001",
      "Direction": "Write",         // Read / Write / ReadWrite
      "ArrayLength": 1,
      "Area": "Dm"
    }
  ]
}
```

- 地址自动解析 `%[IQM][XBWDL]偏移.位`，并算出字地址与字数；`fAAxisFeedbackPosition` 这类数组按 `ArrayLength` 连续读取。
- 地址与现场不一致时，可用 `WordAddressOverride` / `BitPositionOverride` 直接写死 FINS 字地址与位号，不必改 CODESYS 地址文本。
- 界面上"保存变量表"会把当前表写回 `config\tags.json`；改完重启界面或点"刷新"生效。
- 变量监视页顶部表单可直接手动添加/删除变量并自动保存 `config/tags.json`（变量名不可重复，数组长度 1~1024，地址按上述规则自动校验）；删除变量时会同时从 `config/curve.json` 中移除该变量的所有曲线引用。

### curve.json（实时曲线监控变量配置）

首次运行自动生成 `config/curve.json`，默认复刻 A/B 轴 2×2 四图：定位按钮（回读）、位置（命令位置 + 各反馈位置）、反馈速度（各反馈速度）、轴状态（各状态字）。结构如下：

```json
{
  "Axes": [
    {
      "Prefix": "A",
      "Title": "轴 A",
      "Slots": [
        {
          "Title": "位置",
          "Series": [
            { "TagName": "fAAxisTargetPosition", "ElementIndex": 0, "Label": "命令位置", "Format": "0.###" },
            { "TagName": "fAAxisFeedbackPosition", "ElementIndex": 0, "Label": "反馈位置[0]", "Format": "0.###" }
          ]
        }
      ]
    }
  ]
}
```

- 每轴固定 4 个子图（`Slots`），每个子图可配置任意多个监控变量（`Series`）；`TagName` 对应 `tags.json` 中的变量名，`ElementIndex` 为数组下标（标量填 0），`Label` 为图例文字，`Format` 为数值格式。
- 实时曲线页左侧“监控变量（config/curve.json）”面板可选择变量（数组按元素展开）与目标子图后点击“添加变量”，或选中已配置变量点击“删除选中变量”；增删后立即保存 `curve.json`、重建子图曲线并清空旧曲线、重置监控时间。
- 也可直接编辑 `curve.json` 后重启软件生效；缺少该文件或为空时按默认结构自动重建。

## 6. 测试序列脚本（config/sequences/ 与 config/test-sequence-library.json）

序列以流程图保存（`flowGraph: true`，节点带 `id`、`x/y` 坐标，`connections` 保存 `from / fromPort / to` 连线，`fromPort` 取 `out`、`pass`、`fail`；旧版线性 JSON 无坐标/无连线，加载时由 `TestSequenceGraph.Normalize` 自动补链式连线并按 4 列 × 5 行行优先网格重新排布）。流程图是有向无环图：普通步骤 1 进 1 出（`out`），判定（assert）节点 1 进 2 出（`pass` 通过 / `fail` 不通过）；每个输出端口最多一条线、每个节点最多一个前驱、必须只有一个起点且所有节点可达，允许判定分支各自结束。执行器从唯一起点沿连线动态执行：判定通过走 `pass`；不通过且 `fail` 有连线则走 `fail` 分支继续执行；`fail` 未连线则不通过直接终止本轮并失败。非法流程在运行前校验并给出中文原因。内置 6 种步骤：

| Kind | 作用 | 主要字段 |
| --- | --- | --- |
| write | 写变量（可一次写多个变量） | Writes（`[{ Tag, Value }]`；兼容旧字段 Tag, Value 作为第一项） |
| pulse | 写 TRUE→保持→写 FALSE（按钮脉冲） | Tag, HoldMs |
| delay | 等待 | DelayMs |
| waitUntil | 轮询直到条件成立或超时 | Tag, Condition, Value, Tolerance, TimeoutMs, PollMs |
| assert | 判定，1 进 2 出（通过 / 不通过）；不通过且不通过分支未连线时终止本轮 | Tag, Condition, Value, Tolerance |
| log | 打印一行 | Note |

条件（Condition）：`truthy / falsy / reached / == / != / >= / <= / > / <`，`reached` 等价于带容差的 `==`（数值）。

**循环由序列级的两个字段控制**，一轮里写完整动作，循环交给它们：

| 字段 | 含义 |
| --- | --- |
| `repeat` | 1 = 只跑一遍（默认）；0 = 无限循环，点「取消」/Ctrl+C 停止；N = 跑 N 轮 |
| `repeatDelayMs` | 每轮之间的间隔，默认 0 |

随包附带的样例脚本**统一放在 `config/sequences/` 下并由 `config/test-sequence-library.json` 清单登记**；**界面启动后自动把 `轴A 0-100 往返循环.json`、`轴B 0-100 往返循环.json` 显示为卡片，`config/test-sequence-axisA-once.json` 不自动入列**（保留在根目录作单轴点检参考，可在顶部“打开序列”中手动选择加入列表）；右键卡片选择“编辑”才能看到流程图：

- `config/sequences/轴A 0-100 往返循环.json`——**轴 A 0 ↔ 100 往返循环**（`repeat: 0`）：写速度 10 → 设定目标位置 100 并触发定位 → 等 `fAAxisFeedbackPosition` 到位（公差 0.5）→ 定位按钮写 0 → 延时 1 s → 回 0 位并到位 → 判定 `xAAxisError` 无故障。使用 `xAAxis* / fAAxis*` 变量。
- `config/sequences/轴B 0-100 往返循环.json`——**轴 B 0 ↔ 100 往返循环**（`repeat: 0`）：步骤与轴 A 相同，使用 `xBAxis* / fBAxis*` 变量。
- `config/test-sequence-axisA-once.json`——轴 A 单次点位往返（50 → 0），`repeat: 1`，留作单轴点检参考。

旧版根目录 `config/test-sequence-A.json`、`config/test-sequence-B.json` 仍可被程序兼容读取并显示为卡片；新分发包不再包含这两个根目录旧文件，默认按 `config/sequences/` 与清单恢复卡片。

界面「测试序列」页为每个已创建序列（A/B/C/D…）提供独立卡片与“运行 / 停止 / 轮数”，各序列使用独立的 `TestSequenceRunner` 同时运行、互不锁定；底层 `FinsClient` 内部使用信号量把 FINS 读写串行化，因此并行安全，日志按 `[轴 A]` / `[轴 B]` / `[轴 C]` 等前缀区分。任一序列启动会恢复曲线监控，全部序列停止后才开始曲线自动停止倒计时并刷新一次变量；连接断开（自动重连或手动断开）会同时取消所有运行中序列，重连后不自动重启，需手动再次点击运行。

**动态序列库 / 卡片运行 / 右键编辑**：启动时从 `config/test-sequence-library.json` 清单、`config/sequences/*.json` 及旧版 `config/test-sequence-A/B.json` 恢复卡片（只显示卡片列表，不显示流程图画布）；顶部“新建序列”弹出名称输入（默认建议下一个未占用轴代号名称如“轴 C 测试序列”，可自定义），创建后写入 `config/sequences/<名称>.json` 并加入卡片，自动分配下一个轴代号；“打开序列”选择已有 JSON 加入卡片（同路径去重，解析失败提示原因且不添加）。卡片上直接显示轴代号、名称、运行状态与“运行 / 停止”按钮，无需打开编辑器即可运行；右键点击卡片弹出菜单选择“编辑”才展开该序列的流程图画布（卡片高亮“正在编辑”），编辑器工具条“返回列表”收起画布；“保存”写回当前文件。界面上的「轮数」输入框会覆盖本轴脚本里的 `repeat`：填 0 就是一直往返，填 1 只跑一遍，填 20 就跑 20 轮后自动结束，状态栏实时显示第几轮。流程图在测试序列页编辑：竖向紧凑布局（3 列 × 7 行列优先），节点为自定义圆角卡片（类型徽标 / 标题 / 编号 / 单行摘要），连线为细线正交回折（失败分支红色），打开编辑器 / 添加节点后自动适配画布；左侧步骤库可将节点拖入画布或点击“+”追加到下一个空位；普通节点顶部「入」、底部「出」端口拖到下一节点顶部「入」即可竖向连线，判定/等待条件节点底部有左侧绿点（通过/满足）与右侧红点（不通过/超时）两个输出端口；单击节点后在右侧属性面板编辑字段（即时刷新节点摘要）；「变量名」为下拉选择（选项来自变量监视页变量表，变量表增删后同步刷新，旧序列中不在列表的变量保留原值）；「写变量」节点属性面板支持「+ 添加变量」逐行添加「变量名下拉 + 值」并删除多余行（至少 1 行）；选中节点后点「删除选中节点」或按 Delete 删除节点，也可右键节点卡片选「删除节点」；右键连线选「删除连线」，或用「删除入线 / 删除出线」删除连线；流程非法时点「校验流程」查看原因。画布支持滚轮缩放与「适应视图」适配全流程；页面支持 F11 最大化/还原，窗口缩放时整体等比缩放。

步骤写成数组，`value` 一律用字符串、数组变量用 `index` 指定元素：

```json
{ "kind": "write", "tag": "fAAxisTargetPosition", "value": "100" },
{ "kind": "write", "tag": "fAAxisTargetVelocity", "value": "10",
  "writes": [
    { "tag": "fAAxisTargetVelocity", "value": "10" },
    { "tag": "fAAxisTargetPosition", "value": "100" }
  ] },
{ "kind": "pulse", "tag": "xAAxisMovePosition", "holdMs": 200 },
{ "kind": "waitUntil", "tag": "fAAxisFeedbackPosition", "index": 0, "condition": "reached",
  "value": "100", "tolerance": 0.5, "timeoutMs": 30000, "pollMs": 50 }
```

测试序列页面（`SequencePage` + `AxisSequenceViewModel`）为每个轴各持有一份独立脚本和独立执行器（轴 A 的脚本文件内的步骤只操作 A 轴变量即可），两个轴可单独或同时运行。

## 7. 后台程序

脚本模式（可用于产线自检、开机点检）：

```powershell
# 跑脚本自身的 repeat 设置（test-sequence.json 默认 0 = 一直往返，Ctrl+C 停止）
Fins.BackendHost --host 192.168.250.1 --node 1 --script config/test-sequence.json

# 只跑 20 轮往返
Fins.BackendHost --host 192.168.250.1 --node 1 --script config/test-sequence.json --repeat 20

# 强制无限循环，每轮之间停 5 s
Fins.BackendHost --host 192.168.250.1 --node 1 --script config/test-sequence.json --loop --interval 5000

# 单轴点检
Fins.BackendHost --host 192.168.250.1 --node 1 --script config/test-sequence-axisA-once.json
```

交互模式（直接敲命令，`--help` 看全部）：

```
tags                        列出变量与 FINS 地址
read fAAxisFeedbackPosition 读单个变量（数组按索引全部返回）
readall                     读全部可读变量
write fAAxisTargetPosition 120.5
pulse xAAxisPowerBtn 200
axis A power | stop | reset | setpos | move | gear
axis A target 120.5 30      一次性下发目标位置与速度
raw Dm 6000 12              按区域读原始字
raww Dm 6000 0000000000000000   按 16 进制写原始字
watch 500                   周期打印可读变量（watch off 停止）
run [脚本路径]              执行序列
exit
```

常用参数：`--host --port(9600) --protocol tcp|udp --node --source-node --timeout --tags --script --repeat --loop --interval`。

## 8. 扩展

新增步骤类型（例如"比对整段数组"）：

```csharp
sealed class CompareArrayStep : ISequenceStepHandler
{
    public string Kind => "compareArray";

    public async Task ExecuteAsync(SequenceContext context, TestSequenceStep step, CancellationToken ct)
    {
        var tag = context.Channel.Catalog.Find(step.Tag!) ?? throw new ArgumentException(step.Tag);
        var snapshot = await context.Channel.ReadTagAsync(tag, ct);
        context.Log($"{step.Tag} = {snapshot.Text}");
        if (!snapshot.Ok) throw new InvalidOperationException(snapshot.Error);
    }
}

runner.Register(new CompareArrayStep());   // 之后 JSON 里 Kind 写 compareArray 即可
```

`SequenceContext` 还提供 `ReadAsync(变量名, ct)`、`CreateAxis("A")` 与 `Scalar(快照, 索引)`，自定义步骤里可直接复用轴命令层，不必重新拼地址。

- 新变量：改 `tags.json`，或改 `TagCatalog.CreateDefault()` 让默认表跟上 GVL 变更。
- 新协议变体（FINS/UDP 已支持，选 `--protocol udp` 或界面"协议"下拉）。
- 新增轴：`AxisTags.Resolve` 按 `xA/xB` 前缀查找，命名沿用该前缀即可复用 `AxisControlService` 与轴面板。

## 9. 已验证内容

- 三个工程编译通过（0 错误 0 警告），.NET 10 / Windows 桌面运行时。
- v1.4.2.1 双端（WPF + Avalonia）编译 0 错误；Linux 版（Avalonia）在图形桌面实测变量监视页顶部“选中变量写入 / 脉冲（含新增变量）”卡片默认折叠只显示标题栏、点击“展开 ▾”显示写入/脉冲与新增变量表单、点击“收起 ▴”恢复折叠，下方变量表可见行数由展开时约 4 行增至折叠时 10 行以上；Windows 版（WPF）发布包冒烟启动正常。
- v1.4.2.0 双端（WPF + Avalonia）编译 0 错误；WPF 程序冒烟启动正常并在首次运行生成默认 `config/curve.json`（A/B 轴各 4 子图，变量由 `tags.json` 数组长度推导）。
- Linux 版（Avalonia，新增 `Fins.AvaloniaApp`）编译 0 错误 0 警告，发布 linux-x64 自包含单文件；在 Ubuntu 22.04 图形桌面实测连接模拟 FINS/TCP 服务、200 ms 轮询、实时曲线 2×2 子图绘制、页面切换后曲线继续刷新、运行日志落盘与四级着色均正常。
- 协议层改为开源库 **POmronFinsTCP.Net 3.4.1**（MIT，github.com/ping9719/OmronFinsTCP.Net），自建模拟 FINS/TCP 服务器验证 16 项：握手与节点分配、D/W 区字读写、位读写（读字取位）、LREAL 与 INT 数组字序、EM 区拒绝提示、轴命令时序（使能锁存、移动写反馈、齿轮联动）、测试序列全流程通过。
- 界面端到端联调：连接 → 轮询（周期 2 ms）→ 使能 → 下发目标位置 50/速度 25 → 移动到位置 → 反馈表刷新（见上方截图），后台程序同脚本 15 步全部通过、用时 0.62 s。
- 循环能力：`--repeat 3` 跑 A/B 0-100 往返 3 轮（每轮 1.22 s，26 步）全部通过；`--loop` 无限循环连续跑到第 3 轮仍在继续；界面内「轮数=0」运行 9 轮后点「取消」，状态显示 `已取消（完成 9 轮）`，轮次计数与停止均正常。
- **帧格式（以开源库实现为准）**：命令帧是 **12 字节 FINS 头**（ICF…SID 10 字节 + MRC/SRC 2 字节），参数紧随其后、**没有 MRES/SRES**；响应帧才是 14 字节头（多出 MRES/SRES），数据从第 15 字节开始，TCP 侧还要再加 8 字节 `FINS`+长度 前缀（即响应数据从第 30 字节开始）。
- 真机排错史（三轮「0x1005 帧头错误」后改为开源实现）：
  1. 自己按 16 字节响应头解析 → 真机回 `响应帧长度不足（14 字节）`，改为 14 字节头。
  2. 误以为命令帧也要补 MRES/SRES，导致请求变成 14 字节头 + 参数，PLC 判定帧头错误，稳定返回 **0x1005**。
  3. 区域码/节点也逐个试过（0x05 是错的，D 区是 0x82），仍未收敛；最终**放弃自写协议层，改为调用开源库**，上述帧格式与区域码全部以库内实现为准。
- 开源库的两点已知限制（已在代码里兜住，需知悉）：
  - `Link()` 会先做 ICMP ping，ping 不通直接返回 -1。若现场 PLC 禁 ping 但 9600 通，本程序会连不上——这是库的硬限制。
  - 内部收发是同步阻塞、Read 无超时；本程序把每次调用放到线程池并加超时，超时即关连接，避免界面卡死。
  - 位读写未走库的位区指令（0x02/0x31 各家解释不一致），改为「读整字 → 改位 → 写回」，因此**位写不是原子操作**，只适合点按钮这类同一个字由上位机独占的场合。
  - 不支持 EM 扩展区（库只实现 CIO/W/H/A/D），需要时请改用 D 区。

真实 PLC 上线前请按第 4 节核对区域映射，并确认 PLC 侧已启用 FINS/TCP（默认端口 9600）、目标节点号（一般取 IP 末位）。
