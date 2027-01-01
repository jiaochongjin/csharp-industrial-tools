using Tools.Wpf.Common.Updates;

namespace BatchPrinter;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.7.3.9", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = true,
            Items =
            [
                new ChangelogItem { Category = "视觉规范", Text = "按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；预着色环境光同步强调色，保留柔和卡片阴影，不引入装饰性渐变；参数表单、日志与表格维持紧凑布局。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.8", Date = "2027-01-01", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "侧边栏搜索", Text = "侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字、深色深青蓝底亮青字，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.7", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "应用更新下载目录支持两种选择：默认仍下载到原目录 %LOCALAPPDATA%\\BatchPrinter\\updates\\v版本\\；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 config\\update-options.json，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.6", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面精简", Text = "界面文案精简：删除主界面、打印任务、运行日志、打印设置与关于页的说明性副标题、静态 Tooltip 与长提示；隐藏日志筛选说明与空状态第二段引导、打印设置页说明条，任务空状态与失败图例精简；关于页删除技术栈与应用介绍并启用紧凑更新面板；任务操作状态文案改为简短事实，保留必要控件标签、状态/进度、错误原因、版本与更新信息。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.5", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "修复应用更新下载长时间卡在 0% 或下载到 95% 后提示“所有下载源均失败”的问题：公共下载器新增并优先使用实测高速的备用镜像 https://gh-proxy.org/，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.4", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 修复", Text = "应用更新改为全局共享 UpdateManager：启动后按“自动检查”开关只联网检查一次，进入或返回“关于”页只显示已缓存的检查结果，不再每次进入页面都请求 GitHub；切换其它页面后检查状态仍保留。" },
                new ChangelogItem { Category = "Bug 修复", Text = "下载任务、进度与完成状态由全局 UpdateManager 持有：点击下载后切换到其它页面，下载继续在后台进行；返回“关于”页仍显示当前进度或“安装新版本”，不重新下载、不丢失进度。" },
                new ChangelogItem { Category = "Bug 修复", Text = "下载失败时在界面明确显示原因并写运行日志，同时提供“重试”按钮；保留 .part 临时文件，重试沿用当前版本与下载地址，通过 Range 请求尽量断点续传，服务端不支持时提示并从头开始下载，不重复走检查更新流程。" },
                new ChangelogItem { Category = "界面优化", Text = "侧边栏“关于”文字旁新增更新状态提示小圆点：发现新版本 / 正在下载显示强调色，已下载待安装显示成功色；配 Tooltip 与无障碍文字（“发现新版本 vX”“正在下载 45%”“可安装新版本”），状态由全局 UpdateManager 驱动并跨页面保持，无更新状态时隐藏。" },
            ]
        },        new ChangelogEntry
        {
            Version = "1.7.3.3", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "对齐最新项目说明的“Apple 风格强化规范”（自 NetScan v1.2.1.0 起的默认落地基线）：页面大标题改为 30px Bold、行高 38，说明文字 13px，页面主边距 28,18,28,26，页头与内容间距 16px。" },
                new ChangelogItem { Category = "界面优化", Text = "外层主卡片保留 28px 圆角与 24px 内边距，卡片内设置项 / 信息项 / 功能说明改为 18px 圆角、1px 描边的内嵌分组（InsetGroupStyle / InfoStripStyle）；文档列表与日志列表改为 16px 圆角内嵌分组，表头 36px、行高 34px，空状态时折叠列表避免遮住表头。" },
                new ChangelogItem { Category = "界面优化", Text = "柔和阴影与半透明材质：卡片统一 Shadow.Card（BlurRadius 18、ShadowDepth 4、Direction 270、Performance 渲染；浅色 RGB(24,38,66) 13%，深色黑色 28%）；窗口背景、标题栏 / 状态栏、卡片、内嵌分组使用半透明色，窗口加入两处预着色径向渐变环境光（不使用实时 BlurEffect）；高对比度下关闭 Mica、阴影与环境光，回落系统语义色。" },
                new ChangelogItem { Category = "界面优化", Text = "三页视觉统一：卡片标题配 32×32 淡蓝图标底座 + 16px 线性 SymbolIcon；文档计数、日志筛选统计、版本号与发布日期改为胶囊标签（PillBadgeStyle）；打印任务页操作区、运行日志页目录工具栏与筛选区、关于页功能说明改为内嵌分组 + 分隔线；打印设置窗口同步半透明标题栏材质。" },
                new ChangelogItem { Category = "体验优化", Text = "侧边栏与动效性能：导航页启用 NavigationCacheMode=Enabled 复用页面实例；NavigationView 设 Transition=None、TransitionDuration=0，侧边栏宽度 216、搜索框占位统一为“搜索”，折叠时在同一位置显示 36×36 搜索图标按钮，点击展开侧边栏并自动聚焦搜索框（与 Ctrl+F 一致）。" },
                new ChangelogItem { Category = "可访问性", Text = "页面入场动效调整为 0.30 秒淡入 + 6px 上移，动画期间对页面启用 DPI 对齐的 BitmapCache，动画完成或页面卸载时立即清除缓存并还原变换与透明度，避免快速切页残留与点击卡顿；系统“减少动态效果”时跳过动画。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.2", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "架构重构", Text = "按最新项目说明重写分层架构：Core（模型 / 集合 / 文档格式）← Services（IPrintEngine、IBatchPrintService、IDocumentScanService、IReimburseDetector、IPrinterService、IFolderPickerService、IThemeService）← Infrastructure（PrintEngine、BatchPrintService、DocumentScanService、ReimburseDetector、PrinterService、FolderPickerService、Theme、Settings）← ViewModels ← Views。" },
                new ChangelogItem { Category = "架构重构", Text = "打印流程编排从 ViewModel 下沉到 BatchPrintService（逐项打印、报销识别加倍、文件夹之间插空白分隔页）；报销识别独立为 ReimburseDetector，文件夹扫描独立为 DocumentScanService（后台线程递归扫描，不阻塞界面）；Mvvm 改用成熟开源库 CommunityToolkit.Mvvm 8.4.2。" },
                new ChangelogItem { Category = "界面优化", Text = "按 Apple 设计风格重写全部界面：深浅两套 Apple 灰阶色板（深色 #18181B / 浅色 #F2F2F5 背景，28px 圆角大卡片、16px 圆角内嵌状态条），主色按钮为实心蓝、危险操作（清空列表 / 停止打印 / 清空日志）为独立 Danger 按钮；页面标题 20 / 卡片标题 15 / 正文 13 / 说明 12 字号阶梯，统一 2px 强调色键盘焦点环。" },
                new ChangelogItem { Category = "界面优化", Text = "结构重排：打印任务页顶部一张卡片完成文档管理、打印机、报销打印与进度 / 主操作（进度条 + 开始打印 / 停止打印），下方文档列表为主视觉，状态列同时用图标与文字表达（打印中 / 已打印 / 失败），并给出状态图例与空状态引导；运行日志页按等级多选、快捷组合、关键字筛选并高亮命中；关于页版本号与发布日期改为数据绑定。" },
                new ChangelogItem { Category = "体验优化", Text = "清空 / 移除文档列表、清空日志改为就地提示 + 撤销，不弹阻塞式确认框；添加文件夹扫描期间主按钮与相关操作禁用并显示“正在扫描…”，扫描无结果改为界面提示与日志警告；空列表 / 无打印机等不再弹出消息框。" },
                new ChangelogItem { Category = "可访问性", Text = "新增页面进入动效（0.34 秒淡入上移，系统关闭动画时自动跳过）、Windows 高对比度模式适配（系统语义色画刷并关闭 Mica）、“减少动态效果”遵循系统设置；Ctrl+F 聚焦页面搜索、Ctrl+1~3 切换功能页，按钮补充快捷键与用途提示。" },
                new ChangelogItem { Category = "功能优化", Text = "打印进度条按已处理文档数实时推进；批量打印结束后的结果摘要与停止打印行为保持原逻辑；日志目录设置改为持久化到 config\\settings.json（原 config\\log-settings.json），界面集合上限提升到 2000 条并整批刷新降低大量日志时的界面卡顿。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。" },
                new ChangelogItem { Category = "Bug 修复", Text = "修复窗口标题中的版本号硬编码为 v1.7.2.0 的问题：窗口标题与标题栏改为绑定程序集版本号，随版本自动更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3.0", Date = "2026-12-28", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "点击“应用更新”卡片里的“更新内容”按钮改为弹出窗口：窗口顶部下拉框可选择不同版本，查看各版本的更新内容。" },
                new ChangelogItem { Category = "功能优化", Text = "“自动检查 / 自动下载更新 / 显示更新通知”三个更新开关折叠到“应用更新”卡片内的“更新选项”中，默认收起。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.2.0", Date = "2026-12-28", Type = "功能新增",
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
            Version = "1.7.1.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 更换为对应应用图标：exe 文件、主窗口标题栏与任务栏图标同步更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.1.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志关键字筛选命中高亮：命中的文字使用浅色模式黄底深字、深色模式暗黄底亮黄字，一条日志内多处命中全部高亮，按关键字切段渲染（TextBlock + Run），不破坏日志等级配色；关键字变化时重新着色，新进日志按当前关键字高亮。" },
                new ChangelogItem { Text = "· 四款上位工具抽出公共 WPF 类库 000_Shared\\Tools.Wpf.Common：日志条目、Serilog 文件日志服务、日志关键字高亮控件、滚轮优先滚动行为、深/浅主题色板统一由公共库提供，同类功能只维护一处。" },
                new ChangelogItem { Text = "· 关键字过滤统一去除首尾空格后再匹配，与高亮逻辑保持一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.0.0", Date = "2026-12-24", Type = "功能新增",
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
            Version = "1.6.0.0", Date = "2026-12-24", Type = "框架更新：按项目说明统一界面框架",
            Items =
            [
                new ChangelogItem { Text = "· 主界面按项目说明统一为 WPF-UI FluentWindow + 左侧 NavigationView 侧边栏（汉堡按钮可收起为仅图标），导航项为 SymbolIcon 字体图标 + 文字，选中项高亮并带左侧竖条。" },
                new ChangelogItem { Text = "· 功能拆分为独立页面并使用 Frame 导航：打印任务 → 运行日志 → 更新记录；每页顶部为“页面标题（加粗）+ 一行说明”，正文使用圆角卡片承载。" },
                new ChangelogItem { Text = "· 全局控件样式改为基于 WPF-UI 默认控件样式统一覆盖（按钮、输入框、下拉框、复选框、单选框统一 26px 高度，按钮 8px 间距，输入框 12px 间距），主按钮 / 普通按钮 / 危险按钮悬停与按下分色，禁用态在深浅模式下均可读。" },
                new ChangelogItem { Text = "· 深色 / 浅色 / 跟随系统三主题：标题栏切换即时生效并持久化到 config\\settings.json，首次启动默认深色；自定义配色全部走 DynamicResource 画刷，随主题同步切换。" },
                new ChangelogItem { Text = "· 运行日志独立成“运行日志”页：保持按等级着色（DEBUG 灰 / INFO 浅 / WARN 黄 / ERROR 红）、最新在底部并自动滚动、日志目录可设置并恢复默认。" },
                new ChangelogItem { Text = "· 底部状态栏固定高度：左侧显示最新一条日志（按等级着色），右侧显示打印机、文档数量、打印状态与版本号汇总；滚轮优先滚动鼠标下的可滚动控件。" },
                new ChangelogItem { Text = "· 引入依赖注入（DI）组装服务、视图模型与页面；接入应用图标占位（替换 Assets\\app.ico 即可换图标）。" },
                new ChangelogItem { Text = "· 批量打印、报销识别、文件夹分隔页等业务功能保持不变。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.1.0", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 日志功能按项目说明重构：DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红 四级分级着色，最新日志在底部并自动滚动。" },
                new ChangelogItem { Text = "· 日志落盘（Serilog）：按天滚动保留 31 天；默认存软件目录，可在日志面板单独设置目录、恢复默认，设置保存到 config\\log-settings.json。" },
                new ChangelogItem { Text = "· 界面统一：按钮/输入框/下拉框/复选框统一 26px 高度并保留间距；表格内文字完整显示；按钮悬停变浅、按下变深，禁用态可读。" },
                new ChangelogItem { Text = "· 版本号统一为四段（主.框架.功能.Bug）；修复“打印设置”窗口按钮行与说明文字共用同一网格行的问题。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 报销打印改为扫描 PDF 文本内容识别（PdfPig）：匹配 铁路电子客票/火车票/12306、航空运输电子客票行程单/电子客票/机票/航班、增值税专用发票/专用发票/专票；非 PDF 或文本未命中时回退文件名关键字判断。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 新增“报销打印”开关：勾选后自动识别文件名中的火车票、飞机票、专票，命中票据自动打印 2 份，其余文档按原份数打印。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 按文件夹分组打印：每个文件夹的文档打印完成后，若后面还有另一个文件夹的文档，自动插入 1 张空白分隔页；单独添加的文档不插页。" },
                new ChangelogItem { Text = "· 默认使用单面打印：图片/渲染路径与 PDF 直接打印都会临时应用“单面”设置，打印结束后恢复打印机原有默认值。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 改用成熟 NuGet 库 PDFtoPrinter（1.5.6）直接打印 PDF，原始 PDF 直接送给打印机，不再先转图片；直打失败自动回退 PDFium 渲染打印。" },
                new ChangelogItem { Text = "· “打印设置”中可勾选/取消“PDF 直接打印”，取消后强制走渲染打印，便于兼容不支持 PDF 直接打印的打印机。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.2", Date = "2026-12-23", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复 PDF 打印全部失败（Cannot access a closed file）：PDFtoImage 每次调用后会关闭输入流，改为每页使用独立的 MemoryStream 重新读取。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.1", Date = "2026-12-23", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复添加文档后“开始打印”按钮未刷新可用状态、始终为禁用导致无法打印的问题；文档勾选状态变化时也会同步刷新。" },
                new ChangelogItem { Text = "· 修复“开始打印 / 停止打印”按钮重叠问题：打印操作独立成行，“停止打印”常驻并按打印状态启用/禁用。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· “添加文件夹”支持一次多选多个文件夹，自动递归扫描每个文件夹及其所有子文件夹中的支持文档。" },
                new ChangelogItem { Text = "· 界面调整为卡片布局，增加“更新记录”页，集中显示版本号、版本说明与各版本修改原因。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0", Date = "2026-12-23", Type = "初版发布",
            Items =
            [
                new ChangelogItem { Text = "· 初版：批量打印软件，界面与功能参考 Print Conductor。" },
                new ChangelogItem { Text = "· 支持添加文档 / 添加文件夹、打印机选择与打印机属性、打印设置（份数、纸张、方向、双面）。" },
                new ChangelogItem { Text = "· 文档列表支持全选 / 取消全选 / 移除勾选 / 清空，逐文档显示打印状态与进度。" },
                new ChangelogItem { Text = "· 增加运行日志（最新日志在底部自动滚动）与版本号。" },
            ]
        },
    ];
}

