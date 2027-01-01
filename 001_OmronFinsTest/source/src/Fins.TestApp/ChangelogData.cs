using Tools.Wpf.Common.Updates;

namespace Fins.TestApp;

/// <summary>各版本更新内容（关于页“更新内容”弹窗使用，最新版本在上）。</summary>
public static class ChangelogData
{
    public static IReadOnlyList<ChangelogEntry> Entries { get; } =
    [
        new ChangelogEntry
        {
            Version = "1.4.7.4", Date = "2027-01-01", Type = "Bug更新", IsCurrent = true,
            Items =
            [
                new ChangelogItem { Category = "视觉规范", Text = "按《项目说明》Apple 官网参考五项原则统一视觉：强调色统一为 Apple Action Blue（浅色 #0066CC / 深色 #2997FF），主按钮与胶囊标签统一 pill 圆角；亮色主题以羊皮纸 #F5F5F7、纯白画布与近黑 #1D1D1F 校准中性色层次；预着色环境光同步强调色，保留柔和卡片阴影，不引入装饰性渐变；参数表单、日志与表格维持紧凑布局；Windows WPF 与 Linux Avalonia 双端同步。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.7.3", Date = "2027-01-01", Type = "Bug更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "侧边栏搜索", Text = "侧边栏页面搜索命中文字改用独立青蓝高亮（浅色浅青蓝底深青字、深色深青蓝底亮青字，高对比度使用系统反色），与运行日志关键字的黄色高亮区分；输入关键字命中的导航项文字逐段高亮，多处命中全部高亮，清空关键字恢复普通文字。该配色规则已写入项目说明，Windows WPF 与 Linux Avalonia 双端同步。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.7.2", Date = "2026-12-31", Type = "Bug更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "配置整理", Text = "随包 A/B 轴测试序列配置迁移到 config/sequences/ 并通过 config/test-sequence-library.json 清单加载（轴A 0-100 往返循环.json、轴B 0-100 往返循环.json），与新建的 C/D… 序列保持一致；A/B 脚本同时规范化为当前流程图 JSON 格式，旧版根目录 test-sequence-A/B.json 不再随包保留。" },
                new ChangelogItem { Category = "跨平台修复", Text = "测试序列库清单统一保存正斜杠相对路径，Windows 与 Linux 共用配置目录时路径解析一致。" },
                new ChangelogItem { Category = "双端同步", Text = "Windows WPF 与 Linux Avalonia 随包配置同步更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.7.1", Date = "2026-12-31", Type = "Bug更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面修复", Text = "测试序列页不再显示“测试序列列表”占位提示卡片，未编辑时仅显示序列卡片列表；页面外边距、标题间距统一为其他页面规范。" },
                new ChangelogItem { Category = "交互调整", Text = "序列卡片右键菜单支持“编辑 / 重命名 / 删除”：编辑直接弹出独立流程编辑窗口（支持全屏 F11 / Esc 关闭），重命名同步写回 JSON，删除确认后移除卡片并删除对应文件。" },
                new ChangelogItem { Category = "运行信息", Text = "卡片与编辑窗口的“停止”按钮后显示运行次数与当前步骤（如“运行 2/5 次 · 当前第 3/19 步”）。" },
                new ChangelogItem { Category = "双端同步", Text = "以上调整在 Windows WPF 与 Linux Avalonia 双端同步实现。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.7.0", Date = "2026-12-31", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "动态序列库", Text = "测试序列改为动态卡片列表（Windows WPF 与 Linux Avalonia 双端同步）：不再固定只有轴 A / 轴 B，可点击顶部“新建序列”输入自定义名称创建任意多个序列（自动分配 A、B、C、D… 轴代号），也可点击“打开序列”把已有 JSON 文件加入列表；新建序列保存在 config/sequences/ 下，序列清单持久化到 config/test-sequence-library.json，启动时自动恢复卡片；旧版 config 下的 test-sequence-A/B.json 仍自动显示为卡片。" },
                new ChangelogItem { Category = "卡片运行", Text = "已创建的测试序列以卡片展示，卡片上直接显示轴代号、名称、运行状态及“运行 / 停止”按钮，无需打开编辑画布即可启动或停止；卡片区按两列换行排列，单个序列时铺满整行。" },
                new ChangelogItem { Category = "右键编辑", Text = "默认只显示序列卡片列表，不显示流程图画布；右键点击序列卡片弹出菜单并选择“编辑”后才展开对应序列的流程图画布，卡片显示“正在编辑”高亮；编辑器工具条新增“返回列表”按钮可收起画布，运行入口与“取消”按钮统一改为“停止”。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.6.0", Date = "2026-12-31", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "默认不显示", Text = "测试序列页启动后默认不显示、也不自动载入任何测试序列（Windows WPF 与 Linux Avalonia 双端同步）：不再自动生成或加载默认的 test-sequence-A/B.json，轴 A 与轴 B 初始均为空状态，只显示“新建测试序列 / 打开测试序列”引导与顶部“新建 / 打开”按钮；已有序列文件保留在 config 目录，可按需打开。" },
                new ChangelogItem { Category = "创建与打开", Text = "新增“新建”：创建一个空白的未保存测试序列并进入流程图编辑器，可自由添加步骤、连线并设置轮数，首次保存时选择文件名与位置；新增“打开”：通过文件选择对话框打开任意已保存的测试序列 JSON 文件，打开后自动适配画布并显示节点与连线数量，解析失败时保留当前状态并提示原因。" },
                new ChangelogItem { Category = "编辑与保存", Text = "新增“保存”：新建的未保存序列首次点击“保存”弹出保存对话框（默认定位到 config 目录并建议文件名 test-sequence-A.json / test-sequence-B.json），之后直接写回当前文件；保存后标题旁文件标签显示实际文件名；运行、校验、保存与编辑操作仅在已新建或打开序列且未运行时可执行，未打开序列时点击运行不会启动。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.5", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "应用更新下载目录支持两种选择（Windows WPF）：默认仍下载到原目录 %LOCALAPPDATA%\\OmronFinsTest\\updates\\v版本\\；在“更新选项”中新增下载目录设置，可点击“选择目录…”自选文件夹，更新包直接保存到所选目录，并可一键“恢复默认”；选择结果持久化到 config\\update-options.json，下载过程中禁止切换目录，修改目录后清空旧的已下载/失败状态以便按新目录重新下载。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.4", Date = "2026-12-31", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "连接参数锁定", Text = "连接成功后连接参数灰显锁定（Windows WPF 与 Linux Avalonia 双端同步）：服务器 IP、端口、协议、目标节点、本机节点、轮询周期、自动重连开关及重连间隔/次数在点击连接进入连接中即灰显禁用，连接成功及断线自动重连期间保持灰色不可修改，手动断开或首次连接失败后恢复可编辑；该规则已写入项目说明，作为所有软件统一的界面规范。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.3", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面精简", Text = "界面文案精简（Windows WPF 与 Linux Avalonia 双端同步）：隐藏连接区与各功能页说明性副标题、静态操作指引和长提示，测试序列画布提示、日志页与地址诊断页说明精简为必要状态；关于页删除应用介绍与整块功能说明，应用更新面板启用紧凑显示；曲线监控、自动重连、变量读写等状态文案改为简短事实，保留必要控件标签、状态/进度、错误原因、版本与更新信息。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.2", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "修复 Windows 版应用更新下载到 95% 左右后提示“所有下载源均失败”或长时间无进度的问题：公共下载器新增并优先使用实测高速的备用镜像 https://gh-proxy.org/，直连平均速度低于 512 KB/s 时自动切换镜像；镜像中途偶发停滞时原地重试当前源并从已完成分段续传，所有镜像均失败时最终回退不限速 GitHub 直连兜底。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.1", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "侧边栏搜索", Text = "修复侧边栏折叠后搜索图标消失的问题：折叠时在搜索框同一位置保留 36×36 搜索图标按钮（透明底、圆角 10、悬停浅色底、Search24 图标），点击后展开侧边栏并自动聚焦搜索框；补充 Ctrl+F 快捷键聚焦页面搜索（测试序列编辑器全屏时隐藏侧边栏不触发）；展开态搜索框占位文字统一为“搜索”。Windows（WPF）同步。" },
                new ChangelogItem { Category = "测试序列布局", Text = "修复测试序列页与其它页面不一致、左侧及两侧出现大块空白的问题：普通模式下设计画布由固定 1080×520 改为按页面可用区域动态等比缩放并铺满宽高，窗口缩放及侧边栏展开/折叠时页面自动贴合内容区并重新适应视图，控件仍随窗口等比缩小；测试序列编辑器全屏模式保持 1600×900。Windows（WPF）与 Linux（Avalonia）双端同步。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.5.0", Date = "2026-12-30", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "右键删除", Text = "测试序列画布支持右键节点/连线弹出删除菜单：右键节点卡片选择「删除节点」、右键连线选择「删除连线」，立即移除并更新节点编号、连线与画布提示；无需先选中节点，也不影响左键选择、拖动与连线。Windows（WPF）与 Linux（Avalonia）双端同步。" },
                new ChangelogItem { Category = "变量下拉", Text = "测试序列节点属性中的「变量名」由手动输入改为下拉选择，选项实时来自变量监视页的变量表，可避免手输拼写错误；在变量监视页新增或删除变量后，属性面板下拉选项同步刷新；旧序列中不在变量表内的变量保留原值并保持原样保存，不会因打开属性面板被静默清空。" },
                new ChangelogItem { Category = "写变量多变量", Text = "「写变量」节点支持一次写入多个变量：属性面板可点「+ 添加变量」逐行增加「变量名下拉 + 值」条目，并单独删除不需要的行（至少保留 1 行）；节点摘要显示为「首项 = 值 等 N 个变量」；执行器按行顺序逐项写入并逐项回读校验，任意一项失败即终止该步骤。序列 JSON 新增 writes 列表持久化，旧版单变量 Tag/Value 自动迁移为第一项并继续兼容。" },
                new ChangelogItem { Category = "兼容", Text = "Windows（WPF）与 Linux（Avalonia）双端同步上述右键删除、变量表下拉选择与写变量多变量能力；已保存的旧测试序列无需手工修改。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.4.1", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "应用更新", Text = "接入全局共享更新管理器 UpdateManager：启动后按“自动检查”开关只在后台检查一次，进入或返回“关于”页只显示缓存结果，不重复请求 GitHub；检查、下载任务、进度与“可安装新版本”状态跨页面保持，切换页面不中断下载。" },
                new ChangelogItem { Category = "更新下载", Text = "更新失败在关于页明确显示原因并提供重试入口，不静默失败；更新过程日志同时写入日志文件并进入“运行日志”页面列表；退出软件时释放更新管理器后台资源。" },
                new ChangelogItem { Category = "侧边栏提示", Text = "侧边栏“关于”项新增更新状态指示点：发现新版本、正在下载、已下载待安装时显示（有新版本/下载中为强调色、待安装为成功色），无更新时隐藏，并配 Tooltip 与无障碍文字说明状态，不只靠颜色表达。" },
                new ChangelogItem { Category = "测试序列", Text = "修复双输出分支端口（判定通过/不通过、等待满足/超时）拖动连线时被误判为“节点不能连接自身”的问题：按目标端口自身所属节点判断是否同一节点，允许将分支输出连接到同节点的其它输出或目标节点（Windows WPF 与 Linux Avalonia 同步）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.4.0", Date = "2026-12-30", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "竖向流程图", Text = "测试序列流程图改为竖向紧凑布局（3 列 × 7 行列优先，每列自上而下排列，节点宽度 190、上下间距 88，实际卡片间隙约 44px）：节点输入端口位于顶部居中、输出端口位于底部居中，判定/等待条件底部左侧绿点（通过/满足）、右侧红点（不通过/超时）双输出，普通节点底部居中一个输出；连线从上一节点底部输出竖直连接到下一节点顶部输入，列末换列时沿列间空白正交回折；端口透明命中区扩大到 24px，且允许把连线松手在目标节点卡片上自动接入其输入端口，不需要精确点中小圆点。连线完成改用 Nodify 官方 StartedCommand / CompletedCommand 参数直接传递源、目标端口，修复拖动连线时目标端口绑定更新滞后导致提示“节点不能连接自身”、无法建立连线的问题；旧版横向布局 JSON 加载时自动迁移为竖向布局并保留原有连线，保存后写入 layoutVersion=2，之后保留用户手动拖动的节点位置。Windows（WPF）与 Linux（Avalonia）双端同步。" },
                new ChangelogItem { Category = "测试序列", Text = "测试序列页新增软件内“全屏”按钮：点击后隐藏主界面连接设置卡、侧边栏导航与状态栏，仅保留窗口标题栏，让测试序列编辑器占满软件内容区（不是操作系统/窗口全屏）；编辑器设计画布同步扩展为 1600×900 并整体放大，标题、轴切换、工具栏、步骤库、流程图与节点属性完整展示；点击“退出全屏 (Esc)”、按 Esc 或 F11 退出并恢复原布局。Windows（WPF）与 Linux（Avalonia）同步。" },
                new ChangelogItem { Category = "等待条件", Text = "等待条件（waitUntil）节点升级为 1 进 2 出：顶部输入，底部左侧绿点为“满足”、右侧红点为“超时”双输出，超时分支可接入异常处理/告警流程；超时 ms 设为 0 表示一直等待，直到条件满足或手动取消；超时大于 0 时等待超时后走“超时”分支（未连线则终止本轮并报错）；节点摘要与属性面板对 0 超时显示“一直等待”。旧版流程中等待条件的 out 连线自动迁移到“满足”端口。" },
                new ChangelogItem { Category = "流程校验", Text = "流程校验与执行器按分支节点（判定/等待条件）统一处理每个输出端口最多一条连线、每个节点最多一个前驱、全部节点可达且无环，允许各分支独立结束；不满足/超时分支未连线时终止本轮并在日志给出中文原因。旧测试序列 JSON 无需手工修改，加载后自动规范化并保存。" },
                new ChangelogItem { Category = "兼容", Text = "Windows（WPF）与 Linux（Avalonia）双端同步上述测试序列编辑器全屏、竖向紧凑布局、等待条件 0 超时一直等待与满足/超时双输出能力；原有测试序列文件继续可用。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.3.0", Date = "2026-12-30", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "测试序列", Text = "测试序列页重做为 Nodify 流程图编辑器（采用开源 Nodify 7.3.0 / Nodify.Avalonia 2.0.0，MIT）：画布改为 4 列 × 5 行行优先网格（从左到右执行、换行正交回折），节点改为自定义圆角卡片（类型徽标 + 标题 + 编号 + 单行摘要），连线改为细线正交回折、失败分支为红色；判定（assert）节点升级为 1 进 2 出（右侧上方绿点为「通过」、下方红点为「不通过」）：不通过且不通过分支未连接时终止本轮并报错，已连接则继续执行不通过分支；左侧步骤库提供写变量、按钮脉冲、延时、等待条件、判定、日志六种节点，可拖入画布或点「+」一键追加，加载/切轴/添加后自动适配画布，右上角提示「滚轮缩放 · Shift+Home 适配」并新增「适应视图」按钮；旧版线性 JSON 自动升级为 4 列流程图格式，保存时写回 config/test-sequence-A/B.json。" },
                new ChangelogItem { Category = "全屏与缩放", Text = "测试序列页采用固定设计画布的等比缩放布局，窗口缩小或放大时标题、轴条、工具栏、步骤库、画布与节点属性同步缩放且不被裁切；按 F11 可在最大化与还原窗口之间切换（Windows WPF 与 Linux Avalonia 双端同步）。" },
                new ChangelogItem { Category = "运行行为", Text = "轴 A / 轴 B 仍为独立流程图、可同时并行运行；连接断开时自动取消运行中的序列且重连后不自动恢复，需手动再次点击运行；离线时运行按钮禁用并给出提示；执行器按连线从唯一起点沿「通过 / 不通过」分支动态执行，校验每个输出端口最多一条线、每个节点最多一个前驱、所有节点可达且无环，允许分支各自结束，非法流程在执行前给出中文原因。" },
                new ChangelogItem { Category = "兼容", Text = "修正测试序列紧凑布局下节点重叠、连线伸出画布右侧的问题；新增依赖 Nodify（WPF，MIT）与 Nodify.Avalonia（MIT），已保留第三方许可声明。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.2.1", Date = "2026-12-30", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "变量监视页顶部“选中变量写入 / 脉冲（含新增变量）”整张卡片新增展开 / 收起按钮，默认折叠只保留标题栏，下方变量表获得更多显示空间；点击“展开 ▾”显示写入 / 脉冲与新增变量表单，点击“收起 ▴”恢复折叠。" },
                new ChangelogItem { Category = "跨平台", Text = "Windows（WPF）与 Linux（Avalonia）同步支持顶部卡片折叠交互，启动进入变量监视页时默认折叠。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.2.0", Date = "2026-12-30", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "变量监视", Text = "变量监视页新增“新增变量”表单与“删除选中”按钮：可手动填写变量名、类型、CODESYS 地址、数组长度、方向、区域与说明后添加变量，校验重名与地址后立即保存到 config/tags.json；删除选中变量时同步保存，并从实时曲线配置中移除该变量的全部引用。" },
                new ChangelogItem { Category = "实时曲线", Text = "实时曲线新增监控变量配置（config/curve.json）：可选择变量（数组按元素展开）与目标子图后点击“添加变量”，也可选中已配置变量“删除选中变量”；增删后自动保存到 config/curve.json 并重建 2×2 子图系列、清空旧曲线并重置监控时间；每个轴 4 个子图可自由配置任意多个变量，默认配置保持原有定位按钮回读、位置、反馈速度、轴状态四图。" },
                new ChangelogItem { Category = "跨平台", Text = "Windows 版（WPF）与 Linux 版（Avalonia）同步新增变量监视手动增删与实时曲线监控变量配置；轮询线程与界面线程通过变量表快照隔离，增删变量不会触发集合枚举异常。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.1.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "版本同步", Text = "本次新功能仅上线 Linux 版（Avalonia）：主界面新增 CPU 核心绑定设置并保存到配置，默认绑定 2、3 核心。Windows 版界面与功能无变化，仅同步版本号与更新记录，保证双端版本一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.0.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面更新", Text = "按最新项目说明对齐 NetScan v1.2.1.0 Apple 强化界面基线（Windows WPF 与 Linux Avalonia 同步）：页面大标题 30px Bold（行高 38）、主内容卡片 28px 圆角与固定 20px 间距、32×32 图标胶囊 + 15px 半粗卡片标题、细描边胶囊标签、内嵌分组与信息条（18px 圆角）、柔和卡片阴影与径向渐变环境光，统一 Noto Sans CJK SC / Microsoft YaHei UI 字体与深浅色调色板；保留深色 / 浅色 / 跟随系统三套主题即时切换。" },
                new ChangelogItem { Category = "界面优化", Text = "主界面连接设置区改为卡片 + 内嵌分组，重新分配 IP / 端口 / 协议 / 节点 / 轮询 / 重连输入框宽度避免挤压；状态栏与标题栏背景层次同步更新。" },
                new ChangelogItem { Category = "连接状态", Text = "新增连接状态统一配色（与项目说明一致）：已连接 = 绿色、未连接 = 灰色、连接中 = 黄色、连接失败 / 参数错误 / 自动重连停止 = 红色；顶部状态胶囊圆点、状态文字与连接提示同含义同色，通过语义画刷集中维护。" },
                new ChangelogItem { Category = "配置变更", Text = "默认连接 IP 由 192.168.1.50 调整为 192.168.1.200（配置默认值、启动参数默认值与帮助文本同步更新；已有用户配置保持不变）。" },
                new ChangelogItem { Category = "跨平台", Text = "Windows 版（WPF）与 Linux 版（Avalonia）同步升级界面到 1.4.0.0，功能与更新记录保持一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.0.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "Bug 修复", Text = "修复全新目录仅拷贝 OmronFinsTest.exe 启动时测试序列页提示“找不到测试序列文件 / 缺少序列文件”：将默认测试序列脚本（test-sequence-A.json、test-sequence-B.json、test-sequence-axisA-once.json）作为内嵌资源编译进程序，首次运行且 config 目录下缺少脚本时自动生成默认文件并写入运行日志；已有脚本不被覆盖。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.0.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "跨平台", Text = "新增 Linux 版本（Avalonia 跨平台图形界面工程 Fins.AvaloniaApp，复用 Fins.Core 通讯 / 轮询 / 轴控制 / 测试序列核心）；Windows 版仍为 WPF 界面，两平台共用 1.3.0.0 版本号与同一份更新记录。" },
                new ChangelogItem { Category = "功能对齐", Text = "Linux 版功能与 Windows 版对齐：侧边栏导航、A/B 双轴控制、测试序列 A/B 独立脚本并行运行、断线取消不自动恢复、ScottPlot 2×2 实时曲线（开始 / 停止监控、监控时间、清空曲线、自动跟随、峰值保留降采样）、变量读写 / 脉冲、地址诊断、日志筛选与关键字高亮、深 / 浅 / 跟随系统主题、关于页与更新记录。" },
                new ChangelogItem { Category = "界面更新", Text = "Windows 版保持现有 Apple 卡片式 WPF 界面不变，仅同步版本号与更新记录。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.5.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面优化", Text = "按最新项目说明调整默认主题：首次无配置默认“跟随系统”，调用 ApplicationThemeManager.ApplySystemTheme() 并用 SystemThemeWatcher 监听系统主题切换；手动选择深色 / 浅色时应用所选主题并持久化，已有配置的用户不受影响。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.5.0", Date = "2026-12-29", Type = "功能新增", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面更新", Text = "轴控制页 A/B 两轴改为等宽双卡布局，界面结构完全一致：标题与使能 / 故障 / 齿轮状态灯、目标位置 / 目标速度 / 下发目标值、2 行 × 3 列等宽命令按钮（使能、停止、复位、设定位置、移动到位置、齿轮同步）、反馈表格。" },
                new ChangelogItem { Category = "功能优化", Text = "齿轮同步按钮两轴都固定显示：当前变量表未配置该轴 InGear 变量（如 A 轴）时按钮置灰禁用并给出提示，不再隐藏导致两侧界面不一致。" },
                new ChangelogItem { Category = "功能新增", Text = "测试序列按轴拆分为轴 A / 轴 B 两张等宽卡片，各自使用独立脚本 config/test-sequence-A.json 与 config/test-sequence-B.json，各自拥有运行序列、取消、轮数与状态，两个轴的运行按钮互不锁定，可同时启动并行运行。" },
                new ChangelogItem { Category = "功能优化", Text = "任一轴启动序列即恢复曲线监控；A/B 两轴序列全部停止后才开始曲线自动停止倒计时并刷新一次变量。连接断开（自动重连或手动断开）会同时取消两轴正在运行的序列，重连后不自动重启，需手动再次点击运行。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.4.1", Date = "2026-12-29", Type = "Bug 更新", IsCurrent = false,
            Items =
            [
                new ChangelogItem { Category = "界面更新", Text = "按最新项目说明升级 Apple 官网高级卡片式界面：深 / 浅两套灰阶配色（不使用纯黑 / 纯白），卡片圆角 28px、卡片间距 20px、柔和阴影与清晰文字层次。" },
                new ChangelogItem { Category = "界面更新", Text = "各页面改为网格布局：以 1 张大主角卡为核心、其余小卡环绕排布，统一各页标题、留白与控件间距（轴控制、实时曲线、变量监视、地址诊断、测试序列、运行日志、关于）。" },
                new ChangelogItem { Category = "界面更新", Text = "实时曲线页改为左侧监控操作小卡 + 右侧 2×2 曲线主角卡，子图圆角与间距同步调整；深 / 浅主题切换时卡片阴影与图表配色同步刷新。" },
                new ChangelogItem { Category = "Bug 更新", Text = "标题栏改为绑定“软件名 · 英文名 · 版本号”，随程序集版本号自动更新；关于页当前版本号与发布日期改为读取程序集 / 更新记录，修复此前标题版本号停留在旧版的问题。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.4.0", Date = "2026-12-28", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Category = "功能新增", Text = "点击“应用更新”卡片里的“更新内容”按钮改为弹出窗口：窗口顶部下拉框可选择不同版本，查看各版本的更新内容。" },
                new ChangelogItem { Category = "功能优化", Text = "“自动检查 / 自动下载更新 / 显示更新通知”三个更新开关折叠到“应用更新”卡片内的“更新选项”中，默认收起。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.3.0", Date = "2026-12-28", Type = "功能新增",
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
            Version = "1.2.2.3", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 测试序列运行期间连接断开（通讯中断自动重连或手动断开）时，直接取消正在运行的测试序列，状态显示“连接已断开，已取消序列（完成 N 轮）”。" },
                new ChangelogItem { Text = "· 重连成功后不自动重新启动序列，需手动再次点击运行测试序列；序列脚本与执行器逻辑保持不变。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.2", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复断线后不触发自动重连：变量读取异常会被转换为失败快照而不抛异常，原逻辑只把异常当作轮询失败，导致通讯中断后仍被判定为读取成功，通讯错误不累计、重连不触发。" },
                new ChangelogItem { Text = "· 现在按本轮失败快照判断：全部变量读取失败才累计通讯失败次数，连续 3 次判定通讯中断并触发自动重连；恢复后自动重连并重启轮询；个别变量地址/类型错误不会误判断线。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.1", Date = "2026-12-25", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线工具栏改为与 002 一致的监控操作：开始监控 / 停止监控 / 清空曲线 / 监控时间 HH:mm:ss（去掉“开始曲线”“暂停曲线”按钮与记录时间）。" },
                new ChangelogItem { Text = "· 开始监控：清空旧曲线并从 00:00:00 重新计时，需先连接 PLC；停止监控：停止采集并保留已采集曲线与监控时间；清空曲线：清空数据并归零监控时间（监控中重新计时并继续采集）。" },
                new ChangelogItem { Text = "· 断开连接自动停止监控并保留曲线；测试序列停止后继续监控 10 秒再自动停止、序列再次开始时恢复；监控时间暂停/停止时冻结。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.2.0", Date = "2026-12-25", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线页新增“开始曲线”按钮与记录时间显示：点击开始后清空旧曲线、记录时间从 00:00:00 重新计时，并恢复自动跟随。" },
                new ChangelogItem { Text = "· 位置子图改为同图显示命令位置 + 全部反馈位置，反馈速度子图同图显示全部反馈速度（移除命令速度），轴状态子图同图显示全部状态字；每张子图可多变量曲线同图显示，图例按变量显示颜色与当前值。" },
                new ChangelogItem { Text = "· 按轴变量数组长度绘制（轴 A 3 路、轴 B 4 路），单图总点数仍控制在约 1 万点自动降采样。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 更换为对应应用图标：exe 文件、主窗口标题栏与任务栏图标同步更新。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.1.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志关键字筛选命中高亮：命中的文字使用浅色模式黄底深字、深色模式暗黄底亮黄字，一条日志内多处命中全部高亮，按关键字切段渲染（TextBlock + Run），不破坏日志等级配色；关键字变化时重新着色，新进日志按当前关键字高亮。" },
                new ChangelogItem { Text = "· 四款上位工具抽出公共 WPF 类库 000_Shared\\Tools.Wpf.Common：日志条目、Serilog 文件日志服务、日志关键字高亮控件、滚轮优先滚动行为、深/浅主题色板统一由公共库提供，同类功能只维护一处。" },
                new ChangelogItem { Text = "· 关键字过滤统一去除首尾空格后再匹配，与高亮逻辑保持一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.0.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 运行日志新增筛选：DEBUG / INFO / WARN / ERROR 四个等级复选框可多选组合，勾选即生效；快捷筛选提供“全部 / 仅警告及以上 / 仅错误”一键切换（默认全部），另支持关键字即时过滤（不区分大小写）与一键清空。" },
                new ChangelogItem { Text = "· 筛选基于 ICollectionView.Filter 配合日志列表虚拟化（回收模式），只影响界面显示，不删除日志、不影响文件落盘与自动滚动（筛选状态下新增日志仍自动滚到底部）。" },
                new ChangelogItem { Text = "· 筛选状态（等级勾选、快捷组合、关键字）持久化保存到 config\\connection.json，重启后保持上次选择。" },
                new ChangelogItem { Text = "· 更新记录每个版本补充实际发布日期（YYYY-MM-DD），当前版本标注“当前版本”并显示发布日期。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0.0", Date = "2026-12-24", Type = "框架更新",
            Items =
            [
                new ChangelogItem { Text = "· 界面框架按项目说明统一：WPF-UI FluentWindow + 左侧 NavigationView 侧边栏，侧边栏内置 Frame 导航到独立 Page（轴控制 / 实时曲线 / 变量监视 / 地址诊断 / 测试序列 / 运行日志 / 更新记录）。" },
                new ChangelogItem { Text = "· 每个功能页顶部为“页面标题 + 一行说明”，正文用统一圆角卡片分区；全局母版样式统一按钮、输入框、下拉框、复选框（26px 控件高度）与表格、日志列表模板。" },
                new ChangelogItem { Text = "· 底部固定状态栏：左侧最新日志按等级着色（HH:mm:ss.fff [级别] 内容），右侧显示连接 / 轮询 / 周期 / 通讯错误 / 变量数 / 端点等状态汇总；标题栏仅保留主题选择。" },
                new ChangelogItem { Text = "· 主题支持深色 / 浅色 / 跟随系统，选择持久化到 config/settings.json，首次启动默认深色；运行日志与更新记录独立成页，更新记录页禁用横向滚动、长文本自动换行。" },
                new ChangelogItem { Text = "· 通讯连接、轮询、轴控制、变量监视、实时曲线、测试序列等业务功能保持不变。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.2.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 按项目说明统一控件间距：输入框与下拉框右侧统一留 12px 间隙，修复连接区、轴控制目标值行、实时曲线及测试序列栏控件贴靠问题；所有按钮、输入框、下拉框、复选框仍保持 26px 统一高度。" },
                new ChangelogItem { Text = "· 更新软件功能说明文档（版本号、26px 控件、日志分级着色与文件落盘、可配置日志目录、当前程序框架图）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.2.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 日志功能按项目说明完善：日志分 DEBUG / INFO / WARN / ERROR 四个等级，界面按等级着色（灰 / 浅 / 黄 / 红），深色与浅色模式各自适配可读颜色。" },
                new ChangelogItem { Text = "· 日志自动写入文件（采用 Serilog + Serilog.Sinks.File）：按天滚动生成 FinsTest-yyyyMMdd.log，保留最近 31 天；默认存软件所在目录，可在“运行日志”页选择/应用/恢复默认日志目录，并记住设置。" },
                new ChangelogItem { Text = "· 日志仍保持最新一条在底部、新增或切换到日志页自动滚动到底部；界面最多保留最近 1000 条，文件完整记录。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.1.1", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 版本号改用四段格式：主版本.框架更新.功能新增.Bug更新（本版为 Bug 更新）。" },
                new ChangelogItem { Text = "· 输入框、下拉框、按钮、复选框高度由 32px 降为 26px，更贴近文字高度。" },
                new ChangelogItem { Text = "· 修复下拉框文字显示不全：文字垂直居中、内边距重设，协议与轴选择下拉框适当加宽；下拉列表项同步紧凑居中。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.3", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 按钮状态配色：悬停（鼠标进入）颜色稍浅、按下颜色更深，两者明显区分；主按钮悬停浅蓝、按下深蓝。" },
                new ChangelogItem { Text = "· 修复浅色模式下禁用按钮文字接近白色看不见的问题，禁用文字改为清晰的中灰/浅灰蓝；深色模式同步优化。" },
                new ChangelogItem { Text = "· 修复显示不完整：测试序列内容改为自动换行不再右侧截断；变量监视列宽重新分配，“说明”列完整显示。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.2", Date = "2026-12-24", Type = "框架更新",
            Items =
            [
                new ChangelogItem { Text = "· 控件高度由 36px 调整为 32px（按钮、输入框、下拉框、复选框仍保持统一高度与间距），界面更紧凑。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.1", Date = "2026-12-24", Type = "框架更新",
            Items =
            [
                new ChangelogItem { Text = "· 统一控件高度：按钮、输入框、下拉框、复选框全部为 36px，连接配置行与轴控制输入行对齐一致。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.7.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 按钮间距调整：统一为所有按钮增加右间距（8px）和最小宽度，连接按钮行与轴控制命令按钮不再紧贴。" },
                new ChangelogItem { Text = "· 新增深色 / 浅色模式切换：标题栏右侧提供切换开关，切换后 WPF-UI 控件与自定义卡片、页签、表格、实时曲线配色同步变化，并记住上次选择。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.6.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线时间轴改为动态计时：从 0s 开始，按实际经过时间持续增长，满 5 分钟后窗口向前滑动；清空曲线后重新从 0s 计时；刻度和缩放范围均可正常使用。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.5", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线增加自适应降采样：每张子图最多绘制 10000 个点，超出时按时间分桶保留每桶最小/最大值（尖峰不丢）；放大后只取可视范围并恢复原始采样点，时间刻度随缩放自动细化。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.4", Date = "2026-12-24", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复实时曲线无法缩放的问题：原因是不停刷新时每 100ms 重新 SetLimits 覆盖了用户缩放；现增加“自动跟随”开关，滚轮缩放/拖拽平移自动转入手动查看并保留缩放，重新勾选恢复 5 分钟全览与 Y 轴自适应。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.3", Date = "2026-12-24", Type = "框架更新",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线改用开源绘图库 ScottPlot 5（MIT）：四张独立子图 2×2 排布，带坐标刻度、网格、当前值显示，支持滚轮缩放、拖拽平移、右键菜单自适应/导出图片。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.2", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 测试序列 waitUntil / assert 未显式配置 timeoutMs 时的默认超时由 10 秒改为 100 秒（100000 ms）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.1", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 实时曲线时间窗口由 30 秒改为 5 分钟（最近 300 秒），保留更长的往返运动过程方便排查问题。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.5.0", Date = "2026-12-24", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 新增“实时曲线”页签：按 A/B 轴分条带显示定位按钮回读（1/0）、写入的命令位置、命令速度、轴状态，30 秒滑动窗口，自动缩放，支持暂停/清空。" },
                new ChangelogItem { Text = "· 测试序列停止后曲线继续采集 10 秒再自动暂停，保留停止前后的波形方便排查问题；再次运行序列自动恢复采集。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.4", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 写入后增加回读校验：测试序列 write 步骤写后立即回读并输出实际值（不一致直接报错停止）；变量监视写入/脉冲立即回读刷新；使能/齿轮同步切换后回读校验。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.3", Date = "2026-12-23", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复重连不上的问题：连接失败/超时时真正关闭底层 socket，避免后台残留连接占满 PLC 连接数；读写与连接串行化，防止同时收发打乱 FINS 报文；重连后先验证读数据成功才判定重连成功。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.2", Date = "2026-12-23", Type = "Bug 更新",
            Items =
            [
                new ChangelogItem { Text = "· 修复重连问题：重连前先完全停止轮询并等待轮询循环退出，重连期间不再循环读取数据，忽略残留的轮询结果。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.1", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 使能按钮、齿轮同步按钮改为切换开关：读当前值后取反写入（当前 1 写 0，当前 0 写 1）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.4.0", Date = "2026-12-23", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 自动重连可配置：勾选开关，设置重连间隔（最小 5 秒）和次数（0 = 一直尝试）。" },
                new ChangelogItem { Text = "· 仅首次连接成功后异常断开才自动重连；首次连接失败不重连，手动断开不重连。" },
                new ChangelogItem { Text = "· 新增底部常驻“运行日志”面板（可勾选“显示日志”开关），日志最新在下自动滚动。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.3.0", Date = "2026-12-22", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 使能按钮改为只写 1 并保持，不再写 1 后写 0。" },
                new ChangelogItem { Text = "· 变量监视轮询回读全部带 FINS 地址的变量（含写方向命令变量），方向列显示“写 / 回读”。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.2.0", Date = "2026-12-22", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 增加通讯中断自动重连初版（轮询连续失败判定断线，重连后恢复轮询）。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.1.0", Date = "2026-12-21", Type = "功能新增",
            Items =
            [
                new ChangelogItem { Text = "· 增加轴控制、变量监视、地址诊断、测试序列、运行日志页签，支持 GUI 与后台命令行共用协议栈。" },
            ]
        },
        new ChangelogEntry
        {
            Version = "1.0.0", Date = "2026-12-21", Type = "初版发布",
            Items =
            [
                new ChangelogItem { Text = "· 初版 FINS/TCP 测试台（引入开源库 POmronFinsTCP.Net）。" },
            ]
        },
    ];
}

