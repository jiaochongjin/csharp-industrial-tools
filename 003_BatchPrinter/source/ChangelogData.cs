using Tools.Wpf.Common.Updates;

namespace BatchPrinter;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.7.3.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = true,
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

