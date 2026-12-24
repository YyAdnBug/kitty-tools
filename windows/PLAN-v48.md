# Kitty Tools Windows 版：第四十八版方案（剪贴板面板跟上 mac 0.12.0，片段改成插件）

2026-12-22 写完第一轮，12-23 照独立复查改了第二轮，同日跟着 mac 撤回了三样。`PLAN-v47.md` 的「clip」块：mac 更新日志 0.12.0 第 14 条（范围标签）、第 37 条（片段挪进插件）；
第 87 条（行右边只写时间）和第 90 91 92 条（猫、六种颜色、六档字号）**mac 12-22 晚撤回了，这里跟着撤**（条目号照 `f50c5fbe` 的更新日志，撤回后的那份里没有这几条）。再把剪贴板面板（列表、卡片两种样式）、放大预览、三个菜单、所有对话框对着 `f50c5fbe` 整个过了一遍。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-clip`（从 `claude/win-v47` `d20f762e` 切）。第一轮代码六个提交：
`20137518` 范围标签、`eee98e1b` 片段挪进插件、`3232b5eb` 行右边只写时间和整个面板的对齐、`52a97f4e` 卡片样式的搜索框不跟着菜单换字、`2a3d8c4e` 卡片样式里放大预览的高照 mac、`c4b8cedf` 三处编不过的；规格和本页另几个提交。
**第二轮**照总方案会话的独立复查改（71 条：7 高、23 中、41 低，另有 E1–E4 和清单外一条；本页写「复查 N」的是那份清单的编号，每条改在哪看 §7）：
`8bbb19eb`（1、2、36、64、E1）、`97ffd88c`（3、4、6、27、66）、`bb6645ab`（7–10、12、14–17、20、21、23、25、28–34、45、60、63、65、69、72、E3）、`f6a102dc`（5、11、22、24、26、42–44、清单外一条）、
`1dd7b12b`（18、37–41）、`4282ae2d`（19、35、71、74）、`67059fc0`（46–59、62、68、70、73、E2），`8a3c5925` `acdbbf1e` `c5b75774` 是收尾核对时补的。13 照定的不改（§6 写了理由），61、67 归别的块，E4 是改本页。
**第三轮**（12-23，跟着 mac 撤回 C3 C5 C7）：`51a9bc35`（行右边、元信息行、空状态、字号回到 0.6.0）、`911cbc9f`（片段的色块回到剪贴板的蓝）；§2 §3 §4 §5 §7 里跟这三样有关的都改过了。
没有 .NET，另写小脚本查过这一版改的 `.cs`：同名变量、缺 `using`、两个命名空间都有的类型名、参数个数和具名参数、类型上有没有这个成员、静态方法里用实例成员、
没人读的私有字段、`async` 里没有 `await`（查出的三处就是 `c4b8cedf`），第二轮、第三轮改完各又跑了一遍，另查了括号配对和每个新签名的调用处。类型转换、可空、XAML 运行时的问题这样查不出来，**照旧先编译**。
新的纯函数单测在 `KittyTools.Tests/PlanV48Tests.cs`（标「照 mac」的期望值别改，对不上改代码）。REVIEW 号 R249–R256，手测 3470–3529。

- **对照的 mac**：`ca632af1` `3c77e725`（范围标签）、`d10dcf0d`（片段挪进插件）、`19290123`（界面做减法第一批，剪贴板那半）、`d46bb93a`（六种颜色、字号六档，剪贴板那半）——后两个 mac 用 `83b13a1f` `fde79931` 撤回了。
  现在的样子以 **`9405a9fe`** 为准（和 `f50c5fbe` 的 `macos/` 只差三个撤回提交）。逐条的数、文案、期望值抄在 `reference/mac-0.12/a1-clipboard.md`（下面简称「规格」）：
  它是照 `f50c5fbe` 抄的，没改；里面行右边只写时间、空状态的猫、六档字号（caption / body / title / heading / code）和六种颜色那几处作废，以撤回后的为准。
- **对照的 Windows**：`claude/win-v47`（0.6.0 + 共用底子）。路径相对 `windows/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| C1 | **范围标签**（`ca632af1` `3c77e725`，日志 14）：列表样式的搜索框右边一排标签——全部、收藏、各个收藏夹、片段，和卡片样式顶栏是同一份；放不下从后往前把收藏夹收进「更多 ▾」，再放不下整组收成写着当前标签的一个按钮；右键一个标签有「管理收藏夹…」。设置 › 剪贴板「搜索框右边显示收藏和收藏夹」，键 `clipboardListTabs`，默认关，跟着导出和同步。开着时范围和收藏夹不出粉色标签、Tab 筛选里不列、⇧Tab 和 ⌘← ⌘→ 换标签；关着时一个字不变 | 只有卡片样式有这一排（`ClipboardPanel.Cards.cs`）；列表样式靠粉色标签、Tab 筛选、Shift+Tab 在三个范围里转。收藏夹新建、改名以后，顶栏的标签要等下一次换范围才跟着变 | **照做**。那一排从 `ClipboardPanel.Cards.cs` 挪到新文件 `ClipboardPanel.Tabs.cs`，**一份控件两种样式共用**：呼出时按设置摆到搜索线右边（`SearchLine.SetTrailing`）或顶栏正中。分配用同一个 `ClipShelfLayout.Middle`，列表那一次的可用宽是新的 `ClipShelfLayout.ListRoom`。⌘← ⌘→ 换成 Ctrl+← Ctrl+→。标签跟着收藏夹的增删改名当场变。设置行、索引、锚点、同步表 Shared、导出导入都登记了 | 中 | R249 |
| C2 | **片段挪进插件**（`d10dcf0d`，日志 37）：键 `feature.snippets`、默认开、数据、快捷键、同步都不动；升级上来照旧，新装第一次启动写成关。插件里排最前、归「记录与提醒」；没添加时各处入口都不露，启动器打「片段」出「添加「片段」插件」。速查表跟着功能开关换（`ShortcutsSheet.groups(enabled:)`） | 片段是功能：设置侧栏「文字与搜索」里有它一页、顶上有总开关，新装开着。速查表不管开关，什么都列 | **照做**。`Features.IsPlugin` / `DefaultOn` / `PluginWords` / 枚举先后、`PluginCatalog` 一条、`SettingsSidebar`；设置页换成插件页的样子（没有启用，页底「关于这个插件」）。快捷键页、托盘里照旧挨着剪贴板。速查表只列开着的功能，剪贴板关着、只剩片段时那一组换成片段的名字和图标（这同时去掉了 MAC-DIFF 里的一条旧例外） | 中 | R250 |
| C3 | ~~每一行右边只写时间~~（`19290123` A3，日志 87）：**mac 撤回了**（`83b13a1f`） | 「来源 · 3 分钟前」一格最宽 220；元信息行有 16 的图标 + 名字；卡片右上角「3 分钟前」 | **mac 撤回了，跟着撤**：三处都回到 0.6.0 的样子。`Core/ClipTime`、`ClipLens.NamesSource` `TimeMax`、`ClipIcons.AppIconMissing` 和它们的单测、英文都去掉了，标题列的宽度预算回到 352 | 小 | R251 |
| C4 | **图片行选中时原地长大**（mac 早先就有，规格 6.1）：高 64 → 116，图长到 108 高、换成棋盘格底上的整张，透镜只剩元信息行 | 行还是 64，下面的透镜里再画一张同样的图 | **补上**。`ClipLens.HeadOf` / `PictureSize`，行自己跟着换选中那条曲线逐帧长（`ClipRowView.StepExpansion`），窗口的高多算这一截（`PanelMetrics.ClipboardHeightFor(taller:)`） | 小 | R251 |
| C5 | ~~空状态换成猫~~（`19290123` C2，日志 90）：**mac 撤回了**（`83b13a1f`） | 符号 + 标题 + 说明 | **mac 撤回了，跟着撤**：空历史、没有收藏、空收藏夹都用 `EmptyState.Create`，和 0.6.0 一样 | 小 | R252 |
| C6 | **列表高亮圆角 10**（旧账） | 4（悬停底、勾中底、「新建片段」虚线框也是） | **照改**：`ClipListLayout.HighlightRadius`，几处同一个常数 | 小 | R252 |
| C7 | ~~字号六档、六种颜色~~（`d46bb93a`，日志 91 92）：**mac 撤回了**（`fde79931`） | 11 / 12 / 13 / 15 / 22 各写各的；片段和剪贴板同一个蓝 | **mac 撤回了，跟着撤**：0.6.0 就有的字用 0.6.0 的字号，这一版新写的照 mac 同一处加 1（20 起和等宽的不加）；这一块的文件里没有 `Theme.Size` 了。链接卡没有头图时的渐变回到网址的青 → 搜索的靛 | 小 | R251–R255 |
| C8 | **放大预览**（⌘Y）：窗口里内缩 6 的一张卡，页眉 40（来源图标的主色）、正文按类型、页脚左边粘贴 / 复制 / 按类型的第 3 个、最右操作；跟着选中走 | 内容铺满整扇窗口，页眉用图标的平均色；颜色、链接直接借透镜的样子；棋盘格是几万个小方块；卡片样式里最高只到面板上面那块的九成 | **重排**（`ClipQuickLook.cs` 大半重写）。图标主色的算法照 mac 搬进 Core（`IconAccent`）；棋盘格改成一行一条的渐变 | 大 | R253 |
| C9 | **⌘K、筛选、收藏夹菜单**：打开时搜索线换占位字和符号，筛选每行右边写是哪一种，来源带程序图标，过滤时节和节之间的线还在，放不下露半行，底栏那颗再点一下是收起 | 占位是「过滤操作」「过滤筛选项」，符号不换；行尾没有种类；过滤时没有线；再点一下是重开 | **补上**（`ClipPalette.cs`、`FilterItems`、`ToggleMenu`、`UpdatePalettePlaceholder`）。启动器、翻译历史的 Ctrl+K 用同一个控件，一起变 | 中 | R254 |
| C10 | **对话框**：毛玻璃卡 + 浮起阴影、输入框的焦点光、填空的「2/3」、管理收藏夹（就地改名、拖着让位、右键菜单） | 卡是实色、没有阴影；拖动时别的行不让开；没有右键菜单 | **重排**（`ClipDialogs.cs` 大半重写，管理收藏夹那张列表拆到 `ClipGroupList.cs`）。顺手修两处旧毛病，见 R255 | 大 | R255 |
| C11 | — | — | 共用小件：`Shell/Ui/FloatingShadow.cs`（从 `ClipPalette` 拆出来）、`Shell/Ui/InputBox.cs`、`Shell/Ui/MiddleTrim.cs`（放不下从中间截）、`Core/PaletteLayout.cs`（菜单多高）、`SearchLine` 的 `SetTrailing` 和标签 12 medium（这种标签只有剪贴板在用） | 小 | R256 |
| C12 | **面板的行为**（复查 1–3、5–12、14–23、26–36、45、60、64–66、68–72）：菜单开着时没接的键归过滤框；⌘Z 不看搜索框有没有字；选中的那条没了挪到邻近的；勾一条也是多选；几条片段一起也先填空、每条展开；依次粘贴补换行；固定记得住、再按快捷键拿回键盘；提示停 1.6 秒、列表自己看得出来的不说；拖出去带文件夹、图片和格式 | 菜单开着时 Delete、空格漏到后面的列表上（会误删条目）；关掉菜单选中跳回第一条；搜了再删的 Ctrl+Z 只撤掉搜索词；多选里的片段粘出去是字面的 `{date}`；依次粘贴几段字连成一行；每次呼出图钉都弹回来 | **照 mac 改**。粘贴、复制各收成一条路（`PasteAsync` `CopyAsync`），提示都过 `ShowPanelNotice` / `ShowUndo`，刷新时「选不选回第一条」「滑不滑」「滚不滚过去」「窗口的高带不带弹簧」是 `Refresh` 的几个参数 | 大 | R256 |

**对过、本来就一样的**（不改）：行高 40、行内边距 10、图标块 24、三种标记、分组标题的样子和吸顶；透镜各类型的高度、着色的颜色、文件最多 6 个；底栏有哪些字和键；
卡片的几何、顶栏的分法、键盘；对话框的宽和落下的位置；片段占位符的说明。

**不跟 / 做不到的**（§6 写进 MAC-DIFF）：
- 没授权的横幅：Windows 读剪贴板、粘贴都不要授权。
- 一个文件的放大预览用系统的 Quick Look：Windows 没有能放进窗口的对应控件，用 256 的系统缩略图 + 名字 + 路径。
- 底栏左边换样子时模糊着换（`blurReplace`）：只淡。输入框焦点光的 2 点模糊：几层细圈叠出来。HEX 的圆体数字：Segoe UI。
- 右键勾着的行只管点中的那条：Windows 照资源管理器管全部勾着的（复查 13，定了保持现状）。
- 换选中时旧的透镜、进出子列表时旧的那一级先淡出去：当场换掉，只有新的淡进来（旧的要多留一层在下面垫着，复查 52 标了可选）。
- 设置 › 片段的演示舞台删不删归 settings 块；「从小放大」、★ 弹出来、键帽错开淡入、粉色标签弹出来归 calm 块，我没动；日志归 log 块（mac 换标签也不记）。

## 2. 替用户定的

1. **范围标签只有一份控件**，呼出时挪到搜索线右边或卡片的顶栏，不为列表另做一排：两种样式以后不会走样。对话框开着时标签和粉色标签都变淡、点不动（mac 同）。
2. **换标签的键**：Ctrl+← Ctrl+→ 和 Shift+Tab。**带 Shift 的 Ctrl+← Ctrl+→ 照旧是搜索框里按词选中**（mac 也只有不带 ⇧ 的 ⌘← ⌘→ 换标签）。搜索框里跳到头尾用 Home / End。Ctrl+K、筛选开着时按 Shift+Tab：换标签，顺便收起菜单。
3. **范围和收藏夹是两件事**（mac 同，复查 19）：点收藏夹标签 = 「全部」范围里按它筛；关着标签时，筛选里选收藏夹不动范围，「片段」和一个收藏夹能叠着筛，搜索框里两枚标签。「全部」的符号用 Windows 的剪贴板图标（没有托盘那种字形）。
4. **片段的颜色**：和剪贴板同一个蓝（0.6.0 就是，mac 撤回六种颜色以后也是），快捷键页、托盘、主界面、设置里都一样。片段虽然是插件，主界面、快捷键页、托盘、速查表里照旧挨着剪贴板（mac 撤回后的主界面也是这样）。
5. **速查表只列开着的功能**（mac 就是这样，Windows 以前全列）。框选那一组截图、翻译、录制开着任何一个就列。Windows 才有的几行（托盘、Win+V 这类）一直在。
6. **撤回以后的字号**：0.6.0 就有的字原样回去，哪怕和「mac 加 1」对不上——行标题是代码时等宽 13（mac 12），放大预览的页眉、对话框的标题 13（mac 也是 13，没加 1）。
7. **来源的图标在不在**：剪贴板里记着完整路径就先当有；真去取、取不到时行首换成类型的符号，元信息行那枚小图标取到了才露出来（0.6.0 取不到时空一块）。不在界面线程上查文件（路径可能在断了的网络盘上）。
8. **不知道宽高的图片**（很老的记录）按 3 : 2 算展开后的宽。多选时行上的高亮和数字键帽都不出（mac 同）。
9. **图标块的底是中性灰**（mac 同）；Windows 才有的「富文本」这一类照旧叫「富文本」。
10. **「新建片段」那一行**在片段范围里一直在，搜索有结果时也留着；搜不到时让位给「没有匹配的条目」。
11. **点色值复制**：只有图标换 1.2 秒绿勾，底栏不提示（mac 同）；读屏念一句「已复制」。剪贴板被别的程序占着时说「没能复制」、不打勾。
12. **放大预览一直跟着选中的那一条**，勾着好几条时也是；页脚的粘贴、复制、收藏只管这张卡，粘贴前先把勾选清掉（mac 同）。
13. **页眉、色带的颜色**：图标缩到 12 × 12 采样，跳过透明、近白、近黑的点再平均（算法照 mac）；一个能用的点都没有（纯黑纯白的图标）、或者没有图标时用系统蓝。
14. **右键勾着的行**：菜单管全部勾着的（资源管理器就是这样，原来也是；mac 只管点中的那条，复查 13 定了保持现状）。收藏夹满了的提示留着。
15. **对话框的底**用 Ctrl+K 菜单同一种应用内亚克力，高对比度时实色。
16. **卡片样式里对话框一关，面板立刻缩回去**，不等淡出；对话框里报错那一行出来、收藏夹多一个少一个，列表样式带动画，卡片样式一步到位（窗口跟着变高，逐帧改窗口大小会抖）。
17. **编辑过的多行文字**：原文用 `\r\n` 换行就存回 `\r\n`，否则 `\n`；只有换行的写法不一样不算改过，「保存」照旧是灰的。
18. **底栏左边换样子**（条数 ↔ 按住 Ctrl 的提示 ↔ 多选）淡入，不模糊；只是条数变了时那段字自己淡进来。就地提示正摆着时都不再淡一次。
19. **卡片**：一个文件的名字最多三行；按住 Ctrl 时底行的字让到 60（mac 44）——「Ctrl+1」比「⌘1」宽。
20. **按钮和菜单里的符号 12**（mac 11 semibold）：Segoe 的字形比 SF 小一圈、没有粗细，12 看着一样大；行尾的带格式、片段、★ 照旧 11。
21. **卡片样式里打开菜单，搜索框的字和符号不换**（照 mac）。只剩片段时占位照旧是「搜索片段，Tab 筛选」（mac 卡片样式那里写死了「搜索剪贴板」，是疏忽，不跟）。
22. **「从小放大」没动**：三个菜单照旧从角上 0.92 放大（PLAN-v39），对话框、放大预览照旧淡入落下，等 calm 块一起定。
23. **标签和片段插件不挂「新」**：mac 0.12.0 的「新」只标在程序坞预览的「切换窗口」和窗口布局插件上。0.7.0 挂哪几个由主会话定；`Core/WhatsNew.cs`、`Core/HomeLayout.cs` 没有要改的。
24. **「固定」记在这台电脑上**（`ClipboardPinned`）：不导出、不同步，同翻译浮窗的图钉（mac 不同步，但跟着导出文件走）。
25. **JSON 的键排序只用在看的地方**（放大预览、透镜、卡片）；Ctrl+K「转换 › JSON 排版」改的是要粘出去的字，照旧按原来的次序。数组不排。
26. **拖出去的那张小卡**：几条时条数画在卡的右边（mac 是系统自己在光标旁边标的）；图片还没解好就最多等 0.2 秒，等不到先用类型的符号。
27. **文件名、网址从中间截**按那一格真的多宽挑最长的一截，窗口变宽再挑一次；读屏念整个名字。右键、Ctrl+K 菜单的行照旧从末尾截（mac 也是）。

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
- 第二轮（复查 19、35、71、74）：范围和收藏夹分成两件事（`ShelfTab.Group` 的范围是「全部」，`SetScope` 不再清收藏夹筛选，粉色标签的顺序是范围、类型 / 形态、来源、收藏夹）；换标签旧的那格淡出、新的淡进；「更多 ▾」里再点一次当前的，勾还在。
- 要你们做：编译、单测（`PlanV48Tests.ListTabsShareTheSearchLine`、`ListTabsSettingIsShared`、改过期望值的 `PlanV39ClipboardTests.ShelfTabs`、`SettingsSyncTests` 138 / 26、`SettingsIndexTests`、导出导入的 `ArchiveInteropTests`）；`--ui-snapshots` 看新的 `clip-tabs`、`clip-tabs-group`；手测 3470–3479。

### R250（C2）片段改成插件，速查表跟着功能开关
- 改了什么：`Shell/Feature.cs`、`Core/PluginCatalog.cs`、`Core/SettingsSidebar.cs`、`Core/ActionSections.cs`（`Lead`）、`Shell/HomeTiles.cs`、`Settings/SettingsWindow.Snippets.cs`、`SettingsWindow.cs`（页名、页头、快捷键页的颜色、同步那一句）、
  `Settings/ShortcutsSheet.cs`（按功能过滤）、英文 `L10nTable.Clip.cs`；单测 `PluginCatalogTests` `SettingsSidebarTests` `SettingsDiscoverabilityTests` `PlanV29*` `L10nTests` 跟着改。
- 先核对：① **升级什么都不变**：拿一份 0.6.0 的 `settings.json`（没有 `features.snippets`、和它是 `false` 的各一份）打开；② **新装写成关**：`SeedNewInstall` 收的 `AllKeys` 里还有 `snippets`；
  ③ 片段的 Raw Input 监听在移除插件后真的停（日志或 Process Explorer 看），添加回来再起；④ 介绍页的图由 calm 块按 `snippets` 这个键画，合并前那里是空的。
- 要你们做：编译、单测；手测 3480–3487。

### R251（C3 C4 C7）图片行原地长大；行右边、字号跟着 mac 撤回
- 改了什么：`Core/ClipLens.cs`（`HeadOf` `PictureSize`）、`Core/PanelMetrics.cs`、`Clipboard/ClipRowView.cs`（大半重写）、`ClipListView.cs`（每帧 `StepExpansion`）、`ClipLensView.cs`、`ClipCardView.cs`。
- **撤回的**（第三轮，`51a9bc35`）：行右边「来源 · 多久前」、卡片右上角「多久前」、元信息行的小图标 + 名字都是 0.6.0 的写法；`Core/ClipTime.cs` 删了。只看最后的样子就行，中间那版不用验。
- 先核对：① 图片行按 ↑↓ 时展开和收回顺不顺（逐帧改 `Width` `Height` 会重排这一行，几张大图来回按住看掉不掉帧）；② 来源程序删掉的条目：行首换成类型的符号，元信息行只写名字、名字前面不空一块；
  ③ 展开后的图是解码到 360 DIP 宽的另一张，深色下棋盘格看得清。
- 第二轮（复查 4、24、46、48、49、51–54、56、73、E2）：展开的那一块和行头挂同一套点、双击、右键、拖（`ClipListView.Wire`）；代码长行折着往下看；JSON 的键排好序（`ClipPreviewRules.KeyOrder`）；
  文件名、色值、网址从中间截（`Shell/Ui/MiddleTrim.cs`，挑哪一截是 Core `LauncherText.MiddleEllipsis`）；几个文件用「、」/「, 」连、盘根写整条；收藏夹胶囊高 16；透镜从下面升 4；悬停的底淡进淡出；分组日期「9月25日」；点色值没复制成会说。
- 第二轮先核对：① 双击展开的那块：第一下会不会让透镜重建、第二下落空（点已经选中的那条不重建，`OnItemTapped`）；② `MiddleTrim` 在 `SizeChanged` 里换字，那一格是撑满的、宽度不该跟着字变——看 CPU，绕圈就是哪一处没撑满；
  ③ `CompareOptions.NumericOrdering` 是 .NET 10 新加的，AOT 下排得对（单测 `PrettyJsonSortsKeysLikeMac` 只在 JIT 下跑）。
- 要你们做：编译、单测（`PrettyJsonSortsKeysLikeMac` `MiddleEllipsisFitsWidth` `PictureRowsGrowInPlace`，和改过期望值的 `ClipboardAlignTests` `PlanV26ClipboardTests`）；手测 3488–3496。

### R252（C5 C6）高亮圆角 10；空状态跟着 mac 撤回
- 改了什么：`Core/ClipListLayout.cs` `HighlightRadius` 和用它的几处；`ClipboardPanel.xaml.cs` `UpdateEmptyState`（符号 + 标题 + 说明，同 0.6.0，没有猫了）。
- 第二轮（复查 55）：列表样式里删掉最后一条、清空、撤销回来时，列表和空的样子交叉淡变（`UpdateEmptyState(fades)`）；打字、换筛选、卡片样式照旧一下子换。先核对：淡到一半又有了条目时，空的样子不会留在列表上面。
- 要你们做：手测 3497–3499。

### R253（C8）放大预览
- 改了什么：`Clipboard/ClipQuickLook.cs`（大半重写）、`Core/ClipPreviewRules.cs`（`QuickLookSize` 的边距、`OcrHeight`、`IconAccent`）、`ClipLensView.cs`（`ClipLinkLens` 的三种大小 `LinkCardStyle`）、`ClipboardPanel.xaml.cs`（`ShowQuickLook`、选中变了跟着换）。
- 先核对：① 换条目时动的是里面那块内容、窗口出现时动的是最外层，两个都走 `Motion.Entrance`，同一个元素没有另设 `OpacityTransition`（PLAN-v47 §5 第 1 条）；② 窗口始终不激活：点色值、选正文里的字、滚动之后，键盘还在剪贴板面板上；
  ③ 空格按住不放不会一下开一下关；④ 60 MB 级的大图打开时界面不卡（解码最宽 2400）。
- 第二轮（复查 25、47、49–51、68、E2）：「收藏」只改大卡里这一条，收藏变了大卡重画；图裁成小圆角再居中，没存宽高的老图按最大（2400）解；尺寸胶囊换成亚克力；换了来源时页眉的旧底色盖在上面 0.25 秒淡出；Ctrl+K 的「放大预览」和按空格走同一条路。
  先核对：大卡是另一扇窗口，里面的应用内亚克力（`ClipPalette.Surface()`）画得出来、不是一块黑。
- 要你们做：编译、单测（`QuickLookSizesLikeMac` `IconAccentSkipsPaperAndInk`）；手测 3501–3508。

### R254（C9）Ctrl+K、筛选、收藏夹菜单
- 改了什么：`Clipboard/ClipPalette.cs`、`ClipboardPanel.xaml.cs`（`FilterItems` `ToggleMenu` `UpdatePalettePlaceholder` `FadeFooterLeft` `FooterHint`）、`Shell/Glyphs.cs`（`Filter` E71C、`Unfavorite` E8D9、`Return` E751）。
- 先核对：① 三个新字形在 Segoe Fluent 和 MDL2（Windows 10）里都有、画出来是那个意思（漏斗、空心带斜杠的星、回车）；② 来源行的程序图标异步到了以后换上，菜单关了再到的不报错；③ 启动器、翻译历史的 Ctrl+K 还正常。
- 第二轮（复查 1、2、22、36、37、42–45、64、E1、清单外一条）：
  - **WinUI 的 `TextChanged` 是之后才发的**，先立标记、改字、再放下标记拦不住。现在 `Refresh` 记下这张列表是照哪个搜索词排的（`_searched`），字没变就不重搜（启动器同款），菜单的 `SetFilter` 同样。
  - 菜单开着时没接的键都归过滤框（`HandlePaletteKey` 返回 true、不标 Handled），面板真有事做的 Ctrl 组合键才收菜单（`IsPanelShortcut`）；Shift+Enter 是「粘贴为纯文本」。Delete、退格、→ 看的是**按下之前**的搜索框（`_wasEmpty` `_wasAtEnd`，隧道阶段记）：冒泡到面板时搜索框已经处理过了。
  - 菜单的高在 Core `PaletteLayout`（有分节线也截在半行上）；进出子列表淡变，退回来滚到进去的那一行；「移到收藏夹 ›」一直留勾选列；六样事各用各的符号；第一行的功能图标改用 `KindTile.Symbol` 画（放开成 internal）。
- 第二轮先核对：① 过滤框里中文组字时按退格、空格、Enter，都归输入法；② 菜单开着时按 Ctrl+C：选中了过滤词拷那几个字、菜单留着，没选中就复制条目、菜单收起；③ 新加的三个字形 `NewFolder` E8F4、`Comment` E90A、`RemoveFrom` ECC9 在 Windows 10 的 MDL2 里有没有、像不像。
- 要你们做：编译、单测（`MenuHeightShowsHalfRow`）；手测 3509–3514。

### R255（C10）对话框，两处旧毛病
- 改了什么：`Clipboard/ClipDialogs.cs`（大半重写）、新文件 `Clipboard/ClipGroupList.cs`、`Core/ClipEdit.cs`；`Core/SnippetRules.cs`（`ClipGroups` 的 `RowHeight` `VisibleRows` `DropIndex` `MakeWay`）；`ClipboardPanel.xaml.cs`（`_dialogKey`）。
- **修了两处旧毛病**：
  - 对话框里按 Enter / Esc 把自己关掉以后，**同一下按键还会冒泡到面板的 `OnKeyDown`**，那时对话框已经关了，Enter 就成了粘贴、Esc 就把面板收起来。现在在隧道阶段先记下「这一下是对话框的」。这是读代码推出来的（面板的处理是 `handledEventsToo: true` 挂的），**没在机器上见过**：先在 0.6.0 上照 3515 试一下，真有才写进更新日志。
  - `TextBox` 多行正文里的换行是 `\r`，原来原样存进库，粘到记事本、网页里断行不对。现在换回原文用的那种。**以前编辑过、新建过的多行片段里已经存着 `\r` 的不处理**（重新编辑一次就好）。
- 先核对：① 焦点：打开、关掉、就地改名、拖完一行之后焦点在哪；② 改名框拿得到焦点（重建行以后等 `Loaded` 再 `Focus`）；③ 拖的时候 `CapturePointer` 在整张列表上，指针甩到列表外面松手也收得回来；④ `FloatingShadow` 不参与命中测试（点阴影 = 点压暗的地方）。
- 第二轮（复查 3、40、57、62、69、70）：按钮都是胶囊（高 24、按下 0.97）；「清空」悬停、按下还是危险色；压暗层是一颗撑满的「关闭对话框」按钮（读屏走得到，卡片样式下面那块同样）；管理收藏夹里 Ctrl+Z 在输入框之前接，点底栏「撤销」、同步来的改动那张列表也跟着换；「排成队列」的填空卡开着时底下点不动。
- 第二轮先核对：① 压暗层那颗按钮不能抢走输入框的焦点（`IsTabStop = false`，点它就关了）；② 管理收藏夹开着、正在改名或拖着时同步来了改动 → 改完、放下再换，不打断。
- 要你们做：编译、单测（`EditedTextKeepsItsLineBreaks` `DraggedGroupsMakeWay`）；手测 3515–3524。

### R256（C11 C12）共用小件和登记，面板的行为（第二轮）
- 改了什么：新文件 `Shell/Ui/FloatingShadow.cs`（内容原来在 `ClipPalette` 里，没改画法）、`Shell/Ui/InputBox.cs`；`Shell/Ui/SearchLine.cs`（标签 12 medium、卡片样式里间距 8、`SetTrailing`）；`ClipRowView.Checker`（一行一条渐变，只有剪贴板用它）。
- 先核对：启动器、翻译历史的菜单阴影位置没变；启动器的搜索线（同一个 `SearchLine`）多了一列以后输入框的左右、高度没变；深色下输入框的焦点光不发白。
- **面板的行为**（第二轮，复查 3、5–12、14–18、20、21、23、26–34、38、39、41、59、60、63、65、66、72）：主要在 `ClipboardPanel.xaml.cs`，另有 `Shell/OverlayWindow.cs`、`Shell/Ui/{BarNotice,PanelFooter,SearchLine}.cs`、`Core/PanelFooterText.cs`、`App/Settings.Clip.cs`、`Screenshot/ShotHistoryWindow.cs`（只把 `SelectInExplorer` 放开）。
  - 粘贴、复制各是一条路：`PasteAsync(entries, plain, inputs)` `CopyAsync(entries, plain, inputs)`，先查文件在不在（`GoneReason`）→ 问填空（`AsksInputs`，几条一起去重）→ 写。片段在粘第一条之前全部展开好（`{clipboard}` 是按下那一刻的）；依次粘贴除最后一条外文字末尾补 `\r\n`；几个文件一起去重、记成一条新历史（`Together`）。
  - 提示都过 `ShowPanelNotice` / `ShowUndo`：普通的停 1.6 秒、能撤销的 5 秒，换选中不收；放大预览开着时底栏被它盖住，改走顶上的提示。粘成了、收藏、移动、存片段这些列表自己看得出来的不说；撤销只给读屏念。
  - `Refresh` 的三个参数：`animated` 行滑不滑、窗口的高带不带弹簧，`restart` 换了搜索 / 筛选、回第一条、整张换，`toFirst` 新条目进来且没在翻。选中的那条没了挪到邻近的（`NeighborOf`）。
  - **固定记住了**（`ClipboardPinned`）。固定着、键盘在别的程序时按剪贴板 / 片段的快捷键，是把键盘拿回来、粘贴目标换成刚才那个程序（`TakeKeyboard`）；键盘本来就在面板（或放大预览）里才收起。固定着闲够 2 分钟，删掉的真删（不然片段、收藏的同步一直被 `SyncBusy` 跳过）。
  - 拖出去：文字（带格式的另带 HTML、RTF）、文件、文件夹、图片都带；跟着指针的是一张小卡，在面板里透明地画一次、`RenderTargetBitmap` 截下来。**顺手修**：HTML 原来包了两层头。
- 第二轮先核对：① `TakeKeyboard` 走的是本 App 已有的 `Foreground.Restore`，别的程序在前台时真拿得回来（拿不回来看有没有落到任务栏闪）；② 拖动从 deferral 里 `await` 渲图，拖得快时不丢这一次拖动；③ 截下来的小卡在 150% 缩放下不糊、不偏；④ 依次粘贴几条时，第二条起目标窗口还在前台。
- 要你们做：编译、单测（`PanelFooterTextTests`）；手测 3500、3512、3525–3529。

### 并的时候（主会话）

**先看这条**：第三轮撤回以后，和 `claude/win-v47` 的 `ff67c6a4`（主会话撤底子那一个）在临时克隆里真并过一遍，只撞 `Clipboard/ClipLensView.cs` 一处——链接卡没有头图时的渐变，两边写的是同一件事，取我的。
并完字串、作用域、参数个数、具名参数都查过，没有新问题；`Theme.Size`、`WithCat` 在这一块里都没有了。和十块当时的分支头又各试了一遍：撞的还是下面这些文件，launch 撤回之后照旧没有文本冲突。
下面几条是撤回之前写的，这一块自己的已经改过；**calm、settings、windows 当时还没撤**，跟它们有关的几条（颜色、字号、主界面、引导）合之前再看一眼。

第一轮（12-22 晚）和第二轮改完（12-23 13:20）各拿当时十块的分支头试并过一遍（没真并）：launch **没有文本冲突**，别的块的冲突都在下面。第二遍在临时克隆里真并、冲突先取我的，再跑 `v47-clip-scripts/run.sh`，
「文本合得上、编不过」的只有第 1 条。别的块还在改，合之前再跑一次。

1. **shot × `Shell/Glyphs.cs`：文本合得上，编不过**——两边都加了 `public const string Filter = "\uE71C";`（同一个字形）。留一个。
2. **`SettingsSyncTests.cs`（calm、camera、input、island、shot、upload、windows）**：只是条数，**各块加的加起来**。12-23 13:20 时：Shared 137 + clip 1 + calm 2 + camera 1 + input 7 + island 1 + shot 3 + upload 1 + windows 10 = 163，
   C 组 26 + calm 1 + windows 2 = 29；说明那句把几段都接上。
3. **calm × `Clipboard/ClipRowView.cs`**（两处）：
   - 第一处留我的 `SetKeyHint` / `ApplyKeyHint` / `RefreshIcon`，把 `ApplyKeyHint` 的那一行换成 calm 的淡入：`Motion.Toggle(_keyCap, _keyHinted && !_multi && Index < 9, 0.9f, spring: Motion.KeyCap, delayMs: Index * 15)`。
   - 第二处两边都留：我的图片行展开 + `PictureFrame` + 四个参数的 `Marker(…, bool tip = false)`，calm 的 `Star` `Starred` `PopIcon` `FlipStar` `StarRoom`；calm 那个三个参数的 `Marker` 头不要（它调的是三个参数，带默认值的那个接得住）。
4. **calm × `Settings/SettingsWindow.cs`**：`HotKeyFamily` 取 calm 的（按功能的键归色，片段由 `Theme.Family.For` 归成剪贴板的蓝）；calm 那边撤回后要是也回到 0.6.0 的写法，就和我的一样，不撞。
5. **calm × `Shell/HomeTiles.cs`**：mac 的主界面撤回后又是一节一节的，`sectionLead` 照旧在用。calm 撤回以后，我改的那一行要留：一节算不算插件看 `ActionSections.Lead(section.Actions[0])`。
   不留的话，剪贴板关着、片段添加着时「片段与启动器」整节会掉进「插件」（mac 单测 `HomeTests.sectionsFollowFeatures` 查的就是这个）。`Lead` 和 `PlanV48Tests.SectionsAreJudgedByTheirLead` 都不删。
6. **calm × `Shell/Ui/SearchLine.cs`**（两处）：`Chips.SizeChanged` 取 calm 那段，两个 `6` 换成 `Chips.Spacing`（里面那个局部函数 `Taken` 就不能是 `static` 了）；`_oldChips` + `ClearChips()` 留 calm 的，标签的字用我的（12 medium）。
7. **windows × `Core/PluginCatalog.cs`**：`Keys` = `"snippets", "notes", "reminders", "statusScreen", "windowSwitcher", "finderMenu", "keepAwake", "bluetoothSnooze", "smoothScroll", "appShortcuts", "windowLayout"`；
   `Group`：`snippets` `notes` `reminders` 归「记录与提醒」，`finderMenu` `windowSwitcher` `windowLayout` 归「桌面」；`SyncsAddition` 的注释两段接上。
8. **windows × `Shell/Feature.cs`、`L10nTests.cs`**：并集。**windows × `SettingsDiscoverabilityTests.cs`**：`snippets` 在 `record` 后面、`windowLayout` 在 `finderMenu` 后面。
9. **字形表**（`UiSnapshotProbe.GlyphSheetView`）我没往里加，好几块都在改那张表：合完把 E71C、E751、E8D9、E8F4、E90A、ECC9 加上。
10. **log × `Clipboard/ClipboardPanel.xaml.cs`**（两大段）：整段取我的。它加的三行日志我这边都有了（粘贴、复制各收成了一处，`clipboard.paste` 多记 `snippets=` 几条是片段、`mode=` 怎么粘），它那边的 `PasteManyAsync` 已经没有了。
11. **settings × `Settings/ShortcutsSheet.cs`**（三处）：左栏那一行取 `KindTile.Create(tag, glyph, 20)` 配我的 `TitleShown(title)`；`Family` 取 settings 的（删掉，`Theme` 自己认得这些页名）；`Groups()` 取我的（只列开着的），它那句说明挪到 `AllGroups()` 上。
    **input × 同一个文件**：只有文件头那段注释，留我的，把「设了这个动作的鼠标键接在后面，都没有写「未设置」」补进第一句。
12. **settings × `Settings/SettingsWindow.Snippets.cs`**：只有一句注释，取「标题右边「+ −」」；「片段关着时变灰」不要（插件页没有「启用」了）。
13. **文本合得上、顺手要做的**：shot 改的钉图位置（`PinHost.Centered`）自己并得进 `PinImagesAsync`，前面那句 `GoneReason` 是我的，都留；`BarNotice.cs` 的绿勾挂 calm 的「弹一下」；`Notice.cs` 的 `FitMiddle` 可以换成 `LauncherText.MiddleEllipsis(text, fits)`（同一个算法，带单测）。
14. **calm × 引导**：mac 撤回后还是三屏，第一屏功能一组、插件一组，和 0.6.0 一样；本分支没动引导，片段跟着 `IsPlugin` 在插件那一组。取 calm 撤回后的就行。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v48：剪贴板跟上 mac 0.12.0，片段改成插件」，3470–3529）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。3470–3479 范围标签，3480–3487 片段插件，3488–3496 行的右边、元信息行和图片行，3497–3500 空状态、圆角和选中，3501–3508 放大预览，3509–3514 三个菜单，3515–3524 对话框，3525–3528 固定、多选、拖出去、提示，3529 截图。第二轮改了的行为、第三轮撤回的都并在这些条里（编号没加）。

### 范围标签（R249）（3470–3479）

3470. 没动过设置（或刚从 0.6.0 升级）打开剪贴板 → 和 0.6.0 一样：搜索框右边是空的；Tab 打开的筛选里有「收藏」、各个收藏夹、「片段」，选了以后搜索框里出粉色标签；Shift+Tab 在全部 / 收藏 / 片段之间转；搜索框里 Ctrl+← Ctrl+→ 按词跳。
3471. 设置 › 剪贴板 第一组，「面板位置」下面有「搜索框右边显示收藏和收藏夹」，副标题「点一下切换，不用按 Tab 筛选」，默认关，行尾 ⓘ 有一段说明。打开它、再呼出面板 → 搜索框右边一排「全部 · 收藏 · 各个收藏夹 · 片段」，停着的那个是强调色的字 + 淡淡的粉底、半粗。
3472. 点「收藏」→ 列表换成收藏的，搜索框里**没有**粉色「收藏」标签，光标还在搜索框里，接着打字就能搜；新的那格粉底淡进来、旧的淡出去。鼠标停在别的标签上 → 不变样。
3473. Ctrl+→ / Ctrl+← / Shift+Tab → 标签前后换，到头绕回；搜索框里有两个词时 Ctrl+Shift+← 照旧是选中一个词；Home / End 跳到头尾。讲述人开着时用键盘换 → 念新标签的名字。
3474. 建七八个收藏夹 → 放不下的收进「更多 ▾」，点开是菜单、停着的那个打勾（再点一次它 → 勾还在）；把面板往窄拖 → 收藏夹一个个收进去，最窄时整组变成写着当前标签名字的「全部 ▾」；拖宽又出来。
3475. 右键任一标签 →「管理收藏夹…」→ 打开那张对话框，这时那一排标签变淡、点不动；在里面新建、改名、拖动换位置、删除 → 关掉后标签跟着变；删的正是停着的那个收藏夹 → 回到「全部」。
3476. 标签开着时按 Tab → 筛选里没有「收藏」、收藏夹、「片段」，只有类型、形态、来源和「管理收藏夹…」；这时按 Shift+Tab → 换到下一个标签，菜单收起。选一个类型 → 搜索框里照旧出那个类型的粉色标签。
3477. 停在一个空收藏夹 → 文件夹的符号 +「这个收藏夹还是空的」+ 一行怎么放进来。随便搜一串没有的字 → 「没有匹配的条目」，点「清除搜索和筛选」→ 回到「全部」。
3478. 设置里把「面板样式」换成卡片 → 这一行变灰（卡片样式的顶栏一直有这一排）；在列表和卡片之间来回换三遍、每次都呼出看一眼 → 标签各只有一排，没有重复，也没有报错。
3479. 打开它后导出设置 → 文件里有 `"clipboardListTabs": true`；和一台 Mac（或另一台 Windows）同步 → 那边也打开了。设置左上角搜「标签」「分组」→ 找得到这一行。导入一份没有这一项的旧设置文件 → 回到关。英文界面：Show favorites and collections next to search。

### 片段改成插件（R250）（3480–3487）

3480. 用着片段的 0.6.0 升级上来 → 片段照旧能用、键照旧；设置侧栏里没有「片段」这一页了，设置 › 插件「已添加」里第一个是它。
3481. 0.6.0 里关掉过片段的升级上来 → 设置 › 插件「记录与提醒」那一组第一行是「片段」、没有添加；侧栏最底下「已关闭」里也没有它。
3482. 全新安装，走完引导 → 片段没添加着：剪贴板面板里没有「片段」范围和「新建片段」，托盘、主界面、快捷键页、速查表里都没有它；引导第一屏里它在下面插件那一组、没勾。
3483. 接着在启动器里打「片段」或「snippet」→ 有一行「添加「片段」插件」，回车打开的是它的介绍页（没有直接添加）；点「添加」→ 换到它的设置页，托盘、主界面、面板里都出来了。
3484. 设置 › 插件 › 片段：顶上没有「启用」，页底「关于这个插件」写后台做什么、同步、「移除」。移除 → 回到插件页；再添加 → 原来的片段、关键词都在。
3485. 关掉剪贴板、留着片段 → 面板里只有片段，占位「搜索片段，Tab 筛选」；速查表那一组的名字是「片段」，里面没有收藏、范围、管理收藏夹。两个都关 → 剪贴板的键不开面板；设置 › 通用 › 同步 里那一类写「剪贴板关着、片段插件没添加，先不同步……」。
3486. 速查表（主界面底下或设置 › 快捷键）：关掉翻译 → 翻译那组不见了；片段没添加 → 没有「新建片段 Ctrl+N」和启动器组里的「sn」；都打开回来 → 都在。
3487. 两台 Windows 同步：这台移除片段 → 那台也移除；移除后在记事本里打一个片段的关键词 → 不展开；加回来 → 又能展开。

### 行的右边、元信息行、图片行（R251）（3488–3496）

3488. 刚复制的一条右边写「程序名 · 刚刚」，过几分钟再打开是「程序名 · 5 分钟前」；昨天的「昨天」，前几天的「3 天前」，满一个星期的「9月25日」，去年的带年份——和 0.6.0 一样（只有日期中间不再空格）。
3489. 选中它、原地展开 → 下面那行灰字是「代码 · 70 字 · 14:02 · 」接着程序的小图标和名字。在展开的那一块上点一下、双击、右键、按住拖 → 和点上面那一行一样：点一下不收起，双击粘贴，右键出菜单，能拖走；里面的按钮、色值照旧是它们自己的。
3490. 复制一个颜色（如 #3478F6）→ 左边是色块，右边「程序名 · 刚刚」；复制一段 JSON 选中 → 元信息行最右是「原文」，点了变「美化」，和名字之间隔得开、不叠在一起。
3491. 设置里关掉「列表里直接显示图片」→ 图片行左边是缩略图；打开 → 图占标题那一格、左边是程序图标。两种右边都是「程序名 · 多久前」。
3492. 「列表里直接显示图片」开着时用 ↓ 走到一张图上 → 图在原地平滑长大，变成棋盘格底上的整张，下面只有一行灰字，没有再画一张；走开又缩回去；面板的高度不跳。按住 ↓ 走过一串图片 → 不闪、跟得上手。
3493. 一条从已经卸载的程序（或同步来的另一台电脑上的程序）复制的文字 → 左边是类型的符号，右边「程序名 · 多久前」；展开后元信息行只写名字，名字前面不空一块。
3494. 给一条写上备注 → 右边只写备注。一句二十个字的话 → 选中后下面不再重复一遍正文；拉长到三十个字 → 展开后有正文（面板默认宽，和 0.6.0 一样）。复制一段每行都很长的代码、一段压成一行的 JSON → 展开后长行折着往下，看得到后半截，行号对着每行的开头。
3495. 卡片样式：色带右上角写「3 分钟前」，字号和 0.6.0 一样。讲述人走到一张卡 →「文本，标题，程序名，3 分钟前，已收藏」。英文界面：just now、3 minutes ago、Yesterday、Sep 25。
3496. 讲述人念一行 →「标题，程序名 · 3 分钟前」；鼠标停在行尾的带格式、片段标记上 → 出「带格式」「片段」。

### 空状态、圆角、选中（R252 R256）（3497–3500）

3497. 清空的测试档打开剪贴板 → 剪贴板的符号 +「还没有剪贴板历史」+ 一行说明，整块居中，和 0.6.0 一样（没有猫）；浅色、深色各看一次。
3498. 换到「收藏」（没有收藏时）→ 星；一个空收藏夹 → 文件夹；卡片样式里同一份。列表样式里只剩一条时删掉它 → 那一条淡出、空的样子淡进来；按 Ctrl+Z → 反过来；打字搜的时候是一下子换的。
3499. 搜一串没有的字 → 放大镜 +「清除搜索和筛选」。列表里选中的高亮、鼠标停着的底、勾中的底、「新建片段」的虚线框 → 圆角一样大，和启动器的高亮一样；鼠标划过几行 → 底是淡进淡出的。
3500. **选中留在哪**：搜一个字，往下选到第五条，Delete → 选中落在它下面那条，不回顶上；搜索框里还有字时按 Ctrl+Z → 那一条回来、选中它，搜索词还在。换到「收藏」，连按三次 Ctrl+D → 一条条取消收藏，选中一直往下挪。滚轮翻下去、右键一条删掉 → 列表不跳回选中的那条。按住 Ctrl 连点两下一行 → 只是勾上又去掉，不粘贴。

### 放大预览（R253）（3501–3508）

3501. 选中一段文字按 Ctrl+Y（或空格）→ 一张四周留一点边的卡：页眉是来源程序图标的颜色，写图标、程序名、「文本 · 70 字 · 14:02」；中间正文；底下「粘贴 · 复制 · 收藏」，最右「操作 Ctrl+K」。
3502. 开着时按 ↑↓ → 卡跟着换，内容淡入、页眉的颜色跟着变；按住空格不放 → 不会一下开一下关；Esc → 只收起它，面板还在。
3503. 颜色：一整块色，中间是 HEX；下面四行写法，点一行 → 右边的图标变绿勾一下又变回来，粘贴出来就是那种写法；剪贴板正被别的程序占着时点 → 说「没能复制」，不出绿勾。半透明的颜色 → 色块后面是棋盘格。
3504. 链接：上面头图、下面标题、站名和网址；没取过的扫一会儿光再出来。
3505. 图片：整张放在棋盘格上、四个角是小圆角，右上角一枚磨砂的「宽×高」；透明背景的 PNG 在列表展开、卡片、放大预览里棋盘格都是一格一格的，打开时不顿。很早存的、没记宽高的老图 → 一样清楚，不是一小块糊的。带识别文字的 → 图下面「识别到的文字」，能选中复制，长了自己滚。
3506. 文件：一个 → 大图标（或缩略图）+ 名字 + 路径；三个 → 缩略图排成格；十个以上 → 列表；复制 130 个 → 列到 120 个，最后「还有 10 个」。名字很长的 → 从中间截，看得见开头和扩展名，把面板拉宽多露出几个字；复制 `D:\` 这样的盘根 → 写的就是它。JSON：右边第三颗在「美化 / 原文」之间换，美化的键按字母排（和 Mac 上看到的一样）。
3507. 勾着三条时按 Ctrl+Y → 看的是选中的那条；点「粘贴」→ 只粘了这一条；点「收藏」→ 只收藏这一条，那颗按钮跟着变。两块缩放不同的屏上各开一次 → 大小合适、不模糊。卡片样式里看一张整屏截图 → 大卡在面板上面那块的正中，上下各留一点（12），不盖住那排卡。
3508. 开着它时搜一串没有的字 → 卡里写「没有可预览的条目」；清掉搜索 → 又跟着选中走。开着它按 Delete → 屏幕顶上出「已删除 1 条」带「撤销」，点了就回来。

### Ctrl+K、筛选、收藏夹菜单（R254）（3509–3514）

3509. 列表样式按 Ctrl+K → 搜索框的占位变成「搜索操作」、前面的放大镜换成命令符号；按 Tab 开筛选 →「筛选范围、收藏夹、类型、来源」+ 漏斗；关掉都换回来，**选中还在原来那条**（在菜单里打几个字再关也一样）。卡片样式里不换。
3510. 筛选里每一行右边写它是哪一种（「范围」「收藏夹 3」「类型」「来源 42」），来源那几行前面是程序图标；打「来源」→ 只剩来源的那些，分组之间的线还在。选「片段」再选一个收藏夹 → 搜索框里两枚粉色标签（范围在前），列表是这个收藏夹里的片段；标签上的字比后面打的字小（12 号）、上下居中，× 点得到、⌫ 从后往前去掉。
3511. Ctrl+K 菜单里的项比较多时 → 最底下露出半行，看得出还能往下（中间有分组线也是半行）；菜单后面有一圈阴影，启动器、翻译历史里的也和以前一样；鼠标移上去就选中那一行。进「移到收藏夹 ›」、再按 ← 退回来 → 淡着换，退回来停在进去的那一行、看得见它。菜单开着时再点一下底栏的「操作」→ 收起；多选时点「收藏夹…」再点一下 → 同样收起。
3512. **菜单开着时的按键**：按 Ctrl+K，过滤框空着按 Delete → 就是菜单里那行「删除」；打一个字再按 Delete、退格 → 只删字，后面的条目一条没少；按空格 → 打进一个空格，不弹放大预览；Shift+Enter → 粘贴为纯文本。打字搜出几条、按 Ctrl+K 再按 Ctrl+C → 复制那一条、菜单收起；在过滤框里选中几个字再 Ctrl+C → 拷的是那几个字。清空历史的确认卡 → 不会刚出来就自己收掉。中文输入法组着字按退格、Enter → 都归输入法。
3513. Ctrl+K 里「保留格式粘贴」的符号和带格式的行尾那个标记是同一个；「取消收藏」是带斜杠的星；「备注…」「新建收藏夹…」「移出收藏夹」各是各的符号，没有方框（Windows 10 上也看一遍）。启动器里搜一段复制过的文字 → 在那条结果上按 Ctrl+K，第一行前面是剪贴板的图标，不是一串字符。
3514. 按住 Ctrl、Shift 约 150 毫秒 → 底栏左边才换成提示，淡入；打大写字母、快速按 Ctrl+C → 不闪；松开 → 马上换回条数。勾上几条 → 换成多选那段字；条数从 12 变 11 → 那段字淡一下。

### 对话框（R255）（3515–3524）

3515. **先在 0.6.0 上试**：选中一条 → Ctrl+K「备注…」→ 打几个字按 Enter；看它除了存备注，有没有把这一条也粘出去、把面板收起来；再开一次按 Esc，看面板有没有一起收掉。把结果记下来（决定更新日志里写不写）。新版本上同样做 → Enter 只存备注，Esc 只关对话框，面板都还在。
3516. 对话框开着按 Ctrl+W → 先关对话框；再按一次 → 才收起面板。点对话框外面压暗的地方 → 关掉；讲述人走得到那一块，念「关闭对话框」。
3517. Ctrl+E 编辑一条三行的文字：没改时「保存」是灰的、Ctrl+Enter 没反应；改一个字保存，粘到记事本 → 还是三行。Ctrl+N 新建一个三行的片段，粘到记事本 → 三行。
3518. 一个带两个空的片段（`{input:称呼}`、`{input:日期}`）按 Enter → 标题「填写「称呼」」、右上角「1/2」；Enter 到下一个，Shift+Tab 回上一个、填过的字还在；最后一个按 Enter 才粘贴。
3519. 管理收藏夹：↑↓ 换选中；空着输入框按 Enter → 选中的那行就地变成改名框，打满 24 个字就打不进去、右边出「24/24」；改成已有的名字 → 下面一行红字；Esc → 只退出改名，对话框还在。
3520. 按住一行拖 → 那一行跟手，经过的行让开一格；松手滑到位；拖到列表外面松手也落得下来。标签开着时，关掉对话框 → 标签的顺序跟着变；同步的另一台也变。
3521. 右键一行 → 改名、上移、下移、删除（第一行的上移、最后一行的下移是灰的）；删除后按 Ctrl+Z（输入框里有字也一样）、点底栏的「撤销」→ 都回来，对话框里那张列表跟着变。建到第 8 个 → 列表露六行半，能滚。
3522. 清空普通历史 → 「清空 Enter」的键帽是实心红的，鼠标停上去、按下去字都还是红的；Enter 清掉、Esc 不清。
3523. 卡片样式里各开一次备注、编辑、管理收藏夹 → 从顶栏往上长，关掉立刻缩回去；新建收藏夹时名字重复 → 报错那一行出来，不抖。
3524. 深色、高对比度各看一遍：卡是磨砂的（高对比度时实色）、输入框拿到焦点时一圈强调色的光，按钮都是胶囊、按下去缩一点点；讲述人能念出标题、输入框和报错。

### 固定、多选、拖出去、提示（R256）（3525–3529）

3525. **固定**：点图钉（或 Ctrl+P）→ 点别的程序，面板还在；关掉再呼出、重新打开 Kitty → 还是固定着的；导出的设置文件里没有这一项。固定着、键盘在记事本里时按剪贴板的快捷键 → 不收起，键盘回到搜索框，按 Enter 粘进记事本；这时再按一次 → 收起。片段的快捷键同样。固定着删一条、两分钟不碰它 → 再按 Ctrl+Z 撤不回来。
3526. **多选粘贴、复制**：只勾一条、高亮停在另一条 → Enter 粘的是勾着的那条，底栏是多选的样子。勾两条带 `{input:称呼}` 的片段和一段普通文字 → 只问一遍，粘出来两条都填好了、各占一行。勾两条文件（有一个文件两条里都有）按 Ctrl+C → 说「已复制 N 个文件」，文件夹里粘出来没有重的，收起面板再打开，历史里多一条合起来的。勾一段文字和一张图按 Ctrl+C → 说「只复制了第 1 条」。Kitty 自己的设置窗在最前时呼出面板按 Enter（没有能粘的窗口）→ 写进剪贴板、说「已复制」。
3527. **拖出去、文件丢了**：拖一条带格式的文字到 Word → 格式还在；拖一条文件夹到桌面 → 整个文件夹过去；勾一段文字和一张图拖到邮件里 → 都到；跟着鼠标的是一张小卡（图标、标题，几条时有条数）。把一条文件指的那个文件删掉再粘贴 → 说「没能粘贴」「文件已被移走或删除」，面板没收；拖不动。一条里有同一个文件夹的三个文件：Ctrl+K「打开」→ 三个都开，「在资源管理器中显示」→ 一个窗口里三个都选中。
3528. **提示**：复制一条 → 底栏绿勾「已复制」约 1.6 秒；删三条 →「已删除 3 条 · 撤销 Ctrl+Z」停 5 秒，期间按 ↑↓ 不收掉；收藏、移到收藏夹、撤销 → 没有多余的提示（讲述人开着时会念）。复制一段超过 5 MB 的文字再打开面板 → 底栏橙色三角「上次以来 1 条没记录：超长文字」，停 5 秒。
3529. 跑一遍 `--ui-snapshots` → 新增 `clip-tabs`、`clip-tabs-group`，剪贴板别的图和 0.6.0 对比：行右边、空状态、字号、颜色应该一样；变了的是高亮的圆角、图片行展开、放大预览、对话框、菜单（第二轮又改了：展开的那块、放大预览的尺寸胶囊、对话框的按钮、菜单的行符号）。

## 5. 更新日志建议（0.7.0，主会话收进 `changelog.json`）

```json
{ "type": "feat", "scope": "剪贴板", "text": "设置 › 剪贴板 新加「搜索框右边显示收藏和收藏夹」（默认关）：打开后列表样式的搜索框右边多一排标签，全部、收藏、各个收藏夹、片段，点一下或 Ctrl+← Ctrl+→ 切换", "textEn": "New in Settings › Clipboard: “Show favorites and collections next to search” (off by default). Turn it on and the list style gets a row of tabs next to the search field — All, Favorites, each collection and Snippets; click one or press Ctrl+← Ctrl+→ to switch" },
{ "type": "ui", "scope": "插件", "text": "片段挪进了 设置 › 插件：升级上来照旧（开着的还开着，片段和设置都在）；新装默认不添加，在插件页或启动器里打「片段」就能添加", "textEn": "Snippets moved to Settings › Plugins. If you upgrade, nothing changes — your snippets and settings stay; on a new install it isn’t added — add it from the Plugins page or by typing “snippets” in the Launcher" },
{ "type": "ui", "scope": "剪贴板", "text": "放大预览（Ctrl+Y）重新排过：页眉是来源程序的颜色，底下能直接粘贴、复制；颜色是一整块色加四种写法，点一下就复制", "textEn": "The enlarged preview (Ctrl+Y) has a new layout: the header takes the source app’s color, and you can paste or copy right from the bottom. Colors show as a full swatch with four formats to click and copy" },
{ "type": "ui", "scope": "剪贴板", "text": "列表里直接显示的图片，选中时在原地放大成整张；管理收藏夹时拖着换位置，别的行会让开，右键还有上移、下移", "textEn": "Images shown in the list now grow in place to the full picture when selected; in Manage Collections, rows move aside as you drag, and the right-click menu has Move Up and Move Down" },
{ "type": "fix", "scope": "剪贴板", "text": "在面板里编辑过的多行文字、新建的多行片段，粘到别的程序里断行不对", "textEn": "Multi-line text edited in the panel, and new multi-line snippets, lost their line breaks when pasted into other apps" },
{ "type": "fix", "scope": "剪贴板", "text": "Ctrl+K 菜单开着时，按 Delete 不再删掉后面的条目、按空格不再弹出放大预览；搜索框里有字时，Ctrl+Z 也能撤回刚删的那条", "textEn": "With the Ctrl+K menu open, Delete no longer removes the item behind it and Space no longer opens the preview. Ctrl+Z now brings back what you just deleted even when there’s text in the search field" },
{ "type": "fix", "scope": "剪贴板", "text": "几条片段一起粘贴、复制时，占位符会展开、要填的空只问一遍；依次粘贴的几段文字各占一行，不再连在一起", "textEn": "Pasting or copying several snippets at once now fills in their placeholders, asking for each blank only once; when items are pasted one after another, each text gets its own line" },
{ "type": "ui", "scope": "剪贴板", "text": "固定剪贴板面板会记住，下次打开还是固定的；固定着时再按快捷键，键盘回到面板，不会把它收起来", "textEn": "Pinning the clipboard panel is remembered the next time you open it. While it’s pinned, the shortcut puts the keyboard back in the panel instead of closing it" }
```

手测 3515 在 0.6.0 上确认真有那个毛病才加这一条：

```json
{ "type": "fix", "scope": "剪贴板", "text": "在备注、编辑这些对话框里按 Enter 或 Esc，不会再顺带把那一条粘出去、把面板收起来", "textEn": "Pressing Enter or Esc in the note and edit dialogs no longer also pastes the item or closes the panel" }
```

mac 第 87、90、91、92 条（行右边只写时间、猫、颜色、字号）撤回了，不写：和 0.6.0 比没有变化。

## 6. `MAC-DIFF.md` 要改的

行号按 `d20f762e` 的那一份。

**删掉**（照 mac 改掉了）：
- 第 177 行「**列表高亮的圆角**：启动器改成了 10……核验时定一个；」这半条（下一行 `Theme.ServiceBadge` 那半条留着，自己成一条）。
- 第 316 行「**片段的入口**：启动器另有内置动作「片段」。速查表不跟功能开关换组名、不藏行……」整条：内置动作「片段」mac 也有，速查表现在跟着开关走。
- 第 318 行「**全局「片段」再按收起**：Windows 面板开着、停在片段就收起……固定着的面板在别的程序里按也收起。」整条：现在同 mac，键盘在面板里才收起，不在就把键盘拿回来（复查 11）。

**改**：
- 第 79 行「插件」那条：开头的「便签、提醒、状态屏（2026-12-11 用户拍板照 mac 改成插件……）」前面加上「片段（2026-12-22 照 mac 0.12.0 改成插件，PLAN-v48，同样的规矩）、」。
- 第 116 行、第 314 行里的「设置 › 片段」改成「设置 › 插件 › 片段」；第 314 行后一行「快捷键 › 那一行等第 9 批 G5」如果已经做了就删掉。
- 第 460 行「Ctrl+K 菜单的阴影」：改成「Ctrl+K 菜单、对话框的阴影」（同一个 `FloatingShadow`）。
- 第 461 行「卡片和高亮的圆角 8 / 4（mac 10 / 6……）」：改成「卡片、对话框的圆角 8（mac 10：DWM 的窗口圆角只有 8，里面按同心规则缩，PLAN-v7 §1），列表高亮 10 同 mac」；前半句「字号照 PLAN-v7 §2.1 换算（mac 13 → 14、11 → 12……）」不动。

**加上**（「剪贴板（PLAN-v39、PLAN-v40）」那一节后面，新的长期例外）：
- **放大预览**（PLAN-v48）：一个文件是 256 的系统缩略图 + 名字 + 路径（mac 是系统的 Quick Look，能翻页、播放；Windows 没有能放进窗口的对应控件）；第 4 种颜色写法是 CSS 的 `rgba()`（mac 是 SwiftUI 的 `Color(…)`，PLAN-v9-clipboard D6 已定）。
- **换样子的动效**（PLAN-v48）：底栏左边换样子只淡入、不模糊（mac `blurReplace`）；换选中时旧的透镜、菜单里进出子列表时旧的那一级当场换掉，只有新的淡进来（mac 旧的先淡出）；卡片样式里对话框变高变矮一步到位（窗口跟着改大小，逐帧会抖）。
- **输入框的焦点光**（PLAN-v48）：几层细圈叠出来的近似（mac 是 2 点的模糊）；颜色的 HEX 用 Segoe UI（mac 是 SF Rounded，不能用）。
- **右键勾着的行**（PLAN-v48）：勾着几条时，右键其中一条，菜单管全部勾着的（mac 只管点中的那条）。资源管理器的多选就是这样，照 `AGENTS.md`「和 Windows 的习惯冲突时按 Windows」；右键没勾的那条照旧只管它自己。

第 33 行（演示舞台，settings 块）、第 171 行（从小放大，calm 块）不归我，没动。

## 7. 细节核对表

规格 `reference/mac-0.12/a1-clipboard.md` 里每一条 → 代码在哪。`KittyTools/Clipboard/` 省掉，`Core/` = `KittyTools.Core/`，`Tests/` = `KittyTools.Tests/`，别的从 `KittyTools/` 起。
状态：已做（这一版做的）/ 补（原来漏的、这次补上）/ 已有 / 跟着撤（mac 撤回了，回到 0.6.0 的样子）/ 换做法 / 归别的块 / 不跟。
标题里写着「mac 撤回了」的三张表，mac 那一列是 `9405a9fe` 的，不是规格里的。

### 范围标签（日志 14；`ca632af1` `3c77e725`，`Clipboard/ClipTabs.swift`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 1 | 开关 `clipboardListTabs`，默认关，跟着导出、导入、同步 | `App/Settings.Clip.cs:12`；`Storage/ArchiveService.cs:607` `Storage/ArchiveService.cs:858`；`Storage/SettingsSyncFields.cs:140` `Core/Sync/SettingsSyncMap.cs:157` | 已做 |
| 2 | 每次呼出前按设置读一次 | `ClipboardPanel.xaml.cs:287` `ClipboardPanel.Tabs.cs:65` | 已做 |
| 3 | 关着一个字不变：粉色标签、Tab 筛选里的范围和收藏夹、⇧Tab 三个范围、⌘← ⌘→ 挪光标 | 都看同一个 `ClipboardPanel.Tabs.cs:40`：`ClipboardPanel.xaml.cs:3622` `ClipboardPanel.xaml.cs:3003` `ClipboardPanel.xaml.cs:2185` `ClipboardPanel.xaml.cs:1743` | 已做 |
| 4 | 设置第一组，面板位置下面、「选中时原地展开预览」上面；卡片样式时变灰 | `Settings/SettingsWindow.cs:2674` `Settings/SettingsWindow.ClipTabs.cs:10` | 已做 |
| 5 | 行名、副标题、ⓘ、英文 | `Settings/SettingsWindow.ClipTabs.cs:13`；`Core/L10n/L10nTable.Mac.cs:3442` `Core/L10n/L10nTable.Clip.cs:29`（ⓘ 里的键换成 Windows 的） | 已做 |
| 6 | 搜索词中英两份，登记在外面（不在「高级…」） | `Core/SettingsIndex.cs:460` `Core/L10n/L10nTable.Mac.cs:287` | 已做 |
| 7 | 标签：全部 · 收藏 · 各个收藏夹（拖动顺序）· 片段；片段没添加时没有它，只剩片段时一个都不摆 | `Core/ClipShelfLayout.cs:170` `ClipboardPanel.Tabs.cs:74` | 已有（PLAN-v39） |
| 8 | 停在哪个：筛着的收藏夹，否则范围；收藏夹被删了回到「全部」 | `Core/ClipShelfLayout.cs:188`；`ClipboardPanel.xaml.cs:495` | 补 |
| 9 | 点一个：先关菜单；范围 = 清掉收藏夹筛选换范围，收藏夹 = 「全部」范围里按它筛（范围和收藏夹是两件事） | `ClipboardPanel.Tabs.cs:234` `Core/ClipShelfLayout.cs:10` | 补（复查 19、71：原来挂在「收藏」范围上） |
| 10 | 一个标签：高 26、左右 11、图标 12、间距 5、字 13、名字最宽 120 | `ClipboardPanel.Tabs.cs:128` `ClipboardPanel.Tabs.cs:135` `ClipboardPanel.Tabs.cs:175` | 已有 |
| 11 | 停着的：semibold、`brandInk`、`brand` 0.14 的胶囊底；悬停、按下不变样 | `ClipboardPanel.Tabs.cs:134` `ClipboardPanel.Tabs.cs:165` `ClipboardPanel.Tabs.cs:205` | 已有 |
| 12 | 标签之间 2、整组外面 3、胶囊底 `inputFill` | `Core/ClipShelfLayout.cs:101` `ClipboardPanel.Tabs.cs:51` `ClipboardPanel.Tabs.cs:102` | 已有 |
| 13 | 换标签时底色 `snap`，旧的淡出、新的淡进；减弱动态效果时不动 | `ClipboardPanel.Tabs.cs:161` | 已做（复查 35） |
| 14 | 符号 tray.full / star / folder / text.badge.star | `ClipboardPanel.Tabs.cs:224`：「全部」是剪贴板 | 换做法（没有托盘字形） |
| 15 | 放不下：不到 260 从后往前收收藏夹，再不够整组收成当前标签的名字 | `Core/ClipShelfLayout.cs:109` `ClipboardPanel.Tabs.cs:305` | 已有 |
| 16 | 列表那一次的可用宽 = 搜索线 − 36 − 32 | `Core/ClipShelfLayout.cs:145` `ClipboardPanel.Tabs.cs:283` | 已做 |
| 17 | 「更多 ▾」：左右 9、高 26、最宽 140，停着的在里面时粉底；菜单里停着的打勾，再点一次勾还在 | `ClipboardPanel.Tabs.cs:340` `ClipboardPanel.Tabs.cs:352` `ClipboardPanel.Tabs.cs:363` | 已有；再点一次的勾是补的（复查 74） |
| 18 | 右键一个标签 →「管理收藏夹…」；这一排不放「+」、不放数字角标 | `ClipboardPanel.Tabs.cs:145` | 已做 |
| 19 | 对话框开着时点不动、变淡 | `ClipboardPanel.Tabs.cs:117` `ClipboardPanel.xaml.cs:3789` | 已做 |
| 20 | 读屏：整组叫「范围」、停着的「已选中」；键盘换时说出新标签，点的不说 | `ClipboardPanel.Tabs.cs:55` `ClipboardPanel.Tabs.cs:142` `ClipboardPanel.Tabs.cs:253` | 已做 |
| 21 | 摆着时：搜索框里不出范围、收藏夹的粉色标签，类型 / 形态、来源照出 | `ClipboardPanel.xaml.cs:3583` `ClipboardPanel.xaml.cs:3622` | 已做 |
| 22 | 摆着时：Tab 筛选不列收藏、收藏夹、片段；「管理收藏夹…」照列 | `ClipboardPanel.xaml.cs:3003` `ClipboardPanel.xaml.cs:3070` | 已做 |
| 23 | ⇧Tab、⌘← ⌘→ 换标签，到头绕回，少于两个不动；菜单开着时 ⇧Tab 也换 | `ClipboardPanel.Tabs.cs:260` `Core/ClipShelfLayout.cs:192` `ClipboardPanel.xaml.cs:2133` | 已做（Ctrl+← Ctrl+→） |
| 24 | 列表样式里别的键一个不变 | 隧道阶段只接换标签的这几个（另有 Ctrl+Z，见「行为」那张表）：`ClipboardPanel.xaml.cs:1743` | 已做 |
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
| 32 | 主界面里在「剪贴板与启动器」那一节、挨着剪贴板；剪贴板关着时节名是「片段与启动器」，不挪进「插件」（mac 主界面的重做撤回了：`2398d754`） | `Core/ActionSections.cs:18` `Shell/HomeTiles.cs:63` | 已做 |
| 33 | 一节算功能还是插件看原本打头的那一项（`sectionLead`） | `Core/ActionSections.cs:69`；单测 `Tests/PlanV48Tests.cs:132` | 已做（合并时要留，见 §3「并的时候」第 5 条） |
| 34 | 一句话、三条能做什么、怎么用、后台 | `Shell/Feature.cs:142` `Core/PluginCatalog.cs:49` `Core/PluginCatalog.cs:97` `Core/PluginCatalog.cs:112` | 已做 |
| 35 | 授权：打关键词展开要辅助功能 | — | 不跟：Windows 不要授权 |
| # | 添加状态跟着同步 | `Core/PluginCatalog.cs:130` `Core/Sync/SettingsSyncMap.cs:297` | 已做 |
| 36 | 启动器打「片段」「snippet」这些词出「添加「片段」插件」，↩ 只打开介绍页 | `Shell/Feature.cs:100` `Core/KeepAwakePlan.cs:484` | 已做 |
| 37 | 设置页没有顶上的「启用」，页底「关于这个插件」 | `Settings/SettingsWindow.Snippets.cs:30`（插件只出「快捷键 ›」） `Settings/SettingsWindow.Snippets.cs:177` | 已做 |
| 38 | 演示舞台删掉（`57c840bc`） | — | 归 settings |
| 39 | 没添加：面板里没有片段的范围、⌘N、「＋ 新建片段」、存为 / 移出片段、关键词… | `ClipboardPanel.xaml.cs:283` `ClipboardPanel.xaml.cs:258` `ClipboardPanel.xaml.cs:3203` | 已有 |
| 40 | 没添加：菜单栏、主界面、启动器、快捷键页没有它，全局键不注册 | `Shell/Feature.cs:205` `Shell/TrayMenu.cs:464` `Launcher/LauncherActions.cs:104` `Launcher/LauncherModel.cs:445` | 已有 |
| 41 | 没添加：打关键词不展开、不听键盘 | `SnippetTyping.cs:38` | 已有 |
| 42 | 速查表只列开着的功能；剪贴板、片段哪个开着那一组都在 | `Settings/ShortcutsSheet.cs:429` `Settings/ShortcutsSheet.cs:487` | 已做 |
| 43 | 只剩片段：组名、图标换成片段的，收藏 / 范围 / 管理收藏夹去掉，Tab、⌘, 两行换说法 | `Settings/ShortcutsSheet.cs:444` | 已做 |
| 44 | 片段没添加：去掉 ⌘N、`sn` | `Settings/ShortcutsSheet.cs:478` `Settings/ShortcutsSheet.cs:524` | 已做 |
| 45 | 剪贴板关着、片段添加着：面板里只剩片段 | `Shell/ShellRuntime.cs:217` `ClipboardPanel.xaml.cs:201` | 已有 |
| 46 | 两个都不在：不开面板；同步那一类写「剪贴板关着、片段插件没添加，先不同步…」 | `Shell/OverlayWindow.cs:827` `Settings/SettingsWindow.cs:2262` `Storage/SyncFolder.cs:643` | 已做 |
| 47 | 引导第一屏：功能一组、插件一组，片段在插件那一组、没勾（mac 改成两屏的那版撤回了：`2398d754`） | `Settings/SettingsWindow.Onboarding.cs:311` `Settings/SettingsWindow.Onboarding.cs:323` | 已有（跟着 `IsPlugin` 挪过去的） |
| 48 | 单测：新装只写五个功能、侧栏的组、剪贴板关着时打头的还是剪贴板 | `Tests/PlanV48Tests.cs:143` `Tests/PlanV48Tests.cs:132` `Tests/SettingsSidebarTests.cs:66` | 已做 |

### 行右边和元信息行（日志 87，mac 撤回了：`83b13a1f`）

| # | mac（`9405a9fe`） | Windows | 状态 |
|---|---|---|---|
| 49 | 有备注写备注，没有就写「来源 · 多久前」（没有来源只写多久前），三级色、最宽 220 | `ClipRowView.cs:134` `ClipRowView.cs:486` `ClipRowView.cs:137` | 跟着撤（0.6.0 的样子） |
| 50 | 多久前用系统的相对时间（31秒钟前、3分钟前、昨天、上周） | `ClipRowView.cs:492`：刚刚、3 分钟前、2 小时前、昨天、3 天前，满一周写日期 | 跟着撤（0.6.0 的写法）；日期中间不空格是补的（复查 54） |
| 51 | 读屏念同一句 | `ClipRowView.cs:185` | 已有 |
| 52 | 「标题已经显示全」：右边总按 220 算，标题列最窄 352 | `Core/ClipLens.cs:56` `ClipRowView.cs:452`；单测 `Tests/ClipboardAlignTests.cs:69` | 跟着撤 |
| 53 | 元信息行：类型 · 字数 / 尺寸 / 个数 · 精确时间 · 16 的来源图标 + 名字 | `ClipLensView.cs:523` `ClipLensView.cs:575` | 跟着撤 |
| 54 | 图标取不到（程序删了、别的电脑来的）：行首是类型的符号，元信息行只写名字 | `ClipIcons.cs:33` `ClipLensView.cs:555` | 换做法（§2 第 7 条：不在界面线程查文件） |
| 55 | 精确时间（今天 14:02，更早 9月25日 14:02，跨年带年份） | `ClipLensView.cs:632` | 已有 |
| 56 | 卡片右上角「多久前」 | `ClipCardView.cs:102` | 跟着撤 |
| 57 | 放大预览页眉写来源名字（认不出「未知来源」）+ 精确时间 | `ClipQuickLook.cs:247` `ClipQuickLook.cs:297` | 已做 |

### 空状态（日志 90 的猫，mac 撤回了：`83b13a1f`；`ClipEmptyState`）

| # | mac（`9405a9fe`） | Windows | 状态 |
|---|---|---|---|
| 58 | 空收藏夹 / 没有收藏 / 没有历史：文件夹 / 星 / 剪贴板的符号 + 标题 + 说明 | `ClipboardPanel.xaml.cs:1454` `ClipboardPanel.xaml.cs:1475` `ClipboardPanel.xaml.cs:1476`（⌘K、⌘D 换成 Ctrl+K、Ctrl+D） | 跟着撤（0.6.0 的样子） |
| 59 | 搜不到：放大镜 +「清除搜索和筛选」 | `ClipboardPanel.xaml.cs:1458` `ClipboardPanel.xaml.cs:1461` | 已有 |
| 60 | 卡片样式同一份 | `ClipboardPanel.xaml.cs:1410`（两种样式同一个 `EmptyHost`） | 已有 |

### 字号和颜色（日志 91 92 的六档字号、六种颜色，mac 撤回了：`fde79931`）

0.6.0 就有的字用 0.6.0 的字号，这一版新写的照 mac 同一处加 1（20 起和等宽的不加）。

| # | mac（`9405a9fe`） | Windows | 状态 |
|---|---|---|---|
| 61 | 底栏、顶栏的字和动词 11 | 12：`Shell/Ui/PanelFooter.cs:53` `Shell/Ui/PanelFooter.cs:240` | 已有 |
| 62 | 一行：标题 13，代码 / JSON 等宽 12；右边 11；收藏夹胶囊 10 medium；分组标题 11 semibold | 14、13，12，11，11：`ClipRowView.cs:412` `ClipRowView.cs:135` `ClipRowView.cs:155` `ClipRowView.cs:740` | 跟着撤（等宽的 13 是 0.6.0 原来的，比 mac 大 1） |
| 63 | 透镜：正文 13、代码等宽 12、行号 11、HEX 22、四种写法等宽 11、文件名 11、「+N」12 medium | 14、12、11、22、11、11、12：`ClipLensView.cs:116` `ClipLensView.cs:111` `ClipLensView.cs:266` `ClipLensView.cs:439` `ClipLensView.cs:455` | 跟着撤 |
| 64 | 链接卡：标题 15（卡片上 13）、站名 12、网址等宽 11 | 15（14）、12、11（卡片上 12）：`ClipLensView.cs:740` `ClipLensView.cs:761` `ClipLensView.cs:772` | 跟着撤 |
| 65 | 卡片：类型 15 semibold、时间 11、正文 13、HEX 20、文件名 12、底行 11 | 16、12、14、20、12、12：`ClipCardView.cs:95` `ClipCardView.cs:103` `ClipCardView.cs:425` `ClipCardView.cs:533` | 跟着撤 |
| 66 | 放大预览：页眉 13 semibold、右边 11，HEX 22，尺寸 11 medium，「识别到的文字」11 semibold，页脚的胶囊 12 medium | 13、12，22，11，12，12：`ClipQuickLook.cs:248` `ClipQuickLook.cs:461` `ClipQuickLook.cs:570` `ClipQuickLook.cs:584` `ClipQuickLook.cs:784` | 跟着撤 |
| 67 | 搜索框：粉色标签 12 medium，卡片样式的搜索框 15 | 同：`Shell/Ui/SearchLine.cs:195` `Shell/Ui/SearchLine.cs:168` | 跟着撤；medium 是补的（原来 semibold） |
| 68 | ⌘K：一行 13、说明和键位 11、搜不到 12、顶上「‹ 标题」12 semibold | 13、12、12、12：`ClipPalette.cs:653` `ClipPalette.cs:670` `ClipPalette.cs:483` `ClipPalette.cs:559` | 跟着撤 |
| 69 | 对话框：标题 13 semibold、提示和报错 11、输入框 14（就地改名 13）；管理收藏夹的名字 13、条数 11、「还没有收藏夹…」12 | 13、11、14，13、11、12：`ClipDialogs.cs:681` `ClipDialogs.cs:689` `ClipDialogs.cs:633` `ClipGroupList.cs:286` `ClipGroupList.cs:289` `ClipGroupList.cs:64` | 跟着撤 |
| 70 | 片段和剪贴板同一个蓝 | `Settings/SettingsWindow.cs:6149` `Settings/SettingsWindow.cs:6200` | 跟着撤（`Theme.Family.For` 归主会话，`ff67c6a4`） |
| 71 | 链接没有头图：网址的青 0.45 → 搜索的靛 0.25；取到网站图标两头换成它的主色 | `ClipLensView.cs:699` `ClipLensView.cs:877` | 跟着撤（两种颜色在 `ff67c6a4`） |
| 72 | ⌘K「保留格式粘贴」的符号 = 行尾「带格式」的标记 | `ClipboardPanel.xaml.cs:3102` `ClipRowView.cs:161` | 已做 |
| 73 | 日志 | — | 归 log |

### 一行（规格 6.1，`ClipRowView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 74 | 高 40、左右 10、隔 10，标题和右侧之间另空 8 | `Core/ClipLens.cs:9` `Core/ClipLens.cs:46` `Core/ClipLens.cs:48` `ClipRowView.cs:100` | 已有 |
| 75 | 高亮、悬停底、勾中底圆角 10 | `Core/ClipListLayout.cs:25` `ClipRowView.cs:65` `ClipListView.cs:66` | 补（旧账，原来 4） |
| 76 | 悬停的底 0.10 秒淡进淡出（行和卡片） | `ClipRowView.cs:198` `ClipCardView.cs:242` | 补（复查 53） |
| 77 | 多选的勾选圈 15，勾中的行强调色 0.14 | `ClipRowView.cs:78` `ClipRowView.cs:249` | 已有 |
| 78 | 图标块 24、圆角 0.225；色块 → 缩略图 → 来源图标（角标 11、偏出去 2）→ 网站图标 → 类型符号 | `ClipRowView.cs:546` `ClipRowView.cs:635` `ClipRowView.cs:643` | 已有；中性底、网站图标是补的（原来是家族色的底） |
| 79 | 标题一行、放不下从末尾截，代码 / JSON 等宽 | `ClipRowView.cs:412` | 已有 |
| 80 | 收藏夹胶囊：medium、高 16、左右 6、`controlFill`；按着收藏夹筛时不出 | `ClipRowView.cs:145` `ClipRowView.cs:153` | 已有；颜色和高是补的（原来二级色、高 18；复查 51） |
| 81 | 带格式（三级色）、片段（二级色）悬停有字，★ 11 系统黄 | `ClipRowView.cs:161` `ClipRowView.cs:166` `ClipRowView.cs:171` | 补（悬停的字；片段那个原来是三级色） |
| 82 | 数字键帽：按住才出、前 9 行、多选时不出 | `ClipRowView.cs:234` | 已有；淡入和错开归 calm |
| 83 | 图片行：高 64、图 48 高、宽是高的 0.75–5 倍、从顶上裁 | `Core/ClipLens.cs:19` `Core/ClipLens.cs:31` `ClipRowView.cs:339` | 已有 |
| 84 | 图片行选中：原地长到 108 高、宽 60–360、棋盘格底、整张放进去，行高 116 | `Core/ClipLens.cs:40` `ClipRowView.cs:266` `ClipRowView.cs:292` `ClipListView.cs:548` `Core/PanelMetrics.cs:38` | 补 |
| 85 | 「宽×高」展开后藏掉，靠图里的字搜到的照旧留着 | `ClipRowView.cs:105` `ClipRowView.cs:314` | 补 |
| 86 | 「标题已经显示全」：不超过 400 字节、各标记另减 34 / 26 / 26 | `Core/ClipLens.cs:118` `Core/ClipLens.cs:111` | 已有 |
| 87 | 棋盘格：底 0.04、隔一格加 0.08，行首图标 4 一格、别处 8 | `ClipRowView.cs:691` | 补（一行一条渐变，换画法） |
| 88 | 列表的高亮、吸顶标题、滚到看得见 | `ClipListView.cs:657` `ClipListView.cs:673` `ClipListView.cs:312` | 已有 |
| 89 | 分组标题的日期「9月25日」（跨年带年份），中间不空格 | `ClipRowView.cs:535` | 补（复查 54） |
| 90 | 几个文件的标题用「、」/「, 」连；盘根写整条路径 | `ClipRowView.cs:381` `ClipRowView.cs:375` | 补（复查 48、E2） |
| 91 | 新条目、删除、撤销、移动、置顶：别的行滑过去；打字、换筛选整张换 | `ClipboardPanel.xaml.cs:560` | 补（复查 28） |

### 透镜（规格 6.2，`LensView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 92 | 正文左 44、右 10；元信息行 22、下面 8；面板给透镜预留 158 | `ClipLensView.cs:29` `Core/ClipLens.cs:11` `Core/ClipLens.cs:13` `Core/ClipLens.cs:43` | 已有 |
| 93 | 正文高：图片 108（图片行 0）、文件 76、颜色 72、代码 128、链接 90、文字 0 / 36 / 90 | `Core/ClipLens.cs:59` | 已有；图片行 0 是补的 |
| 94 | 长文字、代码下边缘淡 12，别的不淡 | `ClipLensView.cs:31` `ClipLensView.cs:43` | 已有 |
| 95 | 代码：行号 11 等宽三级色、隔 10、最多 10 行、每行 300 字、从命中的上一行开始；长行折着往下看，行号对着它的第一行 | `ClipLensView.cs:99` `ClipLensView.cs:101` `ClipLensView.cs:99` | 已有；折行是补的（复查 24） |
| 96 | 颜色：120 × 72 + HEX 22；四种写法 2 × 2、隔 8、最宽 440、高 32、左右 10 | `ClipLensView.cs:246` `ClipLensView.cs:244` `ClipLensView.cs:274` `ClipLensView.cs:299`；放不下从中间截 `Shell/Ui/MiddleTrim.cs:16` | 已有；中间截是补的（复查 49） |
| 97 | 点一个拷贝：符号换绿勾 1.2 秒，底栏不提示；没写进剪贴板时说「没能复制」、不打勾 | `ClipLensView.cs:328` | 补（原来 1.5 秒、底栏也说一句；复查 73） |
| 98 | 文件：最多 6 个、缩略图 48、一格 72、隔 12、多的「+N」 | `ClipLensView.cs:426` `ClipLensView.cs:429` | 已有；名字从中间截是补的（复查 49） |
| 99 | 链接：160 × 90 的图、44 的网站图标、标题最多两行、取的时候扫一道光 1.3 秒 | `ClipLensView.cs:706` `ClipLensView.cs:722` `ClipLensView.cs:835` | 扫光是补的（原来整块淡白来回淡），别的已有 |
| 100 | 元信息行二级色；JSON 右边「原文 / 美化」`brandInk`、悬停有说明 | `ClipLensView.cs:523` `ClipLensView.cs:583` `ClipLensView.cs:591` | 已有；悬停那句是补的（复查 56） |
| 101 | JSON 美化后对象的键排好序：不分大小写、数字按大小、同字母小写在前 | `Core/ClipPreviewRules.cs:58` `Core/ClipPreviewRules.cs:66`；单测 `Tests/PlanV48Tests.cs:164` | 补（复查 46） |
| 102 | 展开的整块和行头是一条：点、双击、右键、拖，按着时一起变暗 | `ClipListView.cs:377` `ClipListView.cs:601` | 补（复查 4：原来展开的那块点了没反应） |
| 103 | 换了选中，透镜从下面升 4；按住连发时不动 | `ClipListView.cs:275` | 补（复查 52：原来从上面落）；旧透镜淡出没做，§6 |

### 底栏（规格 6.3，`ClipBar`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 104 | 字二级色、动词主文字色，动词和键帽隔 6、一组和一组隔 12 | `Shell/Ui/PanelFooter.cs:211` `Shell/Ui/PanelFooter.cs:228` | 归底子（不改） |
| 105 | 条数「12 条」「3 / 12 条」，变了时淡进来；暂停记录时前面「⏸ 已暂停记录 ·」（符号是图标） | `ClipboardPanel.xaml.cs:803` `Shell/Ui/PanelFooter.cs:156` `ClipboardPanel.xaml.cs:853` | 已有；淡和暂停符号是补的（复查 41） |
| 106 | 按住 ⌥「粘贴为纯文本」、按住 ⌘「仅复制 · ⌘1–9 直接粘贴」，都满 150 毫秒才换 | `ClipboardPanel.xaml.cs:820` `ClipboardPanel.xaml.cs:825` `ClipboardPanel.xaml.cs:1817` | 已有（键是 Shift、Ctrl）；Shift 的 150 毫秒是补的（复查 18） |
| 107 | 勾着（一条也算）「已选 N 条」+ 粘贴、收藏、收藏夹…、删除（危险色）、取消 | `ClipboardPanel.xaml.cs:768` `ClipboardPanel.xaml.cs:784` | 已有；只勾一条也算是补的（复查 7） |
| 108 | 几种之间模糊着换，同一种里只换数字时只淡 | `ClipboardPanel.xaml.cs:868` | 补，换做法（只淡、不模糊，数字直接换；§2 第 18 条） |
| 109 | 右边 粘贴 ↩ ｜ 操作 ⌘K ｜ 竖线 ｜ 齿轮 ｜ 图钉（固定着实心、`brandInk`）；读屏名「剪贴板设置」「固定面板 / 取消固定」 | `ClipboardPanel.xaml.cs:842` `ClipboardPanel.xaml.cs:923` `ClipboardPanel.xaml.cs:929` | 已有；图钉的样子和读屏名是补的（复查 38、39） |
| 110 | 对话框开着时动词、齿轮、图钉点不动、变淡 | `Shell/Ui/PanelFooter.cs:169` `ClipboardPanel.xaml.cs:3784` | 已有 |
| 111 | 菜单开着时再点「操作」「收藏夹…」是收起 | `ClipboardPanel.xaml.cs:2886` | 补（原来又打开一遍） |
| 112 | 就地提示停 1.6 秒，能撤销的 5 秒；换选中不收 | `Shell/Ui/PanelFooter.cs:22` `Shell/Ui/PanelFooter.cs:23` | 补（复查 15、16：原来一律 5 秒、一换选中就收） |
| 113 | 「已删除 N 条 · 撤销 ⌘Z」，⌘Z 是键帽；对勾的底是系统绿 | `Shell/Ui/BarNotice.cs:82` `Shell/Ui/BarNotice.cs:43` | 补（复查 32、63）；勾「弹一下」合并后用 calm 的方法挂 |
| 114 | 放大预览开着时底栏被盖住：提示走刘海岛 | `ClipboardPanel.xaml.cs:2541` `ClipboardPanel.xaml.cs:2556` | 补（复查 17） |

### 卡片样式（规格 6.4，`ClipShelfView` `ClipCard`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 115 | 顶栏高 52、左右 20；搜索框 260–440（最窄 160）；「更多」占 70；中间那组两边各留 16 | `Core/ClipShelfLayout.cs:22` `Core/ClipShelfLayout.cs:91` `Core/ClipShelfLayout.cs:99` `Core/ClipShelfLayout.cs:97` `ClipboardPanel.Cards.cs:276` | 已有 |
| 116 | 搜索框：胶囊高 32、左右 12、隔 8、放大镜 14、字 15 | `Shell/Ui/SearchLine.cs:158` `Shell/Ui/SearchLine.cs:165` `Shell/Ui/SearchLine.cs:168` | 已有；标签之间的 8 是补的（原来 6） |
| 117 | 菜单从顶栏往下落（52 − 6），⌘K 菜单右边对着键帽 | `ClipboardPanel.Cards.cs:315` `ClipboardPanel.Cards.cs:336` | 已有 |
| 118 | 筛选标签高 22、左 10、× 前 6 后 8（× 8 号 bold）、底 0.12，⌫ 待删 0.30 | `Shell/Ui/SearchLine.cs:179` `Shell/Ui/SearchLine.cs:204` `ClipboardPanel.xaml.cs:3658` | 已有；字重（原来 semibold）和 × 是补的（复查 59） |
| 119 | 左右 18、隔 12、一张占 248；置顶后面 16 宽的竖线；上下各 9 | `Core/ClipShelfLayout.cs:29` `Core/ClipShelfLayout.cs:30` `Core/ClipShelfLayout.cs:32` `Core/ClipShelfLayout.cs:24` | 已有 |
| 120 | 卡 236 × 248，色带 54：类型 15 semibold、时间 11 0.85、★ 12、来源图标 40 带阴影；没有来源是灰底 | `ClipCardView.cs:94` `ClipCardView.cs:102` `ClipCardView.cs:116` `ClipCardView.cs:369` | 已有 |
| 121 | 色带的颜色：图标主色压低饱和度，白字不够 4.5 : 1 压暗 | `ClipCardView.cs:351` `Core/ClipPreviewRules.cs:265` | 补（取色照 mac，§2 第 13 条） |
| 122 | 文字 400 字、代码 600 字着色、内边距 12，最下面 18% 淡出去 | `ClipCardView.cs:448` `ClipCardView.cs:480` `ClipCardView.cs:198` | 已有；淡的高是补的（原来 28） |
| 123 | 颜色整块铺满、HEX 20；图片整张放棋盘格上、内边距 8 | `ClipCardView.cs:425` `ClipCardView.cs:498` | 已有 |
| 124 | 文件：72 的缩略图叠着（−18），下面名字，一个文件最多三行 | `ClipCardView.cs:518` `ClipCardView.cs:537` | 补（三行） |
| 125 | 底行 26；按住 ⌘ 时左边键帽离边 8、字让到 44 | `ClipCardView.cs:323` | 换做法（让到 60，§2 第 19 条） |
| 126 | 选中圈 3 粗、外沿在卡外 5；勾中铺 0.14；悬停铺悬停底 | `ClipCardView.cs:52` `ClipCardView.cs:277` `ClipCardView.cs:330` | 已有 |
| 127 | 读屏念「类型，标题，来源，多久前，已收藏」 | `ClipCardView.cs:94` | 补（复查 58） |
| 128 | 菜单开着时搜索框不换字、不换符号 | `ClipboardPanel.xaml.cs:2953` | 补 |

### 放大预览（规格 6.5，`QuickLookView` `PreviewView`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 129 | 列表样式以面板为中心、最大是可见区的 90%；卡片样式摆在面板上面那块的正中，高到上下各留 12、至少 160 | `ClipQuickLook.cs:106` `ClipQuickLook.cs:108` `ClipQuickLook.cs:130` | 补（卡片样式的高，`2a3d8c4e`） |
| 130 | 窗口里内缩 6 一张圆角 card 的卡 | `ClipQuickLook.cs:37` `ClipQuickLook.cs:195` | 补 |
| 131 | 大小：图片按像素 ÷ 倍率加 52 × 134、有字再加 170；文件、颜色、链接、文字各一套 | `Core/ClipPreviewRules.cs:170`；单测 `Tests/PlanV48Tests.cs:60` | 已有；有字时的 170 是补的（原来 150） |
| 132 | 页眉 40：图标 18、名字 semibold、右边「类型 · 字数 / 大小 / 几个文件 · 时间」、隔 8；换了来源时底色 0.25 秒淡变 | `ClipQuickLook.cs:235` `ClipQuickLook.cs:297` `ClipQuickLook.cs:205` | 补（原来图标 20，右边是透镜那一行；淡变是复查 51） |
| 133 | 页眉的底：图标主色、往下暗 8%；够亮写黑字，否则压暗到 4.5 : 1；取不到用系统蓝 | `ClipQuickLook.cs:321` `ClipQuickLook.cs:309` `Core/ClipPreviewRules.cs:220` `Core/ClipPreviewRules.cs:258`；单测 `Tests/PlanV48Tests.cs:84` | 补（§2 第 13 条） |
| 134 | 文字放大 1.2 倍、能选、命中处黄底，代码着色 | `ClipQuickLook.cs:427` `ClipQuickLook.cs:428` `ClipQuickLook.cs:509` | 已有 |
| 135 | 颜色：一整块色（最矮 72）+ 四行写法、各 26 高、点一行拷贝 | `ClipQuickLook.cs:441` `ClipQuickLook.cs:489` | 补（原来借透镜的样子） |
| 136 | 链接：头图 300、标题、站名、网址能选中 | `ClipQuickLook.cs:414` `ClipLensView.cs:777` | 补（原来是透镜那张 120 高的卡） |
| 137 | 图片：整张放在棋盘格上、内边距 8、裁成小圆角，右上角尺寸胶囊（磨砂）；没存宽高的老图按最大的解 | `ClipQuickLook.cs:541` `ClipQuickLook.cs:569` `ClipQuickLook.cs:579` | 已有；棋盘格的画法、圆角、磨砂、老图是补的（复查 47、50） |
| 138 | 「识别到的文字」semibold 三级色，文字最高 140、能选 | `ClipQuickLook.cs:584` `Core/ClipPreviewRules.cs:214` | 补（原来二级色、最高 120） |
| 139 | 页脚：上面发丝线，左右 12、上下 8、隔 6；胶囊高 26、左右 10（带键帽右 6）、按下缩到 0.97 | `ClipQuickLook.cs:753` `ClipQuickLook.cs:780` | 补（线、间距、底色、按下） |
| 140 | 粘贴、复制、收藏只管卡上这一条，收藏变了页脚跟着换；第三个看类型；最右边 操作 ⌘K | `ClipboardPanel.xaml.cs:3726` `ClipboardPanel.xaml.cs:574` | 补（§2 第 12 条，复查 25） |
| 141 | 一个文件用系统的预览 | `ClipQuickLook.cs:618` | 做不到：256 的系统缩略图 + 名字（盘根写整条）+ 路径（§6） |
| 142 | 2–6 个是 64 的缩略图网格、名字最多两行；更多是列表，最多 120 个，「还有 N 个」 | `ClipQuickLook.cs:633` `ClipQuickLook.cs:697` | 补（原来不管几个都是 72 的网格） |
| 143 | 名字、路径放不下从中间截，看得见扩展名 | `ClipQuickLook.cs:619` `Core/LauncherText.cs:39`；单测 `Tests/PlanV48Tests.cs:175` | 补（复查 49） |
| 144 | ↑↓ 换条目：内容淡入、上移 4，页眉的颜色跟着变；按住连发时直接换 | `ClipQuickLook.cs:122` `ClipboardPanel.xaml.cs:634` | 补 |
| 145 | 一条都没有时「没有可预览的条目」 | `ClipQuickLook.cs:156` | 补 |
| 146 | 空格也能开，按住不放不算 | `ClipboardPanel.xaml.cs:1985` | 已有 |
| 147 | 从透镜的位置长出来 | — | 做不到（`MAC-DIFF.md` 456）；怎么出现归 calm |

### ⌘K、筛选、收藏夹菜单（规格 6.6，`ActionMenu`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 148 | 宽 260、行 28、上下 5、左右 5（在滚动区里面）、圆角 card | `ClipPalette.cs:48` `ClipPalette.cs:69` `ClipPalette.cs:76` | 已有 |
| 149 | 一节一节之间一道线（左右 8、上下 4），过滤时也在 | `ClipPalette.cs:543` `ClipPalette.cs:450` | 补（原来过滤时没有） |
| 150 | 一行：勾占 12、符号占 16、说明三级色、键位 medium 二级色、› 10，隔 8 | `ClipPalette.cs:588` | 已有 |
| 151 | 子列表顶上「‹ 标题」+ 一道线，不跟着滚 | `ClipPalette.cs:551` `ClipPalette.cs:437` | 已有 |
| 152 | 搜不到一行二级色居中，按是哪种菜单说 | `ClipPalette.cs:493` | 已有 |
| 153 | 放不下时截在某一行的一半（有分节线也是）；子列表另让出顶上那行 | `Core/PaletteLayout.cs:18` `ClipPalette.cs:440`；单测 `Tests/PlanV48Tests.cs:189` | 补（复查 44：原来一律 8.5 行高） |
| 154 | 进出子列表交叉淡变；退回来时滚到进去的那一行 | `ClipPalette.cs:391` `ClipPalette.cs:385` | 补（复查 22、42；这里新的一级淡进来，旧的直接换掉） |
| 155 | 「移到收藏夹 ›」里一个都没勾时也留勾选那一列 | `ClipPalette.cs:444` | 补（复查 43） |
| 156 | 不同的事各用各的符号：备注、新建收藏夹、移出收藏夹 / 片段、清空、复制为纯文本 | `Shell/Glyphs.cs:104` `Shell/Glyphs.cs:128` `Shell/Glyphs.cs:151` `ClipboardPanel.xaml.cs:3108` | 补（复查 37） |
| 157 | 启动器那几种结果的图标是路径，Ctrl+K 第一行照画 | `ClipPalette.cs:628` | 补（清单外的一条：原来画成一长串字符） |
| 158 | 危险的只有符号和字是红的；指上去就选中 | `ClipPalette.cs:614` `ClipPalette.cs:458` | 已有 |
| 159 | 列表样式开着时搜索线换样子（字 + 符号） | `ClipboardPanel.xaml.cs:2951` `ClipboardPanel.xaml.cs:2965` `ClipboardPanel.xaml.cs:2968` | 补（原来符号不换） |
| 160 | 筛选里每一行右边写是哪一种，来源那几行是程序图标 | `ClipboardPanel.xaml.cs:2999` `ClipPalette.cs:38` `ClipPalette.cs:631` | 补 |
| 161 | 浮起的阴影：黑 0.25、模糊 18、下 8 | `Shell/Ui/FloatingShadow.cs:21` | 已有（从启动器的菜单抽出来，对话框也用） |

### 对话框（规格 6.7，`ClipDialogs`）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 162 | 后面压黑 0.2，点一下 = 取消；读屏里是一颗「关闭对话框」的按钮 | `ClipDialogs.cs:82` `ClipDialogs.cs:85` `ClipboardPanel.Cards.cs:76` | 已有；0.2（原来 0.18）和按钮是补的（复查 57） |
| 163 | 卡内边距 14、外边距 6、隔 10，磨砂 + 发丝线 + 阴影，圆角 card | `ClipDialogs.cs:51` `ClipDialogs.cs:578` `ClipDialogs.cs:65` | 补（§2 第 15 条） |
| 164 | 从 −8（卡片样式从 +8）settle 着出来，收起 0.10 s 淡出 | `ClipDialogs.cs:586` `ClipDialogs.cs:153` | 已有；收起的淡出是补的，卡片样式不淡（§2 第 16 条） |
| 165 | 标题 semibold；提示二级色、隔 12、动词和键帽隔 6；报错系统红、提醒系统橙 | `ClipDialogs.cs:678` `ClipDialogs.cs:726` `ClipDialogs.cs:760` `ClipDialogs.cs:696` `ClipDialogs.cs:382` | 补 |
| 166 | 按钮是胶囊：高 24、左右 11、按下缩到 0.97；「清空」危险色，悬停、按下不变 | `ClipDialogs.cs:569` `ClipDialogs.cs:422` | 补（复查 40、62） |
| 167 | 输入框内边距 6，拿焦点时 1 的 0.55 描边 + 2 的 0.18 光 | `Shell/Ui/InputBox.cs:22` `ClipDialogs.cs:629`（左边 8 = mac 的 6 + 它文字框自带的 2） | 补 |
| 168 | 备注：单行，没有提示行 | `ClipDialogs.cs:192` | 已有 |
| 169 | 编辑：正文 200 高，没改时「保存」点不动 | `ClipDialogs.cs:206` `ClipDialogs.cs:639` `Core/ClipEdit.cs:15` | 已有；正文的高是补的（原来连内边距才 200） |
| 170 | 填写片段：「填写「X」」、「2/3」、下一个 / 粘贴 / 复制，⇧⇥ 上一个 | `ClipDialogs.cs:225` | 已有 |
| 171 | 清空：「清空所有普通历史？」+「N 条会删掉…」，↩ 是危险色键帽 | `ClipDialogs.cs:417` `ClipDialogs.cs:427` | 已有 |
| 172 | 管理收藏夹：行 28、最多露 6.5 行，文件夹 12 占 16、条数三级色、「−」16 × 16 危险色 | `Core/SnippetRules.cs:376` `Core/SnippetRules.cs:379` `ClipGroupList.cs:262` `ClipGroupList.cs:296` | 已有；符号、「−」的大小是补的 |
| 173 | 改名在原地（框高 22、左右 4、圆角 mini = 4），名字最多 24 字、满了写「24/24」 | `ClipGroupList.cs:351` `ClipDialogs.cs:659` | 已有；框的样子是补的 |
| 174 | 拖着换位置（最少拖 4），别的行让位 | `ClipGroupList.cs:434` `ClipGroupList.cs:446` `ClipGroupList.cs:466` `ClipGroupList.cs:515` `Core/SnippetRules.cs:382`；单测 `Tests/PlanV48Tests.cs:113` | 补（让位；原来别的行不动） |
| 175 | 提示「选择 · 改名 · 删除 · 拖动排序」和「完成」同一行 | `ClipDialogs.cs:495` `ClipDialogs.cs:502` | 补 |
| 176 | 框里按 ⌘Z、点底栏「撤销」、别的电脑同步来的：列表都跟着换（正在改名、拖着时先不动） | `ClipDialogs.cs:458` `ClipGroupList.cs:125` `ClipboardPanel.xaml.cs:1528` | 补（复查 3、70） |
| 177 | 右键一行：改名 ｜ 上移 ｜ 下移 ｜ 删除 | `ClipGroupList.cs:404` | 补 |
| 178 | 没有收藏夹时那句；名字空的或者重了那句 | `ClipGroupList.cs:63` `ClipboardPanel.xaml.cs:3928` | 已有 |
| 179 | 新建收藏夹：「创建」一直能按，原因写在下面 | `ClipDialogs.cs:433` `ClipDialogs.cs:706` | 补（原来没字时点不动、写的是「新建」） |
| 180 | 卡片样式里对话框宽同列表面板（708），从顶栏往上长 | `ClipDialogs.cs:109` `ClipDialogs.cs:120` | 已有 |
| 181 | ⌘W 先关对话框；多行文字的换行照原样存 | `ClipboardPanel.xaml.cs:1725` `ClipboardPanel.xaml.cs:1812` `Core/ClipEdit.cs:8`；单测 `Tests/PlanV48Tests.cs:99` | 补（Windows 自己的旧毛病） |

### 行为（第二轮：独立复查 71 条里上面几张表没写到的）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 182 | ⌘K 开着按 ⌥↩ 是「粘贴为纯文本」，不是执行高亮那行；别的菜单里吞掉 | `ClipboardPanel.xaml.cs:2097` | 补（复查 1） |
| 183 | 菜单开着时，没接的键都归过滤框（空格、⌫、按词移动、选中了字的 ⌘C）；过滤框空着的 ⌘⌫ 才删条目；⌘ 组合键真有事做才收菜单 | `ClipboardPanel.xaml.cs:2077` `ClipboardPanel.xaml.cs:2171` | 补（复查 2、E1） |
| 184 | 关菜单选中不动，清空的确认卡不会被自己收掉 | `ClipboardPanel.xaml.cs:1554` | 补（复查 64：WinUI 的 `TextChanged` 是晚到的） |
| 185 | ⌘Z 只看能不能撤，不看搜索框有没有字 | `ClipboardPanel.xaml.cs:1736` | 补（复查 3；在隧道阶段接，菜单开着且过滤框有字时归过滤框） |
| 186 | ⌫、⌦、→ 看按下之前的搜索框；→ 只认不带修饰键的 | `ClipboardPanel.xaml.cs:1773` `ClipboardPanel.xaml.cs:1909` | 补（冒泡到面板时搜索框已经处理过了） |
| 187 | 没条目按空格吞掉并响一声；⌘K、⌘E 用不了时不响；菜单里没有能执行的行时响一声 | `ClipboardPanel.xaml.cs:3712` `ClipboardPanel.xaml.cs:2109` | 补（复查 36） |
| 188 | 选中的那条没了：挪到它后面第一条留下的，没有就前面最近的 | `ClipboardPanel.xaml.cs:597` | 补（复查 6） |
| 189 | 换搜索、筛选（去掉粉色标签也是）回第一条；来源没了先清筛选再算列表；滚轮翻过之后进来新条目，不跳回第一条 | `ClipboardPanel.xaml.cs:481` `ClipboardPanel.xaml.cs:509` `ClipboardPanel.xaml.cs:1526` | 补（复查 60、65、66、E3） |
| 190 | 按着 ⌘ / ⇧ 连点两下还是勾选，不粘贴 | `ClipboardPanel.xaml.cs:744` | 补（复查 27） |
| 191 | 固定记住（`clipboardHideOnUnfocus`） | `App/Settings.Clip.cs:18` `Shell/OverlayWindow.cs:141` `Shell/OverlayWindow.cs:221` | 补（复查 5；只留在这台电脑，§2 第 24 条） |
| 192 | 固定着、键盘在别处时再按快捷键：拿回键盘，粘贴落回刚才那个程序；片段的键同样 | `Shell/OverlayWindow.cs:184` `Shell/OverlayWindow.cs:170` `Shell/OverlayWindow.cs:914` | 补（复查 11） |
| 193 | 固定着闲够 2 分钟，删掉的真删（同步接着走） | `ClipboardPanel.xaml.cs:125` `ClipboardPanel.xaml.cs:441` | 补（复查 26） |
| 194 | 几条片段一起粘贴、复制：先把填空去重问一遍，每条都展开；拖出去也展开、不问 | `ClipboardPanel.xaml.cs:2415` `ClipboardPanel.xaml.cs:2441` | 补（复查 8） |
| 195 | 依次粘贴：文字之间补换行；`{clipboard}` 用按下那一刻的 | `ClipboardPanel.xaml.cs:2360` `ClipboardPanel.xaml.cs:2369` | 补（复查 21） |
| 196 | 一起粘贴、复制几个文件：去重，记成一条新历史 | `ClipboardPanel.xaml.cs:2445` | 补（复查 30） |
| 197 | 图片文件丢了、文件全没了：先说原因，不收面板（粘贴、复制、钉到屏幕） | `ClipboardPanel.xaml.cs:2583` `ClipboardPanel.xaml.cs:2815` | 补（复查 20、31；钉在哪归 shot） |
| 198 | 混着图片复制：只写第 1 条、如实说，不被「已复制」盖掉；多选一律有「复制为纯文本」 | `ClipboardPanel.xaml.cs:2686` `ClipboardPanel.xaml.cs:3095` | 补（复查 12、34） |
| 199 | 列表自己看得出来的（收藏、移动、存片段、撤销、粘成了）不出提示，撤销只给读屏念；别的提示的字照 mac | `ClipboardPanel.xaml.cs:2715` `ClipboardPanel.xaml.cs:2781` | 补（复查 9、10） |
| 200 | 一条里有几个文件：都打开、都选中 | `ClipboardPanel.xaml.cs:3495` `ClipboardPanel.xaml.cs:3537` | 补（复查 14） |
| 201 | 拖出去：文字（带格式的另带 HTML、RTF）、图片、文件夹都带，图片叫「图片 宽×高.png」 | `ClipboardPanel.xaml.cs:1196` `ClipboardPanel.xaml.cs:1370` | 补（复查 23） |
| 202 | 拖的时候跟着指针的是一张小卡，几条时带条数 | `ClipboardPanel.xaml.cs:1281` | 补（复查 29） |
| 203 | 开关对话框、关菜单、换筛选时窗口的高带弹簧；打字不带 | `ClipboardPanel.xaml.cs:590` | 补（复查 33；卡片样式一步到位，§2 第 16 条） |
| 204 | 删掉最后一条、清空、撤销回来：列表和空的样子交叉淡变（只在列表样式）；打字、换筛选一下子换 | `ClipboardPanel.xaml.cs:1410` | 补（复查 55） |
| 205 | 勾选空了，开着的收藏夹列表跟着关 | `ClipboardPanel.xaml.cs:652` | 补（复查 45） |
| 206 | ⌘K 里的「放大预览」= 先选中这一条再按空格 | `ClipboardPanel.xaml.cs:3169` | 补（复查 68） |
| 207 | 填空卡开着时底下点不动（「排成队列」也是） | `ClipboardPanel.xaml.cs:2436` `ClipboardPanel.xaml.cs:3302` | 补（复查 69） |
| 208 | 按着 ⌘ 做完再松手，刚出的提示不闪 | `ClipboardPanel.xaml.cs:874` | 补（复查 72） |
| 209 | 右键勾着的行：mac 只管点中的那条 | `ClipboardPanel.xaml.cs:2854` | 不跟（复查 13：照 Windows 管全部勾着的，§6） |
| 210 | 主界面那一格的英文；「改按键」说明的英文 | — | 归别的块（复查 61、67） |
