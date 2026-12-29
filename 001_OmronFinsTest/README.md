# OmronFinsTest 欧姆龙 FINS 变量测试台 · 源码分发包

- 版本：v1.2.5.1
- 发布日期：2026-12-29
- 本次更新（v1.2.5.1）：按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。
- 功能更新（v1.2.5.0）：轴控制页 A/B 两轴改为等宽双卡且界面结构完全一致（使能 / 故障 / 齿轮状态灯、目标值与下发、2×3 等宽命令按钮、反馈表；未配置 InGear 变量的轴齿轮同步按钮置灰并提示原因）；测试序列按 A/B 轴拆分为两张等宽卡片，各自使用独立脚本 `config/test-sequence-A.json` / `config/test-sequence-B.json`，各自运行 / 取消互不锁定，可同时并行运行；断线（自动重连或手动断开）同时取消两轴序列，重连后需手动再次点击运行。
- 界面更新（v1.2.4.1 起）：按项目说明升级为 Apple 官网卡片式界面——深 / 浅两套灰阶配色（不使用纯黑 / 纯白）、卡片圆角 28px、卡片间距 20px、柔和阴影；各页面采用“1 张主角卡 + 若干小卡”网格布局；标题栏绑定“软件名 · 英文名 · 版本号”，关于页当前版本号与发布日期读取程序集 / 更新记录。
- 关于页与联网更新：侧边栏末项改为“关于”页（应用图标、软件名、当前版本与发布日期）；新增“应用更新”联网更新（公共库 Tools.Wpf.Common 统一提供：检查更新 / 后台下载安装 / 三个更新开关 / 更新内容，公开仓库匿名检查无需令牌，开关存 config\update-options.json）；新增侧边栏“搜索页面”过滤并高亮命中，回车进入第一个匹配页、Esc 清空；点击“更新内容”按钮弹出窗口，可在顶部下拉框选择不同版本查看各版本更新内容；三个更新开关折叠在“应用更新”卡片的“更新选项”中，默认收起。
- 目标框架：.NET 10（界面 `net10.0-windows`，核心库与后台程序 `net10.0`）
- 第三方库：POmronFinsTCP.Net 3.4.1（FINS）、WPF-UI 4.3.0、ScottPlot.WPF 5.1.59、Serilog 4.4.2

## 一、包内结构

```text
OmronFinsTest-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色）
└─ OmronFinsTest/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ OmronFinsTest.sln            解决方案（4 个项目）
      ├─ README.md                    技术说明：变量表、序列格式、地址映射、排错记录
      ├─ docs/                        界面截图
      └─ src/
         ├─ Fins.Core/                协议与业务核心库（无 UI 依赖）
         ├─ Fins.TestApp/             WPF 测试界面（输出 OmronFinsTest.exe）
         └─ Fins.BackendHost/         控制台后台程序（脚本 / 交互两种模式）
```

> `Fins.TestApp.csproj` 通过相对路径 `..\..\..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，因此 **`000_Shared` 与 `OmronFinsTest` 必须保持同级目录**。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `OmronFinsTest-v1.2.5.1\` 文件夹：`OmronFinsTest.exe` 双击即用，无需安装 .NET 运行时；后台批处理用 `Fins.BackendHost.exe`。整个版本文件夹拷走即可运行。

## 三、源码编译

环境要求：Windows 10/11 + .NET 10 SDK。

```powershell
# 编译全部（界面 + 核心库 + 后台程序）
dotnet build .\OmronFinsTest\source\OmronFinsTest.sln -c Release

# 界面：自包含单文件（推荐分发给其它机器）
dotnet publish .\OmronFinsTest\source\src\Fins.TestApp\Fins.TestApp.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

# 后台程序
dotnet publish .\OmronFinsTest\source\src\Fins.BackendHost\Fins.BackendHost.csproj -c Release -r win-x64 --self-contained true
```

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 变量表 / 连接记忆 / 测试序列 | `<软件目录>\config\`（`tags.json`、`connection.json`、`test-sequence-A.json`、`test-sequence-B.json`，A/B 轴各自独立） |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\FinsTest-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不写注册表，整个目录拷走即可运行。

## 五、使用前提

- 目标 PLC 需启用 **FINS/TCP（默认 9600 端口）**，节点号一般取 IP 末位。
- 所用开源库 `Link()` 会先 ICMP ping 目标，**PLC 禁 ping 时无法连接**（库的硬限制）。
- 位读写采用“读整字 → 改位 → 写回”，不是原子操作，只适合上位机独占的按钮类变量。
- 变量表按 D 区（0x82）换算，若现场 `%M` 映射到 W 区，改 `config\tags.json` 的 `Area`。

## 六、功能说明

见 `OmronFinsTest\软件功能说明.html`；变量映射、序列步骤格式、自定义扩展等技术细节见 `OmronFinsTest\source\README.md`。
