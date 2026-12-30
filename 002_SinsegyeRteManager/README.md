# SinsegyeRteManager 控制器管理工具 · 源码分发包

- 版本：v1.6.2.6
- 发布日期：2026-12-30
- 本次更新（v1.6.2.6，Bug 更新）：界面文案精简：删除主界面与各功能页（Debian 安装、资产信息、CPU 绑定、RTE 服务、性能监控、远程桌面、日志、关于）的说明性副标题、静态 Tooltip 与长操作指引，隐藏安装流程/写入说明/应用规则/安全提示等说明卡片并让主要信息卡片占满整行；关于页删除技术栈与应用介绍并启用紧凑更新面板；日志、远程连接与性能监控状态精简为必要状态，保留控件标签、状态/进度、错误原因、版本与更新信息。
- 上一版更新（v1.6.2.5，Bug 更新）：修复应用更新下载长时间卡在 0% 或下载到 95% 后提示“所有下载源均失败”的问题——公共下载器新增并优先使用实测高速的备用镜像 `https://gh-proxy.org/`，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。
- v1.6.2.4 改动：性能监控页“监控控制”区域“读取核心数 / 刷新间隔输入框 / 开始监控 / 停止监控 / 清空曲线”及刷新间隔提示文字补充统一间距——控件之间横向 8px、换行后的上下两行之间纵向 8px，修复窗口较窄换行时“停止监控”“清空曲线”与上一行控件紧贴的问题。
- v1.6.2.3 改动：接入全局共享 UpdateManager——启动后按“自动检查”开关只在后台检查一次，进入或返回“关于”页只显示缓存结果，不重复请求 GitHub；检查结果、下载任务与进度跨页面保持，切换页面下载不中断；下载失败明确显示原因并提供重试（尽量断点续传）；侧边栏“关于”项新增更新状态指示点（新版本 / 下载中 / 待安装，配 Tooltip 与无障碍文字）；退出软件时释放更新任务。
- v1.6.2.2 改动：侧边栏“命令行终端”页面命令输入框下方新增红色警示提示“请勿输入 sudo reboot命令，此命令会重启Linux系统”（警示图标 + 警示文字），提醒避免误操作重启控制器 Linux 系统。
- v1.6.2.1 改动：“命令行终端 / 实时日志”改为侧边栏“命令行终端”功能页（点击左侧导航或按 Ctrl+` 进入，在内容区直接查看实时日志与执行手动命令）；移除标题栏“终端”按钮与独立终端窗口；侧边栏新增“命令行终端”导航项与搜索关键词，快捷键顺延为 Ctrl+1..9。
- v1.6.2.0 改动：命令行终端从主窗口底部移出为独立窗口（本版改为侧边栏功能页，独立窗口已移除）。
- v1.6.1.1 改动：修复远程桌面页 SSH 已连接但 SFTP 状态胶囊仍显示“未连接”的问题；修复远程桌面连接后白屏（透明输入控件遮挡）以及全屏时左侧导航栏未隐藏的问题。
- v1.6.1.0 改动：新增“远程桌面”功能页（VncLib / RFB，VNC 目标 IP 与密码沿用顶部 SSH 设置，仅填写 VNC 端口，默认 5900），支持鼠标 / 键盘 / 中文输入、组合键、缩放 / 适应窗口 / 全屏（F11 / Esc）；新增 SFTP 文件传输（沿用 SSH 连接，支持单文件与文件夹递归上传，远端目录默认 /home/用户名/Downloads）；侧边栏新增“远程桌面”导航项。
- v1.6.0.2 改动：统一连接状态配色——已连接=绿色、未连接=灰色、连接中=黄色、连接失败=红色；主窗口右上状态胶囊底色、边框与状态文字同色系，RTE 服务页当前连接标题同步使用状态色；连接失败与自动重连失败/停止时保留“连接失败”状态显示，不再与未连接混淆。
- v1.6.0.1 改动：性能监控页将“控制器硬件信息”卡片调整到内容区最上方，作为页面第一张卡片显示；其下依次为并排等宽等高的“监控控制 / 当前值”双卡、各核心占用率曲线与 CPU / 内存总览曲线。
- v1.6.0.0 改动：按最新项目说明的 Apple Design Skill 强化规范整体升级界面——半透明材质窗口与预着色径向环境光（无实时 BlurEffect）、卡片 Performance 小半径阴影、Apple 灰阶色板与高对比度系统语义色；页面统一 28px 边距、30px 大标题 + 13px 说明、28px 圆角卡片、18px 内嵌分组、32px 图标芯片与胶囊标签；按钮 / 输入框 / 下拉框 / 复选框统一 26px 高度与圆角 10px，同一栏控件保留间距；并排卡片等宽等高、底边对齐并保留 20px 固定间隙；顶部 SSH 连接卡片合并为单行紧凑布局、底部终端高度压缩，7 个导航项在默认窗口完整可见；导航搜索占位“搜索”+ 折叠图标按钮、Ctrl+F 聚焦、回车进入、Esc 清空、Ctrl+1..7 快捷切页，导航项缓存 + Transition=None + 页面 0.30s 淡入上移动效；统一 2px 焦点环；修复“关于”页版本号显示滞后，改为动态读取程序集版本与发布日期。
- v1.5.5.1 改动：按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。
- v1.5.5.0 改动：性能监控页新增“控制器硬件信息”卡片——连接成功后自动通过 SSH 只读读取并显示 CPU 型号、架构、厂商、核心与线程、主频、缓存、操作系统、内核版本与内存容量，支持“重新读取”手动刷新及自动重连后刷新；性能监控页顶部控制卡与当前值卡改为并排等宽等高布局（中间 20px 间隙、底边对齐）；硬件信息卡片只放在性能监控页，“关于”页保持软件关于与更新入口。
- 关于页与联网更新：侧边栏末项为“关于”页（应用图标、软件名、当前版本与发布日期动态读取）；“应用更新”联网更新由公共库 Tools.Wpf.Common 统一提供（检查更新 / 后台下载安装 / 三个更新开关 / 更新内容，公开仓库匿名检查无需令牌，开关存 config\update-options.json）；查看各版本更新内容可弹窗切换；三个更新开关折叠在“更新选项”中默认收起。
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 第三方库：SSH.NET 2026.0.1（SSH / SFTP 通道）、VncLib 2.0.0（远程桌面 RFB）、WPF-UI 4.3.0、CommunityToolkit.Mvvm 8.4.2、Serilog 4.4.2 + Serilog.Sinks.File 8.0.0、ScottPlot.WPF 5.1.59（性能曲线，MIT）

## 一、包内结构

```text
SinsegyeRteManager-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色、应用更新面板）
└─ SinsegyeRteManager/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ SinsegyeRteManager.sln       解决方案（含公共库共 2 个项目）
      ├─ App.xaml / App.xaml.cs       启动、依赖注入、主题与日志初始化
      ├─ Assets/app.ico, app.png      应用图标（同名覆盖即可替换）
      ├─ Resources/amidelnx_64        写入 SN 前自动上传到控制器的必要文件
      ├─ Views/Pages/                 RTE 服务、DEB 安装、资产信息写入、CPU 分配、性能监控、远程桌面（VNC / SFTP）、命令行终端、运行日志、关于
      ├─ Views/Behaviors/             PageMotion（页面入场动效：0.30s 淡入 + 6px 上移，尊重系统动画设置）
      ├─ Views/Controls/              CPU / 内存总览曲线、各核心占用率曲线（ScottPlot）
      ├─ ViewModels/                  MainViewModel（连接、终端、各页命令）、PerformanceMonitorViewModel、CoreUsageChartViewModel
      ├─ Services/                    SSH、命令执行、脚本组装、主题、对话框、剪贴板、ICpuMonitorService、IHardwareInfoService
      ├─ Models/                      连接参数、CPU 核心选项、性能采样数据、ControllerHardwareInfo
      ├─ Infrastructure/              设置持久化、Theme（ThemePalette + ApplePalette 强化色板 / 环境光 / Performance 阴影 + HighContrastPalette 高对比度语义色）、文件夹选择、Monitoring（CpuMonitorService 采样、/proc 与 Xenomai 解析；HardwareInfoService 读取 CPU / 系统 / 内存硬件信息）
      ├─ Behaviors/                   PasswordBox 绑定辅助
      └─ Converters/                  值转换器
```

> `SinsegyeRteManager.csproj` 通过 `..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，**`000_Shared` 与 `SinsegyeRteManager` 必须保持同级目录**。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `SinsegyeRteManager-v1.6.2.6\` 文件夹：`SinsegyeRteManager.exe` 双击即用，无需安装 .NET 运行时。整个版本文件夹拷走即可运行。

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
| 配置（主机、用户名、端口、主题、日志目录、日志筛选状态、性能监控刷新间隔、远程桌面 VNC 端口、SFTP 远端目录） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\SinsegyeRte-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不存明文密码：连接密码只在运行时内存中使用，配置文件不保存口令；远程桌面 VNC 与文件传输 SFTP 直接沿用顶部 SSH 连接的主机、用户名和密码，仅保存 VNC 端口（默认 5900）与 SFTP 远端目录（默认 /home/用户名/Downloads）。

## 五、使用前提

- 目标控制器需开放 **SSH（默认 22 端口）** 且账号具备 `sudo` 权限（重启 / 停止服务、写入 SN 需要）。
- 写入 SN 前会检查 `/home/<用户>/amidelnx_64` 是否存在，不存在则用包内 `Resources\amidelnx_64` 自动上传并授权，无需手工准备。
- DEB 安装、服务重启等操作会实际改动控制器状态，操作前请确认处于允许的调试窗口。
- 性能监控通过 SSH 只读执行命令，依赖 Linux 控制器提供 `/proc/stat`、`/proc/meminfo`、`/proc/xenomai/sched/stat` 以及 `nproc`（缺失时回退 `/proc/cpuinfo`）；`/proc/xenomai/sched/stat` 不可读时各核心占用率自动回退 `/proc/stat` 并在日志中提示。

## 六、功能说明

界面（v1.6.0.0 起，按最新 Apple Design Skill 强化规范）：FluentWindow 半透明材质窗口 + 半透明 Chrome 标题栏 / 状态栏，背景使用预着色径向渐变环境光（GlowA / GlowB，不使用实时 BlurEffect）；深 / 浅两套 Apple 灰阶色板（不使用纯黑 / 纯白），卡片圆角 28px、内边距 24px、内嵌分组圆角 18px、分组图标芯片 32px、胶囊标签、卡片阴影 BlurRadius 18 / ShadowDepth 4 / Performance；页面统一 28px 边距、30px 粗体大标题 + 13px 说明；按钮 / 输入框 / 密码框 / 下拉框 / 复选框统一 26px 高度与圆角 10px，同一栏控件保留间距；并排卡片统一等宽等高、底边对齐并保留 20px 固定间隙列；默认 1360×880 窗口下顶部 SSH 连接卡片为单行紧凑布局、9 个导航项完整可见（RTE 服务操作 → 安装 DEB 包 → 资产信息写入 → CPU 分配（GRUB）→ 性能监控 → 远程桌面 → 命令行终端 → 运行日志 → 关于）；导航搜索框占位“搜索”并支持折叠图标按钮、Ctrl+F 聚焦、回车进入、Esc 清空、Ctrl+1..9 快捷切页、Ctrl+` 直达命令行终端；导航项缓存 + Transition=None + 页面 0.30s 淡入上移动效；统一 2px 强调色焦点环，Windows 高对比度时自动切换系统语义色并关闭 Mica 与卡片阴影；主题切换（深色 / 浅色 / 跟随系统，默认跟随系统）时色板、阴影与图表配色同步刷新。

连接状态配色（v1.6.0.2 起，按最新项目说明统一）：已连接=绿色、未连接=灰色、连接中=黄色、连接失败=红色；主窗口连接状态胶囊底色与边框同步，状态文字与 RTE 服务页当前连接标题使用同色系；连接失败及自动重连失败/停止保持红色失败态。
各页面布局：RTE 服务操作为左右并排等宽等高的“服务操作”与“当前连接与安全提示”卡片；安装 DEB 包为上方选择安装包卡 + 下方并排的操作步骤 / 说明卡；资产信息写入为上方写入资产信息卡 + 下方并排的当前资产信息 / 写入说明卡；CPU 分配为上方 CPU 实时核分配卡 + 下方并排的参数预览 / 应用规则卡；性能监控页顶部为“控制器硬件信息”卡片（置顶第一张，连接后自动读取），其下为并排等宽等高的监控控制卡与当前值卡（当前值逐行显示各核心实时占用率），再往下为各核心曲线卡与 CPU / 内存总览曲线卡；运行日志为单张主视觉卡片（日志目录工具栏、当前日志文件信息、单行筛选栏、实时日志列表）；远程桌面页上方为紧凑 VNC 连接设置（仅填 VNC 端口，状态胶囊与缩放 / 适应窗口 / 全屏），下方为填充式远程画面区与可折叠 SFTP 文件传输面板（上传单个文件或整个文件夹）；命令行终端为侧边栏独立功能页，展示实时日志、最近一次退出码徽标、复制全部 / 清空、命令输入框与“执行”按钮（回车执行、↑↓ 翻历史，连接后自动聚焦），输入框下方显示红色安全提示“请勿输入 sudo reboot命令，此命令会重启Linux系统”；关于页为软件信息卡（当前版本 / 发布日期动态读取）+ 应用更新卡 + 功能说明卡（能力摘要 + 折叠的“使用说明与限制”）。控制器硬件信息卡片仅位于性能监控页，“关于”页保持软件关于与更新入口。内存已用按控制器 `free -h` 口径计算，各核心占用率按 Xenomai 实时域 `/proc/xenomai/sched/stat` 统计。完整功能与框架说明见 `SinsegyeRteManager\软件功能说明.html`。
