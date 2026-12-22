# Kitty Tools Windows 版：第四十八版方案（剪贴板面板跟上 mac 0.12.0，片段改成插件）

2026-12-22。`PLAN-v47.md` 的「clip」块：mac 更新日志 0.12.0 第 14 条（范围标签）、第 37 条（片段挪进插件）、第 87 条（行右边只写时间），和第 90 91 92 条里剪贴板那一半；
再把剪贴板面板（列表、卡片两种样式）、放大预览、三个菜单、所有对话框对着 `f50c5fbe` 整个过了一遍。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-clip`（从 `claude/win-v47` `d20f762e` 切），代码六个提交：
`20137518` 范围标签、`eee98e1b` 片段挪进插件、`3232b5eb` 行右边只写时间和整个面板的对齐、`52a97f4e` 卡片样式的搜索框不跟着菜单换字、`2a3d8c4e` 卡片样式里放大预览的高照 mac、`c4b8cedf` 三处编不过的；规格和本页另几个提交。
没有 .NET，另写小脚本查过这一版改的 `.cs`：同名变量、缺 `using`、两个命名空间都有的类型名、参数个数和具名参数、类型上有没有这个成员、静态方法里用实例成员、
没人读的私有字段、`async` 里没有 `await`（查出的三处就是 `c4b8cedf`）。类型转换、可空、XAML 运行时的问题这样查不出来，**照旧先编译**。
新的纯函数单测在 `KittyTools.Tests/PlanV48Tests.cs`（标「照 mac」的期望值别改，对不上改代码）。REVIEW 号 R249–R256，手测 3470–3529。

- **对照的 mac**：`ca632af1` `3c77e725`（范围标签）、`d10dcf0d`（片段挪进插件）、`19290123`（界面做减法第一批，剪贴板那半）、`d46bb93a`（六种颜色、字号六档，剪贴板那半），
  现在的样子以 `f50c5fbe` 为准。逐条的数、文案、期望值抄在 `reference/mac-0.12/a1-clipboard.md`（下面简称「规格」）。
- **对照的 Windows**：`claude/win-v47`（0.6.0 + 共用底子）。路径相对 `windows/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| C1 | **范围标签**（`ca632af1` `3c77e725`，日志 14）：列表样式的搜索框右边一排标签——全部、收藏、各个收藏夹、片段，和卡片样式顶栏是同一份；放不下从后往前把收藏夹收进「更多 ▾」，再放不下整组收成写着当前标签的一个按钮；右键一个标签有「管理收藏夹…」。设置 › 剪贴板「搜索框右边显示收藏和收藏夹」，键 `clipboardListTabs`，默认关，跟着导出和同步。开着时范围和收藏夹不出粉色标签、Tab 筛选里不列、⇧Tab 和 ⌘← ⌘→ 换标签；关着时一个字不变 | 只有卡片样式有这一排（`ClipboardPanel.Cards.cs`）；列表样式靠粉色标签、Tab 筛选、Shift+Tab 在三个范围里转。收藏夹新建、改名以后，顶栏的标签要等下一次换范围才跟着变 | **照做**。那一排从 `ClipboardPanel.Cards.cs` 挪到新文件 `ClipboardPanel.Tabs.cs`，**一份控件两种样式共用**：呼出时按设置摆到搜索线右边（`SearchLine.SetTrailing`）或顶栏正中。分配用同一个 `ClipShelfLayout.Middle`，列表那一次的可用宽是新的 `ClipShelfLayout.ListRoom`。⌘← ⌘→ 换成 Ctrl+← Ctrl+→。标签跟着收藏夹的增删改名当场变。设置行、索引、锚点、同步表 Shared、导出导入都登记了 | 中 | R249 |
| C2 | **片段挪进插件**（`d10dcf0d`，日志 37）：键 `feature.snippets`、默认开、数据、快捷键、同步都不动；升级上来照旧，新装第一次启动写成关。插件里排最前、归「记录与提醒」；没添加时各处入口都不露，启动器打「片段」出「添加「片段」插件」。速查表跟着功能开关换（`ShortcutsSheet.groups(enabled:)`） | 片段是功能：设置侧栏「文字与搜索」里有它一页、顶上有总开关，新装开着。速查表不管开关，什么都列 | **照做**。`Features.IsPlugin` / `DefaultOn` / `PluginWords` / 枚举先后、`PluginCatalog` 一条、`SettingsSidebar`；设置页换成插件页的样子（没有启用，页底「关于这个插件」）。快捷键页、托盘里照旧挨着剪贴板。速查表只列开着的功能，剪贴板关着、只剩片段时那一组换成片段的名字和图标（这同时去掉了 MAC-DIFF 里的一条旧例外） | 中 | R250 |
| C3 | **每一行右边只写时间**（`19290123` A3，日志 87）：刚刚、30秒、5分钟、14:02、昨天、9月25日；左边看不到来源图标的（颜色、图片缩略图、图标取不到）才写「名字 · 时间」；来源名字在选中展开后的元信息行里写一次，不再画小图标；只有时间的那一格按字宽放，标题多 128 | 「来源 · 3 分钟前」一格最宽 220；元信息行有 16 的图标 + 名字；卡片色带「3 分钟前」 | **照做**。短写法在 Core `ClipTime`，哪些写名字在 `ClipLens.NamesSource`，中英两套照 mac。图标在不在：先按「记着完整路径就算有」，真取不到时记下来、列表重画一遍补上名字（`ClipIcons.AppIconMissing`），不在界面线程上查文件 | 中 | R251 |
| C4 | **图片行选中时原地长大**（mac 早先就有，规格 6.1）：高 64 → 116，图长到 108 高、换成棋盘格底上的整张，透镜只剩元信息行 | 行还是 64，下面的透镜里再画一张同样的图 | **补上**。`ClipLens.HeadOf` / `PictureSize`，行自己跟着换选中那条曲线逐帧长（`ClipRowView.StepExpansion`），窗口的高多算这一截（`PanelMetrics.ClipboardHeightFor(taller:)`） | 小 | R251 |
| C5 | **空状态换成猫**（`19290123` C2，日志 90）：空历史、没有收藏、空收藏夹 | 符号 + 标题 + 说明 | **照做**：`EmptyState.WithCat`；搜不到照旧 | 小 | R252 |
| C6 | **列表高亮圆角 10**（旧账） | 4（悬停底、勾中底、「新建片段」虚线框也是） | **照改**：`ClipListLayout.HighlightRadius`，几处同一个常数 | 小 | R252 |
| C7 | **字号六档、六种颜色**（`d46bb93a`，日志 91 92） | 11 / 12 / 13 / 15 / 22 各写各的 | 这一块的文件里字号全部改取 `Theme.Size`；片段的色块是「记录与提醒」的黄；链接卡没有头图时的渐变取图标主色、取不到是蓝 | 小 | R251–R255 |
| C8 | **放大预览**（⌘Y）：窗口里内缩 6 的一张卡，页眉 40（来源图标的主色）、正文按类型、页脚左边粘贴 / 复制 / 按类型的第 3 个、最右操作；跟着选中走 | 内容铺满整扇窗口，页眉用图标的平均色；颜色、链接直接借透镜的样子；棋盘格是几万个小方块；卡片样式里最高只到面板上面那块的九成 | **重排**（`ClipQuickLook.cs` 大半重写）。图标主色的算法照 mac 搬进 Core（`IconAccent`）；棋盘格改成一行一条的渐变 | 大 | R253 |
| C9 | **⌘K、筛选、收藏夹菜单**：打开时搜索线换占位字和符号，筛选每行右边写是哪一种，来源带程序图标，过滤时节和节之间的线还在，放不下露半行，底栏那颗再点一下是收起 | 占位是「过滤操作」「过滤筛选项」，符号不换；行尾没有种类；过滤时没有线；再点一下是重开 | **补上**（`ClipPalette.cs`、`FilterItems`、`ToggleMenu`、`UpdatePalettePlaceholder`）。启动器、翻译历史的 Ctrl+K 用同一个控件，一起变 | 中 | R254 |
| C10 | **对话框**：毛玻璃卡 + 浮起阴影、输入框的焦点光、标题和提示的字号、填空的「2/3」、管理收藏夹（就地改名、拖着让位、右键菜单） | 卡是实色、没有阴影；拖动时别的行不让开；没有右键菜单 | **重排**（`ClipDialogs.cs` 大半重写，管理收藏夹那张列表拆到 `ClipGroupList.cs`）。顺手修两处旧毛病，见 R255 | 大 | R255 |
| C11 | — | — | 共用小件：`Shell/Ui/FloatingShadow.cs`（从 `ClipPalette` 拆出来）、`Shell/Ui/InputBox.cs`、`SearchLine` 的 `SetTrailing` 和标签 14 medium（这种标签只有剪贴板在用） | 小 | R256 |

**对过、本来就一样的**（不改）：行高 40、行内边距 10、图标块 24、三种标记和收藏夹胶囊、分组标题和吸顶；透镜各类型的高度、行号、着色的颜色、JSON 美化、文件最多 6 个；底栏的条数和「已暂停记录」、按住 Ctrl / Shift 换字；
卡片的几何、顶栏的分法、键盘；对话框的宽和落下的位置；片段占位符的说明。

**不跟 / 做不到的**（§6 写进 MAC-DIFF）：
- 没授权的横幅：Windows 读剪贴板、粘贴都不要授权。
- 一个文件的放大预览用系统的 Quick Look：Windows 没有能放进窗口的对应控件，用 256 的系统缩略图 + 名字 + 路径。
- 文字从中间截断（色值、文件名、菜单行）：WinUI 的 `TextBlock` 没有，从末尾截；链接卡的网址原来就有自己截的，照旧。
- 底栏左边换样子时模糊着换（`blurReplace`）：只淡。尺寸胶囊的 `ultraThinMaterial`：0.8 的实底。输入框焦点光的 2 点模糊：几层细圈叠出来。HEX 的圆体数字：Segoe UI。
- 设置 › 片段的演示舞台删不删归 settings 块；「从小放大」、★ 弹出来、键帽错开淡入、粉色标签弹出来归 calm 块，我没动；日志归 log 块（mac 换标签也不记）。

## 2. 替用户定的

1. **范围标签只有一份控件**，呼出时挪到搜索线右边或卡片的顶栏，不为列表另做一排：两种样式以后不会走样。对话框开着时标签和粉色标签都变淡、点不动（mac 同）。
2. **换标签的键**：Ctrl+← Ctrl+→ 和 Shift+Tab。**带 Shift 的 Ctrl+← Ctrl+→ 照旧是搜索框里按词选中**（mac 也只有不带 ⇧ 的 ⌘← ⌘→ 换标签）。搜索框里跳到头尾用 Home / End。Ctrl+K、筛选开着时按 Shift+Tab：换标签，顺便收起菜单。
3. **换标签时只有新的那格粉底淡入**（snap），旧的那格当场没有；mac 两格同时交叉。「全部」的符号用 Windows 的剪贴板图标（没有托盘那种字形）。收藏夹标签 = 「收藏」范围里按这个收藏夹筛（PLAN-v39 就这样，看到的和 mac 一样）。
4. **片段的颜色**：快捷键页、托盘、主界面的色块是「记录与提醒」的黄（跟设置里它那一页），启动器里打 `sn` 那一行照旧是文字的蓝——两处都照 mac。主界面里片段排在哪一组听 calm 块；快捷键页、托盘、速查表里照旧挨着剪贴板。
5. **速查表只列开着的功能**（mac 就是这样，Windows 以前全列）。框选那一组截图、翻译、录制开着任何一个就列。Windows 才有的几行（托盘、Win+V 这类）一直在。
6. **只有时间的那一格预留 92 宽**，同 mac：它按「2020年12月28日」量的，Segoe UI 12 号量下来也放得下。只影响「这句话是不是已经显示全了」的判断，真正摆的时候按字宽。
7. **来源的图标在不在**：剪贴板里记着完整路径就先当有；第一次真去取、取不到时记下来，列表重画一遍补上名字。不在界面线程上查文件（路径可能在断了的网络盘上）。代价是那一行头一次露面时名字晚出来一下。
8. **不知道宽高的图片**（很老的记录）按 3 : 2 算展开后的宽。多选时行上的高亮和数字键帽都不出（mac 同）。
9. **图标块的底是中性灰**（mac 同）；Windows 才有的「富文本」这一类照旧叫「富文本」。
10. **「新建片段」那一行**在片段范围里一直在，搜索有结果时也留着；搜不到时让位给「没有匹配的条目」。
11. **点色值复制**：只有图标换 1.2 秒绿勾，底栏不提示（mac 同）；读屏念一句「已复制」，不然看不见图标的人不知道成没成。
12. **放大预览一直跟着选中的那一条**，勾着好几条时也是；页脚的粘贴、复制只管这张卡，粘贴前先把勾选清掉（mac 同）。
13. **页眉、色带的颜色**：图标缩到 12 × 12 采样，跳过透明、近白、近黑的点再平均（算法照 mac）；一个能用的点都没有（纯黑纯白的图标）、或者没有图标时用系统蓝。
14. **右键勾着的行**：菜单管全部勾着的（Windows 右键菜单的常规，原来就是）。「复制为纯文本」只在勾着的全是文字时给。收藏夹满了的提示留着。
15. **对话框的底**用 Ctrl+K 菜单同一种应用内亚克力，高对比度时实色。
16. **卡片样式里对话框一关，面板立刻缩回去**，不等淡出；对话框里报错那一行出来、收藏夹多一个少一个，列表样式带动画，卡片样式一步到位（窗口跟着变高，逐帧改窗口大小会抖）。
17. **编辑过的多行文字**：原文用 `\r\n` 换行就存回 `\r\n`，否则 `\n`；只有换行的写法不一样不算改过，「保存」照旧是灰的。
18. **底栏左边换样子**（条数 ↔ 按住 Ctrl 的提示 ↔ 多选）淡入，不模糊；同一种里只是数字变了时直接换。
19. **卡片**：一个文件的名字最多三行；按住 Ctrl 时底行的字让到 60（mac 44）——「Ctrl+1」比「⌘1」宽。
20. **按钮和菜单里的符号 12**（mac 11 semibold）：Segoe 的字形比 SF 小一圈、没有粗细，12 看着一样大；行尾的带格式、片段、★ 照旧 11。
21. **卡片样式里打开菜单，搜索框的字和符号不换**（照 mac）。只剩片段时占位照旧是「搜索片段，Tab 筛选」（mac 卡片样式那里写死了「搜索剪贴板」，是疏忽，不跟）。
22. **「从小放大」没动**：三个菜单照旧从角上 0.92 放大（PLAN-v39），对话框、放大预览照旧淡入落下，等 calm 块一起定。
23. **标签和片段插件不挂「新」**：mac 0.12.0 的「新」只标在程序坞预览的「切换窗口」和窗口布局插件上。0.7.0 挂哪几个由主会话定；`Core/WhatsNew.cs`、`Core/HomeLayout.cs` 没有要改的。

## 3. 交接（REVIEW「PLAN-v48」，审查方在 Mac 上写的，没编译）

**核验顺序**：R249 → R250 → R251 → R252 → R253 → R254 → R255 → R256。每条照 `AGENTS.md`「每一批的流程」和自查清单。
**设置项**：Shared +1（`clipboardListTabs`，137 → 138）、C 组 +0（26）。**没有迁移**（`Settings.Version`、库都没动），没有新的 P/Invoke、热键号、依赖。

### R249（C1）列表样式的范围标签
- 改了什么：新文件 `Clipboard/ClipboardPanel.Tabs.cs`（从 `ClipboardPanel.Cards.cs` 挪过来再加列表那一半）、`App/Settings.Clip.cs`、`Settings/SettingsWindow.ClipTabs.cs`、`App/UiSnapshotProbe.Clip.cs`；
  `ClipboardPanel.xaml.cs`（呼出时 `ApplyListTabs`、`UpdateFilterChips` 和 `FilterItems` 看 `TabsShown`、`OnPreviewKeyDown`、`CycleScope`、`Refresh` 里收藏夹没了回「全部」）、
  `Shell/Ui/SearchLine.cs`（第 4 列 + `SetTrailing`）、`Core/ClipShelfLayout.cs`（`ListRoom`）、`Core/SettingsIndex.cs`、`Core/Sync/SettingsSyncMap.cs`、`Storage/SettingsSyncFields.cs`、`Storage/ArchiveService.cs`、英文 `L10nTable.Clip.cs`。
- 先核对：① 那一组控件在搜索线和顶栏之间挪时，任何时候只有一个父级（同一个元素挂两处会抛异常）：设置里开着它、来回换列表 / 卡片两三遍；
  ② `LayoutListTabs` 不绕圈（量标签 → 改输入框宽 → `SizeChanged` → 再量）：靠 `_listLayoutKey` 跳过没变的，看 CPU；
  ③ 「更多 ▾」和右键菜单是 `MenuFlyout`，在不激活的浮层里弹得出、点了面板不收起；
  ④ Ctrl+← Ctrl+→ 只在摆着标签时才在隧道阶段接走，没摆时搜索框照旧按词跳。
- 要你们做：编译、单测（`PlanV48Tests.ListTabsShareTheSearchLine`、`ListTabsSettingIsShared`、`SettingsSyncTests` 138 / 26、`SettingsIndexTests`、导出导入的 `ArchiveInteropTests`）；`--ui-snapshots` 看新的 `clip-tabs`、`clip-tabs-group`；手测 3470–3479。

### R250（C2）片段改成插件，速查表跟着功能开关
- 改了什么：`Shell/Feature.cs`、`Core/PluginCatalog.cs`、`Core/SettingsSidebar.cs`、`Core/ActionSections.cs`（`Lead`）、`Shell/HomeTiles.cs`、`Settings/SettingsWindow.Snippets.cs`、`SettingsWindow.cs`（页名、页头、快捷键页的颜色、同步那一句）、
  `Settings/ShortcutsSheet.cs`（按功能过滤）、英文 `L10nTable.Clip.cs`；单测 `PluginCatalogTests` `SettingsSidebarTests` `SettingsDiscoverabilityTests` `PlanV29*` `L10nTests` 跟着改。
- 先核对：① **升级什么都不变**：拿一份 0.6.0 的 `settings.json`（没有 `features.snippets`、和它是 `false` 的各一份）打开；② **新装写成关**：`SeedNewInstall` 收的 `AllKeys` 里还有 `snippets`；
  ③ 片段的 Raw Input 监听在移除插件后真的停（日志或 Process Explorer 看），添加回来再起；④ 介绍页的图由 calm 块按 `snippets` 这个键画，合并前那里是空的。
- 要你们做：编译、单测；手测 3480–3487。

### R251（C3 C4 C7）行右边只写时间，图片行原地长大
- 改了什么：新文件 `Core/ClipTime.cs`；`Core/ClipLens.cs`（`HeadOf` `PictureSize` `TimeMax` `TitleRoom(onlyTime)` `NamesSource`）、`Core/PanelMetrics.cs`、`Clipboard/ClipRowView.cs`（大半重写）、`ClipListView.cs`（每帧 `StepExpansion`）、`ClipLensView.cs`、`ClipIcons.cs`（`AppIconMissing`）、`ClipCardView.cs`。
- 先核对：① 图片行按 ↑↓ 时展开和收回顺不顺（逐帧改 `Width` `Height` 会重排这一行，几张大图来回按住看掉不掉帧）；② 来源程序删掉的条目第一次露面时名字补上来、只重画一次，不来回闪；
  ③ 展开后的图是解码到 360 DIP 宽的另一张，深色下棋盘格看得清；④ 英文界面时间写法（12 / 24 小时跟系统的地区设置走，同原来的 `ExactTime`）。
- 要你们做：编译、单测（`ShortTimesLikeMac` `NamesTheSourceOnlyWithoutItsIcon` `OnlyTheTimeLeavesMoreRoomForTheTitle` `PictureRowsGrowInPlace`，和改过期望值的 `ClipboardAlignTests` `PlanV26ClipboardTests`）；手测 3488–3496。

### R252（C5 C6）空状态的猫，高亮圆角 10
- 改了什么：`ClipboardPanel.xaml.cs` `UpdateEmptyState`、`Core/ClipListLayout.cs` `HighlightRadius` 和用它的几处。
- 先核对：猫的框沿正好贴着底栏的发丝线（`EmptyHost` 下面没有内边距）；125% / 150% 缩放时不糊、不差一像素；卡片样式里猫趴在那排卡的底边。
- 要你们做：手测 3497–3500。

### R253（C8）放大预览
- 改了什么：`Clipboard/ClipQuickLook.cs`（大半重写）、`Core/ClipPreviewRules.cs`（`QuickLookSize` 的边距、`OcrHeight`、`IconAccent`）、`ClipLensView.cs`（`ClipLinkLens` 的三种大小 `LinkCardStyle`）、`ClipboardPanel.xaml.cs`（`ShowQuickLook`、选中变了跟着换）。
- 先核对：① 换条目时动的是里面那块内容、窗口出现时动的是最外层，两个都走 `Motion.Entrance`，同一个元素没有另设 `OpacityTransition`（PLAN-v47 §5 第 1 条）；② 窗口始终不激活：点色值、选正文里的字、滚动之后，键盘还在剪贴板面板上；
  ③ 空格按住不放不会一下开一下关；④ 60 MB 级的大图打开时界面不卡（解码最宽 2400）。
- 要你们做：编译、单测（`QuickLookSizesLikeMac` `IconAccentSkipsPaperAndInk`）；手测 3501–3508。

### R254（C9）Ctrl+K、筛选、收藏夹菜单
- 改了什么：`Clipboard/ClipPalette.cs`、`ClipboardPanel.xaml.cs`（`FilterItems` `ToggleMenu` `UpdatePalettePlaceholder` `FadeFooterLeft` `FooterHint`）、`Shell/Glyphs.cs`（`Filter` E71C、`Unfavorite` E8D9、`Return` E751）。
- 先核对：① 三个新字形在 Segoe Fluent 和 MDL2（Windows 10）里都有、画出来是那个意思（漏斗、空心带斜杠的星、回车）；② 来源行的程序图标异步到了以后换上，菜单关了再到的不报错；③ 启动器、翻译历史的 Ctrl+K 还正常。
- 要你们做：手测 3509–3514。

### R255（C10）对话框，两处旧毛病
- 改了什么：`Clipboard/ClipDialogs.cs`（大半重写）、新文件 `Clipboard/ClipGroupList.cs`、`Core/ClipEdit.cs`；`Core/SnippetRules.cs`（`ClipGroups` 的 `RowHeight` `VisibleRows` `DropIndex` `MakeWay`）；`ClipboardPanel.xaml.cs`（`_dialogKey`）。
- **修了两处旧毛病**：
  - 对话框里按 Enter / Esc 把自己关掉以后，**同一下按键还会冒泡到面板的 `OnKeyDown`**，那时对话框已经关了，Enter 就成了粘贴、Esc 就把面板收起来。现在在隧道阶段先记下「这一下是对话框的」。这是读代码推出来的（面板的处理是 `handledEventsToo: true` 挂的），**没在机器上见过**：先在 0.6.0 上照 3515 试一下，真有才写进更新日志。
  - `TextBox` 多行正文里的换行是 `\r`，原来原样存进库，粘到记事本、网页里断行不对。现在换回原文用的那种。**以前编辑过、新建过的多行片段里已经存着 `\r` 的不处理**（重新编辑一次就好）。
- 先核对：① 焦点：打开、关掉、就地改名、拖完一行之后焦点在哪；② 改名框拿得到焦点（重建行以后等 `Loaded` 再 `Focus`）；③ 拖的时候 `CapturePointer` 在整张列表上，指针甩到列表外面松手也收得回来；④ `FloatingShadow` 不参与命中测试（点阴影 = 点压暗的地方）。
- 要你们做：编译、单测（`EditedTextKeepsItsLineBreaks` `DraggedGroupsMakeWay`）；手测 3515–3524。

### R256（C11）共用小件和登记
- 改了什么：新文件 `Shell/Ui/FloatingShadow.cs`（内容原来在 `ClipPalette` 里，没改画法）、`Shell/Ui/InputBox.cs`；`Shell/Ui/SearchLine.cs`（标签 14 medium、卡片样式里间距 8、`SetTrailing`）；`ClipRowView.Checker`（一行一条渐变，只有剪贴板用它）。
- 先核对：启动器、翻译历史的菜单阴影位置没变；启动器的搜索线（同一个 `SearchLine`）多了一列以后输入框的左右、高度没变；深色下输入框的焦点光不发白。
- 要你们做：手测 3525–3529。

### 并的时候（主会话）

2026-12-22 晚上拿各块当时的分支头试并过（`git merge-tree`，没真并）。log、launch、upload、island、input、settings 和本块**没有文本冲突**；另写脚本查了「文本合得上、编不过」的（同一个类里重名的常量 / 方法、重名的类型、英文表重复的键），只有下面第 1 条。
calm 那几处（第 2–6 条）照下面的拼法在临时克隆里真拼过一遍，上面那几样脚本没报出新的。

1. **shot × `Shell/Glyphs.cs`：文本合得上，编不过**——两边都加了 `public const string Filter = "\uE71C";`（同一个字形）。留一个。
2. **shot、camera、calm × `SettingsSyncTests.cs`**：只是条数，**各块加的加起来**：Shared 137 + clip 1 + calm 2 + shot 3 + camera 1 = 144，C 组 26 + calm 1 = 27（别的块再加就接着加），说明那句把几段都接上。
3. **calm × `Clipboard/ClipRowView.cs`**（两处）：
   - 第一处留我的 `SetKeyHint` / `ApplyKeyHint` / `RefreshIcon`，把 `ApplyKeyHint` 的那一行换成 calm 的淡入：`Motion.Toggle(_keyCap, _keyHinted && !_multi && Index < 9, 0.9f, spring: Motion.KeyCap, delayMs: Index * 15)`。
   - 第二处两边都留：我的图片行展开 + `PictureFrame` + 四个参数的 `Marker(…, bool tip = false)`，calm 的 `Star` `Starred` `PopIcon` `FlipStar` `StarRoom`；calm 那个三个参数的 `Marker` 头不要（它调的是三个参数，带默认值的那个接得住）。
4. **calm × `Settings/SettingsWindow.cs`**：`HotKeyFamily` 取 calm 的（按功能的键归色，片段自然是黄）。
5. **calm × `Shell/HomeTiles.cs`**：整个取 calm 的。之后 `ActionSections.Lead` 只剩「快捷键页归哪一类」用得上（mac `HotkeysTab.Kind`，settings 块的事）；settings 块也没用它的话，把 `Lead` 和 `PlanV48Tests.SectionsAreJudgedByTheirLead` 一起删掉。
6. **calm × `Shell/Ui/SearchLine.cs`**（两处）：`Chips.SizeChanged` 取 calm 那段，两个 `6` 换成 `Chips.Spacing`（里面那个局部函数 `Taken` 就不能是 `static` 了）；`_oldChips` + `ClearChips()` 留 calm 的，标签的字用我的（正文档 medium）。
7. **windows × `Core/PluginCatalog.cs`**：`Keys` = `"snippets", "notes", "reminders", "statusScreen", "windowSwitcher", "finderMenu", "keepAwake", "bluetoothSnooze", "smoothScroll", "appShortcuts", "windowLayout"`；
   `Group`：`snippets` `notes` `reminders` 归「记录与提醒」，`finderMenu` `windowSwitcher` `windowLayout` 归「桌面」；`SyncsAddition` 的注释两段接上。
8. **windows × `Shell/Feature.cs`、`L10nTests.cs`**：并集。**windows × `SettingsDiscoverabilityTests.cs`**：`snippets` 在 `record` 后面、`windowLayout` 在 `finderMenu` 后面。
9. **字形表**（`UiSnapshotProbe.GlyphSheetView`）我没往里加，好几块都在改那张表：合完把 E71C、E751、E8D9 加上。
10. **calm × 引导**：calm 照 mac 0.12.0 把引导重做成两屏、不再列功能和插件，整个取它的就行；本分支里还是三屏那版，片段跟着 `IsPlugin` 自己挪进了下面插件那一组。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v48：剪贴板跟上 mac 0.12.0，片段改成插件」，3470–3529）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。3470–3479 范围标签，3480–3487 片段插件，3488–3496 行右边的时间和图片行，3497–3500 猫和圆角，3501–3508 放大预览，3509–3514 三个菜单，3515–3524 对话框，3525–3529 共用小件。

### 范围标签（R249）（3470–3479）

3470. 没动过设置（或刚从 0.6.0 升级）打开剪贴板 → 和 0.6.0 一样：搜索框右边是空的；Tab 打开的筛选里有「收藏」、各个收藏夹、「片段」，选了以后搜索框里出粉色标签；Shift+Tab 在全部 / 收藏 / 片段之间转；搜索框里 Ctrl+← Ctrl+→ 按词跳。
3471. 设置 › 剪贴板 第一组，「面板位置」下面有「搜索框右边显示收藏和收藏夹」，副标题「点一下切换，不用按 Tab 筛选」，默认关，行尾 ⓘ 有一段说明。打开它、再呼出面板 → 搜索框右边一排「全部 · 收藏 · 各个收藏夹 · 片段」，停着的那个是强调色的字 + 淡淡的粉底、半粗。
3472. 点「收藏」→ 列表换成收藏的，搜索框里**没有**粉色「收藏」标签，光标还在搜索框里，接着打字就能搜；粉底是淡入的。鼠标停在别的标签上 → 不变样。
3473. Ctrl+→ / Ctrl+← / Shift+Tab → 标签前后换，到头绕回；搜索框里有两个词时 Ctrl+Shift+← 照旧是选中一个词；Home / End 跳到头尾。讲述人开着时用键盘换 → 念新标签的名字。
3474. 建七八个收藏夹 → 放不下的收进「更多 ▾」，点开是菜单、停着的那个打勾；把面板往窄拖 → 收藏夹一个个收进去，最窄时整组变成写着当前标签名字的「全部 ▾」；拖宽又出来。
3475. 右键任一标签 →「管理收藏夹…」→ 打开那张对话框，这时那一排标签变淡、点不动；在里面新建、改名、拖动换位置、删除 → 关掉后标签跟着变；删的正是停着的那个收藏夹 → 回到「全部」。
3476. 标签开着时按 Tab → 筛选里没有「收藏」、收藏夹、「片段」，只有类型、形态、来源和「管理收藏夹…」；这时按 Shift+Tab → 换到下一个标签，菜单收起。选一个类型 → 搜索框里照旧出那个类型的粉色标签。
3477. 停在一个空收藏夹 → 「这个收藏夹还是空的」和趴着的猫。随便搜一串没有的字 → 「没有匹配的条目」，点「清除搜索和筛选」→ 回到「全部」。
3478. 设置里把「面板样式」换成卡片 → 这一行变灰（卡片样式的顶栏一直有这一排）；在列表和卡片之间来回换三遍、每次都呼出看一眼 → 标签各只有一排，没有重复，也没有报错。
3479. 打开它后导出设置 → 文件里有 `"clipboardListTabs": true`；和一台 Mac（或另一台 Windows）同步 → 那边也打开了。设置左上角搜「标签」「分组」→ 找得到这一行。英文界面：Show favorites and collections next to search。

### 片段改成插件（R250）（3480–3487）

3480. 用着片段的 0.6.0 升级上来 → 片段照旧能用、键照旧；设置侧栏里没有「片段」这一页了，设置 › 插件「已添加」里第一个是它。
3481. 0.6.0 里关掉过片段的升级上来 → 设置 › 插件「记录与提醒」那一组第一行是「片段」、没有添加；侧栏最底下「已关闭」里也没有它。
3482. 全新安装，走完引导 → 片段没添加着：剪贴板面板里没有「片段」范围和「新建片段」，托盘、主界面、快捷键页、速查表里都没有它（还是三屏的引导时，它在第一屏下面插件那一组、没勾）。
3483. 接着在启动器里打「片段」或「snippet」→ 有一行「添加「片段」插件」，回车打开的是它的介绍页（没有直接添加）；点「添加」→ 换到它的设置页，托盘、主界面、面板里都出来了。
3484. 设置 › 插件 › 片段：顶上没有「启用」，页底「关于这个插件」写后台做什么、同步、「移除」。移除 → 回到插件页；再添加 → 原来的片段、关键词都在。
3485. 关掉剪贴板、留着片段 → 面板里只有片段，占位「搜索片段，Tab 筛选」；速查表那一组的名字是「片段」，里面没有收藏、范围、管理收藏夹。两个都关 → 剪贴板的键不开面板；设置 › 通用 › 同步 里那一类写「剪贴板关着、片段插件没添加，先不同步……」。
3486. 速查表（主界面底下或设置 › 快捷键）：关掉翻译 → 翻译那组不见了；片段没添加 → 没有「新建片段 Ctrl+N」和启动器组里的「sn」；都打开回来 → 都在。
3487. 两台 Windows 同步：这台移除片段 → 那台也移除；移除后在记事本里打一个片段的关键词 → 不展开；加回来 → 又能展开。

### 行右边的时间、图片行（R251）（3488–3496）

3488. 刚复制的一条右边写「刚刚」，过一会儿再打开是「30秒」「5分钟」；今天早些的写「14:02」，昨天的「昨天」，更早的「9月25日」，去年的带年份。一行的右边只有时间，没有来源的名字。
3489. 选中它、原地展开 → 下面那行灰字是一整段「代码 · 70 字 · 14:02 · 程序名」，前面没有小图标。
3490. 复制一个颜色（如 #3478F6）→ 左边是色块，右边写「程序名 · 刚刚」；选中后下面那行灰字里不再写一遍程序名。
3491. 设置里关掉「列表里直接显示图片」→ 图片行左边是缩略图，右边「程序名 · 时间」；打开 → 图占标题那一格、左边是程序图标，右边只有时间。
3492. 「列表里直接显示图片」开着时用 ↓ 走到一张图上 → 图在原地平滑长大，变成棋盘格底上的整张，下面只有一行灰字，没有再画一张；走开又缩回去；面板的高度不跳。按住 ↓ 走过一串图片 → 不闪、跟得上手。
3493. 一条从已经卸载的程序（或同步来的另一台电脑上的程序）复制的文字 → 左边是类型的符号，右边「程序名 · 时间」。
3494. 给一条写上备注 → 右边只写备注。一句三十来个字的话（面板默认宽）→ 标题里显示全了，选中后下面不再重复一遍正文；拉长到四十个字 → 展开后有正文。
3495. 卡片样式：色带上的时间同一种写法。英文界面：just now、30s、5m、2:02 PM、Yesterday、Sep 25。
3496. 讲述人念一行 →「标题，程序名 · 3 分钟前」（念长的写法）；鼠标停在行尾的带格式、片段标记上 → 出「带格式」「片段」。

### 空状态的猫、圆角（R252）（3497–3500）

3497. 清空的测试档打开剪贴板 → 猫趴在面板底边，框沿正好压在底栏那条细线上，字在猫上面居中；浅色、深色、125% 和 150% 缩放各看一次。
3498. 换到「收藏」（没有收藏时）、一个空收藏夹 → 同样是猫；卡片样式里猫趴在那排卡的底边。
3499. 搜一串没有的字 → 放大镜 +「清除搜索和筛选」，没有猫。
3500. 列表里选中的高亮、鼠标停着的底、勾中的底、「新建片段」的虚线框 → 圆角一样大，和启动器的高亮一样。

### 放大预览（R253）（3501–3508）

3501. 选中一段文字按 Ctrl+Y（或空格）→ 一张四周留一点边的卡：页眉是来源程序图标的颜色，写图标、程序名、「文本 · 70 字 · 14:02」；中间正文；底下「粘贴 · 复制 · 收藏」，最右「操作 Ctrl+K」。
3502. 开着时按 ↑↓ → 卡跟着换，内容淡入、页眉的颜色跟着变；按住空格不放 → 不会一下开一下关；Esc → 只收起它，面板还在。
3503. 颜色：一整块色，中间是 HEX；下面四行写法，点一行 → 右边的图标变绿勾一下又变回来，粘贴出来就是那种写法。半透明的颜色 → 色块后面是棋盘格。
3504. 链接：上面头图、下面标题、站名和网址；没取过的扫一会儿光再出来。
3505. 图片：整张放在棋盘格上，右上角「宽×高」；带识别文字的 → 图下面「识别到的文字」，能选中复制，长了自己滚。
3506. 文件：一个 → 大图标（或缩略图）+ 名字 + 路径；三个 → 缩略图排成格；十个以上 → 列表；复制 130 个 → 列到 120 个，最后「还有 10 个」。JSON：右边第三颗在「美化 / 原文」之间换。
3507. 勾着三条时按 Ctrl+Y → 看的是选中的那条；点「粘贴」→ 只粘了这一条。两块缩放不同的屏上各开一次 → 大小合适、不模糊。卡片样式里看一张整屏截图 → 大卡在面板上面那块的正中，上下各留一点（12），不盖住那排卡。
3508. 开着它时搜一串没有的字 → 卡里写「没有可预览的条目」；清掉搜索 → 又跟着选中走。

### Ctrl+K、筛选、收藏夹菜单（R254）（3509–3514）

3509. 列表样式按 Ctrl+K → 搜索框的占位变成「搜索操作」、前面的放大镜换成命令符号；按 Tab 开筛选 →「筛选范围、收藏夹、类型、来源」+ 漏斗；关掉都换回来。卡片样式里不换。
3510. 筛选里每一行右边写它是哪一种（「范围」「收藏夹 3」「类型」「来源 42」），来源那几行前面是程序图标；打「来源」→ 只剩来源的那些，分组之间的线还在。
3511. Ctrl+K 菜单里的项比较多时 → 最底下露出半行，看得出还能往下；菜单后面有一圈阴影；鼠标移上去就选中那一行。
3512. 菜单开着时再点一下底栏的「操作」→ 收起；多选时点「收藏夹…」再点一下 → 同样收起。
3513. Ctrl+K 里「保留格式粘贴」的符号和带格式的行尾那个标记是同一个；「取消收藏」是带斜杠的星。
3514. 按住 Ctrl / Shift、勾上几条 → 底栏左边换样子时是淡入的；只是条数从 12 变 11 时不闪。

### 对话框（R255）（3515–3524）

3515. **先在 0.6.0 上试**：选中一条 → Ctrl+K「备注…」→ 打几个字按 Enter；看它除了存备注，有没有把这一条也粘出去、把面板收起来；再开一次按 Esc，看面板有没有一起收掉。把结果记下来（决定更新日志里写不写）。新版本上同样做 → Enter 只存备注，Esc 只关对话框，面板都还在。
3516. 对话框开着按 Ctrl+W → 先关对话框；再按一次 → 才收起面板。点对话框外面压暗的地方 → 关掉。
3517. Ctrl+E 编辑一条三行的文字：没改时「保存」是灰的、Ctrl+Enter 没反应；改一个字保存，粘到记事本 → 还是三行。Ctrl+N 新建一个三行的片段，粘到记事本 → 三行。
3518. 一个带两个空的片段（`{input:称呼}`、`{input:日期}`）按 Enter → 标题「填写「称呼」」、右上角「1/2」；Enter 到下一个，Shift+Tab 回上一个、填过的字还在；最后一个按 Enter 才粘贴。
3519. 管理收藏夹：↑↓ 换选中；空着输入框按 Enter → 选中的那行就地变成改名框，打满 24 个字就打不进去、右边出「24/24」；改成已有的名字 → 下面一行红字；Esc → 只退出改名，对话框还在。
3520. 按住一行拖 → 那一行跟手，经过的行让开一格；松手滑到位；拖到列表外面松手也落得下来。标签开着时，关掉对话框 → 标签的顺序跟着变；同步的另一台也变。
3521. 右键一行 → 改名、上移、下移、删除（第一行的上移、最后一行的下移是灰的）；删除后按 Ctrl+Z → 回来。建到第 8 个 → 列表露六行半，能滚。
3522. 清空普通历史 → 「清空 Enter」的键帽是实心红的；Enter 清掉、Esc 不清。
3523. 卡片样式里各开一次备注、编辑、管理收藏夹 → 从顶栏往上长，关掉立刻缩回去；新建收藏夹时名字重复 → 报错那一行出来，不抖。
3524. 深色、高对比度各看一遍：卡是磨砂的（高对比度时实色）、输入框拿到焦点时一圈强调色的光；讲述人能念出标题、输入框和报错。

### 共用小件（R256）（3525–3529）

3525. 启动器、翻译历史里按 Ctrl+K → 菜单的阴影和以前一样，位置没偏。
3526. 剪贴板里选一个类型和一个来源 → 搜索框里两枚粉色标签，字和后面打的字一样大、对得齐，× 点得到、⌫ 从后往前去掉；启动器的搜索框看着和以前一样（同一个控件）。
3527. 导入一份没有 `clipboardListTabs` 的旧设置文件 → 这一项回到关。
3528. 复制一张透明背景的 PNG → 列表展开、卡片、放大预览里的棋盘格都是一格一格的；放大预览打开时不顿（原来那层棋盘格是几万个小方块，按代码推的应该会顿，没量过）。
3529. 跑一遍 `--ui-snapshots` → 新增 `clip-tabs`、`clip-tabs-group`，剪贴板别的图和上一版对比：行右边、圆角、字号变了，别的不该变。

## 5. 更新日志建议（0.7.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "scope": "剪贴板", "text": "设置 › 剪贴板 新加「搜索框右边显示收藏和收藏夹」（默认关）：打开后列表样式的搜索框右边多一排标签，全部、收藏、各个收藏夹、片段，点一下或 Ctrl+← Ctrl+→ 切换", "textEn": "New in Settings › Clipboard: “Show favorites and collections next to search” (off by default). Turn it on and the list style gets a row of tabs next to the search field — All, Favorites, each collection and Snippets; click one or press Ctrl+← Ctrl+→ to switch" },
{ "type": "ui", "scope": "插件", "text": "片段挪进了 设置 › 插件：升级上来照旧（开着的还开着，片段和设置都在）；新装默认不添加，在插件页或启动器里打「片段」就能添加", "textEn": "Snippets moved to Settings › Plugins. If you upgrade, nothing changes — your snippets and settings stay; on a new install it isn’t added — add it from the Plugins page or by typing “snippets” in the Launcher" },
{ "type": "ui", "scope": "剪贴板", "text": "剪贴板每一行右边只写时间，而且写得更短（刚刚、30秒、14:02、昨天），标题多出一截宽度；来源程序看左边的图标，名字在选中展开后写一次；左边不是图标的（颜色、图片缩略图）照旧写名字", "textEn": "Each clipboard row now shows just a short time on the right (just now, 30s, 2:02 PM, Yesterday), leaving more room for the title; the source app is the icon on the left, with its name shown once when you select the row (colors and image thumbnails still show the name)" },
{ "type": "ui", "scope": "剪贴板", "text": "放大预览（Ctrl+Y）重新排过：页眉是来源程序的颜色，底下能直接粘贴、复制；颜色是一整块色加四种写法，点一下就复制", "textEn": "The enlarged preview (Ctrl+Y) has a new layout: the header takes the source app’s color, and you can paste or copy right from the bottom. Colors show as a full swatch with four formats to click and copy" },
{ "type": "ui", "scope": "剪贴板", "text": "列表里直接显示的图片，选中时在原地放大成整张；管理收藏夹时拖着换位置，别的行会让开，右键还有上移、下移", "textEn": "Images shown in the list now grow in place to the full picture when selected; in Manage Collections, rows move aside as you drag, and the right-click menu has Move Up and Move Down" },
{ "type": "fix", "scope": "剪贴板", "text": "在面板里编辑过的多行文字、新建的多行片段，粘到别的程序里断行不对", "textEn": "Multi-line text edited in the panel, and new multi-line snippets, lost their line breaks when pasted into other apps" }
```

手测 3515 在 0.6.0 上确认真有那个毛病才加这一条：

```json
{ "type": "fix", "scope": "剪贴板", "text": "在备注、编辑这些对话框里按 Enter 或 Esc，不会再顺带把那一条粘出去、把面板收起来", "textEn": "Pressing Enter or Esc in the note and edit dialogs no longer also pastes the item or closes the panel" }
```

第 90 91 92 条（猫、颜色、字号）是全 App 的，主会话写一条就行，不用按块分。

## 6. `MAC-DIFF.md` 要改的

行号按 `d20f762e` 的那一份。

**删掉**（照 mac 改掉了）：
- 第 177 行「**列表高亮的圆角**：启动器改成了 10……核验时定一个；」这半条（下一行 `Theme.ServiceBadge` 那半条留着，自己成一条）。
- 第 316 行「**片段的入口**：启动器另有内置动作「片段」。速查表不跟功能开关换组名、不藏行……」整条：内置动作「片段」mac 也有，速查表现在跟着开关走。

**改**：
- 第 79 行「插件」那条：开头的「便签、提醒、状态屏（2026-12-11 用户拍板照 mac 改成插件……）」前面加上「片段（2026-12-22 照 mac 0.12.0 改成插件，PLAN-v48，同样的规矩）、」。
- 第 116 行、第 314 行里的「设置 › 片段」改成「设置 › 插件 › 片段」；第 314 行后一行「快捷键 › 那一行等第 9 批 G5」如果已经做了就删掉。
- 第 460 行「Ctrl+K 菜单的阴影」：改成「Ctrl+K 菜单、对话框的阴影」（同一个 `FloatingShadow`）。
- 第 461 行「卡片和高亮的圆角 8 / 4（mac 10 / 6……）」：改成「卡片、对话框的圆角 8（mac 10：DWM 的窗口圆角只有 8，里面按同心规则缩，PLAN-v7 §1），列表高亮 10 同 mac」；前半句「字号照 PLAN-v7 §2.1 换算（mac 13 → 14、11 → 12……）」改成「字号六档照 PLAN-v47 §4」。

**加上**（「剪贴板（PLAN-v39、PLAN-v40）」那一节后面，新的长期例外）：
- **放大预览**（PLAN-v48）：一个文件是 256 的系统缩略图 + 名字 + 路径（mac 是系统的 Quick Look，能翻页、播放；Windows 没有能放进窗口的对应控件）；图片右上角的尺寸胶囊是 0.8 的实底（mac 是毛玻璃）；第 4 种颜色写法是 CSS 的 `rgba()`（mac 是 SwiftUI 的 `Color(…)`，PLAN-v9-clipboard D6 已定）。
- **截断**（PLAN-v48）：色值、文件名、菜单行从末尾截（mac 从中间），WinUI 的 `TextBlock` 没有从中间截断；链接卡的网址照旧自己截中间。
- **换样子的动效**（PLAN-v48）：底栏左边换样子只淡入、不模糊（mac `blurReplace`）；换标签时只有新的那格粉底淡入（mac 新旧两格交叉）；卡片样式里对话框变高变矮一步到位（窗口跟着改大小，逐帧会抖）。
- **输入框的焦点光**（PLAN-v48）：几层细圈叠出来的近似（mac 是 2 点的模糊）；颜色的 HEX 用 Segoe UI（mac 是 SF Rounded，不能用）。

第 33 行（演示舞台，settings 块）、第 171 行（从小放大，calm 块）、第 318 行（全局「片段」再按收起）不归我，没动。

## 7. 细节核对表

规格 `reference/mac-0.12/a1-clipboard.md` 里每一条 → 代码在哪。`KittyTools/Clipboard/` 省掉，`Core/` = `KittyTools.Core/`，`Tests/` = `KittyTools.Tests/`，别的从 `KittyTools/` 起。
状态：已做（这一版做的）/ 补（原来漏的、这次补上）/ 已有 / 换做法 / 归别的块 / 不跟。

### 范围标签（日志 14；`ca632af1` `3c77e725`，`Clipboard/ClipTabs.swift`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 1 | 开关 `clipboardListTabs`，默认关，跟着导出、导入、同步 | `App/Settings.Clip.cs:12`；`Storage/ArchiveService.cs:607` `Storage/ArchiveService.cs:858`；`Storage/SettingsSyncFields.cs:140` `Core/Sync/SettingsSyncMap.cs:157` | 已做 |
| 2 | 每次呼出前按设置读一次 | `ClipboardPanel.xaml.cs:263` `ClipboardPanel.Tabs.cs:65` | 已做 |
| 3 | 关着一个字不变：粉色标签、Tab 筛选里的范围和收藏夹、⇧Tab 三个范围、⌘← ⌘→ 挪光标 | 都看同一个 `ClipboardPanel.Tabs.cs:40`：`ClipboardPanel.xaml.cs:3226` `ClipboardPanel.xaml.cs:2649` `ClipboardPanel.xaml.cs:1919` `ClipboardPanel.xaml.cs:1496` | 已做 |
| 4 | 设置第一组，面板位置下面、「选中时原地展开预览」上面；卡片样式时变灰 | `Settings/SettingsWindow.cs:2674` `Settings/SettingsWindow.ClipTabs.cs:10` | 已做 |
| 5 | 行名、副标题、ⓘ、英文 | `Settings/SettingsWindow.ClipTabs.cs:13`；`Core/L10n/L10nTable.Mac.cs:3442` `Core/L10n/L10nTable.Clip.cs:29`（ⓘ 里的键换成 Windows 的） | 已做 |
| 6 | 搜索词中英两份，登记在外面（不在「高级…」） | `Core/SettingsIndex.cs:460` `Core/L10n/L10nTable.Mac.cs:287` | 已做 |
| 7 | 标签：全部 · 收藏 · 各个收藏夹（拖动顺序）· 片段；片段没添加时没有它，只剩片段时一个都不摆 | `Core/ClipShelfLayout.cs:169` `ClipboardPanel.Tabs.cs:74` | 已有（PLAN-v39） |
| 8 | 停在哪个：筛着的收藏夹，否则范围；收藏夹被删了回到「全部」 | `Core/ClipShelfLayout.cs:187`；`ClipboardPanel.xaml.cs:470` | 补 |
| 9 | 点一个：先关菜单；范围 = 清掉收藏夹筛选换范围，收藏夹 = 按它筛 | `ClipboardPanel.Tabs.cs:224`（收藏夹筛选挂在「收藏」范围上，PLAN-v39 P3，看到的一样） | 已有 |
| 10 | 一个标签：高 26、左右 11、图标 12、间距 5、字 body、名字最宽 120 | `ClipboardPanel.Tabs.cs:127` `ClipboardPanel.Tabs.cs:134` `ClipboardPanel.Tabs.cs:172` | 已有 |
| 11 | 停着的：semibold、`brandInk`、`brand` 0.14 的胶囊底；悬停、按下不变样 | `ClipboardPanel.Tabs.cs:133` `ClipboardPanel.Tabs.cs:163` `ClipboardPanel.Tabs.cs:195` | 已有 |
| 12 | 标签之间 2、整组外面 3、胶囊底 `inputFill` | `Core/ClipShelfLayout.cs:100` `ClipboardPanel.Tabs.cs:51` `ClipboardPanel.Tabs.cs:101` | 已有 |
| 13 | 换标签时底色 `snap`，减弱动态效果时不动 | `ClipboardPanel.Tabs.cs:183`：只有新的那格淡入 | 换做法（§2 第 3 条） |
| 14 | 符号 tray.full / star / folder / text.badge.star | `ClipboardPanel.Tabs.cs:214`：「全部」是剪贴板 | 换做法（没有托盘字形） |
| 15 | 放不下：不到 260 从后往前收收藏夹，再不够整组收成当前标签的名字 | `Core/ClipShelfLayout.cs:108` `ClipboardPanel.Tabs.cs:306` | 已有 |
| 16 | 列表那一次的可用宽 = 搜索线 − 36 − 32 | `Core/ClipShelfLayout.cs:144` `ClipboardPanel.Tabs.cs:284` | 已做 |
| 17 | 「更多 ▾」：左右 9、高 26、最宽 140，停着的在里面时粉底；菜单里停着的打勾 | `ClipboardPanel.Tabs.cs:341` `ClipboardPanel.Tabs.cs:349` `ClipboardPanel.Tabs.cs:359` | 已有 |
| 18 | 右键一个标签 →「管理收藏夹…」；这一排不放「+」、不放数字角标 | `ClipboardPanel.Tabs.cs:144` | 已做 |
| 19 | 对话框开着时点不动、变淡 | `ClipboardPanel.Tabs.cs:116` `ClipboardPanel.xaml.cs:3470` | 已做 |
| 20 | 读屏：整组叫「范围」、停着的「已选中」；键盘换时说出新标签，点的不说 | `ClipboardPanel.Tabs.cs:55` `ClipboardPanel.Tabs.cs:141` `ClipboardPanel.Tabs.cs:254` | 已做 |
| 21 | 摆着时：搜索框里不出范围、收藏夹的粉色标签，类型 / 形态、来源照出 | `ClipboardPanel.xaml.cs:3226` `ClipboardPanel.xaml.cs:3234` | 已做 |
| 22 | 摆着时：Tab 筛选不列收藏、收藏夹、片段；「管理收藏夹…」照列 | `ClipboardPanel.xaml.cs:2649` `ClipboardPanel.xaml.cs:2723` | 已做 |
| 23 | ⇧Tab、⌘← ⌘→ 换标签，到头绕回，少于两个不动；菜单开着时 ⇧Tab 也换 | `ClipboardPanel.Tabs.cs:261` `Core/ClipShelfLayout.cs:191` `ClipboardPanel.xaml.cs:1882` | 已做（Ctrl+← Ctrl+→） |
| 24 | 列表样式里别的键一个不变 | 隧道阶段只接这几个：`ClipboardPanel.xaml.cs:1496` | 已做 |
| 25 | 单测的分法期望值 | `Tests/PlanV39ClipboardTests.cs:116` `Tests/PlanV48Tests.cs:19` | 已做 |

### 片段挪进插件（日志 37；`d10dcf0d`，`Shell/Feature.swift` `Plugin.swift`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 26 | 键 `feature.snippets`、默认开、数据、快捷键、同步都不动 | `Shell/Feature.cs:53` `Shell/Feature.cs:77` `Core/Sync/SettingsSyncMap.cs:297` | 已做 |
| 27 | 新装第一次启动写成关 | `App/Settings.cs:959` `Core/SettingsSidebar.cs:82`（只开 `CoreFeatures`，片段不在里面） | 已有的那一步 |
| 28 | 先后：录制后面、便签前面；插件里排最前 | `Shell/Feature.cs:28` `Core/PluginCatalog.cs:16` | 已做 |
| 29 | 归「记录与提醒」；没添加时是那一组第一行，添加着是「已添加」第一行 | `Core/PluginCatalog.cs:28` | 已做 |
| 30 | 设置侧栏「文字与搜索」只剩三页；片段的页从插件页推进去，侧栏亮「插件」 | `Core/SettingsSidebar.cs:74` `Settings/SettingsWindow.Snippets.cs:27` | 已做 |
| 31 | 快捷键页、菜单栏、速查表里照旧挨着剪贴板 | `Core/ActionSections.cs:18` | 已有 |
| 32 | 主界面里归「记录与提醒」那一行小字 | — | 归 calm（主界面整个是它的） |
| 33 | 一节归哪一类看原本打头的那一项（`sectionLead`） | `Core/ActionSections.cs:69` `Shell/HomeTiles.cs:63` | 已做（calm 换主界面后见 §3「并的时候」第 5 条） |
| 34 | 一句话、三条能做什么、怎么用、后台 | `Shell/Feature.cs:142` `Core/PluginCatalog.cs:49` `Core/PluginCatalog.cs:97` `Core/PluginCatalog.cs:112` | 已做 |
| 35 | 授权：打关键词展开要辅助功能 | — | 不跟：Windows 不要授权 |
| # | 添加状态跟着同步 | `Core/PluginCatalog.cs:130` `Core/Sync/SettingsSyncMap.cs:297` | 已做 |
| 36 | 启动器打「片段」「snippet」这些词出「添加「片段」插件」，↩ 只打开介绍页 | `Shell/Feature.cs:100` `Core/KeepAwakePlan.cs:484` | 已做 |
| 37 | 设置页没有顶上的「启用」，页底「关于这个插件」 | `Settings/SettingsWindow.Snippets.cs:30`（插件只出「快捷键 ›」） `Settings/SettingsWindow.Snippets.cs:177` | 已做 |
| 38 | 演示舞台删掉（`57c840bc`） | — | 归 settings |
| 39 | 没添加：面板里没有片段的范围、⌘N、「＋ 新建片段」、存为 / 移出片段、关键词… | `ClipboardPanel.xaml.cs:259` `ClipboardPanel.xaml.cs:239` `ClipboardPanel.xaml.cs:2859` | 已有 |
| 40 | 没添加：菜单栏、主界面、启动器、快捷键页没有它，全局键不注册 | `Shell/Feature.cs:205` `Shell/TrayMenu.cs:464` `Launcher/LauncherActions.cs:104` `Launcher/LauncherModel.cs:445` | 已有 |
| 41 | 没添加：打关键词不展开、不听键盘 | `SnippetTyping.cs:38` | 已有 |
| 42 | 速查表只列开着的功能；剪贴板、片段哪个开着那一组都在 | `Settings/ShortcutsSheet.cs:429` `Settings/ShortcutsSheet.cs:487` | 已做 |
| 43 | 只剩片段：组名、图标换成片段的，收藏 / 范围 / 管理收藏夹去掉，Tab、⌘, 两行换说法 | `Settings/ShortcutsSheet.cs:444` | 已做 |
| 44 | 片段没添加：去掉 ⌘N、`sn` | `Settings/ShortcutsSheet.cs:478` `Settings/ShortcutsSheet.cs:524` | 已做 |
| 45 | 剪贴板关着、片段添加着：面板里只剩片段 | `Shell/ShellRuntime.cs:217` `ClipboardPanel.xaml.cs:182` | 已有 |
| 46 | 两个都不在：不开面板；同步那一类写「剪贴板关着、片段插件没添加，先不同步…」 | `Shell/OverlayWindow.cs:791` `Settings/SettingsWindow.cs:2262` `Storage/SyncFolder.cs:643` | 已做 |
| 47 | 引导里不把片段当功能列（mac 0.12.0 的引导功能、插件都不列了） | `Settings/SettingsWindow.Onboarding.cs:311` `Settings/SettingsWindow.Onboarding.cs:323` | 已有（三屏那版里跟着 `IsPlugin` 进插件那一组）；两屏的引导归 calm |
| 48 | 单测：新装只写五个功能、侧栏的组、剪贴板关着时打头的还是剪贴板 | `Tests/PlanV48Tests.cs:192` `Tests/PlanV48Tests.cs:181` `Tests/SettingsSidebarTests.cs:66` | 已做 |

### 行右边只写时间（日志 87；`19290123` A3，`Clipboard/ClipRowView.swift`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 49 | 刚刚 / 30秒 / 5分钟 / 14:02 / 昨天 / 9月25日 / 带年份，先看秒数再看日子 | `Core/ClipTime.cs:12` `ClipRowView.cs:491` | 已做 |
| 50 | 英文 just now / 30s / 5m / 2:02 PM / Yesterday / Sep 25 | `Core/L10n/L10nTable.Mac.cs:1525` `Core/L10n/L10nTable.Clip.cs:33` `Core/L10n/L10nTable.Clip.cs:34`（几点按当地 12 / 24 小时：`Core/ClipTime.cs:32`） | 已做 |
| 51 | 有备注只写备注 | `ClipRowView.cs:137` | 已有 |
| 52 | 没备注只写时间，caption、三级色 | `ClipRowView.cs:138` `ClipRowView.cs:139` | 已做 |
| 53 | 颜色、画成缩略图的图片、图标取不到时写「名字 · 时间」 | `Core/ClipLens.cs:67` `ClipRowView.cs:202` | 已做 |
| 54 | 图标取不到（程序删了、别的电脑来的） | `ClipIcons.cs:36` `ClipIcons.cs:30` `ClipboardPanel.xaml.cs:371` | 换做法（§2 第 7 条：不在界面线程查文件） |
| 55 | 读屏念「来源 · 多久前」（长写法） | `ClipRowView.cs:495` `ClipRowView.cs:501` | 已有 |
| 56 | 只有时间的那一格按字宽放，写名字 / 备注的最宽 220 | `ClipRowView.cs:140` | 已做 |
| 57 | 「标题已经显示全」：只有时间按 92 算，标题列最窄 480 | `Core/ClipLens.cs:53` `Core/ClipLens.cs:59` `ClipRowView.cs:454` | 已做 |
| 58 | 透镜的元信息行是一整段字，末尾是来源名字，不画小图标；行右侧写过的不再写 | `ClipLensView.cs:498` `ClipLensView.cs:530` | 已做 |
| 59 | 精确时间不变（今天 14:02，更早 9月25日 14:02，跨年带年份） | `ClipLensView.cs:553` | 已有 |
| 60 | 卡片色带同一种短写法，读屏念长的 | `ClipCardView.cs:102` `ClipCardView.cs:247` | 已做 |
| 61 | 放大预览页眉写来源名字（认不出「未知来源」）+ 精确时间 | `ClipQuickLook.cs:226` `ClipQuickLook.cs:276` | 已做 |
| 62 | 单测期望值 | `Tests/PlanV48Tests.cs:43` `Tests/PlanV48Tests.cs:65` `Tests/PlanV48Tests.cs:78` | 已做 |

### 空状态的猫（日志 90；`19290123` C2，`ClipEmptyState`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 63 | 空收藏夹 / 没有收藏 / 没有历史：不画符号，72 宽的猫趴在底边，字在上面居中 | `ClipboardPanel.xaml.cs:1220` `ClipboardPanel.xaml.cs:1241` `ClipboardPanel.xaml.cs:1242` `Shell/Ui/EmptyState.cs:57` | 已做 |
| 64 | 搜不到照旧：放大镜 +「清除搜索和筛选」 | `ClipboardPanel.xaml.cs:1224` `ClipboardPanel.xaml.cs:1227` | 已有 |
| 65 | 三句说明 | 同上三行（⌘K、⌘D 换成 Ctrl+K、Ctrl+D） | 已有 |
| 66 | 卡片样式同一份，猫趴在那排卡的底边 | `ClipboardPanel.xaml.cs:1206`（两种样式同一个 `EmptyHost`） | 已做 |

### 字号六档和颜色（日志 91 92；`d46bb93a`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 67 | 底栏、顶栏的字和动词 caption | `Shell/Ui/PanelFooter.cs:52` `Shell/Ui/PanelFooter.cs:234`（也是 12；换成 `Theme.Size` 的写法归 launch） | 已有 |
| 68 | 搜索框里的粉色标签 body medium | `Shell/Ui/SearchLine.cs:197` | 已做 |
| 69 | 卡片样式的搜索框 title | `Shell/Ui/SearchLine.cs:170` | 已做 |
| 70 | 透镜、放大预览里颜色的 HEX heading | `ClipLensView.cs:234` `ClipQuickLook.cs:440` | 已做 |
| 71 | 链接卡：站名 caption、标题 title（卡片上 body）、网址等宽 caption | `ClipLensView.cs:660` `ClipLensView.cs:681` `ClipLensView.cs:693` | 已做 |
| 72 | 透镜文件的「+N」caption medium | `ClipLensView.cs:426` | 已做 |
| 73 | 放大预览页脚的胶囊 caption medium | `ClipQuickLook.cs:757` | 已做 |
| 74 | 卡片上文件的名字 body | `ClipCardView.cs:532` | 已做 |
| 75 | 管理收藏夹「还没有收藏夹…」caption；新建 / 改名的输入框 body | `ClipGroupList.cs:63` `ClipGroupList.cs:341` `ClipDialogs.cs:609` | 已做 |
| 76 | ⌘K 搜不到那句 body；子列表顶上「‹ 标题」caption semibold | `ClipPalette.cs:462` `ClipPalette.cs:538` | 已做 |
| 77 | 没变的：行标题 body、代码 code、右侧文字和分组标题 caption、对话框标题 body semibold、提示和报错 caption | `ClipRowView.cs:414` `ClipRowView.cs:749` `ClipDialogs.cs:657` `ClipDialogs.cs:665` | 已做 |
| 78 | 功能六种颜色：片段黄、剪贴板蓝 | `Shell/Theme.cs:143` `Settings/SettingsWindow.cs:6151` | 已做 |
| 79 | 链接没有头图时两头都是文字那一组的蓝，0.45 → 0.25；取到网站图标换成它的主色 | `ClipLensView.cs:620` `ClipLensView.cs:797` | 已做 |
| 80 | ⌘K「保留格式粘贴」的符号 = 行尾「带格式」的标记 | `ClipboardPanel.xaml.cs:2763` `ClipRowView.cs:163` | 已做 |
| 81 | 「更新到 x」的 x、日志、第一次打开先记下现有的那条 | — | 归 log / calm |

### 一行（规格 6.1，`ClipRowView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 82 | 高 40、左右 10、隔 10，标题和右侧之间另空 8 | `Core/ClipLens.cs:9` `Core/ClipLens.cs:46` `Core/ClipLens.cs:48` `ClipRowView.cs:101` | 已有 |
| 83 | 高亮、悬停底、勾中底圆角 10 | `Core/ClipListLayout.cs:25` `ClipRowView.cs:66` `ClipListView.cs:66` | 补（旧账，原来 4） |
| 84 | 多选的勾选圈 15，勾中的行强调色 0.14 | `ClipRowView.cs:79` `ClipRowView.cs:254` | 已有 |
| 85 | 图标块 24、圆角 0.225；色块 → 缩略图 → 来源图标（角标 11、偏出去 2）→ 网站图标 → 类型符号 | `ClipRowView.cs:555` `ClipRowView.cs:644` `ClipRowView.cs:652` | 已有；中性底、网站图标是补的（原来是家族色的底） |
| 86 | 标题 body，代码 / JSON 等宽 code | `ClipRowView.cs:414` | 已做 |
| 87 | 收藏夹胶囊：caption medium、左右 6、`controlFill`；按着收藏夹筛时不出 | `ClipRowView.cs:148` `ClipRowView.cs:156` | 已有；字是补的（原来 11、二级色） |
| 88 | 带格式（三级色）、片段（二级色）悬停有字，★ 11 系统黄 | `ClipRowView.cs:163` `ClipRowView.cs:168` `ClipRowView.cs:173` | 补（悬停的字；片段那个原来是三级色） |
| 89 | 数字键帽：按住才出、前 9 行、多选时不出 | `ClipRowView.cs:239` | 已有；淡入和错开归 calm |
| 90 | 图片行：高 64、图 48 高、宽是高的 0.75–5 倍、从顶上裁 | `Core/ClipLens.cs:19` `Core/ClipLens.cs:31` `ClipRowView.cs:344` | 已有 |
| 91 | 图片行选中：原地长到 108 高、宽 60–360、棋盘格底、整张放进去，行高 116 | `Core/ClipLens.cs:40` `ClipRowView.cs:271` `ClipRowView.cs:297` `ClipListView.cs:547` `Core/PanelMetrics.cs:38` | 补 |
| 92 | 「宽×高」展开后藏掉，靠图里的字搜到的照旧留着 | `ClipRowView.cs:106` `ClipRowView.cs:319` | 补 |
| 93 | 「标题已经显示全」：不超过 400 字节、各标记另减 34 / 26 / 26 | `Core/ClipLens.cs:131` `Core/ClipLens.cs:124` | 已有 |
| 94 | 棋盘格：底 0.04、隔一格加 0.08，行首图标 4 一格、别处 8 | `ClipRowView.cs:700` | 补（一行一条渐变，换画法） |
| 95 | 列表的高亮、吸顶标题、滚到看得见 | `ClipListView.cs:645` `ClipListView.cs:661` `ClipListView.cs:312` | 已有 |

### 透镜（规格 6.2，`LensView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 96 | 正文左 44、右 10；元信息行 22、下面 8；面板给透镜预留 158 | `ClipLensView.cs:29` `Core/ClipLens.cs:11` `Core/ClipLens.cs:13` `Core/ClipLens.cs:43` | 已有 |
| 97 | 正文高：图片 108（图片行 0）、文件 76、颜色 72、代码 128、链接 90、文字 0 / 36 / 90 | `Core/ClipLens.cs:72` | 已有；图片行 0 是补的 |
| 98 | 长文字、代码下边缘淡 12，别的不淡 | `ClipLensView.cs:31` `ClipLensView.cs:43` | 已有 |
| 99 | 代码：行号 caption 等宽三级色、隔 10、最多 10 行、每行 300 字、从命中的上一行开始 | `ClipLensView.cs:89` `ClipLensView.cs:103` `ClipLensView.cs:99` | 已有；行号的字号是补的（原来 11） |
| 100 | 颜色：120 × 72 + HEX heading；四种写法 2 × 2、隔 8、最宽 440、高 32、左右 10 | `ClipLensView.cs:214` `ClipLensView.cs:212` `ClipLensView.cs:242` `ClipLensView.cs:267` | 已有；放不下从末尾截（mac 从中间） |
| 101 | 点一个拷贝：符号换绿勾 1.2 秒，底栏不提示 | `ClipLensView.cs:299` `ClipboardPanel.xaml.cs:1472` | 补（原来 1.5 秒、底栏也说一句） |
| 102 | 文件：最多 6 个、缩略图 48、一格 72、隔 12、多的「+N」 | `ClipLensView.cs:396` `ClipLensView.cs:399` | 已有；名字从末尾截（mac 从中间） |
| 103 | 链接：160 × 90 的图、44 的网站图标、标题最多两行、取的时候扫一道光 1.3 秒 | `ClipLensView.cs:626` `ClipLensView.cs:642` `ClipLensView.cs:755` | 扫光是补的（原来整块淡白来回淡），别的已有 |
| 104 | 元信息行 caption 二级色；JSON 右边「原文 / 美化」`brandInk`、悬停有说明 | `ClipLensView.cs:502` `ClipLensView.cs:513` `ClipLensView.cs:520` | 已有 |

### 底栏（规格 6.3，`ClipBar`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 105 | 字 caption 二级色、动词主文字色，动词和键帽隔 6、一组和一组隔 12 | `Shell/Ui/PanelFooter.cs:205` `Shell/Ui/PanelFooter.cs:222` | 归底子（不改） |
| 106 | 条数「12 条」「3 / 12 条」，暂停记录时前面「⏸ 已暂停记录 ·」 | `ClipboardPanel.xaml.cs:746` | 已有 |
| 107 | 按住 ⌥「粘贴为纯文本」、按住 ⌘「仅复制 · ⌘1–9 直接粘贴」 | `ClipboardPanel.xaml.cs:754` `ClipboardPanel.xaml.cs:759` | 已有（键是 Shift、Ctrl） |
| 108 | 多选「已选 N 条」+ 粘贴、收藏、收藏夹…、删除（危险色）、取消 | `ClipboardPanel.xaml.cs:716` `ClipboardPanel.xaml.cs:726` | 已有 |
| 109 | 几种之间模糊着换，同一种里只换数字时只淡 | `ClipboardPanel.xaml.cs:785` | 补，换做法（只淡、不模糊，数字直接换；§2 第 18 条） |
| 110 | 右边 粘贴 ↩ ｜ 操作 ⌘K ｜ 竖线 ｜ 齿轮 ｜ 图钉（固定着 `brandInk`） | `ClipboardPanel.xaml.cs:771` `ClipboardPanel.xaml.cs:836` | 已有 |
| 111 | 对话框开着时动词、齿轮、图钉点不动、变淡 | `Shell/Ui/PanelFooter.cs:163` `ClipboardPanel.xaml.cs:3465` | 已有 |
| 112 | 菜单开着时再点「操作」「收藏夹…」是收起 | `ClipboardPanel.xaml.cs:2530` | 补（原来又打开一遍） |

### 卡片样式（规格 6.4，`ClipShelfView` `ClipCard`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 113 | 顶栏高 52、左右 20；搜索框 260–440（最窄 160）；「更多」占 70；中间那组两边各留 16 | `Core/ClipShelfLayout.cs:21` `Core/ClipShelfLayout.cs:90` `Core/ClipShelfLayout.cs:98` `Core/ClipShelfLayout.cs:96` `ClipboardPanel.Cards.cs:282` | 已有 |
| 114 | 搜索框：胶囊高 32、左右 12、隔 8、放大镜 14、字 title | `Shell/Ui/SearchLine.cs:158` `Shell/Ui/SearchLine.cs:166` `Shell/Ui/SearchLine.cs:170` | 已有；字、标签之间的 8 是补的（原来 15、6） |
| 115 | 菜单从顶栏往下落（52 − 6），⌘K 菜单右边对着键帽 | `ClipboardPanel.Cards.cs:321` `ClipboardPanel.Cards.cs:342` | 已有 |
| 116 | 筛选标签高 22、左 10、× 前 6 后 8、底 0.12，⌫ 待删 0.30 | `Shell/Ui/SearchLine.cs:181` `ClipboardPanel.xaml.cs:3299` | 已有；字是补的（原来 12 semibold） |
| 117 | 左右 18、隔 12、一张占 248；置顶后面 16 宽的竖线；上下各 9 | `Core/ClipShelfLayout.cs:28` `Core/ClipShelfLayout.cs:29` `Core/ClipShelfLayout.cs:31` `Core/ClipShelfLayout.cs:23` | 已有 |
| 118 | 卡 236 × 248，色带 54：类型 title semibold、时间 caption 0.85、★ 12、来源图标 40 带阴影；没有来源是灰底 | `ClipCardView.cs:94` `ClipCardView.cs:102` `ClipCardView.cs:116` `ClipCardView.cs:368` | 已有；时间的写法是补的 |
| 119 | 色带的颜色：图标主色压低饱和度，白字不够 4.5 : 1 压暗 | `ClipCardView.cs:350` `Core/ClipPreviewRules.cs:227` | 补（取色照 mac，§2 第 13 条） |
| 120 | 文字 400 字、代码 600 字着色、内边距 12，最下面 18% 淡出去 | `ClipCardView.cs:447` `ClipCardView.cs:479` `ClipCardView.cs:198` | 已有；淡的高是补的（原来 28） |
| 121 | 颜色整块铺满、HEX heading；图片整张放棋盘格上、内边距 8 | `ClipCardView.cs:424` `ClipCardView.cs:497` | 已有 |
| 122 | 文件：72 的缩略图叠着（−18），下面名字，一个文件最多三行 | `ClipCardView.cs:517` `ClipCardView.cs:536` | 补（三行；名字原来 12） |
| 123 | 底行 26 caption；按住 ⌘ 时左边键帽离边 8、字让到 44 | `ClipCardView.cs:323` | 换做法（让到 60，§2 第 19 条） |
| 124 | 选中圈 3 粗、外沿在卡外 5；勾中铺 0.14；悬停铺悬停底 | `ClipCardView.cs:52` `ClipCardView.cs:277` `ClipCardView.cs:330` | 已有 |
| 125 | 菜单开着时搜索框不换字、不换符号 | `ClipboardPanel.xaml.cs:2600` | 补 |

### 放大预览（规格 6.5，`QuickLookView` `PreviewView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 126 | 列表样式以面板为中心、最大是可见区的 90%；卡片样式摆在面板上面那块的正中，高到上下各留 12、至少 160 | `ClipQuickLook.cs:100` `ClipQuickLook.cs:102` `ClipQuickLook.cs:123` | 补（卡片样式的高，`2a3d8c4e`） |
| 127 | 窗口里内缩 6 一张圆角 card 的卡 | `ClipQuickLook.cs:37` `ClipQuickLook.cs:185` | 补 |
| 128 | 大小：图片按像素 ÷ 倍率加 52 × 134、有字再加 170；文件、颜色、链接、文字各一套 | `Core/ClipPreviewRules.cs:132`；单测 `Tests/PlanV48Tests.cs:109` | 已有；有字时的 170 是补的（原来 150） |
| 129 | 页眉 40：图标 18、名字 body semibold、右边「类型 · 字数 / 大小 / 几个文件 · 时间」caption、隔 8 | `ClipQuickLook.cs:214` `ClipQuickLook.cs:276` | 补（原来图标 20，右边是透镜那一行） |
| 130 | 页眉的底：图标主色、往下暗 8%；够亮写黑字，否则压暗到 4.5 : 1；取不到用系统蓝 | `ClipQuickLook.cs:300` `ClipQuickLook.cs:288` `Core/ClipPreviewRules.cs:182` `Core/ClipPreviewRules.cs:220`；单测 `Tests/PlanV48Tests.cs:133` | 补（§2 第 13 条） |
| 131 | 文字放大 1.2 倍、能选、命中处黄底，代码着色 | `ClipQuickLook.cs:406` `ClipQuickLook.cs:407` `ClipQuickLook.cs:495` | 已有 |
| 132 | 颜色：一整块色（最矮 72）+ 四行写法、各 26 高、点一行拷贝 | `ClipQuickLook.cs:420` `ClipQuickLook.cs:468` | 补（原来借透镜的样子） |
| 133 | 链接：头图 300、标题、站名、网址能选中 | `ClipQuickLook.cs:393` `ClipLensView.cs:698` | 补（原来是透镜那张 120 高的卡） |
| 134 | 图片：整张放在棋盘格上、内边距 8，右上角尺寸胶囊（磨砂） | `ClipQuickLook.cs:527` `ClipQuickLook.cs:540` | 已有；棋盘格的画法、胶囊是补的（胶囊是 0.8 的卡面色，不是磨砂，§6） |
| 135 | 「识别到的文字」caption semibold 三级色，文字最高 140、能选 | `ClipQuickLook.cs:562` `Core/ClipPreviewRules.cs:176` | 补（原来二级色、最高 120） |
| 136 | 页脚：上面发丝线，左右 12、上下 8、隔 6；胶囊高 26、左右 10（带键帽右 6）、按下缩到 0.97 | `ClipQuickLook.cs:726` `ClipQuickLook.cs:753` | 补（线、间距、底色、按下） |
| 137 | 粘贴、复制只管卡上这一条；第三个看类型；最右边 操作 ⌘K | `ClipboardPanel.xaml.cs:3409` | 补（§2 第 12 条） |
| 138 | 一个文件用系统的预览 | `ClipQuickLook.cs:596` | 做不到：256 的系统缩略图 + 名字 + 路径（§6） |
| 139 | 2–6 个是 64 的缩略图网格、名字最多两行；更多是列表，最多 120 个，「还有 N 个」 | `ClipQuickLook.cs:605` `ClipQuickLook.cs:670` | 补（原来不管几个都是 72 的网格） |
| 140 | ↑↓ 换条目：内容淡入、上移 4，页眉的颜色跟着变；按住连发时直接换 | `ClipQuickLook.cs:115` `ClipboardPanel.xaml.cs:605` | 补 |
| 141 | 一条都没有时「没有可预览的条目」 | `ClipQuickLook.cs:149` | 补 |
| 142 | 空格也能开，按住不放不算 | `ClipboardPanel.xaml.cs:1746` | 已有 |
| 143 | 从透镜的位置长出来 | — | 做不到（`MAC-DIFF.md` 456）；怎么出现归 calm |

### ⌘K、筛选、收藏夹菜单（规格 6.6，`ActionMenu`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 144 | 宽 260、行 28、上下 5、左右 5（在滚动区里面）、圆角 card | `ClipPalette.cs:48` `ClipPalette.cs:69` `ClipPalette.cs:76` | 已有 |
| 145 | 一节一节之间一道线（左右 8、上下 4），过滤时也在 | `ClipPalette.cs:522` `ClipPalette.cs:429` | 补（原来过滤时没有） |
| 146 | 一行：勾占 12、符号占 16、字 body、说明 caption 三级色、键位 caption medium 二级色、› 10，隔 8 | `ClipPalette.cs:567` | 已有；字号归档是补的 |
| 147 | 子列表顶上「‹ 标题」+ 一道线，不跟着滚 | `ClipPalette.cs:530` `ClipPalette.cs:416` | 已有 |
| 148 | 搜不到一行 body 二级色居中，按是哪种菜单说 | `ClipPalette.cs:472` | 已有；字号是补的 |
| 149 | 放不下时最后露半行 | `ClipPalette.cs:51` | 已有 |
| 150 | 危险的只有符号和字是红的；指上去就选中 | `ClipPalette.cs:593` `ClipPalette.cs:437` | 已有 |
| 151 | 列表样式开着时搜索线换样子（字 + 符号） | `ClipboardPanel.xaml.cs:2598` `ClipboardPanel.xaml.cs:2612` `ClipboardPanel.xaml.cs:2615` | 补（原来符号不换） |
| 152 | 筛选里每一行右边写是哪一种，来源那几行是程序图标 | `ClipboardPanel.xaml.cs:2645` `ClipPalette.cs:38` `ClipPalette.cs:615` | 补 |
| 153 | 浮起的阴影：黑 0.25、模糊 18、下 8 | `Shell/Ui/FloatingShadow.cs:21` | 已有（从启动器的菜单抽出来，对话框也用） |

### 对话框（规格 6.7，`ClipDialogs`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 154 | 后面压黑 0.2，点一下 = 取消 | `ClipDialogs.cs:83` `ClipDialogs.cs:68` | 已有；0.2 是补的（原来 0.18） |
| 155 | 卡内边距 14、外边距 6、隔 10，磨砂 + 发丝线 + 阴影，圆角 card | `ClipDialogs.cs:46` `ClipDialogs.cs:548` `ClipDialogs.cs:58` | 补（§2 第 15 条） |
| 156 | 从 −8（卡片样式从 +8）settle 着出来，收起 0.10 s 淡出 | `ClipDialogs.cs:556` `ClipDialogs.cs:134` | 已有；收起的淡出是补的，卡片样式不淡（§2 第 16 条） |
| 157 | 标题 body semibold；提示 caption 二级色、隔 12、动词和键帽隔 6；报错系统红、提醒系统橙 | `ClipDialogs.cs:654` `ClipDialogs.cs:702` `ClipDialogs.cs:736` `ClipDialogs.cs:672` `ClipDialogs.cs:363` | 补 |
| 158 | 输入框内边距 6，拿焦点时 1 的 0.55 描边 + 2 的 0.18 光 | `Shell/Ui/InputBox.cs:22` `ClipDialogs.cs:605`（左边 8 = mac 的 6 + 它文字框自带的 2） | 补 |
| 159 | 备注：单行，没有提示行 | `ClipDialogs.cs:173` | 已有 |
| 160 | 编辑：正文 200 高，没改时「保存」点不动 | `ClipDialogs.cs:187` `ClipDialogs.cs:615` `Core/ClipEdit.cs:15` | 已有；正文的高是补的（原来连内边距才 200） |
| 161 | 填写片段：「填写「X」」、「2/3」、下一个 / 粘贴 / 复制，⇧⇥ 上一个 | `ClipDialogs.cs:206` | 已有 |
| 162 | 清空：「清空所有普通历史？」+「N 条会删掉…」，↩ 是危险色键帽 | `ClipDialogs.cs:398` `ClipDialogs.cs:404` | 已有 |
| 163 | 管理收藏夹：行 28、最多露 6.5 行，文件夹 12 占 16、条数 caption 三级色、「−」16 × 16 危险色 | `Core/SnippetRules.cs:376` `Core/SnippetRules.cs:379` `ClipGroupList.cs:246` `ClipGroupList.cs:280` | 已有；符号、字号、「−」的大小是补的 |
| 164 | 改名在原地（框高 22、左右 4、圆角 mini = 4），名字最多 24 字、满了写「24/24」 | `ClipGroupList.cs:335` `ClipDialogs.cs:635` | 已有；框的样子是补的 |
| 165 | 拖着换位置（最少拖 4），别的行让位 | `ClipGroupList.cs:418` `ClipGroupList.cs:430` `ClipGroupList.cs:450` `ClipGroupList.cs:496` `Core/SnippetRules.cs:382`；单测 `Tests/PlanV48Tests.cs:162` | 补（让位；原来别的行不动） |
| 166 | 提示「选择 · 改名 · 删除 · 拖动排序」和「完成」同一行 | `ClipDialogs.cs:463` `ClipDialogs.cs:470` | 补 |
| 167 | 右键一行：改名 ｜ 上移 ｜ 下移 ｜ 删除 | `ClipGroupList.cs:388` | 补 |
| 168 | 没有收藏夹时那句；名字空的或者重了那句 | `ClipGroupList.cs:62` `ClipboardPanel.xaml.cs:3606` | 已有 |
| 169 | 新建收藏夹：「创建」一直能按，原因写在下面 | `ClipDialogs.cs:410` `ClipDialogs.cs:682` | 补（原来没字时点不动、写的是「新建」） |
| 170 | 卡片样式里对话框宽同列表面板（708），从顶栏往上长 | `ClipDialogs.cs:91` `ClipDialogs.cs:101` | 已有 |
| 171 | ⌘W 先关对话框；多行文字的换行照原样存 | `ClipboardPanel.xaml.cs:1495` `ClipboardPanel.xaml.cs:1560` `Core/ClipEdit.cs:8`；单测 `Tests/PlanV48Tests.cs:148` | 补（Windows 自己的旧毛病） |
