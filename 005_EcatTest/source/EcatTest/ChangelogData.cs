using Tools.Wpf.Common.Updates;

namespace EcatTest;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.0.3.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = true,
            Items =
            [
                new ChangelogItem { Category = "界面更新", Text = "按最新项目说明的 Apple 风格强化规范（NetScan v1.2.1.0 起的默认落地基线）整体升级界面：页面边距 28,18,28,26，30px 加粗大标题（行高 38）与 13px 说明文字；外层主卡片 28px 圆角并统一 Shadow.Card 柔和阴影（BlurRadius 18 / ShadowDepth 4 / Direction 270）；卡片内工具栏 / 设置区改为 18px 圆角内嵌分组（InsetGroupStyle / InfoStripStyle）；卡片标题配 32×32 淡蓝图标底座 + 16px 线性 SymbolIcon，计数、筛选统计与摘要改为胶囊标签（PillBadgeStyle）。" },
                new ChangelogItem { Category = "界面更新", Text = "深 / 浅两套 Apple 灰阶色板增加半透明材质（Chrome / Inset / Panel / Pill / IconChip），主窗口叠加两处预着色径向渐变环境光（GlowA / GlowB，不使用实时 BlurEffect）；高对比度模式使用系统语义色并关闭阴影、环境光与 Mica。六个页面（适配器与扫描、从站与 SDO、过程数据、报文监控、运行日志、关于）全部按新规范重构，列表统一放入 16px 圆角容器（表头 36 / 行高 34 / 无边框），空列表自动折叠表头并显示空状态引导。" },
                new ChangelogItem { Category = "界面优化", Text = "侧边栏宽度调整为 216，搜索框占位统一为“搜索”；导航项启用 NavigationCacheMode=Enabled 复用页面实例，NavigationView 关闭切换过渡（Transition=None / TransitionDuration=0）；侧边栏折叠时显示 36×36 搜索图标按钮，点击自动展开并聚焦搜索框（与 Ctrl+F 一致）；页面采用 0.30 秒淡入 + 6px 上移动效（系统关闭动画时跳过），动画期间启用与 DPI 对齐的 BitmapCache 并在完成 / 卸载时清除。" },
                new ChangelogItem { Category = "连接状态", Text = "新增连接状态统一配色（与项目说明一致）：网口链路已连接 = 绿色，未连接 / 未知 = 灰色，链路断开 / 连接失败 = 红色，连接中 = 黄色；在“适配器与扫描”页卡片右上角以胶囊显示当前网口链路状态，通过 ConnectionStatePillStyle / ConnectionStateTextStyle 语义样式集中维护。" },
                new ChangelogItem { Category = "界面优化", Text = "“清空报文”与“清空日志”改为独立红色 Danger 按钮；页面标题、卡片副标题与说明层级统一；日志筛选统计改为胶囊展示；关于页改为图标底座 + 胶囊版本 / 发布日期 + 功能说明内嵌分组 + 技术栈与使用说明折叠面板。" },
            ]
        },        new ChangelogEntry
        {
            Version = "1.0.2.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.2.0", Date = "2026-12-28", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "点击“应用更新”卡片里的“更新内容”按钮改为弹出窗口：窗口顶部下拉框可选择不同版本，查看各版本的更新内容。" },
                new ChangelogItem { Category = "功能优化", Text = "“自动检查 / 自动下载更新 / 显示更新通知”三个更新开关折叠到“应用更新”卡片内的“更新选项”中，默认收起。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.1.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "侧边栏末项由“更新记录”改为“关于”页面：显示应用图标、软件名、当前版本与发布日期。" },
                new ChangelogItem { Category = "功能新增", Text = "新增“应用更新”（联网更新，公共库 Tools.Wpf.Common 统一提供）：读取 GitHub Releases 上本软件的最新发布（公开仓库匿名检查，无需令牌），支持检查更新、后台下载 / 安装新版本、检查结果提示并写入运行日志；三个更新开关（自动检查 / 自动下载更新 / 显示更新通知）持久化到 config\\update-options.json。" },
                new ChangelogItem { Category = "功能新增", Text = "新增侧边栏“搜索页面”输入框：按页面名称或关键词过滤导航项并高亮命中文字，无匹配时提示“没有匹配的页面”，回车进入第一个匹配页，Esc 清空。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0.1", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Category = "Bug修复", Text = "修复标题栏“主题”下拉框选中项与下拉列表文字不显示的问题：主题选项绑定的字段由不存在的 DisplayName 改为 Name，并统一 ComboBox / ComboBoxItem 在浅色、深色主题下的文字颜色。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0.0", Date = "2026-12-25", Type = "框架更新 / 功能新增",
            Items =
            [
                new ChangelogItem { Category = "框架更新", Text = "引入 WPF-UI 4.3（FluentWindow + 左侧 NavigationView），默认深色，可在标题栏切换深色 / 浅色 / 跟随系统；复用 000_Shared/Tools.Wpf.Common 的统一色板、日志筛选高亮、滚轮跟随与版本组件。" },
                new ChangelogItem { Category = "功能新增", Text = "新增网口适配器枚举与选择（NPF 名称、类型、链路、MAC 分类显示）、EtherCAT 从站扫描（Vendor / Product / Revision / 状态 / AL 状态码 / DC / IO 位宽 / 自动 PDO 映射）；新增从站状态切换（INIT / PRE-OP / SAFE-OP / OP，单站或全部）与 SDO 读写（多数据类型、Abort Code 解释、快捷读取 0x1000 / 0x1008 / 0x1018 / 0x1C12 / 0x1C13）。" },
                new ChangelogItem { Category = "功能新增", Text = "新增 ESI XML 导入 / 文件夹导入 / 拖拽 / 删除与自动匹配、对象字典树双击填入 SDO；新增过程数据周期收发（周期 µs 自由输入、预设快捷值、输出十六进制下发、输入十六进制可暂停刷新、WKC / 周期 / 抖动统计）；新增 TX / RX 报文监控与 EtherCAT 数据报解析、方向 / 命令 / 仅 EtherCAT 过滤、保留条数设置、PCAP 导出；新增运行日志等级多选筛选 / 快捷组合 / 关键字高亮与日志目录设置。" },
                new ChangelogItem { Category = "Bug修复", Text = "初始版本，无历史缺陷；Bug 修复序号初始为 0。" },
            ]
        },
    ];
}

