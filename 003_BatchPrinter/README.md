# BatchPrinter 批量打印软件 · 源码分发包

- 版本：v1.7.1.1
- 发布日期：2026-12-24
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 第三方库：PDFtoPrinter 1.5.6（PDF 直打）、PdfPig 0.1.16（PDF 文本识别）、PDFtoImage 6.1.0、WPF-UI 4.3.0、Serilog 4.4.2

## 一、包内结构

```text
BatchPrinter-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色）
└─ BatchPrinter/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ BatchPrinter.sln             解决方案（含公共库共 2 个项目）
      ├─ 界面截图.png                 主界面参考图
      ├─ App.xaml / App.xaml.cs       启动、依赖注入、主题与日志初始化
      ├─ Assets/app.ico, app.png      应用图标（同名覆盖即可替换）
      ├─ Views/                       MainWindow、PrintSettingsWindow、Pages（任务/日志/更新记录）
      ├─ ViewModels/                  MainViewModel（批量任务、进度、日志）、PrintSettingsViewModel
      ├─ Services/                    PrintEngine（PDF 直打）、PrinterService、PdfTextExtractor（票据识别）
      ├─ Models/                      PrintJobItem、PrintSettings
      └─ Infrastructure/              设置持久化、主题、文件夹选择
```

> `BatchPrinter.csproj` 通过 `..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，**`000_Shared` 与 `BatchPrinter` 必须保持同级目录**。

## 二、直接运行（免安装）

使用分发包中的 `BatchPrinter.exe`，双击即用，无需安装 .NET 运行时。

## 三、源码编译

```powershell
dotnet build .\BatchPrinter\source\BatchPrinter.sln -c Release

dotnet publish .\BatchPrinter\source\BatchPrinter.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

> `PDFtoPrinter_m.exe` 与 `PDF-XChange Viewer Settings.dat` 由 PDFtoPrinter 的 NuGet 包在构建/发布时自动复制，**不要手工放进源码目录**。`csproj` 里已通过 `RemovePdfToPrinterAbsoluteContent` 目标移除其绝对路径 Content，单文件发布才能正常解包运行。

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（打印机、打印设置、日志目录、主题） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天） | `<软件目录>\BatchPrinter-yyyyMMdd.log`，可在“运行日志”页另设目录 |
| PDFtoPrinter 运行伴随文件 | 与 exe 同目录（构建时自动生成） |

## 五、使用要点

- PDF **直接打印原始文件**，不转图片，速度与清晰度都按原件输出。
- 文件夹批量：可多选文件夹并递归扫描子文件夹，文件夹之间插入空白分隔页；默认单面打印。
- 报销打印：按 PDF 文本内容识别火车票 / 飞机票 / 专票，票据类各打印两份。
- 纸张、单双面、方向等设置通过 PDFtoPrinter 临时应用并在结束后恢复原打印机设置。

## 六、功能说明

见 `BatchPrinter\软件功能说明.html`。
