# SinsegyeRteManager 控制器管理工具 · 源码分发包

- 版本：v1.5.1.1
- 发布日期：2026-12-24
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 第三方库：SSH.NET 2026.0.1（SSH 通道）、WPF-UI 4.3.0、CommunityToolkit.Mvvm 8.4.2、Serilog 4.4.2

## 一、包内结构

```text
SinsegyeRteManager-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色）
└─ SinsegyeRteManager/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ SinsegyeRteManager.sln       解决方案（含公共库共 2 个项目）
      ├─ App.xaml / App.xaml.cs       启动、依赖注入、主题与日志初始化
      ├─ Assets/app.ico, app.png      应用图标（同名覆盖即可替换）
      ├─ Resources/amidelnx_64        写入 SN 前自动上传到控制器的必要文件
      ├─ Views/Pages/                 RTE 服务、DEB 安装、CPU 分配、资产信息、运行日志、更新记录
      ├─ ViewModels/                  MainViewModel（连接、终端、各页命令）
      ├─ Services/                    SSH、命令执行、脚本组装、主题、对话框、剪贴板
      ├─ Models/                      连接参数、CPU 核心选项
      ├─ Infrastructure/              设置持久化、主题、文件夹选择
      ├─ Behaviors/                   PasswordBox 绑定辅助
      └─ Converters/                  值转换器
```

> `SinsegyeRteManager.csproj` 通过 `..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，**`000_Shared` 与 `SinsegyeRteManager` 必须保持同级目录**。

## 二、直接运行（免安装）

使用分发包中的 `SinsegyeRteManager.exe`，双击即用，无需安装 .NET 运行时。

## 三、源码编译

```powershell
dotnet build .\SinsegyeRteManager\source\SinsegyeRteManager.sln -c Release

dotnet publish .\SinsegyeRteManager\source\SinsegyeRteManager.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（主机、用户名、端口、主题、日志目录） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\SinsegyeRte-yyyyMMdd.log`，可在“运行日志”页另设目录 |

程序不存明文密码：连接密码只在运行时内存中使用，配置文件不保存口令。

## 五、使用前提

- 目标控制器需开放 **SSH（默认 22 端口）** 且账号具备 `sudo` 权限（重启 / 停止服务、写入 SN 需要）。
- 写入 SN 前会检查 `/home/<用户>/amidelnx_64` 是否存在，不存在则用包内 `Resources\amidelnx_64` 自动上传并授权，无需手工准备。
- DEB 安装、服务重启等操作会实际改动控制器状态，操作前请确认处于允许的调试窗口。

## 六、功能说明

见 `SinsegyeRteManager\软件功能说明.html`。
