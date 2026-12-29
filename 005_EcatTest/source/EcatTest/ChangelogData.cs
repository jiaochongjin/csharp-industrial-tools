using Tools.Wpf.Common.Updates;

namespace EcatTest;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.0.2.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = true,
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

