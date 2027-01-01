# OmronFinsTest 欧姆龙 FINS 变量测试台 · 源码分发包

- 版本：v1.4.7.4（正式版；Windows WPF 与 Linux Avalonia 双端同步）
- 发布日期：2027-01-01
- 本次更新（v1.4.7.4，Bug 更新）：按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；环境光同步强调色，保留柔和卡片阴影；参数表单、日志与表格维持紧凑布局。Windows WPF 与 Linux Avalonia 双端同步。
- 上一版更新（v1.4.7.3，Bug 更新，双端同步）：侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字 `#A8DDF0` / `#063B4C`，深色深青蓝底亮青字 `#17506B` / `#9DEBFF`，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。
- 上一版更新（v1.4.7.2，Bug 更新，双端同步，正式版）：随包 A/B 轴测试序列配置迁移到 `config/sequences/`（`轴A 0-100 往返循环.json`、`轴B 0-100 往返循环.json`）并统一由 `config/test-sequence-library.json` 清单加载，与新建的 C/D… 序列保持一致；A/B 脚本规范化为当前流程图 JSON 格式，根目录旧版 `test-sequence-A/B.json` 不再随包保留；序列库清单统一保存正斜杠相对路径，跨平台路径解析一致。
- 上一版更新（v1.4.7.1，Bug 更新，双端同步，测试版本）：测试序列页未编辑时不再显示“测试序列列表”占位卡片，页边距与标题间距统一为其他页面规范；序列卡片右键菜单支持“编辑 / 重命名 / 删除”，点击“编辑”直接弹出独立流程编辑窗口（支持 F11 全屏 / Esc 关闭），重命名写回 JSON，删除确认后移除卡片并删除对应文件；卡片与编辑窗口“停止”按钮后显示运行次数和当前步骤。
- 上一版更新（v1.4.7.0，功能新增，双端同步，测试版本）：测试序列改为动态卡片库——可点击顶部“新建序列”输入自定义名称创建任意多个序列（自动分配 A/B/C/D… 轴代号），也可点击“打开序列”把已有 JSON 加入列表；新建序列保存到 `config/sequences/`，序列清单保存到 `config/test-sequence-library.json`，启动时自动恢复卡片（旧版 `config/test-sequence-A/B.json` 自动显示为卡片）；已创建序列以卡片展示，卡片上直接提供“运行 / 停止”，无需打开编辑画布即可启动或停止；默认只显示序列卡片列表，不显示流程图画布，右键点击卡片并选择“编辑”才展开对应流程图（卡片高亮“正在编辑”），编辑器工具条新增“返回列表”收起画布。
- 上一版更新（v1.4.5.5，Bug 更新，Windows WPF）：应用更新下载目录支持两种选择：默认仍下载到原目录 `%LOCALAPPDATA%\OmronFinsTest\updates\v版本\`；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 `config/update-options.json`，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。
- 上一版更新（v1.4.5.4，Bug 更新，Windows WPF 与 Linux Avalonia 双端同步）：连接成功后连接参数灰显锁定：服务器 IP、端口、协议、目标节点、本机节点、轮询周期、自动重连开关及重连间隔/次数在点击连接进入连接中即灰显禁用，连接成功及断线自动重连期间保持灰色不可修改，手动断开或首次连接失败后恢复可编辑；该规则已写入项目说明，作为所有软件统一的界面规范。
- 上一版更新（v1.4.5.3，Bug 更新，Windows WPF 与 Linux Avalonia 双端同步）：界面文案精简：隐藏连接区与各功能页说明性副标题、静态操作指引和长提示，测试序列画布提示、日志页与地址诊断页说明精简为必要状态；关于页删除应用介绍与整块功能说明，应用更新面板启用紧凑显示；曲线监控、自动重连、变量读写等状态文案改为简短事实，保留必要控件标签、状态/进度、错误原因、版本与更新信息。
- 上一版更新（v1.4.5.2，Bug 更新，Windows WPF）：修复应用更新下载到 95% 左右后提示“所有下载源均失败”或长时间无进度的问题——公共下载器新增并优先使用实测高速的备用镜像 `https://gh-proxy.org/`，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。
- 上一版更新（v1.4.5.1，Bug 更新）：修复侧边栏折叠后搜索图标消失（折叠态保留 36×36 搜索图标按钮，点击展开并自动聚焦搜索框；补充 Ctrl+F 快捷键；展开态占位文字统一为“搜索”）；修复测试序列页与其它页面不一致、左侧及两侧大块空白的问题：普通模式设计画布由固定 1080×520 改为按可用区域动态等比缩放并铺满宽高，窗口缩放和侧边栏展开/折叠时自动贴合内容区并重新适应视图，控件仍随窗口等比缩小，编辑器全屏保持 1600×900（Windows WPF 与 Linux Avalonia 双端同步）。
- 上一版更新（v1.4.5.0，功能新增）：测试序列编辑器三项改进（Windows WPF 与 Linux Avalonia 双端同步）：① 画布支持右键节点/连线弹出删除菜单（删除节点 / 删除连线），无需先选中即可删除并即时刷新节点编号、连线与提示；② 节点属性「变量名」由手动输入改为下拉选择，选项实时来自变量监视页变量表，变量监视增删变量后下拉选项同步刷新，旧序列中不在变量表的变量保留原值；③「写变量」节点支持一次写入多个变量：属性面板可「+ 添加变量」逐行增加「变量名下拉 + 值」并可删除多余行（至少保留 1 行），执行器逐项写入并逐项回读校验，序列 JSON 新增 writes 列表持久化并兼容旧版单变量字段。
- 上一版更新（v1.4.4.1，Bug 更新）：Windows（WPF）接入全局共享 UpdateManager——启动后按“自动检查”开关只在后台检查一次，进入或返回“关于”页只显示缓存结果，不重复请求 GitHub；检查结果、下载任务与进度跨页面保持，切换页面下载不中断；下载失败明确显示原因并提供重试（尽量断点续传）；更新过程日志同时落文件并进入“运行日志”页列表；侧边栏“关于”项新增更新状态指示点（新版本 / 下载中 / 待安装，配 Tooltip 与无障碍文字）；退出软件时释放更新任务。测试序列修复双输出分支端口（判定通过/不通过、等待满足/超时）拖动连线被误判为“节点不能连接自身”的问题（Windows WPF 与 Linux Avalonia 同步）。
- 上一版更新（v1.4.4.0）：测试序列页新增软件内“全屏”按钮（隐藏连接设置卡、侧边栏导航与状态栏，仅保留标题栏，编辑器画布 1600×900 整体放大，Esc/F11 退出恢复）；测试序列流程改为竖向紧凑布局（3 列 × 7 行列优先，输入在顶部、输出在底部，连线从底部输出竖直连到下一节点顶部输入，端口命中区 24px 并支持松手在目标节点卡片上自动接入输入），连线完成改用 Nodify 官方 StartedCommand / CompletedCommand 参数传递，修复拖动连线提示“节点不能连接自身”而连不上的问题；等待条件（waitUntil）节点升级为 1 进 2 出（底部左绿点满足 / 右红点超时双输出，超时 ms=0 表示一直等待直到条件满足或取消），与判定节点统一按分支节点校验和执行；旧测试序列 JSON 自动迁移横向布局和等待条件 out 到满足端口并规范化。
- 上一版更新（v1.4.3.0）：测试序列页重做为可拖拽节点 + 连线的流程图编辑器（Nodify 7.3.0 / Nodify.Avalonia 2.0.0，MIT）：画布为 4 列 × 5 行行优先网格（从左到右执行、换行正交回折），节点为自定义圆角卡片（类型徽标 + 标题 + 编号 + 单行摘要），连线为细线正交回折、失败分支红色；左侧步骤库提供写变量 / 按钮脉冲 / 延时 / 等待条件 / 判定 / 日志六种节点，可拖入画布或点击「+」一键追加，加载 / 切轴 / 添加后自动适配画布，并新增「适应视图」按钮与「滚轮缩放 · Shift+Home 适配」提示；判定（assert）节点为 1 进 2 出（右侧上方绿点「通过」、下方红点「不通过」），不通过分支未连线时判定不通过终止本轮并报错，已连线则继续执行不通过分支，普通节点仍为 1 进 1 出；旧版线性 JSON 自动升级为 4 列流程图格式并保存回 `config/test-sequence-A/B.json`。测试序列页采用固定设计画布等比缩放，窗口缩小 / 放大时整页控件同步缩放不裁切，按 F11 可切换最大化 / 还原；轴 A/B 独立可并行、断线取消后需手动重启等运行行为保持不变。
- 上一版更新（v1.4.2.1）：变量监视页顶部“选中变量写入 / 脉冲（含新增变量）”整张卡片支持展开 / 收起，默认折叠只保留标题栏，下方变量表显示更多行；点击“展开 ▾”显示写入 / 脉冲与新增变量表单，点击“收起 ▴”恢复折叠，Windows（WPF）与 Linux（Avalonia）双端同步。
- 上一版更新（v1.4.2.0）：Windows（WPF）与 Linux（Avalonia）双端同步更新：变量监视页新增“新增变量”表单与“删除选中”按钮，可手动增删变量并保存到 `config/tags.json`（删除变量时同步移除曲线配置中的引用）；实时曲线新增监控变量配置 `config/curve.json`，可在界面选择变量与子图手动添加/删除监控变量，默认配置保持原有 A/B 轴 2×2 四图（定位按钮回读、位置、反馈速度、轴状态）。
- 上一版更新（v1.4.1.0）：Linux 版（Avalonia）主界面新增 CPU 核心绑定（默认 `2,3`，保存到 `config/connection.json` 的 `CpuCores`），Windows 版同步版本号。
- 上一版更新（v1.4.0.0）：按最新项目说明对齐 NetScan v1.2.1.0 Apple 强化界面基线（Windows WPF 与 Linux Avalonia 同步）：页面大标题 30px Bold、主内容卡片 28px 圆角 / 固定 20px 间距、32×32 图标胶囊 + 15px 半粗标题、细描边胶囊标签、18px 圆角内嵌分组与信息条、柔和阴影与径向渐变环境光、统一调色板与字体；新增连接状态统一配色（已连接=绿、未连接=灰、连接中=黄、连接失败/参数错误=红，状态胶囊圆点与文字同色）；默认连接 IP 调整为 `192.168.1.200`。
- 上一版修复（v1.3.0.1）：修复全新目录仅拷贝可执行文件启动时测试序列页提示“找不到测试序列文件 / 缺少序列文件”。默认测试序列脚本（`test-sequence-A.json`、`test-sequence-B.json`、`test-sequence-axisA-once.json`）已内嵌进 Windows / Linux 可执行文件，首次运行缺少脚本时自动生成到 `config/`（已有脚本不覆盖）；分发包目录与 Linux 压缩包同样随包附带 `config/` 内三份默认脚本。
- 跨平台（v1.3.0.0 起）：Windows 版使用 WPF 界面（`Fins.TestApp`），Linux 版使用 Avalonia 跨平台界面（`Fins.AvaloniaApp`），两平台共用 `Fins.Core` 核心库与同一份更新记录（当前版本号均为 v1.4.7.0；v1.4.7.0 起测试序列为动态卡片库、卡片直接运行/停止、右键编辑展开画布，双端同步），功能与界面规范对齐。
- Linux 版功能：左侧侧边栏导航（轴控制 / 实时曲线 / 变量监视 / 地址诊断 / 测试序列 / 运行日志 / 关于，内置页面搜索与命中高亮）、顶部连接设置卡、底部最新日志状态栏；深 / 浅 / 跟随系统三套主题；**CPU 核心绑定（默认 2,3，保存到配置）**；A/B 双轴控制与反馈表；测试序列为可拖拽节点与连线的流程图编辑器（Nodify），A/B 独立流程图可并行运行，支持全屏 / 等比缩放，断线取消且重连后不自动恢复；ScottPlot 2×2 实时曲线（开始 / 停止监控、监控时间、清空曲线、自动跟随、监控变量可在界面增删并保存到 `config/curve.json`、峰值保留降采样）；变量监视可在界面手动增删变量并保存到 `config/tags.json`；变量读写 / 脉冲、地址诊断；四级日志落盘、筛选与关键字高亮；日志目录切换；关于页与更新记录。
- 既有功能（双端一致）：Apple 强化卡片界面、标题栏绑定软件名 / 英文名 / 版本号、侧边栏搜索、关于页联网检查更新与更新内容弹窗、A/B 双轴等宽双卡、测试序列流程图（节点拖拽 / 连线 / 全屏缩放，A/B 独立并行）、2×2 实时曲线（开始/停止监控、监控时间、清空曲线）、连接状态统一配色、日志筛选与关键字高亮。
- 目标框架：.NET 10（Windows 界面 `net10.0-windows`，Linux 界面 `net10.0`，核心库与后台程序 `net10.0`）
- 第三方库：POmronFinsTCP.Net 3.4.1（FINS）、WPF-UI 4.3.0 / Avalonia 12.1.2、ScottPlot.WPF / ScottPlot.Avalonia 5.1.59、Serilog 4.4.2 + Serilog.Sinks.File 8.0.0、Nodify 7.3.0（WPF）/ Nodify.Avalonia 2.0.0（MIT，测试序列流程图）

## 一、包内结构

```text
OmronFinsTest-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共 WPF 库（滚轮行为、日志、关键字高亮、主题色、联网更新）
└─ OmronFinsTest/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ OmronFinsTest.sln            解决方案（Windows WPF + 核心库 + 后台程序 + Linux Avalonia）
      ├─ README.md                    技术说明：变量表、序列格式、地址映射、Linux 构建、排错记录
      ├─ docs/                        界面截图
      └─ src/
         ├─ Fins.Core/                协议与业务核心库（无 UI 依赖，net10.0）
         ├─ Fins.TestApp/             Windows WPF 测试界面（输出 OmronFinsTest.exe）
         ├─ Fins.BackendHost/         控制台后台程序（脚本 / 交互两种模式）
         └─ Fins.AvaloniaApp/         Linux 跨平台 Avalonia 测试界面（输出 OmronFinsTest）
```

> `Fins.TestApp.csproj` 通过相对路径 `..\..\..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，因此 **`000_Shared` 与 `OmronFinsTest` 必须保持同级目录**。Linux 版 `Fins.AvaloniaApp` 只引用同仓库的 `Fins.Core`，无额外共享库依赖。

## 二、直接运行（免安装）

- **Windows（WPF）**：`OmronFinsTest-v1.4.7.0\OmronFinsTest.exe` 双击即用，无需安装 .NET 运行时；后台批处理用 `Fins.BackendHost.exe`。
- **Linux（Avalonia）**：`OmronFinsTest-v1.4.7.0-linux-x64\` 目录内含可执行文件 `OmronFinsTest` 与随包 `config\`（测试序列页默认显示序列卡片列表，可新建、打开、直接运行/停止或右键编辑），整个目录拷到目标机器后：

压缩包已写入 `OmronFinsTest` 的可执行权限，在图形文件管理器中解压后双击即可运行；若通过 U 盘 / 共享目录等方式复制导致权限丢失，在终端执行：

```bash
chmod +x OmronFinsTest
./OmronFinsTest
```

  需图形桌面环境（X11 / Wayland）与中文字体（如 `fonts-noto-cjk`）；程序为 linux-x64 自包含单文件，无需安装 .NET 运行时。

## 三、源码编译

环境要求：Windows 10/11 + .NET 10 SDK（Linux 版可在 Windows 上交叉编译发布，或在 Linux 上直接编译）。

```powershell
# 编译 Windows 全部（WPF 界面 + 核心库 + 后台程序）
dotnet build .\OmronFinsTest\source\OmronFinsTest.sln -c Release

# Windows WPF 界面：自包含单文件
dotnet publish .\OmronFinsTest\source\src\Fins.TestApp\Fins.TestApp.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

# Linux Avalonia 界面：linux-x64 自包含单文件（在 Windows 或 Linux 均可执行）
dotnet publish .\OmronFinsTest\source\src\Fins.AvaloniaApp\Fins.AvaloniaApp.csproj -c Release -r linux-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false

# 后台程序
dotnet publish .\OmronFinsTest\source\src\Fins.BackendHost\Fins.BackendHost.csproj -c Release -r win-x64 --self-contained true
```

## 四、运行时文件位置

| 内容 | Windows（WPF） | Linux（Avalonia） |
| --- | --- | --- |
| 变量表 / 连接记忆 / 测试序列 | `<软件目录>\config\`（含界面增删后自动保存的 `tags.json`、首次启动生成的 `curve.json`；测试序列卡片清单 `test-sequence-library.json`，新建序列保存在 `config\sequences\`） | `<程序目录>/config/` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\FinsTest-yyyyMMdd.log` | `<程序目录>/FinsTest-yyyyMMdd.log` |
| 日志存储目录与筛选状态 | `config\connection.json` | `config/connection.json` |

程序不写注册表，整个目录拷走即可运行。

## 五、使用前提

- 目标 PLC 需启用 **FINS/TCP（默认 9600 端口）**，节点号一般取 IP 末位。
- 所用开源库 `Link()` 会先 ICMP ping 目标，**PLC 禁 ping 时无法连接**（库的硬限制）。
- 位读写采用“读整字 → 改位 → 写回”，不是原子操作，只适合上位机独占的按钮类变量。
- 变量表按 D 区换算，若现场 `%M` 映射到 W 区，改 `config\tags.json` 的 `Area`。

## 六、功能说明

见 `OmronFinsTest\软件功能说明.html`；变量映射、序列步骤格式、Linux 构建与发布、排错记录等技术细节见 `OmronFinsTest\source\README.md`。
