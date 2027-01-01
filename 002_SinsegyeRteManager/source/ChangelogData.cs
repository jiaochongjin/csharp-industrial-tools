using Tools.Wpf.Common.Updates;

namespace SinsegyeRteManager;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.6.3.0", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = true,
            Items =
            [
                new ChangelogItem { Category = "视觉规范", Text = "按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；预着色环境光同步强调色，保留柔和卡片阴影，不引入装饰性渐变；参数表单、日志与表格维持紧凑布局。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.9", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "侧边栏搜索", Text = "侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字、深色深青蓝底亮青字，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.8", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "应用更新下载目录支持两种选择：默认仍下载到原目录 %LOCALAPPDATA%\\SinsegyeRteManager\\updates\\v版本\\；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 config\\update-options.json，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.7", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "连接参数锁定", Text = "修复 SSH 连接成功后 IP 地址、端口、用户名、密码、自动重连、重连间隔与重连次数仍可编辑的问题：点击连接进入连接中即灰显禁用，连接成功及断线自动重连期间保持灰色不可修改，手动断开或首次连接失败后恢复可编辑；远程桌面 VNC 端口同步在连接中/已连接期间灰显锁定，断开或失败后恢复。该规则已写入项目说明，作为所有软件统一的界面规范。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.6", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面精简", Text = "界面文案精简：删除主界面与各功能页（Debian 安装、资产信息、CPU 绑定、RTE 服务、性能监控、远程桌面、日志、关于）的说明性副标题、静态 Tooltip 与长操作指引，隐藏安装流程/写入说明/应用规则/安全提示等说明卡片并让主要信息卡片占满整行；关于页删除技术栈与应用介绍并启用紧凑更新面板；日志、远程连接与性能监控状态精简为必要时状态，保留控件标签、状态/进度、错误原因、版本与更新信息。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.5", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "修复应用更新下载长时间卡在 0% 或下载到 95% 后提示“所有下载源均失败”的问题：公共下载器新增并优先使用实测高速的备用镜像 https://gh-proxy.org/，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.4", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面布局", Text = "性能监控页“监控控制”区域按钮与输入控件补充统一间距（按钮之间、按钮与输入框之间横向 ≥8px，换行后的上下两行之间纵向 ≥8px），修复小窗口换行时“停止监控”“清空曲线”与上一行控件紧贴的问题。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.3", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "接入全局共享 UpdateManager：启动后按“自动检查”开关在后台检查一次更新；进入或返回“关于”页只显示已缓存的检查结果，不重复请求 GitHub；检查结果、后台下载任务与进度跨页面保持，切换到其它页面下载不中断，返回“关于”页仍显示当前进度或“安装新版本”。" },
                new ChangelogItem { Category = "应用更新", Text = "下载失败时界面明确显示原因并提供“重试”（保留临时文件，服务端支持时断点续传，不支持时从头下载），重试沿用当前版本与下载上下文，不重复走检查更新流程；退出软件时释放全局更新任务。" },
                new ChangelogItem { Category = "导航", Text = "侧边栏“关于”项新增更新状态提示：发现新版本、正在下载（显示进度）或已下载待安装时显示小圆点指示灯，并配 Tooltip 与无障碍文字（发现新版本 vX / 正在下载 N% / 可安装新版本 vX）；无新版本/未下载时不显示，状态由全局 UpdateManager 驱动并跨页面保持。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.2", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面提示", Text = "侧边栏“命令行终端”页面命令输入框下方新增危险操作提示：“请勿输入 sudo reboot命令，此命令会重启Linux系统”（红色警示图标 + 警示文字）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面调整", Text = "“命令行终端 / 实时日志”改为侧边栏“命令行终端”功能页：点击左侧导航或按 Ctrl+` 进入，在内容区直接查看实时日志与执行手动命令；移除标题栏“终端”按钮与独立终端窗口。" },
                new ChangelogItem { Category = "导航", Text = "侧边栏新增“命令行终端”导航项与搜索关键词（终端 / 命令 / shell / ssh / 日志等），快捷键顺延为 Ctrl+1..9；终端页面打开时自动滚动到最新日志，连接后自动聚焦命令输入框。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.2.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面布局", Text = "“命令行终端 / 实时日志”从主窗口底部移出，改为独立窗口，主窗口页面区不再被终端占用；标题栏新增“终端”按钮（快捷键 Ctrl+`）打开。" },
                new ChangelogItem { Category = "命令行终端", Text = "独立终端窗口可移动、缩放、最大化，共享主窗口的实时日志与 SSH 连接；支持手动执行命令、↑↓ 翻历史、复制全部与清空，打开时自动滚动到最新日志并聚焦命令输入框，关闭后日志与历史记录继续保留。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.1.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 更新", Text = "修复远程桌面页顶部 SSH 已连接但“文件传输（SFTP）”状态胶囊仍显示“未连接”的问题：SFTP 状态现与顶部 SSH 连接状态同步，已连接时显示绿色“已连接”并提示当前用户名 / 地址 / 端口与远端目录，未连接时显示“未连接”并提示先连接控制器；上传过程中仍显示“连接中 / 上传中 / 上传成功 / 上传失败”。" },
                new ChangelogItem { Category = "Bug 更新", Text = "修复远程桌面连接后画面被透明输入接收控件遮挡显示白屏的问题；修复全屏时左侧导航栏未隐藏的问题，退出全屏后页面边距与卡片间距恢复为正常布局。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.1.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "远程桌面", Text = "新增“远程桌面”功能页（左侧导航第 6 项，快捷键 Ctrl+6）：基于 VncLib（RFB 协议）查看并操作控制器桌面，支持鼠标移动 / 左右键 / 滚轮、键盘输入与中文输入法、组合键、Ctrl+Alt+Del、画面缩小 / 放大 / 适应窗口 / 全屏（F11 切换、Esc 退出）。" },
                new ChangelogItem { Category = "远程桌面", Text = "VNC 目标 IP 与密码直接沿用顶部“SSH 连接”设置，页面仅需填写 VNC 端口（默认 5900，自动保存到 config\\settings.json）；连接状态与失败原因实时显示并写入运行日志；切换页面后保留远程会话。" },
                new ChangelogItem { Category = "文件传输", Text = "新增 SFTP 文件传输：在“远程桌面”页展开“文件传输（SFTP）”，沿用顶部 SSH 连接的 IP / 端口 / 用户名 / 密码，支持选择单个文件或整个文件夹（递归、保留目录结构）上传到远端目录；远端目录默认 /home/用户名/Downloads（与 004 一致）并自动保存，显示上传进度与状态。" },
                new ChangelogItem { Category = "导航与布局", Text = "侧边栏新增“远程桌面”导航项与搜索关键词（远程 / 桌面 / vnc / sftp / 上传等），快捷键调整为 Ctrl+1..8；远程桌面页采用紧凑单行设置卡与填充式画面区，展开 SFTP 传输区时远程画面仍完整可见。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.0.2", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "连接状态", Text = "统一连接状态配色：已连接=绿色、未连接=灰色、连接中=黄色、连接失败=红色；主窗口右上状态胶囊底色、边框与状态文字同色系，RTE 服务页当前连接标题同步使用状态色。" },
                new ChangelogItem { Category = "连接状态", Text = "连接失败与自动重连失败/停止时保留“连接失败”状态显示，不再与未连接混淆；主动断开或重连成功、重连中分别恢复对应状态。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.0.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "性能监控页将“控制器硬件信息”卡片调整到内容区最上方，作为页面第一张卡片显示；其下依次为并排等宽等高的“监控控制 / 当前值”双卡、各核心占用率曲线与 CPU / 内存总览曲线。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.0.0", Date = "2026-12-29", Type = "框架更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "框架更新", Text = "按最新项目说明的 Apple Design Skill 强化规范整体升级界面框架：半透明材质窗口与预着色径向环境光（不使用实时模糊）、卡片小半径 Performance 阴影、Apple 灰阶色板与高对比度系统语义色；按钮 / 输入框 / 下拉框 / 复选框统一 26px 高度与圆角 10px，同一栏控件保留间距。" },
                new ChangelogItem { Category = "界面更新", Text = "主窗口与各页面布局重构：标题栏、导航区与状态栏使用半透明 Chrome 层；页面统一 28px 边距、30px 粗体大标题与一行说明；卡片圆角 28px、分组内嵌容器 18px，分组标题配 32px 图标芯片，状态与摘要使用胶囊标签。" },
                new ChangelogItem { Category = "界面更新", Text = "并排卡片统一等宽等高、底边对齐并保留 20px 固定间隙（RTE 服务操作、安装 DEB 包、资产信息写入、CPU 分配、性能监控）；日志页合并为一张主视觉卡片，目录、筛选与日志列表层级更清晰。" },
                new ChangelogItem { Category = "界面更新", Text = "侧边栏导航强化：搜索框占位统一为“搜索”，折叠时显示搜索图标按钮；支持 Ctrl+F 聚焦搜索、回车进入第一个匹配页、Esc 清空、Ctrl+1..7 快捷切换页面；导航项启用缓存并关闭框架过渡，页面采用 0.30 秒淡入 + 6px 轻上移动效（系统关闭动画时自动禁用）。" },
                new ChangelogItem { Category = "界面优化", Text = "无障碍与对比度优化：按钮、输入框、下拉框、复选框等统一 2px 强调色焦点环；正文与背景对比度按 WCAG AA 校准；Windows 开启高对比度时自动切换系统语义色并关闭 Mica 与卡片阴影。" },
                new ChangelogItem { Category = "Bug 更新", Text = "“关于”页版本号改为读取程序集元数据动态显示，修复此前版本号显示滞后；发布日期统一读取版本发布日期属性；控制器硬件信息仍仅位于性能监控页，“关于”页保持软件关于与更新入口。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.5.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.5.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "性能监控页新增“控制器硬件信息”卡片：连接成功后自动通过 SSH 只读读取并显示 CPU 型号、架构、厂商、核心与线程、主频、缓存、操作系统、内核版本与内存容量；支持点击“重新读取”手动刷新，自动重连成功后同步刷新。" },
                new ChangelogItem { Category = "界面优化", Text = "性能监控页顶部控制卡与当前值卡改为并排等宽等高布局（中间保留 20px 间隙，底边对齐）；控制器硬件信息卡片置于性能监控页，“关于”页保持软件关于与更新入口，不承载硬件信息功能。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.4.2", Date = "2026-12-29", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Category = "界面更新", Text = "按最新项目说明升级 Apple 官网高级卡片式界面：深 / 浅两套灰阶配色（不使用纯黑 / 纯白），卡片圆角 28px、卡片间距 20px、柔和阴影与清晰文字层次。" },
                new ChangelogItem { Category = "界面更新", Text = "各页面改为网格布局：以 1 张大主角卡为核心、其余小卡环绕排布，统一各页标题、留白与控件间距（RTE 服务、安装 DEB、资产信息写入、CPU 分配、性能监控、运行日志、关于）。" },
                new ChangelogItem { Category = "界面更新", Text = "性能监控页控制区与当前值汇总拆分为主角卡 + 当前值小卡，各核心曲线与总览曲线圆角 / 间距同步调整；深 / 浅主题切换时卡片阴影与图表配色同步刷新。" },
                new ChangelogItem { Category = "Bug 更新", Text = "标题栏改为绑定“软件名 · 英文名 · 版本号”，随程序集版本号自动更新，修复此前标题版本号停留在旧版的问题。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.4.1", Date = "2026-12-28", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Category = "界面调整", Text = "移除工具栏“基本系统信息”按钮及对应的命令脚本，界面与命令列表不再包含该项。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.4.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "点击“应用更新”卡片里的“更新内容”按钮改为弹出窗口：窗口顶部下拉框可选择不同版本，查看各版本的更新内容。" },
                new ChangelogItem { Category = "功能优化", Text = "“自动检查 / 自动下载更新 / 显示更新通知”三个更新开关折叠到“应用更新”卡片内的“更新选项”中，默认收起。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.3.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 侧边栏末项由“更新记录”改为“关于”：页面顶部显示“关于”标题、应用图标、软件名、当前版本号与发布日期。" },
                new ChangelogItem { Text = "· 新增“应用更新”（联网更新）：读取 GitHub Releases 上本软件的最新发布版本（公开仓库匿名检查，无需令牌），支持检查更新、后台下载 / 安装新版本、显示检查结果并写入运行日志；发布附带 exe 资产时可后台下载，流量计费网络不自动下载。" },
                new ChangelogItem { Text = "· 新增三个更新开关（自动检查 / 自动下载更新 / 显示更新通知），持久化到 config\\update-options.json；发现新版本时用系统通知提醒，同一版本只提醒一次。" },
                new ChangelogItem { Text = "· 新增侧边栏“搜索页面”输入框：按页面名称或关键词过滤左侧导航项并高亮命中文字，无匹配时提示“没有匹配的页面”，回车进入第一个匹配页，Esc 清空。" },
                new ChangelogItem { Text = "· 联网更新与侧边栏搜索抽取到公共库 000_Shared\\Tools.Wpf.Common（UpdateManager、AboutUpdatePanel、NavSearchHelper），多款软件共用同一套实现。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.2.3", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复“性能监控”页内存占用与控制器 free -h 的“已用”不一致的问题：已用内存改按 free -h 口径计算，即 MemTotal − MemFree − Buffers − Cached − SReclaimable，内存占用率与“已用 / 总内存”显示随之与 free -h 对齐。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.2.2", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复“性能监控”页各核心占用率看不到、滚轮无法向下滚动的问题：页面高度约束到导航视口，滚轮恢复滚动；各核心曲线卡片移到总体曲线之前，首屏即可看到。" },
                new ChangelogItem { Text = "· 当前值汇总栏直接列出每个核心的实时占用率（核心 0 / 核心 1 …）；各核心曲线纵轴底部留 2 个百分点，0.0% 的曲线也能清楚显示，不再压在底框线上。" },
                new ChangelogItem { Text = "· 其余页面同步补上页面高度约束，避免内容超长时内层滚动区域吞掉滚轮事件。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.2.1", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 各核心占用率改按 Xenomai 实时域统计获取：通过 SSH（按需 sudo）读取 /proc/xenomai/sched/stat，核心占用率 = 100% − [ROOT/n] 的 %CPU（如 ROOT 97.1% → 占用 2.9%），与实时核实际负载一致。" },
                new ChangelogItem { Text = "· 核心占用率来源写入运行日志（Xenomai 实时域 / 回退 /proc/stat）；无法读取 /proc/xenomai/sched/stat 时自动回退 /proc/stat，不影响监控启动。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.2.0", Date = "2026-12-25", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 新增“性能监控”页面：通过 SSH 读取控制器 /proc/stat 与 /proc/meminfo，实时绘制 CPU 总占用率与内存占用率曲线（固定 0–100% 纵轴、最近 60 秒滑动窗口），同时显示当前占用率、已用 / 总内存与采样耗时。" },
                new ChangelogItem { Text = "· 刷新间隔可设置（200–60000 ms，默认 1000 ms）并持久化到 config\\settings.json；监控中修改并离开输入框即可即时调整定时周期，无需重启监控。" },
                new ChangelogItem { Text = "· 先读取 CPU 核心数量（nproc --all，回退 /proc/cpuinfo），再按核心数量动态创建各核心占用率图表，每个核心一张实时曲线卡片并显示当前占用率；断开连接自动停止监控并重置，重新连接后重新读取核心数。" },
                new ChangelogItem { Text = "· 图表使用开源库 ScottPlot.WPF 5.1.59（MIT）绘制，深 / 浅主题切换时曲线与坐标配色同步更新；多个核心图表共用刷新节拍，页面滚轮优先滚动外层内容。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.1.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 更换为对应应用图标：exe 文件、主窗口标题栏与任务栏图标同步更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.1.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志关键字筛选命中高亮：命中的文字使用浅色模式黄底深字、深色模式暗黄底亮黄字，一条日志内多处命中全部高亮，按关键字切段渲染（TextBlock + Run），不破坏日志等级配色；关键字变化时重新着色，新进日志按当前关键字高亮。" },
                new ChangelogItem { Text = "· 四款上位工具抽出公共 WPF 类库 000_Shared\\Tools.Wpf.Common：日志条目、Serilog 文件日志服务、日志关键字高亮控件、滚轮优先滚动行为、深/浅主题色板统一由公共库提供，同类功能只维护一处。" },
                new ChangelogItem { Text = "· 关键字过滤统一去除首尾空格后再匹配，与高亮逻辑保持一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.0.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志新增筛选：DEBUG / INFO / WARN / ERROR 四个等级复选框可多选组合，勾选即生效；快捷筛选提供“全部 / 仅警告及以上 / 仅错误”一键切换（默认全部），另支持关键字即时过滤（不区分大小写）与一键清空。" },
                new ChangelogItem { Text = "· 筛选基于 ICollectionView.Filter 配合日志列表虚拟化（回收模式），只影响界面显示，不删除日志、不影响文件落盘与自动滚动（筛选状态下新增日志仍自动滚到底部）。" },
                new ChangelogItem { Text = "· 筛选状态（等级勾选、快捷组合、关键字）持久化到 config\\settings.json，重启后保持上次选择。" },
                new ChangelogItem { Text = "· 更新记录每个版本补充实际发布日期（YYYY-MM-DD），当前版本标注“当前版本”并显示发布日期。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.0.0", Date = "2026-12-24", Type = "框架更新：按项目说明统一界面框架",
            Items =
            [
                new ChangelogItem { Text = "· 主界面按项目说明统一为 WPF-UI FluentWindow + 左侧 NavigationView 侧边栏（汉堡按钮可收起为仅图标），导航项为 SymbolIcon 字体图标 + 文字，选中项高亮并带左侧竖条；连接设置固定为统一的卡片置于所有页面上方。" },
                new ChangelogItem { Text = "· 功能拆分为独立页面并使用 Frame 导航：RTE 服务操作 → 安装 DEB 包 → 资产信息写入 → CPU 分配（GRUB）→ 运行日志 → 更新记录；每页顶部为“页面标题（加粗）+ 一行说明”，正文使用圆角卡片承载。" },
                new ChangelogItem { Text = "· 全局控件样式改为基于 WPF-UI 默认控件样式统一覆盖（按钮、输入框、密码框、下拉框、复选框统一 26px 高度，按钮 8px 间距，输入框 12px 间距），主按钮 / 普通按钮 / 危险按钮悬停与按下分色，禁用态在深浅模式下均可读；去掉旧的手写 SectionExpander / GroupBox 样式。" },
                new ChangelogItem { Text = "· 深色 / 浅色 / 跟随系统三主题：标题栏切换即时生效并持久化到 config\\settings.json，首次启动默认深色；自定义配色全部走 DynamicResource 画刷，随主题同步切换。" },
                new ChangelogItem { Text = "· 命令终端固定为底部卡片（退出码徽标、日志按等级着色、命令输入框回车执行、↑↓ 翻历史、复制全部 / 清空），运行日志独立成“运行日志”页并自动滚到底部。" },
                new ChangelogItem { Text = "· 底部状态栏固定高度：左侧显示最新一条日志（按等级着色），右侧显示连接状态、处理中提示与版本号汇总；滚轮优先滚动鼠标下的可滚动控件。" },
                new ChangelogItem { Text = "· 引入依赖注入（DI）组装服务、视图模型与页面；接入应用图标占位（替换 Assets\\app.ico 即可换图标）。" },
                new ChangelogItem { Text = "· SSH 连接、自动重连、RTE 服务、DEB 安装、资产写入、CPU 分配、终端等业务功能保持不变。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.1.0", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 日志功能按项目说明重构：DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红 四级分级着色，最新日志在底部并自动滚动。" },
                new ChangelogItem { Text = "· 日志落盘（Serilog）：按天滚动保留 31 天；默认存软件目录，可在“运行日志”页单独设置目录、恢复默认，设置保存到 config\\settings.json。" },
                new ChangelogItem { Text = "· 界面统一：同一栏按钮/文本/输入框统一 26px 高度，控件间保留间距；按钮悬停变浅、按下变深，禁用态清晰可读。" },
                new ChangelogItem { Text = "· 版本号统一为四段（主.框架.功能.Bug）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 自动重连可配置：界面勾选开关，设置重连间隔（最小 5 秒）和次数（0 = 一直尝试）。" },
                new ChangelogItem { Text = "· 仅首次连接成功后异常断开才自动重连；首次连接失败不重连，手动断开不重连。" },
                new ChangelogItem { Text = "· 新增“运行日志”页签，日志按时间顺序排列，打开或新增日志时自动滚动到最底部显示最新一条。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 修复 stderr 在命令退出码为 0 时被标红的问题：只有退出码非 0 才标红。" },
                new ChangelogItem { Text = "· 增加断线自动重连初版（命令/上传中途断线自动重连并重试一次）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0", Date = "2026-12-22", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 新增通用 CPU 分配页：读取核心 → 勾选实时核 → 自动生成并写入 GRUB 参数。" },
                new ChangelogItem { Text = "· 新增资产信息写入/读取（SN、产品型号）与 amidelnx_64 自动拷贝授权；新增 DEB 安装、手动终端。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0", Date = "2026-12-22", Type = "初版发布",
            Items =
            [
                new ChangelogItem { Text = "· 初版：SSH 连接控制器，重启/停止 RTE 服务，删除 Application.app。" },
            ]
        },
    ];
}

