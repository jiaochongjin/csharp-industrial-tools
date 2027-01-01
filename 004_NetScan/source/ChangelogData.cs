using Tools.Wpf.Common.Updates;

namespace NetScan;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.2.2.6", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = true,
            Items =
            [
                new ChangelogItem { Category = "视觉规范", Text = "按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；预着色环境光同步强调色，保留柔和卡片阴影，不引入装饰性渐变；参数表单、日志与表格维持紧凑布局。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.5", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "侧边栏搜索", Text = "侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字、深色深青蓝底亮青字，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.4", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "应用更新下载目录支持两种选择：默认仍下载到原目录 %LOCALAPPDATA%\\NetScan\\updates\\v版本\\；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 config\\update-options.json，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.3", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "连接参数锁定", Text = "连接成功后连接参数灰显锁定：远程桌面页 VNC 目标 IP、端口、密码与 SFTP 目标 IP、端口、用户名、密码在各自连接中/已连接期间灰显不可修改，手动断开或失败后恢复；VNC 与 SFTP 共用目标 IP 时任一连接占用期间共享 IP 锁定；远端目录仅在上传/连接过程中临时禁用，连接成功后可继续修改上传目录。该规则已写入项目说明，作为所有软件统一的界面规范。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.2", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面精简", Text = "移除各页面副标题、说明性提示、长 ToolTip、空状态第二步引导和关于页功能说明整块内容；保留必要的控件标签、状态、进度、错误原因与更新信息。" },
                new ChangelogItem { Category = "应用更新", Text = "“应用更新”卡片在 NetScan 中以紧凑模式显示：隐藏说明性文字与按钮悬停提示，保留检查更新、下载/安装、重试、更新内容与折叠更新选项；公共更新面板新增 ShowHints 开关供各软件按需使用。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.1", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "修复应用更新下载长时间卡在 0% 或下载到 95% 后提示“所有下载源均失败”的问题：公共下载器新增并优先使用实测高速的备用镜像 https://gh-proxy.org/，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.0", Date = "2026-12-30", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "公共 UpdateDownloader 升级：下载新版本时优先使用 HTTP Range 多线程分段下载（4 MB 分段、最多 6 并发），取代原单连接顺序下载；服务端不支持 Range 时自动回退单流下载。" },
                new ChangelogItem { Category = "镜像回退", Text = "GitHub Release 直连失败、连续 15 秒无进度或直连平均速度低于 48 KB/s 时，自动按顺序回退到备用镜像（gh-proxy.com / ghproxy.net），每次切换均写入运行日志，改善国内环境下载更新卡在 1% 的问题。" },
                new ChangelogItem { Category = "完整性校验", Text = "下载完成后按 GitHub Release 资产 digest 的 SHA256 校验整个安装包，校验通过后才改名为正式文件；校验失败自动清理损坏临时文件并尝试下一下载源，失败原因在关于页明确提示。" },
                new ChangelogItem { Category = "断点续传", Text = "下载失败或取消时保留已完成分段与元数据，再次下载按分段已有字节续传；校验失败或临时文件与当前资产不匹配时自动清理重下。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.4", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "扫描修复", Text = "活跃 IP 扫描的 ICMP Ping 改为 Windows IcmpSendEcho2Ex，并将源 IPv4 固定为所选网卡的地址；ARP 补充探测的 SendARP 同步传入所选网卡源 IPv4。多网卡处于同一网段时，扫描严格从所选网卡发出，不再由系统默认路由挑选网卡或扫出本机另一块网卡的地址。" },
                new ChangelogItem { Category = "本机识别", Text = "活跃设备列表与日志支持标注同机其他网卡：所选网卡 IP 显示“本机”，本机其他网卡 IP 显示“本机（网卡名）”（如“本机（背面网口）”），并使用对应网卡的真实 MAC，不再被误认为外部设备。" },
                new ChangelogItem { Category = "提示文案", Text = "设备发现页“扫描提示”补充说明 Ping / ARP 绑定所选网卡源地址；开始扫描日志记录当前绑定源 IP，便于核对多网卡同网段时的探测路径。" },
                new ChangelogItem { Category = "配置修复", Text = "首次生成 config/settings.json 时同样执行默认连接参数规范化，确保 VNC 密码与 SFTP 密码默认为 1；远程桌面页尚未显示过时不再把空白密码写回配置文件，避免首次启动覆盖默认值。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.3", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "按最新项目说明接入全局共享更新管理器（UpdateManager.GetShared）：应用启动时按“自动检查”开关只检查一次，进入/返回“关于”页只读取缓存结果不重复请求；下载任务、进度与待安装状态由全局实例持有，切换页面后继续；退出时释放全局更新管理器。修复更新管理器加载开关时提前写回导致“自动下载更新 / 显示更新通知”默认写入 false 的问题，首次生成更新选项时三开关默认全部开启。启动检查、下载与安装日志统一经 UpdateLogHub 同时写入文件与运行日志页列表。" },
                new ChangelogItem { Category = "界面提示", Text = "侧边栏“关于”导航项右侧新增更新状态提示点：发现新版本、正在下载新版本或已下载待安装时显示，配 Tooltip 与无障碍状态文字；无更新或未下载时隐藏。" },
                new ChangelogItem { Category = "公共模块", Text = "侧边栏页面搜索改用公共库 NavSearchHelper：统一过滤导航项、关键词匹配与命中高亮、回车进入首个匹配页、Esc 清空；修正带更新提示点的“关于”项无法被公共搜索识别的问题。" },
                new ChangelogItem { Category = "并发与性能", Text = "远程桌面画面刷新由 UI 线程 DispatcherTimer 改为后台 PeriodicTimer 周期性请求（50ms），与键盘、鼠标、全帧请求共用发送锁，断开或切换连接时立即取消；活跃 IP 扫描 ARP 补充探测去掉同步阻塞等待，改为异步构建设备信息并当场上报。" },
                new ChangelogItem { Category = "配置保存", Text = "VNC / SFTP 连接参数、日志筛选与主题设置改为后台合并写盘，避免输入时在 UI 线程同步写 config/settings.json；关闭软件时强制落盘，保留默认连接参数启动自动规范化写回逻辑。" },
                new ChangelogItem { Category = "文案对齐", Text = "日志筛选快捷组合统一为“全部”“仅警告及以上（WARN+ERROR）”“仅错误（ERROR）”等规范名称，仍保留“INFO 及以上（隐藏 DEBUG）”与“自定义”。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.2", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 更新", Text = "修复旧配置文件未自动更新默认连接参数的问题：应用启动加载 config/settings.json 时即规范化缺失、空白或无效的参数并立即写回文件（无需先打开远程桌面页）；目标 IP 为空补 192.168.1.200、VNC 密码为空补 1、SFTP 用户名空补 sinsegye、SFTP 密码空补 1、远端目录为 /、/home、/home/ 或空时自动修正为 /home/用户名/Downloads；首次运行也会立即生成包含默认值的 config/settings.json。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 更新", Text = "优化远程桌面页“传文件到远程桌面（SFTP）”连接交互：新增“连接”和“断开”按钮及独立 SFTP 会话，点击“连接”后状态胶囊显示绿色“已连接”并禁用连接按钮、启用文件与文件夹上传；点击“断开”或连接失败后恢复对应按钮与灰色“未连接”提示；修改目标 IP、SSH 端口、用户名或密码时自动断开旧会话并提示重新连接；未连接时上传按钮禁用并提示先连接。" },
                new ChangelogItem { Category = "Bug 更新", Text = "修复远程桌面全屏时左侧导航栏未隐藏的问题；透明输入接收控件设置 Opacity=0，避免控件模板背景遮挡远程画面。" },
                new ChangelogItem { Category = "默认配置", Text = "调整远程桌面与 SFTP 默认连接参数：目标 IP 192.168.1.200、VNC 端口 5900、VNC 密码 1；SFTP SSH 端口 2224、用户名 sinsegye、密码 1、远端目录 /home/sinsegye/Downloads。配置文件不存在或对应字段为空时自动回填并保存，仍可在界面修改并持久化。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "视觉强化", Text = "强化 Apple 风格：页面标题升级为 30px 粗体大标题，页面边距、卡片内边距、标题与分区留白同步拉大；卡片增加柔和投影，窗口背景、侧边栏与状态栏改用半透明材质并叠加柔和环境光。" },
                new ChangelogItem { Category = "视觉强化", Text = "卡片内部改为分组内嵌样式：设置项、本机网络信息、功能说明、高级参数与说明区集中到带描边的圆角内嵌分组；新增统一线性图标卡片头、26px 胶囊式计数 / 状态标签；表格与列表改用无外框内嵌分组、加大行高与更轻的分隔线。" },
                new ChangelogItem { Category = "性能优化", Text = "优化侧边栏与页面切换：移除随侧边栏展开 / 收起跳变的自定义底层，恢复原生侧边栏过渡；用预着色径向渐变替代大半径实时模糊环境光，卡片阴影改用小半径轻量参数；四个导航页启用缓存并关闭重复过渡动画，页面入场动画期间使用位图缓存，解决侧边栏显示异常与点击卡顿。" },
                new ChangelogItem { Category = "交互优化", Text = "侧边栏搜索框占位文案改为“搜索”；侧边栏折叠时在搜索栏位置保留搜索图标，点击即可展开侧边栏并自动聚焦搜索框，与 Ctrl+F 快捷键行为一致。" },
                new ChangelogItem { Category = "功能新增", Text = "新增“远程桌面（VNC）”功能页与导航入口：端口扫描结果中识别到 TCP 5900–5910 或 VNC 服务时显示“远程桌面”按钮，点击后自动带入设备 IP 与端口；支持在工具内输入 VNC 密码连接、显示远程画面、鼠标与键盘操作、发送 Ctrl+Alt+Del、断开连接，并将连接、认证失败与断开状态写入运行日志；连接密码自动保存到本地配置文件，便于下次直接连接。" },
                new ChangelogItem { Category = "功能新增", Text = "远程桌面新增画面缩放（50%–600%）、适应窗口与全屏模式（F11 切换、Esc 退出，全屏下保留悬浮缩放工具条），并增加“传文件到远程桌面（SFTP）”面板：填写远端用户名、密码与目录后选择本地文件上传并显示进度与结果日志；标准 VNC 不传输文件，需远端开启 SSH/22 端口。" },
                new ChangelogItem { Category = "配置持久化", Text = "远程桌面目标 IP、VNC 端口、VNC 密码与 SFTP 上传参数（SSH 端口默认 2224、用户名、密码、远端目录）自动保存到 config/settings.json 并在下次打开页面时自动回填；SFTP SSH 端口支持自定义（如 2224）。" },
                new ChangelogItem { Category = "交互修复", Text = "远程桌面连接成功后“连接”按钮保持灰色禁用；切换到其他页面时保留 VNC 连接与后台画面刷新，不再自动断开；SFTP 上传后给出权限不足的明确提示。" },
                new ChangelogItem { Category = "功能新增", Text = "SFTP 支持上传整个文件夹（新增“选择文件夹并上传”），递归保留子目录结构并自动在远端创建缺失子目录；远端目录为 /、/home/ 时自动修正为 /home/用户名/Downloads 并提示权限原因。" },
                new ChangelogItem { Category = "交互优化", Text = "远程桌面页的“VNC 连接设置”卡片支持折叠/展开，折叠后保留标题与连接状态标签；连接期间折叠可为远程画面腾出更多空间。" },
                new ChangelogItem { Category = "修复", Text = "远程桌面页改为单实例：切换到其他页面再返回时保持 VNC 连接与远程画面不断开；“已连接 / 未连接 / 连接中 / 连接失败”状态胶囊按状态显示绿 / 灰 / 黄 / 红色。" },
                new ChangelogItem { Category = "交互优化", Text = "统一所有连接状态配色：VNC 连接设置、远程画面标题、SFTP 文件传输面板及状态文字均按“已连接/成功=绿、未连接=灰、连接中/等待/上传中=黄、失败/参数错误=红”显示。" },
                new ChangelogItem { Category = "输入修复", Text = "重构远程桌面键盘输入：改用 RFB 按键事件按 X11 Keysym 逐字符发送并成对触发按下 / 抬起，支持大小写字母、数字、标点、中文 / 输入法提交文本、方向键、退格、回车、Tab 及 Ctrl / Alt 组合键；远程画面取得焦点时主窗口让出 Ctrl+F / Ctrl+数字等快捷键，窗口失活、切页或断开时自动释放按键，避免远端粘键。" },
                new ChangelogItem { Category = "Bug 修复", Text = "修复远程桌面中逗号 / 句号等符号键在中文输入法下被转成全角字符或触发远端帮助等异常：符号键在键盘事件阶段直接发送标准 ASCII 键码，不再经过输入法转换；Shift 组合的尖括号等符号同步修正。" },
                new ChangelogItem { Category = "配置持久化", Text = "完善远程桌面与 SFTP 输入保存：VNC 目标 IP、端口、密码以及 SFTP SSH 端口（默认 2224）、用户名、密码、远端目录在输入、失焦和关闭窗口时写入 config/settings.json，重启后自动回填；已验证重启后无需重新输入密码即可连接。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.0.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面重构", Text = "按项目说明新增的 Apple Design Skill 完整规范重构界面：统一标题（20）/ 说明（12）/ 卡片标题（15）/ 正文（13）/ 辅助文字（12）层级与 4/8/12/16/20/24 间距阶梯；设备发现页两张大卡改为等宽等高、底边对齐、固定间距 20；每页只保留一个主视觉（设备发现页活跃设备、端口扫描页扫描结果、运行日志页日志列表）和一个强调色主按钮（开始扫描活跃 IP / 开始扫描端口），其余操作改为次级按钮。" },
                new ChangelogItem { Category = "界面重构", Text = "渐进披露：设备发现的 Ping 超时、并发数、ARP 补充探测、主机名解析与端口扫描的超时、并发数、UDP 显示开放或过滤默认折叠为“高级探测参数”，折叠头部持续显示当前值摘要；本机网络长说明折叠为“扫描提示”；端口扫描把“扫描目标”摘要并入扫描设置卡，减少卡片堆叠；关于页功能说明改为“设备发现 / 端口扫描 / 使用边界”三条摘要 + 折叠的“使用说明与限制”。" },
                new ChangelogItem { Category = "可访问性", Text = "跟随 Windows 高对比度（增强对比度）切换系统语义色并关闭 Mica 背景；新增主按钮文字色 OnAccent 与表格选中行文字色 RowSelectedText 独立 token，高对比度下仍可读；文本框、下拉框、复选框、Expander 补齐全局 2px 键盘焦点环；日志与端口结果列表补充“图标 + 标题 + 下一步”空状态；页面切换缓动改为精确的 cubic-bezier(0.32, 0.72, 0, 1)、时长 0.34s，仍遵循系统“减少动态效果”。" },
                new ChangelogItem { Category = "交互优化", Text = "清空日志、清空端口结果改为就地反馈并提供“撤销 / 关闭”，不再直接丢失当前显示内容；清空日志只影响界面列表，日志文件保留，撤销时自动合并清空期间的新日志并按时间排序；清空结果撤销后恢复结果列表与状态。" },
                new ChangelogItem { Category = "交互优化", Text = "新增桌面快捷键：Ctrl+F 展开侧边栏并聚焦页面搜索、Ctrl+1..4 切换设备发现 / 端口扫描 / 运行日志 / 关于，导航项悬停提示中显示对应快捷键；折叠摘要、空状态、清空反馈与 UDP 选项文案统一为“原因 + 下一步”。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.7.2", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "按 Apple Design Skill 八原则重构界面信息层级与视觉语言：统一页面标题（20）/ 一行说明（12）/ 卡片标题（15）/ 正文（13）/ 辅助文字（12）；设备发现页移除重复的“扫描概览”大数字卡和冗长说明，本机网络与精简扫描提示合并为一卡，活跃设备列表作为唯一主视觉；端口扫描页按“扫描目标 → 扫描设置 → 扫描结果”分层，“清空结果”移入结果卡；运行日志页整合目录工具栏与筛选区；关于页统一标题与信息层级。" },
                new ChangelogItem { Category = "界面优化", Text = "可访问性提升：深浅两套色板按 WCAG AA 实测校准（正文与背景对比度 ≥ 4.5:1，非文本控件 ≥ 3:1），拆分强调文本色与按钮填充色；新增全局 2px 键盘焦点环；警告与错误同时用图标、文字和颜色表达，状态不只靠颜色；按钮悬停 / 按下 / 禁用态在亮暗模式均清晰可读。" },
                new ChangelogItem { Category = "界面优化", Text = "反馈与文案：扫描中主按钮显示“正在扫描…”；设备列表与端口结果空状态改为“图标 + 标题 + 下一步引导”；端口结果空提示随状态变化（未选目标 / 空闲 / 扫描中 / 无开放端口）；网卡缺失、目标格式错误等提示补充原因与修复方法。" },
                new ChangelogItem { Category = "界面优化", Text = "动效与材质：页面切换使用约 0.32 秒淡入 + 轻微上移的缓出动效（接近 cubic-bezier(0.32, 0.72, 0, 1)），并遵循系统“减少动态效果”设置；高频操作不加动画；毛玻璃只用于窗口背景与导航区域，内容卡片保持不透明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.7.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 修复", Text = "修正扫描活跃 IP 时“已发现 N 台活跃设备”已计数但下方活跃设备列表始终为空的问题：改为每发现一台设备（Ping 应答或 ARP 补充探测返回 MAC）立即解析 MAC 与主机名并当场上报，列表逐台实时显示、日志同步记录，不再等整个 Ping / ARP 阶段结束后才出现；扫描结束只做核对与按 IP 排序，不清空重建列表，避免闪烁与已选设备丢失。" },
                new ChangelogItem { Category = "界面优化", Text = "按最新项目说明调整默认主题：首次无配置时默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.7.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "新增“自定义网段 / IP 范围”扫描：支持 CIDR（192.168.1.0/24）、起止范围（192.168.1.1-192.168.1.254）、通配（192.168.1.*）和单个 IP，最大 /16；可扫描非本机网卡所在网段（跨网段经网关路由，仅做 Ping 探测；ARP 补充探测仅对同网段有效）。" },
                new ChangelogItem { Category = "功能优化", Text = "网卡枚举保留 DHCP 未获取地址时 Windows 分配的 169.254.x.x 自动地址，并显示地址来源（DHCP 自动获取 / 静态配置 / 未获取 DHCP）；选择 DHCP 网卡时直接扫描其自动获取到的网段，刷新网卡可重新获取 DHCP 地址。" },
                new ChangelogItem { Category = "界面优化", Text = "按 Apple 官网高级卡片式风格重构界面：卡片圆角统一 28px、卡片间距固定 20px、采用微弱灰度差营造悬浮感，以 1 张主卡为核心、小卡环绕排布；同步输出亮色、暗色两套界面。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.6.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "公共库 Tools.Wpf.Common 的 AboutUpdatePanel 同步更新：点击“更新内容”改为弹出窗口，窗口顶部下拉框可选择不同版本查看各版本更新内容。" },
                new ChangelogItem { Category = "功能优化", Text = "“自动检查 / 自动下载更新 / 显示更新通知”三个更新开关折叠到“应用更新”卡片内的“更新选项”中，默认收起。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.5.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· “应用更新”切换为公共库 000_Shared\\Tools.Wpf.Common 的统一实现（AboutUpdatePanel + UpdateManager）：检查更新、后台下载 / 安装新版本、托盘通知、三个更新开关与其他软件共用同一套代码，不再单独维护。" },
                new ChangelogItem { Text = "· 更新开关改存 config\\update-options.json（首次启动默认全部开启）；检查 / 下载 / 通知日志通过 UpdateLogHub 写入运行日志；删除原 NetScan 自带的更新实现。" },
                new ChangelogItem { Text = "· 界面与交互保持不变：关于页仍显示应用图标、版本与发布日期、检查更新 / 下载或安装 / 更新内容展开收起、三个更新开关。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.4.1", Date = "2026-12-28", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修正侧边栏“搜索页面”输入框文字显示不全：去掉固定高度，占位文字与输入内容按控件自身高度完整显示，不再被裁切。" },
                new ChangelogItem { Text = "· 仓库已设为公开，检查更新直接匿名访问 GitHub Releases，无需任何访问令牌：移除“关于”页的 GitHub 访问令牌输入框，更新源说明改为“公开仓库匿名检查，无需令牌”；404、401/403、匿名访问达到每小时 60 次上限分别给出明确的失败原因。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.4.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 侧边栏末项由“更新记录”改为“关于”：页面顶部为“关于”标题，下方显示应用图标、软件名与当前版本（版本号读程序集元数据，改 csproj 即生效）、当前版本发布日期。" },
                new ChangelogItem { Text = "· 新增“应用更新”：点击“检查更新”联网读取 GitHub Releases 上 NetScan 的最新发布版本，在“应用更新”下方直接显示“发现新版本 vX（发布日期）”或“已是最新版本”；发现新版本时可点击“下载新版本”在浏览器打开发布页面。" },
                new ChangelogItem { Text = "· 新增“更新内容”：可展开 / 收起（默认展开），按版本倒序列出每个版本改了什么，每条版本标注发布日期。" },
                new ChangelogItem { Text = "· 更新选项（与 DeskBox 同款开关，持久化到 config\\settings.json）：自动检查（启动后自动检查一次，发现新版本时通知）；自动下载更新（发现新版本后在后台流式下载发布里附带的 NetScan 安装包，完成后提醒安装；按流量计费的网络不会自动下载，可手动点击下载）；显示更新通知（发现新版本或下载完成时用系统托盘通知提醒，点击通知打开发布页或启动安装包，同一版本只提醒一次）。" },
                new ChangelogItem { Text = "· “下载新版本”按钮随状态变化：有安装资产时显示下载进度并在下载完成后变为“安装新版本”；发布未附带安装资产时打开浏览器发布页面。" },
                new ChangelogItem { Text = "· 侧边栏新增“搜索页面”输入框：按页面名称或关键词（如 ping、tcp、日志、版本）过滤左侧导航项，未匹配的导航项隐藏，命中的文字高亮；无匹配时显示“没有匹配的页面”，回车进入第一个匹配页，Esc 清空；侧边栏收起时搜索框自动隐藏。" },
                new ChangelogItem { Text = "· 检查更新在后台异步执行（HttpClient + 取消令牌），不阻塞界面；结果同时写入运行日志（成功 INFO、失败 WARN）；公开仓库匿名检查，无需令牌。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.3.2", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修正默认主题：无配置文件的新机器上由“跟随系统”改为“深色”，与项目界面规范一致；已有 config\\settings.json 的用户不受影响。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.3.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 更换为对应应用图标：exe 文件、主窗口标题栏与任务栏图标同步更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.3.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志关键字筛选命中高亮：命中的文字使用浅色模式黄底深字、深色模式暗黄底亮黄字，一条日志内多处命中全部高亮，按关键字切段渲染（TextBlock + Run），不破坏日志等级配色；关键字变化时重新着色，新进日志按当前关键字高亮。" },
                new ChangelogItem { Text = "· 四款上位工具抽出公共 WPF 类库 000_Shared\\Tools.Wpf.Common：日志条目、Serilog 文件日志服务、日志关键字高亮控件、滚轮优先滚动行为、深/浅主题色板统一由公共库提供，同类功能只维护一处。" },
                new ChangelogItem { Text = "· 关键字过滤统一去除首尾空格后再匹配，与高亮逻辑保持一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.2.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复运行日志页“日志目录”输入框默认为空的问题：现在始终显示当前实际生效的日志目录（默认即软件所在目录），恢复默认后同样回显默认目录路径。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.2.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志新增筛选：DEBUG / INFO / WARN / ERROR 等级多选，快捷组合（全部等级 / INFO 及以上 / 警告与错误 / 仅错误 / 自定义），按时间、等级、内容关键字包含匹配（不区分大小写）；筛选条件自动保存到 config\\settings.json，下次启动保持。" },
                new ChangelogItem { Text = "· 更新记录为每个版本标注发布日期。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.1.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复 UDP 扫描 1-65535 等大范围时界面无响应：UDP“开放或过滤”端口默认只统计数量、不逐条加入列表和日志；需要查看时可在端口扫描页勾选“显示开放或过滤”，最多列出前 2000 个。" },
                new ChangelogItem { Text = "· 扫描结果改为整体批量替换集合、一次刷新界面；仅对确认开放的端口逐条记录日志，避免海量结果导致界面卡死和日志文件暴涨。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.1.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 新增 UDP 端口扫描：端口扫描页可选择 TCP 或 UDP 协议；UDP 采用空数据报探测，收到 UDP 应答判定为“开放”，收到 ICMP 端口不可达判定为“关闭”，超时无应答判定为“开放或过滤”。" },
                new ChangelogItem { Text = "· 常用端口预设随协议切换（UDP 内置 DNS、DHCP、NTP、SNMP、mDNS、EtherNet/IP 2222、PROFINET、BACnet/IP 等常用端口），服务名库补充 UDP 服务；结果列表增加“说明”列并展示 UDP 统计（确认开放 / 开放或过滤 / 关闭）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0.3", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复滚轮跟随鼠标滚动：页面高度贴合 NavigationView 内容视口，避免外层页面抢走滚轮；鼠标停在活跃设备列表、开放端口列表或运行日志时，滚轮直接滚动当前控件，滚到顶部 / 底部边界后再冒泡给外层。" },
                new ChangelogItem { Text = "· 更新记录页当时改为页面内 ScrollViewer 并禁用横向滚动，长文本自动换行完整显示；现随版本页并入“关于”页的“更新内容”区域。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0.2", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复启动或切换页面时提示“在 System.Windows.Markup.StaticResourceHolder 上提供值时引发了异常”：移除引用不存在资源 ScrollViewerStyle 的全局样式，页面 ScrollViewer 直接挂载滚轮附加行为。" },
                new ChangelogItem { Text = "· 修复关闭程序时偶发“Could not get window handle”未处理异常：主题服务记录系统主题监听状态，关闭窗口时仅解除已建立的监听并安全处理句柄已销毁的情况。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 界面规范完善：界面支持深色 / 浅色 / 跟随系统三种主题，可在标题栏切换并持久化（当前规范为默认深色）。" },
                new ChangelogItem { Text = "· 应用图标接入：窗口标题栏、任务栏与 exe 使用 Assets\\app.ico，可用同名图标文件直接替换。" },
                new ChangelogItem { Text = "· 滚轮跟随鼠标：鼠标停在活跃设备列表、开放端口列表或运行日志等可滚动区域上时，滚轮先滚动该区域，滚到边界后再滚外层。" },
                new ChangelogItem { Text = "· 底部状态栏左侧最新日志按 DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红着色；设备发现、端口扫描页补齐页面标题与一行说明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0.0", Date = "2026-12-24", Type = "框架更新",
            Items =
            [
                new ChangelogItem { Text = "· 扫描性能优化：将活跃 IP 扫描拆分为“ICMP Ping 阶段 + ARP 补充探测阶段”，Ping 默认超时由 800 ms 调整为 300 ms，默认并发由 64 提升至 128；Ping 无响应地址改为用独立工作线程并发执行 SendARP（最多 256 个），不再阻塞线程池。" },
                new ChangelogItem { Text = "· 扫描过程按阶段显示状态：Ping 探测 → 解析 MAC/主机名 → ARP 补充探测 → 解析新设备信息，/24 网段扫描速度明显提升；大网段开启 ARP 补充探测时日志会给出耗时提示。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0.0", Date = "2026-12-24", Type = "初版发布",
            Items =
            [
                new ChangelogItem { Text = "· 设备发现：枚举本机已启用的 IPv4 网卡，自动计算网段、可用主机范围与主机数量；支持刷新网卡，默认优先选择带网关的物理网卡。" },
                new ChangelogItem { Text = "· 活跃 IP 扫描：在所选网卡对应的网段内并发发送 ICMP Ping，实时显示扫描进度与活跃设备数量；支持 ARP 补充探测（可发现禁 ping 设备）、反向解析主机名，并显示 IP、MAC、延迟、探测方式。" },
                new ChangelogItem { Text = "· 端口扫描：选中活跃设备后进入端口扫描页，使用 TCP connect 探测开放端口；内置常用端口（含 S7 102、Modbus TCP 502、EtherNet/IP 44818、OPC UA 4840 等工业端口）、1-1024、1-65535 以及自定义端口列表（支持 80,443,8000-8100 形式）。" },
                new ChangelogItem { Text = "· 结果展示：开放端口列表显示端口、服务名、协议、状态、连接耗时；扫描过程显示进度与已发现数量，支持随时停止与清空结果。" },
                new ChangelogItem { Text = "· 日志功能：DEBUG（灰）/ INFO（浅色）/ WARN（黄）/ ERROR（红）四级着色，最新日志在底部并自动滚动；Serilog 按天滚动落盘，默认存软件所在目录，可在“运行日志”页单独设置存储目录并持久化。" },
                new ChangelogItem { Text = "· 界面主题：使用 WPF-UI 的 FluentWindow 与 NavigationView，支持深色 / 浅色 / 跟随系统三种模式，标题栏即时切换并持久化；按钮、输入框、下拉框、复选框统一 26px 高度并保留间距。" },
                new ChangelogItem { Text = "· 技术栈：.NET 10 / C# / WPF / MVVM（CommunityToolkit.Mvvm）/ 依赖注入（Microsoft.Extensions.DependencyInjection）/ WPF-UI 4.3.0 / Serilog 4.4.2；网络探测使用 .NET 内置 Ping、TcpClient 与 Windows iphlpapi!SendARP。" },
            ]
        },
    ];
}

