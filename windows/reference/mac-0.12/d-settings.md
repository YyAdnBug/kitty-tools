# D 设置窗：结构、删演示、删掉的 26 个选项、换页（mac 0.12.0 → Windows）

<!--COUNTS-->

**怎么读这份**：mac 一律指提交 `f50c5fbe`（= 0.12.0），代码路径省掉 `macos/KittyTools/`；Windows 指 `claude/win-v47`，路径省掉 `KittyTools/`（App 工程）或写全 `KittyTools.Core/`。
「更新日志」指 `changelog.json` 0.12.0 那 96 条的序号。字号换算照旧（`AGENTS.md` 2026-12-11、`PLAN-v7` §2.1：mac 13 → 14、mac 11 → 12，字体不同不算不对齐）；圆角、间距、色块大小照 mac 的数。
写到「推进行」= 点进去一页的行（右边 ›），「组」= 一个圆角框，「副标题」= 行名下面那句小字，「ⓘ」= 行尾 / 组标题旁点开的说明。

**先要知道的三件事**

1. **演示全删**：mac 0.12.0 开发时先把每一页、每一行都配上演示（右边一栏「现在的样子」、ⓘ 里先演一段），2026-12-21 又整个删掉（用户：「设置的演示感觉好卡，都删除了吧」），0.11.0 就有的页头实时预览、停在行上演、插件页演示舞台也一起删。
   mac 的 `PLAN.md`「删掉设置的演示」一节写着「Windows 不删（本来没有演示）」，**这半句和事实不符**：Windows 0.6.0 有页头预览、停在行上演、三块演示舞台（PLAN-v44）。用户 2026-12-22 说「对齐 macos 最近所有的功能」，所以 Windows 也删（D9）。
2. **先加后删的几样不要照提交做**：行悬停淡灰底（12-20 加、12-21 删）、设置窗加宽到右侧窗格（加了又删，窗口默认仍是 780 × 600）、换页淡入 / 推进滑入（0.11.0 有、12-15 删）。照 `f50c5fbe` 的样子写在下面。
3. **片段成了插件**（mac d10dcf0d，更新日志第 37 条）：侧栏「文字与搜索」只剩剪贴板、启动器、翻译。它的开关默认值、新装写法、迁移归片段那一片，这里只写它在设置窗里的位置（D19、D26）。

---

## 一、外壳和共用件

### D1 页头不重复标题，子页不画色块（要做；规模 小）

- **mac**：2026-12-16（提交 `6fd9206d` 起，终态 `Settings/SettingsWindow.swift:1137` `PageHeader`、`Settings/OrderedList.swift` 末尾 `DetailHeader`）；更新日志第 34 条「设置页顶上不再重复页名」。用户原话：「每个页面的 title 好像都重复了，只保留顶部的」。
- **每个细节**
  - 页名只在窗口工具栏里（窗口标题也是它）。页头不画标题、不画 40 的色块。
  - 页头剩一行：左边一句说明（mac body 13、次要字色，**不限行数**）＋ 右边这个功能的总开关（只有剪贴板、启动器、翻译、截图、录制五页有；开关是小号）。两样都没有的页（通用、插件的多数页、快捷键、关于）**整个页头不画**，表单从第一组开始。
  - 那一句从哪来：页自己的 `summary` → 没有就是这个功能的一句说明（`Feature.blurb`）→ 都没有不写。有 `summary` 的只有：状态屏「拦住键盘鼠标的全屏告示」（Full-screen notice that blocks keyboard and mouse）、App 快捷键「按住一个键，看当前 App 的全部快捷键」（Hold a key to see the current app’s shortcuts）；插件页自己给「添加了 N 个，共 M 个」。（键位映射、刘海岛、程序坞预览也有，Windows 没有这几页。）
  - 位置：左右 20、上 14、下 2；说明和开关之间 12。
  - 推进去的页（子页、详情页、翻译服务详情、插件介绍页）：一句状态（body，最多两行、尾部截断，缺配置时橙色）＋ 行尾按钮（有的话）。**名字也不画**，只给读屏：整块当标题念，名字 = 页名、值 = 那一句状态。
  - 只有「这一项自己的图」才画 40 的图标：翻译服务的标志、提醒的表情、状态的表情、网页搜索的网站图标、插件介绍页的插件色块。子页的家族色块不画（推进行上已经有 24 的那个）。
  - 欢迎引导、导出 / 导入、「高级…」表单的页头不受影响（表单的页头照旧是 40 色块 + 标题）。
  - 单测 `SettingsListTests.detailHeaderSitsWherePageHeaderDoes`：详情页的图标在 (20, 14, 40, 40)。
- **Windows 现在**：页头 = 40 色块 + 18 号半粗标题 + 13 号一句 + 总开关（`Settings/SettingsUi.cs:1071` `Header`；`Settings/SettingsWindow.cs:6218` `PageHeader`；子页 `Settings/SettingsWindow.Subpages.cs:58` `AddSubpageHeader`、`:113` `AddSubpageTitle`；详情页 `Settings/SettingsWindow.Details.cs:93` `AddDetailHeader`，标题还是 20 号）。工具栏已经有「‹ + 页名」（`Settings/SettingsWindow.Sidebar.cs:97`），所以现在页名写了两遍，和 mac 改之前一样。
- **怎么做**：照做。
  1. `SettingsUi` 加一个只有「一句 + 右边控件」的页头（`Grid`：可选 40 图标列、文字列、行尾列，`ColumnSpacing` 12），字号用 `Kitty.FontSize.Body`（14），颜色次要 / 橙；整块 `AutomationProperties.SetName(页名)`、`SetHeadingLevel(Level1)`、`SetItemStatus(那一句)`。
  2. `PageHeader(tag)`：没有说明也没有总开关时返回 null，`BuildPage` 里 `_pinned.Visibility` 已经按「有没有孩子」收起（`SettingsWindow.cs:611` 附近那句），不用另写。
  3. `AddSubpageHeader` / `AddSubpageTitle` 只传状态，不再要 `glyph` / `family`；`AddDetailHeader` 不建 `titleText`，返回值里的 `Title` 换成「改名时更新 `_titleOverride`、工具栏字、窗口标题和读屏名」的一个方法（提醒、状态、网页搜索的详情边打字边改标题）。
  4. `_pinned.Padding` 从 `20,14,20,4` 改成 `20,14,20,2`。
  5. 「高级…」表单、导出 / 导入、速查表的页头（`SettingsWindow.Sidebar.cs:769`、`SettingsWindow.cs:1486`、`:1830`）照旧用原来的 `Header`（色块 + 标题）。
- **要碰的共用文件**：`Settings/SettingsUi.cs`、`Settings/SettingsWindow.cs`、`.Subpages.cs`、`.Details.cs`；`L10nTable.Settings.cs`（「按住一个键，看当前程序的全部快捷键」已有）。

### D2 没有上一级的页不显示返回按钮（要做；规模 小）

- **mac**：`6fd9206d` / `133df107` 之后的终态 `Settings/SettingsWindow.swift:1110` `SettingsBackButton`；更新日志第 34 条「没有上一级的页不显示返回按钮」。原来根页上「‹」灰着占位，后来藏成透明仍占位、把标题顶偏约 30 pt，最后根页左边完全不占。
- **每个细节**
  - 有上一级时（插件的设置页、推进的子页、详情页、插件介绍页）：工具栏最左边一个「‹」（`chevron.backward`），提示和读屏名「返回」（Back），快捷键 ⌘[；主菜单「返回」同效。
  - 根页：左边什么都不放，页名和下面正文**同一条左边线**。工具栏高度两种情况一样（不能一出一没让整页内容上下跳）。
  - 先退推进的详情 / 子页，再从插件的页退回插件页。
- **Windows 现在**：`_back` 常驻，根页 `IsEnabled = false` 灰着（`Settings/SettingsWindow.Sidebar.cs:75–96`、`SettingsWindow.cs:571` `_back.IsEnabled = false`）；工具栏 `StackPanel` 左边距 12、`_back` 宽 32、间距 8，页名在 52 的位置，而正文文字从 20 + 12 = 32 起，两条线对不上。工具栏固定 48 高，不会跳。
- **怎么做**：照做。根页 `_back.Visibility = Collapsed`，此时 `_toolbarTitle` 的左边距给 20（mac 的标题左边和页边距 20 对齐；Windows 正文的框也从 20 起），有返回时 `‹` 占原位、间距 8。`Collapsed` 以后 `ActualWidth` 是 0，`UpdateTitleBarPassthrough`（同文件 `:351`）现在遇到宽 0 直接返回、不清旧的可点区域：要改成宽 0 时 `ClearRegionRects(NonClientRegionKind.Passthrough)`，不然那一块仍然拖不动窗口。Alt + ←、鼠标后退键、键盘后退键照旧（`GoBack`，`SettingsWindow.cs:775`）。
- **要碰的共用文件**：`Settings/SettingsWindow.Sidebar.cs`、`SettingsWindow.cs`。

### D3 换页、推进瞬时；侧栏选中块先上屏；换页不写设置（要做；规模 中）

- **mac**：`bd0158eb`（侧栏先跟手、换页不写偏好）、`af6bd09e`（去掉淡入和滑入）；终态 `Settings/SettingsWindow.swift:359–410` `SettingsNavigation.pick / cancelPick / remember`、`:935` `SettingsDetail`、`Settings/SettingsMotion.swift`（只剩 `revealsRows`）；更新日志第 30、32 条。
- **每个细节**
  - 点侧栏一行（↑↓ 换行也走这里）：**这一帧**只把选中块挪过去（`picked = next`），等 16 ms 后再换右边的页；等着的时候又点了别的行，只建最后点的那一页（共用一个等待，不为每次点击各排一个）。
  - 别处直接换页（搜索、菜单、「‹」、直达一行）以它为准，等着的那一下作废。
  - 右边一栏只看「现在是哪一页」，侧栏选中变了不重算当前页。
  - 换页**瞬时**（原来 0.12 s 淡入）；推进子页、详情页**瞬时**（原来从右边 12 pt、0.24 s 滑入）；返回本来就是瞬时。「减弱动态效果」不用另管。
  - 「上次停在哪一页」不在换页时写偏好：**关窗、设置窗失去焦点、App 退出**时才写一次（写一次偏好，界面和后台看着偏好的全跟着算一遍，压在点下去的那一帧里）。
  - 单测 `SettingsListTests.sidebarPickMovesHighlightFirst`（照抄期望值）：一帧里先选剪贴板再选关于 → `picked == about`、`page == general`；之后 `page == about`、`picked == nil`；此时偏好 `settingsPage` 仍是空，调 `remember()` 后才是 `"about"`；选剪贴板后立刻 `page = hotkeys` → 停在 `hotkeys`、`picked == nil`。
- **Windows 现在**：`SelectPage(tag)` 当场 `BuildPage(tag)`（`Settings/SettingsWindow.Sidebar.cs:494`），选中块在 `BuildPage` 末尾 `RebuildSidebar → UpdateNavSelection` 才换，和新页同一帧出来；`Arrive()` 换页淡入 `FadeInSeconds`（0.12 s）、推进从右 12 滑入 settle（`Settings/SettingsWindow.Motion.cs:36–60`）；`RememberPage` 每次换页都 `SaveOwn()`（`SettingsWindow.cs:694–722`）→ `SettingsService.Save()` 写盘并触发 `Changed`。
- **怎么做**：换成 Windows 的做法，行为照 mac。
  1. 加 `_picked`（string?）：`SelectPage` 先设它、只调 `UpdateNavSelection()`（`PaintRow` 看 `_picked ?? _currentPage`），再用 `DispatcherQueue` 一个 16 ms 的一次性计时器（已经在等就不再起）到点 `BuildPage(_picked)`。`TryEnqueue(Low)` 不保证排在这一帧提交之后，所以用 16 ms 计时器，同 mac 的取舍。
  2. `BuildPage` 开头清 `_picked` 和计时器（别处直接换页以它为准）。`SelectPage` 里 `_recordingAction`、`FlushDetail`、`_detail = null` 这几句留在点下去那一刻（录着键时不换页的判断要在挪选中块之前）。
  3. 删掉 `Arrive()`、`_arrivedDepth`、`RouteDepth()` 和 `BuildPage` 里的调用；`_arrivedPage` 只剩 `RememberPage(pageChanged)` 用，改成在 `BuildPage` 开头记旧页名。
  4. `RememberPage` 拆成两半：展开所在的组、清搜索词照旧在换页时做；`SettingsLastPage` 只记在内存里，在 `HideInsteadOfClosing`、`Activated(Deactivated)`、`Release`、App 退出（`ShellRuntime` 的退出那条路）时比一下、变了才 `SaveOwn()`。组的展开要写 `SettingsCollapsedGroups`，变了才写（现在就是）。
  5. 侧栏 `↑↓`（`OnSidebarKeyDown`）走同一个 `SelectPage`，按住方向键连着走时只建最后停的那页。
  6. Core 里给「点了谁、还没换」这几条规则一个小类（`SettingsPick`：`Pick / Commit / Cancel`）配单测，照抄上面那条单测的四步。
- **要碰的共用文件**：`Settings/SettingsWindow.cs`、`.Sidebar.cs`、`.Motion.cs`，`App/Settings.cs`（`SettingsLastPage` 不变），`Shell/ShellRuntime.cs`（退出时让设置窗记一次）、`App/UiSnapshotProbe.cs` / `App/SettingsProbe.cs`（换页后要等一拍才是新页的地方）、`App/MotionScreenProbe.cs`（设置换页、推进的逐帧段删掉）。
- **风险**：`SettingsProbe` 里 `SelectPageForMotion` 之后立刻读 `CurrentPageForProbe` 的检查会读到旧页，要么改成等，要么探针直接走 `BuildPage`。

### D4 长页先出第一屏；剪贴板、快捷键页切走再回来不重建（要做，做法换成 Windows 的；规模 中）

- **mac**：`bd0158eb` `af6bd09e` `6fd9206d` 起，终态 `Settings/LaterSections.swift`、`Settings/SettingsPageCache.swift`；更新日志第 30 条。
- **每个细节**
  - **分批**：页面按组分批，第 0 批随页出来，之后每批等这一轮排版结束再过 16 ms 才建；等着时侧栏又点了别的页就先不建。**一次建全**的情况：设置窗不在前台、开着旁白 / 切换控制、有要直达的一行（搜索、别处跳来）、快捷键页有要滚到的那一族。
  - 分法：剪贴板 2 批（第 1 批 = 第一组和「历史」，第 2 批 = 往下）；快捷键 3 批；访达右键 5 批；提醒详情 3 批；启动器「命令和别名」表按行分批（输入框要多等一轮排版）。
  - **留着的页**：只有剪贴板、快捷键两页（控件最多）。切走后藏着、最多留**一张**（切去普通页后留刚才那张）、**30 秒**后放掉；窗口藏起来或最小化时马上放掉藏着的；功能 / 插件的开关变了也放掉。切回来停在原来滚到的位置。藏着的那张里正在录快捷键的，切走那一刻就停。
- **Windows 现在**：`BuildPage` 一次把整页建完（`SettingsWindow.cs:548`），换页必重建、滚动位置回顶；只有「启动器 › 应用」按几百行分批建（`Settings/SettingsWindow.LauncherApps.cs:201`，有 `settings.apps-rows` 耗时日志）。各页建一次多久没有量过（日志只有 `settings.build <页>`，不带毫秒）。
- **怎么做**
  1. 先量：`BuildPage` 前后加 `Stopwatch`，日志 `settings.build <页> <ms>`（页名不是用户内容，能记）。量出来超过约 80 ms 的页才分批，别给每页都套。
  2. 分批：`BuildBody` 建完第一屏那几组后，把剩下的组包成 `List<Action>`，用 `DispatcherQueue.TryEnqueue(Low)` 一批一批往 `_content` 里加，每批之后 `ApplyGate`、`GroupCards`、`AddResetRow` 要能重跑（`AddAdvancedRow`、页脚永远最后加）。`_active == false`、有直达（`OpenItem` / `OpenHotKey`）、讲述人开着（`UiaClientsAreListening` 或 `SystemParametersInfo(SPI_GETSCREENREADER)`）时一次建全。截图自检走「不在前台 = 一次建全」。
  3. 留着的页：把 `_content`、`_anchors`、`_hotKeyCards`、`_gateFeature`、`_ungated`、滚动位置打成一份「页」对象，剪贴板、快捷键两页切走时整棵 `StackPanel` 摘下来放着（不在可视树里，不占布局），30 s 计时器或 `MarkStale` / 开关变了 / 关窗时丢掉；切回来原样挂上、`ChangeView` 回原来的位置。
     Windows 的页是照当时的设置值建的控件（不是双向绑定），所以**只要这期间设置存过一次（`SettingsService.Changed`，不算 `_savingOwn`）就丢掉**，不冒控件显示旧值的险。
  4. 这一条先做 1、2；3 只在量出来重建确实慢时做（两页各百来个控件，切走再切回来的场景不多）。做不做 3 不用问用户，按量出来的数定，写进 REVIEW。
- **要碰的共用文件**：`Settings/SettingsWindow.cs`、`.Subpages.cs`、`Infrastructure/Log`（只是多一个字段）。
- **风险**：分批加行会让 `GroupCards` 重连（圆角、边线闪一下）——第一屏那几组后面留的空隙要是组与组之间，不要在一组中间断开。

### D5 ⓘ 平时藏着，指针停在行上才出来（要做；规模 小）

- **mac**：2026-12-21 `d277d0d0`；终态 `Settings/SettingsWindow.swift:1214` `InfoButton`、`:1261` `revealsInfo()`；更新日志第 39 条。用户：「一页七八个 ⓘ 很干扰视觉」。
- **每个细节**
  - 平时**不可见但位置照占**（露出来时右边的控件不挪），**不淡入**、一下子出。
  - 指针在它那一**行**的任何地方（行里的空白也算）、或那条**组标题**整条宽的任何地方上就露出来；离开就藏。
  - 一直露着的情况：说明正开着、开着旁白、系统开着「键盘导航」（Tab 能走到按钮上）、没挂「停上去才露」的零散几处。
  - 图标 `info.circle`，13、次要字色、没有底；读屏名「“行名”的说明」（About “…”），提示（hint）是全文；功能关着、上一级开关关着时照样点得开（不跟着变灰停用）。
  - 点开的说明：宽 280、内边距 12、正文字号、能选字、从按钮下沿弹出。
  - 哪些地方有：带 ⓘ 的行（`SettingRow`）、组标题（`InfoHeader`）、缩略图行、面板大小、授权行，再加几处零散的（下面逐页表里标 ⓘ 的都是）。
- **Windows 现在**：`SettingsUi.InfoButton`（`Settings/SettingsUi.cs:837`）一直露着；在 `Card(info:)`、`Section(info:)` 里调。功能关着时 `DisableControls` 会把行里所有 `Control` 停用（`SettingsWindow.cs:967–988`），ⓘ 也点不开了，和 mac 不一样（连 `card.IsHitTestVisible = false` 也挡住）。
- **怎么做**：照做。
  1. `InfoButton` 建好后 `Opacity = 0`（不用 `Visibility`，位置要占着、键盘要能走到）。`Card` / `Section` 里给那一行的外层元素（`Border` 的 `Background` 已经是实色，能收指针；`Section` 的 `StackPanel` 要给透明底才算「整条宽」）挂 `PointerEntered` / `PointerExited` / `PointerCanceled`，进来 `Opacity = 1`、出去 0。
  2. 一直露：按钮自己 `GotFocus`（`FocusState.Keyboard`）时露、`LostFocus` 时按指针在不在定；`Flyout.Opened` / `Closed` 期间露着；讲述人开着时一直露（`SPI_GETSCREENREADER`；设置窗 `Activated` 时读一次就够）。Windows 没有「键盘导航」总开关，Tab 本来就走得到按钮：用「键盘焦点落上去就露」顶替，写进 `MAC-DIFF.md`。
  3. 关着的功能：`SetControlsEnabled` 跳过 ⓘ（给按钮一个 `Tag = "info"`），`ApplyGate` 和 `SetEnabled` 的 `IsHitTestVisible = false` 换成只对 ⓘ 以外的控件停用（行本身的点击另有 `Clicks`，`Open()` 已经看 `IsHitTestVisible`，要换成看「停没停用」的标记）。
  4. `SettingsWindow.Probe.cs:55` `OpenInfoForProbe` 按读屏名找按钮，不受影响；截图自检里要拍到 ⓘ 的几张先把它露出来。
- **要碰的共用文件**：`Settings/SettingsUi.cs`、`Settings/SettingsWindow.cs`（`ApplyGate` / `SetControlsEnabled`）、`Settings/Thumbnails.cs`（带 ⓘ 的缩略图行走 `Card(info:)`，跟着有）。

### D6 行指上去不铺底（已有）

- **mac**：12-20 加过一层淡灰底，12-21 随演示一起删；`f50c5fbe` 里行、推进行、侧栏行指上去都没有底。
- **Windows 现在**：行没有悬停底；推进行、侧栏行、组标题都用 `SettingsUi.Plain` 去掉了 WinUI 的悬停底（`Settings/SettingsUi.cs:930`）。工具栏「‹」指上去有一层浅底（`SettingsWindow.Sidebar.cs:88`），mac 是系统工具栏按钮、指上去也有底，留着。
- **怎么做**：不用动。别照中间那个提交加行悬停。

### D7 列表的「+ −」挪到组标题右边；点一行就进去的列表没有「−」（要做；规模 中）

- **mac**：2026-12-16 拍板 5（`133df107` `8eedc243`），终态 `Settings/OrderedList.swift` `ListEditBar`、`.listEditing {}`；更新日志第 33 条。
- **每个细节**
  - 位置：组标题那一行，标题（连同 ⓘ）靠左、「+ −」贴右，中间撑开（最少 8）。列表下面不再有一条。
  - 样子：每格 24 × 20，符号 13 medium、没有底；「+」和「−」之间一条 14 高的竖线；只有「+」时没有竖线。
  - **只有「+」**（点一行就推进详情页的列表）：提醒、状态屏的状态、翻译服务、网页搜索（整页是列表，「+」在页头行尾）。删除在：详情页底部、右键菜单、↑↓ 选中后 ⌫。
  - **「+ −」并排**（点一行是选中的名单）：剪贴板「不记录这些 App 里的复制」、片段「在这些 App 里不展开片段」、快捷键「在这些 App 里停用」、保持唤醒「这些 App 开着时」、平滑滚动「在这些 App 里停用」、压缩时跳过、启动器「另外搜这些文件夹」、访达右键的两张表。没选中时「−」灰着。
  - 压缩时跳过的「+」弹一个小框（一个输入框 + 按钮）加名字。
  - 读屏和 Tab：先到标题右边的「+」，再进列表。
  - 空列表：猫和正中的按钮照旧（提醒、网页搜索），标题右边的「+」**也在**（0.11.0 时空着不放「+」）。
- **Windows 现在**：`ListEditBar(list, add, removeTitle)` 在列表下面单独一条（`Settings/SettingsWindow.cs:3373`），9 处调用：提醒 `.Reminders.cs:117`、状态 `.StatusScreen.cs:84`、翻译服务 `.Translate.cs:120`、网页搜索 `SettingsWindow.cs:3058`（`ListInBox` 框里）、不记录 / 不展开 / 保持唤醒 / 平滑滚动停用共用 `BuildExcludedApps`（`:2764`、`:2801`）、快捷键停用 `.HotKeyBlock.cs:97`、压缩时跳过 `.ExplorerMenu.cs:476`。四张推进详情的表也有「−」。空列表时不放「+」。
- **怎么做**：照做。
  1. `SettingsUi.Section(title, subtitle, info, trailing)` 加一个行尾参数：`Grid` 两列（标题 + ⓘ、行尾），行尾靠右、竖向居中。
  2. `ListEditBar` 改成返回放进标题行尾的那一小组，`removeTitle` 为 null 时不建「−」和竖线。
  3. 四张推进详情的表传 null；删除照旧有右键、`ListKey(Delete)`、详情页底部那颗。
  4. `ListInBox`（网页搜索专用，框里带「+ −」条）去掉 `bar` 参数；网页搜索整页是列表，「+」放 D1 的页头行尾。
  5. 建的先后：标题行（带「+」）先加进 `_content`、列表后加，Tab 顺序自然是先「+」后列表。`AddAppButton` 的菜单 `Placement` 从 `BottomEdgeAlignedLeft` 换成 `BottomEdgeAlignedRight`（按钮贴右边了）。
  6. 空列表：`SettingsUi.EmptyList` 上面的 `Section` 照样带「+」。
- **要碰的共用文件**：`Settings/SettingsUi.cs`、`Settings/SettingsWindow.cs`、`.Reminders.cs`、`.StatusScreen.cs`、`.Translate.cs`、`.HotKeyBlock.cs`、`.ExplorerMenu.cs`、`.KeepAwake.cs`、`.SmoothScroll.cs`、`.Snippets.cs`。

### D8 换强调色：开关、分段、弹出的表单里都跟着变（部分有；规模 小）

- **mac**：`c0f00f8d`；终态 `Shell/Accent.swift:188–238`（`.appAccent()` / `.accentSwitch` / `.accentSegmented()`）；更新日志第 44 条。起因：macOS 26 起系统的开关、分段只认 `.tint`，根上挂的强调色管不到；sheet、popover 也不继承。
- **每个细节**：选了具体颜色时开关、分段的选中段、复选框、单选、进度条、主按钮、文字选中、每个表单和说明浮层里的控件都是这个颜色；「跟随系统」时一个都不覆盖。菜单高亮、焦点环、系统弹框照旧跟系统。
- **Windows 现在**：`Theme.ApplyAccent`（`Shell/Theme.cs:623`）写 `SystemAccentColor*` 并把主题字典里派生的画刷就地换色，开着的窗口当场变——开关、单选、复选框、`AccentButtonStyle` 都跟着变，**没有 mac 那个毛病**。差一处：分段的选中段是中性的（浅色白 / 深色白 18%，`Settings/SettingsUi.cs:702` `SegmentLook`），那是 macOS 15 的样子；macOS 26 起（用户的机器是 27.3）选中段是**强调色填充 + 强调色上的字**，更新日志第 44 条写的「分段选择器也跟着换」说的就是它。
- **怎么做**：`SegmentLook` 选中段的底换成 `SettingsWindow.AccentFill()`、字换成 `OnAccentInk()`（高对比度时已经是系统高亮色），窗口在后台时照旧（mac 26 后台时退成灰，WinUI 的 ToggleButton 不分前后台，不做，写进 MAC-DIFF）。功能关着时整行 0.35，不另改。
  换强调色时 `PickAccent` 会 `BuildPage` 重建当前页（`SettingsWindow.cs:6526`），分段跟着新建，不用监听。开着的「高级…」表单同一页重建，也跟着。
- **要碰的共用文件**：`Settings/SettingsUi.cs`。别处用分段的（长截图速度、录制条、贴图工具）各画各的，不在这一条里。

