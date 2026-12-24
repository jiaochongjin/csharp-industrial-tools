# Sinsegye RTE 控制器管理工具（WPF + MVVM）

通过 SSH 连接锡膏印刷机控制器（Sinsegye RTE），一键完成 RTE 服务的重启、停止、应用程序删除，以及 SN / 产品型号写入 BIOS（DMI）。

## 默认连接参数

| 项 | 默认值 |
| --- | --- |
| IP 地址 | 192.168.1.200 |
| SSH 端口 | 2224 |
| 用户名 | sinsegye |
| 密码 | 1（同时用作 sudo 密码） |

## 功能

| 按钮 | 实际执行的命令 |
| --- | --- |
| 基本系统信息 | `uname -a`（连在“连接设置”一行，普通用户执行，输出显示在终端） |
| 重启 RTE | `sudo systemctl restart sinsegyerte.service` |
| 停止 RTE | `sudo systemctl stop sinsegyerte.service` |
| 删除 Application.app | `sudo rm -rf /opt/SinsegyeRTE/PlcLogic/Application/Application.app` |
| 终端手动命令（输入框 + 执行/回车） | 任意输入的命令；`sudo ` 开头自动走 sudo 密码管道，否则普通用户执行 |
| CPU 分配（GRUB 标签页） | 读取 `/etc/default/grub` 与 `/proc/cmdline`；按方案改写 `isolcpus / nohz_full / rcu_nocbs / irqaffinity` 并执行 `sudo update-grub` |

删除操作前有二次确认；所有命令（含手动输入的）的执行过程与结果都显示在下方的“命令行终端”里。

## 日志与版本

- **四级日志**：界面按等级着色 —— DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红；按时间从旧到新排列，最新一条在最底部，新增日志或切到“运行日志”页时自动滚动到底部。
- **日志落盘**：使用 NuGet 库 `Serilog` 4.4.2 + `Serilog.Sinks.File` 8.0.0，按天滚动写入 `SinsegyeRte-yyyyMMdd.log`，保留最近 31 天。
- **存储目录**：默认存软件所在目录；可在“运行日志”页输入目录后点“应用”，或用“选择目录…”设置单独目录、“恢复默认”切回软件目录、“打开目录”在资源管理器中查看。自定义目录保存到软件目录下 `config\settings.json`，目录不可用时保留原目录并报错，不中断主程序。
- **版本号**：统一为四段 `主版本.框架更新.功能新增.Bug更新`，当前 `v1.3.1.0`；界面顶部显示版本，另有“更新记录”页展示最近几次更新内容与原因。

## 界面风格与标签页

- **深色工业风**：窗口底 `#191C21`、卡片 `#22262D`、输入框 `#171A1F`、主色蓝 `#2F6FED`、成功绿 `#22C55E`、失败红 `#D93025`；顶部标题栏左侧为标题 + 副标题（`WPF · MVVM · SSH.NET · Sinsegye RTE · v1.3.1.0`），右侧为连接状态圆点 + `已连接/未连接` 文本。
- **控件规范**：同一栏按钮、文本标签、输入框、下拉框、复选框统一 26px 基准并由全局 `Style` 统一；按钮悬停变浅、按下变深，禁用态保留可读。
- **连接设置**固定在顶部，所有标签页共用；**命令行终端**和状态栏固定在底部，切到任何页都能看到输出与退出码。
- **功能标签页**（切换不同功能显示不同界面）：
  | 标签页 | 内容 |
  | --- | --- |
  | RTE 服务操作 | 重启 RTE / 停止 RTE / 删除 Application.app |
  | 安装 DEB 包 | 选择本地 deb → 上传到 `/home/用户名/` → `sudo dpkg -i 包名`（卡片可折叠） |
  | 资产信息写入 | SN / 产品型号写入、回读结果条与“读取”按钮（卡片可折叠） |
  | CPU 分配（GRUB） | 按性能方案修改 GRUB 内核参数、读取当前生效参数 |
  | 运行日志 | 四级着色日志列表、日志目录设置（应用 / 选择目录 / 恢复默认 / 打开目录）、复制全部 / 清空 |
  | 更新记录 | 四段版本号与各版本修改内容、原因 |

## CPU 分配（GRUB 内核参数，通用勾选）

在“CPU 分配（GRUB）”标签页按“读取核心 → 勾选实时核 → 写入”的流程操作，不再写死固定方案：

1. **读取核心**：连接控制器后自动读取一次，也可随时点“读取核心与当前配置”。程序执行 `nproc --all` 得到核心总数，读取 `/etc/default/grub` 与 `cat /proc/cmdline`，按当前生效的 `isolcpus` 预勾选实时核，并显示“当前生效参数”。
2. **勾选实时核**：面板按核心数量列出 `CPU 0 … CPU N` 复选框，勾选的就是要隔离出来给实时任务用的核；下方实时预览“实时核（勾选）/ 非实时核（irqaffinity）/ 将写入参数”。
3. **应用并更新 GRUB**：确认后远程执行 `cp -a /etc/default/grub /etc/default/grub.bak.时间戳` 备份 → `sed` 删除旧的 `isolcpus / nohz_full / rcu_nocbs / irqaffinity` 参数 → 在 `GRUB_CMDLINE_LINUX_DEFAULT` 的引号内写入新参数 → 回显配置行 → `sudo update-grub`。

参数生成规则（与现场文档一致：实时核写 `isolcpus / nohz_full / rcu_nocbs`，非实时核写 `irqaffinity`）：

| 勾选的实时核 | 生成参数 |
| --- | --- |
| 0,1,2（4 核） | `isolcpus=0,1,2 nohz_full=0,1,2 rcu_nocbs=0,1,2 irqaffinity=3` |
| 1 | `isolcpus=1 nohz_full=1 rcu_nocbs=1 irqaffinity=0,2,3` |
| 0,1 | `isolcpus=0,1 nohz_full=0,1 rcu_nocbs=0,1 irqaffinity=2,3` |

- **校验**：至少勾 1 个实时核，且至少保留 1 个非实时核（`irqaffinity` 不能为空），否则“应用并更新 GRUB”不可用并在预览里提示原因。
- **参数含义**：`isolcpus` 隔离 CPU，系统不自动把任务放上去，需手动指定；`nohz_full` 指定进入无滴答状态的 CPU，减少时钟中断；`rcu_nocbs` 指定不执行 RCU 回调的 CPU；`irqaffinity` 设置中断亲和性，未列出的 CPU 只做必要中断处理。
- **生效方式**：修改完成后需要给工智机**断电重启**才生效；重启后再点“读取核心与当前配置”（教程第 7 步 `cat /proc/cmdline`）核对“当前生效参数”。应用成功后不会自动重置你的勾选，重启前看到的仍是上次运行时的生效值。

## 安装 DEB 包

界面“安装 DEB 包”区块：点“选择文件…”选本地 `.deb`（也可直接粘贴路径）→ 点“上传并安装”：

| 步骤 | 做的事 |
| --- | --- |
| 1 | 二次确认（显示包名、远端路径、安装命令） |
| 2 | SFTP 上传到控制器 `/home/<用户名>/<原文件名>.deb`，上传后 `stat` 校验字节数 |
| 3 | 在 `/home/<用户名>/` 下执行 `sudo dpkg -i 包名`（不带目录名，与现场文档一致） |

例：`SF1000_MetaCore_1.0.2_amd64.deb` → 上传到 `/home/sinsegye/SF1000_MetaCore_1.0.2_amd64.deb` → 执行 `sudo dpkg -i SF1000_MetaCore_1.0.2_amd64.deb`。

dpkg 的输出、stderr 和退出码都显示在下方终端里（依赖缺失时 dpkg 返回非 0，退出码徽标会变红）。安装完成后上传的 deb 文件保留在控制器家目录，未自动删除。

## 命令行终端

界面底部是一块黑底终端样式的输出区，每条命令的执行过程都能对照着看：

| 颜色 | 内容 |
| --- | --- |
| 浅蓝 | `$ ` 实际下发的命令行（sudo 包装前的原始脚本） |
| 白灰 | 命令的标准输出（stdout） |
| 红 | 命令的标准错误（stderr）、失败结论行 `退出码 N`、异常 |
| 绿 | 成功结论行（退出码 0） |
| 黄 | 排查提示（根据 stderr 关键字给出的中文建议） |

- 工具条左侧是**最近一次退出码**徽标：未执行=灰色 `—`，成功=绿色 `退出码 0`，失败=红色 `退出码 N`（例如 5、127；取不到标记时为 `未取到`，连接异常时为 `异常`）。
- 每次执行都会打印 `$ 命令行` → stdout → stderr → `<== 完成/失败（退出码 N，耗时 Xs）`，对照远程真实退出码判断成败（命令末尾用 `echo __EXIT_CODE__:$?` 取回真实退出码，不依赖库内部行为）。
- 右上角“复制全部”把终端所有内容复制到剪贴板，方便发给别人排查；“清空”恢复初始状态。

### 手动输入命令

终端黑框下方有一条输入行（`$` 提示符 + 输入框 + “执行”按钮），连上控制器后可以直接敲任意 Linux 命令：

- **回车**或点“执行”即下发，输出、stderr、退出码和上面按钮触发的命令一样打印在终端里，失败时徽标变红并给出退出码。
- **sudo 规则**：命令以 `sudo ` 开头（如 `sudo systemctl status sinsegyerte.service`）时，自动用“连接设置”里的密码走 `sudo -S` 管道（免交互输密码）；不带 `sudo` 的命令按普通用户 `sinsegye` 直接执行。
- **历史命令**：输入框里按 `↑` / `↓` 翻之前执行过的命令，回车后再清空。
- 单条命令超时 30 秒；像 `top`、`less`、`nano` 这类需要交互终端的命令不适合在这里跑。
- 未连接时输入框和“执行”按钮不可用。

## 资产信息写入（SN / 产品型号）

用 AMI DMI Edit 工具（`amidelnx_64`）把 SN 和产品型号写进 BIOS/DMI，再用 `dmidecode` 读回校验：

| 按钮 | 实际执行的命令 | 读回方式 |
| --- | --- | --- |
| 写入 SN | `amidelnx_64 /SS "X5100123456"` | `dmidecode -t 1` 的 Serial Number |
| 写入型号 | `amidelnx_64 /BP "SX5164-B01"` + `amidelnx_64 /SP "SX5164-B01"` | `/BP` → `dmidecode -t 2`，`/SP` → `dmidecode -t 1` 的 Product Name |
| 读取 | `dmidecode -t 1` + `dmidecode -t 2` | 刷新下面一行显示的 系统 SN / 系统型号 / 基板型号 |

- **原样写入**：SN 输入框里写什么就写什么，程序不添加 `SN:` 之类的前缀。需要带 `SN:` 时自己填 `SN:X5100123456` 即可。
- **读取按钮**在资产信息栏最右侧：连上控制器后随时点一下就会重新执行 `dmidecode -t 1/-t 2`，把 系统 SN / 系统型号（-t 1）/ 基板型号（-t 2）刷新到面板上，命令和输出同样显示在下方终端里。
- **连上就自动回读**一次当前资产信息，输入框为空时会用读到的值回填，方便“改一位数字再写回”；面板上始终显示当前 系统 SN / 系统型号 / 基板型号。
- 写成功后会自动再读一次并刷新面板，确认是否真的写进去了。
- 在 SN 或产品型号输入框里**敲回车**等同于点对应按钮（直接开始写入）；“安装 DEB 包”的路径框回车等同于点“上传并安装”；连接设置的 IP / 端口 / 用户名 / 密码框回车等同于点“连接”。
- “安装 DEB 包”和“资产信息写入”两个分组标题栏可点击折叠/展开（`▸`/`▾` 箭头），折叠后下方终端自动占满剩余空间。
- 界面上不再有“工具路径”输入项：工具位置固定为 `/home/<用户名>/amidelnx_64`（即用户家目录下），由程序内部处理。

## 工具自动拷贝（只拷 amidelnx_64 一个文件）

写 SN / 型号依赖控制器上的 `amidelnx_64`。点击“写入 SN”或“写入型号”时，程序会先探测 `test -x /home/<用户名>/amidelnx_64`：

| 情况 | 程序动作 |
| --- | --- |
| 工具已存在且可执行 | 直接写入，不做任何传输 |
| 工具不存在 | 自动把内嵌在 exe 里的 `amidelnx_64`（393,376 字节）上传到 `/home/<用户名>/amidelnx_64` → 上传后 `stat` 校验字节数 → `chmod +x` → 复查可执行 → 继续写入 |

- **只拷贝 `amidelnx_64` 这一个文件**：它从 `DmiEditLnx64_5.22_66.zip`（原包）里取出后作为资源内嵌在 exe 中，不再发送 zip、pdf 用户手册、readme.txt，也不需要在控制器上解压。
- 单文件发布后 `dist\` 只有一个 exe（6.6 MB 左右）+ pdb，没有 `tools` 目录，拷走 exe 即可。
- 拷贝走普通用户权限（家目录可写），只有 DMI 写入本身才用 sudo。

## 技术要点

- **SSH 协议**：使用 NuGet 包 `SSH.NET`（即 Renci.SshNet），协议帧、密钥交换、认证、通道管理全部由成熟库完成，不自研协议栈。同时注册密码认证与 keyboard-interactive 认证，兼容不同 sshd 配置；命令走 `SshClient`，文件上传走 `SftpClient`（复用同一个 `ConnectionInfo`）。
- **MVVM**：`CommunityToolkit.Mvvm` 源生成器（`[ObservableProperty]` / `[RelayCommand]`），`MainViewModel` 不引用任何 WPF 控件；`PasswordBox` 通过 `Behaviors/PasswordBoxHelper` 附加属性实现双向绑定；删除确认走 `IDialogService`，复制剪贴板走 `IClipboardService`。
- **sudo 免交互**：命令以 `printf '%s\n' '<密码>' | sudo -S -p '' bash -lc '<命令>'` 的形式下发，用标准输入喂密码，无需分配 TTY；命令里自带的 `sudo ` 前缀会自动去掉，避免 sudo 套 sudo。
- **退出码**：命令末尾追加 `echo __EXIT_CODE__:$?`，回读后剔除该行，因此能准确判断远程命令是否成功，并把真实退出码写进终端和徽标。
- **终端自动滚动**：日志追加时不直接 `ScrollIntoView`（会与容器生成器重入冲突，连续追加时会抛“ItemsControl 与它的项源不一致”），而是 `Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle)` 延迟滚动。
- **日志落盘**：`IFileLogService` / `FileLogService` 封装 `Serilog.Sinks.File`（按天滚动、保留 31 天、shared 写入）；`AppendLog` 先写文件再追加界面集合（界面保留最近 2000 条），后台线程追加时通过 Dispatcher 回到 UI 线程；日志目录切换前做可写性探测，失败时保留原目录。
- **依赖注入**：`App.xaml.cs` 作为组合根创建 `SshService`、`MessageBoxDialogService`、`ClipboardService`、`FileLogService`、`FolderPickerService` 并注入 `MainViewModel`；未处理异常写入 ERROR 日志后弹出提示。

## 项目结构

```
SinsegyeRteManager.sln
SinsegyeRteManager/
├─ App.xaml / App.xaml.cs          # 入口 + 资源 + 组合根依赖注入 + 未处理异常日志
├─ Models/
│  └─ ConnectionSettings.cs        # 连接参数（默认值 + 校验）
├─ Services/
│  ├─ ISshService.cs               # SSH 会话抽象（命令 + SFTP 上传）
│  ├─ SshService.cs                # SSH.NET 实现（连接 / 执行 / sudo / 退出码解析 / 上传校验）
│  ├─ DmiScriptBuilder.cs          # amidelnx_64 写入、mkdir、chmod 命令拼装（纯函数，可单测）
│  ├─ SshCommandResult.cs          # 命令结果
│  ├─ DialogService.cs             # 确认对话框 / 选择本地文件抽象
│  └─ ClipboardService.cs          # 剪贴板抽象
├─ Infrastructure/
│  ├─ FolderPickerService.cs       # OpenFolderDialog 选择文件夹（IFolderPickerService）
│  └─ Logging/
│     ├─ FileLogService.cs         # Serilog 文件日志 + 日志目录持久化（config\settings.json）
│     └─ LogEntry.cs               # AppLogLevel（Debug/Info/Warn/Error）与日志条目
├─ ViewModels/MainViewModel.cs     # 连接、RTE 三个操作、DEB 包上传安装、SN/型号写入与回读、按需拷贝工具、日志与日志目录
├─ Views/MainWindow.xaml(.cs)      # 界面（仅自动滚动这类视图逻辑在后台代码）
├─ Behaviors/PasswordBoxHelper.cs  # PasswordBox 绑定
├─ Converters/
│  ├─ InverseBooleanConverter.cs   # 布尔取反
│  ├─ EqualsConverter.cs           # 字符串相等比较
│  └─ LogLevelToBrushConverter.cs  # 日志等级 → 颜色（DEBUG 灰 / INFO 浅 / WARN 黄 / ERROR 红）
└─ Resources/amidelnx_64           # 内嵌的 AMI DMI Edit 可执行文件（393,376 字节）
```

## 编译与运行

```powershell
# 编译
dotnet build SinsegyeRteManager.sln

# 运行
dotnet run --project SinsegyeRteManager
```

也可以直接用 Visual Studio 2022 打开 `SinsegyeRteManager.sln`（目标框架 .NET 8，`net8.0-windows`）。

## 打包成单文件 exe

```powershell
dotnet publish SinsegyeRteManager\SinsegyeRteManager.csproj -c Release -r win-x64 `
  --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

`--self-contained false` 体积小，但目标电脑需要装 .NET 8 Desktop Runtime；要拷到没装运行时的电脑上，把该参数改成 `true` 即可。

## 注意事项

- 控制器 2224 端口需要可达（先用 `Test-NetConnection 192.168.1.200 -Port 2224` 确认）。
- 工具真实文件名是 `amidelnx_64`（无 e）；现场操作文档里写的 `amidelinx_64` 是笔误，程序内部已按 `amidelnx_64` 处理。
- 写 DMI 会直接改 BIOS 里的资产信息，属于不可回退操作（只能再写一次覆盖）；程序在写之前没有二次确认，正式产线使用建议按需加确认或加 SN 规则校验（如长度、前缀、校验位）。
- 部分平台写完需要重新上电才会在 `dmidecode` 里看到新值；程序写成功后会在同一会话内立即读回，若读到的还是旧值，请断电重启后再读。
- 删除 `Application.app` 后 RTE 内没有应用程序，需要重新从 CODESYS 下载；该操作不可恢复，程序已加二次确认。
- 若设备登录后提示 `sudo: a password is required`，说明“密码”框里的值不是该用户的 sudo 密码。
- 首次自动拷贝约 384 KB 传输，之后的写入不再传输。
- 日志文件（`SinsegyeRte-yyyyMMdd.log`）与 `config\settings.json` 属于运行期产物，不建议提交到 Git；上传源码时排除 `bin/`、`obj/`、日志与本地配置。