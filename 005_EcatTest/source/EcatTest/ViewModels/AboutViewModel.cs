using CommunityToolkit.Mvvm.ComponentModel;
using EcatTest.Core;
using EcatTest.Core.Models;

namespace EcatTest.ViewModels;

public sealed class AboutViewModel : ObservableObject
{
    public AboutViewModel()
    {
        UpdateRecords =
        [
            new UpdateRecord("1.0.1.0", "2026-12-28",
            [
                new UpdateItem("功能新增", "侧边栏末项由“更新记录”改为“关于”页面：显示应用图标、软件名、当前版本与发布日期。"),
                new UpdateItem("功能新增", "新增“应用更新”（联网更新，公共库 Tools.Wpf.Common 统一提供）：读取 GitHub Releases 上本软件的最新发布（公开仓库匿名检查，无需令牌），支持检查更新、后台下载 / 安装新版本、检查结果提示并写入运行日志；三个更新开关（自动检查 / 自动下载更新 / 显示更新通知）持久化到 config\\update-options.json。"),
                new UpdateItem("功能新增", "新增侧边栏“搜索页面”输入框：按页面名称或关键词过滤导航项并高亮命中文字，无匹配时提示“没有匹配的页面”，回车进入第一个匹配页，Esc 清空。")
            ]),
            new UpdateRecord("1.0.0.1", "2026-12-25",
            [
                new UpdateItem("Bug修复", "修复标题栏“主题”下拉框选中项与下拉列表文字不显示的问题：主题选项绑定的字段由不存在的 DisplayName 改为 Name，并统一 ComboBox / ComboBoxItem 在浅色、深色主题下的文字颜色。")
            ]),
            new UpdateRecord("1.0.0.0", "2026-12-25",
            [
                new UpdateItem("框架更新", "引入 WPF-UI 4.3（FluentWindow + 左侧 NavigationView），默认深色，可在标题栏切换深色 / 浅色 / 跟随系统；复用 000_Shared/Tools.Wpf.Common 的统一色板、日志筛选高亮、滚轮跟随与版本组件。"),
                new UpdateItem("功能新增", "新增网口适配器枚举与选择（NPF 名称、类型、链路、MAC 分类显示）、EtherCAT 从站扫描（Vendor / Product / Revision / 状态 / AL 状态码 / DC / IO 位宽 / 自动 PDO 映射）；新增从站状态切换（INIT / PRE-OP / SAFE-OP / OP，单站或全部）与 SDO 读写（多数据类型、Abort Code 解释、快捷读取 0x1000 / 0x1008 / 0x1018 / 0x1C12 / 0x1C13）。"),
                new UpdateItem("功能新增", "新增 ESI XML 导入 / 文件夹导入 / 拖拽 / 删除与自动匹配、对象字典树双击填入 SDO；新增过程数据周期收发（周期 µs 自由输入、预设快捷值、输出十六进制下发、输入十六进制可暂停刷新、WKC / 周期 / 抖动统计）；新增 TX / RX 报文监控与 EtherCAT 数据报解析、方向 / 命令 / 仅 EtherCAT 过滤、保留条数设置、PCAP 导出；新增运行日志等级多选筛选 / 快捷组合 / 关键字高亮与日志目录设置。"),
                new UpdateItem("Bug修复", "初始版本，无历史缺陷；Bug 修复序号初始为 0。")
            ])
        ];
    }

    public string AppName => AppInfo.AppName;

    public string Title => AppInfo.Title;

    public string VersionText => AppInfo.Version;

    public string ReleaseDateText => AppInfo.ReleaseDate;

    public string Description => AppInfo.Description;

    public string TechStackText =>
        "运行时：.NET 10 / WPF（C#）  ｜  界面：WPF-UI 4.3（Fluent）  ｜  架构：MVVM（CommunityToolkit.Mvvm）+ 分层 Views → ViewModels → Services/Core → Infrastructure + 依赖注入\n" +
        "EtherCAT 主站：SOEM 1.4.0（原生 soem_bridge.dll）  ｜  ESI 解析：Dahlke.EtherCAT.Esi 0.12.1  ｜  PCAP 导出：SharpPcap 6.3.1  ｜  日志：Serilog（Tools.Wpf.Common）";

    public string NativeNoteText =>
        "说明：EtherCAT 主站基于开源 SOEM 1.4.0，通过 Npcap 驱动直接收发原始以太网帧，需要 64 位 Npcap；若网卡被其他抓包/主站软件占用或抓包权限不足，请关闭占用程序或以管理员身份运行。本工具不修改从站固件，SDO 写入与状态切换请确认从站配置后谨慎操作。";

    public IReadOnlyList<UpdateRecord> UpdateRecords { get; }
}