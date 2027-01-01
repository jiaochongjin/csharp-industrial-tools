# NetScan 局域网扫描工具 · 源码分发包

- 版本：v1.2.2.6（正式版）
- 发布日期：2027-01-01
- 本次更新（v1.2.2.6，Bug 更新）：按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；环境光同步强调色，保留柔和卡片阴影；参数表单、日志与表格维持紧凑布局。
- 上一版更新（v1.2.2.5，Bug 更新）：侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字 `#A8DDF0` / `#063B4C`，深色深青蓝底亮青字 `#17506B` / `#9DEBFF`，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。
- 上一版更新（v1.2.2.4，Bug 更新，正式版）：应用更新下载目录支持两种选择：默认仍下载到原目录 `%LOCALAPPDATA%\NetScan\updates\v版本\`；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 `config\update-options.json`，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。
- 上一版更新（v1.2.2.3，Bug 更新）：连接成功后连接参数灰显锁定：远程桌面页 VNC 目标 IP、端口、密码与 SFTP 目标 IP、端口、用户名、密码在各自连接中/已连接期间灰显不可修改，手动断开或失败后恢复；VNC 与 SFTP 共用目标 IP 时任一连接占用期间共享 IP 锁定；远端目录仅在上传/连接过程中临时禁用，连接成功后可继续修改上传目录。该规则已写入项目说明，作为所有软件统一的界面规范。
- 上一版更新（v1.2.2.2，Bug 更新）：移除各页面副标题、说明性提示、长 ToolTip、空状态第二步引导和关于页功能说明整块内容，只保留必需的控件标签、状态、进度与错误信息；“应用更新”卡片在 NetScan 中以紧凑模式显示（公共面板新增 `ShowHints` 开关，隐藏说明文字与按钮悬停提示）。
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 界面库：WPF-UI 4.3.0　MVVM：CommunityToolkit.Mvvm 8.4.2　日志：Serilog 4.4.2　远程桌面：VncLib 2.0.0　文件传输：SSH.NET 2026.0.1

## 一、包内结构

```text
NetScan-源码分发包/
├─ README.md                         本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/              公共库（多软件共用）
│     ├─ Behaviors/ScrollViewerHelper.cs        滚轮优先滚动鼠标下的控件
│     ├─ Controls/HighlightTextBlock.cs         日志/导航关键字命中高亮
│     ├─ Logging/FileLogService.cs              按天滚动文件日志
│     ├─ Logging/LogEntry.cs                    日志条目模型
│     └─ Themes/CommonThemePalette.cs           公共主题色
└─ NetScan/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/                        主程序工程（MVVM 分层）
      ├─ NetScan.sln                 解决方案（含主程序 + 公共库 2 个项目，VS 双击即可打开）
      ├─ NetScan.csproj
      ├─ App.xaml / App.xaml.cs      启动、依赖注入、主题初始化
      ├─ Assets/app.ico, app.png     应用图标（同名覆盖即可替换）
      ├─ Views/                      窗口与页面：设备发现、端口扫描、远程桌面（VNC / SFTP）、运行日志、关于
      │  └─ Behaviors/PageMotion.cs  页面进入淡入上移动效（遵循系统减少动态效果）
      ├─ ViewModels/                 MainViewModel（界面状态与命令）
      ├─ Services/                   服务接口定义（日志等服务）
      ├─ Core/                       模型、子网计算、端口目录与端口表达式解析
      └─ Infrastructure/             扫描、端口探测、网卡枚举、配置、主题等实现
                                      （主题：ApplePalette / HighContrastPalette 跟随系统高对比度；
                                      联网更新 / 托盘通知由公共库 000_Shared\Tools.Wpf.Common 提供）
```

> `NetScan/source/NetScan.csproj` 通过相对路径 `..\..\000_Shared\Tools.Wpf.Common\Tools.Wpf.Common.csproj` 引用公共库，因此 **`000_Shared` 与 `NetScan` 必须保持在同一级目录**，单独拷走 `NetScan` 会编译失败。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `NetScan-v1.2.2.4\` 文件夹：`NetScan.exe`（自包含单文件，约 78 MB）双击即用，无需安装 .NET 运行时；首次运行会在 exe 同目录（版本文件夹内）生成 `config\` 与日志文件。整个版本文件夹拷走即可运行。

> **不知道对方网段时**：网卡为 DHCP 自动获取时，直接选择“本机网卡网段”扫描自动获取到的网段；若对方是其它网段的静态 IP，把“扫描范围”切到“自定义网段 / IP 范围”，输入候选网段（如 `192.168.1.0/24`、`192.168.1.1-192.168.1.254`、`192.168.1.*` 或单个 IP）扫描（跨网段需经网关路由可达，仅 Ping 探测）；本机未获取到 DHCP 时网卡会显示 169.254 自动地址。

## 三、源码编译

环境要求：Windows 10/11 + .NET 10 SDK（`dotnet --version` ≥ 10.0）。以下命令在解压后的 `NetScan-源码分发包` 目录执行：

```powershell
# 还原 + 编译（Release）
dotnet build .\NetScan\source\NetScan.sln -c Release

# 生成免安装单文件版（推荐分发给其它机器）
dotnet publish .\NetScan\source\NetScan.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None

# 生成依赖框架的精简版（目标机需预装 .NET 10 桌面运行时）
dotnet publish .\NetScan\source\NetScan.csproj -c Release -r win-x64 --self-contained false
```

编译产物：`NetScan\source\bin\Release\net10.0-windows\`。

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（主题、日志目录、日志筛选、VNC / SFTP 连接参数等） | `<软件目录>\config\settings.json`（首次运行/首次保存时生成；VNC 目标 IP、端口、密码与 SFTP SSH 端口、用户名、密码、远端目录均自动保存并回填；默认值：VNC 目标 `192.168.1.200` / 端口 `5900` / 密码 `1`，SFTP SSH 端口 `2224` / 用户名 `sinsegye` / 密码 `1` / 远端目录 `/home/sinsegye/Downloads`） |
| 应用更新选项（自动检查 / 自动下载更新 / 显示更新通知 / 下载目录） | `<软件目录>\config\update-options.json`（公共库统一管理，首次保存时生成） |
| 已下载的更新安装包 | 默认 `%LOCALAPPDATA%\NetScan\updates\v<版本>\`；在“更新选项”选择其它下载目录后，直接保存到所选目录 |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\NetScan-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不写注册表、不依赖固定安装路径，整个目录拷走即可在其它机器运行。

## 五、功能说明

见 `NetScan\软件功能说明.html`（设备发现、端口扫描、远程桌面 VNC / SFTP 文件传输、日志筛选与高亮、主题切换、“关于”页与联网更新、侧边栏搜索与更新提示）。

## 六、使用限制

本程序仅用于**已获授权**的本地网络巡检：端口扫描只做 TCP 连接探测与 UDP 空数据报探测，不发送任何应用层数据，不做漏洞利用或口令尝试。扫描范围为所选网卡 IPv4 子网的可用主机地址，最大支持 /16。活跃 IP 探测的 ICMP Ping 使用 Windows `IcmpSendEcho2Ex` 并将源 IPv4 固定为所选网卡地址，ARP 补充探测的 `SendARP` 同步传入所选网卡源 IPv4，多网卡同网段时严格从所选网卡发出；同机其他网卡的 IP 会标注为“本机（网卡名）”。

联网更新（“关于”页 → 应用更新）读取 GitHub Releases 发布列表：仓库已设为公开，检查更新直接匿名访问，无需任何访问令牌。匿名访问限额为每小时 60 次，超出或接口异常时“检查结果”会给出明确的失败原因；发现新版本且发布附带 `NetScan.exe` 资产时可自动后台下载，按流量计费的网络不自动下载。下载优先使用 HTTP Range 多线程分段（4 MB 分段、最多 6 并发），GitHub 直连失败或明显过慢时按顺序回退备用镜像（`gh-proxy.com` / `ghproxy.net`），合并后按 Release 资产 `digest` 的 SHA256 校验通过才安装；失败保留已完成分段并支持断点续传。该功能由公共库 `000_Shared\Tools.Wpf.Common` 的 `AboutUpdatePanel` / `UpdateManager` / `UpdateDownloader` 统一提供（与 001 / 002 / 003 / 005 共用同一套实现）。

“关于”页“应用更新”卡片的按钮为“检查更新”“下载 / 安装新版本”“更新内容”：点击“更新内容”弹出窗口，顶部下拉框可选择不同版本查看各版本更新内容；更新开关与下载目录折叠在“更新选项”中，默认收起。更新管理器为全局共享实例：应用启动时按“自动检查”开关只检查一次，进入 / 返回关于页只显示缓存结果不重复请求，下载任务与进度跨页面保持；发现新版本、正在下载或已下载待安装时，侧边栏“关于”旁显示提示点与 Tooltip。上述界面与弹窗由公共库 Updates（AboutUpdatePanel / ChangelogDialog / ChangelogEntry）统一提供。
