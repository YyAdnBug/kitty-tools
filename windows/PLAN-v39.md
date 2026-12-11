# Kitty Tools Windows 版：第三十九版方案（剪贴板置顶、卡片样式，面板整体对一遍 mac）

2026-12-11。PLAN-v38 的块 1：mac 0.11.0 第 9、10 条（issue #88），第 33 条里剪贴板条数那一半；开工后用户追加「整个样式和布局都要对齐 macOS，实在不能对齐的标注出来」（PLAN-v38 §0），
这一块还要把**剪贴板面板（列表和卡片）、放大预览、Ctrl+K 菜单和对话框**整体对一遍 mac。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v38-cards`（从 `claude/win-v38` 切），三个提交：
`71f97d4b` 置顶、`543bf4d7` 卡片样式、`a5e76e75` 对齐（报告在最后一个提交和本页；之后还有一个提交把和块 3 重叠的共用件写法对齐、置顶改成第 13 步）。新的纯函数单测在 `KittyTools.Tests/PlanV39ClipboardTests.cs`（标「照 mac」的期望值别改，对不上改代码）。
REVIEW 号 R192–R199，手测 2800–2869。

- **对照的 mac**：`refs/heads/macos`（0.11.0）的 `fe120112`（置顶）、`9bc677a5` `de9b251b` `bb05dc9b` `097a3c80`（卡片样式第 2–5 批）、`e4c302bd`（对话框 / ⌘K 长高）、`c22c66ab`（条数淡入淡出），
  规格看 mac 的 `ClipboardStore.swift`、`ClipShelfView.swift`、`ClipCard.swift`、`ClipBar.swift`、`mac-clipboard/rule.md` §1 §4、`mac-whisker/clipboard.md`、PLAN §10「剪贴板置顶和卡片样式」。
- **对照的 Windows**：`claude/win-v38`（= `origin/windows` `f569358e` + 两个文档提交）。路径相对 `windows/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| P1 | **置顶**（`fe120112`）：⌘K / 右键「收藏」那一节「置顶 / 取消置顶」（多选批量、不设快捷键），底栏「已置顶」；列表最上面一组「置顶 · N」（先置顶的在上，搜索、收藏、收藏夹筛选里一样），⌘1–9 和打开时的选中照看到的顺序；**置顶的一定是收藏**（置顶顺手收藏、取消收藏就取消置顶、撤销时连置顶一起回来）；库 `clips.top_at`；**只在这台 Mac**：不同步、不导出；只剩片段时不排 | 没有 | **照做**。库第 13 步 `ALTER TABLE clips ADD COLUMN top_at INTEGER`（第 12 步是块 4 的 `shots.ocr_text`，主会话并的时候两步都留、12 在前）（Unix 毫秒），**每次开库**跑 `Schema.DropHalfTops`（旧版本取消过收藏的不留半截置顶，同 mac 每次 init）；读库时不是收藏的不认置顶。`ClipEntry.ToppedAt`、`ClipboardStore.ToggleTop`（全部已置顶 → 全部取消，否则全部置顶、顺手收藏，已置顶的不换时刻）；`SetFavorite(false)` 库里连 `top_at` 一起清；`RetentionSnapshot` 记着 `ToppedAt`，撤销时回来；同步落地 `SetSynced` 收藏变 0 时清 `top_at`，同正文合并时被删那条的置顶挪给留下的那条（mac `keeper.toppedAt ?? loser.toppedAt`）。面板：Core `ClipOrder.ToppedFirst` / `ToppedCount`，分组键 `ClipOrder.ToppedDay`、标题 `clipboard.section.topped`「置顶」；多选的操作对象本来就按复制时间排（`SelectedEntries`），不受置顶影响。同步记录 `SyncClipRow`、导出都不带它 | 中 | R192 |
| P2 | **卡片样式**（`9bc677a5`）：设置 › 剪贴板「面板样式：列表 / 卡片」（`clipboardStyle` list / cards，注册了默认值、跟着同步和导出）；鼠标所在屏可见区底部横跨、左右下留 8、从底边升起；顶栏 52（左边 = 列表底栏左半、正中胶囊搜索框、右边 = 底栏右半）+ 一排 236 × 248 的卡（只画可见区附近、竖拨滚轮横着走、置顶的隔一道竖线）；卡：来源 App 色带压低饱和度、按类型的预览、底行字数 / 尺寸 / 文件数或备注、⌘1–9 键帽、选中强调色圈、悬停、多选勾 | 没有 | **照做，做法换成 Windows 的**：不另起一扇窗口、不另写一块面板——**同一扇 `OverlayWindow`、同一块 `ClipboardPanel` 换摆法**（`ClipboardPanel.Cards.cs`：三行换成「对话框长出来的那块 / 顶栏 52 / 一排卡」，底栏挪到顶栏那一行、`SearchLine.SetCapsule`、`PanelFooter.SetTopBar`），状态、菜单、对话框、键盘全是列表那一套（mac 也是两块面板共用一个模型）。窗口：Core `ClipShelfLayout.Frame`（工作区底部横跨、底边不动往上长），`PanelResize.Enabled = false`，按住空白处拖不动；入场 `Motion.Entrance(rise: 24)`（内容从下面升 24 + 淡入，窗口本身不挪）。`ClipShelfView`（横向 ScrollViewer + Canvas，按 `ClipShelfLayout.X / Range / RevealTarget` 只建可见区前后各 2 张，滚轮竖拨横走）、`ClipCardView`（色带 = 程序图标平均色过 Core `ClipPreviewRules.BandStyle`：同放大卡页眉那套、饱和度 ×0.6；平均色抽成 `ClipQuickLook.IconColorAsync` 按程序缓存）。设置 › 剪贴板 最上面一行「面板样式」（分段：列表 / 卡片，副标题照 mac 的两句），换了就把开着的面板收起；选卡片时「高级」里的面板位置、面板大小、选中时原地展开预览、列表里直接显示图片变灰（mac 9bc677a5 + 44d44fe1） | 大 | R193 R194 |
| P3 | **键盘、多选、顶栏标签**（`de9b251b`）：←→ 换卡、到头不绕（第一张按 ← 不动、勾着的也不清）；⇧←→ 扩展多选；↑↓ 吞掉；⌘↑ ⌘↓ 头尾（不带动画）；⌘← ⌘→、⇧Tab 换标签；标签 = 全部 · 收藏 · 各个收藏夹 · 片段，放不下从后往前把收藏夹收进「更多 ▾」，还放不下整组收成写着当前标签的按钮；卡片样式里范围、收藏夹不出筛选标签、Tab 筛选里也不列 | 没有 | **照做**；mac 的 ⌘↑↓（文档头尾）换成 **Home / End**，⌘←→（行头行尾）换成 **Ctrl+←→**（§2 第 3 条）。`MoveSelection(wraps: false)`；`HandleCardKey` 在菜单键之后、主 switch 之前。标签：Core `ClipShelfLayout.Tabs / Current / Cycle / Middle / MiddleShift`（量左右两边实际多宽再分，同 mac 097a3c80 的改法）；「更多 ▾」是系统菜单（`MenuFlyout` + 勾）。Windows 的收藏夹筛选挂在「收藏」范围上，点收藏夹标签 = 范围收藏 + 这个收藏夹（mac 是范围全部 + 收藏夹，看到的一样，收藏夹里的都是收藏） | 中 | R195 |
| P4 | **菜单、对话框、放大预览**（`bb05dc9b`）：三个菜单从顶栏往下落在卡上（⌘K 右缘对着「操作 ⌘K」键帽、筛选对着搜索框、收藏夹列表对着那个按钮）；对话框同列表面板宽、居中、贴着顶栏上沿往上长、下面一排压暗点不到，矮屏长到顶为止、往下压到卡上；⌘Y 大卡的上限和位置是面板上面那块 | 没有 | **照做**。`AnchorShelfPalette`（Ctrl+K 右边距 86，同 mac）；对话框那一层在卡片样式里铺满三行、卡 720 宽居中顶对齐（`ClipDialogHost.SetCards`），面板高 = 318 + `ClipDialogHost.CardHeight`（量卡的自然高），窗口按工作区夹——夹住时卡自然压到下面那排卡上；这一层自己不压暗，另有一层只盖那排卡（点一下 = 取消），顶栏照常能点。放大卡 `ClipQuickLook.Show(abovePanel: true)`：可用区域的下沿换成面板上沿 − 8，在那块里居中。Windows 的大卡本来不做「从透镜 / 卡长出来」（PLAN-v9-clipboard D3），这里照旧 | 中 | R196 |
| P5 | **收尾**（`097a3c80`）：设置页头预览画底部那排卡；换标签时读屏说出新标签；降低透明度时卡的纸不透；英文的多选动词量实际宽度再分 | — | 读屏：`CycleTab` 走 `ScreenReader.AnnounceSettled`；高对比度时纸不透（Windows 没有单独的「降低透明度」，`Theme.IsHighContrast` 时实色）；量宽度见 P3。**设置页头的实时预览不做**：Windows 设置还没有页头预览，那是块 6（PLAN-v44「六页实时预览」）的事，块 6 做剪贴板那张时加卡片那一种 | 小 | R197 |
| P6 | 对话框开着、⌘K 开着时面板长高，卡片和菜单不乱跳（`e4c302bd`） | **已有**：对话框卡本来顶对齐（`ClipDialogHost._card.VerticalAlignment = Top`），开对话框、开菜单本来就一下子长到位（`HeightRequested(..., false)`） | — | — | — |
| P7 | 剪贴板条数换数字改淡入淡出（`c22c66ab`，SwiftUI numericText 的内存只涨不落） | **不适用**：Windows 底栏的条数本来就是直接换字，没有数字滚动的动画，也没有那个缓存 | — | — | — |
| A1 | **整体对齐**（PLAN-v38 §0）：底栏 = `ClipBarStatus` / `ClipBarControls` | 多选时动词在右边、没有齿轮图钉；动词加粗、主动作的字是强调色；按住 Shift 左边写一句说明，按住 Ctrl 底栏不变；条数只写看得见的 | **照 mac 改**：多选「已选 N 条」+ 合并粘贴 ↩ · 收藏 / 取消收藏 Ctrl+D · 收藏夹… · 删除 Del · 取消 Esc 都在**左边**，右边「操作 Ctrl+K ｜ 齿轮 图钉」；动词普通字重、主文字色（只有 ↩ 键帽是强调色实心、删除是危险色）；按住 Shift 左边是能点的「[Shift+Enter] 粘贴为纯文本」（键帽在前），按住 Ctrl 是「[Ctrl+Enter] 仅复制 · [Ctrl+1–9] 直接粘贴」；筛过时「n / 总数 条」（Core `PanelFooterText.ClipStatus(count, total, paused)`）；齿轮的悬停提示「剪贴板设置（Ctrl+,）」。`PanelFooter.AddVerb(left:, leadingKey:)`，有就地提示时左边的动词先藏着（mac 提示顶掉整个左半）。**启动器也用 `PanelFooter.AddVerb`：动词的字重、颜色跟着变了**（mac 启动器底栏同一套「面板里共用的几件」） | 中 | R198 |
| A2 | 空状态 = `ClipEmptyState`（符号 28 + 标题 14 semibold + 说明 12，四种） | 一行字 +「清除搜索和筛选」链接 | **照 mac 改**：空的收藏夹 / 没有匹配的条目（+ 强调色「清除搜索和筛选」）/ 还没有收藏 / 还没有剪贴板历史，用共用的 `Ui.EmptyState`；XAML 里的 `EmptyState` 换成空的 `EmptyHost`，内容按情形建。列表和卡片同一份 | 小 | R198 |
| A3 | 搜索线：符号定宽 20 + 右边 6 + 间距 6，中心 28（mac 产品体检 V7）；标签胶囊左 10、带 × 右 8、字到 × 6 | 22 + 10（中心 29）；标签 8 / 6 / 3 | **照 mac 改**（`Ui/SearchLine.cs`，启动器共用，一起变） | 小 | R199 |
| A4 | 底栏警告提示带橙色三角（mac `BarNotice.warning` / `.notice`） | 不带符号（MAC-DIFF「没记下来的复制」那条） | **照 mac 改**：`BarNotice.Create(warning:)`、`PanelFooter.ShowNotice(warning:)`；剪贴板「没记下来的复制」「只复制了第 1 条」用它，能撤销的照旧不带符号 | 小 | R199 |
| A5 | 行上按住 ⌘ 的键帽写「⌘1」 | 只写「1」 | **照 mac 改**：「Ctrl+1」（卡上同样） | 小 | R199 |
| A6 | 吸顶的分组标题：底铺满、再往下 12 从实淡到透明 | 实色底、硬边 | **照 mac 改**（`ClipHeaderView.Create(sticky: true)` 多一行 12 的渐变；高对比度不淡） | 小 | R199 |
| A7 | 清空普通历史后的结果在刘海岛 | 在底栏（MAC-DIFF PLAN-v29 第 2 批那条） | **照 mac 改**：走 `NoticeHost`（Windows 的岛就是它） | 小 | R199 |
| A8 | 放大卡页脚点「收藏」后变「取消收藏」 | 字不变（MAC-DIFF PLAN-v29 C4 那条） | **照 mac 改**：点了重建一次大卡 | 小 | R199 |
| A9 | 拖边只有左右边和下边 | 下面两个角也能拖（MAC-DIFF「面板拖边」） | **照 mac 改**：两个下角当下边（`PanelResize`，启动器、翻译浮窗共用，一起变） | 小 | R199 |
| A10 | **Ctrl+K 菜单** = `ActionMenu`（块 3 对过、留给本块，共享笔记 `block3-launch-shared-components.md`）：宽 260、内缩 5（左右的在滚动区里、滚动条贴右边）、圆角 card、regularMaterial + 发丝线 + 浮起阴影；行：能勾的菜单前面 12 的勾选列、图标 12 medium 主色、说明 11 tertiary 和键位 11 medium secondary 的纯字都显示、不能点的 0.35；子列表顶上「‹ 标题」12 semibold；空结果「没有匹配的操作 / 筛选 / 收藏夹 / 转换」12 号居中；出现从角上 0.92 放大 + 淡入，消失淡出；过滤认显示的字和中文原文 | 宽 300、内缩 6、不透明 CardSolid、没阴影；勾着的把图标换成 ✓；图标 13 次要色；键位画成键帽、和说明只显示一个；不能点的 0.45；空结果「没有匹配的条目」靠左；滚动条藏着；危险色写死 #FF3B30 | **照 mac 改**（`Clipboard/ClipPalette.cs`，剪贴板、启动器、翻译历史共用）：宽 260、上下 5 / 左右 5 在 `_rows` 上、滚动条 Auto；底换成应用内 `AcrylicBrush`（Fluent AcrylicInAppFillColorDefault 的数，每次打开按深浅色重设，高对比度实色）；勾选列（筛选、收藏夹列表、或这一级有勾着的）、图标 12 主色、危险走 `Kitty.Danger`、说明和键位都画、键位纯字、0.35；`HeaderRow`；`EmptyText`。**不改的**：阴影（ThemeShadow 让点击穿透，2026-10-28 用户报过）、从小放大（全 App 不做，0.1.0 用户定的，`Motion.cs` 文件头）、消失淡出（`Close()` 到处同步调、关完马上开另一个）、过滤认中文原文（`PaletteItem` 没存原文，要改所有建条目的地方，块 2 / 3 也在建）——都进 §6 | 中 | R199 |

**对过、本来就一样的**（不改）：窗口宽 720、总高上限 520、列表四周内缩 6、行 40 / 图片行 64、行内边距 10、图标 24、透镜按类型查表定高、分组标题「今天 · N」+ 横线、Ctrl+K 的五节和条目、对话框落下的位置和宽、放大卡的页眉取色和页脚胶囊、多选勾选圈、悬停底、多选的收藏夹列表（这次补上了锚在「收藏夹…」按钮上，原来锚在底栏右边）。

## 2. 替用户定的

1. **卡片样式是同一块面板换摆法**，不是第二块面板：Windows 的面板把状态和界面写在一起（`ClipboardPanel.xaml.cs` 近 3000 行），另起一块就得把键盘、菜单、对话框、粘贴再写一遍。mac 也是「两块面板共用一个模型」，用户看到的一样。换样式在下次呼出时生效（设置里换的那一刻把开着的面板收起，同 mac）。
2. **对话框在卡片样式里**照 mac 贴着顶栏上沿往上长；压暗只盖下面那排卡。对话框开着时底栏 / 顶栏的动作（右边一整组、左边那排动词）点不动、变淡 0.35，就地提示的「撤销」照常能点（`PanelFooter.SetActionsEnabled`，mac `.disabled(dialog != nil)`，列表样式同样）。片段填空卡（`ShowInputs`）原来不要高度，现在和别的对话框一样走 `OnDialogOpened`。
3. **键**：mac ⌘↑ ⌘↓（第一张 / 最后一张）→ **Home / End**，⌘← ⌘→（换标签）→ **Ctrl+← / Ctrl+→**；Shift+Tab 同 mac 换标签。代价同 mac：卡片样式里搜索框挪光标只剩鼠标（←→ 归卡），Ctrl+←→ 不再按词跳。
4. **卡上的键帽写「Ctrl+1」**，列表行上同样改成「Ctrl+1」（mac 两处都是「⌘1」）；`ClipLens.TitleRoom` 里给键帽留的 28 没改（按住 Ctrl 时标题列窄一点，「整行显示全」的判断照旧按 28 算，同 mac「当它在」的口径，只是宽了十几像素）。
5. **文件卡**是系统图标（40，错开叠着）+ 名字（mac 是 72 的 Quick Look 缩略图）：Windows 取缩略图要另走外壳接口，图标已经认得出是什么文件。
6. **链接卡**：取过预览的才有头图和标题；没取过的在选中时取（同列表透镜的 0.25 s、同一套拦截规则），取到后那张卡重建。mac 是每张链接卡都自己去取——一排十几张同时联网，Windows 先不这样。
7. **滚轮**：竖拨一格横走 120 × 0.8 = 96（mac 把系统的这一格原样挪到横轴）。ScrollViewer 在竖向关着时自己会不会把竖拨转成横走没上机看过：`OnWheel` 只在事件没被处理时才动，免得滚两遍（R194 要核）。
8. **置顶的库列是 INTEGER 毫秒**（Windows 的 `copied_at` 就是毫秒；mac 是 REAL 参考日期秒，两边的库本来就不互通）。
9. **设置页的「面板样式」**在本分支是剪贴板页最上面（功能开关下面）的分段按钮；块 6 已经把面板位置等几行挪到第一组、留好了缩略图画法，**并的时候换成缩略图选项、放进块 6 的 `AddClipboardLookRows` 最前面**（R193「并的时候」那段代码）。

## 3. 交接（REVIEW「PLAN-v39」，审查方在 Mac 上写的，没编译）

**核验顺序**：R192 → R193 → R194 → R195 → R196 → R197 → R198 → R199。每条照 `AGENTS.md`「每一批的流程」和自查清单。

### R192（P1）剪贴板条目能置顶
- 改了什么：`Core/Schema.cs`（第 13 步、`DropHalfTops`；**并的时候和块 4 的第 12 步 `shots.ocr_text` 撞一处**：两步都留、12 在前，`CurrentVersion` 13）、`Storage/Database.cs`（读写 `top_at`、`SetTop`、`SetFavorite(false)` 清 `top_at`、`SetSynced` 收藏变 0 清）、`Clipboard/ClipEntry.cs`、`ClipboardStore.cs`（`ToggleTop`、取消收藏 / 撤销 / 同步落地守不变式）、`Core/ClipOrder.cs`、`ClipboardPanel.xaml.cs`（`Refresh` 排序和分组键、Ctrl+K「置顶 / 取消置顶」、`ToggleTop`）、`ClipListView.cs`（分组标题 `SectionTitle`）、英文进 `L10nTable.Panels.cs`。
- 先核对：`Batch1CoreTests` 里迁移的那几个按 `Schema.Steps.Count` 算的照过；`PlanV39ClipboardTests.SchemaAddsTopAtLast`；用 0.5.0 的库打开（列补上、旧数据不丢）；**用 0.5.0 打开新库**（user_version 13 比它新，一步都不跑、照常能用）。
- 要你们做：编译、单测；手测 2800–2809。

### R193（P2）卡片样式：窗口、摆法、设置
- 改了什么：`Clipboard/ClipboardPanel.xaml`（根 Grid 起名 `Root`，空状态换成 `EmptyHost`）、新文件 `ClipboardPanel.Cards.cs`、`Shell/OverlayWindow.cs`（`Cards`、`PositionShelf`、`ApplyHeight` 底边不动、入场、不能拖）、`Shell/PanelResize.cs`（`Enabled`）、`Ui/SearchLine.cs`（`SetCapsule`）、`Ui/PanelFooter.cs`（`SetTopBar`）、`ClipDialogs.cs`（`SetCards`、`CardHeight`）；设置：`App/Settings.cs` `ClipboardStyle`、`Core/Sync/SettingsSyncMap.cs`（**Shared +1**：`clipboardStyle`，C 组 +0）、`Storage/SettingsSyncFields.cs`、`Storage/ArchiveService.cs`（导出导入）、`Core/SettingsIndex.cs`（`clipboard.style`，在剪贴板页外面那一层）、`Settings/SettingsWindow.cs`（「面板样式」一行、高级里四行变灰）。
- 先核对：XAML 生成的 `Root` / `EmptyHost` 字段名不和别的撞；`Root.Children` 里换来换去的顺序（`Footer` 和正中那组在同一行、正中那组在上面）；切回列表后搜索线、底栏、对话框回到原位（再切一次卡片没有重复的子元素）；`SettingsSyncTests`（117 / 27）、`SettingsIndexTests.EveryItemIsAnchoredOnce`、导出导入的 `ArchiveInteropTests`。
- **并的时候（主会话）**：`Settings/SettingsWindow.cs` 和块 6（`claude/win-v38-settings`，设置窗整个换成 mac 的侧栏 + 分组表单）必撞。**取块 6 的那份**，再照下面接上「面板样式」（块 6 已经在 `Thumbnails.cs` 留了 `PanelStyle(string)`、在剪贴板预览里读 `ClipboardStyle`）——丢掉本分支 `BuildClipboard` 里那行分段按钮和 `BuildClipboardAdvanced` 里的 `listOnly` 那一段：

  ```csharp
  // AddClipboardLookRows() 最前面（mac PanelStyleRow，在页头预览底下、面板位置上面）
  var settings = SettingsService.Current;
  var listOnly = settings.ClipboardStyle != "cards";
  var styles = new[] { "list", "cards" };
  var captions = new[] { T("屏幕上方的列表"), T("屏幕底部一排卡片") };
  Anchor("clipboard.style", AddCard(Thumbnails.Row(T("面板样式"), index => captions[index],
      T("卡片样式固定在屏幕底部、横跨整块屏幕，「面板位置」「面板大小」只管列表。"),
      new[] { T("列表"), T("卡片") }, index => Thumbnails.PanelStyle(styles[index]),
      Array.IndexOf(styles, settings.ClipboardStyle) is var at and >= 0 ? at : 0,
      index =>
      {
          settings.ClipboardStyle = styles[index];
          SettingsService.Save();
          OverlayHost.HideKind(OverlayKind.Clipboard);   // 换样式时开着的面板收起（同 mac）
          BuildPage("clipboard");                         // 下面三行跟着变灰 / 变回来，预览跟着换
      })));
  // 接着块 6 原来的三行，各自 var 接住，最后：
  foreach (var card in new[] { position, lens, imageRows }) { SettingsUi.SetEnabled(card, listOnly); }
  // 「链接显示网页标题和图片」卡片样式里也管用，不变灰。BuildClipboardAdvanced 的「面板大小」同样 SetEnabled(card, listOnly)。
  ```
  `SettingsIndex` 里 `clipboard.style` 本分支登记在剪贴板页外面那一层（`null` 子页），和块 6 的第一组一致，不用改。
- 要你们做：两块缩放不同的屏上各开一次（窗口按鼠标所在屏、宽是工作区宽 − 16）；任务栏在左 / 上 / 自动隐藏时底边对不对；手测 2810–2822；截图 `clip-shelf-*`（浅 / 深 / 高对比度，1920 和 1366 宽）。

### R194（P2）卡片和那一排
- 改了什么：新文件 `Clipboard/ClipCardView.cs`、`ClipShelfView.cs`；`ClipQuickLook.cs`（`IconColorAsync` 抽出来、按程序缓存）、`ClipIcons.cs`（`AppIcon(..., dip, ...)` 40 的图标）；Core `ClipShelfLayout.cs`、`ClipPreviewRules.BandStyle`。
- 先核对：`Grid` 的负外边距（选中圈 `Margin = -5`）画不画得出来、会不会被 Canvas 裁掉（不行就把圈挪到 `ClipShelfView` 的 Canvas 上单独摆一块，同列表的高亮）；色带的上两个角圆不圆（`_tint` 自己设了上两个角的圆角）；**竖拨滚轮**：ScrollViewer 自己转没转、有没有滚两遍（§2 第 7 条）；5000 条时左右键连发不卡（只建十来张）；拖一张卡出去到资源管理器 / 记事本照常（同列表的拖出）。
- 要你们做：手测 2823–2834；内存探针里加一次卡片样式呼出（mac 097a3c80 量过：卡片呼出后比列表多 5 MB 左右）。

### R195（P3）键盘和顶栏标签
- 改了什么：`ClipboardPanel.Cards.cs`（`HandleCardKey`、`UpdateShelfTabs`、`SelectTab`、`CycleTab`、`LayoutShelfBar`、`MoreButton`）、`ClipboardPanel.xaml.cs`（`MoveSelection(wraps:)`、卡片样式不出范围 / 收藏夹标签、筛选面板不列它们）。
- 先核对：输入法组字时 ←→ 归输入法（`_composing` 在最前面就 return 了）；Home / End 在搜索框里有字时也是换卡（§2 第 3 条）；英文界面多选时顶栏左边那一排不压到正中（`MiddleShift` 往右挪），窄屏（1366）多选时标签整组收成一个按钮。
- 要你们做：手测 2835–2846。

### R196（P4）菜单、对话框、放大预览
- 改了什么：`ClipboardPanel.Cards.cs`（`AnchorShelfPalette`、`SetShelfScrim`、`CardsHeightDip`）、`ClipboardPanel.xaml.cs`（`OpenPalette` 分支、`OnDialogOpened / Closed`、`ShowQuickLook(abovePanel:)`、多选「收藏夹…」的锚点）、`ClipDialogs.cs`、`ClipQuickLook.cs`（`Show(abovePanel:)`）。
- 先核对：`ClipDialogHost.CardHeight` 在对话框刚建好、还没排版时 `Measure` 量得出（量出 0 的话面板不长，对话框会盖在顶栏和卡上——改成 `DispatcherQueue.TryEnqueue` 里再要一次高度）；Ctrl+K 菜单 8.5 行在 266 高的那排卡里放得下、不被裁；对话框开着时顶栏 / 底栏的动作变淡点不动、「撤销」能点（`PanelFooter.SetActionsEnabled`）。
- 要你们做：手测 2847–2856。

### R197（P5）读屏、高对比度
- 改了什么：同上几个文件。
- 先核对：`--a11y-audit` 卡片样式：卡有名字（标题，详情）、选中的 ItemStatus「已选中」、标签按钮有名字和「已选中」、「更多 ▾」有名字；讲述人里 Ctrl+←→ 换标签念新标签。
- 要你们做：手测 2857–2860。

### R198（A1 A2）底栏和空状态照 mac
- 改了什么：`Ui/PanelFooter.cs`（`AddVerb(left:, leadingKey:)`、动词不加粗不上色、`ClearActions` 连左边一起清、就地提示时左边动词藏着）、`ClipboardPanel.xaml.cs`（`UpdateFooter` 重写、`FooterHint`、`AddFooterIcons`、`VisibleTotal`、`UpdateEmptyState` 四种）、Core `PanelFooterText.ClipStatus(count, total, paused)`（`PanelFooterTextTests` 加了三条）。
- 先核对：**启动器底栏**的「主动作 ↩」原来字是强调色加粗，现在是主文字色、不加粗（键帽照旧强调色实心）——和 mac 启动器一样，截图对一下 `launcher-*`；`--ui-snapshots` 的 `clip`、`clip-multi`（多选动词在左边）、空状态几张；按住 Ctrl 150 ms 后底栏左边换字、松开换回。
- 要你们做：手测 2861–2865。

### R199（A3–A9）其余对齐
- 改了什么：`Clipboard/ClipPalette.cs`（A10，启动器、翻译历史的 Ctrl+K 一起变）、`Ui/SearchLine.cs`（符号 20 + 12、标签胶囊内边距）、`Ui/BarNotice.cs`（`warning`）、`ClipRowView.cs`（键帽「Ctrl+N」、吸顶标题的渐隐）、`ClipboardPanel.xaml.cs`（清空后的提示走 `NoticeHost`、放大卡「收藏」重建）、`Shell/PanelResize.cs`（下角当下边）。
- 先核对：`AcrylicBrush` 在不激活的浮层里画不画得出模糊（画不出时是 FallbackColor 的实色，也行）；菜单 260 宽时启动器 / 翻译历史 Ctrl+K 里长的名字截得合适；启动器 `LauncherPanel` 按 `RowHeight` 和 `+ 12` 算菜单高（内缩从 6 改成 5，多 2 不碍事）；启动器、翻译浮窗的搜索线和拖边跟着变了（截图对一下）；吸顶标题的渐隐不挡住下面行的点击（`IsHitTestVisible = false`）。
- 要你们做：手测 2866–2869。

### 并的时候（主会话）

本分支和别的块试并过（`git merge-tree`）：
- **块 3**（`claude/win-v38-launch`）：干净。`PanelFooter` 动词那一段、`SearchLine` 的放大镜和标签边距照块 3 的一字不差写了；块 3 的 `Left.Spacing = 10` 并进来以后，本分支左边动词的 `Margin = -6` 正好让动词之间是 12。
- **块 4**（`claude/win-v38-shot`）：`Core/Schema.cs` 撞一处——两边都在第 11 步后面加了一步：**两步都留，块 4 的 `shots.ocr_text` 是 12、本分支的 `clips.top_at` 是 13**（本分支已经写成 13）。
- **块 5 / 块 7**：`SettingsSyncTests` 的 Shared 条数撞——各块加的合起来（本块 +1）。
- **块 6**（`claude/win-v38-settings`）：`Settings/SettingsWindow.cs` 撞——取块 6 的，照 R193「并的时候」那段接上「面板样式」。
- **块 2**：干净（块 2 的「转换 ›」子菜单空结果写「没有匹配的转换」，英文在本分支 `L10nTable.Panels.cs`）。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v39：剪贴板置顶和卡片样式，面板整体对齐 mac」，2800–2869）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。2800–2809 置顶，2810–2822 卡片窗口和设置，2823–2834 卡片和那一排，2835–2846 键盘和标签，2847–2856 菜单和对话框，2857–2860 读屏，2861–2869 对齐。没用完的号空着。

### 置顶（R192）（2800–2809）

2800. Win+V（或剪贴板的键）打开剪贴板，在一条几天前的文字上 Ctrl+K →「收藏」那一节有「置顶」（右键菜单里也有，没有键位）；选它 → 底栏「✓ 已置顶」，这条带上 ★，挪到列表最上面一组「置顶 · 1」，下面才是「今天」「昨天」；收起再打开 → 选中的就是它，按住 Ctrl 它的键帽是「Ctrl+1」。
2801. 再置顶一条更新的 → 它排在第一条置顶的下面（先置顶的在上）；在别的程序里复制一句新的再打开 → 新的那句在「今天」最前面，两条置顶的还在最上面。搜一个只有其中一条置顶的词 → 命中的那条置顶照样在最上面一组「置顶 · 1」。
2802. 在置顶的那条上 Ctrl+K →「取消置顶」→ 底栏「已取消置顶」，它回到原来那一天的位置，★ 还在、选中还在它上面；再置顶、按 Ctrl+D 取消收藏 → 同时不再置顶；再 Ctrl+D 收藏回来 → 不会自己回到置顶那一组。
2803. 勾选三条（其中一条已置顶）Ctrl+K →「置顶」→ 三条都在最上面一组；再 Ctrl+K →「取消置顶」→ 三条都回原位。Shift+Tab 切到「收藏」→ 置顶的同样在最上面一组。勾着两条置顶的、一条普通的按 Enter 合并粘贴 → 顺序照复制先后，不是先粘置顶的。
2804. 在一条超过保留天数的旧条目上置顶、再取消收藏 → 底栏「超过 N 天，收起面板后会被清理 · 撤销 Ctrl+Z」；按 Ctrl+Z → 又是收藏、**又回到置顶那一组**。
2805. 设置 › 通用 › 功能 里关掉剪贴板（片段开着）→ 面板里只有片段、没有「置顶」这一组，Ctrl+K 里也没有「置顶」；打开回来 → 置顶的那几条还在最上面。
2806. 两台 Windows（或一台 Windows 一台 Mac）同一个同步文件夹：这台置顶一条文字收藏 → 另一台上它只是一条收藏、不在最上面；在另一台取消它的收藏 → 同步后这台这条既不是收藏、也不再置顶。
2807. 导出设置和数据（带「片段与收藏」）→ 文件里那条收藏没有置顶的字段；在另一个测试档导入 → 是收藏、不置顶。
2808. 用这一版置顶一条、退出；装回 0.5.0 打开（照常能用）、取消那条的收藏、退出；再装回这一版 → 那条不是收藏、也不在置顶那一组。
2809. 启动器「cb 词」、片段占位符 {clipboard:1} → 照旧按复制时间取第 1 条，不是置顶的。

### 卡片样式：窗口和设置（R193）（2810–2822）

2810. 设置 › 剪贴板 最上面一行「面板样式」：列表 / 卡片，副标题「屏幕上方的列表」；ⓘ 写「卡片样式固定在屏幕底部、横跨整块屏幕，「面板位置」「面板大小」只管列表。」选「卡片」→ 副标题变「屏幕底部一排卡片」。
2811. 选了卡片后进「高级」：「选中时原地展开预览」「列表里直接显示图片」「面板位置」「面板大小」变淡、点不动；换回列表 → 恢复。
2812. 面板开着（固定着）时在设置里换样式 → 面板收起；再按键 → 是新的样子。
2813. 卡片样式按剪贴板的键 → 鼠标所在那块屏的**底部**横跨一条（左右、底下各留一点，任务栏上方），从下面升上来；里面上面一条顶栏、下面一排卡。再按一次键 / Esc → 收起。
2814. 两块缩放不同的屏（100% / 150%）：鼠标在哪块屏，卡片就出在哪块屏底部、宽度刚好是那块屏的工作区宽。任务栏放在左边 / 上边 / 自动隐藏时，底边贴着工作区底边。
2815. 卡片样式按住面板空白处拖 → 拖不动；面板四边、四角都拖不出改大小的光标。
2816. 顶栏：左边「N 条」（筛过时「n / 总数 条」），正中一个圆角的搜索框（放大镜、「搜索剪贴板，Tab 筛选」）+ 一排标签「全部 · 收藏 · 各个收藏夹 · 片段」，右边「粘贴 ↩ · 操作 Ctrl+K ｜ 齿轮 图钉」。
2817. 打字搜索 → 那排卡实时换；没结果 → 卡的位置是「没有匹配的条目」+「清除搜索和筛选」，点它回到全部。
2818. 搜索框里输入法组字时，←→ 归输入法（选候选），不换卡。
2819. 清空所有历史的测试档：卡片样式打开 →「还没有剪贴板历史 / 复制的文本、图片和文件会出现在这里」。
2820. 导出设置 → 文件里 `"clipboardStyle": "cards"`；导入到另一个测试档 → 那边也是卡片。同步文件夹里两台 Windows（或和 Mac）：一台换成卡片，另一台跟着变。
2821. 设置窗左上角搜「卡片」「横排」「样式」→ 有「面板样式」，点了落到那一行、描两秒。英文界面：Panel style · List / Cards。
2822. 换回列表 → 面板回到屏幕上方、搜索线 56 高、底栏在下面，一切同以前（对话框、Ctrl+K、拖边都正常）。

### 卡片和那一排（R194）（2823–2834）

2823. 一张卡：顶上一条色带（来源程序图标的颜色、比放大卡的页眉淡），写类型（文本 / 链接 / 代码…）和「多久前」，右上一个大的程序图标，收藏的带黄 ★；中间预览；底下一行「70 字」（有备注时是备注）。
2824. 各种类型：长文字排满、底下渐隐；代码 / JSON 等宽着色；颜色整块填色、中间 HEX；图片在棋盘格上按比例放下；文件是几个系统图标 + 名字；链接是（取过的）头图 + 标题 + 网站 + 网址。
2825. 没有来源程序的（自己新建的片段）：色带是中性灰、右上是种类色块。
2826. 置顶的几张在最前，和后面的卡之间一道竖线。
2827. 单击一张 → 选中（外面一圈强调色）；双击 → 粘贴；打开「单击条目直接粘贴」后单击就粘贴。
2828. 鼠标停在一张上 → 淡淡一层底；收起再打开，上次停的那张没有残留的底。
2829. 普通鼠标竖着拨滚轮 → 那一排横着走（往下拨往右）、一格走一点多三分之一张卡，**不会**一拨走两倍；触控板左右划、Shift + 滚轮照常横走。
2830. 5000 条的测试库：按住 → 连发，跟手、不卡；End 跳到最后一张一下到位（不一路滚过去）。
2831. 选中一个链接、停 0.25 秒 → 它的卡换成头图和网页标题（取过的下次直接有）；关掉 设置 › 剪贴板 › 高级「链接显示网页标题和图片」→ 卡上只有主机名、不联网。
2832. 把一张图片卡拖到资源管理器 → 拷出一个 PNG；把一张文字卡拖到记事本 → 字进去；勾两张文字拖 → 合并的字。拖出去放下了面板照常收起（固定着不收）。
2833. 右键一张卡 → 和 Ctrl+K 同一份菜单（系统右键菜单的样子）。
2834. 深色、高对比度：卡的纸不透、字看得清；色带上的字白 / 黑跟着底色深浅换。

### 键盘和顶栏标签（R195）（2835–2846）

2835. ←→ 一张张换、跟着滚到看得见；在第一张按 ← 不动；最后一张按 → 不动。
2836. 勾了两张时在第一张按 ← → 不动，勾着的也不清。
2837. Shift+→ 从当前这张往右一张张勾上（多选），Shift+← 收回；顶栏左边「已选 N 条」和一排动词。
2838. ↑↓ 什么都不做；Home → 第一张，End → 最后一张（多选取消）。
2839. Ctrl+→ / Ctrl+← / Shift+Tab → 顶栏的标签一个个换（到头绕回去），那排卡跟着换；点一个标签也一样。
2840. 卡片样式的搜索框里没有「收藏」「某收藏夹」这类粉色筛选标签；Tab 打开的筛选面板里没有收藏、各个收藏夹、片段这几项（只有类型、形态、来源、管理收藏夹…）。
2841. 建五六个名字长的收藏夹，把窗口放在 1366 宽的屏上 → 标签放不下时后面的收藏夹收进「更多 ▾」，点开是菜单、当前的那个打勾；停在被收起来的那个收藏夹上时「更多 ▾」是强调色。
2842. 1366 宽的屏上再多选几张（顶栏左边一长排动词）→ 标签整组收成一个写着当前标签名字的「全部 ▾」，搜索框变窄但不压到左边的动词。
2843. 英文界面、多选 → 左边「2 selected」那排没被截成「2…」，正中那组往右让开。
2844. 停在一个收藏夹的标签上，在另一台电脑把这个收藏夹删了、同步过来 → 标签回到「全部」（或收藏）。
2845. 停在一个收藏夹的标签上，按全局的「片段」键 / 启动器 sn → 切到「片段」标签，看到的是全部片段（不是「片段 ∩ 收藏夹」）。
2846. 剪贴板关着、片段开着：卡片样式里没有标签那一组，搜索框写「搜索片段，Tab 筛选」。

### 菜单、对话框、放大预览（R196）（2847–2856）

2847. Ctrl+K → 菜单从顶栏往下落在卡上，右缘对着「操作 Ctrl+K」；面板不长高。Tab → 筛选面板从搜索框左缘下面落下。菜单本身（列表样式、启动器、翻译历史同样）：宽一点点窄了（260）、底是半透明的磨砂、键位是灰色小字（不是键帽）、有说明的行说明和键位都在；筛选面板每行前面一列勾、勾着的是品牌粉 ✓ 而图标照旧在；进「移到收藏夹 ›」顶上一行「‹ 移到收藏夹」；打一串不存在的字 →「没有匹配的操作」居中。
2848. 多选点「收藏夹…」→ 收藏夹列表从那个按钮下面落下（列表样式里是从按钮上方弹出、左缘对齐）。
2849. Ctrl+E 编辑一条文字 → 编辑框贴着顶栏上沿往上长出来（面板变高、底边不动），宽度和列表面板一样、居中；下面那排卡压暗，点压暗的地方 = 取消；顶栏还看得见。
2850. 新建片段（Ctrl+N，在片段标签上）、备注、新建收藏夹、管理收藏夹、清空普通历史的确认卡 → 同 2849 往上长；关掉后面板缩回 318。
2851. 1366 × 768 的屏上开最高的那个对话框（管理收藏夹、带很多收藏夹）→ 面板长到屏幕顶为止，对话框往下压到卡上，保存 / 完成按钮看得见。
2852. 对话框开着时顶栏的「粘贴」「操作」、齿轮、图钉变淡、点不动（列表样式的底栏同样）；管理收藏夹里删一个，底栏 / 顶栏的「撤销」照常能点。片段里带 {input:称呼} 的按 Enter → 填空卡同样往上长。
2853. 选中一张按 Ctrl+Y（或空格）→ 放大卡出在面板**上面**那块的正中，不盖住卡；←→ 换卡，大卡跟着换。
2854. 放大卡页脚点「收藏」→ 变成「取消收藏」。
2855. 图片卡按 Ctrl+Y → 大卡的上限是面板上面那块（不是整块屏的 90%）。
2856. 对话框开着时按 Ctrl+Y / Ctrl+K → 不弹（同列表）。

### 读屏、高对比度（R197）（2857–2860）

2857. 讲述人开着：←→ 换卡念「标题，种类」；Ctrl+←→ 换标签念新标签的名字。
2858. 讲述人用扫描模式摸到一张卡 → 念「标题，70 字」这类，选中的念「已选中」；标签按钮念名字和「已选中」。
2859. `--a11y-audit` 卡片样式 0 / 0。
2860. 高对比度主题：卡、标签、搜索框都看得见边，选中圈是系统的高亮色（或强调色）看得清。

### 对齐（R198 R199）（2861–2869）

2861. 列表样式勾两条：底栏左边「已选 2 条 · 合并粘贴 ↩ · 收藏 Ctrl+D · 收藏夹… · 删除 Del · 取消 Esc」，右边「操作 Ctrl+K ｜ 齿轮 图钉」；两条都已收藏时是「取消收藏」。
2862. 列表样式按住 Shift → 底栏左边「[Shift+Enter] 粘贴为纯文本」（键帽在前，能点）；按住 Ctrl 150 ms → 「[Ctrl+Enter] 仅复制 · [Ctrl+1–9] 直接粘贴」、每行右边出「Ctrl+1」…；松开换回条数。
2863. 底栏的「粘贴」「操作」是普通字重的主文字色，只有 ↩ 键帽是强调色实心；启动器底栏同样。
2864. 搜一个词：底栏「3 / 120 条」；清空搜索 → 「120 条」。
2865. 空状态：空的收藏夹（文件夹符号 +「这个收藏夹还是空的」+「在别的条目上按 Ctrl+K…」）、还没有收藏（星 + 说明）、搜不到（放大镜 +「清除搜索和筛选」）。
2866. 搜索线的放大镜和下面行首的图标上下对齐（同一列）；筛选标签「收藏 ×」左右的空匀称；启动器的搜索线一样。
2867. 底栏的「刚才有 N 条疑似密钥…没有记录 · 设置…」「只复制了第 1 条…」前面有橙色三角；「已删除 · 撤销」没有符号。
2868. Ctrl+K「清空普通历史…」确认 → 结果在顶部（或底部，看 设置 › 通用「提示显示在」）的提示里，不在面板底栏。
2869. 剪贴板面板、启动器、翻译浮窗拖下面两个角 → 只改高度（同拖下边），宽度只能拖左右边改。往下滚列表，吸顶的分组标题底下是淡出的、不是一道硬边。

## 5. 更新日志建议（0.6.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "scope": "剪贴板", "text": "条目能置顶：Ctrl+K 或右键「置顶」，置顶的排在列表最上面一组「置顶」，置顶的一定是收藏；只在这台电脑，不同步", "textEn": "Pin items to the top: choose Pin to Top from Ctrl+K or the right-click menu. Pinned items stay in a Pinned group at the top and are always favorites. Pins stay on this PC and don’t sync" },
{ "type": "feat", "scope": "剪贴板", "text": "面板能换成屏幕底部一排卡片：设置 › 剪贴板「面板样式」选「卡片」；←→ 换卡，Ctrl+←→ 在全部、收藏、各个收藏夹、片段之间换", "textEn": "The clipboard panel can be a row of cards along the bottom of the screen: choose Cards under Settings › Clipboard › Panel style. Use ←→ to move between cards and Ctrl+←→ to switch between All, Favorites, your collections, and Snippets" },
{ "type": "ui", "scope": "剪贴板", "text": "面板照 Mac 版对齐：多选的动作挪到底栏左边，按住 Shift / Ctrl 时底栏显示对应的快捷操作，搜过时显示「n / 总数 条」，空的时候有图标和说明", "textEn": "The panel now matches the Mac version: multi-select actions sit on the left of the bottom bar, holding Shift or Ctrl shows the matching shortcuts, filtered lists show “n of total”, and empty states have an icon and a hint" }
```

## 6. `MAC-DIFF.md` 要改的

**删掉**（照 mac 改掉了）：
- 「其他窗口」末尾「mac 2026-11-24 做过的剪贴板「卡片样式」，11-26 mac 整个删了，不用跟。」——mac 0.11.0 又加回来了，这一版跟了。
- 「面板拖边」那条里「下面两个角也能拖（一次改宽和行数，Windows 用户习惯拖角）」：改成只有左右边和下边（同 mac）。
- PLAN-v29 第 2 批「面板里清空普通历史」那条的「确认后的提示在面板底栏（mac 刘海岛）」；同一条后半句「卡上的「清空」是红字按钮（mac 实心危险色按钮）」也删：mac 是 `DangerButton`（带边框按钮 + 危险色标题），和 Windows 一样。
- 「没记下来的复制」那条的「底栏那一句前面没有橙色三角」。
- 「放大卡」（PLAN-v29 C4）那条的「点了页脚「收藏」那颗字不变成「取消收藏」」。

**加上**（新的长期例外，都写了为什么）：
- **剪贴板卡片样式**（PLAN-v39）：键位 mac ⌘↑↓ → Home / End、⌘←→ → Ctrl+←→（Windows 没有 ⌘，Ctrl+←→ 是最接近的「整行」级移动）；文件卡是系统图标不是 Quick Look 缩略图（取缩略图要另走外壳接口，见 §2 第 5 条）；链接卡只在选中时取预览（一排十几张同时联网，见 §2 第 6 条）；放大卡不从卡长出来、只淡入落下（同列表，PLAN-v9-clipboard D3：WinUI 的窗口不能边缩放边保持亚克力）；从底边升起是内容升起、窗口不动（窗口逐帧挪会和 DWM 的阴影打架，同 PLAN-v7 §1「退场不淡出」的理由）。
- **Ctrl+K 菜单**（PLAN-v39 A10）：没有浮起阴影（ThemeShadow 让点击穿透到后面的条目，2026-10-28 用户报过）；出现只淡入 + 挪 6、不从角上放大（全 App 不做从小放大，0.1.0 用户定的）；关掉不淡出（`Close()` 关完常马上开另一个菜单）；过滤只认显示的那种语言（同原来 PLAN-v37 C 那条）。
- **剪贴板面板整体**（PLAN-v38 §0 逐项对过）：字号照 PLAN-v7 §2.1 的换算（mac 13 → 14、11 → 12：Segoe UI 同样的号看着比 SF 小一圈，是字体不同，不是习惯）；卡片和高亮的圆角 8 / 4（mac 10 / 6：DWM 的窗口圆角只有 8，里面按同心规则缩，PLAN-v7 §1）；窗口外壳、阴影、亚克力、退场不淡出（DWM 画的）。
