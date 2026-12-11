# Kitty Tools Windows 版：第四十四版方案（设置窗换成 mac 的样子，跟上设置焕新）

2026-12-11。PLAN-v38 的**块 6**。用户：「windows 的功能也要开始对齐 macos……样式布局 windows 都要对齐」；开工后又追加（PLAN-v38 §0）：
「注意整个样式和布局都要对齐 macOS。如果实在有不能对齐的就标注出来。现在 Windows 设置界面就和 macOS 不一样」——**推翻 PLAN-v7 U6**，
设置窗不再是 Windows 11 设置的样子（NavigationView + 设置卡），改成 mac 的侧栏 + 分组表单；关于页、欢迎引导也归这一块。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v38-settings`：`ecbe0fd4` 外壳 + 共用件 + 焕新、
`de14a968` 演示舞台、`f855f9e6` 本页初稿、`31bf8ee0` 有序列表的「+ −」条；之后用户要求「多注意每一个功能的细节」，照 mac 的每个提交逐行核对（§7），
补了几轮：`36e4b794` 演示舞台、`2a37e99c` `0a4fe3b4` `5e1f9b18` `13812078` 一至四轮、`aa4d4201` 总开关焦点、`8611b37d` 程序名单、`c546a132` 启动器子页变灰、
`da8df721` 速查表页头、`55e5e26b` §7 定稿。之后两份独立复查（111 + 116 条）分给八个代理改，并回本分支（§8），最后一个提交是本页加 §8。
猫的分层素材、演示舞台和五张核对表是这边开的后台子代理写的，我读过、接了线、改过，同样没编译。
主会话并到 `claude/win-v38` 时收：§3 进 `REVIEW.md`「PLAN-v38」、§4 进 `HANDTEST.md`、§5 进 `changelog.json`、§6 进 `MAC-DIFF.md`。

- **mac 的规格**：`refs/heads/macos`（0.11.0）的 `Settings/*.swift` 和 `.claude/skills/mac-whisker/settings.md`「设置」「设置的三层结构」「设置焕新」「设置里的手势演示」几条；
  提交 `13729d9b` `db6320c8` `3132626a` `501a0c08` `1bff572c` `b0283b16` `777a276e` `44d44fe1`（设置焕新第 1–5b 批和手测修）、`b3b53927`（探头猫）、
  `d59f21eb`（删单色图标）、`1ba650f7` `e4adb319`（曲线改名、glide 回弹）、`aa1fdd21`（版本号不带「(1)」）、演示舞台 `600c2798` `a4d99d05` `ebeb8f19` `1c5fb453` `502df540`。
- **Windows 原来**：`claude/win-v38`（= `origin/windows` `f569358e` + 文档）。

## 1. 逐条对照

### 1.1 外壳和共用件（用户追加：整个设置窗改成 mac 的样子）

| # | mac | Windows 原来 | 怎么做（文件） | 规模 |
|---|---|---|---|---|
| S1 | 侧栏：整高、通到窗口顶（红绿灯那一截空着）、顶上搜索框、一行 = 20 色块 + 页名、中间两组带小标题点了收起、关着的功能挪进「已关闭（N）」、插件一行；**选中块自绘**：窗口是 key 时强调色填充 + onBrand 字，不是 key 时中性浅灰；换页瞬时；↑↓ 换选中 | NavigationView（系统画的选中药丸、Windows 的行高 / 字重），组标题是 NavigationViewItem | 不用 NavigationView：`Settings/SettingsWindow.Sidebar.cs` 自画（行是去掉底色的 Button，里面一块 28 高、圆角 5、左右内缩 10 的选中底），`Activated` 时重画选中（前台强调色 / 后台浅灰），↑↓ 在页之间走；搜索结果「设置项（N）」、组标题、没有匹配同 mac；宽 200（mac 190，字大一号） | 大 |
| S2 | 窗口工具栏常驻「‹」（各页灰着，子页 / 详情能点）+ 页名；窗口标题跟着页 | 标题栏是系统的、标题固定「Kitty Tools 设置」；子页左上角「‹ 上一页」文字链接 | `ExtendsContentIntoTitleBar` + 高标题栏（48），右边一栏顶上「‹ + 页名」，‹ 用 `InputNonClientPointerSource` 的 Passthrough 挖出来能点；`SetBack` 代替各页的文字链接（14 处）；`Title` 跟着页名。Alt + ←、后退键、鼠标侧键照旧（`GoBack`） | 中 |
| S3 | 页头在表单外面（表单在下面滚）：40 色块 + title2 + callout 一句，左右 20、上 14 | 页头在滚动区里，32 色块 + 28 号标题 | `_pinned` 一栏钉在工具栏下面：40 色块 + 20 号半粗 + 13 号次要字（`SettingsUi.Header`）；详情页（提醒、状态、网页搜索、翻译服务）的页头也钉在同一个位置（mac DetailHeader 和 PageHeader 共用边距） | 中 |
| S4 | 分组表单：行左字右控件、行名常规字重、11 号副标题；一组一个圆角框、行间细线从文字列画起；组标题 13 半粗在框上、页脚 10 号在框下，和框里的字同一条左边线 | 设置卡（半粗标题、16 / 12 内边距、Windows 设置卡的高）；细线通栏；推进行不连进框 | `SettingsUi.Card`：常规字重、左右 12 上下 8、最矮 38、底色 `Kitty.Settings.Box`；`GroupCards` 重写：框的外沿、行间细线（行里一条 1 px，从内边距画到内边距）、推进行（按钮包着的卡）也连进框；组标题、脚注左缩 12；表单一栏底色 `Kitty.Settings.Form`（Styles.xaml 浅 / 深 / 高对比度三套） | 中 |
| S5 | 分段：选中那段是浮起的中性色块（不是强调色）、高 22 | 一排 ToggleButton，选中是强调色底 | `SettingsUi.Segmented` 换轻量样式的键（选中浅色白 / 深色白 18%、字是正文色，高 24、字 13、圆角 5 / 外槽 7） | 小 |
| S6 | 「高级…」：页底右边一颗按钮，点开 480 × 480 的表单（页头 40 色块 +「页名 · 高级」、表单滚、底栏左「恢复默认」右「完成」，↩ / Esc 关） | 页面最后一行推进行「高级」，推进一页（PLAN-v28 D1 = A） | `AddAdvancedRow` 换成右对齐「高级…」；`ShowAdvancedSheet`：盖在窗口上的一层（10% 黑的底挡住点击 + 居中的卡，从工具栏下面垂下来、ThemeShadow），各页 `Build…Advanced` 照旧往 `_content` 里加（建的时候 `_content` 暂时换成表单里那一栏），恢复默认挪到底栏左边；Esc 关、Tab 在表单里转圈。表单里还能弹确认框（不是 ContentDialog，叠得上） | 中 |
| S7 | 侧栏组标题：当前页在里面也能收起；跳到收起的组里的页时那组展开 | 当前页在里面就收不起来（PLAN-v16 G2 单测锁着） | Core `SettingsSidebar.IsExpanded` 去掉「当前页在里面」那一条（「已关闭」组照旧）；`RememberPage` 只在换到那一页的那一下展开它的组；单测改成 mac 的规矩 | 小 |
| S8 | 关于页：奶油色渐到透明的底；引导：奶油底、品牌粉主按钮、屏与屏之间滑动 | 品牌粉淡下去的底；引导是系统底色、不滑 | 关于页的底换成奶油色（mac `brandCream` 浅 #FFF5F0 / 深 #2A1D22）；引导 ContentDialog 换奶油底、主按钮 `AccentButtonStyle`、换屏 `Motion.Entrance` 从右边 24 滑进来 | 小 |
| S9 | 快捷键速查表（两栏：左类、右组、搜索） | 已经是同样的两栏（PLAN-v8） | **已有**，没动 | — |

### 1.2 mac 0.11.0 第 27 条「设置焕新」

| # | mac | Windows 原来 | 怎么做 | 规模 |
|---|---|---|---|---|
| A3 | 功能页（不是插件的）页头 = 色块 + 标题 + 功能那一句 + 右边总开关，第一组的「启用 X」行去掉；插件页照旧在插件页添加 / 移除；页头那一句只给猜不出名字的几页（状态屏、App 快捷键） | 第一行「启用 X」卡 | `PageHeader` 改成实例方法：页对得上一个不是插件的功能就画 `FeatureSwitch`（拨了整页重画成变灰 / 不变灰）、一句是 `Features.Blurb`；`AddFeatureToggle` 只记变灰从哪起 + 「快捷键 ›」；状态屏、App 快捷键的一句照 mac（`PageSummary`）。Windows 的便签、提醒、状态屏照旧是功能（PLAN-v20 P8），也带页头开关 | 小 |
| A4 | 推进行一律带 24 彩色色块（子页用自己的符号和色，子页页头同一个） | 推进行没有图标 | `PushRow(leading:)`；`AddSubpageRow` 按子页取 `SubpageLook`（符号换成 Segoe 里意思对得上的：同步 = 刷新、备份 = 历史、截图历史 = 功能图标、查词 = 词典、脚本 = 命令提示符、便签那叠 = 停靠右侧……），「插件」行拼图、「快捷键 ›」快捷键页的色块；子页页头用同一个 | 小 |
| A5 | 说位置 / 样子的选项画成缩略图（右边一排 72 × 46，选中 2.5 强调色圈、隔 1.5 缝，名字贴上沿，左边一句随选项换） | 分段 / 下拉 | `Settings/Thumbnails.cs`：`Thumbnails.Row` + 七种画法（Windows 的桌面：壁纸渐变 + **底边任务栏**）；换上 9 行：剪贴板 / 启动器「面板位置」、翻译「浮窗位置」、截图「截完图放哪」、录音「来源」、便签那叠「位置 / 样式 / 大小」、截图「高级…」的放大镜和工具栏位置。块 1 的「面板样式」（列表 / 卡片）画法也写好了（`Thumbnails.PanelStyle`），并的时候直接用 | 中 |
| A2 | 有可见效果的页把实时预览钉在页头下面（截图、剪贴板、启动器、翻译、录制；便签那叠在 便签 › 屏幕边缘），照现在的设置画，改一项当场过渡过去；功能关着退灰 | 没有（剪贴板「高级」里有一张静止的示意图） | `Settings/SettingsPreview.cs`：120 高的小桌面，六个场景照 mac `PagePreviews.swift` 画线框；面板换位置 glide 滑过去、截完的图换去处 island（飞上晾衣绳 / 滑进右下角 / 往右滑出留虚线框）、透镜 / 字号 / 光标 / 按键胶囊改了整块换一份淡入、倒数改了那个数出来一下；功能关着 0.45 透明；剪贴板「高级」里那张示意图删了（同 mac） | 中 |
| A2′ | 预览画的那几项放在第一组、紧挨着预览（777a276e、44d44fe1） | 在「高级」或页中间 | 剪贴板：面板位置、选中时原地展开预览、列表里直接显示图片、链接显示网页标题和图片挪出「高级」；启动器：面板位置挪出「高级」；翻译：浮窗位置从「行为」挪上来；截图：截完图放哪挪到第一组；录制：录屏、录音两节挪到「保存到」上面，显示按键 + 显示按键时从「高级」挪到显示光标下面，保存到 / 录哪个麦克风放到两节下面。`SettingsIndex` 七行的 Sub 改成页上；两个单测的例子跟 mac 一样换成「面板大小」 | 小 |
| A6 | 探头猫：趴在框沿上往下看、会动（探头、眨眼、跟指针、点一下缩头、点头）；只在提醒 / 网页搜索列表整个空着、引导最后一屏；空列表是标题 + 一句 + 正中淡粉按钮，「+ −」藏起来；关于页是 App 图标本身 | 空列表是一行脚注 | `tools/peek-cat.swift`（新）把 mac 的 9 张分层 PDF 渲成 `Resources/PeekCat/*.png`（336 × 252，同一块画布叠起来对齐）；`Settings/PeekingCat.cs`（新）合成器里动（mac 的弹簧 / 关键帧数）；`SettingsUi.EmptyList` + `TintButton`：提醒、网页搜索空着时换上，「＋」不放；引导第三屏卡片右上角一只眯眼的，打勾点头。关于页本来就是 App 图标 | 中 |
| A7 | 设置里的动效：换页淡入 0.12 s、推进子页右边 12 滑入（settle）、开关带出的子行展开、快捷键页按下哪个键那一行亮一下 1.2 s；窗口不在前台不动 | 换页、推进都是一下子换 | `SettingsWindow.Motion.cs`：`Arrive`（侧栏换行 = 淡入；同一行推深一层 = 滑入；返回瞬时；不在前台、窗口藏着不动）、`FlashRow`（合成器一块 22% 强调色，圆角跟行，1.2 s 淡掉，`HotKeys.Pressed` 驱动）、`Reveal`（子行露出来淡入，用在截图历史；别的开关整页重建，ponytail） | 小 |
| B2 | 曲线收拢、起名字；glide 回弹 0.10 → 0 → 改回 0.10 | `MotionCurves` 七条有名字，glide 一直是 (0.26, 0.10) | **已有**：Windows 没有手写的散曲线可收；glide 没变过。猫、演示用的几条 mac 新名字（catRise、catGrip、catLook、track、keyHold、wheelGlide…）写在用它们的文件里，数照 mac | — |
| — | 设置里删单色图标（d59f21eb） | 通用 › 主界面 有「主界面的图标：单色 / 彩色」 | 那一行、`SettingsIndex` 那一项、`KindTile` 的单色画法删了，主界面一律家族色；`HomeIconStyle` 键照旧在 Windows 之间同步、没人读（同 mac 旧值留着没人读），恢复默认的键单测去掉它 | 小 |

### 1.3 第 28 条「插件设置页的演示舞台」、第 31 条「版本号不带 (1)」

| # | mac | Windows 原来 | 怎么做 | 规模 |
|---|---|---|---|---|
| 28 | 手势类的设置配一块演示舞台：左边手上的东西演怎么做、下面一行「手势 → 做什么」、右边小屏幕演结果；平滑滚动、App 快捷键钉在页头下面、片段放在「关键词」组最上面；打开先演一遍，停在相关的行上一直演，改了演一遍 | 没有 | `Settings/DemoStage.cs`（新，`SettingsDemo` 三块）；接线在三页（`AddDemo` / `DemoHover`）。触控板手势、键位映射、启动台捏合 Windows 没有这几样，不做 | 中 |
| 31 | 关于页版本胶囊不带构建号「(1)」 | `T("版本 {0}", UpdateService.CurrentVersion())`，`UpdateReleases.Running` 去掉「+」后面的、只认三段版本号 | **已有**：Windows 本来就不显示构建号，没改 | — |

## 2. 替用户定的

1. **D7 已推翻，照 mac 做了**（2026-12-11 用户在问题里选「做，照 mac」；原来 2026-12-06 PLAN-v26 D4 拍板不做）：设置里有三样会动的东西，现在都照 mac——
   - **实时预览**（0.11.0 第 27 条）：钉在页头下面，平时画「现在设的是什么样」，改了一项从原来的样子过渡一次；
   - **停在行上一轮一轮地演**（mac 0.10.1 S10 的悬停小桌面）：指针停在「截完图放哪」「面板位置」「开始前倒数」「便签那叠的位置 / 样式 / 大小」「挤压弹开」这类行上，预览一轮一轮地演那个效果（选区闪一下、卡片飞过去、面板淡入…），离开后滑回静止帧；hover `5215ba4f`，规格和例外见 §6、§8.11；
   - **演示舞台**（0.11.0 第 28 条）：插件页（平滑滚动、App 快捷键、片段）页头下面自己演的动画，打开就演、停在行上一直演。
2. **便签、提醒、状态屏是插件**（原来这里写「照旧是功能、带页头开关」，PLAN-v20 P8）：两份复查之后主会话替用户定了照 mac 改成插件，见 §8.1。
3. **工具栏的高度 48**：mac 是 52；Windows 高标题栏的系统三个钮是 48，跟它对齐。侧栏宽 200（mac 190：Windows 的字大一号）。
4. **「高级…」表单的底**：mac 的 sheet 背后不变暗；这里铺一层 10% 的黑挡住后面的点击（WinUI 没有窗口级的模态 sheet），表单本身照 mac 480 × 480。
5. **推进行指上去不铺底**（同 mac），按下去时字淡一下是按钮自己的；侧栏的行指上去铺一层浅灰（Windows 列表的手感，mac 侧栏没有，属于「另外加上」的那种）。
6. **开关带出子行只淡入**：mac 是高度展开 0.24 s；WinUI 的行是一张张卡、量不出展开前的高，ponytail：淡入。只用在截图历史（别的开关整页重建）。
7. **缩略图一行放不下不换行**（mac 整排换到下一行）：一排最多三张、约 260 宽，设置窗最窄时也放得下。
8. **预览功能关着时只变淡**（mac 还去饱和）：WinUI 的元素去饱和要效果链，没做。
9. **「已选中」**：侧栏当前那一行、缩略图选中那一张读屏念「已选中」（ItemStatus）；mac 是 List / 按钮自带的 isSelected。

## 3. 交接（REVIEW 号 R232–R239，Windows 编译、单测、核验）

先编译（这一块改的文件多、全没编译过），再 `dotnet test`，再照 §4 手测。各条「先核对」是最没把握的地方。

- **R232 外壳（S1 S2 S3）**：`SettingsWindow.Sidebar.cs`（新）、`SettingsWindow.cs` 构造函数和 `BuildPage`。
  先核对：①`SetTitleBar(_dragStrip)` + `InputNonClientPointerSource.SetRegionRects(Passthrough, …)`：‹ 点得动、顶上其余地方能拖窗口、双击最大化；系统三个钮在右上角、48 高（`TitleBarHeightOption.Tall`）。
  ②侧栏的行是去掉底色的 `Button`（`SettingsUi.Plain` 用轻量样式的键 ButtonBackground* / ButtonBorderBrush* 换成透明）：看指上去、按下去没有 Windows 的灰底和描边；选中块（行里那块 Border）在窗口前台 / 后台换色。
  ③`Title` 跟着页名；任务栏、Alt + Tab 里看到的是页名。④换外观后侧栏的色块换成另一档（`RepaintShell` 重建了行）。⑤Mica 透在侧栏、表单一栏是 `Kitty.Settings.Form` 的底；Win10（没有 Mica）时整窗是 PageBackground。
  ⑥`SettingsProbe` / `UiSnapshotProbe` 里读侧栏的地方没有了（原来没有，`_nav` 全删了），`SearchForProbe` 照旧。
- **R233 分组表单（S4 S5、A3、A4）**：`SettingsUi.cs`。先核对：①`GroupCards` 的行间线（`SetSeparator` 往每行的 Grid 里加一条 1 px、`Margin` 底是负的内边距）落在两行接缝上、不出框；子设置（`MarkChild`）那一行线缩得更多。
  ②推进行（`Button { Content: Border }`）连进框：`OuterMargins` 记按钮原来的边距。③分段的 ToggleButton 轻量样式键（ToggleButtonBackgroundChecked* 等）生效、选中不再是强调色。
  ④页头总开关拨了整页重画、下面变灰；状态屏、App 快捷键页头那一句；插件页没有开关。⑤`PushTile` 的 Segoe 码点（E80A、E82D、E736、E90D、F012、EA86）画得出、意思对。
  ⑥`AutomationProperties.SetHeadingLevel` 两处（页头 1 级、组标题 2 级）。
- **R234 「高级…」表单（S6）**：`ShowAdvancedSheet`。先核对：①七页的「高级…」开得出来、表单里的行变灰规则同页面（功能关着时变灰、管数据的照常）；②表单里再弹确认框（启动器「清空使用记录…」）叠得上；
  ③恢复默认在底栏左边、撤销后表单重建；④Esc 关、焦点进表单第一个控件、Tab 不出表单（`TabFocusNavigation = Cycle`）；⑤搜索落到「高级」里的一行时表单开着、描边在表单里；⑥窗口很矮时表单最矮 300。
- **R235 缩略图和第一组（A5、A2′）**：`Thumbnails.cs`（新）。先核对：①七种画法在浅 / 深 / 高对比度下（高对比度时缩略图照旧是彩色的小画，选中圈是系统强调色）；②←→ 换选项、读屏念名字和「已选中」；
  ③剪贴板 / 启动器 / 翻译 / 截图 / 录制第一组的行序同 §1.2 A2′；`SettingsIndexTests` 两处改了的断言（面板大小是「剪贴板 · 高级」第一行）；④`OpenDeckEdgeForProbe` 原来找「位置」的下拉框，现在是缩略图，找不到就不开（截图自检那张图跟着变）。
- **R236 实时预览（A2）**：`SettingsPreview.cs`（新）。先核对：①六处画得出、宽跟着窗口变时重画；②换面板位置时面板滑过去（`Motion.SlideFrom` glide）、截完图放哪换去处时卡片飞过去并缩放（`ScaleTo` 合成器 Scale，中心按写死的宽高）；
  ③录制倒数改了那个数出来 0.9 s 淡掉；④功能关着变淡；⑤换页后计时停（`_pageStops`）。
- **R237 动效（A7）**：`SettingsWindow.Motion.cs`（新）。先核对：①换侧栏一行淡入、推进子页 / 详情 / 插件页滑入、返回不动；窗口在后台、藏着时不动（截图自检拍到的是停稳的）；
  ②快捷键页按下全局快捷键那一行亮一下（`SetElementChildVisual` 一块 sprite、`CreateGeometricClip` 圆角、批完成后撤掉）；③系统关了动画效果时只淡入。
- **R238 探头猫、删单色图标、关于页和引导（A6、S7、S8）**：`PeekingCat.cs`（新，子代理写的）、`Resources/PeekCat/*.png`、`KittyTools.csproj` 一行、`SettingsUi.EmptyList` / `TintButton`、`SettingsWindow.Onboarding.cs`、`SettingsWindow.Home.cs`、`Shell/HomePanel.cs`、`Shell/Ui/KindTile.cs`、Core `SettingsSidebar.cs`。
  先核对（子代理列的没把握处）：①`Turn` / `Keys` 的 `params (double, float)[]` 元组字面量；②带延迟的表达式关键帧里 `this.StartingValue` 取的是开始前的值；③handoff visual 上设 `CenterPoint` 后 XAML 排版不会盖掉；
  ④头组 `Clip = new RectangleGeometry { Rect = 负坐标起 }` 认不认；⑤`DispatcherQueueTimer.Tick` 的签名；⑥发布目录里有 `Resources\PeekCat\*.png`（PreserveNewest）。另：提醒 / 网页搜索列表空着时猫趴在框沿上、头在框后面、爪子在框沿上；指针在框里眼睛跟着；
  引导第三屏打勾时点头；主界面一律彩色色块；`PlanV29HomeTests`、`SettingsSidebarTests` 改了的断言过。
- **R239 演示舞台（第 28 条）**：`DemoStage.cs`（新，子代理写的）、三页的接线。先核对（子代理列的）：①App 快捷键外圈靠 `CompositionRoundedRectangleGeometry.TrimEnd` 动画走满、圆头 `CompositionStrokeCap.Round`、`ShapeVisual.IsVisible` 藏；
  ②滚动窗口那一列的裁剪：Canvas 的 handoff visual 上 `CreateInsetClip()`；③`animate ? X : null` 传给可空参数、集合表达式 `[Rest, .. …]`、`readonly record struct` + `init` + `with`；④打开页先演一轮、停在行上一直演、离开 0.3 s 回静止帧、改了演一遍、换页停；⑤系统关了动画效果只摆静止帧。
  ponytail（文件头写了）：设置窗退到后面也照演；底下那行字只能截末尾；亮度条横向缩放两头圆角压扁一点。

- **§7 补齐的三轮（落在 R232–R238 各自的文件里）**：编译时一并看。先核对：①欢迎引导第一屏的勾选框 `Content` 是一个 Grid（色块 + 名字 + 一句），点色块、名字也勾得上，
  字没被勾选框的前景色盖成别的颜色；第三屏的行是带 `BorderBrush` / `Padding` 的 Grid（行间发丝线）；②有序列表下面的「+ −」条（`ListEditBar`）：四张表（提醒、状态、翻译服务、网页搜索）点一行再点 − 删掉那一行、
  没选中时 − 是灰的；③截图历史子页最后一行是 `SettingsUi.Row`（左「打开截图历史…」、右红字「现在清空…」）；④「截图圆角」的副标题跟着「窗口截图带阴影」换，在「高级…」里拨了以后要关掉表单、页面重画才换
  （ponytail：不另外刷新那一行）；⑤便签屏幕边缘总开关的 ⓘ 是两句拼起来的，英文中间补一个空格（`L10n.IsEnglish`）；
  ⑥拨页头总开关后焦点回到新的开关上（`FeatureSwitch` 在新开关 Loaded 时 `Focus(Programmatic)`）；⑦启动器关着时只有网页搜索、脚本命令两个子页变灰（`AddSubpageTitle` 的 `gated` 参数，launcher `05454150`；`c546a132` 原来让启动器的子页全变灰，说明写错了，复查纠正）；
  ⑧速查表 `ContentDialog.Title` 换成一块 Grid（40 色块 + 标题 + 一句），对话框高跟着 `XamlRoot.Size`；⑨`BuildExcludedApps` 改用 `ReorderableList` + `ListEditBar`（「+」是一颗带 Flyout 的普通 Button）。

- **两份复查的修补（§8，八个分支并进来）先核对**（各代理列的没把握处，按风险排）：
  ①**编译**：八个分支各自没编译，并在一起后更没编过。我看过的合并层面的坑只修了一处（`Disclosure` static，`75f3e9cb`）；`TreatWarningsAsErrors` 下可空、未用变量、未用 using（`KeepAwake.cs` 可能有两个）都会断。
  ②**插件化**（plugins）：升级上来存了 false 的便签 / 提醒 / 状态屏成了「没添加」、页进不来；新装三样都没添加、引导第一屏的插件那组能勾；侧栏「插件」那一行在三页上亮；主界面三样的格子挪进「插件」节；搜索没添加的插件落到插件页并描出那一行。
  ③**保存到**（capture）：设过 `RecordDirectory` 的录制页多一行「另存在 X」+「改存到上面」、点了以后录屏存进上面的文件夹；两个都没设时截图进「屏幕截图」、录屏进「视频 › Screen Recordings」。
  ④**外壳**（shell）：`Compact.xaml` 的路径在 WinAppSDK 2.x 里加载得到；表单 `_sheetHost` 的裁剪、滑下 / 收回、透明底挡点击；Tab / F6 出不了表单、讲述人当对话框；引导 sheet 里勾选框上按 ↩；侧栏拖条（`ProtectedCursor` 子类在 AOT 下）；只留一个 Tab 停点后焦点进得去；`Reveal` 展开时卡片最矮 38 临时放到 0 再还原；DropShadow 的形状。
  ⑤**详情页分组表单**（notes）：网页搜索、提醒、状态三种详情都换成了「左名字右控件」的行；新提醒没改就离开不留（TextBox 建好后补发的 TextChanged 不算改动）；DatePicker 的下限夹回不来回触发。
  ⑥**通用 / 关于**（general）：几个 Segoe 码点（E8D7、EC61、E783、E785、EDE1、E8B5）；强调色名字的负边距；关于页图标的摇和倾斜；`DangerButtonStyle` 挂在 ContentDialog 上；`SyncDisk.LastChange` 在 OneDrive 占位文件上不触发下载；`AutoUpdater.Obstacle` 在 UI 线程上写探测文件卡不卡。
  ⑦**启动器**（launcher）：拖放区能收到资源管理器拖来的文件；网站图标在没开过启动器页时取不取得到；Opera / Vivaldi / Brave 的 App Paths 名字；网页搜索 `ListInBox` 里行的悬停底色。
  ⑧**翻译**：`PlaybackRate` 在 `MediaOpened` 里设了是否生效、音高保不保；↻ 空地址时灰。
  ⑨**各插件页**（pluginpages）：TimePicker 不带 Header 时宽度和 24 小时制；压缩时跳过的列表关了拖动后点一行能选中、Delete 能删；平滑滚动撤销时页面重建过走 `RebuildSmoothScrollIfShowing`。
  各代理的完整「先核对」在合并提交对应分支的提交正文里（`git log claude/win-v44-<代号>`）。

单测这一块改了的：`SettingsIndexTests`（剪贴板「高级」的恢复默认键、第一行、位置）、`PlanV29HomeTests`（主界面恢复默认四个键）、`SettingsSidebarTests`（当前页在里面也能收起）。都是照 mac 改的行为，不是为了变绿。
**同步表的条数没变**（Shared、C 组都不动：`HomeIconStyle` 照旧在 Windows 之间同步）。两份复查的修补也都没动同步表条数（各代理核过）。
复查修补改了 / 加了的单测：`PlanV29HomeTests`（主界面恢复默认三个键，B3）、`SettingsIndexTests`（`EveryPageAndSubpageHasRows` 加 permissions、去掉 finderMenu/skip；`LocalKeys` 加 `NotesDeckDisplay`；新 `EnglishWordsFindTheRow`、`RetentionSnapsToNextChoice`）、
`SettingsSidebarTests`（分组换成 通用 ｜ 文字与搜索 ｜ 截图与录制 ｜ 插件 ｜ 快捷键与关于，三样不再进「已关闭」，`PluginPagesLightThePluginsRow`）、`SettingsSearchTests`（没添加的插件算插件页、`HiddenMatch`）、`L10nTests`（白名单加 mac pluginWords、对照块的示例中文）、
新 `PluginCatalogTests`、`ExplorerMenuTests.SkipAdditionsAndSummaryLikeTheMac`。都是照 mac 的行为改。

## 4. 手测（HANDTEST 3150–3219）

### 外壳

- 3150 打开设置：左边整高的侧栏通到窗口顶，顶上一截空着能拖窗口；搜索框在侧栏顶上，放大镜在框里左边。
- 3151 侧栏一行 = 20 色块 + 页名；选中那一行是强调色底、白字；点别的窗口（设置窗到后台）选中那一行变成浅灰底、正常字色；切回来又是强调色。
- 3152 侧栏里按 ↑↓ 一页一页换，焦点跟着；中间两组的小标题点了收起 / 展开（当前页在里面也能收起），收起的组里有新功能时标题后一个小圆点。
- 3153 关掉一个功能：它挪进最底下「已关闭（N）」（默认收起），色块变淡；点开那组再点它，页面照样能进。
- 3154 侧栏搜「透镜」：最上面「设置项（1）」一行（色块 + 标题 + 位置小字），点了落到剪贴板第一组那一行、描两秒。搜不到时中间一句「没有匹配的设置」。搜索框里 Esc 先清空。
- 3155 右边顶上一条工具栏「‹ + 页名」，系统三个钮在右上角、和这一条一样高；各页 ‹ 是灰的；进子页、详情页、插件页后 ‹ 能点、回上一层；Alt + ← 同效。
- 3156 任务栏、Alt + Tab 里窗口标题是当前的页名。
- 3157 页头（色块 40、标题、一句）不随表单滚；滚下去表单从页头下面走。
- 3158 剪贴板、片段、启动器、翻译、截图、录制、便签、提醒、状态屏的页头右边有总开关，没有「启用 X」那一行了；关掉时下面整页变淡（预览也变淡），清空、导出照常能点。插件页（保持唤醒等）页头没有开关。
- 3159 行：标题不是半粗；相邻的行连成一个圆角框，行间细线从文字那一列开始、右边停在控件右沿；组标题、组下面的说明和框里的字左边对齐。
- 3160 推进行（同步 ›、截图历史 ›、查词与朗读 › …）行首一个 24 的彩色色块，和别的行在同一个框里；点进去的子页页头是同一个色块。
- 3161 分段（清晰度、截图拷贝为 …）选中那一段是白色（深色是浅灰）浮起的一块，字是正文色。
- 3162 浅色、深色、高对比度各看一遍：表单底、框、细线、选中块都看得清。换外观后侧栏色块跟着换深浅。
- 3163 页底右边「高级…」：点开从工具栏下面垂下来一张表单（宽约 480），页头「剪贴板 · 高级」，底栏左「恢复默认」右「完成」；Esc 关；后面的页面点不动。
- 3164 启动器「高级…」里点「清空使用记录…」：确认框照样弹得出来。
- 3165 「高级…」里改了一项再点「恢复默认」：改回、底部提示带「撤销」，撤销后表单里也变回去。
- 3166 关于页顶上是奶油色渐到透明的底；版本胶囊「版本 0.6.0」没有「(1)」。
- 3167 欢迎引导：奶油底、「继续」「开始使用」是强调色按钮，换屏时新的一屏从右边滑进来；第三屏卡片右上角趴着一只眯眼的猫，按一下快捷键打勾时猫点一下头。

### 设置焕新

- 3170 截图页：页头下面一块小桌面（底边一条任务栏）；「截完图放哪」是三张缩略图，选晾衣绳时预览里绳子从顶上落下来、卡片飞上去挂好；选「都不要」卡片往右滑出、留一圈虚线；左边那句跟着换。
- 3171 剪贴板页：第一组是快捷键、面板位置（缩略图）、选中时原地展开预览、列表里直接显示图片、链接显示网页标题和图片；换面板位置时预览里的面板滑过去（跟随鼠标时出一个指针、上次位置时原处一圈虚线）；拨透镜 / 图片 / 链接预览预览里的面板跟着变。
- 3172 「剪贴板 · 高级」只剩面板大小和识字，没有示意图了。
- 3173 启动器页：面板位置在第一组、预览跟着滑；「启动器 · 高级」里没有面板位置。
- 3174 翻译页：浮窗位置在第一组（缩略图），「行为」里没有了；预览里浮窗跟着滑；「高级…」里改字号，关掉表单后预览的卡片字跟着变粗变高。
- 3175 录制页：快捷键 › 下面是「录屏」（清晰度、倒数、显示光标、显示按键、显示按键时、系统声音、麦克风），再是「录音」（来源三张缩略图），再是保存到、录哪个麦克风；预览：拨显示光标、显示按键、只显示快捷键时预览跟着变，改倒数时那个数在区域正中出来一下。
- 3176 便签 › 屏幕边缘：页头下面一块预览（那一列标签 + 打开的便签），位置 / 样式 / 大小是缩略图，换边时那叠滑过去。
- 3177 截图「高级…」：放大镜、工具栏位置是缩略图。
- 3178 缩略图行：Tab 进去、←→ 换选项，读屏念名字和「已选中」；选中的那一张外面一圈强调色淡入。
- 3179 窗口拉窄到最小（700 宽）：缩略图一排照样放得下；预览跟着变宽变窄、重新摆好。
- 3180 换侧栏的页：新的一页淡入；进子页 / 详情 / 插件页：从右边一点点滑进来；返回：一下子回来；系统设置里关掉动画效果后只淡入。
- 3181 快捷键页开着时按剪贴板的快捷键：面板照常弹出，同时设置里「剪贴板历史」那一行亮一下、一秒多淡掉。
- 3182 截图历史子页：打开「保留截图历史」，下面两行淡入出来。
- 3183 提醒全删掉：列表换成一块框，猫趴在框的上沿往下看（头在框后面、两只爪子搭在框沿上），出现时先沉一下再冒上来、爪子晚一拍搭上；隔几秒眨一下眼；指针在框里移动时眼睛跟着看；点猫一下它缩头再弹回来。框里「还没有提醒」+ 一句 + 两颗淡粉按钮「新建提醒」「恢复示例提醒」，底下没有「＋」。
- 3184 网页搜索全删掉：同样的猫和框，「添加…」点开是原来的添加菜单。
- 3185 深色外观下猫的头和爪子有一圈亮边（看得清轮廓）；系统关了动画效果时猫直接趴好、不眨眼。
- 3186 通用 › 主界面：没有「主界面的图标」那一行；主界面里一律彩色色块。
- 3190 平滑滚动页：页头下面一块舞台，打开先演「往下拨三格」：先系统原来一格一跳，再平滑之后滑出去；设了屏幕边的，接着演指针挪到那条边、边亮、亮度 / 音量条一格格涨。停在平滑程度 / 滚动距离 / 鼠标上下反向上一直演滚动，停在某条边那一行演那条边；改了演一遍；平滑程度拉到最左时字是灰的「· 关着」。
- 3191 App 快捷键页：舞台上一排 Ctrl / Alt / Shift / Win，设的那个按下去、外圈走满「按住多久」，屏幕上浮出快捷键面板，停一会儿收起；关掉「按住一个键叫出来」后字变灰「· 关着」；换键、换时长演一遍。
- 3192 片段页：「关键词」那一组最上面一块舞台，小键盘一个键一个键亮、文档里打出 ;addr，打完整段换成一行地址闪一下；关掉开关后打完不换、字是灰的。
- 3193 三块舞台换页后不再动（CPU 回到 0）；系统关了动画效果时只摆一张静止的样子。

### 细节核对补的（§7）

- 3194 提醒、状态屏、翻译服务、网页搜索的列表：连成一个框，下面一条「+ −」；点一行选中，− 删掉它（提醒、状态先问），没选中时 − 是灰的；右键、拖动、Enter / Delete 照旧。
  剪贴板「不记录这些应用里的复制」、片段「在这些应用里不展开片段」、平滑滚动「在这些程序里停用」：同样连成一个框、下面「+ −」，「+」弹出「正在运行的程序 ▸ / 浏览 exe…」；空着时框里一句灰字。
- 3195 截图页：「快速保存到」｜「截图拷贝为」「截图圆角」｜「截图时播放快门声」是三个框；「截图 · 高级」里没有组标题，六组之间空一格；「延时截图倒数」是下拉框。
- 3196 截图 › 截图历史：页头右边写「30 天 · 2 GB」，关掉写「关」；截图功能关着时这一页照常能拨；最后一行左边「打开截图历史…」、右边红字「现在清空…」，没有标题。
- 3197 便签页：「全部便签」是「便签」那组最后一行（右边按钮「打开全部便签…」），「便签的按键」在导出导入那组里；便签 › 屏幕边缘：第一组没有组标题，开关的 ⓘ 里是整段说明，页头和外面那一行写的一样。
- 3198 状态屏页：「进入」「退出」两个组标题带 ⓘ，开关自己不带；页脚只有一句「状态屏是告示加防误触，不是安全措施。」；提醒页「「稍后」推多久」那句是 mac 的长句、没有 ⓘ。
- 3199 翻译 › 查词与朗读：分「查词」「朗读」两组，朗读速度是三个单选；「查词与朗读 ›」「翻译历史 ›」各自一个框；「翻译 · 高级」里「译文字号」自己一组、行名「大小」、预览在下面。
- 3200 欢迎引导：对话框比原来宽（580）；第一屏点色块或名字也能勾上，没勾的色块淡得更多；第三屏按过的那一行 ✓ 是强调色、在键帽左边，行之间有细线。
- 3201 关于：三个勾选框左边对齐、整列居中；关掉「自动检查更新」，「在后台下载新版本…」不变灰；素材出处的链接是「许可全文」。
- 3202 保持唤醒页：「现在」组标题带 ⓘ（启动器里能打 awake 2小时）；「屏幕」自己一组；「定时」组标题带 ⓘ，开关下面那句是「在时段里自动开始、出了时段自动停；手动开的那一段优先」。
- 3203 切到英文界面把 3194–3202 走一遍：没有中文漏出来，便签屏幕边缘开关的 ⓘ 两句之间有空格。

### 两份复查之后（§8）

- 3204 从旧版升级上来（便签、提醒、状态屏开着）：设置 › 插件「已添加」里有这三样，侧栏没有「便签与提醒」那组；点进便签页没有页头开关，页底「关于这个插件」三行；「移除…」之后回到插件页、那一行描两秒，托盘、主界面、快捷键页里便签的东西都不见了。
- 3205 新装：引导第一屏下面一组插件默认不勾；不勾直接完成，便签、提醒、状态屏都没添加；插件页里点「便签」那一行进介绍页（能做什么、怎么用、快捷键、关于），点「添加」后换成「已添加」+「打开设置」。
- 3206 设置搜索打「便签」（便签没添加）：落到插件页、便签那一行描一圈；英文界面打 Theme、lock、Youdao、QR、fallback 都搜得到对的行，「语言」那一行显示 Language。
- 3207 截图「快速保存到」选一个文件夹：录一段屏，视频存进同一个文件夹。以前在录制页单独选过录屏文件夹的（升级上来）：录制页「保存到」下面一行「录屏、录音另存在 X」，点「改存到上面」后那一行消失、下一段录屏存进上面那个。
- 3208 通用页：麦克风被系统关掉时「权限 › 同步 › 备份」这组跑到最上面，「权限 ›」写缺 1 项；点进去一行麦克风 + 橙「!」+「打开设置」；最底下一行「从这台电脑移除 Kitty Tools」右边红色「移除…」。
- 3209 导出：页头「导出设置与数据」+「勾选要写进文件的内容。」，没内容的类灰着勾不上；勾「包含翻译服务的密钥」后密码要输两遍、写「密码不会存在任何地方」。
- 3210 「高级…」：背后不变暗，从工具栏底下滑下来、点「完成」滑回去；表单里拨一个开关，表单不重新落下、滚动和焦点留在原处；Tab 走不出表单。
- 3211 侧栏：指上去不铺灰；Tab 一下就从搜索框进到表单（侧栏只停一次），侧栏里用 ↑↓；右沿能拖宽拖窄（180–250）；高对比度下选中那行是系统高亮色。
- 3212 功能关着的页：框和行间线不淡、只有行里的字和控件淡；预览变成灰的再退淡。下拉框、输入框比原来矮一截，开关大小不变。
- 3213 快捷键页：停用名单是一张列表 +「+ −」，每行右边「停哪些」下拉，从「全部快捷键」里能单独取消一个；行上右键「在主界面显示」；「全屏游戏时停用快捷键」单独一组；页脚右边「全部恢复默认」是链接。
- 3214 截图页：圆角是滑块，右边写「8 点 / 直角」；「截图 · 高级」里接换行下面一块对照示例，拨开关时换一份；「都不要」那句是「只在右下角闪一下，照样进历史」。
- 3215 提醒：「+」›「新提醒」进去什么都不改就返回，列表里没有多一条；改了标题再返回，这一条在列表里；时刻能选到 9:03。
- 3216 启动器：脚本命令页把一个 .ps1 从资源管理器拖进虚线框，先给看全文再存；命令和别名表一个框一行列头，右键一行脚本有「在主界面显示 / 在资源管理器中显示 / 编辑 / 移到回收站」；网页搜索每行前面有网站图标。
- 3217 翻译：单词真人发音在朗读速度「慢」时也变慢；百度详情页密钥那一格英文是 Secret Key；「翻译 · 高级」译文字号的预览卡在框里。
- 3218 保持唤醒：「现在」没开时右边是时长下拉（1 小时）+「开始」，开了以后行名变「保持唤醒中」、每分钟刷还剩多久；定时关着时下面几行变灰，全天时「从 / 到」两行藏起来。
- 3219 欢迎引导：是一张和「高级…」一样从顶上滑下来的表单；第三屏注册失败的快捷键那一行下面橙字写原因；把「登录时自动打开」勾掉再「开始使用」，开机启动真的关了。

## 5. 更新日志建议（0.6.0，type 只用 ui；中英）

- ui · 设置：整个设置窗换成和 Mac 版一样的样子：左边一整条侧栏，右边分组的表单，页头带开关，「高级…」是一张表单
  / The Settings window now looks like the Mac version: a full-height sidebar, grouped forms on the right, a switch in each page header, and Advanced… as a sheet
- ui · 设置：功能页页头下面一块实时预览，改设置当场看得到效果，指针停在一项上就一遍遍演给你看；面板位置、截完图放哪、录音来源、便签那叠这些选项换成小图
  / Feature pages show a live preview under the header that updates as you change settings and plays the effect while you hover over an option; options like panel position, after-capture, recording source, and the notes stack are now thumbnails
- ui · 设置：点得进去的行带彩色图标；列表空着时有一只趴在框沿上的猫；换页、点进子页有动画；在快捷键页按下快捷键，对应那一行亮一下
  / Rows that open a page have color icons; empty lists show a cat peeking over the edge; pages fade and slide in; pressing a shortcut highlights its row on the Shortcuts page
- ui · 设置：平滑滚动、App 快捷键、片段的设置页上有一块演示，打开就演给你看怎么用
  / Smooth Scrolling, App Shortcuts, and Snippets settings show a demo of how they work
- ui · 设置：主界面的图标只留彩色 / Home icons are now always in color
- ui · 插件：便签、提醒、状态屏和 Mac 版一样放进「插件」里；从旧版升级上来的照旧开着，新装时在欢迎引导或 设置 › 插件 里添加；每个插件有一页介绍
  / Notes, Reminders, and Status Screen are now plugins, like on the Mac; they stay on when you upgrade, and new installs add them from the welcome screen or Settings › Plugins, where each plugin has an intro page
- ui · 截图：截图和录屏共用一个「保存到」；以前单独给录屏选过文件夹的照旧存在那里，录制页上能一键改成同一个
  / Screenshots and recordings now share one “Save to” folder; if you picked a separate recordings folder before, it keeps working and you can switch it in one click
- ui · 设置：「权限」成了单独一页，缺授权时排到通用页最上面；导出时能单独选要不要带翻译服务的密钥
  / Permissions now have their own page and move to the top of General when something is missing; exporting lets you choose whether to include translation service keys

## 6. `MAC-DIFF.md`「设置窗」要改的

**删掉**（照 mac 改了）：「壳：Windows 11 设置的样子」「窗口标题固定」「从子页回上一层：子页左上角文字链接」「侧栏当前页所在的组收不起来」「选项控件：分段是强调色」
「设置卡连成一块：细线通栏」「推进行和别的卡不连成一块」「『高级』是页面最后一行推进去的子页」「侧栏分组：组标题是一行不选中的小字」「欢迎引导：系统底色、换屏不滑动」
「关于：顶上是品牌粉淡下去的底」；第 9 批那条「功能页『快捷键 ›』」不变。

**留下 / 新加的长期例外**（做不到，写明原因）：

- **标题栏的三个钮、窗口圆角和阴影**：系统画的（DWM），位置在右上角、48 高；mac 的红绿灯在左上角。工具栏「‹ + 页名」在它们左边。
- **侧栏的材质**：mac 是侧栏的毛玻璃（vibrancy），Windows 用 Mica（Win10 没有 Mica 时是纯色）；侧栏的行指上去多一层浅灰（另外加的手感）。
- **开关、下拉框、单选、勾选框、搜索框、ⓘ 的浮层**：WinUI 系统控件，尺寸和样子是系统的（开关 40 × 20、下拉 32 高；mac 的小号开关约 32 × 18、弹出菜单 22 高）。改模板要整份抄系统的 XAML 样式、没编译器验不了，
  这一版只改了自己拼的分段；以后要改：给 ToggleSwitch / ComboBox 各写一份精简的 ControlTemplate（`Styles.xaml`）。
- **「高级…」表单**：WinUI 没有窗口级的 sheet，自己盖一层（背后铺 10% 黑挡点击），没有 mac sheet 从标题栏滑下来的系统动画（用的是 settle 往下落 12）。
- **欢迎引导**：还是 ContentDialog（外框、按钮条的位置是系统的），底色、按钮、换屏照 mac。
- **字体和符号**：Segoe UI Variable / Segoe Fluent Icons（SF 字体和 SF 符号不能用）；推进行色块里的符号是 Segoe 里意思对得上的那个，功能图标照旧是共用的那一套。
- **缩略图里的桌面**：底边一条任务栏（Windows 的桌面），mac 是顶上的菜单栏。
- **实时预览**：照 mac 做了（停在行上一轮轮地演也做了，D7 已推翻，见 §2 第 1 条、§8.11）。长期例外：预览里面板 / 浮窗出现只淡入，不从 0.94 放大到 1，倒数的数淡掉时也不放大到 1.3（Windows 全 App 不做「从小放到大」，`Motion.cs`）；
  「挤压弹开」那块舞台在挤压关着时演的是 Windows 真面板的出场（淡入 0.12 s + 落下 6 走 glide，mac 是 easeOut 0.2 s）；只认指针、键盘焦点落在行上不演（同 mac 的 ponytail）；
  通用 › 顶部胶囊「正在播放」那一行不演（mac 演的是刘海岛页舞台里摆的一座真岛；Windows 通用页没有舞台、顶部胶囊是独立窗口，要做得另加一块舞台、另画胶囊场景）。
- **演示舞台**：三块（平滑滚动、App 快捷键、片段）；触控板手势、启动台捏合和屏幕角、键位映射 Windows 没有这些功能。设置窗在后台时只摆静止帧（同 mac，shell 补的）。
- **有序列表**：提醒、状态、翻译服务、网页搜索四张表已照 mac 连成一个框、下面一条「+ −」（`31bf8ee0`）；Windows 另外留着拖动 + 右键 + 键盘（Enter / Delete / Alt + ↑↓）。
  剪贴板「不记录的应用」、片段「不展开的程序」、平滑滚动的停用名单（三处共用 `BuildExcludedApps`）也换成了列表 +「+ −」（「+」是原来「选择应用…」那个菜单）。
  **还没换的**：快捷键的停用名单（`HotKeyBlock.cs`）、压缩时跳过的扩展名（`ExplorerMenu.cs`）、启动器另加的文件夹（`LauncherApps.cs`）、脚本文件夹（`Scripts.cs`）还是每行一个「移除」+ 下面添加；
  mac 都是列表 +「+ −」（§7 里标着），下一批照同一个 `ListEditBar` 换。
- **开关带出的子行**：只淡入（mac 高度展开），见 §2 第 6 条。
- **§7 里新记的「不跟」**（Windows 自己的行为，照 mac 原句会说错）：快捷键页「全屏游戏时停用快捷键」（Windows 多出来的）；录制 › 高级也有一行「截图、录屏时隐藏桌面图标」（同截图那一行，PLAN-v11 F6）；
  便签库打不开时便签页多一张橙字卡；截图「高级」里窗口阴影、放大镜、保持原色、悬停识别、钉图选字几处 ⓘ 和录音来源的 ⓘ 写的是 Windows 的实际做法；提醒、状态列表的 ⓘ 多一句右键菜单；
  翻译「查词与朗读 ›」行尾的「词典 · 」挂在「大模型按词典回答」上（Windows 没有系统词典）。

### 6.1 两份复查之后要改的（§8；主会话并进 `MAC-DIFF.md`）

**删掉**（照 mac 改了）：第 71 行「从 Ctrl+K 改别名进来滚到那一行、描两秒」；第 75 行「没有把脚本文件拖进来导入」；第 124 行「截图 / 录制的保存位置分开」（换成下面那条）；第 334 行「启动器认出的提醒…」；
第 349 行「全部恢复默认是按钮、灰着」；本节上面「有序列表」那条里「还没换的」快捷键停用名单、压缩时跳过、应用别名都换了（脚本文件夹现在是「其他文件夹」一行，见 §8.6）。
**改写**：第 97 行（「显示按键」已经在页上，显示光标下面）；第 136 行 Win+V 那一行在第一组「快捷键 ›」下面；第 210 行详情页照 mac 分组表单，「新建的直接进列表」只对状态、网页搜索成立，提醒照 mac 第一次改动才存。

另外删掉（shell 照 mac 改了）：「侧栏的行指上去多一层浅灰」「『高级…』背后铺 10% 黑」「欢迎引导还是 ContentDialog」「开关带出的子行只淡入」「缩略图不换行」「预览只变淡不去饱和」「演示舞台退到后面照演」「舞台字截末尾」「小键盘键帽直接换色」；本节上面「开关、下拉框…WinUI 系统控件」那条改成下面的「开关」一条。

**新的长期例外**（一句一条）：
- **开关**：ToggleSwitch 照旧是系统的 40 × 20，紧凑密度不缩它——缩到 mac 小号（约 32 × 18）只能缩放或改模板，点按目标会缩到 Windows 的下限以下（**无障碍**）；下拉框、输入框用 WinUI 的 Compact 密度。
- **表单**（「高级…」、欢迎引导）的滑出 / 收回是自己做的 settle 0.24 s（WinUI 没有窗口级的 sheet）；预览去色是一下子变灰，只有透明度过渡（WinUI 元素没有饱和度属性）；侧栏拖过的宽度不记，重开回 200。
- **保存到**：同一个「保存到」（同 mac）；没选过时截图在「屏幕截图」、录屏录音在「视频 › Screen Recordings」（Windows 系统截图工具本来就分两处）；以前单独选过录屏文件夹的继续生效，录制页多一行「另存在 X」+「改存到上面」（过渡用）。
- **插件**：介绍页没有状态屏的小预览；「要的授权」只有睡眠关蓝牙一项（控制无线电），介绍页不现查；保持唤醒、App 快捷键的添加状态只在 Windows 电脑之间同步，资源管理器右键、睡眠关蓝牙、平滑滚动不同步；资源管理器右键「移除」那一句是 Windows 自己的；侧栏搜索落到插件页只在换页那一下描边。
- **权限子页只有麦克风一行**（截图、粘贴、划词在 Windows 上不要授权）；录制开着、系统不让桌面应用用麦克风时算「缺 1 项」（Windows 没有「还没问过」这一态，替用户定的）。
- **「从这台电脑移除」**是 Windows 独有的一行（便携版也要能干净地拿掉）。
- **强调色「跟随系统」**七块扇形拼（WinUI 没有角向渐变），英文写 System。
- **关于页**没有「已装好，现在重新打开」这一态（Windows 装完直接重开）；「上次没装上的原因」用底部提示说、关于页不记；本机备份没备成的原因只记在这次运行里。
- **导出表单**「设置」「快捷键」写「共 N 项」（Windows 整类写进文件）。
- **全屏游戏时停用快捷键**是 Windows 独有的一组，放在 mac「输密码时加按 ⌃」的位置。
- **名单行的选中**是强调色 20% 的淡底（WinUI ListViewItem 的选中底会被行底盖住）；剪贴板图片占用按 1024 进位（同资源管理器）。
- **截图「都不要」**：右下角一块白 0.4 s 淡出；录屏 / 录音选「都不要」时什么都不出（mac 卡片照飞）。
- **翻译**：没有「查单个词时显示系统词典的释义」那一行（Windows 没有系统词典，它的 ⓘ 也就没有）；服务组 ⓘ 没有「除了系统翻译」（PLAN-v29 T5）；「查词与朗读 ›」行尾的「词典 · 」挂在「大模型按词典回答」上。
- **启动器**：自带命令没有「复制一份到我的脚本」「在资源管理器中显示」（C# 内置命令，没有脚本文件）；脚本图标的橙字只报「找不到」「太大」（不下载网址图标）；浏览器图标按 App Paths 登记的 exe 取；导入时按 Windows 的编码重存（.ps1 带 BOM、CRLF），「选择文件…」只列 .ps1 / .cmd / .bat / .py；「看说明全文」是自绘的展开行；「其他文件夹」写 OneDrive。
- **提醒**：「提醒方式」页脚写 Windows 的实际做法（录屏录音时降成底部提示、不出声；进不去状态屏时退成全屏）；一次性提醒日期下限靠选完夹回（DatePicker 只能限年份）。
- **平滑滚动**的橙字放在页底（Windows 不要授权，没有「权限」组）；**睡眠关蓝牙**权限行名字是「控制无线电」，没找到蓝牙时橙字说一声。
- **压缩时跳过**列表名字从尾巴截断（WinUI 没有截中间），「+」是 Flyout；**保持唤醒**「还剩」从打开页面起每 60 s 刷一次；`keepAwake.now` 搜索词多留了 Windows 原来的几个说法。

## 7. 细节核对表

> **这一节是 `55e5e26b` 时的样子。** 之后两份独立复查逐条判过、改过，结果在 §8：这里「不一样 / 缺」的 90 行 §8 都写了处理；原来标「已补 / 已对」其实没改的几行（片段「关键词」英文、译文字号预览卡、「都不要」那句、新建提醒）已在行里纠正，下面的计数表没跟着重算。

用户：「多注意每一个功能的细节」。照 mac 的每个提交逐行读 diff，把用户看得见的细节（默认值、中英文案、出现条件、按键、空 / 出错状态、提示、撤销、动效曲线和时长、读屏名、设置项、和别的功能的牵连）一条一条列出来，
对到 Windows 的文件:行。五张表是五个只读子代理核的（A–C 按 `f855f9e6` / `31bf8ee0`，D 按 `f855f9e6`，E 按 `36e4b794`），我按表补了三轮（`36e4b794` `2a37e99c` `0a4fe3b4` `5e1f9b18`），
再让两个子代理按 HEAD `5e1f9b18` 把「不一样 / 缺」的行逐行复核一遍、改了状态；之后又补的几个提交（`aa4d4201` `8611b37d` `13812078` `c546a132` `da8df721`）在对应的行里写了提交号。
**「已对」的行没复核，行号是当时的**；「已补」的行号是 `5e1f9b18` 或写着的那个提交的。都没编译、没上机。每张表的说明（核的基准、路径简写）在它自己那一节开头。

状态：已对 = 核的时候就一样；已补 = 这一块补上的；不一样 / 缺 = 还没跟上（后面写差什么）；不跟 = 做不到或 Windows 有自己的理由（写了原因，长期例外在 §6）；不适用 = Windows 没有这个功能；归块 N = 别的块的事。

| 表 | 已对 | 已补 | 不一样 | 缺 | 不跟 | 不适用 | 归块 | 合计 |
|---|---|---|---|---|---|---|---|---|
| 7.1 | 97 | 33 | 6 | 0 | 10 | 5 | 0 | 151 |
| 7.2 | 73 | 20 | 2 | 0 | 3 | 6 | 3 | 107 |
| 7.3 | 81 | 13 | 3 | 0 | 12 | 5 | 0 | 114 |
| 7.4 | 94 | 66 | 31 | 1 | 23 | 7 | 4 | 226 |
| 7.5 | 143 | 60 | 41 | 6 | 35 | 11 | 12 | 308 |
| 合计 | 488 | 192 | 83 | 7 | 83 | 34 | 19 | 906 |

**还没跟上的（不一样 / 缺，共 90 行，下一批）**：

- **插件页结构**：mac 是「已添加」一节在上、没添加的按用途分组，一行 28 色块 + 一句 + 品牌粉「添加」+ ›，点没添加的进介绍页（能做什么、怎么用、要的授权），各插件页底是「关于这个插件」（后台、同步、移除）；Windows 还是一节「全部插件」、行上「添加 / 移除」、没有介绍页（Windows 没有 pluginPoints / pluginHowTo 这些声明，要先在 Core 补）。
- **保持唤醒页**：「现在」那一行（行名随状态、时长下拉 +「开始」）、定时的「从 / 到」两行（全天时藏）、定时关着时下面变灰、「现在的定时」那行字和页脚。
- **名单换「+ −」**：快捷键停用名单、压缩时跳过的扩展名（还有它的小字 / 缩进 / 空列表那句）、启动器的应用别名页（列头、20 图标、页脚、框底色）。
- **同步 / 备份子页的细节**：组标题 ⓘ、没开时那一行的长副标题、出问题时状态和橙字两行都在、「同步的内容」顺序（设置与快捷键排第一）和各类「短副标题 + ⓘ」、其他电脑带「多久之前有改动」、「未加密」的开锁符号；备份合成一组、没备成的原因挂在「已有的备份」下面。
- **启动器子页**：浏览器那一行的浏览器图标、网页搜索每行 24 图标、高级「使用记录」单独一组、脚本命令页（ⓘ、开关关着下面变淡、其他文件夹和读不成的脚本并进同一个框）、命令和别名的表头和筛选一行（mac 整张表一行列头）。
- **速查表**：左栏选中是中性色块滑过去、右边每组白底卡片 + 行间发丝线、「全局」是小胶囊。
- **关于**：图标点一下摇、悬停 3D 倾斜；更新那一行的几种状态（「已跳过新版本 x」+「取消跳过」、「新版本 x 已下载好」、换不了原地时的原因、装好待重开）要先核 Windows 的更新流程有没有这几种。
- **零碎**：截图「都不要」时 mac 右下角闪一下（Windows 什么都不出，行为也不同）、截图圆角是滑块 + 读数、识字接换行的实时对照块、提醒有开关的行尾补 ›、App 快捷键「按住多久」换下拉、蓝牙页两处小样子、快捷键行右键「在主界面显示」（issue #60）、
  剪贴板图片占用写成「普通 X · 留下的 Y」和「立即清空普通历史…」并进隐私框、片段关键词那几行的样子、引导第三屏注册失败的橙字、「开始使用」时取消勾选要关掉登录项；
  预览和舞台的几处动效（拨开关时预览退灰的 settle、面板淡影子、面板高度 / 便签标签宽度 settle、行闪画在行底下且大一圈、舞台换键 0.10 s 过渡、恢复默认后只演变了的那段）。


### 7.1 设置焕新第 1–5b 批（页头、缩略图、第一组、实时预览、动效）


mac 行号按 44d44fe1 时的文件（`git show 44d44fe1:macos/KittyTools/Settings/<文件>`）；Windows 行号按 worktree `windows/` 下的文件。
「W」= `windows/KittyTools/Settings/`。只读核对，没编译、没上机。

状态按 HEAD 5e1f9b18 复核过「不一样 / 缺」的行（已对齐的改成「已补」，Windows 列换成现在的位置）。

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| **页头（A3，13729d9b）** | | | |
| 功能页（剪贴板、片段、启动器、翻译、截图、录制）页头右边一个总开关 | 13729d9b SettingsWindow.swift:982-1006 `PageHeader` + `FeatureSwitch` | W/SettingsWindow.cs:5225-5235 `PageHeader` → `FeatureSwitch` | 已对 |
| 第一组的「启用 X」行去掉，第一行是「快捷键 ›」 | 13729d9b 六个 Tab 删 `FeatureToggle(inPage:)` | W/SettingsWindow.cs:834-844 `AddFeatureToggle` 只加快捷键推进行 | 已对 |
| 页头那一句 = summary ?? page.summary ?? 功能的 blurb | SettingsWindow.swift:996 | W/SettingsWindow.cs:5228-5232 | 已对 |
| 六个功能的 blurb 中文 | Shell/Feature.swift:47-55 | KittyTools/Shell/Feature.cs:128-144（App→应用） | 已对 |
| 页头开关和表单里各行的开关一样大（`.controlSize(.small)`） | GeneralTab.swift:864-879 | W/SettingsWindow.cs:847-855 用同一个 `SettingsUi.Toggle` | 已对 |
| 页头开关读屏名「启用X」/ Enable X | GeneralTab.swift:874 | W/SettingsWindow.cs:849；L10n「启用{0}」→「Enable {0}」 | 已对 |
| 色块 + 标题 + 那一句合成一个读屏元素、开关单独 | SettingsWindow.swift:988-1001 `.accessibilityElement(children: .combine)` | W/SettingsUi.cs:903-940（标题 1 级标题，开关单独） | 已对 |
| 插件页页头没有开关 | 13729d9b `master` 排除插件 | 便签、提醒、状态屏在 Windows 是功能，页头带开关 | 不跟：PLAN-v44 §2-2 |
| 通用、快捷键、关于只有标题 | SettingsWindow.swift:990 | W/SettingsWindow.cs:5227（ForPage 为 null） | 已对 |
| 拨页头开关：整页变灰、预览变灰、通用 › 功能同一个开关跟着变 | HANDTEST 设置焕新 2 | W/SettingsWindow.cs:850-854（Features.Set + BuildPage） | 已对 |
| 拨开关时预览退灰带 settle 过渡 | SettingsPreview.swift:76-84 `.animation(settle, value: isOn)` | W/SettingsPreview.cs:121 建页时直接设 Opacity，整页重建 | 不一样：一下子变，没有过渡（Opacity 直接设） |
| 拨开关后键盘焦点还在开关上（原地变） | GeneralTab.swift:864（同一个 Toggle 不重建） | W/SettingsWindow.cs:859-884 `FeatureSwitch` 重画后在新开关 Loaded 时 `Focus(Programmatic)`（`aa4d4201`） | 已补 |
| 预览退灰：去饱和 + 透明度 `Style.disabledOpacity` 0.35（和表单变灰同一个值） | SettingsPreview.swift:79-83；GeneralTab.swift:895 | W/SettingsPreview.cs:131 `SettingsUi.DisabledOpacity` = 0.35；表单 W/SettingsWindow.cs:923、SettingsUi.cs:20、125 | 已补（去饱和那半是已知例外） |
| 预览退灰时去饱和 | SettingsPreview.swift:81 | 无 | 不跟：PLAN-v44 §2-8 |
| **缩略图选项 ThumbnailRow（A5，13729d9b / db6320c8）** | | | |
| 缩略图 72 × 46，一排间距 6 | ThumbnailRow.swift:22、66 | W/Thumbnails.cs:20-21、31 | 已对 |
| 选中圈 2.5 强调色、隔 1.5 缝、圆角同心（6 / 10） | ThumbnailRow.swift:80-90 | W/Thumbnails.cs:80、86-87 | 已对 |
| 选中名字半粗 + 主色，没选常规 + 次要色，12 号，一行 | ThumbnailRow.swift:92-96 | W/Thumbnails.cs:43-44、91 | 已对 |
| 换选中：新圈淡入（fadeIn 0.12） | ThumbnailRow.swift:89、101 | W/Thumbnails.cs:46-49 | 已对 |
| 换选中：旧圈同样淡出 | ThumbnailRow.swift:86-91（`if selected` + `.transition(.opacity)` + fadeIn） | W/Thumbnails.cs:46 `Motion.Fade(rings[i], …)` 淡入淡出 | 已补 |
| 左边那句随选项换、淡入淡出（`.contentTransition(.opacity)` + fadeIn） | ThumbnailRow.swift:49-52 | W/Thumbnails.cs:55 `SetDescription` 后 `Motion.FadeIn(label)` | 已补 |
| 名字贴上沿、和缩略图上边对齐 | ThumbnailRow.swift:55 | W/SettingsUi.cs:39（top）+ W/Thumbnails.cs:127 | 已对 |
| ⓘ 在缩略图左边、和缩略图上边对齐 | ThumbnailRow.swift:58-61 | W/SettingsUi.cs:82-93 | 已对 |
| 选中圈往外露，最右一张缩略图贴别的行控件右边线 | ThumbnailRow.swift:68 | W/Thumbnails.cs:127 | 已对 |
| 一行放不下（英文、窄窗口）整排换到下一行仍靠右 | ThumbnailRow.swift:27-41 `ViewThatFits` | 不换行 | 不跟：PLAN-v44 §2-7（见文末风险） |
| 缩略图和下面名字的间距：圈留白 4 + 4 = 8 | ThumbnailRow.swift:79、84 | W/Thumbnails.cs:86、101（4 + 4 = 8） | 已补 |
| 按下时整张略暗（0.75），不缩放 | ThumbnailRow.swift:108-114 | W/Thumbnails.cs:116-120 按下 stack.Opacity = 0.75，松开 / 移出还原 | 已补 |
| Tab 进去、空格选 | ThumbnailRow.swift:74-100（Button） | W/Thumbnails.cs:95-104（Button） | 已对 |
| ←→ 换选项 | —（mac 没有） | W/Thumbnails.cs:105-119 | 已对（Windows 加的） |
| 读屏：每张念名字 + 已选中 | ThumbnailRow.swift:102-103 | W/Thumbnails.cs:45、103（ItemStatus） | 已对（§2-9） |
| 读屏：一排的组名 = 行名（念「截完图放哪，角落的缩略图，已选中」） | ThumbnailRow.swift:69-70；HANDTEST 设置焕新 5 | W/Thumbnails.cs:113 按钮名 `T("{0}，{1}", title, names[index])` | 已补 |
| 缩略图名字不截断 | ThumbnailRow.swift:95-96 `.fixedSize()` | W/Thumbnails.cs:91（StackPanel 跟着字宽） | 已对 |
| 画法底：桌面壁纸渐变（浅 天蓝→淡紫，深 藏青→深紫） | GeneralTab.swift:722-725；ThumbnailRow.swift:124-135 | W/Thumbnails.cs:137-167 | 已对 |
| 桌面上的一条：mac 顶上菜单栏 4 高 | ThumbnailRow.swift:131 | 底边任务栏 4 高 | 不跟：PLAN-v44 §6 |
| 白色圆角块（深色 0.86），带淡影子（0.18，r1，y0.5） | ThumbnailRow.swift:139-149 | W/Thumbnails.cs:171-183 影子换成 0.5 细边 | 不一样：细微，Block 仍是 0.5 细边，没有淡影子（Thumbnails.cs Block） |
| 图里不写字 | ThumbnailRow.swift 文件头 | W/Thumbnails.cs 文件头 | 已对 |
| 高对比度：缩略图照旧彩色，选中圈强调色 | — | W/Thumbnails.cs:42 | 已对（PLAN-v44 §3 R235） |
| **截图页（13729d9b / db6320c8 / 44d44fe1）** | | | |
| 截图页预览钉在页头下面、表单在下面滚 | ScreenshotTab.swift:64 | W/SettingsWindow.cs:3289；W/SettingsWindow.Motion.cs:61-72 | 已对 |
| 「截完图放哪」在第一组、「快捷键 ›」下面 | 44d44fe1 ScreenshotTab.swift:104-137 | W/SettingsWindow.cs:3290-3322 | 已对 |
| 「截完图放哪」三张：角落的缩略图 / 挂到晾衣绳上 / 都不要（EN Thumbnail in corner / Hang on Clothesline / Nothing） | ScreenshotTab.swift:110-120；Prefs.swift:1091-1093 | W/SettingsWindow.cs:3315-3316 | 已对 |
| 三张的画法（角落一张 / 绳子 + 两张斜卡 / 角落虚线框） | ThumbnailRow.swift:152-182 | W/Thumbnails.cs:230-261（因任务栏上移 2–3） | 已对 |
| 左边那句：角落「角落留一张缩略图」 | ScreenshotTab.swift:246 | W/SettingsWindow.cs:3328 | 已对 |
| 左边那句：晾衣绳「挂到屏幕顶上的绳子上，最多 8 张」/ Hangs on a line at the top, up to 8 | ScreenshotTab.swift:247 | W/SettingsWindow.cs:3356「挂到屏幕顶上的绳子上，最多 8 张」 | 已补 |
| 左边那句：都不要「只在右下角闪一下，照样进历史」/ Just flashes; still saved to history | ScreenshotTab.swift:248 | W/SettingsWindow.cs:3355「截完不出缩略图，照样进历史」；L10n.Mac.cs:1439 英文「Just flashes; still saved to history」 | 已补（复查纠正：原来标「已补」，中文其实没改；capture `ad573671` 换成 mac 那句，Windows 本来就闪，§8.7） |
| ⓘ：拖出、钉图、存储；晾衣绳怎么叫出来、单击 / 双击 / 拖 / 叉 | ScreenshotTab.swift:112 | W/SettingsWindow.cs:3314（「菜单栏那一条」改成「屏幕最上沿」） | 已对（平台） |
| 选晾衣绳且截图历史关着：橙字一句 + 「去打开」推进历史子页 | ScreenshotTab.swift:122-136 | W/SettingsWindow.cs:3296-3322 | 已对 |
| 这一行跟截图功能变灰 | ScreenshotTab.swift:137 `.gated` | W/SettingsWindow.cs:3290（gate 起点在它前面） | 已对 |
| SettingsIndex `screenshot.placement` 在页上 | SettingsIndex.swift:839-843 | KittyTools.Core/SettingsIndex.cs:356 | 已对 |
| 截图「高级…」：框选时的放大镜三张（放大镜和色值 / 只显示放大镜 / 不显示） | ScreenshotTab.swift:375-381 | W/SettingsWindow.cs:3558-3567 | 已对 |
| 放大镜「不显示」的英文：mac 用显式键 `shot.loupe.off` = Off | Prefs.swift:1113-1115 | W/SettingsWindow.cs:3594 `L10n.Id("shot.loupe.off", "不显示")`；L10nTable.Mac.cs:445 = Off | 已补 |
| 放大镜那句：全部「按 C 拷贝放大镜下的色值」 | ScreenshotTab.swift:671 | W/SettingsWindow.cs:3557 | 已对 |
| 放大镜那句：只放大镜「只放大，不显示色值」/ Magnifies only, no color value | ScreenshotTab.swift:672 | W/SettingsWindow.cs:3591「只放大，不显示色值」；L10nTable.Settings.cs:831 | 已补 |
| 放大镜那句：不显示「框选时只有十字」/ Only the crosshair while selecting | ScreenshotTab.swift:673 | W/SettingsWindow.cs:3591「框选时只有十字」；L10nTable.Settings.cs:832 | 已补 |
| 放大镜 ⓘ | ScreenshotTab.swift:377 | W/SettingsWindow.cs:3559（多「不结束截图」，焕新前就这样） | 已对（Windows 行为） |
| 放大镜三张画法（块 + 十字 + 放大镜 + 色值条） | ThumbnailRow.swift:307-333 | W/Thumbnails.cs:368-389 | 已对 |
| 工具栏位置两张（靠右 / 居中） | ScreenshotTab.swift:383-390 | W/SettingsWindow.cs:3569-3579 | 已对 |
| 工具栏那句：靠右「贴着选区右边，松手处就是 ✓」/ Hugs the right of the selection, ✓ lands where you let go | ScreenshotTab.swift:385 | W/SettingsWindow.cs:3603「贴着选区右边，松手处就是 ✓」；L10nTable.Settings.cs:833 | 已补 |
| 工具栏那句：居中「在选区正下方」 | ScreenshotTab.swift:385 | W/SettingsWindow.cs:3569 | 已对 |
| 工具栏 ⓘ | ScreenshotTab.swift:386 | W/SettingsWindow.cs:3570 | 已对 |
| 工具栏两张画法 | ThumbnailRow.swift:291-305 | W/Thumbnails.cs:351-365 | 已对 |
| SettingsIndex 放大镜、工具栏在「高级」 | SettingsIndex.swift:819-828 | KittyTools.Core/SettingsIndex.cs:371-372 | 已对 |
| **实时预览舞台（A2，13729d9b / db6320c8 / b0283b16）** | | | |
| 舞台 120 高、宽跟着窗口 | SettingsPreview.swift:127、173 | W/SettingsPreview.cs:39、91-101、111 | 已对 |
| 舞台圆角 = card 10 | SettingsPreview.swift:157 | W/SettingsPreview.cs:84 CornerRadius(10) | 已补 |
| 舞台左右 20、页头下 10 | SettingsPreview.swift:130 | W/SettingsWindow.cs:220（Padding 20、Spacing 10） | 已对 |
| 舞台读屏整块藏起来、不接点击 | SettingsPreview.swift:177-178 | W/SettingsPreview.cs:84-86 | 已对 |
| 舞台上的条：mac 顶上 7 高菜单栏 | SettingsPreview.swift:162 | 底边 7 高任务栏 W/SettingsPreview.cs:41、613-619 | 不跟：PLAN-v44 §6 |
| 剪贴板 / 启动器 / 翻译 / 录制页钉预览，便签那叠在 便签 › 屏幕边缘 子页 | ClipboardTab.swift:42；LauncherTab.swift:53；TranslateTab.swift:58；RecordTab.swift:36；NotesTab.swift:167 | W/SettingsWindow.cs:2115、2644、3635；W/SettingsWindow.Translate.cs:69；W/SettingsWindow.Notes.cs:86 | 已对 |
| 便签那叠预览按便签功能退灰 | NotesTab.swift:167（mac 便签是插件，不退灰） | W/SettingsWindow.Notes.cs:86 | 已对（Windows 便签是功能） |
| 面板 / 浮窗位置：屏幕上方正中、指针旁边（画指针）、上次位置 = 左下 + 原处一圈虚线 | PagePreviews.swift:8-27 | W/SettingsPreview.cs:149-165 | 已对 |
| 换面板位置：面板 glide 滑过去 | SettingsPreview.swift:239 | W/SettingsPreview.cs:197-200 | 已对 |
| 指针、虚线框跟着位置淡入淡出 | SettingsPreview.swift:227-237 | W/SettingsPreview.cs:203-215 | 已对 |
| 改透镜 / 图片行 / 链接预览时，没用到的虚线框和指针不出现 | SettingsPreview.swift:227-237（只在有 ghost / cursor 时画） | W/SettingsPreview.cs:219、226 `animate && !contentChanged`：新建的虚线框、指针不淡 | 已补 |
| 剪贴板面板画法：ClipboardPanelSketch 缩一半（搜索线带一枚粉色筛选标签；4 行、关透镜时 5 行；透镜行原地展开成头图 + 两行字 + 一行元信息；图片行 64×20 渐变；底栏条数 ｜ 粘贴 + 粉色键帽 ｜ ⌘K；圆角 12；淡影子） | ClipboardTab.swift:466-584；SettingsPreview.swift:190-200 | W/SettingsPreview.cs:219-263（搜索条 + 选中行 + 透镜两行 + 图片条 + 一行，没有筛选标签、底栏、影子，圆角 8） | 不一样：筛选标签（233）、底栏（349）、行数、圆角 6（284）已补，还差淡影子 |
| 剪贴板面板高度：内容放得下 | ClipboardTab.swift:513（240×146/136 缩一半） | W/SettingsPreview.cs:281-284 高按内容算 | 已补 |
| 剪贴板透镜 / 图片行 / 链接预览改了：面板高度 settle 走过去 | ClipboardTab.swift:519-521 | W/SettingsPreview.cs:183-186 整块换一份淡入 | 不一样：细微，面板高度换一份淡入，不做 settle 走过去 |
| 启动器小面板：搜索条 + 三行（第一行选中，行首色块） | PagePreviews.swift:29-90 | W/SettingsPreview.cs:266-274 | 已对 |
| 小面板 / 浮窗 / 便签带影子（0.22，r6，y3；便签 r5 y2；标签 r1.5） | PagePreviews.swift:60、145、172 | W/SettingsPreview.cs:296-307、572、595 都没有影子 | 不一样：细微，小面板 / 浮窗 / 便签仍没有影子 |
| 翻译小浮窗：两张卡，字跟着「译文字号」变粗 | PagePreviews.swift:47-50、93-104 | W/SettingsPreview.cs:277-293 | 已对 |
| 翻译小浮窗高度 62（100% 字号时正好放下两张卡） | PagePreviews.swift:38 | W/SettingsPreview.cs:315 `50 + 12 * scale`（100% 时 62） | 已补 |
| 「高级…」里改字号，关掉表单后预览跟着变 | HANDTEST 设置焕新 11 | W/SettingsWindow.Sidebar.cs:555（完成 → OpenSubpage 重建页） | 已对 |
| 截完图放哪：三种去处是同一张卡（角落 0.45 / 晾衣绳第三个夹子下 0.4 / 都不要往右 44、淡掉 + 角落虚线框） | b0283b16 SettingsPreview.swift:245-295 | W/SettingsPreview.cs:344-391 | 已对 |
| 晾衣绳：悬链线、两张挂着的卡、三个强调色夹子 | SettingsPreview.swift:302-322 | W/SettingsPreview.cs:414-442 | 已对 |
| 换到晾衣绳：绳子带着卡从顶上落下来、卡飞上去挂好（island） | SettingsPreview.swift:253、271 | W/SettingsPreview.cs:376、379、386-390（绳子从 −40 落 + 淡入） | 已对 |
| 晾衣绳换走：绳子收上去（move top） | SettingsPreview.swift:253 | W/SettingsPreview.cs:440 `Motion.SlideTo(_rope, 0, -40, Retract)` | 已补 |
| 换去处的曲线 island（位置、缩放） | SettingsPreview.swift:271 | W/SettingsPreview.cs:376、631-644 | 已对 |
| 录制：强调色虚线区域（4/3）、中间一块、录制条（红点 0:07 停止） | PagePreviews.swift:178-230 | W/SettingsPreview.cs:446-514 | 已对 |
| 录制：显示光标开关 → 指针出没 | PagePreviews.swift:194-196 | W/SettingsPreview.cs:468-475 | 已对 |
| 录制：按键胶囊，只显示快捷键时只剩组合键 | PagePreviews.swift:208（⌘ C） | W/SettingsPreview.cs:477-500（Ctrl C；Windows 另看「显示按键」开关） | 已对（平台） |
| 录制：倒数数字 | PagePreviews.swift:199-206（停在倒数行上演第 0 步） | W/SettingsPreview.cs（hover `5215ba4f`） | 已补（D7 推翻，hover `5215ba4f`：停在倒数行上演第 0 步；原来改了倒数出来 0.9 s 的替代做法删了） |
| 便签那叠：一列四张标签（样式 / 大小照设置）+ 打开的一张 | PagePreviews.swift:108-175 | W/SettingsPreview.cs:546-609 | 已对 |
| 便签那叠换边：glide 滑过去 | SettingsPreview.swift:212 | W/SettingsPreview.cs:598-602 | 已对 |
| 便签那叠样式 / 大小改了：标签 settle 变宽变窄 | SettingsPreview.swift:171 | W/SettingsPreview.cs:603-606 整块淡入 | 不一样：细微，整块淡入，标签不 settle 变宽变窄 |
| 减弱动态效果：整块淡入淡出换成新样子（不挪不落） | b0283b16 SettingsPreview.swift:167-171 | W/SettingsPreview.cs:125-129 减弱动态效果时 `Motion.FadeIn(_canvas, ReducedFadeSeconds)` | 已补 |
| 停在有演示的行上一轮轮地演（PreviewFocus、`.previews`） | SettingsPreview.swift:31-63 | W/SettingsPreview.cs、SettingsWindow.Motion.cs `PreviewHover` | 已补（hover `5215ba4f`，`PreviewHover` + `SettingsPreview.Hover` / `Leave`） |
| 演着时改了设置先等 0.7 s 看过渡再从头演；离开那一行 settle 滑回静止帧 | b0283b16 SettingsPreview.swift:372-390 | W/SettingsPreview.cs `Run` | 已补（hover `5215ba4f`） |
| 截图页 `.environment(previewFocus)` 挪到舞台和表单外层 | b0283b16 ScreenshotTab.swift:66 | — | 已补（hover `5215ba4f`：Windows 一页一块预览，行直接拿这一页的 `_preview`） |
| 设置窗不在前台时不演 | SettingsPreview.swift:115、135 | W/SettingsPreview.cs `ActiveChanged` | 已补（hover `5215ba4f`：`ActiveChanged`，接 `PeekingCat.Active`） |
| 刘海岛场景（舞台上摆出来的岛） | SettingsPreview.swift `islandStage` | — | 不适用 |
| **面板位置（db6320c8 / 777a276e / 44d44fe1）** | | | |
| 三处共用一行 PanelPositionRow：屏幕上方 / 跟随鼠标 / 上次位置（Top of Screen / Near Pointer / Last Position） | ThumbnailRow.swift:217-245 | W/SettingsWindow.cs:5507-5523 | 已对 |
| 左边那句：每次都在屏幕上方正中 / 出现在指针旁边 / 拖到哪，下次还在哪（英文同 mac） | ThumbnailRow.swift:237-243 | W/SettingsWindow.cs:5510；L10n | 已对 |
| 三张画法（上方一块 / 块 + 指针 / 原处虚线 + 左下一块） | ThumbnailRow.swift:247-265 | W/Thumbnails.cs:264-283 | 已对 |
| 认不出的值按屏幕上方 | ThumbnailRow.swift:229 | W/SettingsWindow.cs:5515 | 已对 |
| 剪贴板 / 启动器 ⓘ「屏幕上方是鼠标所在屏幕的上方正中……」 | ClipboardTab.swift:58；LauncherTab.swift:87 | W/SettingsWindow.cs:5512 | 已对 |
| 翻译 ⓘ「划词、截图翻译、复制即译时出现的位置……」 | TranslateTab.swift:107 | W/SettingsWindow.Translate.cs:73-74 | 已对 |
| 改了当场让页头预览滑过去 | 777a276e / 44d44fe1 | W/SettingsWindow.cs:5520 `RefreshPreview` | 已对 |
| **剪贴板页（777a276e / 44d44fe1）** | | | |
| 第一组：快捷键 › / 面板位置 / 选中时原地展开预览 / 列表里直接显示图片 / 链接显示网页标题和图片 | 44d44fe1 ClipboardTab.swift:51-85 | W/SettingsWindow.cs:2116-2117、2279-2313 | 已对 |
| 这四行跟剪贴板功能变灰 | ClipboardTab.swift:85 | W/SettingsWindow.cs:2116-2117（gate 起点之后） | 已对 |
| 「选中时原地展开预览」没副标题，ⓘ「关掉就是纯列表，一屏多露出几行。」 | ClipboardTab.swift:62-68 | W/SettingsWindow.cs:2284-2291 | 已对 |
| 「列表里直接显示图片」副标题「图片条目显示成一张小图，选中时原地放大」/ Image entries show a small picture that enlarges in place when selected | ClipboardTab.swift:70 | W/SettingsWindow.cs:2311 | 已补 |
| 「列表里直接显示图片」ⓘ「关掉就和别的条目一样，行首一个小方块，一屏多露出几行。」 | ClipboardTab.swift:71 | W/SettingsWindow.cs:2318 | 已补 |
| 「链接显示网页标题和图片」副标题「选中链接时联网读取」+ ⓘ | ClipboardTab.swift:78 | W/SettingsWindow.cs:2300-2313 | 已对 |
| 改这四样当场刷新预览 | — | W/SettingsWindow.cs:2290、2298、2312、5520 | 已对 |
| 「剪贴板 · 高级」只剩面板大小、识字，没有示意图 | 44d44fe1 ClipboardTab.swift:209-224 | W/SettingsWindow.cs:2316-2342 | 已对 |
| 「剪贴板 · 高级」两组标题「面板」「内容」（Panel / Content） | ClipboardTab.swift:210、219 | W/SettingsWindow.cs:2340、2348 `Section(T("面板"))` / `Section(T("内容"))` | 已补 |
| 「高级…」示意钉在表单顶上（777a276e 加、44d44fe1 撤） | 777a276e AdvancedSheet.swift | — | 不适用（mac 最终没有） |
| SettingsIndex：面板位置 / 透镜 / 图片行 / 链接预览在页上，面板大小 / 识字在高级 | SettingsIndex.swift:479-503 | KittyTools.Core/SettingsIndex.cs:304-309 | 已对 |
| 「高级…」的恢复默认不再动挪出去的几项 | HANDTEST 设置焕新 60 | W/SettingsWindow.Sidebar.cs:557（ResetButton 按 Sub = 高级） | 已对 |
| **启动器页（777a276e）** | | | |
| 第一组：快捷键 › + 面板位置；「启动器 · 高级」里没有面板位置 | LauncherTab.swift:82-93、201-212 | W/SettingsWindow.cs:2645-2648、2706-2730 | 已对 |
| SettingsIndex `launcher.panelPosition` 在页上 | SettingsIndex.swift:555-559 | KittyTools.Core/SettingsIndex.cs:328 | 已对 |
| **翻译页（db6320c8 / 44d44fe1）** | | | |
| 第一组：快捷键 › + 浮窗位置（缩略图）；「行为」里没有 | 44d44fe1 TranslateTab.swift:100-112、161-164 | W/SettingsWindow.Translate.cs:71-74、135-149 | 已对 |
| 译文字号留在「高级…」，带一张真卡片跟着变 | TranslateTab.swift（advanced） | W/SettingsWindow.Translate.cs:240-283 | 已补（复查纠正：原来标「已对」，预览卡其实在框外；translate `cf522ca7` 包进 `SettingsUi.Row`，§8.5） |
| SettingsIndex `translate.panelPosition` 在页上 | SettingsIndex.swift:678-682 | KittyTools.Core/SettingsIndex.cs:338 | 已对 |
| `translate.panelPosition` 搜索词「位置,跟随鼠标」 | SettingsIndex.swift:681 | KittyTools.Core/SettingsIndex.cs:338「位置,鼠标,跟随鼠标,屏幕上方」 | 已补 |
| **录制页（db6320c8 / 44d44fe1）** | | | |
| 顺序：快捷键 › ｜ 录屏（清晰度、倒数、光标、显示按键时）｜ 录音（来源）｜ 保存到、麦克风 ｜ 按键 ｜ 高级… | 44d44fe1 RecordTab.swift:45-145 | W/SettingsWindow.cs:3634-3735（录屏里多显示按键、系统声音、麦克风三个 Windows 开关） | 已对 |
| 「显示按键时」从「高级…」挪到显示光标下面，分段 全部按键 / 只显示快捷键 | RecordTab.swift:73-82 | W/SettingsWindow.cs:3682-3689 | 已对 |
| 「保存到」不跟录制变灰，「麦克风」跟着变灰 | RecordTab.swift:98-120 | W/SettingsWindow.cs:3722-3730 | 已对 |
| 「录屏」「录音」组标题是名词（`record.noun.*` = Screen Recording / Audio Recording） | RecordTab.swift:84、95 | W/SettingsWindow.cs:3676、3749、3786、3803 `L10n.Id("record.noun.screen"/"record.noun.audio", …)`；L10nTable.Mac.cs:193-194 | 已补 |
| 清晰度：分段 + 左边那句随选项换（原始「和屏幕一样清楚，文件大一些」/ 标准「标准：文件小一半，小字糊一些」） | db6320c8 RecordTab.swift:53、195-199 | W/SettingsWindow.cs:3680-3690 `SharpnessNote`，换选项时 `SetDescription` | 已补 |
| 编码：分段 + 随选项换的一句（哪里都能放 / 同样的画面小三分之一左右） | RecordTab.swift:162-170、202-206 | — | 不适用（Windows 没有编码选项） |
| 录音来源三张（麦克风 / 系统声音 / 两者），白圆片上的符号 | RecordTab.swift:87-93；ThumbnailRow.swift:267-289 | W/SettingsWindow.cs:3706-3718；W/Thumbnails.cs:319-348 | 已对 |
| 来源那句：麦克风「只录麦克风」，英文 Microphone only | RecordTab.swift:211 | W/SettingsWindow.cs:3751；L10nTable.Settings.cs「Microphone only」 | 已补 |
| 来源那句：系统声音「录电脑里放出来的声音」/ Records the sound your Mac plays | RecordTab.swift:212 | W/SettingsWindow.cs:3751「录电脑里放出来的声音」 | 已补 |
| 来源那句：两者「麦克风和电脑里的声音一起录」/ Records the microphone and your Mac’s sound together | RecordTab.swift:213 | W/SettingsWindow.cs:3751「麦克风和电脑里的声音一起录」 | 已补 |
| 来源 ⓘ | RecordTab.swift:89 | W/SettingsWindow.cs:3710（Windows 的授权、锁屏说法） | 已对（平台） |
| SettingsIndex `record.keysMode`（显示按键时）在页上 | SettingsIndex.swift:896-900 | KittyTools.Core/SettingsIndex.cs:391 | 已对 |
| 「录制 · 高级」只剩帧率、编码、立即开始录音 | RecordTab.swift:151-190 | W/SettingsWindow.cs:3739-3765（帧率、显示点按、隐藏桌面图标、立即开始） | 已对（Windows 独有两行；编码不适用） |
| 「录制 · 高级」两组标题「录屏」「录音」 | RecordTab.swift:173-187 | W/SettingsWindow.cs:3786、3803 两组标题「录屏」「录音」 | 已补 |
| **便签 › 屏幕边缘（db6320c8）** | | | |
| 位置两张（左边在前、默认右边），那句「贴在屏幕左边 / 右边」 | NotesTab.swift:301-308 | W/SettingsWindow.Notes.cs:117-120 | 已对 |
| 「贴在屏幕左边 / 右边」的英文 On the left / right edge of the screen | xcstrings | L10nTable.Settings.cs「On the left / right edge of the screen」；W/SettingsWindow.Notes.cs:124 | 已补 |
| 样式两张（带标题的标签 / 只有色块） | NotesTab.swift:319-328 | W/SettingsWindow.Notes.cs:147-151 | 已对 |
| 样式那句：「每张标签上写着标题」/「只有一排纸色，更省地方」（Each tab shows its title / Just a strip of paper colors, takes less room） | NotesTab.swift:321 | W/SettingsWindow.Notes.cs:154「每张标签上写着标题」/「只有一排纸色，更省地方」 | 已补 |
| 大小三张（小 / 标准 / 大） | NotesTab.swift:330-335 | W/SettingsWindow.Notes.cs:152-155 | 已对 |
| 大小那句随选项换：「标签窄一点，少挡东西」/「标签标准大小」/「标签宽一点，字大一点」 | NotesTab.swift:434-439 | W/SettingsWindow.Notes.cs:159-160 `sizeNotes[index]` 随选项换 | 已补 |
| 那叠缩略图画法（三张纸色，标签 15 / 色块 7，大小 0.8 / 1 / 1.25） | ThumbnailRow.swift:335-377 | W/Thumbnails.cs:392-426 | 已对 |
| 换了位置 / 样式 / 大小，另两行的缩略图跟着变（三行都按当前三项画） | NotesTab.swift:307、327、334 | W/SettingsWindow.Notes.cs:98-103 `SaveDeck` → `RebuildIfShowing("notes", "deck")` | 已补 |
| 三行没有 ⓘ | NotesTab.swift:301-335 | W/SettingsWindow.Notes.cs:117、147、152（null） | 已对 |
| SettingsIndex 三行在 deck 子页 | SettingsIndex.swift:932-948 | KittyTools.Core/SettingsIndex.cs:401-404 | 已对 |
| **曲线（13729d9b B2）** | | | |
| glide 0.26 · 0.10（13729d9b 改成 0，后来 e4adb319 改回 0.10） | Style.swift:104（最终） | KittyTools.Core/MotionCurves.cs:47 | 已对 |
| 71 处手写曲线起名字（数值不变） | 13729d9b Style.swift | — | 不适用（mac 内部；Windows 没有散曲线，PLAN-v44 B2） |
| fadeIn 0.12 | Style.swift:256 | MotionCurves.cs:39 | 已对 |
| **其他** | | | |
| 深色：缩略图、预览面板都是深色的 | HANDTEST 设置焕新 16 | W/Thumbnails.cs:144-179；W/SettingsPreview.cs:303、421-425 | 已对 |
| 剪贴板、录制的「高级…」挂到页外层（截图自检用） | db6320c8 | — | 不适用（mac 截图自检内部） |

**风险（不算缺，已知例外的前提可能不成立）**：PLAN-v44 §2-7 说「一排最多三张、约 260 宽，设置窗最窄时也放得下」，按的是中文名字。英文名字（Thumbnail in corner / Hang on Clothesline、Magnifier and color value、Tabs with Titles）每张会被字撑到 110–150 宽，一排到 330–400；在 480 宽的「截图 · 高级」表单里、或设置窗最窄（700）时，左边那一栏只剩几十像素，行名会一字一行地折。mac 的 HANDTEST 设置焕新第 6 条专门测这个。上机看一眼英文最窄窗口和「截图 · 高级」。

### 7.2 推进行色块、探头猫、动效、删单色图标、曲线、版本胶囊


- mac：`refs/heads/macos`（0.11.0）。提交 `3132626a` `b3b53927` `1bff572c` `501a0c08` `d59f21eb` `1ba650f7` `e4adb319` `aa1fdd21`。
- Windows：worktree `kitty-win-v38-settings/windows/`，分支 `claude/win-v38-settings`。**注意 HEAD 已是 `31bf8ee0`**（比交代的 `f855f9e6` 多一个「有序列表连成一个框，下面是 mac 的「+ −」条」），按工作区现状核。
- 路径简写：mac 的 `Settings/…` = `macos/KittyTools/Settings/…`，`Shell/…` = `macos/KittyTools/Shell/…`；Windows 的 `Settings/…` `Shell/…` = `windows/KittyTools/…`，`Core/…` = `windows/KittyTools.Core/…`。
- 已知例外（PLAN-v44 §2 / §6）算「不跟」；Segoe 码点意思对得上算「已对」（码点能不能画出来 PLAN §3 R233⑤ 已列待上机核）。

#### 3132626a 推进行色块（A4）

状态按 HEAD 5e1f9b18 复核过「不一样 / 缺」的行（已对齐的改成「已补」，Windows 列换成现在的位置）。

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 推进行一律带行首色块，24 pt | 3132626a / Settings/ScriptsSection.swift:318-320 `KindTile(size: 24)` | Settings/SettingsWindow.LauncherCommands.cs:76-77 `leading: PushTile(...)`；Settings/SettingsWindow.Subpages.cs:106 `KindTile.Create(family, glyph, 24)` | 已对 |
| 色块和名字的间距 | ScriptsSection.swift:318 `HStack(spacing: 10)` | Settings/SettingsUi.cs:824 推进行 `grid.ColumnSpacing = 10` | 已补 |
| 名字 + 一句小字（小字 11 pt subheadline、次要色，上下间距 1） | ScriptsSection.swift:321-328 | Settings/SettingsUi.cs:39、58-66（Label 12、间距 2） | 不跟：Windows 字整体大一号（PLAN-v44 §2 第 3 条的说法） |
| 行尾：状态（次要字 / 问题橙字）、键帽、›（chevron.forward，三级字色） | ScriptsSection.swift:303-315 | Settings/SettingsUi.cs:741-759（E76C、TertiaryText、Caution） | 已对 |
| 读屏：名字 = 标题（带「新」）、值 = 状态、提示「打开「X」」；色块不读 | ScriptsSection.swift:320、336-337 | Settings/SettingsUi.cs:772-778 | 已对 |
| 读屏：只有键帽的那行（功能页「快捷键 ›」）值读键 | ScriptsSection.swift:336 `accessibilityValue(value ?? keys)` | Settings/SettingsWindow.cs:851 `SetItemStatus(row, shortcut)` | 已补 |
| 名字后挂「新」 | ScriptsSection.swift:322-325 | Settings/SettingsWindow.LauncherCommands.cs:74-77 | 已对 |
| 通用 › 功能：square.grid.2x2.fill / general（灰） | 3132626a GeneralTab.swift:151-152 | Settings/SettingsWindow.Subpages.cs:88 `E80A`（网格）/ general；调用 Settings/SettingsWindow.cs:1032 | 已对 |
| 通用 › 插件：puzzlepiece.extension.fill / general | GeneralTab.swift:162-163 | Settings/SettingsWindow.cs:1036-1037 `("general", "")`（拼图） | 已对 |
| 通用 › 菜单栏：menubar.rectangle / search（靛） | SettingsSubpage.swift:69、90 | Windows 是「主界面 ›」：Settings/SettingsWindow.Subpages.cs:91 `Home E80F` / search；Settings/SettingsWindow.Home.cs:22-24 | 已对（Windows 的子页是主界面） |
| 通用 › 权限：hand.raised.fill / clipboard（蓝） | SettingsSubpage.swift:66、87 | —（Windows 没有权限子页，PLAN-v28 §5） | 不适用 |
| 通用 › 同步：arrow.triangle.2.circlepath / url（青） | SettingsSubpage.swift:67、88 | Settings/SettingsWindow.Subpages.cs:89 `Glyphs.Update E895`（Sync）/ url；Settings/SettingsWindow.cs:1117 | 已对 |
| 通用 › 备份与导出导入：clock.arrow.circlepath / translate（绿） | SettingsSubpage.swift:68、89 | Settings/SettingsWindow.Subpages.cs:90 `Glyphs.History E81C` / translate；Settings/SettingsWindow.cs:1118 | 已对 |
| 功能子页底下一组「插件 ›」：puzzlepiece / general，小字「便签、提醒、刘海岛这些在「插件」里添加」/ "Add Notes, Reminders, the Notch, and more in Plugins" | 3132626a FeaturesPage.swift:25-32 | Settings/SettingsWindow.cs:1099 `PushRow(T("插件"), …)`，色块 general / \uEA86 | 已补 |
| 插件页底下「功能 ›」：square.grid.2x2.fill / general，小字「剪贴板、启动器、翻译、截图、录制的开关」；点了去 通用 › 功能 | 3132626a PluginsPage.swift:100-106 | Settings/SettingsWindow.KeepAwake.cs:250 `PushRow(T("功能"), …)` → `OpenFeaturesPage(true)` | 已补 |
| 插件页底下「脚本命令 ›」：terminal.fill / command（紫），小字「想自己写个小命令，在启动器里跑」；点了去启动器页 | 3132626a PluginsPage.swift:107-112 | Settings/SettingsWindow.KeepAwake.cs:252 `PushRow(T("脚本命令"), …)` → `OpenLauncherSubpage("scripts")` | 已补 |
| 功能页「快捷键 ›」：kitty.hotkeys / keyboard（橙）+ 行尾键帽 | 3132626a HotkeysTab.swift:150-155 | Settings/SettingsWindow.cs:837-843 `PushTile(FamilyForPage("hotkeys") = shortcut, FeatureIcons.Hotkeys)` | 已对 |
| 启动器 › 应用别名：app.badge / command | LauncherTab.swift:144-145 | Windows 叫「应用」：Settings/SettingsWindow.Subpages.cs:95 `Glyphs.App E71D` / launcher（紫）；Settings/SettingsWindow.cs:2693 | 已对 |
| 启动器 › 网页搜索与快捷链接：magnifyingglass / search | LauncherTab.swift:152-153 | Settings/SettingsWindow.Subpages.cs:96 `Glyphs.Search` / search；Settings/SettingsWindow.cs:2695 | 已对 |
| 启动器 › 脚本命令：terminal.fill / command（SettingsSubpage.launcherScripts） | SettingsSubpage.swift:74；LauncherTab.swift:162 | Settings/SettingsWindow.Subpages.cs:97 `Glyphs.CommandPrompt E756` / launcher；Settings/SettingsWindow.Scripts.cs:52 | 已对 |
| 脚本命令 › 怎么写脚本：book.fill / command | 3132626a ScriptsSection.swift:69-72 | Settings/SettingsWindow.Subpages.cs:98 `E736`（阅读视图，书）/ launcher；Settings/SettingsWindow.Scripts.cs:119 | 已对 |
| 启动器 › 命令和别名：command（⌘）/ command | 3132626a ScriptsSection.swift:425-428 | Settings/SettingsWindow.Subpages.cs:99 `Glyphs.Keyboard E765` / launcher；Settings/SettingsWindow.LauncherCommands.cs:58 | 已对（⌘ 符号 Windows 没有，换键盘） |
| 截图 › 截图历史：photo.on.rectangle.angled / 截图页色（粉） | SettingsSubpage.swift:71、98 | Settings/SettingsWindow.Subpages.cs:92 `FeatureIcons.ScreenshotHistory` / capture；Settings/SettingsWindow.cs:3392 | 已对 |
| 翻译 › 查词：character.book.closed.fill / translate | SettingsSubpage.swift:72 | Settings/SettingsWindow.Subpages.cs:93 `E82D`（词典）/ translate；Settings/SettingsWindow.Translate.cs:141 | 已对 |
| 翻译 › 翻译历史：clock.fill / translate | SettingsSubpage.swift:73 | Settings/SettingsWindow.Subpages.cs:94 `Glyphs.Clock E823` / translate；Settings/SettingsWindow.Translate.cs:143 | 已对 |
| 便签 › 屏幕边缘：sidebar.right / notes（黄，符号黑 85%） | SettingsSubpage.swift:75 | Settings/SettingsWindow.Subpages.cs:100 `E90D`（停靠右侧）/ notes；Shell/Ui/KindTile.cs:28-30 | 已对 |
| 访达右键 › 压缩时跳过：doc.zipper / finderMenu | 3132626a FinderMenuTab.swift:163-164 | Windows 资源管理器右键：Settings/SettingsWindow.Subpages.cs:101 `F012`（压缩文件夹）/ finderMenu；Settings/SettingsWindow.ExplorerMenu.cs:66 | 已对（Windows 有对应的子页） |
| 启动台 › 隐藏的 App：eye.slash.fill / launchpad | 3132626a LaunchpadTab.swift:151-152 | — | 不适用 |
| 刘海岛六个子页：bolt.fill/keyboard、music.note/screenshot、calendar/reminders、speaker.wave.2.fill/general、moon.fill/search、bell.badge.fill/command | SettingsSubpage.swift:76-81、92-97 | — | 不适用 |
| 子页页头（SubpageForm）换成子页自己的色块 40（同步、备份、菜单栏、截图历史、查词、翻译历史、屏幕边缘、压缩时跳过） | 3132626a SettingsSubpage.swift:128 `KindTile(symbol: subpage.symbol, color: subpage.color, size: 40)` | Settings/SettingsWindow.Subpages.cs:59-70 `AddSubpageHeader` 取 `SubpageLook`；调用 SettingsWindow.cs:1244、1253、3411，Home.cs:33，Translate.cs:158、196，Notes.cs:83，ExplorerMenu.cs:114 | 已对 |
| 子页页头：功能 = square.grid.2x2.fill / general（和推进行同一个） | FeaturesPage.swift:16-17 | Settings/SettingsWindow.cs:1078 `AddSubpageTitle(…, "general", "features")` → SettingsWindow.Subpages.cs:89 \uE80A | 已补 |
| 子页页头：脚本命令 = terminal.fill / command | LauncherTab.swift:196-198（SubpageForm .launcherScripts） | Settings/SettingsWindow.Scripts.cs:88 `AddSubpageTitle(…, "launcher", "scripts")` → Subpages.cs:98 CommandPrompt | 已补 |
| 子页页头：怎么写脚本 = terminal.fill / command | Settings/ScriptGuide.swift:46-48 | Settings/SettingsWindow.Scripts.cs:190 `AddSubpageTitle(…, "script-guide")` → Subpages.cs:99 | 已补 |
| 子页页头：命令和别名 = command / command（紫） | Settings/LauncherCommandsSection.swift:287-288 | Settings/SettingsWindow.LauncherCommands.cs:167 `AddSubpageTitle(…, "commands")` → Subpages.cs:100 | 已补 |
| 子页页头：应用别名 = app.badge / command | Settings/AppAliasesPage.swift:29-30 | Settings/SettingsWindow.LauncherApps.cs:47 `AddSubpageTitle(…, "apps")` → Subpages.cs:96 | 已补 |
| 子页页头：网页搜索与快捷链接 = globe / search（靛） | 3132626a WebSearchPage.swift:26-31 | Settings/SettingsWindow.cs:2537 `AddSubpageTitle(…, "web")` → Subpages.cs:97 search | 已补 |

#### 3132626a + b3b53927 + 1bff572c 空列表和探头猫（A6，以 b3b53927 最终的为准）

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 猫只出现在三处：提醒 / 网页搜索列表整个空着、引导最后一屏；关于页不放 | b3b53927 Illustration.swift:1-3 | Settings/SettingsWindow.Reminders.cs:71-83；Settings/SettingsWindow.cs:2588-2595；Settings/SettingsWindow.Onboarding.cs:337-351 | 已对 |
| 整幅插图 KittyEmpty / Stretch / Peek、带粉色圆底（1bff572c）作废，换成 9 层分层图 | b3b53927 删三张 PDF、加 KittyPeek* 9 张；1bff572c 的圆底被推翻 | Settings/PeekingCat.cs:4-5、353-359；Resources/PeekCat/*.png（9 张 336 × 252）；tools/peek-cat.swift:1-15；KittyTools.csproj:89-91 | 已对 |
| 画布 664 × 498、框沿在 460；高 = 宽 × 498/664，框沿 = 宽 × 460/664 | Illustration.swift:26-30 | Settings/PeekingCat.cs:35-37、125-128 | 已对 |
| 图层叠法：头组（深色亮边、左耳、右耳、头、眼睛）+ 爪子组（深色亮边、爪子），爪子在上 | Illustration.swift:51-54、85-93、160-164 | Settings/PeekingCat.cs:81-104 | 已对 |
| 深色外观多一圈亮边（RimHead / RimPaws），换外观跟着换 | Illustration.swift:88、162 | Settings/PeekingCat.cs:109、118、341-347 | 已对 |
| 头在框沿后面：只裁框沿以下，裁剪框宽 1.4 倍、往上多留一整个高（耳尖不裁） | Illustration.swift:109-113 | Settings/PeekingCat.cs:97-99 | 已对 |
| 空列表的猫宽 84，挂在组标题上，趴在分组框上沿（组标题底到框沿 10） | b3b53927 Illustration.swift:282-299 | Settings/SettingsUi.cs:831、884-892（居中、框 Margin 顶 = 框沿高） | 已对（位置等效） |
| 探头：出现晚 0.12 s，头从框沿下（位移 = 整高）冒上来，catRise spring(0.5, 0.22) | Illustration.swift:173-181；Style.swift:302 | Settings/PeekingCat.cs:44、200-211 | 已对 |
| 爪子：再晚 0.17 s（共 0.29 s）catGrip spring(0.3, 0.18)，从低 18、竖向压到 0.85（底边不动）、透明 → 不透明 | Illustration.swift:160-168、182-183；Style.swift:303 | Settings/PeekingCat.cs:45、197、213-222（透明度用 0.12 s 淡入，不是弹簧） | 已对 |
| 探头完再晚 0.12 s（共 0.41 s）抖一下耳朵 | Illustration.swift:184-185 | Settings/PeekingCat.cs:223 `Twitch(410)` | 已对 |
| 眨眼：闭到 0.08 用 0.06 s、停 0.04 s、睁 0.12 s；按眼睛中线 (512, 505) 缩放 | Illustration.swift:144-153、215 | Settings/PeekingCat.cs:194、245-264 | 已对 |
| 眨眼间隔 2.8–5.5 s 随机；两成连眨（隔 0.26 s）、两成半顺带抖耳 | Illustration.swift:61-76 | Settings/PeekingCat.cs:284-323 | 已对 |
| 开心（眯眼）时不眨，四成概率只抖耳 | Illustration.swift:66-69 | Settings/PeekingCat.cs:288-295 | 已对 |
| 抖耳：左耳 0 → 11° (0.07) → −5° (0.19) → 0 (0.41)；右耳晚 0.04 s、方向相反；耳根 (400, 380) / (624, 380) | Illustration.swift:117-130、220-221 | Settings/PeekingCat.cs:190-191、266-276 | 已对 |
| 跟着看：指针在框里时瞳孔横 12、竖 8（画布单位），track 弹簧；头慢半拍横移 6、绕脖子 (512, 630) 转 2°，catLook spring(0.6, 0)；出框回正 | Illustration.swift:86-97、138-142、213；Style.swift:304 | Settings/PeekingCat.cs:44-47、143-169、187-189 | 已对 |
| 指针换算：dx = (x − 宽/2)/(宽/2)，dy = (y + 30)/高，夹在 −1…1；只看框里那一块 | b3b53927 Illustration.swift:256-267 | Settings/SettingsUi.cs:871-879 | 已对 |
| 点一下：头缩下去 30（snap），0.11 s 后 catRise 弹回、抖耳，再 0.14 s 眨一下 | Illustration.swift:190-200、217 | Settings/PeekingCat.cs:226-243 | 已对 |
| 点头（引导里每打上一个勾）：绕脖子 7° (0.14) → −2.5° (0.32) → 0 (0.58)，耳朵跟着抖 | Illustration.swift:78、98-107 | Settings/PeekingCat.cs:130-141；Settings/SettingsWindow.Onboarding.cs:115-122 | 已对 |
| 减弱动态效果：全不动，直接趴好 | Illustration.swift:48、173-178 | Settings/PeekingCat.cs:133、146、203、229、269、316 | 已对 |
| 窗口不在前台（appearsActive，截图自检也是）：静止、不探头、不眨眼、不跟指针、点了不动 | Illustration.swift:33、48、86、174、191 | Settings/PeekingCat.cs:128 `Animates` = 非减弱 && `Active`；SettingsWindow.cs:309 `Active = _active && IsVisible && 没锁屏` | 已补 |
| 看不见时停眨眼：面板收起 / 被挡住（WindowVisibility，1bff572c）、锁屏 / 熄屏（ScreenWake，501a0c08） | Illustration.swift:58、61-62；Shell/WindowVisibility.swift；Shell/ScreenWake.swift | Settings/PeekingCat.cs:294-296 `BlinkTick` 只在 `Animates` 时眨；SettingsWindow.cs:309 看窗口显示、锁屏 | 已补 |
| 整块点得到、读屏不读 | Illustration.swift:56、79 | Settings/PeekingCat.cs:105-107 | 已对 |
| 空列表：标题 14 半粗 + 一句 12 次要色居中 + 下面按钮（间距 6 + 上边距 6） | Illustration.swift:234-245 | Settings/SettingsUi.cs:835-855 | 已对 |
| 空列表：顶上让出爪子那一截（pawDepth + 4）、底 14 | Illustration.swift:248-249 | Settings/SettingsUi.cs:835 `Padding(16, paws + 6, 16, 14)` | 已对（差 2） |
| 提醒：标题「还没有提醒」/ "No Reminders Yet"，一句「定个时间，到点在屏幕上提醒你」/ "Pick a time and get a reminder on screen" | 3132626a RemindersTab.swift:69 | Settings/SettingsWindow.Reminders.cs:83；Core/L10n/L10nTable.Settings.cs:810-811 | 已对 |
| 提醒：两颗淡粉按钮「新建提醒」/ "New Reminder"、「恢复示例提醒」/ "Restore Sample Reminders"，并排间距 8；新建 = 推进新的那条的详情 | 3132626a RemindersTab.swift:69-78 | Settings/SettingsWindow.Reminders.cs:74-82；Settings/SettingsUi.cs:846；L10nTable.Mac.cs:2910、2365 | 已补（复查纠正：Windows 原来先存再推，notes `3e96ecc9` 改成推一条没存的，§8.8） |
| 提醒空着时「+ −」藏起来；组标题（带 ⓘ）照旧、猫挂在它上面 | RemindersTab.swift:79-88 | Settings/SettingsWindow.Reminders.cs:69-70、110-113 | 已对 |
| 网页搜索：标题「还没有网页搜索」/ "No Web Searches Yet"，一句「加一个网址，在启动器里输关键词就能直接搜」/ "Add a URL, then type its keyword in the Launcher to search" | 3132626a WebSearchPage.swift:36-37 | Settings/SettingsWindow.cs:2595；L10nTable.Settings.cs:812-813 | 已对 |
| 网页搜索：一颗淡粉按钮「添加…」/ "Add…"，点开是原来的添加菜单（还没加的预置 + 自定义）；「+ −」藏起来 | WebSearchPage.swift:39-49、145-170 | Settings/SettingsWindow.cs:2591-2601；L10nTable.Mac.cs:3547 | 已对 |
| 网页搜索页头那一句：空着「还没有」/ "None yet"（原来「还没有，点下面的 + 添加」），不空写摘要 | 3132626a WebSearchPage.swift:28 | Settings/SettingsWindow.cs:2537 空着「还没有」，不空 `WebSearch.Summary` | 已补 |
| 网页搜索空着时「有本地结果时也显示兜底搜索」在同一个框里（空状态下面） | WebSearchPage.swift:34-52（同一个 Section） | Settings/SettingsWindow.cs:2603 另起一个框 | 不一样（轻微）：兜底搜索仍是另起的一个框（SettingsWindow.cs:2627 `AddToggle`） |
| 网页搜索没有组标题：为挂猫加一个 1 pt 的组标题让出位置 | b3b53927 WebSearchPage.swift:54-55 | Settings/SettingsWindow.cs:2594 `Border { Height = 28 }` | 已对 |
| 淡粉按钮：强调色 14% 底、按下 24%、brandInk 字、13 pt **medium**、左右 14、最矮 26、圆角 6、禁用 0.35 | 3132626a Illustration.swift（最终 :303-320） | Settings/SettingsUi.cs:871-880 `TintButton`：字重 Medium、最矮 26 | 已补 |
| 引导最后一屏：原来「伸懒腰」整幅图 56 / 96（3132626a）作废，换成趴在快捷键卡片右上角的猫 | b3b53927 OnboardingView.swift:440、459-468 | Settings/SettingsWindow.Onboarding.cs:337-351 | 已对 |
| 引导的猫：宽 64、眯眼（happy）、右边距 18、每打上一个勾点一下头 | OnboardingView.swift:440、465-467 | Settings/SettingsWindow.Onboarding.cs:340-346、115-122 | 已对 |
| 引导的猫不占位置：画在卡片外、标题右边的空处，卡片离标题仍是 18 | OnboardingView.swift:461-469（overlay + offset −edge、`.padding(.top, 18)`） | Settings/SettingsWindow.Onboarding.cs:362 stage `Margin` 顶 = 4 − `PeekingCat.EdgeFor`，猫叠进标题右边 | 已补 |
| 一行都列不出时没有猫、换成「都准备好了」 | OnboardingView.swift:452-458 | Settings/SettingsWindow.Onboarding.cs:367-370 只剩一个 `else` | 已补 |
| 关于页：3132626a 换成探头猫，b3b53927 换回 App 图标 128 | b3b53927 AboutTab.swift:87 | Settings/SettingsWindow.cs:4437-4441 `AppIconImage(128)` | 已对 |
| 关于页图标读屏「Kitty Tools 图标」/ "Kitty Tools icon"、是图片 | AboutTab.swift（BrandIcon）:429-432 | Settings/SettingsWindow.cs:4439-4440；L10nTable.Mac.cs:61 | 已对 |
| 1bff572c 其余（翻译浮窗、启动器、主界面格子 ↔ 端口页交叉淡变、录制条、钉图、便签 / 剪贴板空状态、长截图、提醒边框、状态屏计时、WindowVisibility 给面板扫光用） | 1bff572c Clipboard/ Launcher/ Notes/ Screenshot/ Translate/ Shell/HomePanel.swift 等 | — | 不归块 6 |

#### 3132626a 设置里的动效（A7）

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 换页（侧栏换一行）：整页淡入 0.12 s easeOut，不位移；侧栏选中瞬时 | 3132626a SettingsMotion.swift:13；SettingsWindow.swift:761-762 `.fadesIn().id(navigation.page)` | Settings/SettingsWindow.Motion.cs:34-38 `Motion.FadeIn(_pinned/_scroll, 0.12)` | 已对 |
| 推进子页 / 详情：从右边 12 滑进来、同时淡入，settle (0.24, 0)；11 处 navigationDestination | SettingsMotion.swift:16-18；GeneralTab:97、FinderMenu:99、Launcher:69、Notes:68、Plugins:134、Reminders:40、Screenshot:73、Translate:69、StatusScreen、Island、Launchpad | Settings/SettingsWindow.Motion.cs:39-43、51-55 `Motion.Entrance(Settle, rise 0, slide 12)`；Shell/Motion.cs:63-80 | 已对（透明度走 0.12 s 淡入，mac 是同一条弹簧，看不出） |
| 从插件页进已添加插件的设置页：mac 是换页（navigation.page 变）→ 只淡入 | SettingsWindow.swift:761-762（插件页 sidebarPage 是「插件」，但 id 跟 navigation.page） | Settings/SettingsWindow.Motion.cs:32 `Arrive` 用 `_currentPage`；`RouteDepth` 不再算插件页 | 已补 |
| 返回上一层瞬时 | SettingsMotion.swift:3 | Settings/SettingsWindow.Motion.cs:39（只在变深时动） | 已对 |
| 窗口不在前台（含截图自检）：不淡不滑，就是停稳的样子 | SettingsMotion.swift:7、27、29-35 | Settings/SettingsWindow.Motion.cs:32 `_active && AppWindow.IsVisible` | 已对 |
| 减弱动态效果：淡入照旧、滑入去掉位移 | SettingsMotion.swift:6、32 | Shell/Motion.cs:66-73（Reduced 时只淡入） | 已对 |
| 开关带出的子行展开 0.24 s（settle）：截图「保留截图历史」 | 3132626a ScreenshotTab.swift:277 `$keepsHistory.revealsRows` | Settings/SettingsWindow.cs:3416-3427 `Reveal(daysCard, sizeCard)`（只淡入） | 不跟：PLAN-v44 §2 第 6 条（只淡入） |
| 子行展开：「存成 JPG」「每天自动备份」「打关键词展开片段」「只在合上盖子时关」 | ScreenshotTab.swift:323、SettingsTransfer.swift:122、SnippetExpandSection.swift:64、BluetoothSnoozeTab.swift:31 | 整页重建，不动画 | 不跟：PLAN-v44 §2 第 6 条（别的开关整页重建） |
| 子行展开：访达 ⌘X / ⌘V、刘海岛音量亮度、专注模式 | FinderMenuTab.swift:333、IslandPages.swift:435、496 | — | 不适用 |
| 快捷键页：按下哪个全局快捷键，那一行亮一下（只认 .global） | 3132626a HotkeysTab.swift:170、181-194（看 fireCount / lastFired） | Settings/SettingsWindow.Motion.cs:121-133（`HotKeys.Pressed`，只在快捷键页）；Settings/SettingsWindow.cs:309 | 已对 |
| 亮多久：一下子亮起、停一拍（40 ms）后 1.2 s 淡掉 | HotkeysTab.swift:188-194；Style.swift:283 `rowFlash = easeOut(1.2)` | Settings/SettingsWindow.Motion.cs:163-166（1.2 s） | 已对 |
| 亮的样子：强调色 **16%**、画在行**底下**（字不被盖）、比行四周大 6、圆角 6；曲线 **easeOut** | HotkeysTab.swift:181-186 | Settings/SettingsWindow.Motion.cs:151-165：22%（56/255）、`SetElementChildVisual` 盖在行上面、和行一样大、圆角跟行、曲线 (0.3,0)-(0.7,1) | 不一样：16%（Motion.cs:153）和 easeOut（168）已补，层次还差：仍是 `SetElementChildVisual` 盖在行上面、和行一样大 |
| 刘海岛 / 启动台页里的快捷键行也会亮 | IslandTab.swift:124、LaunchpadTab.swift:103 | — | 不适用 |

#### 501a0c08 / 1ba650f7 / e4adb319 曲线

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 第 8 条曲线 track = interactiveSpring ≈ (0.15, 0.14)，减弱动态效果时不动；设置里只有猫的瞳孔用 | 501a0c08 Style.swift:78、100、121、125 | Settings/PeekingCat.cs:47、163-168 | 已对 |
| glide 0.26 · 0.10（B2 改 0、e4adb319 改回 0.10）：设置预览的面板滑动、指针用它 | e4adb319 Style.swift:102-104 | Core/MotionCurves.cs:47 `(0.26, 0.10)` | 已对 |
| settle 0.24 · 0（推进子页、子行展开） | Style.swift:105 | Core/MotionCurves.cs:48 | 已对 |
| Curve.fadeIn 0.12 easeOut、Curve.rowFlash 1.2 easeOut、catRise / catGrip / catLook 起名字 | 3132626a / b3b53927 Style.swift:265、283、302-304 | Core/MotionCurves.cs:39；Settings/PeekingCat.cs:43-47；Settings/SettingsWindow.Motion.cs:166 | 已对 |
| ScreenWake：锁屏 / 熄屏 / 切走用户时停常驻动画（设置里是猫的眨眼） | 501a0c08 Shell/ScreenWake.swift；AppDelegate+Lifecycle.swift:56-57 | 同上：Settings/PeekingCat.cs:128 `Animates`；SettingsWindow.cs:309 `SessionLock.IsLocked()` | 已补 |
| 501a0c08 其余：岛长开 islandGrow、面板变高变矮弹簧、NSWindow.animateFrame、CALayer.addSpring、Style.Beat、程序坞 / 便签 / 截图卡片 | 501a0c08 Shell/Island*、OverlayPanel、Screenshot/*、DockPreview、Notes | — | 不归块 6 |
| 1ba650f7：便签飞进那叠 noteFlyFade / noteFlyPaper、Beat.checkDraw / pillSwell、截图飞行卡片 flyShrink | 1ba650f7 Notes/NoteFly.swift、NoteDeckPill.swift、NoteTaskPop.swift、Screenshot/FlyCard.swift | — | 不归块 6 |

#### d59f21eb 删单色图标

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 通用 › 菜单栏 删「图标样式」（单色剪影 / 彩色，旁边一张实时小图）；菜单栏图标一律彩色 ColorIcon16 | d59f21eb MenuBarPage.swift（删 :158-181）；Shell/StatusItem.swift | —（托盘图标，Windows 没有这一行） | 不适用 |
| 删「主界面的图标」分段（单色 / 彩色）/ "Home icons"；主界面只剩「按功能分组」 | d59f21eb MenuBarPage.swift（删 :68-76）；最终 :65-66 | Settings/SettingsWindow.Home.cs:4、35-41（只有「按功能分组」） | 已对 |
| 搜索项删掉：「图标样式」（彩色,单色 / Colorful,Monochrome）、「主界面的图标」（主界面,彩色,单色,颜色 / Home,Color,Monochrome,Icons） | d59f21eb SettingsIndex.swift（删 :340-349） | Core/SettingsIndex.cs:287（那一行删了，注释写明） | 已对 |
| 通用页搜索词去掉「彩色、单色」/ "Colorful,Monochrome" | d59f21eb SettingsWindow.swift:227 | Settings/SettingsWindow.cs:116-124（通用页的词里没有） | 已对 |
| 主界面格子一律家族色色块（KindTile 删单色画法） | d59f21eb Shell/HomePanel.swift:780-781；Style.swift KindTile | Shell/HomePanel.cs:452-454；Shell/Ui/KindTile.cs:24-31 | 已对 |
| 删掉的 6 条词条（主界面的图标、单色、图标样式、彩色、两条 search.*） | d59f21eb Localizable.xcstrings | Core/L10n/L10nTable.Mac.cs:256、258、841、1336、1633、2311 还在（生成的表，界面上没人用） | 已对（用户看不到；下次跑 l10n-mac.py 会清掉） |
| 偏好键 statusItemStyle / homeIconStyle 不再注册（不导出、不同步） | d59f21eb Prefs.swift | App/Settings.cs:112、Core/HomeLayout.cs:22-28、79：HomeIconStyle 照旧在 Windows 之间同步、没人读（PLAN-v44 §1.2 写了） | 已对（用户碰不到） |

#### aa1fdd21 关于页版本胶囊

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 胶囊只写「版本 x」/ "Version x"，不带构建号「(1)」；删「版本 %@（%@）」 | aa1fdd21 AboutTab.swift:62-63、90 | Settings/SettingsWindow.cs:4458 `T("版本 {0}", UpdateService.CurrentVersion())`；L10nTable.Mac.cs:3645 | 已对 |
| 胶囊样子：12 pt medium、左右 10 上下 4、胶囊形、可选中 | AboutTab.swift:90-96 | Settings/SettingsWindow.cs:4449-4462 | 已对 |
| 胶囊颜色：`Style.brand` 12% 底 + `brandInk` 字（跟着强调色） | AboutTab.swift:92、95 | Settings/SettingsWindow.cs:4499 跟着强调色（12% 底） | 已补 |
| 「拷贝环境信息」照旧带构建号 | aa1fdd21 AboutTab.swift:60 `build` | 没动 | 已对 |

### 7.3 插件设置页的演示舞台


- mac 路径都在 `refs/heads/macos:macos/KittyTools/` 下（`Settings/…`、`Shell/Style.swift`）；提交 `600c2798` `a4d99d05` `ebeb8f19` `1c5fb453` `502df540`，后来动过这几个文件的 `d8a3f162`（DemoKey 抽出来，样子不变）、`594bb9fc` `ffba0a6e`（和舞台无关）。
- Windows 路径都在 `kitty-win-v38-settings/windows/` 下；`DemoStage.cs` = `KittyTools/Settings/DemoStage.cs`，`SmoothScroll.cs` / `AppShortcuts.cs` / `Snippets.cs` / `Motion.cs` = `KittyTools/Settings/SettingsWindow.<名>.cs`，`L10n` = `KittyTools.Core/L10n/L10nTable.Settings.cs`。
- 已知例外（DemoStage.cs 文件头、PLAN-v44 §6）不算缺：不做从小放到大、底边是任务栏、键帽写 Ctrl/Alt/Shift/Win、没有自然滚动、设置窗在后面也照演。

状态按 HEAD 5e1f9b18 复核过「不一样 / 缺」的行（已对齐的改成「已补」，Windows 列换成现在的位置）。

| 细节 | mac（提交 / 文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| **共用：舞台外框** | | | |
| 舞台高 120（同悬停预览） | DemoStage.swift:155；SettingsPreview.swift:128 | DemoStage.cs:240 | 已对 |
| 左边一列宽 220 | DemoStage.swift:149 | DemoStage.cs:234 | 已对 |
| 左边竖排：手上的东西 88 高 + 间距 6 + 一行字，整列竖着居中 | DemoStage.swift:142-148, 181 | DemoStage.cs:195, 226-231 | 已对 |
| 那一行字的字号（mac `.caption` 10） | DemoStage.swift:145 | DemoStage.cs:184（Kitty.FontSize.Label 12） | 不跟：Windows 字号表整体大一号（PLAN-v44 §2-3） |
| 那一行字放不下时：一行、截中间、可用宽 220 | DemoStage.swift:146-149 | DemoStage.cs:186-189 | 不一样：仍截末尾（WinUI 只能截末尾，做不了截中间，已写进 DemoStage.cs 文件头）；MaxWidth 220 已补（DemoStage.cs:191） |
| 小屏幕：上下右边距 8 | DemoStage.swift:152 | DemoStage.cs:203 | 已对 |
| 小屏幕圆角 7 | DemoStage.swift:151 | DemoStage.cs:217-224 | 已对 |
| 外框圆角（mac Style.Radius.card 10） | DemoStage.swift:140；Style.swift:16 | DemoStage.cs:241（Kitty.Corner.Card = 8，Styles.xaml:113） | 不跟：Windows 卡片圆角统一 8 |
| 外框底色 + 发丝线 | DemoStage.swift:156-158 | DemoStage.cs:242-244 | 已对 |
| 不接点击 | DemoStage.swift:159 | DemoStage.cs:245 | 已对 |
| 读屏：整块藏起来 | DemoStage.swift:160 | DemoStage.cs:45, 291-296 | 已对 |
| 壁纸渐变（上下两色） | DemoStage.swift:252-254；GeneralTab.swift:722-726 | Thumbnails.cs:137-139；DemoStage.cs:199-203 | 已对 |
| 菜单栏 7 高、白 / 黑 0.35，在顶上 | DemoStage.swift:255 | DemoStage.cs:205-210（底边） | 不跟：底边是任务栏（文件头） |
| 摆着的窗口 150 × 58、圆角 4，位置 (16, 18) | DemoStage.swift:256-262 | DemoStage.cs:216（Margin 16, 18） | 已补 |
| 指针的样子：系统箭头 11 号、黑、白描 | DemoStage.swift:296-304 | Thumbnails.cs:199-218（Cursor(1.5) = 9 × 13.5）；DemoStage.cs:565 | 已对（画法不同，大小相当） |
| 指针按什么对到落点上：mac `.position` = 指针**中心**摆到那一点（几个落点按中心定的，「箭头的尖在左上，往里让一点」） | SmoothScrollDemo.swift:197, 251-256, 279-287 | DemoStage.cs:776 落点减 (4.5, 6.75)，指针中心摆到落点 | 已补 |
| 「手势 → 结果」原色；没设的灰字「… · 关着」 | DemoStage.swift:164-176 | DemoStage.cs:274-279 | 已对 |
| 「· 关着」英文 `%@ · Off` | Localizable.xcstrings | L10n:822 | 已对 |
| 鼠标外形用圆弧圆角（Capsule 竖着描边多一截横线，mac-whisker settings.md） | 1c5fb453；SmoothScrollDemo.swift:154-155 | DemoStage.cs:444-450（Border 圆角，没有这个问题） | 已对 |
| **共用：演哪一段（DemoFocus）** | | | |
| 停着的那一行一直轮着演 | DemoStage.swift:67-70, 87-92 | DemoStage.cs:65-78, 143-162 | 已对 |
| 离开那一行 0.3 s 后回静止帧，期间进了别的行不回 | DemoStage.swift:40-47 | DemoStage.cs:81-102 | 已对 |
| 离开不到 0.3 s 又回来：接着演，不从头 | DemoStage.swift:33-35 | DemoStage.cs:70-74 | 已对 |
| 自己去停一行：打开时那一轮不再演完 | DemoStage.swift:36-37 | DemoStage.cs:68-69 | 已对 |
| 改了一项：停在那一段上就照新设置从头演，不在就演一遍那一段 | DemoStage.swift:19-26, 55-59 | DemoStage.cs:104-114 | 已对 |
| 一轮演完回 rest 的静止帧 | DemoStage.swift:61-64, 76, 93 | DemoStage.cs:170-171 | 已对 |
| 每一轮开头一下子摆好（Transaction.instant） | DemoStage.swift:103-110 | DemoStage.cs:300-362（ease / spring 为 null 时 StopAnimation 直接摆） | 已对 |
| 减弱动态效果：只摆静止帧（停着的就摆停着那一段的） | DemoStage.swift:83-86；各 Demo 的 `canAnimate: !reduceMotion` | DemoStage.cs:147-151 | 已对 |
| 只在设置窗在前面时演（appearsActive） | SmoothScrollDemo.swift:102 等 | DemoStage.cs:16 | 不跟：文件头写了 |
| 换页 / 离开这一页时停 | DemoStage.swift:5（.task 跟着视图） | Motion.cs:75-84, 103-112；DemoStage.cs:48, 116-126 | 已对 |
| **平滑滚动：页面接线** | | | |
| 位置：钉在页头下面，左右 20、上 10，不跟表单滚 | 502df540；SmoothScrollTab.swift:59-64 | SmoothScroll.cs:26；Motion.cs:75-84；SettingsWindow.cs:220（_pinned 20, 6, 20, 4，间距 10） | 已对 |
| 功能关着时舞台退灰（gatedPreview） | SmoothScrollTab.swift:63 | — | 不适用：插件没添加时整页是介绍页，看不到舞台 |
| 打开先演：滚动，再演设了的几条边 | SmoothScrollTab.swift:67；SmoothScrollDemo.swift:89-92 | SmoothScroll.cs:26；DemoStage.cs:575-577 | 已对 |
| 停在「平滑程度」「滚动距离」「鼠标上下反向」上演滚动（左右反向不演） | SmoothScrollTab.swift:101, 127, 152 | SmoothScroll.cs:63, 73, 94-100 | 已对 |
| 停在哪条边那一行演哪条边 | SmoothScrollTab.swift:234 | SmoothScroll.cs:128-140 | 已对 |
| 改了平滑程度 / 滚动距离 / 上下反向演滚动（拖滑块每变一格从头演） | SmoothScrollTab.swift:68-70 | SmoothScroll.cs:56, 70, 99, 196-200 | 已对 |
| 改了一条边演那条边 | SmoothScrollTab.swift:261 | SmoothScroll.cs:139 | 已对 |
| 点「恢复默认」之后：两个键变了 → 演滚动那一段 | SmoothScrollTab.swift:68-69, 138-140 | SmoothScroll.cs:83-89（BuildPage 整页重建 → 演整轮：滚动 + 设了的边） | 不一样：多演了几条边（SmoothScroll.cs:83-89 整页重建，未改） |
| 屏幕边四行的读屏提示「把鼠标指针推到屏幕左边上，往前拨滚轮调高、往后拨调低」 | 1c5fb453；SmoothScrollTab.swift:233, 266-273 | SmoothScroll.cs:143-150 `SettingsUi.Hint(edgeCard, …)`；L10nTable.Settings.cs 四句中英 | 已补 |
| **平滑滚动：鼠标** | | | |
| 鼠标 48 × 76、圆角 22、底 primary 0.04、描边 tertiary 1.5 | SmoothScrollDemo.swift:155-160, 187 | DemoStage.cs:443-450 | 已对 |
| 左右两键之间的缝 1 × 26 | SmoothScrollDemo.swift:161-164 | DemoStage.cs:451-458 | 已对 |
| 滚轮 7 × 15、顶上让 9、底色 / 边色同手指圆点 | SmoothScrollDemo.swift:166-179；DemoStage.swift:228-233 | DemoStage.cs:459, 466-484 | 已对 |
| 滚轮的纹：3 道 3 × 1、间距 2.5、线色 0.7；按格数 %2 挪 ±1.75（往下拨往下、往前拨往上），snap | SmoothScrollDemo.swift:169-177 | DemoStage.cs:459-463, 715-718 | 已对 |
| 拨着时的箭头：9 号粗、强调色；拨着才显（fadeIn 进出） | SmoothScrollDemo.swift:180-185 | DemoStage.cs:485-492, 720-724 | 已对 |
| 箭头位置：滚动 chevron.down 往下 28，屏幕边 chevron.up **−12** | SmoothScrollDemo.swift:180, 183 | DemoStage.cs:662（−12） | 已补 |
| **平滑滚动：滚动那一段** | | | |
| 小屏幕上那扇摆着的窗口藏起来（window 0） | SmoothScrollDemo.swift:195 | DemoStage.cs:656-657 | 已对 |
| 滚动的窗口：横向 72% 居中、高 = 屏 − 26，让开菜单栏 | SmoothScrollDemo.swift:223-226 | DemoStage.cs:512-520 | 已对（上 12 下 14，让开的是底边任务栏） |
| 一列内容：36 行、间距 6、内边 10、宽 150/120/160/100/140、6 高胶囊，每 5 行深一档（黑 0.22 / 0.12） | SmoothScrollDemo.swift:210-217, 230 | DemoStage.cs:412, 417, 496-507 | 已对 |
| 指针摆在 (0.5, 0.58) | SmoothScrollDemo.swift:197 | DemoStage.cs:665 | 已对（定位基准见上面「指针按什么对」） |
| 一格多远：一行 40 × 滚动距离% × 缩放 0.3 | SmoothScrollDemo.swift:206, 232；ScrollSmoothing.swift:42 | DemoStage.cs:415, 763-767；ScrollSmoothing.cs:35 | 已对 |
| 内容从中间开始（−行数 × 6），两边都有得走 | SmoothScrollDemo.swift:218-219 | DemoStage.cs:766 | 已对 |
| 往哪边翻：系统自然滚动 + 「鼠标上下反向」 | SmoothScrollDemo.swift:73-74, 207 | DemoStage.cs:766（只看上下反向） | 不跟：Windows 没有自然滚动（文件头） |
| 平滑之后：easeOut、时长 3τ，τ = 0.04 + 强度 / 100 × 0.16 | SmoothScrollDemo.swift:220-222；Style.swift:369；ScrollSmoothing.swift:40 | DemoStage.cs:305, 732；ScrollSmoothing.cs:32 | 已对 |
| 系统原来那一段：一格一跳（不动画） | SmoothScrollDemo.swift:208, 221 | DemoStage.cs:732 | 已对 |
| 平滑程度拉到最左：第二段也一格一跳，灰字「往下拨三格 · 关着」 | SmoothScrollDemo.swift:131-134, 208 | DemoStage.cs:711, 732 | 已对 |
| 节奏：摆好 → 300 → [摆好 → 400 → 3 × (拨一格 260) → 1200] × 2（系统原来、平滑之后）→ 600 | SmoothScrollDemo.swift:293-307, 322, 326 | DemoStage.cs:598-618, 635 | 已对 |
| 静止帧：拨完三格、平滑之后 | SmoothScrollDemo.swift:36-41 | DemoStage.cs:579-586 | 已对 |
| 字「往下拨三格 → 系统原来 / 平滑之后」，英文 Scroll Down 3 Notches / System Default / Smoothed | SmoothScrollDemo.swift:127-135；xcstrings | DemoStage.cs:711；L10n:815-817 | 已对 |
| **平滑滚动：屏幕边那一段** | | | |
| 小屏幕上那扇窗口照常摆着 | SmoothScrollDemo.swift:200 | DemoStage.cs:657 | 已对 |
| 那条边亮：强调色 0.7、3 粗、整条边，fadeIn 进出 | SmoothScrollDemo.swift:236-239, 261-277 | DemoStage.cs:526-527, 669-684, 743-746 | 已对 |
| 亮度 / 音量条：黑胶囊 150 × 22、左右内边 10、间距 7、符号 9 号 14 宽、条 4 高（白 0.25 底、白填） | DemoStage.swift:306-328 | DemoStage.cs:528-563 | 已对（符号用 Segoe：PLAN-v44 §6「字体和符号」） |
| 条的位置：居中、中心 y 20（顶 9） | SmoothScrollDemo.swift:248 | DemoStage.cs:538-540 | 已对 |
| 条长 0.35 + 0.12 × 格数，settle | SmoothScrollDemo.swift:241-242 | DemoStage.cs:748-751 | 已对 |
| 条出来 / 收起：缩放 0.9 → 1 + 淡，pop / retract | SmoothScrollDemo.swift:243-247 | DemoStage.cs:753-756（只淡，0.12 / 0.10） | 不跟：不做从小放到大（文件头），淡入同 Motion.Appear |
| 关着的边：不画条，灰字「左边拨滚轮 · 关着」 | SmoothScrollDemo.swift:136-146, 240 | DemoStage.cs:685-686, 700-707 | 已对 |
| 指针从 (0.6, 0.6) 挪到边上，pointerTravel = easeInOut 0.8 | SmoothScrollDemo.swift:250-256；Style.swift:367 | DemoStage.cs:425, 738-741 | 已对 |
| 四条边的落点 (0.02, 0.62) / (0.985, 0.62) / (0.84, 0.06) / (0.62, 0.95) | SmoothScrollDemo.swift:279-287 | DemoStage.cs:777-784 | 已对（数一样；对到的是指针哪一点不一样，见上） |
| 节奏：摆好 → 300 → 挪过去 800 → 边亮 250 → 4 × (拨一格、条出来 320) → 1400 → 条和边收掉 → 600 | SmoothScrollDemo.swift:308-322 | DemoStage.cs:619-635 | 已对 |
| 静止帧：指针顶在边上、边亮、条涨了四格 | SmoothScrollDemo.swift:36-41 | DemoStage.cs:579-586 | 已对 |
| 字「左边拨滚轮 → 亮度」等，英文 Scroll at Left Edge … / Brightness / Volume | SmoothScrollDemo.swift:136-146；xcstrings | DemoStage.cs:700-707, 786-792；L10n:818-821 | 已对 |
| 存着「亮度」、这台电脑的屏却调不了亮度的那条边（Windows 才有） | mac 只认关 / 亮度 / 音量、都能用（SmoothScrollDemo.swift:76-87） | DemoStage.cs:783-787 `EffectOf`（Tour 和边的效果都走它，这台调不了亮度时存着的「亮度」算关） | 已补 |
| **App 快捷键** | | | |
| 位置：钉在页头下面 | 502df540；AppShortcutsTab.swift:23-29 | AppShortcuts.cs:18 | 已对 |
| 功能关着时舞台退灰 | AppShortcutsTab.swift:27 | — | 不适用：插件，同上 |
| 打开演一遍「按住」 | AppShortcutsTab.swift:31 | AppShortcuts.cs:18；DemoStage.cs:256, 958 | 已对 |
| 停在开关、按哪个键、按住多久三行上一直演 | AppShortcutsTab.swift:47, 69, 86 | AppShortcuts.cs:64-67 | 已对 |
| 开关关着时，变灰的「按哪个键」「按住多久」停上去也演（mac 的 demoHover 套在 `.disabled` 外面） | AppShortcutsTab.swift:68-69, 85-86 | AppShortcuts.cs:35、71-72、79-83 `DimForDemo`（变淡、控件停用，行仍接指针） | 已补 |
| 改了开关 / 键 / 时长演一遍 | AppShortcutsTab.swift:32-34 | AppShortcuts.cs:30, 48, 62 | 已对 |
| 开关那一行的读屏提示「按住选的那个键不放，等一会儿弹出前台 App 的全部快捷键，松手收起」 | 502df540；AppShortcutsTab.swift:46 | AppShortcuts.cs:40 `SettingsUi.Hint(holdCard, …)`；L10nTable.Settings.cs 中英 | 已补 |
| 一排修饰键 ⇧ ⌃ ⌥ ⌘，键帽 30 × 28、15 号符号、间距 6 | AppShortcutsDemo.swift:89-96 | DemoStage.cs:820-823, 834-889；Core/AppShortcuts.cs:29（Ctrl Alt Shift Win，同下拉的先后） | 不跟：键帽写 Ctrl/Alt/Shift/Win（文件头），所以宽 44、12 号字 |
| 键帽：圆角 6、controlColor 底、tertiary 0.5 描边、底下 1.5 的硬影子（黑 0.25） | DemoStage.swift:269-294 | DemoStage.cs:844-885 | 已对 |
| 按下去：沉 1.5、底色变暗、影子没了，三样一起走 snap（0.16 / 0.15） | DemoStage.swift:285-291；Style.swift:101 | DemoStage.cs:1010 `Fade(Dim, held, Ease.Out(0.16))` | 已补 |
| 外圈：往外 4、圆角 9、强调色 2 粗、圆头 | AppShortcutsDemo.swift:97-102 | DemoStage.cs:891-905, 1000 | 已对 |
| 外圈线性走满「按住多久」（keyHold）；松手时一下子没 | AppShortcutsDemo.swift:103-106, 152；Style.swift:371 | DemoStage.cs:1001-1029 | 已对 |
| 面板：两组，组名条 26 × 4（黑 0.25），每行名字条（4 高、黑 0.14）+ 右边 8 号中粗的键（黑 0.6） | AppShortcutsDemo.swift:115-131 | DemoStage.cs:907-947 | 已对（组合写成 Ctrl+T：不跟，文件头） |
| 名字条的宽：`[62, 48, 56][组合字数 % 3]` → 56、62 / 56、56 | AppShortcutsDemo.swift:124 | DemoStage.cs:922 `[56, 62, 56, 56]` | 已补 |
| 面板竖排间距 4、内边 8 | AppShortcutsDemo.swift:119, 133 | DemoStage.cs:920、963（4、8） | 已补 |
| 面板宽 136、圆角 7 | AppShortcutsDemo.swift:134-135 | DemoStage.cs:949（150） | 不跟：Ctrl+Shift+W 比 ⇧⌘W 长 |
| 面板位置：中心往右 10、往下 4 | AppShortcutsDemo.swift:68 | DemoStage.cs:951-953（往右 10、往上 3） | 不跟：底边是任务栏，往上让（代码注释写了） |
| 面板出来 / 收起：缩放 0.94 + 淡，pop / retract | AppShortcutsDemo.swift:62-67 | DemoStage.cs:1006-1009（只淡 0.12 / 0.10） | 不跟：不做从小放到大（文件头） |
| 屏幕上那扇摆着的窗口照常在面板后面 | DemoStage.swift:244（window 默认 1） | DemoStage.cs:211-215（HoldStage 不藏） | 已对 |
| 节奏：摆好 → 500 → 按下 + 外圈开始 → 等「按住多久」→ 面板出来 → 1600 → 松手、面板收、外圈一下子没 → 800 | AppShortcutsDemo.swift:140-154 | DemoStage.cs:966-977 | 已对 |
| 静止帧：键按着、外圈满、面板在 | AppShortcutsDemo.swift:25-26 | DemoStage.cs:961 | 已对 |
| 字「按住 ⌘ 1 秒 → 这个 App 的快捷键」，关着灰字 | AppShortcutsDemo.swift:79-84 | DemoStage.cs:986-987（「按住 Ctrl 1 秒 → 这个程序的快捷键」） | 不跟：键名换 Ctrl（文件头）；「App」写「程序」是 Windows 界面的叫法 |
| 秒数「0.6 秒 / 1 秒 / 2 秒」 | DockPreviewTab.swift:142-146 | DemoStage.cs:1031-1033 | 已对 |
| 英文：mac「Hold ⌘ for 1 s」「This App’s Shortcuts」 | xcstrings（`按住 %@ %@`、`dockPreview.seconds` = `%@ s`） | L10n:823-824；L10nTable.Mac.cs:570（`{0} 秒` → 1 second）→「Hold Ctrl for 1 second」 | 不跟：跟 Windows 设置页「按住多久」选项同一个写法（mac 也是跟自己的选项） |
| **片段** | | | |
| 位置：「关键词」组最上面一行（在组的底框里，和开关之间一条分隔线），不钉页头 | 502df540；SnippetExpandSection.swift:53-67, 115-118 | Snippets.cs:47 `SettingsUi.Row(demo.View)` 放进组里 | 已补 |
| 功能关着跟着那一组变淡 | SnippetsTab.swift:23-24（.gated） | SettingsWindow.cs:901-913（ApplyGate 0.55） | 已对 |
| 滚到看得见时演一遍（Form 的行，滚出去再滚回来会再演） | SnippetExpandSection.swift:54-56 | Snippets.cs:48-61 `EffectiveViewportChanged` 滚到看得见时演 | 已补 |
| 停在开关那一行上一直演 | SnippetExpandSection.swift:67 | Snippets.cs:46-52 | 已对 |
| 拨开关：停在开关上（点它时必然停着）照新设置从头**一直**演 | SnippetExpandSection.swift:69-72；DemoStage.swift:55-59 | Snippets.cs:66-69、74 `_hoverSnippetExpand` → `demo.Hover("expand")` | 已补 |
| 小键盘：两排各 5 键（; q w e r / a s d f g），键 20 × 18、圆角 4、间距 4、10 号中粗等宽、tertiary 0.5 描边 | SnippetExpandDemo.swift:48, 82-106 | DemoStage.cs:1058, 1073-1106 | 已对 |
| 正打的那个键：强调色底 + onBrand 字，换色走 hover（0.10 s 缓出） | SnippetExpandDemo.swift:88-101；Style.swift:267 | DemoStage.cs:1072, 1166-1171（直接换，代码里 ponytail） | 不一样：仍直接换色，没有那 0.10 s（已写进 DemoStage.cs 文件头） |
| 小屏幕上那扇摆着的窗口藏起来（window 0） | SnippetExpandDemo.swift:63 | DemoStage.cs:1109 | 已对 |
| 文档块：屏宽 − 28 × 屏高 − 28，左右 14、上 19 下 9（让开菜单栏），圆角 5、内边 10、竖排间距 6 | SnippetExpandDemo.swift:111-135 | DemoStage.cs:1123-1126（14, 12, 14, 16） | 已对（上下翻过来让开底边任务栏） |
| 「寄到：」+ 关键词，11 号、黑 0.85；光标 1 × 12 强调色、左边 1、不闪 | SnippetExpandDemo.swift:114-127 | DemoStage.cs:1110-1121 | 已对 |
| 下面两条灰条 120 / 90 × 5（黑 0.12） | SnippetExpandDemo.swift:128-129 | DemoStage.cs:1126, 1182-1189 | 已对 |
| 换上：整段换成地址、左右内边 2，底色强调色 0.25 一下子亮、0.3 s 缓出淡掉（highlightOut） | SnippetExpandDemo.swift:116-122；Style.swift:281 | DemoStage.cs:1112, 1173-1179 | 已对 |
| 节奏：摆好 → 500 → 每个字（键亮 + 多打一个字 130 → 键灭 150）→ 开着就换上、闪 200 → 2200 | SnippetExpandDemo.swift:139-158 | DemoStage.cs:1137-1158 | 已对 |
| 关着：打完不换，灰字「打 ;addr · 关着」 | SnippetExpandDemo.swift:73-78, 151 | DemoStage.cs:1150, 1165 | 已对 |
| 静止帧：已经换成片段 | SnippetExpandDemo.swift:27-28 | DemoStage.cs:1132-1133 | 已对 |
| 字和英文：「打 ;addr → 换成片段」Type ;addr → Expands to Snippet；「寄到：」Ship to:；地址 221B Baker Street, London | SnippetExpandDemo.swift:73-78, 115-116；xcstrings | DemoStage.cs:1118, 1165, 1173；L10n:825-828 | 已对 |
| 例子是摆出来的，不读存的片段 | SnippetExpandDemo.swift:3 | DemoStage.cs:1048-1055 | 已对 |
| **Windows 没有的几块** | | | |
| 触控板手势演示（触控板 + 手指圆点、轻点 / 双击 / 长按 / 角落、边缘滑动四种结果、打开自动演一轮、「演示一遍」、介绍页轮着演、按下去、只在某个 App 里、切换 App 抬手才换；曲线 tapRipple / holdRing / edgeSlide） | 600c2798 a4d99d05 ebeb8f19；TrackpadGesturesDemo.swift、PluginIntroPage.swift | — | 不适用：Windows 没有触控板手势 |
| 启动台的捏合和屏幕角演示（曲线 pinchFollow） | 1c5fb453；LaunchpadDemo.swift | — | 不适用：Windows 没有启动台 |
| 键位映射演示（共用键帽 DemoKey 是那时抽出来的） | d8a3f162；KeyRemappingDemo.swift | — | 不适用：Windows 没有键位映射 |

### 7.4 外壳 + 通用 / 剪贴板 / 片段 / 启动器 / 翻译


状态按 HEAD 5e1f9b18 复核过「不一样 / 缺」的行（已补的行 Windows 列换成该提交里的 文件:行；未复核的行原样保留）。

只读核对，没改文件。mac 路径省略 `macos/KittyTools/Settings/`，Windows 路径省略 `windows/KittyTools/Settings/`（Core 的写 `Core/`）。
Windows 的字比 mac 大一号（PLAN-v44 §2.3）、⌘→Ctrl、App→应用 / 程序、访达→资源管理器、菜单栏→托盘 这类换法算已对。

#### 外壳

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 窗口默认尺寸 | 780 × 600（SettingsWindow.swift:501） | SettingsWindow.cs:270-271 | 已补 |
| 窗口最小尺寸 | 700 × 460（SettingsWindow.swift:469,502） | 700 × 460（SettingsWindow.cs:275-276） | 已对 |
| 窗口标题跟着页名 | navigationTitle(page.title)（SettingsWindow.swift:764） | `Title = title`（SettingsWindow.Sidebar.cs:479） | 已对 |
| 推进子页 / 详情后工具栏和窗口标题 | 换成子页名（SettingsSubpage.swift:162；FeaturesPage.swift:36；WebSearchPage.swift:57 等） | SettingsWindow.Sidebar.cs:501-503（_titleOverride）；SettingsWindow.Subpages.cs:70,114；SettingsWindow.Details.cs:98；SettingsWindow.Translate.cs:636 | 已补 |
| 工具栏高度 | 52（unified toolbar） | 48（SettingsWindow.Sidebar.cs:28） | 不跟：PLAN-v44 §2.3（跟系统三个钮） |
| 工具栏「‹」 | 常驻、各页灰、子页 / 插件页能点、⌘[、help「返回」（SettingsWindow.swift:985-996） | 常驻、灰、SetBack 才能点、Alt+←、提示「返回（Alt + ←）」（SettingsWindow.Sidebar.cs:61-75,239-245） | 已对 |
| 侧栏宽 | 170–240 可拖、默认 190（SettingsWindow.swift:746） | 固定 200（SettingsWindow.Sidebar.cs:25,165） | 不跟：宽 200 见 PLAN-v44 §2.3；**能不能拖宽**没写，记为小差别 |
| 侧栏搜索框占位字 | 「搜索设置」（SettingsWindow.swift:745） | 「搜索设置」（SettingsWindow.cs:223） | 已对 |
| 搜索框里 Esc 先清空 | 系统搜索框 | SettingsWindow.cs:231-239 | 已对 |
| 侧栏分组 | 通用｜文字与搜索｜截图与录制｜插件｜快捷键、关于（SettingsWindow.swift:38-41） | 多一组「便签与提醒」（Core/SettingsSidebar.cs:14-21） | 不跟：MAC-DIFF「侧栏分组」（便签、提醒、状态屏在 Windows 是功能） |
| 侧栏行：20 色块 + 页名 | KindTile 20（SettingsWindow.swift:913,947） | KindTile 20、字 14（SettingsWindow.Sidebar.cs:251-260） | 已对（字大一号） |
| 「关于」那一行的图标 | App 图标 ColorIcon20（SettingsWindow.swift:910-921） | AppIconImage(20)（SettingsWindow.Sidebar.cs:251） | 已对 |
| 选中块几何 | 左右内缩 10、整行高、圆角 5（SettingsWindow.swift:881-883,923-928） | Margin 10、高 28、圆角 5（SettingsWindow.Sidebar.cs:273-282） | 已对 |
| 选中块颜色：key / 非 key | key = Style.brand + onBrand；非 key = selectedFill（增强对比度加描边）（SettingsWindow.swift:886-899,923-928） | 前台强调色 + OnAccent；后台 Kitty.Fill.Selected（SettingsWindow.Sidebar.cs:297-308） | 已对 |
| 侧栏行指上去 | 不铺底 | 铺一层浅灰（SettingsWindow.Sidebar.cs:288-289,305） | 不跟：PLAN-v44 §2.5 |
| 关着的功能：色块变淡多少 | Style.disabledOpacity = 0.35（SettingsWindow.swift:948；Style.swift:377） | SettingsUi.cs:20；SettingsWindow.Sidebar.cs:405 | 已补 |
| 关着的功能读屏 | 「X，已关闭」（SettingsWindow.swift:951） | 「{0}，已关闭」（SettingsWindow.Sidebar.cs:388） | 已对 |
| 侧栏行的「新」 | 行尾系统徽标「新」字（brandInk / 选中时 onBrand）（SettingsWindow.swift:893-897） | SettingsWindow.Sidebar.cs:268-276 | 已补 |
| 收起的组标题后有新功能 | NewDot 6 pt（SettingsWindow.swift:697-707） | NewMark.Dot（SettingsWindow.Sidebar.cs:419-422） | 已对 |
| 组标题能收起、当前页在里面也能收 | Section(isExpanded:)（SettingsWindow.swift:667-675,729-734） | GroupHeader + Core IsExpanded（SettingsWindow.Sidebar.cs:403-467；Core/SettingsSidebar.cs:75-78） | 已对 |
| 组标题的展开箭头 | 系统侧栏小标题，箭头指上去才出现 | SettingsWindow.Sidebar.cs:451-468 | 已补 |
| 「已关闭（N）」组：默认收起、搜索 / 当前页在里面时展开 | SettingsWindow.swift:64-66,651-657 | SettingsWindow.Sidebar.cs:405,446-453；Core/SettingsSidebar.cs:60-64,75-78 | 已对 |
| 「插件」只有一行、插件的页亮「插件」 | SettingsWindow.swift:38-44,686 | SettingsWindow.Sidebar.cs:294；Core/SettingsSidebar.cs:52-57 | 已对 |
| 搜索时「设置项（N）」组 | 组标题 + 一行 = 20 色块 + 标题 + caption 位置（SettingsWindow.swift:713-719,854-869） | 组标题 12 半粗 + 20 色块 + 标题 14 + 位置 12（SettingsWindow.Find.cs:50-106） | 已对 |
| 「设置项」最多几条 | 12（SettingsIndex.swift:1801-1813 resultLimit） | 12（SettingsWindow.Find.cs:2 注释、Core SettingsIndex.Matching） | 已对 |
| 「没有匹配的设置」 | overlay 正中、callout secondary（SettingsWindow.swift:740-744） | SettingsWindow.Sidebar.cs:145-157 | 已补 |
| 换页淡入 0.12 s、推子页滑入 12 | SettingsMotion.swift:13-18 | SettingsWindow.Motion.cs Arrive | 已对 |
| 页头：40 色块 + title2 半粗 + callout 一句 | SettingsWindow.swift:1008-1024 | 40 + 20 半粗 + 13 次要（SettingsUi.cs:884-926） | 已对（字大一号） |
| 页头边距 | 左右 20、**上 14**、下 2（SettingsWindow.swift:1031-1033） | SettingsWindow.cs:221 | 已补 |
| 页头那一句只给哪几页 | island / statusScreen / dockPreview / appShortcuts / keyRemapping；功能页给功能说明（SettingsWindow.swift:214-223,1014） | statusScreen、appShortcuts；功能页给 Features.Blurb（SettingsWindow.cs:5225-5243） | 已对（另三页 Windows 没有） |
| 功能页页头右边总开关 | FeatureSwitch，插件页没有（SettingsWindow.swift:1006,1021；GeneralTab.swift:868-884） | FeatureSwitch，插件页没有（SettingsWindow.cs:5225-5235,849-857） | 已对 |
| 功能说明（blurb）文字 | Shell/Feature.swift:47-71 | Shell/Feature.cs:128-144 | 已对 |
| 「插件」页页头那一句 | 「添加了 N 个，共 M 个」（PluginsPage.swift:92-95） | SettingsWindow.KeepAwake.cs:219 | 已补 |
| 子页页头 | 40 色块（子页自己的符号 / 色）+ 子页名 + 一句现在的状态（问题橙字），单行截断（SettingsSubpage.swift:139-144；OrderedList.swift:87-118） | SettingsUi.cs:984-996 | 已补 |
| 子页「恢复默认」位置 | 最后一组页脚右边（SettingsSubpage.swift:147-156） | 页面最后右对齐一颗（SettingsWindow.Subpages.cs:118-129,145） | 已对 |
| 恢复默认：没改过灰、点了不问、提示带「撤销」 | SettingsReset.swift:68-97 | SettingsWindow.Subpages.cs:135-177 | 已对 |
| 恢复默认不管上限、功能开关 | SettingsReset.swift:11-28 | Core SettingsIndex.ResetKeys（SettingsWindow.Subpages.cs:114-115） | 已对 |
| 「高级…」按钮位置 | 页底右边、空组页脚里（AdvancedSheet.swift:10-22） | 页底右对齐（SettingsWindow.Sidebar.cs:506-519） | 已对 |
| 「高级…」按钮旁的「新」 | NewTag：强调色描边的「新」小胶囊（AdvancedSheet.swift:17；WhatsNew.swift:350-365） | W/Settings/SettingsWindow.Sidebar.cs:532-539 `SettingsUi.NewTag()`（`13812078`） | 已补 |
| 「高级…」表单尺寸 | 宽 480、高 max(300, min(480, 页高 − 60))（AdvancedSheet.swift:65,82-83） | 480、max(300, min(480, 窗高 − 48 − 12))（SettingsWindow.Sidebar.cs:579-583） | 已对 |
| 「高级…」表单页头 | 40 色块 +「页名 · 高级」title2、上 18 下 10、左右 20（AdvancedSheet.swift:87-96,132-134） | 同（SettingsWindow.Sidebar.cs:543-545） | 已对 |
| 「高级…」底栏 | 高 52、左「恢复默认」右「完成」（主按钮）、上沿发丝线（AdvancedSheet.swift:101-114） | 同（SettingsWindow.Sidebar.cs:554-567,551-552） | 已对 |
| 「高级…」：↩ 关 | 「完成」`.keyboardShortcut(.defaultAction)`，↩ 就关（AdvancedSheet.swift:108-110） | SettingsWindow.Sidebar.cs:622-627 | 已补 |
| 「高级…」：Esc 关 | AdvancedSheet.swift:118-124 | SettingsWindow.Sidebar.cs:596-603 | 已对 |
| 「高级…」背后变暗挡点击 | 系统 sheet，不变暗 | 10% 黑（SettingsWindow.Sidebar.cs:153-157） | 不跟：PLAN-v44 §2.4 |
| 分组表单的行 | 常规字重、11 副标题 | Card：常规、副标题 12（SettingsUi.cs:41-67） | 已对（字大一号） |
| 行尾 ⓘ | info.circle 13 secondary、在控件左边间距 8、popover 宽 280 内边距 12 能选字、读屏「「X」的说明」+ hint 全文（SettingsWindow.swift:1080-1139） | 同（SettingsUi.cs:85-96,685-711） | 已对 |
| 组标题 + ⓘ 的间距 | 6（SettingsWindow.swift:1152） | SettingsUi.cs:740 | 已补 |
| 组标题 | 13 半粗，和框里字同一左线 | 14 半粗、左缩 12（SettingsUi.cs:651-679） | 已对（字大一号） |
| 页脚字号 | caption（10），比副标题（11）小一号（SettingsWindow.swift:1170-1176） | SettingsUi.cs:955-962 | 已补 |
| 页脚只留三种 | 要授权 / 会删数据 / 不加密（SettingsWindow.swift:1159-1162） | 同规矩（各页见下） | 已对 |
| 行间细线从文字列起 | grouped Form | SettingsUi.cs:265-297 | 已对 |
| 推进行：24 色块 + 标题（+ 小字）+ 行尾状态 + › | 色块和字间距 10，行尾 value / keys / › 间距 6（ScriptsSection.swift:283-339） | SettingsUi.cs:801,824 | 已补 |
| 推进行名字后的「新」 | NewTag 描边小胶囊（ScriptsSection.swift:318-321） | SettingsUi.cs:57-58,494-500 | 已补 |
| 推进行行尾状态问题时橙字 | OrderedList.statusStyle | Theme.Caution（SettingsUi.cs:733） | 已对 |
| 功能关着时下面变灰多少 | disabled + opacity 0.35（GeneralTab.swift:899） | SettingsUi.cs:20,125；SettingsWindow.cs:923 | 已补 |
| 预览功能关着 | 去饱和 + 0.35（SettingsPreview.swift:73-81） | 只变淡 0.45（SettingsPreview.cs:121） | 不跟（去饱和，PLAN-v44 §2.8）；**透明度 0.45 → 应 0.35** 没写进例外 |
| 分段控件 | 选中浮起中性色块 | SettingsUi.cs:473-577 | 已对 |
| 「查看全部快捷键…」按钮 | 链接样式（brandInk 字、无边框）（ShortcutsSheet.swift:17-21） | SettingsWindow.cs:5386 | 已补 |
| 「面板大小」行 | 标题 + 副标题 + ⓘ +「恢复默认大小」（SettingsWindow.swift:1038-1076） | AddPanelSizeCard（SettingsWindow.cs:5528-5543） | 已对 |
| 「面板位置」缩略图 + 左边那句 | 屏幕上方 / 跟随鼠标 / 上次位置，三句（ThumbnailRow.swift:217-244） | 同（SettingsWindow.cs:5507-5525） | 已对 |

#### 通用

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | 通用，无那一句、无开关（GeneralTab.swift:71） | SettingsWindow.cs:1023 | 已对 |
| 缺授权时推进行那组挪到最上面 | GeneralTab.swift:149,224 | — | 不适用（Windows 只有麦克风一行，不成子页，MAC-DIFF） |
| 第一组：功能 ›（色块、小字摘要） | square.grid.2x2.fill 通用色、摘要（GeneralTab.swift:151-160；FeaturesPage.swift:41-50） | E80A 通用色、Core 摘要同句（SettingsWindow.cs:1032-1033；Core/SettingsSummary.cs:9-26） | 已对 |
| 第一组：插件 › 的字 | 小字：「添加了 N 个」/「还没添加；便签、提醒、刘海岛这些都在里面」，没有行尾状态（GeneralTab.swift:162-170,299-303） | SettingsWindow.cs:1048-1049 | 已补 |
| 第一组：菜单栏 › | 菜单栏图标 + 主界面，行尾藏了几格（GeneralTab.swift:171-176） | 「主界面 ›」（SettingsWindow.Home.cs:21-24） | 不跟：Windows 没有菜单栏图标那两行（Home.cs 文件头，PLAN-v29 §5） |
| 语言行 | 下拉 + ⓘ「也可以在 系统设置 › 通用 › 语言与地区 › 应用程序 里选。」+ 要重开时「现在重新打开」和副标题（GeneralTab.swift:116-144） | 下拉 + ⓘ 说「跟随系统」怎么认 + 重开按钮和副标题（SettingsWindow.Language.cs:20-58） | 不跟：Windows 没有按程序选语言的系统设置 |
| 外观：三张缩略图 | 58×38 小桌面 + 一扇小窗；选中 2.5 强调色圈、隔缝；没选中无框；名字在下、选中加粗（GeneralTab.swift:648-735） | SettingsWindow.cs:5399-5420；Thumbnails.cs:84-92 | 已补 |
| 强调色：色点 | 20 圆、间距 10；第一个「跟随系统」是彩虹环；选中的名字写在色点下面（GeneralTab.swift:753-795） | SettingsWindow.cs:5462-5545 | 已补 |
| 强调色副标题 / ⓘ | 「系统强调色选「多色」时使用品牌粉」/「菜单高亮和焦点环仍跟系统」+ ⓘ（GeneralTab.swift:184-199） | 「跟随 设置 › 个性化 › 颜色 里的强调色」/「右键菜单和焦点框仍跟系统」+ ⓘ（SettingsWindow.cs:1093-1098） | 不跟：Windows 没有「多色」 |
| 登录时自动打开 | 开关（GeneralTab.swift:200-205） | SettingsWindow.cs:1099-1111 | 已对 |
| 登录项要批准那一行 / 从磁盘映像运行的页脚 | GeneralTab.swift:206-221 | — | 不适用（MAC-DIFF：写注册表 Run 项） |
| 在程序坞显示图标 | 只在 macOS 26（GeneralTab.swift:311-322） | — | 不适用 |
| 「提示」组标题 | 「提示」（GeneralTab.swift:262-264） | SettingsWindow.cs:1166 | 已对 |
| 提示显示在 | — | 分段 + 副标题 + ⓘ（SettingsWindow.cs:1168-1174） | 不跟：Windows 独有（MAC-DIFF 136/160） |
| 提示停多久：控件 | 弹出菜单（Form 里 Picker 默认样式）+ ⓘ（GeneralTab.swift:240-247） | SettingsWindow.cs:1193 | 已补 |
| 全屏时藏起来 | 开关 + ⓘ（GeneralTab.swift:248-252） | SettingsWindow.cs:1183-1187 | 已对 |
| 截图、录屏时藏起来 | 开关，**没有 ⓘ**（GeneralTab.swift:253-254） | 多一个 ⓘ（SettingsWindow.cs:1188-1192） | 不跟：ⓘ 说的是 Windows 的实际行为（别的程序拍不到、Kitty 自己截图一直不拍进去），mac 没写这句 |
| 其他 App 发来的提示 › | 推进行（GeneralTab.swift:256-261） | — | 归块 7（PLAN-v38 #2，`kittytools://notify`） |
| 顶部胶囊一组 | — | SettingsWindow.cs:1195-1220 | 不跟：Windows 独有（MAC-DIFF 162-166） |
| 权限 › / 麦克风 | 子页 4 行（GeneralTab.swift:269-275,446-480） | 外面一行麦克风（SettingsWindow.cs:1120-1145） | 不跟：MAC-DIFF「设置改版」 |
| 同步 ›、备份与导出导入 › 同一组 | GeneralTab.swift:268-297 | SettingsWindow.cs:1116-1118 | 已对 |
| 同步 › 行尾：开着还没同步过 | 「开着」（GeneralTab.swift:425-426） | Core/SettingsSummary.cs:47「开着」（`13812078`） | 已补 |
| 同步 › 行尾：其他状态 | 关 / 正在同步… / 停了 / 等你确认 / 相对时间（GeneralTab.swift:417-431） | Core/SettingsSummary.cs:35-50 | 已对 |
| 备份 › 行尾：昨天 | 「昨天 22:40」带时刻（SettingsBackup.when） | Core/SettingsSummary.cs:98「昨天 {0:HH:mm}」（`13812078`） | 已补 |
| 从这台电脑移除 Kitty Tools… | — | SettingsWindow.cs:1147-1153 | 不跟：Windows 独有（MAC-DIFF） |
| 高级：挤压弹开 | 开关 + ⓘ，组顶上一块悬停舞台（GeneralTab.swift:326-336） | SettingsWindow.cs BuildGeneralAdvanced | 已补（hover `5215ba4f`：组里第一行一块舞台 `Scene.Squeeze` + 行上悬停演） |
| 高级：触控板触感 | GeneralTab.swift:337-344 | — | 不适用 |
| 高级：数据目录单独一组 | 动效一组、数据目录另一组（GeneralTab.swift:325-358） | SettingsWindow.cs 数据目录前空一格（`13812078`） | 已补 |
| 高级：数据目录副标题 | 「数据库、图片和每日备份都在这里」（GeneralTab.swift:354） | 「数据库、图片、日志和每日备份都在这里」（SettingsWindow.cs:1286） | 已对（Windows 日志确在数据目录） |

#### 通用 › 功能（FeaturesPage）、插件页「功能」那块

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头色块 | square.grid.2x2.fill 通用色，和推进行同一个（FeaturesPage.swift:16-18） | SettingsWindow.cs:1078（AddSubpageTitle + SubpageLook） | 已补 |
| 页头那一句 | 「不用的整个关掉，用的时候再打开」 | SettingsWindow.cs:1065 | 已对 |
| 每个功能一行：20 色块 + 名字 + 说明 + 开关 | FeatureToggle（GeneralTab.swift 840-866） | SettingsWindow.cs:1066-1080,5132-5141 | 已对 |
| 页脚 | 「关掉的功能不出现在快捷键、菜单栏和启动器里…」（FeaturesPage.swift:22-24） | 托盘菜单（SettingsWindow.cs:1082-1083） | 已对 |
| 第二组：插件 › | 「便签、提醒、刘海岛这些在「插件」里添加」（FeaturesPage.swift:25-32） | SettingsWindow.cs:1098-1100 | 已补 |
| 插件页底部：功能 › | 「剪贴板、启动器、翻译、截图、录制的开关」→ 通用 › 功能（PluginsPage.swift:107-115） | SettingsWindow.KeepAwake.cs:249-251 | 已补 |
| 插件页底部：脚本命令 › | 「想自己写个小命令，在启动器里跑」→ 启动器（PluginsPage.swift:116-122） | SettingsWindow.KeepAwake.cs:252-253 | 已补 |
| 插件页底部页脚 | 「新装时插件都没添加。添加了才出现在菜单栏、主界面、快捷键和启动器里…」（PluginsPage.swift:123-125） | 放成「全部插件」组标题的 ⓘ，字不同（SettingsWindow.KeepAwake.cs:215-216） | 不一样：页脚仍是「全部插件」组标题的 ⓘ（KeepAwake.cs:220-221），没放到页底推进行下面 |

#### 通用 › 同步（SyncSection）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 子页页头状态 | 同推进行行尾（关 / x 分钟前 / 停了 …）（GeneralTab.swift:516-523） | SettingsWindow.cs BuildGeneralSync / BuildGeneralBackup：`value.Text`（`13812078`） | 已补 |
| 组标题「同步」+ ⓘ | ⓘ 含「别处删掉的片段、收藏和生词，这台 Mac 上只是不再收藏」（SyncSection.swift:118-125） | 少这一句、多「密钥不同步。」（SettingsWindow.cs:1753-1754） | 不一样：ⓘ 仍少「别处删掉的片段、收藏和生词…」那句、多「密钥不同步。」（SettingsWindow.cs:1771-1773） |
| 没开：那一行 | 「在几台电脑之间同步」+ 长副标题「选一个几台电脑都看得到的空文件夹（比如在 iCloud 云盘里新建一个），或者连一个 WebDAV 服务器；每台选同一个」，没有 ⓘ；看文件夹时「正在看这个文件夹…」（SyncSection.swift:133-153） | 短副标题「每台选同一个文件夹或服务器」+ ⓘ 放长句（SettingsWindow.cs:1769-1773） | 不一样：没开那行仍是短副标题 + ⓘ 放长句，没有「正在看这个文件夹…」（SettingsWindow.cs:1787-1792） |
| 开着：停止同步 | 链接样式；连服务器时「停止同步…」先确认（SyncSection.swift:267-282） | HyperlinkButton，同（SettingsWindow.cs:1805-1820） | 已对 |
| 开着：停止同步（服务器）的提示 | 「…；钥匙串里的密码和这台 Mac 上的副本会删掉」（SyncSection.swift:273-277） | 只到「这台电脑上的也不动」（SettingsWindow.cs:1806-1807） | 不一样（小）：只补了服务器「停止同步…」确认框里的凭据管理器那半句（SyncServer.cs:362）；悬停提示仍只到「这台电脑上的也不动」（SettingsWindow.cs:1825） |
| 开着：「未加密」 | 带开锁符号的橙字（SyncSection.swift:259-265） | 只有橙字（SettingsWindow.cs:1795-1801） | 不一样（小）：仍只有橙字（SettingsWindow.cs:1818），没有开锁符号 |
| 开着：副标题 | 状态一行 + 出问题时另起一行橙字（两行都在）+ 升级来时那句提示（SyncSection.swift:299-307） | 出问题时橙字顶替状态（SettingsWindow.cs:1854-1855） | 不一样：出问题时仍是橙字顶替状态（SettingsWindow.cs:1873） |
| 「同步的内容」先后 | 设置与快捷键 **排第一**、便签、片段和收藏、生词本、网页搜索、翻译服务、状态屏的状态、提醒、启动器收藏、其他电脑（SyncSection.swift:78-114） | 便签 … 启动器收藏、**设置与快捷键最后**（SettingsWindow.cs:1859-1876） | 不一样：「设置与快捷键」仍排最后（SettingsWindow.cs:1894 AddSyncSettingsPart） |
| 片段那一类的名字 | 「片段和收藏」（Storage/SyncRecords.swift:44） | SettingsWindow.cs:1880 | 已补 |
| 各类的 ⓘ | 设置、翻译服务、提醒、启动器收藏四行是「短副标题 + ⓘ」（SyncSection.swift:78-107） | 全写进长副标题、没有 ⓘ（SettingsWindow.cs:1866-1886） | 不一样：各类仍全写进长副标题、没有短副标题 + ⓘ（SettingsWindow.cs:1878-1893） |
| 跟着的功能关着时那一句 | 「X关着，先不同步；到 设置 › 通用 › 功能 里打开就接着同步」（SyncSection.swift:347-353,341-344） | SettingsWindow.cs:1946 | 已补 |
| 其他电脑 | 名字（多久之前有改动）（SyncSection.swift:416-431） | 只列名字（SettingsWindow.cs:1878-1885） | 不一样（小）：其他电脑仍只列名字（SettingsWindow.cs:1897-1903） |
| 页脚（不加密） | SyncSection.swift:126-128 | SettingsWindow.cs:1889 | 已对 |

#### 通用 › 备份与导出导入（TransferSection）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 子页页头状态 | 同行尾（自动备份关着 / 没备成 / 还没有备份 / 今天 09:12）（GeneralTab.swift:532-536） | SettingsWindow.cs BuildGeneralSync / BuildGeneralBackup：`value.Text`（`13812078`） | 已补 |
| 分组 | 一组「导出与导入」：设置与数据、每天自动备份、已有的备份、另存一份到（SettingsTransfer.swift:68-110） | 两组「导出与导入」｜「每天自动备份」（SettingsWindow.cs:1254,1267） | 不一样：仍是「导出与导入」｜「每天自动备份」两组（SettingsWindow.cs:1272,1285） |
| 设置与数据：副标题 / ⓘ / 导出… 导入… | SettingsTransfer.swift:69-105 | SettingsWindow.cs:1255-1266 | 已对 |
| 每天自动备份 ⓘ | 「导入前也会先存一份，设置和快捷键导错了能换回去。不含密钥。」（SettingsTransfer.swift:118-121） | SettingsWindow.cs:1663（`13812078`） | 已补 |
| 已有的备份 + 从备份恢复 | SettingsTransfer.swift:127-144 | SettingsWindow.cs:1629-1666 | 已对 |
| 没备成的原因 | 橙字挂在「已有的备份」下面（SettingsTransfer.swift:139-141） | 顶替「另存一份到」的副标题（SettingsWindow.cs:1727-1734） | 不一样（小）：没备成的原因仍顶替「另存一份到」的副标题（SettingsWindow.cs:1752） |
| 另存一份到 ⓘ | 「再选一个文件夹（比如 iCloud 云盘里的），每天那份也存过去…片段、收藏、生词和便签原样写在里面。」（SettingsTransfer.swift:676-684） | 「比如 OneDrive 里的一个文件夹…片段、收藏和生词原样写在里面。」（SettingsWindow.cs:1736-1739） | 不一样：ⓘ 仍漏「便签」、开头不是 mac 那句（SettingsWindow.cs:1756-1758） |

#### 剪贴板

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 + 总开关 + 预览 | ClipboardTab.swift:42-46 | SettingsWindow.cs:2114-2116 | 已对 |
| 第一组：快捷键 › | ClipboardTab.swift:55 | SettingsWindow.cs:2116（AddFeatureToggle） | 已对 |
| 第一组：面板样式（列表 / 卡片） | ClipboardTab.swift:57-60 | — | 归块 1（PLAN-v44 A5） |
| 第一组：面板位置 | 缩略图 + ⓘ（ClipboardTab.swift:63-68） | SettingsWindow.cs:2282 | 已对 |
| 第一组：选中时原地展开预览 | ⓘ「关掉就是纯列表，一屏多露出几行。」（ClipboardTab.swift:69-76） | SettingsWindow.cs:2284-2290 | 已对 |
| 第一组：列表里直接显示图片 | 副标题「图片条目显示成一张小图，选中时原地放大」；ⓘ「关掉就和别的条目一样，行首一个小方块，一屏多露出几行。」（ClipboardTab.swift:77-85） | SettingsWindow.cs:2311-2319 | 已补 |
| 第一组：链接显示网页标题和图片 | ClipboardTab.swift:86-92 | SettingsWindow.cs:2300-2312 | 已对 |
| 「历史」组：功能关着变不变灰 | **不变灰**（管已有数据，ClipboardTab.swift:51,97-121） | SettingsWindow.cs:2151-2178（Ungated） | 已补 |
| 保留普通历史的档名 | 1 天 / 1 周 / 1 个月 / 3 个月 / 1 年 / 永久（ClipboardTab.swift:355-365） | SettingsWindow.cs:2154-2155 | 已补 |
| 保留普通历史 / 图片最多占用：下拉 + ⓘ + 改小先问 | ClipboardTab.swift:98-116,306-321 | SettingsWindow.cs:2137-2169 | 已对 |
| 图片当前占用 | 「普通 X · 留下的 Y」（ClipboardTab.swift:374-380） | 「普通图片约 N MB · 共 M 条」（SettingsWindow.cs:2174） | 不一样：仍写「普通图片约 N MB · 共 M 条」（SettingsWindow.cs:2193），没拆成「普通 X · 留下的 Y」 |
| 粘贴：用 Win+V 打开剪贴板 | — | SettingsWindow.cs:2183-2189 | 不跟：Windows 独有（MAC-DIFF 136） |
| 粘贴：单击条目直接粘贴 ⓘ | 「想先看内容用 ↑↓；⌘ 单击、⇧ 单击照常多选。」（ClipboardTab.swift:123-130） | SettingsWindow.cs:2214 | 已补 |
| 粘贴：默认粘贴为纯文本 | 副标题 ↩ / ⌥↩ + ⓘ（ClipboardTab.swift:131-137） | Enter / Shift+Enter（SettingsWindow.cs:2196-2202） | 已对（Windows 面板的键） |
| 隐私：不记录疑似密钥和银行卡号（变灰） | ClipboardTab.swift:141-143 | SettingsWindow.cs:2206-2212 | 已对 |
| 隐私：自动清空普通历史（下拉、不变灰） | ClipboardTab.swift:144-150,248-255 | SettingsWindow.cs:2214-2229；Core/SettingsChoices.cs:10 | 已对 |
| 隐私：立即清空普通历史… | 危险色按钮，是「隐私」框里的一行（ClipboardTab.swift:151-152） | 单独一颗按钮，在框外面（SettingsWindow.cs:2231-2264） | 不一样：「立即清空普通历史…」仍是框外单独一颗按钮（SettingsWindow.cs:2252-2285） |
| 不记录这些应用：组标题 + ⓘ | ClipboardTab.swift:173-176 | SettingsWindow.cs:2269-2270 | 已对 |
| 不记录这些应用：列表样子 | 框里一张列表 + 下面「+ −」小按钮条、⌫ 删（ClipboardTab.swift:154-172,385-396） | SettingsWindow.cs BuildExcludedApps：ReorderableList + ListEditBar（`8611b37d`） | 已补 |
| 高级：分组 | 「面板」（面板大小）｜「内容」（识字）两组带标题（ClipboardTab.swift:218-235） | SettingsWindow.cs:2340,2348 | 已补 |
| 高级：面板大小 / 识字 | ClipboardTab.swift:220-233 | SettingsWindow.cs:2320-2339 | 已对 |

#### 片段

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 + 总开关 | SnippetsTab.swift；SettingsWindow.swift:1000-1024 | SettingsWindow.Snippets.cs:25-26 | 已对 |
| 第一组：快捷键 › | SnippetsTab.swift:19-22 | SettingsWindow.Snippets.cs:26 | 已对 |
| 「关键词」组标题 | SnippetExpandSection.swift:115-118 | SettingsWindow.Snippets.cs `L10n.Id("snippets.keywords", "关键词")` | 已补（复查纠正：原来标「已对」，其实英文是单数 Keyword；capture `ad573671` 换成显式键 `snippets.keywords`，§8.4） |
| 演示舞台 | 「关键词」框里的第一行（SnippetExpandSection.swift:55-56） | SettingsWindow.Snippets.cs:43-47 | 已补 |
| 打关键词展开片段：副标题 | 「在任何 App 里…」（SnippetExpandSection.swift:57-58） | 「在任何程序里…」（SettingsWindow.Snippets.cs:46） | 已对 |
| 打关键词展开片段：ⓘ | 含「前面紧挨着字母或数字时不展开」「最近打的十几个字」「不上传」（SnippetExpandSection.swift:59-60） | 少前一句、「几个字」、没有「不上传」，多「「高级」里列的程序里」（SettingsWindow.Snippets.cs:55） | 不一样（小）：ⓘ 仍少「前面紧挨着字母或数字时不展开」「十几个字」「不上传」、多「「高级」里列的程序里」（SettingsWindow.Snippets.cs:77） |
| 去授权那一行 | SnippetExpandSection.swift:74-82 | — | 不适用（Windows 不用辅助功能授权） |
| 设了关键词的片段一行一条 | 左：关键词等宽字；右：片段叫法（次要字）、重复时前面橙字「重复」；不画 ›（SnippetExpandSection.swift:84-108） | 关键词常规字当标题、叫法当副标题；不重复时行尾有 ›（SettingsWindow.Snippets.cs:68-80；SettingsUi.cs:103-113） | 不一样：设了关键词的片段仍是关键词常规字当标题、叫法当副标题（SettingsWindow.Snippets.cs:88-98），没等宽 / 右次要字、去 › |
| 新建片段… | 一行，空时左边次要字「还没有片段设关键词」（SnippetExpandSection.swift:110-114） | SettingsWindow.Snippets.cs:107-113 | 已补 |
| 页脚：关键词重复 | 橙字（SnippetExpandSection.swift:119-131） | SettingsWindow.Snippets.cs:116-120 | 已补 |
| 页脚：安全输入 / 听不到键盘 | SnippetExpandSection.swift:153-174 | — | 不跟：Windows 没有这两种情况（Snippets.cs 文件头） |
| 高级：在这些应用里不展开片段（组标题 + ⓘ） | SnippetExpandSection.swift:213-219 | SettingsWindow.Snippets.cs:103-104 | 已对（ⓘ 后半句是 Windows 的行为） |
| 高级：名单样子 | 列表 +「+ −」（SnippetExpandSection.swift:184-212） | SettingsWindow.Snippets.cs:137 → BuildExcludedApps（`8611b37d`） | 已补 |

#### 启动器

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 + 总开关 + 预览 | LauncherTab.swift:52-53 | SettingsWindow.cs:2643-2645 | 已对 |
| 第一组：快捷键 ›、面板位置 | LauncherTab.swift:82-93 | SettingsWindow.cs:2645-2648 | 已对 |
| 「搜索」组标题 | 有（LauncherTab.swift:95-119） | SettingsWindow.cs 启动器第二组 `Section(T("搜索"))`（`13812078`） | 已补 |
| 空搜索框里列出常用 | 开关 + ⓘ（LauncherTab.swift:96-107） | SettingsWindow.cs:2652-2657 | 已对 |
| 搜索快捷指令 | LauncherTab.swift:109-116 | — | 不适用（PLAN-v28 不做） |
| 浏览器书签与历史：组标题 + ⓘ | LauncherTab.swift:120-125 | SettingsWindow.cs:2660 | 已对 |
| 浏览器那一行行首图标 | 16 pt 浏览器自己的图标（LauncherTab.swift:262-267） | 没有图标（SettingsWindow.cs:2932-2947） | 不一样：浏览器那一行仍没有 16 的浏览器图标（SettingsWindow.cs:2954-2975 AddBrowserRows） |
| 也搜浏览历史（子行、状态字） | 缩进 24（LauncherTab.swift:293-310） | MarkChild 缩 28（SettingsWindow.cs:2948-2985） | 已对 |
| 文件搜索一组 | 文件夹授权一行（LauncherTab.swift:126-142） | 索引位置 + Everything（SettingsWindow.cs:2673-2690） | 不跟：MAC-DIFF「启动器」 |
| 推进行：应用别名 › | 「应用别名」app.badge 指令色，小字「用顺手的名字搜索应用 / 已为 N 个应用设置别名」（LauncherTab.swift:144-151） | 「应用」+ 文件夹、隐藏的应用的摘要 + 行尾「N 个别名」（SettingsWindow.cs:2693-2694；LauncherApps.cs:21-39） | 不跟：Windows 这一页多了应用文件夹、隐藏的应用（PLAN-v18 D10） |
| 推进行：网页搜索与快捷链接 › | magnifyingglass 搜索色 + 摘要（LauncherTab.swift:152-158） | SettingsWindow.cs:2695-2696 | 已对 |
| 推进行：脚本命令 › 行尾 | 关 / n 个有问题 / n 个脚本（LauncherTab.swift:237-243） | Core/SettingsSummary.cs:127-130「{0} 个脚本」（`13812078`） | 已补 |
| 推进行：命令和别名 › 小字 | 「自带脚本」（ScriptsSection.swift:434-450） | 「自带的命令」（LauncherCommands.cs:37-58） | 不跟：MAC-DIFF（Windows 自带的是 C# 命令） |
| 启动器里的按键：ⓘ | 「能搜 App、系统设置、文件、书签、网址、路径、算式（也能换算单位和进制）和系统命令（lock、quit、kill 这些）。」（LauncherTab.swift:173-180） | SettingsWindow.cs:2725-2726 | 已补 |
| 高级：呼出时切到英文输入法、面板大小 | LauncherTab.swift:206-218 | SettingsWindow.cs:2709-2723 | 已对 |
| 高级：使用记录 | 组标题「使用记录」+ 危险按钮一行 + 页脚「「常用」和按使用习惯的排序会从头开始学，收藏不动。」（LauncherTab.swift:220-233） | 连在上一框里一张卡「使用记录 /「常用」和排序从头开始学」+ 按钮（SettingsWindow.cs:2724-2745） | 不一样：使用记录仍连在上一框里一张卡 + 按钮（SettingsWindow.cs:2770）；没断开成组、没组标题和页脚 |
| 功能关着变灰范围 | 页上除「高级…」外全灰；高级里使用记录不灰（LauncherTab.swift:181-182,219） | 同（SettingsWindow.cs:2645,2745） | 已对 |
| 块 3 要改的那几行 | — | — | 归块 3（只记，没细比） |

##### 启动器 › 应用别名

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | 「应用别名」+「给应用起个顺手的名字，在启动器里输入就能找到」，app.badge 指令色（AppAliasesPage.swift:29-31） | SettingsWindow.LauncherApps.cs:47（AddSubpageTitle + SubpageLook） | 已补 |
| 搜索框 + 页脚 | 「多个别名用逗号隔开，例如 wx, 聊天。原来的应用名仍可搜索，清空即可移除别名。」（AppAliasesPage.swift:33-43） | 「…原来的名字照样能搜，清空就是去掉别名。」（LauncherApps.cs:68-74） | 不一样（小）：页脚仍是「…原来的名字照样能搜，清空就是去掉别名。」（LauncherApps.cs:74） |
| 「应用 / 别名」列头 | 11 半粗（AppAliasesPage.swift:54-61） | 没有 | 缺 |
| 每行应用图标 20 | AppAliasesPage.swift:64-67 | 不画（LauncherApps.cs:51 ponytail） | 不一样：仍不画应用图标（LauncherApps.cs:51 ponytail） |
| 第二段页脚 | 「完整输入别名时优先显示对应应用；多个应用用了同一别名时按使用习惯排序。带参数的命令仍按命令处理。每个应用最多 256 字。」（AppAliasesPage.swift:85-88） | 另一套说法（LauncherApps.cs:179） | 不一样（小）：第二段页脚仍是另一套说法（LauncherApps.cs:180） |
| 列表框底色 | 分组框 | CardBackground 圆角 8（LauncherApps.cs:178） | 不一样（小）：仍是 CardBackground 圆角 8（LauncherApps.cs:179） |

##### 启动器 › 网页搜索与快捷链接

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头色块 | globe、搜索家族色（WebSearchPage.swift:26-31） | SettingsWindow.cs:2537 | 已补 |
| 页头那一句 | 空着「还没有」，否则摘要（同启动器页那一行）（WebSearchPage.swift:27-29） | SettingsWindow.cs:2537 | 已补 |
| 功能关着时整页变灰 | `.gated(by: .launcher)`（WebSearchPage.swift:61） | Subpages.cs:110-121 AddSubpageTitle 记 `_gateFeature`（`c546a132`） | 已补 |
| 一行：24 网站图标 / 种类色块 | WebSearchPage.swift:236-238 | 没有行首图标（SettingsWindow.cs:3069-3074） | 不一样：EngineRow 仍没有 24 的行首图标（SettingsWindow.cs:3045-3085） |
| 「+ −」条、空列表的猫和「添加…」 | WebSearchPage.swift:33-49 | SettingsWindow.cs:2589-2601 | 已对 |
| 有本地结果时也显示兜底搜索 | 和列表同一框（WebSearchPage.swift:50） | SettingsWindow.cs:2603-2609 | 已对 |
| 页脚 | 「…拖动调整顺序，搜索的关键词重复时用靠前的；点一行编辑。」（WebSearchPage.swift:54-57） | 多右键那句（SettingsWindow.cs:2610-2611） | 不一样（小）：页脚仍多「右键可以上移、下移和删除」（SettingsWindow.cs:2635） |

##### 启动器 › 脚本命令

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头色块 | terminal.fill、启动器色（SettingsSubpage.swift:74） | SettingsWindow.Scripts.cs:88 | 已补 |
| 页头那一句 | 关着「关」，开着同行尾（LauncherTab.swift:193-197） | Scripts.cs:88 `status.Text`（`c546a132`） | 已补 |
| 启动器关着时整页变灰 | `.gated(by: .launcher)`（LauncherTab.swift:199-200） | Subpages.cs:110-121 AddSubpageTitle 记 `_gateFeature`（`c546a132`） | 已补 |
| 启用脚本命令 ⓘ | 「从网上下载的脚本，第一次运行前会先给你看一眼全文。Kitty Tools 自带的大功能（便签、刘海岛这些）是插件，在 设置 › 插件 里添加。」（ScriptsSection.swift:52-57） | 讲文件类型（Scripts.cs:98） | 不一样：ⓘ 仍讲文件类型（Scripts.cs:98） |
| 开关关着时下面几行变灰 | `.disabled(!scriptsOn)` 整组（ScriptsSection.swift:147） | 只停用按钮，行不变淡（Scripts.cs:100-106） | 不一样（小）：开关关着仍只停用按钮、行不变淡（Scripts.cs:100-106） |
| 怎么写脚本 ›、让 AI 来写、脚本文件夹、还没有自己的脚本 | ScriptsSection.swift:62-114 | Scripts.cs:120-131 | 已对 |
| 其他文件夹 | 同一框里一行「其他文件夹 / 几台 Mac 共用的脚本文件夹，只读 + ⓘ +「添加文件夹…」」，加过的文件夹在它上面（ScriptsSection.swift:115-131） | 单独一个组标题 + 框外一颗「添加文件夹…」（Scripts.cs:133-163） | 不一样：「其他文件夹」仍是单独组标题 + 框外一颗「添加文件夹…」（Scripts.cs:133-165） |
| 把脚本文件拖进来导入 | ScriptsSection.swift:132,206-240 | — | 不跟：MAC-DIFF「脚本命令」 |
| 读不成的脚本 | 同一框里（ScriptsSection.swift:136-145） | 另一组「读不成的脚本」（Scripts.cs:169） | 不一样（小）：「读不成的脚本」仍是另一组（Scripts.cs:169） |
| 页脚 | 「脚本以你的身份运行、能用 Kitty Tools 已有的授权，只放信得过的。」（ScriptsSection.swift:148-150） | 同 + ⓘ（Scripts.cs:176-185） | 已对 |

##### 启动器 › 命令和别名

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | 「改在启动器里要打的词，关掉用不上的」，command 符号、指令色（LauncherCommandsSection.swift:287-289） | SettingsWindow.LauncherCommands.cs:167 | 已补 |
| 搜索框、筛选、只看开着的 | 搜索框一行，下面一行「分段 … 只看开着的」（LauncherCommandsSection.swift:145-159） | 三样挤一行（LauncherCommands.cs:169-184） | 不一样（小）：搜索框、分段、「只看开着的」仍挤一行（LauncherCommands.cs:169-184） |
| 筛选第三项 | 「自带脚本」 | 「自带的命令」（LauncherCommands.cs:174） | 不跟：同上 |
| 列头 | 整张表一行「名称 / 别名 / 快捷键 / 启用」，各组名是 11 半粗三级字（LauncherCommandsSection.swift:167-181,186-198） | 每组一个 14 号组标题 + 每组一行列头（LauncherCommands.cs:234-238,269-282） | 不一样：仍每组一个 14 号组标题 + 每组一行列头（LauncherCommands.cs:234-238,269-282） |
| 页脚 | 两种：平时一句；有冲突时换成说先后的那句（LauncherCommandsSection.swift:206-210） | 一句长的（LauncherCommands.cs:258-259） | 不一样（小）：页脚仍一句长的（LauncherCommands.cs:258-259） |
| 空着 | 「这里还没有」/「没有找到「x」」（LauncherCommandsSection.swift:203-205） | LauncherCommands.cs:247-249「这里还没有 / 没有找到「x」」（`13812078`） | 已补 |

#### 翻译

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 + 总开关 + 预览 | TranslateTab.swift:57-58 | SettingsWindow.Translate.cs:68-71 | 已对 |
| 第一组：快捷键 ›、浮窗位置（缩略图 + ⓘ） | TranslateTab.swift:100-113 | SettingsWindow.Translate.cs:71-73 | 已对 |
| 语言组（组标题 ⓘ、第一 / 第二语言下拉、同种互换） | TranslateTab.swift:115-133 | SettingsWindow.Translate.cs:76-82 | 已对 |
| 翻译服务组（ⓘ、列表、「+ −」） | TranslateTab.swift:134-148 | SettingsWindow.Translate.cs:86-117 | 已对（ⓘ 前半句 PLAN-v29 T5） |
| 行为：复制即译（三档下拉 + ⓘ） | TranslateTab.swift:151-158 | SettingsWindow.Translate.cs:126-133 | 已对 |
| 行为：自动复制译文 | TranslateTab.swift:159-163 | SettingsWindow.Translate.cs:134-138 | 已对 |
| 行为：截图翻译、截图翻译时复制识别出的原文 | 在「行为」里（TranslateTab.swift:164,364-386） | 在「高级…」里（SettingsWindow.Translate.cs:299-311） | 归块 3 |
| 查词与朗读 ›、翻译历史 › 的分组 | 两个框（查词与朗读跟着变灰；翻译历史单独一框不变灰）（TranslateTab.swift:166-186） | SettingsWindow.Translate.cs:140-146 | 已补 |
| 查词与朗读 › 行尾 | 系统词典开着「词典 · 真人美音」，关着只写发音（TranslateTab.swift:395-400） | 看「大模型按词典回答」开没开加「词典 · 」（Core/SettingsSummary.cs:120-124） | 不跟：Windows 没有系统词典，「词典 · 」挂在「大模型按词典回答」上（同一个意思） |
| 翻译浮窗里的按键：功能关着变灰 | 变灰（TranslateTab.swift:187-196） | SettingsWindow.Translate.cs:148-151 | 已补 |
| 翻译浮窗里的按键：ⓘ | 「⌘R 重新翻译；划词来的翻译可以「替换原文」。」（TranslateTab.swift:190） | SettingsWindow.Translate.cs:150-151 | 已补 |
| 翻译浮窗里的按键：副标题 | 「↩ 翻译，⌘1–9 复制结果，⌘Y 看历史」 | 「Enter 翻译，Ctrl+1–9 复制结果，Ctrl+H 看历史」 | 已对（Windows 浮窗的键） |
| 查词与朗读：页头那一句 | 同行尾（「词典 · 真人美音」）（TranslateTab.swift:220-223） | Translate.cs:162 `SettingsSummary.Lookup(...).Text`（`13812078`；行尾的口径见上一行） | 已补 |
| 查词与朗读：组标题 | 「查词」「朗读」两组（TranslateTab.swift:239-241,281-283） | SettingsWindow.Translate.cs:166,172 | 已补 |
| 查词：系统词典的释义 / 打开「词典」 | TranslateTab.swift:225-238 | — | 不适用（MAC-DIFF「翻译」） |
| 查词：大模型按词典回答 | 标题「查单个词时大模型按词典回答（读音、词性、例句）」，ⓘ 在系统词典那行 | 标题 + 副标题「读音、词性、例句」+ 那句 ⓘ（SettingsWindow.Translate.cs:161-165） | 已对（mac 那行 ⓘ Windows 没有落脚处） |
| 朗读：英文单词发音（下拉 + 副标题 + ⓘ） | TranslateTab.swift:244-252 | SettingsWindow.Translate.cs:167-181 | 已对 |
| 朗读：朗读速度 控件 | 横排单选（TranslateTab.swift:255-271） | SettingsWindow.Translate.cs:190-195 | 已补 |
| 朗读：朗读速度 副标题 | 「原文、译文和单词的小喇叭都按它读，练听力可以放慢」（TranslateTab.swift:277） | SettingsWindow.Translate.cs:190（副标题照 mac；ⓘ 留着是 Windows 的差别） | 已补 |
| 翻译历史：页头那一句 | 同行尾（关 / 不限 / 最多 5000 条）（TranslateTab.swift:290-293） | Translate.cs:204 `value.Text`（`13812078`） | 已补 |
| 翻译历史：记录、最多保留（分段 + ⓘ、关着灰）、导出和清空 | TranslateTab.swift:294-318 | SettingsWindow.Translate.cs:199-230 | 已对（Windows「导出和清空」多一个副标题「CSV、Anki 或生词本」，小） |
| 翻译历史：变灰规则（只有「记录翻译历史」跟着功能） | TranslateTab.swift:295-296 | SettingsWindow.Translate.cs:196-229 | 已对 |
| 高级：译文字号 | 组标题「译文字号」，行名「大小」（滑块 + %），预览卡在行**下面**、都在框里（TranslateTab.swift:324-348） | SettingsWindow.Translate.cs:293-295 | 已补（复查纠正：原来标「已补」，预览卡在框外；translate `cf522ca7`，§8.5） |
| 高级：滑块范围 | 0.8–1.6 步 0.1（Translate/TranslateCoordinator.swift:785） | 0.8–1.6 步 0.1（SettingsWindow.Translate.cs:261-266） | 已对 |
| 高级：面板大小 ⓘ | 「…拖下边改最高多高（内容少时照样变矮）。」（TranslateTab.swift:351） | Translate.cs:300（`13812078`） | 已补 |
| 高级：接换行 | 一行开关（TranslateTab.swift:356-357） | 标题 + 副标题（SettingsWindow.Translate.cs:293-297） | 已对 |
| 高级：第二组断开 | 译文字号｜面板大小 + 接换行（TranslateTab.swift:349-359） | SettingsWindow.Translate.cs:296-297 | 已补 |

### 7.5 截图、录制、便签、提醒、状态屏、插件、快捷键、速查表、关于、欢迎引导


状态按 HEAD 5e1f9b18 复核过「不一样 / 缺」的行（已补的行 Windows 列换成该提交里的 文件:行；未复核的行原样保留）。

- mac：`refs/heads/macos`（d124b644），文件名省略 `macos/KittyTools/Settings/`。
- Windows：worktree `kitty-win-v38-settings`，文件名省略 `windows/KittyTools/Settings/`。**行号按已提交的 HEAD `36e4b794`**（比交代的 f855f9e6 多两个提交：`31bf8ee0` 有序列表连框 +「+ −」、`36e4b794` 演示舞台细节）。核对时 worktree 里另有一批**未提交**的改动正在改这些页（16 个文件），表里碰到的标了「worktree 未提交的改动里已改」。
- 状态只用：已对 / 缺 / 不一样 / 不跟：原因 / 不适用 / 归块 N。「P8」= PLAN-v20 P8（Windows 便签、提醒、状态屏照旧是功能，PLAN-v44 §2-2）。

#### 截图（ScreenshotTab.swift ↔ SettingsWindow.cs BuildScreenshot）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头：40 色块 + 标题 + 功能那一句 + 右边总开关 | ScreenshotTab.swift:61；SettingsWindow.swift:1000-1024 | SettingsWindow.cs:3288、5225 | 已对 |
| 实时预览钉在页头下，功能关着退灰 | ScreenshotTab.swift:64 | SettingsWindow.cs:3289 | 已对（只变淡：PLAN-v44 §2-8） |
| 第一组第一行「快捷键 ›」（键帽、功能关着变灰） | ScreenshotTab.swift:107 | SettingsWindow.cs:3290、834 | 已对 |
| 第一组「截完图放哪」三张缩略图、名字、ⓘ | ScreenshotTab.swift:110-121；Prefs.swift:1089-1095 | SettingsWindow.cs:3313-3326 | 已对（ⓘ 里晾衣绳的触发换成屏幕最上沿：MAC-DIFF PLAN-v35） |
| 随选项换的那句：角落 | ScreenshotTab.swift:255 | SettingsWindow.cs:3332 | 已对 |
| 随选项换的那句：晾衣绳 | ScreenshotTab.swift:256「挂到屏幕顶上的绳子上，最多 8 张」 | SettingsWindow.cs:3331「挂到屏幕顶上那一排…」 | 归块 4 |
| 随选项换的那句：都不要 | ScreenshotTab.swift:257「只在右下角闪一下，照样进历史」 | SettingsWindow.cs:3330「截完不出缩略图，照样进历史」 | 已补（capture `ad573671`，§8.7） |
| 晾衣绳 + 历史关着时的橙字「去打开」 | ScreenshotTab.swift:123-135（组里一行） | SettingsWindow.cs:3296-3312（框外一行） | 归块 4 |
| 「快速保存到」单独一组、功能关着照常能改 | ScreenshotTab.swift:139-145 | SettingsWindow.cs:3362,3374,3400（三组，空隙 Border） | 已补 |
| 「快速保存到」副标题 | ScreenshotTab.swift:141「录屏、录音也存这里」 | SettingsWindow.cs:3345「Ctrl+S 存到这里」 | 不跟：截图、录制的保存位置分开（MAC-DIFF） |
| 「快速保存到」ⓘ | ScreenshotTab.swift:142 | SettingsWindow.cs:3371-3372 | 已补 |
| 保存行控件：文件夹符号 + 名字（悬停完整路径）+ 选过时「恢复默认」+「更改…」 | ScreenshotTab.swift:572-623 | SettingsWindow.cs:3771-3825 | 已对 |
| 「截图拷贝为」分段、副标题随 JPG / PNG 换、ⓘ | ScreenshotTab.swift:148-162 | SettingsWindow.cs:3353-3362 | 已对 |
| 「截图圆角」控件 | ScreenshotTab.swift:169-181 滑块 0–24 步 2 + 右边「N 点 / 直角」读数 | SettingsWindow.cs:3364 下拉（0/4/…/24） | 不一样：截图圆角仍是下拉（SettingsWindow.cs:3392），没换成滑块 + 读数 |
| 「截图圆角」副标题 | ScreenshotTab.swift:247-250 随「窗口截图带阴影」换两句 | SettingsWindow.cs:3392-3394 | 已补 |
| 「截图圆角」ⓘ | ScreenshotTab.swift:166 | SettingsWindow.cs:3399 | 已补 |
| 「截图时播放快门声」：试听钮（关着灰）+ 开关 + ⓘ | ScreenshotTab.swift:187-200 | SettingsWindow.cs:3372-3387 | 已对（ⓘ 里系统条件换成 Windows 的） |
| 「截图历史 ›」推进行（24 色块、行尾「30 天 · 2 GB / 关」、功能关着照常能点） | ScreenshotTab.swift:205-214 | SettingsWindow.cs:3391-3393 | 已对 |
| 按键一行副标题 | ScreenshotTab.swift:220「拖动框选，数字键换标注工具，↩ 拷贝」 | SettingsWindow.cs:3426-3427 | 已补 |
| 「改按键」+「截图里的快捷键…」 | ScreenshotTab.swift:224-233 | SettingsWindow.cs:3398-3401 | 已对 |
| 页底右边「高级…」 | ScreenshotTab.swift:236-239 | SettingsWindow.cs:3402；Sidebar.cs:506 | 已对 |
| 子页页头状态 | ScreenshotTab.swift:268-271（「30 天 · 2 GB」/「关」） | SettingsWindow.cs:3441 | 已补 |
| 子页「保留截图历史」开关、副标题 | ScreenshotTab.swift:273-280 | SettingsWindow.cs:3416-3428 | 已对 |
| 同上 ⓘ | ScreenshotTab.swift:275 | SettingsWindow.cs:3428 | 不一样：ⓘ 仍多「钉过的图」（SettingsWindow.cs:3459） |
| 同上：截图功能关着时 | 子页内容不套 gated，照常能拨 | SettingsWindow.cs:3447-3466（Ungated） | 已补 |
| 「保留」「最多占用」两个选项、改小先问 | ScreenshotTab.swift:282-294、90-98 | SettingsWindow.cs:3431-3463 | 已对 |
| 同上：缩进 | 和开关同一列 | SettingsWindow.cs:3466-3489（已无 MarkChild） | 已补 |
| 打开 / 清空那一行 | ScreenshotTab.swift:295-302 没有标题，左「打开截图历史…」右危险色「现在清空…」 | SettingsWindow.cs:3492-3532（框里一行，左「打开截图历史…」右「现在清空…」） | 已补 |
| 清空确认（标题、正文、「清空」） | ScreenshotTab.swift:85-89 | SettingsWindow.cs:3480-3490 | 已对 |
| 页脚「超过保留期或占用时先删最旧的…」 | ScreenshotTab.swift:304 | SettingsWindow.cs:3503 | 已对 |
| 子页最后「恢复默认」 | SettingsSubpage.swift:126-137 | Subpages.cs:114-126 | 已对 |
| 高级 · 分组 | ScreenshotTab.swift:318-374 三组：JPG + 1 倍 ｜ 指针 + 桌面图标 ｜ 阴影 + 延时 | SettingsWindow.cs:3555-3556,3565（三组） | 已补 |
| 高级「存成 JPG」 | ScreenshotTab.swift:319-326 | SettingsWindow.cs:3512-3517 | 已对 |
| 高级「Retina 屏按 1 倍大小存」 | ScreenshotTab.swift:327-334 | SettingsWindow.cs:3518-3523「高缩放的屏按 100% 大小存」 | 不跟：MAC-DIFF 第 6 批 |
| 高级「截图带上鼠标指针」 | ScreenshotTab.swift:338-342 | SettingsWindow.cs:3524-3530 | 已对 |
| 高级「隐藏桌面图标」ⓘ | ScreenshotTab.swift:345 | SettingsWindow.cs:3263-3270 | 不跟：ⓘ 写的是 Windows 的做法（截图页、录制页同一个开关；没有访达那半句） |
| 高级「窗口截图带阴影」ⓘ | ScreenshotTab.swift:357-358 | SettingsWindow.cs:3537 | 不跟：Windows 的窗口阴影截法不同（WindowShadowShot 单独抓那一扇窗口），照 mac 原句会说错 |
| 高级 延时截图：行名 | ScreenshotTab.swift:365「延时截图倒数」 | SettingsWindow.cs:3573 | 已补 |
| 高级 延时截图：副标题 | ScreenshotTab.swift:365「从菜单栏、启动器或自己设的快捷键开始」 | SettingsWindow.cs:3573 | 已补 |
| 高级 延时截图：控件 | ScreenshotTab.swift:368-370 下拉 | SettingsWindow.cs:3573（AddCombo） | 已补 |
| 高级 延时截图：ⓘ | ScreenshotTab.swift:366 | SettingsWindow.cs:3545「用来截悬停才出来的提示、展开的菜单。」 | 不一样（小）：ⓘ 仍少「倒数时按 Esc 或点 ✕ 取消，点数字马上截」（SettingsWindow.cs:3578） |
| 高级 第四组组标题 | ScreenshotTab.swift:375 没有 | SettingsWindow.cs:3582（空隙，没有组标题） | 已补 |
| 高级「框选时显示操作提示」ⓘ | ScreenshotTab.swift:378 | SettingsWindow.cs:3554 | 不跟：ⓘ 写的是 Windows 提示的实际行为（关掉后被挡下时那句照样出） |
| 高级 放大镜三张缩略图、名字 | ScreenshotTab.swift:384-391；Prefs.swift:1109-1117 | SettingsWindow.cs:3556-3568 | 已对 |
| 高级 放大镜随选项换的那句 | ScreenshotTab.swift:678-683 | SettingsWindow.cs:3591 | 已补 |
| 高级 放大镜 ⓘ | ScreenshotTab.swift:386 | SettingsWindow.cs:3559 | 不跟：Windows 的实际行为（C 不取色时也不结束截图），多说半句 |
| 高级 工具栏位置 靠右那句 | ScreenshotTab.swift:394「贴着选区右边，松手处就是 ✓」 | SettingsWindow.cs:3603 | 已补 |
| 高级 工具栏位置 ⓘ、选项 | ScreenshotTab.swift:395-398 | SettingsWindow.cs:3570-3571 | 已对 |
| 高级「框选时保持屏幕原色」ⓘ | ScreenshotTab.swift:403 | SettingsWindow.cs:3584 | 不跟：Windows 保持原色的范围（选区外也不压暗）照实写 |
| 高级「悬停时识别」三项下拉、副标题 | ScreenshotTab.swift:412-426 | SettingsWindow.cs:3586；Core SettingsChoices.cs:29 | 已对 |
| 高级「悬停时识别」ⓘ | ScreenshotTab.swift:415 | SettingsWindow.cs:3602 | 不跟：多「截图翻译、识字不认」是 Windows 的实际行为 |
| 高级 没授权时「辅助功能」一行 | ScreenshotTab.swift:427-432 | — | 不适用：UIA 不要授权 |
| 高级 钉图 / 识字的分组 | ScreenshotTab.swift:435-465 两组、没有组标题 | SettingsWindow.cs:3638,3646（两组，无组标题） | 已补 |
| 高级「钉图上的字可以直接选」ⓘ | ScreenshotTab.swift:438 | SettingsWindow.cs:3611 | 不跟：Windows 钉图上多 Ctrl+A、右键菜单，照实写 |
| 高级「识字后接换行」ⓘ | ScreenshotTab.swift:449 | SettingsWindow.cs:3618 | 已对（「识字和截图翻译都看这个」：MAC-DIFF 识字接行） |
| 高级 接换行下面的实时对照块 | ScreenshotTab.swift:455、649-674 | — | 缺 |
| 高级「空闲时释放识字模型」 | ScreenshotTab.swift:456-463 | — | 不适用：识字是系统组件 |

#### 录制（RecordTab.swift ↔ SettingsWindow.cs BuildRecord）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头（「录屏和录音」+ 总开关） | SettingsWindow.swift:1000-1024 | SettingsWindow.cs:3634 | 已对 |
| 实时预览 | RecordTab.swift:36 | SettingsWindow.cs:3635 | 已对 |
| 「快捷键 ›」单独一组 | RecordTab.swift:46-49 | SettingsWindow.cs:3636 | 已对 |
| 「录屏」组标题 | RecordTab.swift:84 | SettingsWindow.cs:3640-3642 | 已对（Win10 黄框写在组标题 ⓘ：MAC-DIFF） |
| 「清晰度」分段 | RecordTab.swift:52-62 | SettingsWindow.cs:3643 | 已对 |
| 「清晰度」随选项换的那句 | RecordTab.swift:195-200（原始「和屏幕一样清楚，文件大一些」/ 标准「标准：文件小一半，小字糊一些」） | SettingsWindow.cs:3680-3690 | 已补 |
| 「清晰度」ⓘ | RecordTab.swift:54 | SettingsWindow.cs:3649 | 已对（长边 1920：MAC-DIFF） |
| 「开始前倒数」下拉三项 | RecordTab.swift:63-69 | SettingsWindow.cs:3651-3658 | 已对 |
| 「显示光标」 | RecordTab.swift:70-72 | SettingsWindow.cs:3659-3666 | 已对 |
| 「显示按键」开关 | — | SettingsWindow.cs:3669-3681 | 不跟：Windows 先做的（MAC-DIFF） |
| 「显示按键时」分段 | RecordTab.swift:74-82 | SettingsWindow.cs:3682-3690 | 已对 |
| 「显示按键时」ⓘ | RecordTab.swift:74 | SettingsWindow.cs:3689 | 不跟：Windows 多半句提醒（全部按键会录进打的字） |
| 「系统声音」「麦克风」开关 | — | SettingsWindow.cs:3691-3704 | 不跟：MAC-DIFF 设置改版 |
| 「录音」组 +「来源」三张缩略图 | RecordTab.swift:86-96 | SettingsWindow.cs:3706-3719 | 已对 |
| 「来源」随选项换的那句 | RecordTab.swift:209-215 | SettingsWindow.cs:3751 | 已补 |
| 「来源」ⓘ | RecordTab.swift:89「录系统声音时菜单栏会出现屏幕录制指示；录着时锁屏会停止。」 | SettingsWindow.cs:3710 | 不跟：Windows 录音来源的规则不同（分开设、麦克风不可用时改录系统声音），照实写；MAC-DIFF 已有 |
| 「保存到」一组、功能关着能改 | RecordTab.swift:99-104 | SettingsWindow.cs:3721-3728 | 已对 |
| 「保存到」副标题 | RecordTab.swift:101「…是同一个」 | SettingsWindow.cs:3727「…分开」 | 不跟：MAC-DIFF |
| 「保存到」ⓘ | RecordTab.swift:102 | SettingsWindow.cs:3728 | 已对 |
| 「麦克风」选单（录屏录音共用） | RecordTab.swift:106-120 | SettingsWindow.cs:3730 | 归块 5 |
| 「录屏和录音的按键」副标题 | RecordTab.swift:124 | SettingsWindow.cs:3734 | 已对 |
| 同上 ⓘ | RecordTab.swift:125「框选和截图一样，双击选区也开始，Esc 取消。」 | SettingsWindow.cs:3776-3777 | 已补 |
| 「高级…」 | RecordTab.swift:132-135 | SettingsWindow.cs:3735 | 已对 |
| 高级 组标题「录屏」「录音」 | RecordTab.swift:173-175、186-188 | SettingsWindow.cs:3786,3803 | 已补 |
| 高级「帧率」 | RecordTab.swift:154-161 | SettingsWindow.cs:3742-3749 | 已对 |
| 高级「编码」 | RecordTab.swift:162-172 | — | 不跟：MAC-DIFF（没有 HEVC） |
| 高级「显示点按」 | — | SettingsWindow.cs:3750-3756 | 不跟：Windows 先做的 |
| 高级「隐藏桌面图标」 | 只在 截图 › 高级 | SettingsWindow.cs:3757 录制 › 高级也一份 | 不跟：Windows 截图页、录制页各一行同一个开关（PLAN-v11 F6，录屏也用） |
| 高级「按快捷键后立即开始录音」 | RecordTab.swift:178-185 | SettingsWindow.cs:3758-3764 | 已对（「点 ●」→「点「开始」」：MAC-DIFF 录制条） |
| GIF、修剪、录音选麦克风 | — | — | 归块 5 |

#### 便签（NotesTab.swift ↔ SettingsWindow.Notes.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | NotesTab.swift:61（插件：只有标题） | Notes.cs:25（功能：一句 + 总开关） | 不跟：P8 |
| 没有「快捷键 ›」 | — | Notes.cs:26（便签没有主快捷键，不出） | 已对 |
| 「便签这次用不了」橙字卡 | 没有（只把导出 / 导入停用） | Notes.cs:28-31 | 不跟：Windows 便签库打不开时多一张橙字卡说一声（mac 只停用导出导入） |
| 组标题「便签」 | NotesTab.swift:111-113 | Notes.cs:41 | 已对 |
| 「正文字号」4 档横排单选 | NotesTab.swift:85-90 | Notes.cs:42-44 | 已对 |
| 「行距」 | NotesTab.swift:91-94 | Notes.cs:46-48 | 已对 |
| 「Markdown 样式」副标题、ⓘ | NotesTab.swift:96-103 | Notes.cs:49-51 | 已对 |
| 「打开全部便签」那一行在第一组 | NotesTab.swift:104-110（「便签」组最后一行） | SettingsWindow.Notes.cs:56-57 | 已补 |
| 同上：行的样子 | 标题「全部便签」+ 副标题，右边按钮「打开全部便签…」 | SettingsWindow.Notes.cs:56 | 已补 |
| 同上：副标题 | NotesTab.swift:108「看、改、搜索、归档便签，找回删掉的」 | SettingsWindow.Notes.cs:56 | 已补 |
| 「屏幕边缘 ›」色块、行尾「开着 · 右边 / 关」 | NotesTab.swift:114-123、73-77 | Notes.cs:56；Core SettingsSummary.cs:133 | 已对（分组见上两行） |
| 「数据」组标题 + ⓘ | NotesTab.swift:150-155 | Notes.cs:59-61 | 已对 |
| 「导出为 Markdown」 | NotesTab.swift:127-134 | Notes.cs:62-64 | 已对 |
| 「从 Markdown 导入」 | NotesTab.swift:135-141 | Notes.cs:65-68 | 已对（两项小菜单：MAC-DIFF） |
| 「便签的按键」在「数据」组里 | NotesTab.swift:142-149 | SettingsWindow.Notes.cs:72 | 已补 |
| 管数据的功能关着照常能用 | NotesTab.swift:126-149 | Notes.cs:59-68（Ungated） | 已对 |
| 「关于这个插件」 | NotesTab.swift:157 | — | 不跟：P8 |
| 屏幕边缘子页 页头状态 | NotesTab.swift:166、73-77 | SettingsWindow.Notes.cs:84 | 已补 |
| 子页预览钉在页头下 | NotesTab.swift:167 | Notes.cs:86 | 已对 |
| 子页第一组：组标题 / 长说明放哪 | NotesTab.swift:290-299 没有组标题，长说明在「在屏幕边缘显示便签」的 ⓘ | SettingsWindow.Notes.cs:96-97 | 已补 |
| 「在屏幕边缘显示便签」副标题 | NotesTab.swift:292 | Notes.cs:98 | 已对 |
| 「位置」缩略图（左在前）、那句 | NotesTab.swift:302-309 | Notes.cs:117-120 | 已对 |
| 「显示器」（一块屏不出） | NotesTab.swift:310-318 | Notes.cs:121-145 | 已对 |
| 「样式」随选项换的那句 | NotesTab.swift:321「每张标签上写着标题」/「只有一排纸色，更省地方」 | SettingsWindow.Notes.cs:154 | 已补 |
| 「大小」随选项换的那句 | NotesTab.swift:331、434-440（三句） | SettingsWindow.Notes.cs:159-160 | 已补 |
| 「感应范围」 | NotesTab.swift:337-342 | Notes.cs:156-158 | 已对 |
| 「一直展开」「不显示药丸」（一直展开时灰） | NotesTab.swift:343-353 | Notes.cs:162-172、184-187 | 已对 |
| 「悬停预览」（悬停即打开时灰） | NotesTab.swift:354-359 | Notes.cs:173-174、189-192 | 已对 |
| 「悬停即打开」副标题 | NotesTab.swift:362「鼠标在标签上停一下就打开，不用点」 | SettingsWindow.Notes.cs:183 | 已补 |
| 「盖在全屏程序上」 | NotesTab.swift:365-369 | Notes.cs:193-194 | 已对 |
| 「便签大小」 | NotesTab.swift:370-376 | Notes.cs:195-197 | 已对 |
| 总开关关着下面停用 | NotesTab.swift:378 | Notes.cs:198-212 | 已对 |
| 子页「恢复默认」 | SettingsSubpage.swift:126-137 | Subpages.cs:114-126 | 已对 |

#### 提醒（RemindersTab.swift ↔ SettingsWindow.Reminders.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | RemindersTab.swift:31（插件：只有标题） | Reminders.cs:27（功能：一句 + 总开关） | 不跟：P8 |
| 组标题「提醒」ⓘ | RemindersTab.swift:87「点一行编辑，右边的开关暂停或打开那一条。一次性的提醒点了「知道了」就从列表里拿掉。」 | Reminders.cs:69-70（拖动、右键、示例默认关着…） | 不跟：Windows 的列表多右键菜单（上移、下移、删除），ⓘ 多说这一句 |
| 空列表：猫 +「还没有提醒」+ 一句 + 两颗淡粉按钮，「+ −」藏起来 | RemindersTab.swift:67-77 | Reminders.cs:71-84 | 已对；「新建提醒」那半复查纠正：原来写「先进列表，MAC-DIFF 第 8 批 E1」，mac 其实不先存——notes `3e96ecc9` 改成第一次改动才进列表（§8.8） |
| 列表行：表情 / 色块、标题、摘要、开关 | RemindersTab.swift:220-254 | Reminders.cs:155-200 | 已对 |
| 列表行行尾 › | RemindersTab.swift:245 | Reminders.cs:183-185（有开关的卡不画箭头） | 不一样：有开关的列表行仍没有行尾 ›（Reminders.cs 的 ReminderRow） |
| 列表连一框 + 下面「+ −」 | RemindersTab.swift:79-84 | Reminders.cs:90、113 | 已对（31bf8ee0） |
| 满了的页脚 | RemindersTab.swift:92 | Reminders.cs:118 | 已对 |
| 「图标」组 + 自动下载动画表情 | RemindersTab.swift:94-98 | Reminders.cs:122-123 | 已对 |
| 「到点之后」组标题 ⓘ | RemindersTab.swift:108-112 | Reminders.cs:126-127 | 不跟：多出的两句是 Windows 的实际行为（状态屏里到点、录屏录音时降级） |
| 「「稍后」推多久」副标题 | RemindersTab.swift:104「提醒到点后点「稍后」，过这么久再提醒一次」 | SettingsWindow.Reminders.cs:128-129 | 已补 |
| 同上 ⓘ | 没有 | SettingsWindow.Reminders.cs:128-135（已无 ⓘ） | 已补 |
| 选项 5 / 10 / 15 / 30 分钟 | Reminders/Reminder.swift:200 | Core Reminder.cs:198 | 已对 |
| 「专注模式」一组 | RemindersTab.swift:271-335 | — | 不跟：MAC-DIFF「提醒不认专注模式」（其中「开会、通话时也算」归块 7） |
| 「关于这个插件」 | RemindersTab.swift:118 | — | 不跟：P8 |

#### 状态屏（StatusScreenTab.swift ↔ SettingsWindow.StatusScreen.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头一句「拦住键盘鼠标的全屏告示」 | SettingsWindow.swift:217 | StatusScreen.cs:22 | 已对（多的总开关：P8 不跟） |
| 「权限」组（辅助功能，缺时在最上） | StatusScreenTab.swift:84-85、154-155 | — | 不适用：拦输入不要授权 |
| 组标题「状态」ⓘ（两种说法） | StatusScreenTab.swift:40-45「拖动调整顺序，点一行编辑。…」 | StatusScreen.cs:56-58「点一行编辑，拖动调整顺序，右键能上移、下移和删除。…」 | 不跟：同提醒，Windows 多右键菜单 |
| 列表行（表情、标题、摘要、›） | StatusScreenTab.swift:303-331 | StatusScreen.cs:175 | 已对 |
| 列表连框 +「+ −」、至少留一个 | StatusScreenTab.swift:88-94 | StatusScreen.cs:62、83 | 已对 |
| 满了的页脚 | StatusScreenTab.swift:100 | StatusScreen.cs:85-88 | 已对 |
| 「进入」组：说明放组标题 ⓘ | StatusScreenTab.swift:108-110 | SettingsWindow.StatusScreen.cs:92-93 | 已补 |
| 「按快捷键直接进入…」副标题 | StatusScreenTab.swift:105「关着时，按快捷键先出一排预览卡片，选一个再进」 | SettingsWindow.StatusScreen.cs:94 | 已补 |
| 「动画」组标题没有 ⓘ | StatusScreenTab.swift:122-124 | SettingsWindow.StatusScreen.cs:103 | 已补 |
| 「告示上的动画」副标题 | StatusScreenTab.swift:113 | StatusScreen.cs:103 | 已对 |
| 「告示上的动画」ⓘ | StatusScreenTab.swift:114「屏幕边上也不冒眼睛；标题照样晃一下。系统设置里打开了「减弱动态效果」时，这些动画都不做，标题也不晃。」 | SettingsWindow.StatusScreen.cs:104-111 | 已补 |
| 「自动下载动画表情」 | StatusScreenTab.swift:120 | StatusScreen.cs:110 | 已对（副标题「系统表情」：MAC-DIFF） |
| 「退出」组标题 ⓘ | StatusScreenTab.swift:142-148 | SettingsWindow.StatusScreen.cs:114-116 | 已补 |
| 「怎么退出」+ 速查表按钮 | StatusScreenTab.swift:126-134 | StatusScreen.cs:114-115 | 已对（托盘点一下退出：MAC-DIFF 第 1 批） |
| 「有人碰…时显示怎么退出」副标题 | StatusScreenTab.swift:137 一句（含「键盘上没有 Esc 键的别关」），没 ⓘ | SettingsWindow.StatusScreen.cs:119-120 | 已补 |
| 「退出密码」三态 | StatusScreenTab.swift:168-203 | StatusScreen.cs:400-430 | 已对 |
| 页脚「状态屏是告示加防误触，不是安全措施。」 | StatusScreenTab.swift:150 | StatusScreen.cs:126 | 已对 |
| 「关于这个插件」 | StatusScreenTab.swift:156 | — | 不跟：P8 |

#### 插件页（PluginsPage.swift / PluginIntroPage.swift / PluginSections.swift ↔ SettingsWindow.KeepAwake.cs BuildPluginsPage）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | PluginsPage.swift:82-87 拼图色块 +「插件」+「添加了 N 个，共 M 个」 | SettingsWindow.KeepAwake.cs:219 | 已补 |
| 分节 | PluginsPage.swift:72-78、89-98「已添加」在上，没添加的按用途分组（Plugin.swift:34-61），空节不画 | KeepAwake.cs:215-217 一节「全部插件」，添加了的排前 | 不一样：仍是一节「全部插件」，添加了的排前（KeepAwake.cs:220-222） |
| 说明放哪 | PluginsPage.swift:113-114 最后一组页脚 | KeepAwake.cs:215-216 组标题 ⓘ（多「从旧版升级上来的…」） | 不一样：说明仍是组标题 ⓘ、多「从旧版升级上来的…」（KeepAwake.cs:221） |
| 一行的样子 | PluginsPage.swift:177-224 28 色块；名字 +「新」/ 橙字「要授权」；一句（一行截断）；没添加的品牌粉「添加」；最后 › | KeepAwake.cs:232-238 20 色块；「已添加」标签；三行说明（blurb + 授权 + 后台）；「添加 / 移除」 | 不一样：行仍是 20 色块 +「已添加」标签 + 三行说明 +「添加 / 移除」钮（KeepAwake.cs:223-240） |
| 点一行 | 没添加 → 介绍页；添加了 → 设置页 | KeepAwake.cs:236 只有添加了的能点 | 不一样：仍只有添加了的能点进去（KeepAwake.cs:238） |
| 「添加」之后换到它的设置页 | PluginsPage.swift:54-59 | KeepAwake.cs:224-230 | 已对 |
| 行上的「移除」 | 没有（在插件页底） | KeepAwake.cs:222 | 不一样：行上仍有「移除」按钮（KeepAwake.cs:226） |
| 介绍页（添加那一行、能做什么、怎么用 + 全局动作、要的授权、关于） | PluginIntroPage.swift:43-115 | — | 缺（Windows 没 pluginPoints / pluginHowTo 声明） |
| 页底两行推进行「功能」「脚本命令」 | PluginsPage.swift:99-112 | SettingsWindow.KeepAwake.cs:248-253 | 已补 |
| 搜索 / 启动器带过来描两秒 | PluginsPage.swift:118-127 | KeepAwake.cs:245-275 | 已对 |
| 插件页底「关于这个插件」（后台、同步、「X插件」+「移除」） | PluginSections.swift:76-126 | KeepAwake.cs:195-207 组标题「插件」+ 一行「移除「X」插件」 | 不一样：各插件页底仍是组标题「插件」+ 一行「移除「X」插件」（KeepAwake.cs:161,196-209 AddPluginRemove） |
| 插件页「权限」组 | PluginSections.swift:13-64 | — | 不适用（除睡眠关蓝牙外都不要授权） |
| 插件页顶上没有「启用」、‹ 回插件页 | — | KeepAwake.cs:28 等 | 已对 |

#### 保持唤醒（KeepAwakeTab.swift ↔ SettingsWindow.KeepAwake.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头只有标题 | SettingsWindow.swift:1014 | KeepAwake.cs:29 | 已对 |
| 「现在」组标题 ⓘ | KeepAwakeTab.swift:57-59 | SettingsWindow.KeepAwake.cs:32-33 | 已补 |
| 「现在」行名 | KeepAwakeTab.swift:48「保持唤醒中 / 没在保持唤醒」 | KeepAwake.cs:34「保持唤醒」 | 不一样：行名仍是「保持唤醒」（KeepAwake.cs:35） |
| 「现在」副标题 | KeepAwakeTab.swift:49-53 状态 /「电脑照常睡、屏幕照常熄」 | KeepAwake.cs:168-170「正在保持唤醒 · …」/「没开：电脑照常按电源设置睡」 | 不一样：副标题仍是「没开：电脑照常按电源设置睡」/「正在保持唤醒 · …」（KeepAwake.cs:168-170） |
| 「现在」控件 | KeepAwakeTab.swift:33-46 时长下拉（默认 1 小时）+「开始」 / 「停止」 | KeepAwake.cs:171-191「开始」下拉菜单 / 「停止」 | 不一样：仍是一个「开始」下拉菜单 /「停止」，没有时长下拉 + 「开始」（KeepAwake.cs:171-191） |
| 「屏幕」单独一组 | KeepAwakeTab.swift:62-70 | SettingsWindow.KeepAwake.cs:50-52 | 已补 |
| 「屏幕也不熄」副标题 | KeepAwakeTab.swift:65 | SettingsWindow.KeepAwake.cs:52 | 已补 |
| 「定时」说明放哪 | KeepAwakeTab.swift:93-95 组标题 ⓘ | SettingsWindow.KeepAwake.cs:59-60 | 已补 |
| 「按时段自动保持唤醒」副标题 | KeepAwakeTab.swift:74「在时段里自动开始、出了时段自动停；手动开的那一段优先」 | SettingsWindow.KeepAwake.cs:70 | 已补 |
| 「星期」 | ReminderDetail.swift:478-511（无副标题、至少留一天） | KeepAwake.cs:73-104（「勾上的那几天」、能全取消） | 不一样（小）：「星期」仍有副标题「勾上的那几天」、能全取消（KeepAwake.cs:73-108） |
| 「全天」 | KeepAwakeTab.swift:84 无副标题 | KeepAwake.cs:125 有副标题 | 不一样（小）：「全天」仍有副标题（KeepAwake.cs:129） |
| 开始 / 结束 | KeepAwakeTab.swift:85-88 两行「从」「到」，全天时藏 | KeepAwake.cs:106-118、145 一行「时段」，全天时变灰 | 不一样：仍是一行「时段」，全天时变灰不藏（KeepAwake.cs:122,145） |
| 定时关着时下面变灰 | KeepAwakeTab.swift:90-91 | — | 缺 |
| 「现在的定时：…」一行字 | — | KeepAwake.cs:64-65、146-147 | 不一样（Windows 多）：「现在的定时：…」仍在（KeepAwake.cs:69,146-147） |
| 页脚「合上盖子、重启以后照样会停」+ ⓘ | 没有（分在两个组标题 ⓘ 里） | KeepAwake.cs:149-155 | 不一样：页脚「合上盖子、重启以后照样会停」+ ⓘ 仍在（KeepAwake.cs:149-155） |
| 「这些 App 开着时」 | KeepAwakeTab.swift:106-154 | — | 归块 7 |
| 「关于这个插件」 | KeepAwakeTab.swift:98 | KeepAwake.cs:157 | 不一样：仍是 AddPluginRemove 那一组（KeepAwake.cs:161） |

#### 平滑滚动（SmoothScrollTab.swift ↔ SettingsWindow.SmoothScroll.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 演示舞台钉在页头下 | SmoothScrollTab.swift:60-63 | SmoothScroll.cs:26 | 已对 |
| 接不住 / 别的工具的橙字 | SmoothScrollTab.swift:173-188（权限组页脚） | SmoothScroll.cs:36-45（页头下） | 不跟：没有权限组 |
| 「滚动」组 ⓘ | SmoothScrollTab.swift:130-134 | SmoothScroll.cs:48-49 | 已对（MAC-DIFF 平滑滚动） |
| 「平滑程度」滑块、副标题随值换 | SmoothScrollTab.swift:85-102 | SmoothScroll.cs:51-62 | 已对 |
| 「滚动距离」滑块 + 百分比、副标题 | SmoothScrollTab.swift:103-128 | SmoothScroll.cs:64-72 | 已对 |
| 两条滑块的「恢复默认」 | SmoothScrollTab.swift:135-142 | SmoothScroll.cs:75-90 | 已对 |
| 「方向」组 ⓘ | SmoothScrollTab.swift:160「…下面停用的 App 里照样反向。」 | SmoothScroll.cs:93「…停用的程序里也不反向。」 | 归块 7（issue #89） |
| 「鼠标上下反向」副标题 | SmoothScrollTab.swift:147-150（跟系统「自然滚动」两句） | SmoothScroll.cs:94 一句 | 已对（Windows 鼠标没有系统自然滚动） |
| 「鼠标左右反向」 | SmoothScrollTab.swift:154-158 | SmoothScroll.cs:101-106 | 已对 |
| 「屏幕边上的滚轮」ⓘ、四个下拉、页脚 | SmoothScrollTab.swift:225-246 | SmoothScroll.cs:109-155 | 已对 |
| 「在这些程序里停用」ⓘ | SmoothScrollTab.swift:309-312 | SmoothScroll.cs:157-158 | 归块 7（「也不反向」随 #89） |
| 停用名单的增删 | SmoothScrollTab.swift:278-307 列表 +「+ −」 | SettingsWindow.cs BuildExcludedApps：ReorderableList + ListEditBar（`8611b37d`） | 已补 |
| 空名单那句 | SmoothScrollTab.swift:281 | SmoothScroll.cs:159 | 已对 |
| 「权限」组 | SmoothScrollTab.swift:83、165 | — | 不适用 |
| 「关于这个插件」 | SmoothScrollTab.swift:166 | SmoothScroll.cs:161 | 不一样：仍是 AddPluginRemove（SmoothScroll.cs:161） |

#### App 快捷键（AppShortcutsTab.swift ↔ SettingsWindow.AppShortcuts.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 演示舞台 | AppShortcutsTab.swift:23-27 | AppShortcuts.cs:18 | 已对 |
| 组标题 ⓘ | AppShortcutsTab.swift:88-92 | AppShortcuts.cs:20-21 | 不一样（小）：ⓘ 仍多「不想长按的话…」「启动器里打字也搜得到…」两句（AppShortcuts.cs:21） |
| 「按住一个键叫出来」 | AppShortcutsTab.swift:42-50 | AppShortcuts.cs:25-40 | 已对 |
| 「按哪个键」下拉、副标题 | AppShortcutsTab.swift:52-71 | AppShortcuts.cs:45-56 | 已对 |
| 「按住多久」控件 | AppShortcutsTab.swift:73-86 下拉 | AppShortcuts.cs:59 分段 | 不一样：「按住多久」仍是分段（AppShortcuts.cs:59） |
| 后两行跟开关变灰 | AppShortcutsTab.swift:68、83 | AppShortcuts.cs:70-71 | 已对 |
| 「权限」组 | AppShortcutsTab.swift:41、95 | — | 不适用（MAC-DIFF PLAN-v32） |
| 「关于这个插件」 | AppShortcutsTab.swift:96 | AppShortcuts.cs:74 | 不一样：仍是 AddPluginRemove（AppShortcuts.cs:74） |

#### 睡眠关蓝牙（BluetoothSnoozeTab.swift ↔ SettingsWindow.BluetoothSnooze.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 组标题 ⓘ 两种说法 | BluetoothSnoozeTab.swift:47、52-60 | BluetoothSnooze.cs:41-43 | 已对 |
| 「只在合上盖子时关」副标题随开关 | BluetoothSnoozeTab.swift:31-37 | BluetoothSnooze.cs:44-52 | 已对 |
| 「醒来时重新打开蓝牙」 | BluetoothSnoozeTab.swift:38-43 | BluetoothSnooze.cs:53-58 | 已对 |
| 「上次」 | BluetoothSnoozeTab.swift:44-45 值在右边 | BluetoothSnooze.cs:59-61 写成副标题 | 不一样（小）：「上次」仍写成副标题（BluetoothSnooze.cs:59-61） |
| 「权限」组位置 | BluetoothSnoozeTab.swift:29、49 | BluetoothSnooze.cs:35-39、64-67 | 已对 |
| 「权限」那一行的样子 | PluginPermissionRow（24 色块 + 名 + 为什么要，「去授权」） | BluetoothSnooze.cs:88-103（无色块，按钮「去打开」） | 不一样（小）：「权限」那行仍无色块、按钮「去打开」（BluetoothSnooze.cs:88-103） |
| 「权限」页脚（手表解锁、「查找」） | BluetoothSnoozeTab.swift:63 | — | 不适用 |
| 「关于这个插件」 | BluetoothSnoozeTab.swift:50 | BluetoothSnooze.cs:69 | 不一样：仍是 AddPluginRemove（BluetoothSnooze.cs:69） |

#### 资源管理器右键（FinderMenuTab.swift，只比 Windows 有的 ↔ SettingsWindow.ExplorerMenu.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头 | FinderMenuTab.swift:72 | ExplorerMenu.cs:28 | 已对 |
| 第一组（扩展状态 ↔ 经典右键 + 系统 tar）、ⓘ | FinderMenuTab.swift:83-139 | ExplorerMenu.cs:43-46 | 已对（MAC-DIFF 资源管理器右键） |
| 「右键菜单」组：预览、菜单里显示图标、每项三选一 | FinderMenuTab.swift:141-183 | ExplorerMenu.cs:48-75 四组、每项一个开关 | 归块 7（#21 #23） |
| 每一项的行名 | FinderMenu/FinderMenuItem.swift:61-83 | Core ExplorerMenuRules.cs:122-131「显示「…」」 | 归块 7 |
| 「压缩时跳过 ›」小字 / 缩进 | FinderMenuTab.swift:162-173（小字 = 跳过哪几个，CompressSkipPage.swift:145-155；缩进到名字列） | ExplorerMenu.cs:66-67（小字固定、行尾「N 个 / 没有」、不缩进） | 不一样：「压缩时跳过 ›」仍是固定小字 + 行尾「N 个 / 没有」（ExplorerMenu.cs:66-68） |
| 「压缩时跳过」子页：常见两组 + 页脚 | CompressSkipPage.swift:68-86 | ExplorerMenu.cs:114-145 | 已对 |
| 「另外跳过的」说明放哪 | CompressSkipPage.swift:116-121 页脚 | ExplorerMenu.cs:147-148 组标题 ⓘ | 不一样（小）：「另外跳过的」说明仍是组标题 ⓘ（ExplorerMenu.cs:147-148） |
| 「另外跳过的」增删 | CompressSkipPage.swift:88-114 列表 +「+ −」，+ 弹小表单 | ExplorerMenu.cs:149-208 每行「移除」+ 输入框 +「添加」 | 不一样（ponytail 已写）：增删仍是每行「移除」+ 输入框 +「添加」（ExplorerMenu.cs:149-208） |
| 空列表那句 | CompressSkipPage.swift:91 | ExplorerMenu.cs:152 | 不一样（随上一条）：空列表仍是「还没有」（ExplorerMenu.cs:152） |
| 「解压后把压缩包移到回收站」 | FinderMenuTab.swift:366-373（0.11.0 挪进「高级…」） | ExplorerMenu.cs:69-74（页上） | 归块 7 |
| 常用文件夹 / 在 App 中打开 / ⌘X ⌘V / 模板文件夹 | FinderMenuTab.swift:185-237、313-365 | — | 不跟：MAC-DIFF |
| 「关于这个插件」 | FinderMenuTab.swift:242 | ExplorerMenu.cs:76 | 不一样：仍是 AddPluginRemove（ExplorerMenu.cs:76） |

#### 快捷键页（HotkeysTab.swift / HotKeyBlockSection.swift ↔ SettingsWindow.cs BuildHotKeys、ShotKeys.cs、HotKeyBlock.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 页头只有标题 | SettingsWindow.swift:1000 | SettingsWindow.cs:3907 | 已对 |
| 分节、关着的功能去掉、合节改名 | Shell/HotKeyCenter.swift:674-690、744-782 | SettingsWindow.cs:3936-3986 | 已对 |
| 「粘贴下一条」 | Shell/HotKeyCenter.swift:747 | — | 归块 2 |
| 一行：20 色块 + 名字 + 橙字 + 录制框（ⓧ、右键恢复默认 / 清除） | HotkeysTab.swift:222-256 | SettingsWindow.cs:3989-4054 | 已对 |
| 行下说明 / 布局吞字母 / 连按两下「去授权」 | HotkeysTab.swift:231-251 | SettingsWindow.cs:4049 | 已对（Windows 自己的提示；连按不要授权） |
| 行的右键「在主界面显示」（issue #60） | HotkeysTab.swift:198-219 | — | 缺 |
| 按下快捷键那一行亮一下 | HotkeysTab.swift:181-195 | Motion.cs FlashRow | 已对 |
| 「截图时：标注工具」+ 一句 | HotkeysTab.swift:66-69（组标题第二行） | SettingsWindow.ShotKeys.cs:30 | 已补 |
| 「截图时：出图和操作」+ 页脚 | HotkeysTab.swift:71-81 | ShotKeys.cs:36-48 | 已对 |
| 截图关着不列这两组 | HotkeysTab.swift:61 | ShotKeys.cs:24 | 已对 |
| 「输密码时加按 ⌃」 | HotkeysTab.swift:82-93 | — | 不适用 |
| 「面板里的按键」 | HotkeysTab.swift:94-101 | SettingsWindow.cs:3924 | 已对 |
| 那一组页脚 | HotkeysTab.swift:104-105 | SettingsWindow.cs:3925-3926 | 已对（MAC-DIFF 快捷键限制） |
| 「全部恢复默认」 | HotkeysTab.swift:107-112 | ShotKeys.cs:109-124 | 不跟：MAC-DIFF 第 9 批 |
| 「在这些应用里停用」组标题 | HotKeyBlockSection.swift:59-61 | HotKeyBlock.cs:17 | 已对 |
| 名单的增删 | HotKeyBlockSection.swift:22-58 列表 +「+ −」 | HotKeyBlock.cs:89、125 每行「移除」+「选择应用…」 | 不一样：名单增删仍是每行「移除」+「选择应用…」（HotKeyBlock.cs:89,125） |
| 每行范围下拉 | HotKeyBlockSection.swift:79- | HotKeyBlock.cs:60- | 已对 |
| 空名单、页脚 | HotKeyBlockSection.swift:25、64 | HotKeyBlock.cs:27、155-156 | 已对 |
| 「全屏游戏时停用快捷键」 | — | HotKeyBlock.cs:158-164 | 不跟：Windows 多出来的（全屏游戏里不抢键），记进 MAC-DIFF（§6） |

#### 速查表（ShortcutsSheet.swift ↔ ShortcutsSheet.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 从哪页点开停在哪一类 | ShortcutsSheet.swift:17-23、52-57 | SettingsWindow.cs:5345；ShortcutsSheet.cs:62-66 | 已对 |
| 大小 | ShortcutsSheet.swift:27-36、41（680 宽，高 = min(520, max(360, 可用高 − 16))） | ShortcutsSheet.cs:80-82 min(520, max(360, 可用高 − 16))（`da8df721`） | 已补 |
| 页头 | ShortcutsSheet.swift:108-125（40 键盘色块 +「快捷键速查」+ 一句「标着「全局」的…」） | ShortcutsSheet.cs Header()：40 色块 + 标题 + 一句（`da8df721`） | 已补 |
| 左栏 168：搜索框一打开就有焦点 | ShortcutsSheet.swift:127-145 | ShortcutsSheet.cs:67-77、157 | 已对（没放大镜：小） |
| 左栏分类：20 色块 + 页名、侧栏顺序 | ShortcutsSheet.swift:148-170 | ShortcutsSheet.cs:43-60、195-206 | 已对（片段不单列：MAC-DIFF 第 2 批） |
| 左栏选中的样子 | ShortcutsSheet.swift:159-164（中性圆角块，换类 snap 滑过去） | ShortcutsSheet.cs:197（ListView 系统选中） | 不一样：左栏选中仍是 ListView 系统选中（ShortcutsSheet.cs:197） |
| 右边一组：20 色块 + 组名 + 白底卡片、行 30 高、行间发丝线 | ShortcutsSheet.swift:823-885 | ShortcutsSheet.cs:230-316（没卡片、没细线） | 不一样：右边仍没有白底卡片和行间细线（ShortcutsSheet.cs:230-316）；组名前已有 20 色块（:234） |
| 「全局」标记 | ShortcutsSheet.swift:840-846（小胶囊） | ShortcutsSheet.cs:272-279（淡色小字） | 不一样：「全局」仍是淡色小字（ShortcutsSheet.cs:275） |
| 全局键没设「未设置」 | ShortcutsSheet.swift:853 | ShortcutsSheet.cs:288 | 已对 |
| 搜索规则（词都对上、整组 / 跨类、左栏不标选中） | ShortcutsSheet.swift:208-230 | ShortcutsSheet.cs:106-125、213-226 | 已对 |
| 没有匹配 | ShortcutsSheet.swift:79-84（正中一句） | ShortcutsSheet.cs Render：正中一句（`da8df721`） | 已补 |
| ↑↓ 换类、Esc 先清空再关、↩ = 完成 | ShortcutsSheet.swift:184-200 | ShortcutsSheet.cs:127-141 | 已对 |
| 底栏「完成」 | ShortcutsSheet.swift:86-97（52 高、品牌粉） | ShortcutsSheet.cs:151（ContentDialog 关闭钮） | 不跟：ContentDialog 按钮条（同欢迎引导，记 MAC-DIFF） |

#### 关于（AboutTab.swift ↔ SettingsWindow.cs BuildAbout）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 没有页头、品牌页 | AboutTab.swift:93 | SettingsWindow.cs:4431 | 已对 |
| 顶上奶油色渐到透明 | AboutTab.swift:124-128（通栏） | SettingsWindow.cs:4555-4563（包在圆角 8 的框里） | 已对（圆角框，小） |
| 图标 128 | AboutTab.swift:97 | SettingsWindow.cs:4437 | 已对 |
| 图标点一下摇、悬停 3D 倾斜 | AboutTab.swift:400-450 | SettingsWindow.cs:4437 静态 | 缺 |
| 字标 26 粗圆体 | AboutTab.swift:98-99 | SettingsWindow.cs:4443-4448 | 已对（没圆体：MAC-DIFF 字体） |
| 版本胶囊（12 中粗、brandInk、粉 0.12 底、能选字、不带 (1)） | AboutTab.swift:100-106 | SettingsWindow.cs:4450-4463 | 已对 |
| 更新行：检查更新 | AboutTab.swift:255-256 | SettingsWindow.cs:4684-4686 | 已对 |
| 更新行：正在检查 | AboutTab.swift:257-259 | SettingsWindow.cs:4666-4668 | 已对 |
| 更新行：已是最新 + 再查一次 | AboutTab.swift:260-262 | SettingsWindow.cs:4670-4673 | 已对（勾绿色，mac 次要色：小） |
| 更新行：跳过了的那一版 | AboutTab.swift:263-267「已跳过新版本 x」+「取消跳过」+「更新内容」 | SettingsWindow.cs:4638-4652「有新版本 x（已跳过）」+ 更新钮 + 更新内容 | 不一样：仍缺「取消跳过」（SettingsWindow.cs:4683-4690） |
| 更新行：有新版本 | AboutTab.swift:268-290 | SettingsWindow.cs:4630-4653 | 已对 |
| 更新行：后台已下好 | AboutTab.swift:269-270「新版本 x 已下载好」+「更新并重新打开」 | SettingsWindow.cs:4637、4643「x 已下好，退出时安装」+「现在重新打开」 | 不一样：仍写「x 已下好，退出时安装」+「现在重新打开」（SettingsWindow.cs:4682,4688） |
| 更新行：换不了原地（到发布页下载 + 原因）/ 上次没装上的原因 | AboutTab.swift:275-288、345-357 | — | 缺（先核 Windows 有没有这种情况，没有就记 MAC-DIFF） |
| 更新行：下载中（140 进度条 + 一句 + 取消） | AboutTab.swift:291-303 | SettingsWindow.cs:4616-4629 | 已对 |
| 更新行：已装好 + 现在重新打开 | AboutTab.swift:304-310 | — | 不一样：「已装好 + 现在重新打开」仍没有（核：Windows 装完是否直接重开，是就记 MAC-DIFF） |
| 更新行：失败（红字 + 重试；限流写清楚） | AboutTab.swift:311-320 | SettingsWindow.cs:4675-4682 | 已对 |
| 更新行定高 | AboutTab.swift:325（24） | SettingsWindow.cs:4512 | 已补 |
| 这一版改了什么（摘要第一句） | AboutTab.swift:329-340 | — | 归块 7（#25） |
| 三个勾选框文字、抢先体验副标题 | AboutTab.swift:359-374 | SettingsWindow.cs:4466-4523 | 已对 |
| 勾选框排法 | AboutTab.swift:360（一列左对齐，整列居中） | SettingsWindow.cs:4541-4550（三个勾选框一列左对齐、整列居中） | 已补 |
| 「在后台下载…」跟着「自动检查更新」变灰 | 不变灰 | SettingsWindow.cs:4518-4519（「在后台下载…」不再跟着「自动检查更新」变灰） | 已补 |
| 链接一排四个 + 悬停说明 | AboutTab.swift:107-121 | SettingsWindow.cs:4524-4551 | 已对（无「芯片」：MAC-DIFF 第 9 批） |
| 更新日志标题 | AboutTab.swift:131 | SettingsWindow.cs:4792 | 已对 |
| 时间线：竖线 + 圆点（当前粉）+「当前版本」胶囊 | AboutTab.swift:462-520 | SettingsWindow.cs:4803-4870 | 已对 |
| 折叠规则（只展开当前版本，别的一行，点开淡入） | AboutTab.swift:61-64、470-520 | SettingsWindow.cs:4811-4979 | 已对 |
| 条目：种类小标签 + 范围 + 一句 | AboutTab.swift:523-560 | SettingsWindow.cs:4940-4961 | 已对（无范围：MAC-DIFF 关于） |
| 素材出处：表情、Noty 链接名 | AboutTab.swift:230-249「许可全文」 | SettingsWindow.cs:4620,4634 | 已补 |
| 素材出处：触控板手势 | AboutTab.swift:232 | — | 不适用 |

#### 欢迎引导（OnboardingView.swift ↔ SettingsWindow.Onboarding.cs）

| 细节 | mac（文件:行） | Windows（文件:行） | 状态 |
|---|---|---|---|
| 容器 | OnboardingView.swift:137-153（sheet） | Onboarding.cs:83-91（ContentDialog） | 不跟：MAC-DIFF 欢迎引导 |
| 尺寸 | OnboardingView.swift:108（580 × 至少 520） | SettingsWindow.Onboarding.cs:82 | 已补 |
| 底色奶油 | OnboardingView.swift:147 | Onboarding.cs:93-95 | 已对 |
| 主按钮（品牌粉、继续 / 开始使用、↩） | OnboardingView.swift:125-141 | Onboarding.cs:87、96、112 | 已对（在 ContentDialog 按钮条里） |
| 换屏从右边滑进，减弱动态效果只淡 | OnboardingView.swift:197-202 | Onboarding.cs:110 | 已对 |
| Esc 关、没有跳过 / 页码 / 上一步 | OnboardingView.swift:149-153 | ContentDialog | 已对 |
| 第一屏 64 图标 | OnboardingView.swift:233 | Onboarding.cs:213 | 已对（不会摇：见关于） |
| 第一屏标题 + 一句 | OnboardingView.swift:234 | Onboarding.cs:216-218 | 已对（菜单栏 → 托盘） |
| 第一屏卡片两列：勾选框 + 色块 + 名字（中粗）+ 一句 | OnboardingView.swift:236-301 | Onboarding.cs:220-270 | 已对 |
| 第一屏色块大小 | OnboardingView.swift:289（24） | SettingsWindow.Onboarding.cs:238 | 已补 |
| 没勾的色块淡到 | Shell/Style.swift:377（0.35） | SettingsWindow.Onboarding.cs:240,267；SettingsUi.cs:20 | 已补 |
| 点色块、名字也算勾 | OnboardingView.swift:296-300 | SettingsWindow.Onboarding.cs:254-259 | 已补 |
| 第一屏插件那一块 | OnboardingView.swift:239-257 | — | 不跟：MAC-DIFF 插件 |
| 第二屏 | OnboardingView.swift:327-390（授权） | Onboarding.cs:275-285（它住在托盘里） | 不跟：MAC-DIFF 欢迎引导 |
| 第三屏标题 + 一句 | OnboardingView.swift:426-434 | Onboarding.cs:294 | 已对 |
| 第三屏的行 | OnboardingView.swift:455-475、221-239（24 色块、名字中粗、橙字、✓ 在键帽左、键帽贴右、行间发丝线） | Onboarding.cs:297-335（20 色块、名字常规、没橙字、键帽后一格 20 放 ✓、无细线） | 不一样：24 色块、中粗名字、✓ 在键帽左、键帽贴右、行间细线都对了（Onboarding.cs:296-340）；还差「注册失败的那一行下面橙字写原因」 |
| ✓ 的样子 | OnboardingView.swift:465-470（16 品牌粉，pop） | SettingsWindow.Onboarding.cs:339 | 已补 |
| 卡片右上角的猫、打勾点头 | OnboardingView.swift:436-441 | Onboarding.cs:336-351 | 已对 |
| 一行都没有时「都准备好了」 | OnboardingView.swift:427-433 | SettingsWindow.Onboarding.cs:371-374 | 已补 |
| 「登录时自动打开…」勾选框、默认值 | OnboardingView.swift:192、443-447 | Onboarding.cs:75-79、364-365 | 已对（安装程序装的照安装时选的：R37） |
| 「开始使用」时怎么改登录项 | OnboardingView.swift:213-224（动过才照它改：勾上去开，勾掉已注册的去关；没动过只在首次补注册） | Onboarding.cs:158-169（只会开，从不关） | 不一样：「开始使用」仍只会开登录项、从不关（Onboarding.cs:158-169） |
| 临时位置运行时换一句说明 | OnboardingView.swift:448-452 | — | 不适用 |
| 走完才记看过、没走完下次接着开 | OnboardingView.swift:63-70 | Onboarding.cs:171 | 不适用（没有授权屏，不会被系统要求重开） |

## 8. 两份独立复查的逐条处理（2026-12-11）

第一份（各页逐页对照）111 条：页面差别 102、运行会错 9；第二份（外壳共用件 + §7 那 90 行逐条判断 + B 类）116 条。两份重复的算一条（第二份「二」的行号 L… 指 §7 在 `55e5e26b` 时的行，对到第一份哪条写在括号里）。
分给八个代理各在自己的分支上改（`claude/win-v44-<代号>`，都从 `55e5e26b` 切），我逐个并回本分支：translate `cf522ca7`、pluginpages `3773d6ea`、notes `3e96ecc9` `941a7696`、capture `ad573671`、
launcher `f1f3757b`…`b5ee64ee`、plugins `4f107f77`、general `33ef4ab5`、shell `3097e64b`；D7 推翻后另一个 hover `5215ba4f`（8.11）。**全都没编译、没跑单测。** 下面「已改」都指那个分支的提交；「不改」写原因；「待定」等用户。

### 8.1 主会话替用户定的（2026-12-11，最后报告里说明）

| 决定 | 怎么做的 |
|---|---|
| 便签、提醒、状态屏照 mac 改成插件（推翻 PLAN-v20 P8） | plugins `4f107f77`：`Feature.cs` 加 `DefaultOn`——功能和这三个「没存过 = 开」，别的插件没存过 = 没添加；`IsOn`、同步表「没有这一项 = 默认值」都读它，所以**升级上来的什么都不变**；新装 `SeedNewInstall` 照旧把核心以外的写成关，新装不添加。三页去掉页头总开关、页底「关于这个插件」、‹ 回插件页；侧栏「便签与提醒」一组去掉，换成一行「插件」；没添加时进不来、不进搜索和「功能」列表；主界面里这三样的格子挪进最后一节「插件」；欢迎引导第一屏加了一组插件（默认不勾） |
| 截图 / 录制的保存位置合成一个「保存到」 | capture `ad573671`：同一行、同一个键 `ScreenshotSaveFolder`。`RecordingHost.Folder` 依次看——①以前在录制页单独选过的 `RecordDirectory` 照旧生效，录制页「保存到」下面多一行看得见的「录屏、录音另存在 X」+「改存到上面」（点了清掉它），截图页副标题写「录屏、录音另存在「X」，在录制页能改」；②再看 `ScreenshotSaveFolder`；③都没选过时录屏录音存「视频 › Screen Recordings」、截图存「屏幕截图」（各自的系统默认，同系统截图工具）。副标题按选没选过换说法，选过时用 mac 原句。偏好键一个没改名 |
| 「权限」做成子页、缺授权时整组挪到最上面 | general `33ef4ab5`：子页 `general/permissions`（只有麦克风一行），页头「都已允许 / 缺 N 项」；缺时「权限 › 同步 › 备份」这组挪到通用页最上面 |
| 「从这台电脑移除…」做成行尾一颗危险色按钮 | general `33ef4ab5` |
| 开关 / 下拉 / 输入框用 WinUI 的 Compact 密度 | shell `3097e64b`（见 8.10） |
| 「停在行上演」（外壳 17，D7） | **用户推翻 D7（2026-12-11，「做，照 mac」）**：照 mac 做了，hover `5215ba4f`（§8.11）；第一份里等它的三条（启动器 11、提醒便签 12、通用 9）一起做了 |

### 8.2 B 类（运行会错）

| 条目 | 处理 |
|---|---|
| B1 网页搜索点一行进成通用页 | 已改 launcher `f1f3757b`（`BuildDetailPage`：launcher-web 先设子页再建启动器页） |
| B2 快捷键停用名单的勾反了 | 已改 capture `ad573671` |
| B3 主界面恢复默认清掉放上来的命令 | 已改 general `33ef4ab5`（不登记 `HomeCommands`，`PlanV29HomeTests` 跟着改） |
| B4 平滑滚动恢复默认拖过滑块还灰 | 已改 pluginpages `3773d6ea` |
| B5 截图圆角不在档位上显示「直角」 | 已改 capture `ad573671`（换成滑块） |
| B6 保留天数不认识的显示「永久」 | 已改 capture `ad573671`（Core `RetentionChoice.Normalize`，往上取最近一档，读设置时规整一次） |
| B7 保持唤醒「还剩 x」不走 | 已改 pluginpages `3773d6ea`（60 s 计时，换页停） |
| B8 便签截图自检找不到「位置」 | 已改 notes `941a7696` |
| B9 漏登记 | 已改：launcher.scripts* 五行 launcher `a62436ce` `2d8d8fd0`；statusScreen.emojiDownloads / exit、notes.deckDisplay 键 notes `3e96ecc9` `941a7696`。**还差**：`NotesDeckDisplay` 没接进 `SettingsSyncFields`，屏幕边缘子页的「恢复默认」碰不到它（mac 也是本机键，下一批看要不要接） |

### 8.3 各页共用、通用和关于

| 条目 | 处理 |
|---|---|
| 共用 1 英文界面搜不到 | 已改 general `33ef4ab5`（Core `SettingsIndex.EnglishWords` 读 mac 的 `search.<id>`，四行 id 对不上的用 `SearchIds` 对过去；Windows 独有的 25 行补英文词；单测 `EnglishWordsFindTheRow`） |
| 共用 2 详情页不是分组表单 | 已改 notes `3e96ecc9`（`AddDetailSection` 照 mac 分组表单；网页搜索、提醒、状态详情一起变） |
| 通用 1 权限 | 已改（见 8.1） |
| 通用 2 同步子页（= L829、L830、L832–L835、L837、L839） | 已改 general `33ef4ab5`（设置与快捷键第一、四类短副标题 + ⓘ、组 ⓘ 照 mac、没开那行长副标题 +「正在看这个文件夹…」、状态和橙字两行、开锁符号、停止同步提示补全、其他电脑「x 前有改动」） |
| 通用 3 备份子页（= L847、L851、L852） | 已改 general（一组「导出与导入」、本机没备成的原因挂「已有的备份」下、「最近一份」不带日期、ⓘ 补「便签」、OneDrive 留着） |
| 通用 4 导出 / 导入对话框 | 已改 general |
| 通用 5 从这台电脑移除 | 已改（见 8.1） |
| 通用 6 主界面子页 | 已改 general |
| 通用 7 强调色 | 已改 general（七块扇形拼的彩虹、名字在色点正下方、不描边、英文 System） |
| 通用 8 顶部胶囊「颜色」 | 已改 general（下拉 + 副标题，挂在「正在播放」下当子行） |
| 通用 9「挤压弹开」示意 | 已改 hover `5215ba4f`（组里一块舞台 + 行上悬停演） |
| 通用 10 麦克风状态 | 已改 general |
| 通用 11 英文「Languages」 | 已改 general（认显式键 `general.language`） |
| 通用 12 WebDAV 对话框 | 已改 general（停止同步确认钮危险色） |
| 通用 13 关于页更新行和图标（= L1340、L1346、L1348、L1349、L1351） | 部分 general：「已跳过新版本 x」+「取消跳过」、「新版本 x 已下载好」+「更新并重新打开」、换不了原地时「到发布页下载」+ 原因（`AutoUpdater.Obstacle`）、图标点一下摇、悬停倾斜。**不改**：「已装好 + 现在重新打开」——Windows 没有这一态（装完直接带 --updated 重开，或者退出时装），L1351 核过，记 MAC-DIFF；「上次没装上的原因」Windows 用提示说、关于页不记 |

### 8.4 快捷键、剪贴板、片段

| 条目 | 处理 |
|---|---|
| 快捷键 1（= L1310）停用名单 | 已改 capture（列表 + 右边「停哪些」下拉 +「+ −」、Delete 删、「+」列正在运行的程序） |
| 快捷键 2（= L1300）右键「在主界面显示」 | 已改 capture |
| 快捷键 3「全屏游戏时停用快捷键」 | 已改 capture（单独一组，mac「输密码时加按 ⌃」的位置，登记 `hotkeys.fullscreen`） |
| 快捷键 4「全部恢复默认」 | 已改 capture（页脚右边强调色链接、一直能点） |
| 快捷键 5 从「功能」过来描节标题 | 已改 capture |
| 快捷键 6 空名单英文 | 已改 capture |
| 剪贴板 1（= L874）清空普通历史 | 已改 capture（隐私框里一行、危险色按钮） |
| 剪贴板 2（= L868）图片占用 | 已改 capture（「普通 X · 留下的 Y」，1024 进位） |
| 剪贴板 3 搜索词 | 已改 capture |
| 剪贴板 4 不记录的程序名单 | 已改 capture（三处共用：不能拖、选中有淡底、一行图标 + 名字） |
| 剪贴板 5 Win+V 那一行的位置 | 已改 capture（第一组「快捷键 ›」下面） |
| 剪贴板 6 登记顺序 | 已改 capture（截图、录制顺手排好） |
| 片段 1「关键词」英文 | 已改 capture（`snippets.keywords`；§7 原来标「已对」是错的，已改） |
| 片段 2（= L891）关键词行 | 已改 capture（等宽、叫法次要字、橙字「重复」、没 ›、Tab 进得去、拨开关不整页重建） |
| 片段 3（= L889）ⓘ | 已改 capture |

### 8.5 翻译

翻译 1–16 全部已改 translate `cf522ca7`（智谱隐私说明、译文字号预览卡进框——§7 原来标「已补」是错的、详情测试和删除进框、附加要求进框、「+」读屏名、真人录音跟朗读速度（`Speech.cs` 设 `PlaybackRate`）、组 ⓘ、百度 Secret Key、AI 状态顺序、哔哩哔哩说明挪页脚、↻ 取不了时灰、两个开关一整行标题、发音 ⓘ、导出和清空去副标题、几处英文、搜索词）。
「截图翻译时复制识别出的原文」挪进「行为」：**不改**——块 3 `cd6d6753`（`claude/win-v38-launch`）已经挪了；并块 3 时放在「自动复制译文」后面（mac `screenshotRows` 是「行为」的最后）。

### 8.6 启动器

| 条目 | 处理 |
|---|---|
| 启动器 1 网页搜索详情 | 已改 launcher `cf5b9d2a` |
| 启动器 2 拖脚本文件导入 | 已改 launcher `2d8d8fd0`（拖放区 +「选择文件…」，先给看全文再存） |
| 启动器 3（= L951、L952、L954、L956）脚本命令子页 | 已改 launcher `2d8d8fd0`（一个框、「其他文件夹」一行、开关关着下面变淡、ⓘ 照 mac） |
| 启动器 4 命令表每一行 | 部分 launcher `a1924025` `9f458cfb`：图标、文件名、读不出图标的橙字、关着只变淡别名照改、右键（在主界面显示、在资源管理器中显示、编辑、移到回收站带撤销）。**不改**「复制一份到我的脚本」和自带命令的「在资源管理器中显示」：Windows 自带的命令是 C# 写的，没有脚本文件 |
| 启动器 5（= L926–L930）应用别名页 | 已改 launcher `952430b6` |
| 启动器 6（= L908）浏览器图标 | 已改 launcher `cf5b9d2a`（App Paths 找 exe） |
| 启动器 7（= L506、L939、L942）网页搜索列表 | 已改 launcher `cf5b9d2a`（24 图标、快捷链接那行留开关位、列表和兜底开关同框、`EmptyList` 加 footer；右键菜单留着、页脚照 mac 原句、右键那句挪进行的读屏提示） |
| 启动器 8（= L917）高级「使用记录」 | 已改 launcher |
| 启动器 9 筛选分段英文 | 已改 launcher `a1924025` |
| 启动器 10 从 Ctrl+K「改别名…」进来 | 已改 launcher `a1924025`（只列那一条 +「显示全部」） |
| 启动器 11「面板位置」悬停演 | 已改 hover `5215ba4f`（`AddPanelPositionRow` 挂悬停演，剪贴板、启动器、翻译三页一起） |
| 启动器 12（= L964、L966、L967）命令表排法 | 已改 launcher `a1924025` |
| 启动器 13 怎么写脚本 | 已改 launcher `2d8d8fd0` |
| 启动器 14 新建脚本对话框 | 已改 launcher `2d8d8fd0` |
| 启动器 15 搜索词、登记顺序 | 已改 launcher `a62436ce` |
| 启动器 16 变灰范围 | 已改 launcher `05454150`（只网页搜索、脚本命令两页变灰；`c546a132` 的说明写错了，§3 ⑦ 已改） |

### 8.7 截图、录制、状态屏

| 条目 | 处理 |
|---|---|
| 截图 1（= L1028）圆角滑块 | 已改 capture（0–24 步 2、读数「N 点 / 直角」） |
| 截图 2（= L1070）接换行对照块 | 已改 capture |
| 截图 3 保存位置 | 已改（见 8.1） |
| 截图 4（= L1021）「都不要」 | 部分 capture：核过 Windows 截图选「都不要」本来就在右下角闪（`ShotFlash` 0.4 s 淡出），文案换成 mac 那句（§7 原来标「已补」是错的，已改）。**不改**：①不改成 0.2 s——mac 是卡片飞到右下角停一下再滑走，没有 0.2 s 这个数；②录屏 / 录音选「都不要」时 Windows 仍然什么都不出（`ScreenshotCard.ShowFile` 分不出是刚录完还是压缩 / 转 GIF 调来的），记 MAC-DIFF |
| 截图 5 晾衣绳橙字 | 已改 capture（框里一行 +「去打开」） |
| 截图 6（= L1055）延时 ⓘ | 已改 capture |
| 截图 7「试听」 | 已改 capture |
| 截图 8 显示按键的登记 id | 已改 capture（`record.keysShown` = 显示按键时；Windows 独有的开关叫 `record.showKeys`；删 `record.keysMode`） |
| 截图 9 状态详情页 | 已改 notes `3e96ecc9` |
| 截图 10 退出密码「设置」 | 已改 notes（`statusScreen.setPasscode`） |
| 截图 11 状态屏是插件 | 已改（见 8.1） |
| 截图 12 搜索词 | 已改 capture |
| 截图 13 截图历史两行登记 | 已改 capture（`historyOpen`、`historyClear`） |
| L1038 截图历史 ⓘ「钉过的图」 | 已改 capture：核过，钉图只是截图的一种出口、历史里收的是那张截图，从剪贴板钉的不进历史——删掉那几个字，同 mac |

### 8.8 提醒、便签

| 条目 | 处理 |
|---|---|
| 提醒便签 1 新建的提醒先存进列表 | 已改 notes `3e96ecc9`：推进一条没存的；照 mac 实际行为（`Reminder.saving`），**第一次真的改动**就进列表，没改就离开不留（比交代的「点添加才存」更贴 mac）。§7 和 MAC-DIFF:210 原来写「同 mac」是错的，已改 |
| 2「添加」在页头 | 已改 notes |
| 3 图标进第一节 | 已改 notes |
| 4 说明文字 | 已改 notes（「自定义…」是一行「每隔 [N] 分钟」，从「不催」切过去填 2） |
| 5 时间精确到分钟 | 已改 notes（一次性日期有下限：WinUI 只能限年份，比下限早的选完夹回去） |
| 6（= L1154）有开关的行尾 › | 已改 notes |
| 7「提醒」组 ⓘ | 已改 notes |
| 8「+」菜单 | 已改 notes |
| 9「提醒方式」显式键 | 已改 notes |
| 10 屏幕边缘缩略图原地重画 | 已改 notes `941a7696` |
| 11 便签总开关关着 Tab 还能进 | 随插件化消失（插件页没有总开关） |
| 12 屏幕边缘缩略图悬停演 | 已改 hover `5215ba4f` |
| 13 登记 | 已改 notes `941a7696` |

### 8.9 插件页和各插件页

| 条目 | 处理 |
|---|---|
| 插件 1（= L1202、L1226、L1246、L1259、L1272、L1289）「关于这个插件」 | 已改 plugins `4f107f77`（`AddPluginAbout`：后台、同步、「X插件」+「移除」，八页一起换；`AddPluginRemove` 删了） |
| 插件 2（= L822、L1193–L1199）插件页结构 | 已改 plugins（新文件 `SettingsWindow.Plugins.cs`；Core `PluginCatalog`：「已添加」在上、没添加的按用途分四组、28 色块 + 一句 + 品牌粉「添加」+ ›；说明挪成最后一组下的页脚） |
| 插件 3 介绍页 | 已改 plugins（添加那一行、能做什么、怎么用 + 全局动作、要的授权、关于；启动器「添加…插件」落到这里） |
| 插件 4（= L1212–L1214）保持唤醒「现在」 | 已改 pluginpages `3773d6ea` |
| 插件 5（= L1219–L1224）保持唤醒「定时」 | 已改 pluginpages（从 / 到两行、全天藏、关着变灰、星期至少一天、删「现在的定时」和页脚） |
| 插件 6（= L1253、L1256）App 快捷键 | 已改 pluginpages |
| 插件 7（= L1284–L1286）压缩时跳过子页 | 已改 pluginpages（列表 +「+ −」、「+」弹输入、mac 的几条检查——Core `TarArchives.SkipAdditions` 加单测） |
| 插件 8（= L1282）页上那一行 | 已改 pluginpages（小字列出跳哪几个；登记 `finderMenu.compressSkip`） |
| 插件 9（= L1268、L1270）睡眠关蓝牙 | 已改 pluginpages |
| 插件 10 平滑滚动恢复默认 | 已改 pluginpages（底部提示带「撤销」、英文复数、不整页重建，顺带做了 L618 的平滑滚动那一半） |
| 插件 11 平滑滚动橙字位置 | 已改 pluginpages（挪到页底；Windows 没有「权限」组，记 MAC-DIFF） |
| 插件 12 搜索词 | 已改 pluginpages |
| 插件 13「脚本命令 ›」 | 已改 plugins（换到启动器页） |
| 外壳 16 读屏名「插件」 | 已改 plugins（`SetPluginBack`） |

### 8.10 外壳、共用件、动效、引导（第二份「一」「三」和 7.1–7.3 那几行；shell `3097e64b`）

| 条目 | 处理 |
|---|---|
| 外壳 1 变灰连框一起淡 | 已改（`SettingsUi.Dim`：只淡行里的内容；`ApplyGate`、`Card(enabled:false)`、`SetEnabled` 都走它） |
| 外壳 2 悬停铺灰 | 已改（侧栏行、组标题、「设置项」结果、「+ −」都不铺底） |
| 外壳 3「高级…」背后变暗 | 已改（透明底挡点击） |
| 外壳 4 控件尺寸 | 部分：设置窗根上合并 WinUI 的 `Compact.xaml`，下拉框、输入框变矮；**ToggleSwitch 不缩**——缩到 mac 小号会把点按目标缩到 Windows 的下限以下，理由是**无障碍**，记 MAC-DIFF |
| 外壳 5 子行展开 | 部分：`Reveal` 改成高度 settle 0.24 s 展开 + 淡入（`Motion.HeightFrom`），各代理把自己页上带出子行的开关改成不重建（片段、备份、保持唤醒、平滑滚动、便签缩略图、胶囊颜色等）；**还在整页重建的**：睡眠关蓝牙「只在合上盖子时关」、便签「在屏幕边缘显示便签」、「启用脚本命令」、主界面「按功能分组」（这一个要重排列表，算合理）和页头总开关（A3 设计如此），下一批改 |
| 外壳 6 页头字号 | 已改（18，那一句能折行） |
| 外壳 7 侧栏搜索框 | 已改（`Kitty.InputStyle`） |
| 外壳 8 推进行行尾顺序 | 已改（状态 → 键帽 → ›，› 正文字号） |
| 外壳 9 侧栏能拖 | 已改（4 px 拖条，180–250，换算 mac 170–240）；宽度不记，重开回 200（ponytail，mac 记不记要上机看） |
| 外壳 10「高级…」高度 | 已改（max(300, min(480, 高 − 60))，跟着窗口变） |
| 外壳 11 表单滑下 / 收回 | 已改（`PresentSheet` / `DismissSheet`，裁在工具栏以下） |
| 外壳 12 缩略图换行 | 已改（放不下时整排换到名字下面一行） |
| 外壳 13 预览去饱和 | 已改（关着时整块换灰度再退淡；去色是一下子，只有透明度过渡，记 MAC-DIFF） |
| 外壳 14 舞台在后台照演 | 已改（`SettingsDemo.ActiveChanged`） |
| 外壳 15 欢迎引导是 ContentDialog | 已改（和「高级…」同一层的 sheet，580 × 至少 520） |
| 外壳 16 读屏名 | 已改 plugins（见 8.9） |
| 外壳 17 D7 | 见 8.1、8.11（D7 已推翻，照 mac 做了） |
| L266 预览退灰过渡 | 已改（`OpacityTransition` 0.24 s） |
| L290、L330、L334 淡影子 | 已改（`Thumbnails.Shadowed`：块底下垫 Rectangle 的 `GetAlphaMask` 做 DropShadow，数照 mac） |
| L332、L349 面板高度、便签标签宽度 settle | 已改 |
| L506 | 已改 launcher（见 8.6） |
| L532 行闪画在行底下 | 已改（行里 Grid 第 0 个位置一块 Border） |
| L584 舞台字截中间 | 已改 |
| L618 恢复默认只演变了的那段 | 已改：平滑滚动 pluginpages `3773d6ea`（原地、只演滚动那段、带撤销）；shell 写的 `_demoReplay` 留着备用 |
| L687 键帽换色 0.10 s | 已改 |
| L1385 引导注册失败的橙字 | 已改 |
| L1390「开始使用」改登录项 | 已改（`ApplyOnboardingLogin`：动过勾就照勾改，勾掉会关） |
| B 类 1 预览、缩略图不裁剪 | 已改（`Thumbnails.ClipRounded`） |
| B 类 2「高级…」开着整页重建重演入场 | 已改（同一页重建换上新表单、不重演、滚动和焦点留着） |
| B 类 3 侧栏每行都是 Tab 停点 | 已改（只留一个停点，行间 ↑↓） |
| B 类 4 高对比度选中色 | 已改（`AccentFill()` / `OnAccentInk()`，高对比度用系统高亮色） |
| B 类 5「‹」可点区域换屏不更新 | 已改（`XamlRoot.Changed`） |
| B 类 6 ↑↓ 从焦点算 | 已改（「设置项」结果、组标题也在里面） |
| B 类 7「高级…」不是真模态 | 已改（`GettingFocus` 里取消出表单；`SetIsDialog`） |
| B 类 8 ListViewItem 系统底色 | 已改，上机核（轻量样式键清透明、圆角 0） |
| B 类 9 开关右沿对不齐 | 已改，上机核（`Margin(0, 0, -12, 0)`） |

合并时我补的一处：launcher 新写的 `Disclosure`（怎么写脚本的展开行）是 static、里面调 `Reveal`，shell 把 `Reveal` 改成了实例方法，合在一起编不过——去掉 static（`75f3e9cb`）。

### 8.11 停在行上演（D7 推翻后，hover `5215ba4f`）

用户 2026-12-11 在问题里选「做，照 mac」，推翻 2026-12-06 的 D7。照 mac `SettingsPreview.swift`（PreviewFocus）做：新共用挂法 `PreviewHover`（PointerEntered / PointerExited），`SettingsPreview` 加 `Hover` / `Leave` / `ActiveChanged` / `Run` / `Pose`。
节奏同 mac：一轮是第 0 步 → 0.4 s → 每步 1.6 s → 0.6 s；离开 0.3 s 后 settle 滑回静止帧（这 0.3 s 里进了同一块预览的别的行不回）；演着时改了一项先看过渡、0.7 s 后从头演；设置窗不在前台、系统关了动画效果时不演；换页、卸下时停。只认指针（mac 也是，ponytail 写着键盘焦点以后再加）。

| mac 挂 `.previews` 的行 | Windows | 处理 |
|---|---|---|
| ClipboardTab:58 面板样式 | — | 不适用（Windows 没有「面板样式」；块 1 的卡片样式并进来时照挂） |
| ClipboardTab:94 面板位置、原地展开预览、列表里的图片、链接预览 | `AddPanelPositionRow`、`AddClipboardLookRows` 三行 | 已改 |
| LauncherTab:90 面板位置 | `launcher.panelPosition`（`AddPanelPositionRow`） | 已改 |
| TranslateTab:110 浮窗位置 | `translate.panelPosition`（同上） | 已改 |
| ScreenshotTab:120 截完图放哪 | `screenshot.placement` | 已改 |
| RecordTab:68、71、81 倒数、显示光标、显示按键时 | `record.countdown`、`record.cursor`、`record.keysShown`；Windows 独有的 `record.showKeys` 也挂了 | 已改 |
| NotesTab:308、328、335 位置、样式、大小 | `notes.deckEdge` / `deckStyle` / `deckSize` | 已改 |
| GeneralTab:327、335 挤压弹开的舞台和行 | 「挤压弹开」组里第一行一块舞台（`Scene.Squeeze`）+ `general.squeeze` | 已改 |
| IslandTab / IslandPages 点刘海、停在刘海上展开、日程、音量与亮度 | — | 不适用（Windows 没有刘海岛和这些提示） |
| IslandTab:176 / IslandPages:152 正在播放 | 通用 › 顶部胶囊「正在播放」 | 不改：mac 演的是刘海岛页舞台里摆的一座真岛；Windows 通用页没有舞台、顶部胶囊是独立窗口，要做得另加舞台、另画胶囊场景（记 MAC-DIFF，要做再开一批） |

先核对：指针停在缩略图按钮上、下拉框弹开时行的 PointerEntered / PointerExited 照常来；`Motion.SqueezeIn` 在预览面板上的中心点（取 ActualWidth，面板在 Canvas 上写死宽）；缩回后关掉挤压下一轮回原大；选区和原大卡片的位置、便签那叠在左边时打开的便签压在标签上；
功能关着或「显示按键」关着时那几行 `IsHitTestVisible = false`，停上去不演（mac `.disabled` 时 onHover 还触不触发要在 mac 上核）。
手测（编号超出原定的 3150–3219，主会话编号时顺延）：停在上面那些行上预览一轮轮地演、在同一页几行之间滑过不闪回静止帧；离开后滑回静止帧；设置窗切到后台就停、回来接着演；系统关了动画效果时不演；通用 › 高级「挤压弹开」组里一块舞台，挤压开着和关着时出场不一样。
