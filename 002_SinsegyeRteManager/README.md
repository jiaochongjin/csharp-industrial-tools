# SinsegyeRteManager 控制器管理工具 · 源码分发包

- 版本：v1.5.4.1
- 发布日期：2026-12-28
- 本次改动：移除工具栏“基本系统信息”按钮及对应的命令脚本。
- 关于页与联网更新：侧边栏末项改为“关于”页（应用图标、软件名、当前版本与发布日期）；新增“应用更新”联网更新（公共库 Tools.Wpf.Common 统一提供：检查更新 / 后台下载安装 / 三个更新开关 / 更新内容，公开仓库匿名检查无需令牌，开关存 config\update-options.json）；新增侧边栏“搜索页面”过滤并高亮命中，回车进入第一个匹配页、Esc 清空；点击“更新内容”按钮弹出窗口，可在顶部下拉框选择不同版本查看各版本更新内容；三个更新开关折叠在“应用更新”卡片的“更新选项”中，默认收起。
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 第三方库：SSH.NET 2026.0.1（SSH 通道）、WPF-UI 4.3.0、CommunityToolkit.Mvvm 8.4.2、Serilog 4.4.2 + Serilog.Sinks.File 8.0.0、ScottPlot.WPF 5.1.59（性能曲线，MIT）

## 一、包内结构

```text
SinsegyeRteManager-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色）
└─ SinsegyeRteManager/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ SinsegyeRteManager.sln       解决方案（含公共库共 2 个项目）
      ├─ App.xaml / App.xaml.cs       启动、依赖注入、主题与日志初始化
      ├─ Assets/app.ico, app.png      应用图标（同名覆盖即可替换）
      ├─ Resources/amidelnx_64        写入 SN 前自动上传到控制器的必要文件
      ├─ Views/Pages/                 RTE 服务、DEB 安装、资产信息写入、CPU 分配、性能监控、运行日志、关于
      ├─ Views/Controls/              CPU / 内存总览曲线、各核心占用率曲线（ScottPlot）
      ├─ ViewModels/                  MainViewModel（连接、终端、各页命令）、PerformanceMonitorViewModel、CoreUsageChartViewModel
      ├─ Services/                    SSH、命令执行、脚本组装、主题、对话框、剪贴板、ICpuMonitorService
      ├─ Models/                      连接参数、CPU 核心选项、性能采样数据
      ├─ Infrastructure/              设置持久化、主题、文件夹选择、Monitoring（CpuMonitorService 采样、/proc 与 Xenomai 解析）
      ├─ Behaviors/                   PasswordBox 绑定辅助
      └─ Converters/                  值转换器
```

> `SinsegyeRteManager.csproj` 通过 `..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，**`000_Shared` 与 `SinsegyeRteManager` 必须保持同级目录**。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `SinsegyeRteManager-v1.5.4.1\` 文件夹：`SinsegyeRteManager.exe` 双击即用，无需安装 .NET 运行时。整个版本文件夹拷走即可运行。

## 三、源码编译

```powershell
dotnet build .\SinsegyeRteManager\source\SinsegyeRteManager.sln -c Release

dotnet publish .\SinsegyeRteManager\source\SinsegyeRteManager.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true
```

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（主机、用户名、端口、主题、日志目录、日志筛选状态、性能监控刷新间隔） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\SinsegyeRte-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不存明文密码：连接密码只在运行时内存中使用，配置文件不保存口令。

## 五、使用前提

- 目标控制器需开放 **SSH（默认 22 端口）** 且账号具备 `sudo` 权限（重启 / 停止服务、写入 SN 需要）。
- 写入 SN 前会检查 `/home/<用户>/amidelnx_64` 是否存在，不存在则用包内 `Resources\amidelnx_64` 自动上传并授权，无需手工准备。
- DEB 安装、服务重启等操作会实际改动控制器状态，操作前请确认处于允许的调试窗口。
- 性能监控通过 SSH 只读执行命令，依赖 Linux 控制器提供 `/proc/stat`、`/proc/meminfo`、`/proc/xenomai/sched/stat` 以及 `nproc`（缺失时回退 `/proc/cpuinfo`）；`/proc/xenomai/sched/stat` 不可读时各核心占用率自动回退 `/proc/stat` 并在日志中提示。

## 六、功能说明

v1.5.2.3 性能监控页：先通过 SSH 读取 CPU 核心数量，再按核心数量动态创建各核心占用率曲线；CPU 总占用率来自 `/proc/stat`；内存占用按控制器 `free -h` 的“已用”口径计算（已用 = `MemTotal − MemFree − Buffers − Cached − SReclaimable`），与 `free -h` 显示一致；各核心占用率按 Xenomai 实时域 `/proc/xenomai/sched/stat` 统计（核心占用率 = 100% − `[ROOT/n]` 的 %CPU，读取不到时回退 `/proc/stat`）。当前值汇总栏直接列出每个核心的实时占用率，各核心曲线卡片位于总览曲线之前，页面高度约束到导航视口、滚轮可正常滚动；各核心曲线纵轴底部留 2 个百分点，0.0% 曲线也能清楚显示。刷新间隔 200–60000 ms 可设并持久化，监控中修改即时生效。

完整功能与框架说明见 `SinsegyeRteManager\软件功能说明.html`。
