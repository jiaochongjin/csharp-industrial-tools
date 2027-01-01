# BatchPrinter 批量打印软件 · 源码分发包

- 版本：v1.7.3.9（正式版）
- 发布日期：2027-01-01
- 本次更新（v1.7.3.9，Bug 更新）：按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；环境光同步强调色，保留柔和卡片阴影；参数表单、日志与表格维持紧凑布局。
- 上一版更新（v1.7.3.8，Bug 更新）：侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字 `#A8DDF0` / `#063B4C`，深色深青蓝底亮青字 `#17506B` / `#9DEBFF`，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字；该配色规则已写入项目说明。
- 上一版更新（v1.7.3.7，Bug 更新，正式版）：应用更新下载目录支持两种选择：默认仍下载到原目录 `%LOCALAPPDATA%\BatchPrinter\updates\v版本\`；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 `config\update-options.json`，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。
- 上一版更新（v1.7.3.6，Bug 更新）：界面文案精简：删除主界面、打印任务、运行日志、打印设置与关于页的说明性副标题、静态 Tooltip 与长提示；隐藏日志筛选说明与空状态第二段引导、打印设置页说明条，任务空状态与失败图例精简；关于页删除技术栈与应用介绍并启用紧凑更新面板；任务操作状态文案改为简短事实，保留必要控件标签、状态/进度、错误原因、版本与更新信息。
- 上一版更新（v1.7.3.5，Bug 更新）：修复应用更新下载长时间卡在 0% 或下载到 95% 后提示“所有下载源均失败”的问题——公共下载器新增并优先使用实测高速的备用镜像 `https://gh-proxy.org/`，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。
- v1.7.3.4 改动：修复应用更新状态与下载跨页面问题。应用更新改为全局共享 `UpdateManager`：启动后按“自动检查”开关只联网检查一次，进入/返回“关于”页只显示已缓存结果，不再每次进入都请求 GitHub；下载任务、进度与完成状态由全局持有，切换页面后下载继续，返回仍显示进度或“安装新版本”；下载失败明确显示原因并写运行日志，提供“重试”按钮，保留 `.part` 临时文件并支持 Range 断点续传（服务端不支持时提示后从头下载），重试沿用当前版本与下载地址不重复检查；侧边栏“关于”旁新增更新状态小圆点（发现新版本 / 下载中强调色、待安装成功色，配 Tooltip 与无障碍文字）。
- v1.7.3.3 改动：按最新项目说明《Apple 风格强化规范》对齐 NetScan v1.2.1.0 基线。界面：页面统一 28,18,28,26 边距与 30px 大标题、行高 38；工具栏 / 设置区改为 18px 圆角内嵌分组，状态提示条 InfoStrip 14,12；卡片标题配 32×32 图标底座，计数与版本等信息改为胶囊徽标（999 圆角 / 26px / 11,4）；文档列表与日志列表放入 16px 圆角容器，表头高 36、行高 34、边框 0，空列表自动折叠不显示空表头；打印设置窗口标题栏使用 Chrome 底色。主题：深 / 浅两套 Apple 色板（深色 #18181B / 浅色 #F2F2F5），增加半透明材质（Chrome / Inset / Pill / IconChip）与主窗口预着色径向环境光（GlowA / GlowB，不使用实时 BlurEffect），卡片使用 `Shadow.Card` 柔和阴影（浅色透明度 0.13 / 深色 0.28，BlurRadius 18 / Depth 4 / Direction 270）；高对比度模式关闭阴影并使用系统语义色。导航与动效：侧边栏宽 216、页面切换禁用 WPF-UI 过渡并使用 NavigationCacheMode=Enabled 缓存，侧栏折叠时显示搜索图标按钮（点击展开并聚焦搜索框，与 Ctrl+F 一致）；页面进入动效 300ms 淡入 + 6px 上移，动画期间启用 BitmapCache 并在 Completed / Unloaded 时清除。批量打印、报销识别、文件夹分隔页等业务逻辑与 v1.7.3.2 分层架构（Core ← Services ← Infrastructure ← ViewModels ← Views）保持不变；v1.7.3.2 的分层重写内容见更新记录。架构：`Core`（模型 / 集合 / 文档格式）← `Services`（仅接口）← `Infrastructure`（打印、报销识别、文件夹扫描、主题、设置）← `ViewModels`（改用 CommunityToolkit.Mvvm 8.4.2）← `Views`；打印流程编排下沉到 `BatchPrintService`，报销识别独立为 `ReimburseDetector`，文件夹递归扫描独立为 `DocumentScanService`（后台线程扫描）；日志目录设置改为持久化到 `config\settings.json`。界面：按 Apple 设计风格与 NetScan 样板重写全部页面——深浅两套 Apple 灰阶色板（深色 #18181B / 浅色 #F2F2F5，28px 圆角大卡片、16px 圆角内嵌状态条）、实心蓝主按钮与独立红色 Danger 按钮、统一 2px 焦点环、页面进入动效、高对比度适配、Ctrl+F 页面搜索与 Ctrl+1~3 切换页面；打印任务页顶部操作卡（文档管理 / 打印机 / 报销打印 / 进度条 + 开始打印 / 停止打印）+ 下方文档列表；清空列表、清空日志改为就地提示 + 撤销；日志目录输入框显示当前生效目录。批量打印、报销识别、文件夹分隔页等业务逻辑保持不变。
- 目标框架：.NET 10（`net10.0-windows`，WPF）
- 第三方库：CommunityToolkit.Mvvm 8.4.2、Microsoft.Extensions.DependencyInjection 10.0.8、PDFtoPrinter 1.5.6（PDF 直打）、PdfPig 0.1.16（PDF 文本识别）、PDFtoImage 6.1.0、WPF-UI 4.3.0、Serilog 4.4.2 + Serilog.Sinks.File 8.0.0

## 一、包内结构

```text
BatchPrinter-源码分发包/
├─ README.md                          本文件
├─ 000_Shared/
│  └─ Tools.Wpf.Common/               公共库（滚轮行为、日志、关键字高亮、主题色、联网更新面板）
└─ BatchPrinter/
   ├─ 软件功能说明.html               功能与使用说明
   └─ source/
      ├─ BatchPrinter.sln             经典格式解决方案（含公共库共 2 个项目）
      ├─ BatchPrinter.csproj          项目文件（含 PublishProfiles\FolderProfile.pubxml）
      ├─ App.xaml / App.xaml.cs       全局样式（Apple 风格 + WPF-UI）、启动、依赖注入、主题与日志初始化
      ├─ ChangelogData.cs             各版本更新记录（关于页“更新内容”弹窗数据源）
      ├─ Assets/app.ico, app.png      应用图标（同名覆盖即可替换）
      ├─ Core/
      │  ├─ Collections/              RangeObservableCollection（整批刷新）
      │  ├─ Models/                   PrintJobItem、PrintSettings、AppThemeMode / ThemeOption、LogFilterPresetOption、BatchPrintProgress / BatchPrintResult
      │  └─ Printing/                 DocumentFormat（支持格式、图标类型、扫描过滤）
      ├─ Services/                    接口层：IPrintEngine、IPrinterService、IReimburseDetector、IBatchPrintService、IDocumentScanService、IFolderPickerService、IThemeService
      ├─ Infrastructure/
      │  ├─ Printing/                 PrintEngine、PrinterService、PdfTextExtractor、ReimburseDetector、BatchPrintService、DocumentScanService
      │  ├─ Settings/                 AppSettings（含日志目录）、AppSettingsService（config\settings.json）
      │  ├─ Theme/                    ApplePalette、HighContrastPalette、ThemePalette、ThemeService
      │  └─ FolderPickerService.cs    文件夹 / 日志目录选择
      ├─ ViewModels/                  MainViewModel（CommunityToolkit.Mvvm 源生成属性与命令）、PrintSettingsViewModel
      └─ Views/
         ├─ MainWindow.xaml(.cs)      FluentWindow：标题栏（标题 + 主题下拉）、NavigationView 侧边栏、Frame 页面、底部状态栏（最新日志 + 汇总）
         ├─ PrintSettingsWindow.xaml(.cs)  打印设置对话框（Enter 确认 / Esc 取消）
         ├─ Pages/                    TasksPage（打印任务）、LogPage（运行日志）、AboutPage（关于）
         ├─ Behaviors/                PageMotion（页面进入动效）
         └─ Converters/               InvertBooleanConverter
```

> `BatchPrinter.csproj` 通过 `..\..\000_Shared\Tools.Wpf.Common\...` 引用公共库，**`000_Shared` 与 `BatchPrinter` 必须保持同级目录，不能单独把 `BatchPrinter` 拷走**。

## 二、直接运行（免安装）

免安装程序位于软件目录下的 `BatchPrinter-v1.7.3.7\` 文件夹：`BatchPrinter.exe` 与依赖程序 `PDFtoPrinter_m.exe`、`PDF-XChange Viewer Settings.dat` 同放，双击 exe 即用，无需安装 .NET 运行时。整个版本文件夹拷走即可运行。

## 三、源码编译

```powershell
dotnet build .\BatchPrinter\source\BatchPrinter.sln -c Release

# 免安装单文件发布（与 Properties\PublishProfiles\FolderProfile.pubxml 等价）
dotnet publish .\BatchPrinter\source\BatchPrinter.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
  -o .\BatchPrinter\BatchPrinter-v1.7.3.7
```

> `PDFtoPrinter_m.exe` 与 `PDF-XChange Viewer Settings.dat` 由 PDFtoPrinter 的 NuGet 包在构建/发布时自动复制，**不要手工放进源码目录**。`csproj` 已通过 `RemovePdfToPrinterAbsoluteContent` 目标移除其绝对路径 Content（单文件发布才能正常解包运行），并通过 `RemovePdbFromPublish` 目标排除第三方 `.pdb` 调试符号。

## 四、运行时文件位置

| 内容 | 路径 |
| --- | --- |
| 配置（打印机、打印设置、日志目录、主题、日志筛选） | `<软件目录>\config\settings.json` |
| 运行日志（按天滚动，保留 31 天，四级分级） | `<软件目录>\BatchPrinter-yyyyMMdd.log`，可在“运行日志”页另设目录（同样保存到 `config\settings.json`） |
| 更新选项（自动检查 / 自动下载 / 显示通知 / 下载目录） | `<软件目录>\config\update-options.json` |
| 已下载的更新安装包 | 默认 `%LOCALAPPDATA%\BatchPrinter\updates\v<版本>\`，可在“更新选项”中选择其它下载目录 |
| PDFtoPrinter 运行伴随文件 | 与 exe 同目录（构建时自动生成） |

## 五、使用要点与限制

- 应用更新：全局共享状态，启动后仅自动检查一次；下载跨页面持续，失败可“重试”并断点续传；侧边栏“关于”旁显示发现新版本 / 下载进度 / 可安装提示。
- 运行环境：Windows 10/11 x64；免安装版为 win-x64 自包含单文件（约 90 MB），目标机无需安装 .NET 10 运行时。
- PDF **直接打印原始文件**，不转图片，速度与清晰度都按原件输出；直打失败自动回退 PDFium 渲染打印（300 DPI）。
- 文件夹批量：可多选文件夹并递归扫描子文件夹，文件夹之间插入空白分隔页；默认单面打印。
- 报销打印：按 PDF 文本内容识别火车票 / 飞机票 / 专票（未命中回退文件名），票据类各打印两份；识别结果以运行日志记录为准，关键字未覆盖的票据请人工核对份数。
- 图片经 XPS 渲染输出；Office（doc/docx/xls/xlsx/ppt/pptx）与 txt 走系统关联程序（printto），需本机已安装对应 Office / WPS 等阅读器。
- 纸张、单双面、方向等设置通过 PDFtoPrinter 临时应用并在结束后恢复原打印机设置。

## 六、功能说明

见 `BatchPrinter\软件功能说明.html`。