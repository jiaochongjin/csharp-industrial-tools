# Apple Design Skill 设计规范（完整版）

> 本文件为 [项目说明.md](../项目说明.md) 第 4 章界面规范的完整展开，设计、开发、评审 WPF/Avalonia 界面时均须执行。

> 来源 GitHub `dickwu/apple-design-skill`（https://github.com/dickwu/apple-design-skill ）。借 Apple HIG 的**跨平台设计评审/改进规范**（123 页 HIG、Liquid Glass 指南、`references/tokens.md`、对比度脚本、框架术语翻译；适用 Flutter/RN/React/Tauri/Electron/SwiftUI/UIKit/AppKit），译为 WPF 桌面规则。**给规则/底线/评审方法，不是可照搬的 iOS 组件。**

**四模式**：Review=审现有界面出分级报告；Improvement=改进/重设计/去模板化，走六步；Build=仅新建 Web 页面/屏幕（HTML+CSS，先读 `references/web-build.md`，交付前跑对比度检查）；Translation=Apple 术语译为目标框架术语（如 Flutter `BottomNavigationBar` 而非 `UITabBarController`）。

**八原则**：Purpose 有意义、页面服务唯一目标；Agency 可探索/跳过/恢复；Responsibility 用户利益优先，权限/数据/意图透明；Familiarity 循平台习惯、组件与交互一致；Flexibility 适配尺寸/输入/字号/能力；Simplicity 清晰直接，每元素值得占位；Craft 打磨间距/对齐/文案/动效；Delight 有人情味非装饰，Apple 不把装饰当愉悦。

**五镜头评审法（按序）**

- **Lens 1 可访问性（失败一律 Critical）**：系统字号缩放；移动默认 17pt/最小 11pt、桌面默认 13pt/最小 10pt，小字避 Ultralight/Thin/Light；17pt 以下正文 ≥**4.5:1**，18pt+/粗体 ≥**3:1**，skill 更严全部 ≥4.5:1、小号自定义瞄 7:1，按实际色值算；点击区移动 44×44pt/最小 28×28pt，桌面 28×28pt/最小 20×20pt，间距同样重要；状态不只靠色、纯图标有读屏文本、桌面键盘可达且焦点可见；动效可选且非唯一表意，响应“减少动态/透明度/增强对比度”。
- **Lens 2 平台习惯（通常 High）**：桌面：命令可从菜单/入口到达；标准快捷键为主；窗口可缩放、用系统控件/外观；关键信息不只放底栏；侧边栏≤2 级、可隐藏、底部不放关键操作；设置固定入口；交互元素有指针/悬停反馈、舒适点击区；核心功能不依赖 hover；明暗用语义色；模糊/玻璃仅浮动层不铺内容。移动（理解不照搬）：Tab Bar 只导航；当前视图动作放工具栏；搜索占主位；Sheet 一次一个、有抓手、可下滑关且须有 Done 外出口；内容避安全区；iPhone Duo 侧栏按系统顺序。
- **Lens 3 视觉与工艺（High/Medium）**：一色一义，亮/暗/增强对比度成立，不硬编码系统色；字体少、字阶清晰，最大字号仍可读；对齐/分组/缩进体现层级，渐进披露优于堆密度；布局随可用空间自适应、各尺寸功能一致；图标同视觉语言/粗细匹配，自定义矢量图带标签；动效有目的、短、可中断、高频少用。**Craft 去模板化**：须有明确观点+唯一“标志性元素”，没有就在 Craft notes 明说；避三类模板：① 暖奶油+衬线+陶土强调；② 近黑+酸性绿/朱红单一强调；③ 发丝线+零圆角+密集分栏报纸风；避“大数字+小标签+渐变强调”Hero，非序列不用 01/02/03；系统字体用于导航/控件、品牌可作展示字；编号/眉题/分隔线/标签须编码真实信息；大胆只花一处，品牌色给主操作/状态或内容层，Logo 不重复；问“还能删哪个配件而不损信息”。
- **Lens 4 交互**：加载立即有内容、可操作、进度尽量确定；反馈就地非弹窗；警告少用、直接、启动不弹、常见可撤销不用、默认按钮不无脑 OK（纯信息除外）；破坏性/不可逆→“警告+取消”，其余优先撤销；模态有明确出口、只做一件短任务；选择器/选项优先手输，动态校验，绝不预填密码。
- **Lens 5 内容与文案**：按钮/标签说明结果（“保存更改”非“提交”），流程同名（“发布”→“已发布”）；循平台大小写（Apple 按钮/菜单/标题 Title Case，Material sentence case），同界面不混；错误=“问题+修复法”、用界面语气不道歉；空状态引导下一步；命名按用户可控/可识别概念，不按实现；无行话废话，一元素一职责。

**数值 token**（须标来源，不得把 skill 建议冒充 Apple 强制）

> `references/tokens.md` 区分 **Apple text** / **Computed** / **Skill suggestion** / **Not verifiable here**。

| 项目 | 数值 | 来源 |
| --- | --- | --- |
| iOS/iPadOS 字号（Large 默认，pt/行高） | Large Title 34/41 Regular（强调 Bold）、Title 1 28/34、Title 2 22/28、Title 3 20/25 Semibold、Headline 17/22 Semibold、Body 17/22、Callout 16/21、Subhead 15/20、Footnote 13/18、Caption 1 12/16、Caption 2 11/13；CSS 1rem=16px | Apple 原文 |
| 桌面文字/点击区 | 默认 13pt、最小 10pt；iOS 点击区 44×44pt | Apple 原文 |
| 对比度 | 正文 4.5:1、大字/粗体 3:1；skill 建议全部 4.5:1、小号自定义 7:1 | Apple 原文/skill 建议 |
| 间距/圆角/页边距 | 4/8/12/16/20/24/32 px；10/14/22 px 且同心；16–20px，≥900px 宽用侧边栏 | Skill suggestion（Web） |
| 动效 | 0.3–0.4s，`cubic-bezier(0.32, 0.72, 0, 1)`；支持 reduced motion | Skill suggestion |
| 语义色示例（亮/暗） | `--accent` #007AFF/#0A84FF（焦点环/图标强调，不用于正文）；`--accent-fill` #0071EC/#0974DF（主按钮底，白字≥4.5:1）；`--accent-text` #0062CE/#3F9EFF（浅染/蓝字≥4.5:1）；`--label` #000/#FFF；`--label-2` rgba(60,60,67,.73)/rgba(235,235,245,.6)；`--placeholder` rgba(60,60,67,.76)/rgba(235,235,245,.6)；`--bg-cell` #FFF/#1C1C1E；`--bg-grouped` #F2F2F7/#000；`--fill-2` rgba(120,120,128,.12)/.24 | 色名 Apple 原文；web hex 为 skill 建议/计算值（#007AFF 配白字仅 4.02:1，故拆 accent-fill/text） |
| Liquid Glass/材质 | 只用于控件与导航功能层，不铺内容；亮内容上的 Clear Liquid Glass 需 35% 暗化层；材料 ultra-thin/thin/regular（默认）/thick；圆角与容器同心 | Apple 材料页+skill 整理 |

**评审报告格式**：标题 `Design review`+app/screen；三级标题按序 **Summary**（2–3 句，总体评级 Excellent/Good/Needs work/Critical issues，点明设计论点/记忆点或缺失）→ **Critical** → **Improvements**（标 High/Medium/Low）→ **Craft notes** → **What works** → **Platform notes**；可省空项，Summary 必有；无 Critical/High 的强设计只给短评审（Summary+What works+少量 Improvements）。每条三段：**What**（问题+数字）、**Why**（`page.md › Heading`+短引文 <15 词）、**Fix**（用户框架下具体改动，如“正文 #999999→#595959，白底 7.0:1”）。级别：Critical=可访问性失败/部分设备尺寸不可用/习惯破坏致困惑；High=明显阻力/对比度可读性差/不像平台/模板化无观点；Medium=次优模式/错过系统组件/小不一致；Low=打磨边角。规则：用数字不用形容词；引用或标判断；用用户框架组件名；准则与业务冲突说明权衡并建议；审流程不只单屏；强设计不过度挑刺；不磨平个性；短引文 <15 词不整段抄 HIG；复述 `tokens.md` 标来源。每次评审约加载 8–12 个参考文件（always-load：accessibility/layout/typography/color + designing-for-macos 和/或 ios + 非原生框架 cross-platform）。

**Improvement 六步**：① 扎根产品：产品/受众/本屏唯一职责，从领域材料/实物/品牌提炼视觉世界。② 定紧凑 token：Color 4–6 命名 hex 按角色（surface/content/accent/signal），含亮暗与对比度；Type 展示/正文/数据等宽字体与字阶；Layout 一句话+关键页紧凑/常规 ASCII 线框；Signature 唯一标志元素及归属；Motion 仅在有服务主题的编排时刻加。③ 自批：“换产品是否也成立？”成立即模板，须改并说明。④ 具体改动：色值+对比度、字号、替换组件、属性，不说空话。⑤ 按序实施：accessibility→conventions→craft→polish。⑥ 再审视：找一样可删的；最小宽度可用、桌面键盘焦点可见、减少动态/透明度被尊重、最大字号不崩。

**专项审查**：App icon（分层、清边缘、居中、无文字/UI 复制、亮暗/tinted）；Accessibility（读屏顺序、纯键盘、字幕、触觉）；Dark mode（语义色、柔白、深浅都测、无应用级外观开关）；Liquid Glass（玻璃/模糊/半透明栏）；Apple Pay（官方资产，否则 Critical）；Code audit（给源码时引 `path:line`）；Navigation structure（层级、可达、当前位置）；iPhone Duo；Touch on Mac；Onboarding & permissions；Forms & data entry；Generative AI UX；Widgets & Live Activities；Retro/heritage；Component check。

**WPF 落地映射（强制执行）**

- 组件：WPF-UI `FluentWindow`+左 `NavigationView`+系统标题栏按钮；不要求 macOS 菜单栏、iOS Tab/Sheet/安全区；平台习惯译为 Windows：窗口可缩放、悬停/按下/禁用/焦点态清晰、标准快捷键、键盘可达、核心操作不被底栏独占。
- 冲突取更严：卡片圆角 **28px**、横纵间距 **20px**；控件高 **26px**、间距 ≥8px；skill 的 10/14/22 圆角与 4–32 间距为 Web 参考，局部靠拢 4/8/12/16/20/24/32。
- 颜色：深浅各一套语义色；主按钮底色与强调文字/图标分 token，文字 ≥4.5:1；悬停/按下/禁用/选中同核算；跟随 Windows 高对比度，不强行覆盖。
- 字体层级：正文 13px、辅助 12px、最小 10~11px；页标题 20px、卡片标题 15px；不引第三套字体；日志/数据等宽。
- 渐进披露/每页一重点：高级参数、长说明默认收起；每页 1 主视觉+1 主按钮（强调色只给当页首要动作）；并排卡片等宽等高、底对齐、间隙 20px。
- 可访问性底线：键盘焦点可见；按钮/输入/下拉/复选统一焦点环与同高；状态不只靠色（配图标/文字）；支持减少动态；高对比度下选中行/主按钮/禁用态可读。
- 反馈/撤销：扫描/加载立即显示进行中与确定进度；清空日志/端口结果等就地“撤销”或“确认+取消”，不弹阻塞框；错误写“原因+修复法”；空状态写“标题+下一步”。
- 文案/快捷键：按钮“动词+对象”（“开始扫描活跃 IP”“端口扫描选中设备”），流程同名；补常用键（`Ctrl+F` 聚焦搜索、`Ctrl+1..4` 切页）且提示可发现。