# Kitty Tools Windows 版：第六十八版方案（剪贴板历史和片段：跟上 mac 0.12.1，动画和交互逐处对齐）

2026-12-31。`PLAN-v62.md` 的「clip」块：mac 0.12.1 日志第 86、87、96 条，0.12.0 日志第 115、116、117 条，加上日志里没写的同类修复；
剪贴板面板（列表、卡片两种样式）、三种菜单、对话框、放大预览、拖出去、粘贴队列的动画和交互对着 mac 源码一处一处过了一遍。

**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v62-clip-1db629`（从 `claude/win-v62` `ba5a83d3` 切）：
`b7982778` 规格、`da8dd8a9` 行为、`d87a04ea` 动画、`f2b07bf7` 本页 + 屏上自检补的几段；第二轮（复查找到的、别的块留的话）是接在
`claude/win-v62` `2a6017b3` 后面的一个提交，逐条在 §8。本页 §3–§7 写的是改完以后的样子。

- **对照的 mac**：`41cd47d1`。行为和每一处动画抄在 `reference/mac-0.12.1/clip.md`（下面简称「规格」）；逐行的清单是 `reference/mac-0.12.1/points/clip.txt`。
- **对照的 Windows**：`claude/win-v62`（0.7.5 + 底子）。路径相对 `windows/`，`KittyTools/` 省掉。
- 动画和交互改了 30 来处（§7），行为七条（§1），**做不到 / 只能近似的 9 条**（§6，§7 里标「做不到」「近似」）；没有设置项、库、热键号的改动，英文表加一句。

## 1. 逐条对照

| # | mac | Windows 原来 | 怎么做 | 交接 |
|---|---|---|---|---|
| A1 | 合成的 ⌘V 按键盘布局找打出 v 的那个键，修饰键带「左 ⌘」的设备位（日志新 86；`Paster.swift:140–262`） | 按虚拟键 V 发，扫描码填 0。换布局本来就对（Windows 的程序认虚拟键）；远程桌面、虚拟机把扫描码原样送过去，那边收到的是 0，只打出一个 v | 每颗键按前台线程的布局查扫描码带上；方向键、Win、PrtScn、Delete 这些补扩展键标记 | R407 |
| A2 | 借剪贴板：1 秒后放回；期间别人写过不放回；连着借拿到头一次的；退出、粘贴队列核对前先放回；临时标记（旧 115；`Paster.swift:20–135`） | 片段 0.4 秒后就放回（慢的程序粘出来的是原来的内容）；连着展开两条，第二次把第一条片段当成「原来的」；退出时不还 | Core `ClipboardBorrow` 记账（单测），`ClipboardFormats.Lend / ReturnDue / ReturnBorrowed` 放回。**存不全就不借、放不回就留在账上接着试**（mac 每种类型都存得下、剪贴板不会「打不开」，Windows 两样都会）；借的时候和放回去都不进 Win+V、不上云 | R408 |
| A3 | 一要 Word 的链接格式它就在文档里插书签，没动过的文档变「已修改」（旧 116） | 一直只要文字 / HTML / RTF / 图 / 文件，从来不要链接格式 | **已有**，注释写明别加 | — |
| A4 | 分两步写剪贴板的程序：读空了不认账，三轮（旧 117） | 打不开、说有却没给都当成看过了，这一次复制就丢了 | 隔 `SettleMs` 再读，最多三轮；`_seenSequence` 记看过的那一份 | R409 |
| A5 | 划词之前先补看一眼，刚复制的那次也记进历史（`ClipboardWatcher.poll(translates: false)`） | 借完放回去的那一份算自己写的，刚复制的就再也进不了历史 | `RecordPending()`：划词、打关键词展开之前先看一眼，不触发复制即译 | R409 |
| A6 | 图片和文件 / 网址一起来时记图，图没存成退回记文件 | 有文件就记文件 | Core `ClipboardSourceRules.PrefersImage` / `IsImageAddress`（单测） | R409 |
| A7 | 「不记录这些 App」里没装的也写名字，不写包名（新 87） | Windows 存的就是 exe 名（`App/Settings.cs` 默认四个），没装的显示「KeePass」这样去掉 .exe 的名字，没有包名这回事 | **已有** | — |
| A8 | 撤销恢复的条目被搜索、筛选挡住时说一声（新 96） | 什么都不说，看着像没恢复 | 「已恢复 {0} 条，现在的筛选里看不到」；放大预览开着走顶上的提示；看得到时选中最前的那条 | R411 |
| A9 | 开着输入法也能展开片段；认出来之后又按了键就不展开（`SnippetExpander.swift`） | 中文输入法的中文模式整个不展开；认出来到删字之间接着打，会删错 | 关键词会被输入法拆开上屏的（`cap/`），先等光标前面真是这几个字；`_presses` 核按键序号 | R410 |
| A10 | 搜索高亮碰到零长度命中要停；折叠前先 NFC | .NET 的 `IndexOf` 没有零长度那回事；`TextFold` 早就先 NFC | **已有** | — |
| A11 | 拖出去只给「拷贝」（`ClipDrag.ignoreModifierKeys`） | `AllowedOperations = Copy` | **已有** | — |
| A12 | 认「粘贴」那一下按打出来的字认 V | 认虚拟键 V，换布局跟着换 | **已有** | — |
| B | 动画和交互：规格 §2，逐处见 §7 | §7「Windows 原来」 | §7「改在哪」 | R412–R416 |

**不跟（只在 macOS 上成立）**：辅助功能授权的横幅、「只授权了选中的 App」的说明（`ClipBar` / `ClipShelfView:302,305` / `ClipboardPanelView:320,326`）；通用剪贴板（Handoff）从手机来的带正文的文件；
改写滚轮事件的轴（`ClipShelfView:485–506`，Windows 自己接滚轮横着滚）；数按键次数认「连按两下 ⌘C」（`ClipboardWatcher:113–399`，Windows 直接听键盘，MAC-DIFF 里已有）。

## 2. 替用户定的

1. **带 `{cursor}` 的片段粘完等 80 毫秒再按 ←**（mac 50）：Windows 原来就是 80，慢的程序（Office、Electron）50 毫秒还没粘完就挪光标会挪错；看不出差别。
2. **放大预览收起时整扇窗口淡出**（mac 就是这样）：WinUI 的窗口没有「整扇淡出」，缩回去的 0.24 秒里临时加上分层窗口的样式（`WS_EX_LAYERED`）。真机上亚克力变黑、发白的话，退路写在 R416。
3. **存不下来就不展开，关键词留着**（mac 没有这回事）：剪贴板里是只有它自己认得的东西（CAD 图形、MATLAB 的图）、图太大、程序说有却不给、剪贴板一直被占着，展开就会把它弄丢。顶上说一声「片段没展开 / 展开要借用剪贴板，里面原来的内容这次没存下来」（CAD、MATLAB 的还是原来那句「借完放不回去」）。
4. **「行」的身份是「哪一天 + 哪一条」**：同一天里挪位置是滑过去；从昨天挪进「今天」、置顶，是旧的那行缩掉、新的一行滑进来（mac 每一天是单独一组，就是这样）。
5. **减弱动态效果时**，键帽、菜单淡入 0.2 秒（mac 那几处就地写了 0.12）：Windows 统一走 `Motion` 的减弱规矩，不单独开口子。
6. **按下再拖**：点一下和拖出去的分界用系统的拖放阈值，不照 mac 的 6 pt：那是用户在系统里调得到的。
7. **大卡里选着字时按空格收回大卡**，哪怕搜索框里有字（mac 那时键盘在大卡的正文上）；没选字、搜索框有字，空格照常打进搜索框。

## 3. 交接（REVIEW「PLAN-v68」，审查方在 Mac 上写的，没编译）

**核验顺序**：先编译、单测，再 R407 → R416。
**设置项**：Shared +0、C 组 +0。**没有迁移**。`NativeMethods.txt` 没加名字；新的 P/Invoke 三个，都是 `[LibraryImport]`：`MapVirtualKeyExW` `GetKeyboardLayout`（`Shell/Paster.cs`，`Keyboard` 改成 `partial`）、`SetLayeredWindowAttributes`（`ClipQuickLook.cs`）。

### R407（A1）合成的键带扫描码
- 改了什么：`Shell/Paster.cs`：`KeyInput` 里按前台线程的布局查扫描码（`ScanOf`），扩展键标记从各处收到这一个地方（`IsExtended`，多了 Win 0x5B / 0x5C）。
- 先核对：① `KeyInput` 每颗键都要问一次前台窗口和布局，粘贴一次 4–6 颗，量一下不超过 1 ms；② 别处也用 `Keyboard` 发的键（窗口布局、鼠标按键、方向键挪光标）还照旧，尤其 **Win 组合键**（现在带扩展标记，本来就该带）；
  ③ `vkE8`（占位用的空键）扫描码是 0，仍然当虚拟键发。
- 要你们做：编译；普通程序里粘贴（记事本、Word、浏览器、Windows 终端）照旧；**远程桌面连着时**从面板粘贴、依次粘贴、展开片段，那边收到的是 Ctrl+V 不是 v；键盘换成德语、法语、Dvorak 各粘一次。手测 4700–4703。

### R408（A2）借剪贴板再放回
- 改了什么：新 `Core/ClipboardBorrow.cs`（`Lend` `TakeOver` `Take`）；`Clipboard/ClipboardFormats.cs`：
  - **存**（`CaptureSnapshot`）：上一次借的还没放回就接手那一份，账留着；打不开、说有却没给、图太大、只有元文件（MATLAB「复制图」）、整个存下来是空的而剪贴板里有东西 → **给 null，谁都不许借**。HTML、RTF 存原字节，文件连「复制还是移动」（`Preferred DropEffect`）一起存。
  - **还**（`ReturnDue` / `ReturnBorrowed` → `PutBack`）：到点放回；打不开、有一样没写进去，就**重新记回账上，隔 300 毫秒再试**，试到成或者别人写过为止；退出那一次当场多试（30 次、约 1 秒）。清空过又没写成的，认下现在的序号接着试。
  - **标记**（`MarkQuiet`）：借的时候写三个（不进系统历史、不上云、别的剪贴板工具不记），放回去写前两个，原来就带「不要记录」的三个都写。
  - `IsPrivateCore` 认我们自己放回去的那份、`ReadPlainText` 借着时给用户原来的那份。
  `ClipboardService.ReturnLaterAsync` / `ReturnAgainAsync`；`PasteQueueHost.cs` 核对前先放回、放不回来这一次不粘（「没能粘贴 / 剪贴板被别的程序占着，稍后再试」）、借着时按 Ctrl+V 不算队列的；`Shell/ShellRuntime.cs` 退出时放回。
- 先核对：① 序号：`SetClipboardData` 之后、关剪贴板之后的 `GetClipboardSequenceNumber` 是不是同一个数（我按关掉以后读的算）；② 放回去以后剪贴板历史（自己的、Win+V 的）里都不多一条，**展开时那条片段也不在 Win+V 里**；
  ③ 放回一张大图时界面线程卡多久（48 MB 的 DIB）；④ 日志：`clipboard.borrow-open-failed`、`clipboard.borrow-refused missed= empty=`（不借的两种）、`clipboard.return-failed`（这次没放成）、`clipboard.returned tries=`（第几次放成的）、`clipboard.return-dropped`（别人写过、不放了）。
- 要你们做：单测 `ClipboardBorrowTests` `ClipboardRestoreTests`；手测 4704–4709、4769–4772。
- 做不到：资源管理器里剪切的文件，图标半透明的样子回不来（那是资源管理器自己记着的，剪贴板一换就取消）；粘贴照旧是移动。

### R409（A4–A6）记录
- 改了什么：`ClipboardService.cs`（`OnClipboardUpdate` 的重试、`Process` 返回看没看成、`Look`、`_seenSequence`、`RecordPending`）；`ClipboardFormats.ReadCore`（`unread`、图和文件一起来、网址）；`Core/ClipboardSourceRules.cs`。
  图片「说有、要却没给」和「太大」分开（`ReadBlobWithin` 的 `Miss`）：没给的也再看两轮，不再说成「图太大」。
- 先核对：① **延迟渲染的程序**（Excel、远程桌面、大图）：要内容时序号会再加，按「读完还没关剪贴板」那一刻的算（`ReadSequence`）——同一次复制不能记两遍；② 三轮重试期间又复制了别的：外层的循环会从头等，记的是后一次；
  ③ 暂停记录期间复制的，恢复以后不补记。
- 要你们做：手测 4710–4715。

### R410（A9）打关键词展开
- 改了什么：`Clipboard/SnippetTyping.cs`（`_presses`、`WaitTypedAsync` 每 20 ms 看一次、最多 16 次、每次最多等 UIA 300 ms，`TextBeforeCaret` 走 UIA 的 TextPattern）；`Core/SnippetKeyword.cs`（哪些关键词会被输入法拆开，单测 `KeywordsAnInputMethodMaySplit`）。
  **先后换了**：补看一眼剪贴板 → 存原内容、把片段写进去 → 等修饰键松开 → 让积着的按键先进来（`Task.Delay(1)`）→ 核「还是那扇窗口、之后没再按过键」→ 退格、Ctrl+V 连着发。慢的几步都在删字之前；核不过去就把剪贴板放回、关键词一个字不动。没粘成（目标没了、不让合成按键）也当场放回，不留片段。
- 先核对：① `TextPatternRangeEndpoint`、`TextUnit` 没单列在 `NativeMethods.txt`，按 CsWin32 会跟着 `IUIAutomationTextRange` 带出来写的，**没有就各加一行**；② `MoveEndpointByUnit(…, -length)` 返回的是不是负数；③ Chromium、微信、Word 里 `GetSelection` 拿不拿得到空选区（拿不到就不展开，不会删错字）；
  ④ `Task.Delay(1)` 够不够让积着的 WM_INPUT 先进来（退格发出去之前敲的键 `_presses` 要看得见）。
- 要你们做：微软拼音、搜狗中文模式下各打一次 `cap/` 这种关键词；手测 4716–4720、4773。

### R411（A8）撤销恢复说一声
- 改了什么：`ClipboardPanel.xaml.cs` `UndoDelete`。看得到就选中这批最前的一条、只给读屏念；看不到就说一句。
- 要你们做：手测 4721–4722。

### R412 列表的动画（§7「列表」）
- 改了什么：`Clipboard/ClipListView.cs`、`ClipRowView.cs`、新 `Shell/Motion.clip.cs`、`Core/ClipListLayout.ItemAt`（单测 `HoverFindsTheRowUnderThePointer`）。旧透镜淡出、行按（天, 条）认、整块列表一块悬停、进出多选的淡变、键帽出来时让位滑开、收藏星多弹一下。
- 先核对：① 旧透镜留在 `_leaving` 里 0.10 秒、按那一行现在的高裁着：连着按 ↑↓ 十几下，画布里不攒旧的（淡完就拿掉）；② 悬停是列表自己算的：滚轮滚、键盘滚、删行之后**鼠标没动**，底色跟到鼠标底下那一行；鼠标出了列表就没有；
  ③ 置顶 / 取消置顶、同一条重新复制挪进「今天」：旧位置缩掉、新位置滑入，中间不闪一帧重影。
- 删除、撤销之后滚到选中的那条也走 snap，和高亮同一条（`ClipboardPanel.Refresh` 的 `reveal`）；换列表、新条目进来回到第一条照旧当场。
- 要你们做：`--motion-screen-test` 的 `clip-*`，期望值在 §7 末尾；手测 4723–4734、4774。

### R413 标签、底栏、空状态、卡片样式（§7「标签和底栏」「卡片」）
- 改了什么：`ClipboardPanel.Tabs.cs` `.Cards.cs` `.xaml.cs`、`ClipShelfView.cs`、`ClipCardView.cs`。标签换格两层一起 snap；底栏左边换状态 settle；卡片滚到选中的那张走弹簧，拨滚轮就停；选中圈、勾选圈当场换（mac 就没有动画，原来是自己加的）。
- 先核对：① 滚到选中的那张是每帧 `ChangeView(disableAnimation)`：半路拨滚轮不打架、不抽回去；② 「更多 ▾」收着的收藏夹被选中时，按钮上的名字跟着换。
- 要你们做：`cards-*` 几段；手测 4735–4743。

### R414 Ctrl+K、筛选、收藏夹菜单（§7「菜单」）
- 改了什么：`Clipboard/ClipPalette.cs`。**启动器、翻译历史用同一个控件，一起变。** 进出子列表：行当场换，「‹ 标题」淡入淡出、外框的高 settle；鼠标真的动过才跟着选、鼠标选的不滚；键盘选中连上面的分节线一起露出来。
- 先核对：菜单开出来时鼠标正好在它下面、没动 → 不抢键盘的选中；高度走到一半又进 / 又退。
- 要你们做：`*-08-menu` 到 `*-11-menu-close`、`launcher-10-menu`；手测 4744–4748。

### R415 对话框和管理收藏夹（§7「对话框」）
- 改了什么：`Clipboard/ClipDialogs.cs`（压暗单独一层、关的时候卡 0.10 淡出、报错那行长出来 / 收回去）、`ClipGroupList.cs`（新建、删除、拖动）。
- 先核对：① 压暗那一层关的时候还在淡，下面已经点得到；② 报错行长高时面板的高（列表样式）跟着走、卡不被裁；③ 拖一行收藏夹、甩一下松手 → 从手的位置带着速度滑到落点。
- 要你们做：`*-24-dialog` `*-25-dialog-error` `*-26-dialog-close`；手测 4749–4756。

### R416 放大预览、链接卡、拖出去（§7「放大预览」）
- 改了什么：`Clipboard/ClipQuickLook.cs`（从选中的那一条长出来、缩回去、换条目改大小走 settle、旧正文 0.12 淡出）、`ClipLensView.cs` 的链接卡、`ClipboardPanel.xaml.cs` `SelectedOnScreen`；自检 `App/MotionScreenProbe.clip.cs`。
- **收起分四种**（mac 就是这样）：Ctrl+Y / 空格 / Esc = 缩回那一条；那一条不在眼前 = 原地整扇淡掉（`PanelStandIn.Cover`）；用鼠标点了别的窗口（面板固定着时才看得到）= 同样整扇淡掉（`OnForegroundChanged`，只认鼠标点的）；开菜单、开对话框、面板自己收起 = 当场没。
- **风险最大的一条，先核对**：① 每帧 `MoveAndResize` 一扇带亚克力的窗口（四边一起动、约 0.58 秒）抖不抖、掉不掉帧；② 缩回去时加的 `WS_EX_LAYERED` 在亚克力窗口上是不是真的整扇变淡，会不会变黑、发白，摘掉以后下次打开亚克力还在不在；③ 缩回去那 0.24 秒点不到它（`WS_EX_TRANSPARENT`），点的是下面的面板。
- **退路**（哪一条不行就改哪一条，写进 MAC-DIFF）：①不行 → `Show` 里 `grows` 写成 `false`（目标位置原地淡入）；②不行 → `Hide` 里不加分层样式，动画时也走 `PanelStandIn.Cover(this); Collapse();`（原地淡掉，不缩回去）。
- 要你们做：`*-20-look` 到 `*-23-look-close`；手测 4757–4768、4775–4777。

### 并的时候（主会话）
- 和别的块可能撞的：`Shell/ShellRuntime.cs`（退出那一段两行）、`Shell/Paster.cs`（只有本块改）、`App/MotionScreenProbe.cs`（`ClipboardAsync` 末尾一行）、`ClipPalette.cs`（launch / trans 可能也想动它）。
- 每个新助手都在 `Shell/Motion.clip.cs`；别的块另写了同样意思的（从小弹出来、easeIn 淡出后拿掉），并完留一份。

### 3.9 给别的块
1. **trans（`Translate/SelectionReader.cs`）**：借剪贴板的三条约定——① `CaptureSnapshot()` 给 null 就是存不全，**别发 Ctrl+C**；② 发了 Ctrl+C 序号没变（没选中东西）、又不是接手上一条片段的（`ClipboardFormats.Lending` 在存之前就是 false，它在 trans 的 `ClipboardFormats.Selection.cs` 里），剪贴板没动过，**不用放回**；
   ③ `RestoreSnapshot(snapshot)` 给 false 是没放成，交给 `ClipboardService.ReturnLaterAsync(snapshot, 现在的序号)`，它留在账上接着试。取完字当场还，和 mac 一样；**按住说话**这种写进去等对方粘的，也用 `ReturnLaterAsync`，不要自己定时。
2. **input（`Shell/Ui/PanelFooter.cs`）**：就地提示进出 input 那边改好了（缩放 0.96 + settle，PLAN-v74）。只剩 `FadeStatus()`：条数换数字 mac 是 `.contentTransition(.opacity)` + snap（`ClipBar.swift:92`，约 0.23 秒旧字新字交叉），现在 0.12 秒从头淡入，换成 `Motion.FadeUp(_status, MotionCurve.Snap)` 就更近；看不大出来，不急。
3. **卡片样式升起 / 沉下** input 已经做成整扇窗口的了（PLAN-v74：`PanelEntrance.Rise()`、`PanelStandIn.Hide(…, sinks: Cards)`），这边没有要接的。
4. **launch / trans**：`ClipPalette` 的改动（R414）启动器的 Ctrl+K、翻译历史的菜单都会看到，别另写一套。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v68：剪贴板跟上 mac 0.12.1」，4700–4778）

审查方写的，没上机。**看动画的几条**：先正常速度看一遍，再录屏逐帧放；写了「慢放看」的，看的就是那几件事。4769 起是第二轮补的；4779 空着。

### 粘贴（R407）
4700. 记事本、Word、浏览器输入框、Windows 终端：从面板 Enter 粘贴、Ctrl+1 粘贴、双击粘贴 → 都粘得进去，不多打一个 v。
4701. 远程桌面（或虚拟机的窗口）在前台时从面板粘贴 → 那边粘进去的是内容，不是一个 v；`{cursor}` 的片段光标停对地方。
4702. 键盘换成法语、Dvorak → 从面板粘贴照旧；划词翻译在不支持直接取字的程序里照旧取得到。
4703. 窗口布局、鼠标按键里设成发快捷键的（Win + 方向键、Alt + ←）→ 照旧。

### 借剪贴板再放回（R408）
4704. 复制「甲」，在记事本里打一个片段的关键词 → 展开；2 秒后 Ctrl+V → 粘出来的是「甲」。
4705. 连着打两个关键词（一秒之内）→ 都展开；2 秒后 Ctrl+V → 还是「甲」，不是第一条片段。
4706. 展开之后一秒之内在别处复制「乙」→ Ctrl+V 是「乙」。
4707. 复制「甲」，打一个带 `{clipboard}` 的片段，连打两次 → 两次填的都是「甲」。
4708. 粘贴队列跑着时打一个关键词 → 队列不停；接着按 Ctrl+V → 粘的是队列的下一条。
4709. 展开片段后立刻从托盘退出 → Ctrl+V 是原来的内容。

### 记录（R409）
4710. 截图工具（系统的、微信的）截一张 → 历史里是图片，不是一个临时文件。
4711. 浏览器里右键「复制图片」→ 图片一条；没有另记一条网址。
4712. 资源管理器里复制一张图片文件 → 照旧是文件。
4713. 记事本里 Ctrl+C 后马上按划词翻译的快捷键 → 刚复制的那段在历史里，没有因为它弹复制即译。
4714. Excel 复制一大片、远程桌面里复制 → 各记一条，不重复。
4715. 暂停记录时复制一段，再恢复 → 历史里没有那一段。

### 打关键词展开（R410）
4716. 微软拼音中文模式，关键词 `cap/`（字母后面跟符号）、`;;`（全是符号）、`;addr`（字母结尾）各打一次 → 前两个展开、前后不多删字；字母结尾的不展开（还在组字，同 mac）。
4717. 英文模式同样两条 → 都展开。
4718. 打完关键词不停手接着打 → 不展开，打的字一个不少。
4719. 选中一段字再打关键词的最后一个字 → 不删错。
4720. 密码框、管理员窗口、名单里的程序 → 照旧不展开。

### 撤销（R411）
4721. 搜「abc」，删掉一条，把搜索词换成别的，Ctrl+Z → 底栏写「已恢复 1 条，现在的筛选里看不到」；清掉搜索词 → 那条在。
4722. 不搜，删三条、Ctrl+Z → 选中落在三条里最前的一条，底栏不说话（讲述人念「已恢复 3 条」）。

### 列表的动画（R412）
4723. ↑↓ 一格一格按 → 高亮滑过去、旧透镜马上淡掉、新透镜从下面浮上来。慢放看：旧透镜裁在收回去的那行里，不盖住下一行。
4724. 按住 ↓ 不放 → 没有动画，跟得上。
4725. 点一下远处的一行 → 滑得比键盘慢一点、过头一点点再回来。
4726. 鼠标停在一行上，滚滚轮、鼠标不动 → 底色换到鼠标底下的那一行；键盘滚、删一行也一样；移出列表就没有。
4727. 删一条 → 那行（连着展开的透镜）往左边缩一点、淡掉，下面的升上来；Ctrl+Z → 从上面滑下来、图标弹一下。
4728. 置顶一条 → 原来的位置缩掉，最上面滑进来一行；取消置顶反过来。
4729. 复制一条昨天的 →「昨天」那行缩掉，「今天」第一行滑进来。
4730. Shift+↓ 进多选 → 高亮淡掉、透镜收起、勾选圈出来、标题让开，一起走；Esc 反过来。
4731. Ctrl+D 收藏 → 星从小弹出来、鼓一下；再按 → 缩掉。
4732. 按住 Ctrl → 前九行的数字键帽从上到下一个接一个出来，标题让开一点；松开马上没。
4733. 开着空状态（搜不到）清掉搜索词 → 一下子换；删掉最后一条 → 列表和空状态交叉着淡。
4734. 系统关掉动画效果 → 高亮、行都当场到位，只剩很短的淡入淡出。

### 标签、底栏、卡片（R413）
4735. 开着「搜索框右边显示收藏和收藏夹」，Ctrl+→ 换标签 → 底色、字色一起淡过去，很快。
4736. 筛选出粉色标签 → 从左边弹出来；Backspace 第一下 → 标签变深（不是一下子）；第二下 → 收没、搜索词滑过去。
4737. 按住 Ctrl → 底栏左边换成「仅复制 · 直接粘贴」，淡进来；松开换回条数。
4738. 卡片样式：→ 按到头 → 排跟着滚、弹簧停住，不绕回第一张；按住 → 不放 → 没有动画。
4739. 卡片样式正滚着时拨滚轮 → 听滚轮的，不往回抽。
4740. 卡片样式：选中圈当场换；鼠标停上去淡底，选中的那张没有；按下变淡。
4741. 卡片样式：按住 Ctrl → 键帽和标题让位当场换。
4742. 卡片样式开「备注…」→ 面板往上长、下面那排卡压暗，淡进来；点压暗的地方 → 关掉，压暗淡出去。
4743. 列表 ↔ 卡片来回换三遍 → 标签一排、没有残留的悬停底、没有报错。

### 菜单（R414）
4744. Ctrl+K → 从「操作」那一角 0.92 长出来；Esc → 很快淡掉。
4745. 进「转换 ›」→ 行当场换成子列表，「‹ 转换」淡进来，框的高走过去；← 退回来 → 停在「转换 ›」那一行。
4746. 菜单开出来时鼠标正好在它下面、不动 → 选中停在第一行；↓ 照常；鼠标动一下 → 跟着鼠标。
4747. 鼠标停在露出半行的最下面 → 选中它、列表不滚；按 ↓ → 滚进来，上面的分节线也看得见。
4748. 启动器的 Ctrl+K、翻译历史的菜单 → 同样的动法，功能都还在。

### 对话框（R415）
4749. 「备注…」→ 压暗和卡一起进来，卡往下落一点；Esc → 卡先淡掉、压暗跟着淡掉。
4750. 「新建收藏夹…」起一个已有的名字 → 红字那行长出来、下面的按钮往下让；改了名字 → 收回去。
4751. 管理收藏夹里新建一个 → 那一行淡进来、别的让开；删一个 → 淡掉、下面的升上来。
4752. 按住一行慢慢拖 → 跟手，别的行让位；甩一下松手 → 从手停的地方滑到落点。
4753. 右键「上移」「下移」→ 两行换过来，滑。
4754. 对话框开着时 Enter / Esc / Ctrl+Enter / Tab / Shift+Tab → 同规格 §2.5，关掉以后不会顺带把条目粘出去。
4755. 对话框刚关、压暗还在淡时点列表 → 点得到。
4756. 系统关掉动画效果 → 对话框原地淡入淡出，报错那行当场到位。

### 放大预览（R416）
4757. 选中列表中间一条，按空格 → 大卡从那一行长出来；再按 → 缩回那一行、淡掉。慢放看：边长边不抖、没有白帧黑帧、内容不糊成一团。
4758. 大卡开着按 ↓ → 内容淡进来、窗口平顺地变成新的大小；马上再按 → 从半路接着变。
4759. 大卡开着按住 ↓ → 没有动画，跟得上。
4760. 大卡开着时用滚轮把选中的那条滚出列表，再按空格关 → 整扇在原地淡掉，不缩到奇怪的地方。
4761. 大卡开着时 Enter 粘贴、点面板外面 → 大卡和面板一起没，不留一个在屏幕上缩。
4762. 缩回去的一瞬间马上再按空格 → 重新长出来，不卡在半透明。
4763. 卡片样式里同样按空格 → 从那张卡长到面板上面那块。
4764. 换到来源不同的条目 → 页眉底色慢慢换过去；点收藏 → 星弹一下。
4765. 点一个色值 → 图标换成绿勾，1 秒多换回。
4766. 停在一条链接上 → 一道光扫过，取到以后标题、图标、头图淡过去，光淡掉。
4767. 大卡里拖选几个字，按空格 → 大卡收回；Ctrl+C → 拷的只是那几个字。
4768. 系统关掉动画效果 → 大卡原地淡入淡出。

### 第二轮补的（复查找到的）
4769. 资源管理器里 Ctrl+X 一个文件，去记事本打一个片段的关键词，2 秒后回资源管理器 Ctrl+V → 还是**移动**，不是复制（图标的半透明没了，正常）。
4770. 展开一个片段后按 Win+V → 里面没有那条片段；原来复制的那条还在，没有多一条。
4771. MATLAB / 只给元文件的绘图软件里「复制图」，打关键词 → 不展开，关键词原样留着，顶上说借完放不回去；到别处粘贴，图还在。复制一张超过上限（128 MB 的位图）的大图同样来一遍 → 说的是「这次没存下来」。
4772. 开一个占着剪贴板的小程序（`tools/` 里没有，自己写三行：打开剪贴板、睡 3 秒、关），在展开片段之后那一秒里跑它 → 它松手以后 1 秒内，Ctrl+V 粘出来的是原来的内容；日志里有 `clipboard.return-failed`、`clipboard.returned tries=`。同样的情况下从托盘退出 → 约 1 秒内退掉，它松手得早的话也放回了。
4773. 打完关键词立刻用鼠标点到别的窗口（中文输入法下更好碰上）→ 不展开，两边都不少字、不多字；剪贴板还是原来的。
4774. 列表滚到很下面、选中一条，用滚轮把它滚出去，再按 Delete → 列表平顺地滑到新选中的那条；Ctrl+Z → 平顺地滑回去，高亮和滚动一起停。卡片样式同样来一遍。
4775. 大卡开着按 Ctrl+K，和点大卡页脚的「操作」→ 大卡当场没、菜单长出来，大卡不往回缩；从菜单开「备注…」同样。
4776. 固定面板（Ctrl+P）、打开大卡，用鼠标点一下别的窗口 → 大卡淡掉、面板留着；换成 Alt+Tab 切走 → 大卡留着（同 mac）。
4777. 大卡开着换一条 → 慢放看：旧的正文和新的交叉着淡，没有一帧空白。
4778. 开着讲述人，用扫描模式走到一条放进收藏夹、带格式、收藏了的片段 → 一句念完：标题、备注（或来源和多久前）、收藏夹名、带格式、片段、已收藏；往下走到展开的那块 → 「类型 · 开头那段字」；识过字的图片（「列表里直接显示图片」选「只有图标」）→ 念图里的字。

## 5. 更新日志建议（0.8.0，主会话收进 `changelog.json`）

```json
{ "type": "fix", "scope": "剪贴板", "text": "在远程桌面、虚拟机里从剪贴板面板粘贴、展开片段，不再只打出一个 v", "textEn": "Pasting from the clipboard panel or expanding a snippet in Remote Desktop and virtual machines no longer types just a “v”" },
{ "type": "fix", "scope": "片段", "text": "打关键词展开片段后，剪贴板里原来的内容 1 秒后才放回来，慢的程序不会粘成原来的内容；连着展开几条也不会把片段留在剪贴板里", "textEn": "After a snippet expands, what you had copied goes back a second later, so slow apps no longer paste the old content — and expanding several in a row no longer leaves a snippet on the clipboard" },
{ "type": "fix", "scope": "片段", "text": "展开片段不会弄丢剪贴板里原来的内容：剪切的文件还是移动，剪贴板正被别的程序占着就等它松手再放回；实在存不下来的（CAD 图形、特别大的图）就不展开。展开的片段也不再进系统的剪贴板历史", "textEn": "Expanding a snippet no longer costs you what was on the clipboard: cut files still move, and if another app is holding the clipboard, the original goes back once it’s free. If the original can’t be saved (CAD drawings, very large images), the snippet isn’t expanded. Expanded snippets also stay out of Windows clipboard history" },
{ "type": "fix", "scope": "片段", "text": "开着中文输入法时，cap/ 这种以符号结尾的关键词也能展开；打完关键词接着打字或者切到别的窗口就不展开，不会删错字", "textEn": "Keywords that end in a symbol, such as cap/, now expand with a Chinese input method on. If you keep typing or switch windows right after a keyword, it’s left alone instead of deleting the wrong characters" },
{ "type": "fix", "scope": "剪贴板", "text": "有的程序分两步写剪贴板，复制的内容偶尔没记下来；刚复制完马上划词翻译，那一次复制也没记下来", "textEn": "Copies were sometimes missed when an app writes to the clipboard in two steps, or when you translated a selection right after copying" },
{ "type": "fix", "scope": "剪贴板", "text": "截图工具、聊天软件复制的图片记成图片，不再记成一个临时文件", "textEn": "Images copied from screenshot tools and chat apps are now saved as images instead of temporary files" },
{ "type": "fix", "scope": "剪贴板", "text": "撤销删除时，恢复的条目被搜索或筛选挡住会说一声", "textEn": "When you undo a delete and the current search or filter hides the restored items, the panel now tells you" },
{ "type": "fix", "scope": "剪贴板", "text": "用讲述人走剪贴板列表时，会念出收藏夹、带格式、片段、已收藏这些标记，展开的图片会念识别出的字", "textEn": "Narrator now reads an item’s collection and its Formatted, Snippet, and Favorited markers in the clipboard list, and the recognized text of an expanded image" },
{ "type": "ui", "scope": "剪贴板", "text": "剪贴板面板的动画重新调过：换选中、删除、置顶、多选、换标签、菜单和对话框都更顺，不再又急又抖", "textEn": "Clipboard panel animations have been reworked: selecting, deleting, pinning to the top, multi-select, tabs, menus, and dialogs all move more smoothly" },
{ "type": "ui", "scope": "剪贴板", "text": "放大预览从选中的那一条长出来，收起时缩回去；换条目时窗口平顺地变大变小", "textEn": "The enlarged preview now grows out of the selected item and shrinks back when closed, and resizes smoothly as you move between items" }
```

最后一条要 R416 的 ①② 都过了才留；只做到淡入淡出就把它删掉。

## 6. `MAC-DIFF.md` 要改的

**删掉**（照 mac 改掉了，核过再删）：
- 「剪贴板（PLAN-v39、PLAN-v40）」**卡片样式的动效**里「放大卡不从卡长出来、只淡入落下（WinUI 的窗口不能边缩放边保持亚克力，PLAN-v9-clipboard D3）；」这半条（R416 ① 不行就留着）；后面「从屏幕底边升起……」「收起时不往下沉……」归 input（PLAN-v74 §6 已经写了要删）。
- 「剪贴板（PLAN-v48）」**换样子的动效**里「换选中时旧的透镜、菜单里进出子列表时旧的那一级当场换掉，只有新的淡进来（mac 旧的先淡出）；」这半条：旧透镜现在会淡出；子列表的行 mac 也是当场换（`ActionMenu` 滚动区挂着 `.animation(nil)`），以前看错了。
- PLAN-v48–v58 的「角落缩略图」那条括号里「剪贴板 Ctrl+Y 的放大预览同样」删掉这几个字（R416 ① 不行就留着）。

**改**：
- 第 118 行「打关键词展开片段」里「中文输入法中文模式、密码框……不展开」：中文模式改成「中文输入法中文模式里以字母结尾的关键词（还在组字）」；后面补一句「字母后面跟符号的（cap/）先从 UIA 读光标前面真是这几个字才展开，读不到的程序不展开」。
- 第 480 行「剪贴板列表换选中、增删、置顶」末尾「卡片样式换卡只淡选中圈（同 mac）」：改成「卡片样式换卡选中圈当场换（同 mac），滚到选中的那张走弹簧」。

- 有「展开片段 / 划词借用剪贴板」的那条（没有就加在「打关键词展开片段」后面）：剪贴板里的东西存不全就不展开（mac 每种类型都存得下）；放不回去就隔 300 毫秒再试；剪切的文件放回去还是移动，图标的半透明回不来（资源管理器自己记着的）。

**加上**（「剪贴板（PLAN-v48）」后面另起一节「剪贴板（PLAN-v68）」；每条都是做不到或只能近似的）：
1. **底栏左边换状态**没有模糊（mac `blurReplace`）、旧的那种当场拿掉，只有新的沿 settle 淡进来：WinUI 的模糊要在合成器里另画一层，毛玻璃上的字糊起来会露出方框。
2. **符号换样子**（勾选圈空心 ↔ 实心、图钉、复制 ↔ 对勾、收藏星）：mac 是系统的 `symbolEffect(.replace)`，Segoe 字形没有；用新的那个从 0.6 弹出来代替。
3. **标签变粗、键帽让位时标题的截断**当场到位：字重和截断是排版，合成器补不出中间的样子（位移和颜色照 mac 走）。
4. **卡片样式里对话框报错那行**不逐帧变高：整扇窗口要跟着往上长，逐帧会抖。
5. **放大预览收起**用分层窗口整扇淡出（mac 是窗口自己的透明度）；看着应该一样，真机不行就当场收（R416）。
6. **点一下和拖出去的分界**是系统的拖放阈值（mac 6 pt）；拖几条时跟着指针的是一张小卡加条数（mac 是每条一张图叠着）。
7. **读屏的自定义动作**（卡、行、标签、收藏夹那一行的「粘贴 / 移除 / 改名 / 上移 / 下移 / 删除」）：UIA 没有给单个控件挂自定义动作的办法；Windows 上靠右键菜单、标签自己的 ✕ 按钮和键盘。（和「读屏」那条合并）
8. **`{cursor}` 等 80 毫秒**（mac 50）、减弱动态效果时键帽和菜单淡 0.2 秒（mac 0.12）。
9. **条数换数字**是 0.12 秒淡进来（mac 旧字新字沿 snap 交叉淡变）：旧的那串字没留着。

（原来这里的第 9 条「卡片样式升起是内容往上走、收起不下沉」没了：PLAN-v74 做成整扇窗口升起 / 沉下了。）

## 7. 动画和交互对照表

清单 `reference/mac-0.12.1/points/clip.txt` 172 行，全在下面（同一件事的几行并成一行，行号列全）。「原来」是 0.7.5 的 Windows；「改在哪」写方法名，不写行号。
**一样** = 本来就对；**改了** = 这次改成一样的；**近似 / 做不到** = 理由在 §6；**不适用** = 只在 macOS 上成立或只是实现细节。

### 标签和底栏（`ClipBar` `ClipTabs` `ClipboardPanelView` 上半）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| ClipBar:92、93 | 条数的数字变了：旧字新字淡变，snap | 从头淡入 0.12 s | 近似（§6 第 9 条） | 共用件 `PanelFooter.FadeStatus` |
| ClipBar:152、159、168、177 | 悬停提示：粘贴（Enter）、全部操作（Ctrl+K 或 →，卡片样式没有 →）、剪贴板 / 片段设置（Ctrl+,）、固定 / 取消固定（Ctrl+P） | 同 | 一样 | — |
| ClipBar:176 | 图钉空心 ↔ 实心：符号替换 | 新的从 0.6 弹出来 | 近似（§6 第 2 条） | — |
| ClipBar:199、LensView:209 | 「清除搜索和筛选」「原文 / 美化」是手形光标 | `HyperlinkButton` 自带手形 | 一样 | — |
| ClipboardPanelView:320、326；ClipShelfView:302、305 | 授权横幅的提示和手形光标 | 没有授权这回事 | 不适用 | §1「不跟」 |
| ClipTabs:53 | 换标签：粉底 0.14、字色一起 snap 淡变 | 只有底淡变，时长误用了「感知时长」0.16 当动画长度；字色当场 | 改了 | `ClipboardPanel.Tabs.cs` `Pill`（两层叠着换） |
| ClipTabs:53（粗细） | 字从常规变半粗 | 当场变宽 1–3 px | 近似（§6 第 3 条） | — |
| ClipTabs:77 | 右键标签 →「管理收藏夹…」 | 同 | 一样 | — |
| ClipboardPanelView:255、260 | 粉色标签出现：左边 0.85 → 1 + 淡入，pop；减弱时只淡入 | 同 | 一样 | — |
| ClipboardPanelView:261、281、282 | 粉色标签移除：宽收到 0、边收边淡，搜索词滑过去，settle | 同（`SearchLine` 的 `ShrinkOut(wipe)`） | 一样 | — |
| ClipboardPanelView:1192 | Backspace 第一下：标签底色 0.12 → 0.30，snap | 当场换 | 改了 | `ClipboardPanel.Tabs.cs` / `.xaml.cs` `UpdateFilterChips`（`_pendingShown`） |
| ClipboardPanelView:1197、1198 | 读屏：标签「打开筛选」「移除」 | 标签上的 ✕ 是单独一颗按钮「移除 x」 | 近似（§6 第 7 条） | — |
| ClipboardPanelView:395、406；ClipShelfView:186、212 | 底栏左边换状态（条数 / 多选动词 / 按着 Ctrl 的提示）：模糊替换，settle；减弱时只淡 | 淡入 0.12 s | 改了曲线；模糊、旧的淡出做不到（§6 第 1 条） | `FadeFooterLeft` |
| 同上（就地提示进出） | 同一条 settle | 0.12 / 0.10 | 改了（input，PLAN-v74）：0.96 → 1 + settle；模糊做不到 | `PanelFooter` `BarNotice.LeavingScale` |

### 列表（`ClipboardPanelView` 下半、`ClipRowView`）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| ClipboardPanelModel:255 | 换选中用哪条：键盘 snap、点选 glide、连发 / 数字键 / 粘贴 instant | 同；Esc 退多选、Ctrl+A 时用错成当场 | 改了 | `_selectionCurve` |
| ClipboardPanelModel:259 | 增删重排 settle；换列表（搜索、筛选）instant | 同 | 一样 | — |
| ClipboardPanelView:100、101 | 列表 ↔ 空的样子：settle 交叉淡变；打字、换筛选一下子换 | 空的样子淡入 0.12 s、收起当场 | 改了 | `UpdateEmptyState` |
| ClipboardPanelView:518 | 行让位：settle | 同（逐帧排，弹簧同一根） | 一样 | — |
| ClipboardPanelView:520、521 | 高亮的位置和高、旧行收起、新行展开一条曲线走 | 同 | 一样 | — |
| 同上（进出多选） | 高亮随那条曲线淡出 / 淡入，透镜收起 | 当场没 / 当场有 | 改了 | `ClipListView.ShowHighlight` `SetChecked` |
| ClipboardPanelView:627 | 给大卡报「选中的那条在屏幕上哪儿」（不动画） | 没有（大卡不从那儿长） | 改了 | `ClipListView.SelectedRect` → `SelectedOnScreen` |
| ClipboardPanelView:677、683、688；ClipRowView:352 | 新行：从上面滑入 + 淡入 + 图标 0.85 pop；换列表时不播 | 同 | 一样 | — |
| 同上（删除） | 缩到 0.96、左边为锚、淡出 | 同；展开着的那行删掉时透镜当场没 | 改了 | 透镜和行一起缩（`_leaving`） |
| 同上（身份是「哪天 + 哪条」） | 挪进「今天」、置顶：旧行缩掉、新行滑入 | 整行从旧位置滑过去 | 改了 | `RowKey` |
| ClipboardPanelView:889、945、948 | 透镜进来：淡入 + 从下 4 pt 升上来，easeOut 0.16 | 升 4、淡入有，走的是 snap 弹簧 | 改了 | `Motion.RiseIn(4, LensSeconds)` |
| ClipboardPanelView:949 | 透镜出去：easeIn 0.10 淡出，裁在收起的行里 | 当场没 | 改了 | `SetLensElement` / `PlaceUnder` / `RemoveLens` |
| ClipboardPanelView:913、915；LensView:67 | 读屏：整行合成一句（标题、右侧小字、收藏夹、标记、已收藏）；展开的另念「类型 · 前 200 字」，图片念识别出的字 | 只有标题和右侧小字，标记不念；展开的图片念「图片 宽×高」 | 改了 | `ClipRowView` `spoken`、`BuildLens` |
| ClipboardPanelView:917、918；ClipCard:82、83 | 读屏：「按下」只选中；自定义动作 粘贴 / 放大预览 / 收藏 | 按下只选中；没有自定义动作 | 近似（§6 第 7 条） | — |
| ClipboardPanelView:930；ClipCard:93 | 右键菜单，和 Ctrl+K 同一份 | 同（右键勾着的行管全部勾着的，MAC-DIFF 已有） | 一样 | — |
| ClipboardPanelView:1057 | 吸顶标题：跟着滚动贴顶、被下一组顶走 | 同 | 一样 | — |
| ClipboardPanelView:1146、1150 | 悬停的底：整块列表一块追踪，滚动 / 重排后鼠标没动也重算，选中的那行不出，easeOut 0.10 | 每行各管各的：滚动后停在旧行上，要动一下鼠标才对 | 改了 | `Track` `Untrack` `UpdateHover`、Core `ItemAt` |
| ClipRowView:73 | 勾选圈空心 ↔ 实心：符号替换 | 对勾从 0.6 弹出来 | 近似（§6 第 2 条） | — |
| 清单外：进出多选 | 勾选圈淡入淡出、图标和标题让开，跟换选中的曲线 | 当场跳 | 改了 | `ClipRowView.SetChecked` |
| ClipRowView:125、129 | 悬停提示「带格式」「片段」 | 同 | 一样 | — |
| ClipRowView:137、141 | 收藏星：0.4 → 1 pop + 弹一下，挤开旁边的标记；取消反过来 | 弹出来、挤开都有，没有「弹一下」 | 改了 | `Motion.CheerIn` |
| ClipRowView:151、154、156、157 | 按着 Ctrl 的键帽：0.9 → 1 + 淡入 0.12，一个比一个晚 15 ms；减弱时一起淡入 | 缩放、淡入、错开都有；标题和右边的标记当场让开 | 改了：让位滑过去、也错开（标题截断当场，§6 第 3 条） | `ApplyKeyHint`、`Motion.SlideFrom` |
| ClipRowView:384 | 图片行展开：裁着的小图 ↔ 整张交叉淡变，框跟着那条曲线长 | 同 | 一样 | — |
| 清单外：按下 | 整行 0.75 | 同 | 一样 | — |
| ClipboardPanelModel:849 | 单击选中、双击粘贴；Ctrl 勾、Shift 选一段；开着「单击直接粘贴」时单击就粘 | 同 | 一样 | — |

### 菜单（`ActionMenu`，`ClipShelfView` / `ClipboardPanelView` 里摆它的那几处）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| ClipboardPanelView:149、150；ClipShelfView:88、89 | 三种菜单出现：锚点那一角 0.92 → 1 + 淡入 snap；减弱时 0.12 只淡入；消失 0.10 淡出 | 同（减弱时 0.2，§6 第 8 条） | 一样 | — |
| ClipboardPanelView:115、127、140；ClipShelfView:133、144、154 | 鼠标停在哪行就选哪行（真的动了才算、不滚） | 菜单在鼠标底下开出来、打字过滤后行换了，鼠标没动也抢走键盘的选中 | 改了 | `ClipPalette.PointAt`（`_pointerAt`） |
| 清单外：进 / 出子列表 | 行当场换，「‹ 标题」和外框高 settle | 新的一级整块淡入、高当场 | 改了 | `ClipPalette.Resize` |
| 清单外：键盘选中滚进来 | 连上面的分节线一起露 | 只露那一行 | 改了 | `IsSectionHead` |

### 卡片样式（`ClipShelfView` `ClipCard`）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| ClipCard:70 | 悬停淡底 easeOut 0.10，选中的不出；面板收起时清掉 | 同；收起时卡都拆了重建 | 一样 | — |
| 清单外：选中圈、勾选圈、勾中的底 | 当场换，没有动画 | 选中圈淡变、对勾弹出来（自己加的） | 改了（去掉） | `ClipCardView.SetSelected` `SetChecked` |
| ClipCard:274 | 按着 Ctrl 时页脚左边的键帽：写着 `.transition(.opacity)`，外面没有动画，实际当场出来、标题当场让开 | 当场 | 一样（让 60，mac 32：Ctrl+1 比 ⌘1 宽） | — |
| ClipShelfView:454 | 滚到选中的那张：键盘 snap、点选 glide、连发 / 换列表 / 到头尾当场 | 系统自带的滚动动画（不是弹簧、连着按追不上） | 改了 | `ClipShelfView.Reveal` `OnRendering` |
| ClipShelfView:485–494、506 | 竖滚轮改写成横的 | 自己接滚轮横着滚；正往选中的滚时拨了就停 | 一样（做法不同） | `OnWheel` |
| 清单外：倾斜 | 没有（倾斜是便签墙的） | 没有 | 一样 | — |
| 清单外：面板升起 / 沉下 | 整扇窗口从屏幕底边升起 glide；收起沉四成 | 内容往上走 24；收起当场 | 改了（input，PLAN-v74） | `PanelEntrance.Rise`、`PanelStandIn.Hide(sinks)` |
| 清单外：删除、撤销之后滚到选中的那张 / 那行 | snap，和高亮同一条（`ClipboardPanelModel:1396、1421`） | 当场跳 | 改了 | `ClipboardPanel.Refresh` `reveal` |

### 对话框（`Dialogs.swift`）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| Dialogs:24、53、59 | 卡落下 8（卡片样式从下往上）+ 淡入，settle | 落下有，淡入 0.12 | 改了 | `ClipDialogHost.Present` |
| Dialogs:31 | 压暗层（黑 0.2）随 settle 淡入淡出 | 和卡一起淡，关掉时一起没 | 改了 | `_dim`、卡片样式 `SetShelfScrim` |
| Dialogs:56 | 关掉：卡 easeIn 0.10 淡出 | 靠一个定时器等 | 改了 | `Close`（去掉 `_hideTimer`） |
| Dialogs:193、210、275、338、415、471、698、708 | Esc 关对话框；改名时 Esc 只退改名 | 同 | 一样 | — |
| Dialogs:239 | ⌘↩ 保存 → Ctrl+Enter | 同 | 一样 | — |
| Dialogs:476、484、545、559 | 报错那行淡入 / 淡出，表单跟着长高 / 变矮，pop | 出来时长高有、淡入 0.12；收回去当场没 | 改了；卡片样式面板的高当场（§6 第 4 条） | `ClipDialogs` 报错行、`ErrorGap` |
| Dialogs:570、581 | 拖着的跟手、别的让位 snap | 同 | 一样 | — |
| Dialogs:582 | 右键：改名、上移、下移、删除 | 同 | 一样 | — |
| Dialogs:586–589 | 读屏自定义动作 | 右键菜单、行尾按钮、键盘 | 近似（§6 第 7 条） | — |
| Dialogs:626 | 行尾「−」的提示「删除（Ctrl+Delete）」 | 同 | 一样 | — |
| Dialogs:649 | 拖过 4 pt 才算拖 | 同 | 一样 | — |
| Dialogs:653、660 | 跟手 track，松手 snap 接上拖的速度 | 跟手当场（不带速度），松手从静止滑到落点 | 改了 | `ClipGroupList`、`Motion.SlidY` |
| Dialogs:748、771 | 新建、删除一行：settle 展开 / 收起 | 新建淡入 0.12；删掉的当场没、别的让位 | 改了 | `ClipGroupList` `_gone` |
| Dialogs:762 | 上移、下移 snap | 同 | 一样 | — |

### 透镜和放大预览（`LensView` `PreviewView` `QuickLookView`）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| LensView:210、384、429；PreviewView:513 | 悬停提示：原文 / 美化、复制色值、文件路径 | 同（找不到的文件多写「找不到了」） | 一样 | — |
| LensView:375；PreviewView:283 | 复制图标 ↔ 绿勾，1.2 秒换回 | 勾从 0.6 弹出来 | 近似（§6 第 2 条） | — |
| QuickLook 打开（清单外，`QuickLookView`） | 从选中的那一条长到目标，弹簧 0.42 / 0.12，淡入 0.12 | 在目标位置淡入落下 | 改了 | `ClipQuickLook.Show` `MoveTo` |
| QuickLook 收起（清单外） | Ctrl+Y / Esc：0.24 s 缩回去 + 淡出；没地方缩、点了别处：原地整扇淡 0.10；开菜单、开对话框、面板收起：当场没；减弱时原地淡 | 当场没 | 改了（做法见 §6 第 5 条） | `Hide` `OnLeaving` `OnForegroundChanged` |
| PreviewView:38、41、42 | 换条目：新的淡入 + 从下 4 pt、旧的淡出，0.12；连发、减弱时不播 | 升 4、淡入有，走的是 snap 弹簧；旧的当场没 | 改了 | `Motion.RiseIn(4, 0.12)`、`FadeAway(_body)` |
| 清单外：换条目时窗口大小 | settle，带着眼下的速度 | 当场跳 | 改了 | `MoveTo(…, Settle)` |
| PreviewView:75 | 页眉底色随来源换：smooth 0.25 | 同（旧底盖着淡出 0.25） | 一样 | — |
| PreviewView:206 | 收藏胶囊的星：换样子 + 弹一下 | 同（弹一下） | 一样 | — |
| PreviewView:242 | 胶囊按下 0.97，easeOut 0.10 | 同 | 一样 | — |
| PreviewView:371、372、390、451 | 链接的标题、图标、头图到了：settle 淡过去 | 标题、图标当场换 | 改了 | `ClipLinkLens` |
| PreviewView:454、478 | 扫光 1.3 秒一趟（那层自己 settle 进出，看不见时停）；减弱时静止淡白 0.14 | 扫光当场出、当场没 | 改了 | `ClipLinkLens.Sweep` |
| PreviewView:733、736 | 大卡正文里按空格收回大卡、按住不算 | 搜索框空着时可以；有搜索词时会打进搜索框 | 改了（选着字时，§2 第 7 条） | `OnKeyDown` Space |

### 拖出去、键盘、记录、粘贴（只有行为，没有动画）

| mac 文件:行 | 是什么 | Windows 原来 | 结论 | 改在哪 |
|---|---|---|---|---|
| ClipDrag:19、39、86、91、92 | 拖勾着的就拖全部；放成了才算完成（收起没固定的面板） | 同（`DropCompleted` 看结果） | 一样；小卡和阈值近似（§6 第 6 条） | — |
| ClipboardPanelModel:545 | Esc 一层一层退：大卡 → 子菜单 → 菜单 → 对话框 → 待删的标签 → 搜索词 → 多选 → 收起 | 同（菜单、对话框在各自的键盘处理里先接） | 一样 | — |
| ClipboardPanelModel:1417；ClipboardStore:40、263、299、306 | 删除进撤销栈、恢复、说一声 | 栈同；被筛选挡住时不说 | 改了（A8） | `UndoDelete` |
| ClipboardWatcher:113、118、119、155、234–236、333、377、385、394、399 | 数按键次数认「连按两下 ⌘C」 | 直接听键盘 | 不适用（MAC-DIFF 已有） | — |
| Paster:216、217、243、244、258、260 | 合成 ⌘V / ⌘C / ← | A1 | 改了 | `Paster.cs` |
| KeywordTap:69、70、130、133、151 | 听键和鼠标点击（点了就清空缓冲）、合成退格 | 听键同；点击不听，换窗口才清（MAC-DIFF 已有） | 近似（老条目） | — |

**做不到 / 近似的合计 9 条**，就是 §6「加上」那 9 条。其余全是「一样」或「改了」。

### 量出来该是多少（`--motion-screen-test`，正常动画）

弹簧停稳的时间 = `SpringSpec.SettleSeconds`；报告里「停稳在 ms」从动手那一刻算，窗口露面的那几段另加等第一帧的几十毫秒。

| 段 | 该看到 |
|---|---|
| `clip-02-down` `05-up` | 高亮和行一起走，约 230 ms 停稳；旧透镜 100 ms 淡掉，新透镜 160 ms |
| `clip-04-held` | 每一帧都是停住的样子，没有中间帧 |
| `clip-06-top` `07-untop` `14-delete` `15-undo` | 让位约 350 ms 停稳，不冲过头；要滚的话滚动和高亮约 230 ms；图标弹那一下约 500 ms |
| `clip-08-menu` | 约 230 ms，0.92 → 1；`11-menu-close` 100 ms 只淡 |
| `clip-09-submenu` `10-back` | 行第一帧就换好；外框的高约 350 ms |
| `clip-12-extend` `13-uncheck` | 高亮、勾选圈、标题让位同一条，约 230 ms |
| `cards-02-down` `03-down-x3` | 排滚动约 230 ms，连着按接着速度走、不顿 |
| `*-20-look` | 四条边一起动，约 580 ms 停稳（350 ms 时已经看着到位），冲过头不到 1%；淡入 120 ms；没有整块白 / 黑的帧 |
| `*-21-look-down` | 大小约 350 ms，不冲过头；内容 120 ms |
| `*-22-look-held` | 没有中间帧 |
| `*-23-look-close` | 正好 240 ms，亮度一路往底板走、不冒尖 |
| `*-24-dialog` `26-dialog-close` | 进来约 350 ms；出去卡 100 ms、压暗约 350 ms |
| `clip-25-dialog-error` | 红字那行长出来约 500 ms，冲过头约 3%；`cards-25` 高度第一帧就到位 |

`KITTY_REDUCED_MOTION=1` 时：位移、缩放、滚动全是第一帧到位，只剩 0.2 秒以内的淡入淡出。

### 新功能细节核对（A1–A9）

| 细节 | mac | Windows |
|---|---|---|
| 借多久 | 1 秒 | 1 秒（`ClipboardBorrow.RestoreDelayMs`，单测钉住） |
| 期间别人写过 | 不放回 | 不放回，按剪贴板序号认 |
| 连着借 | 拿头一次存下的 | 同（`SecondBorrowGetsTheFirstOriginal`） |
| 借之前是空的 | 放回时清空 | 清空，不留只有标记的空壳 |
| 借的时候的标记 | 「临时」，别的工具不记 | 不进系统历史、不上云、别的剪贴板工具不记，三个标记 |
| 放回的标记 | 「临时」，别的工具不记 | 不进系统历史、不上云；原来带「不要记录」的三个都放回 |
| 存不全 | 不会（每种类型都存） | 不借：片段不展开、划词不发 Ctrl+C |
| 放回时剪贴板打不开 | 不会 | 留在账上，隔 300 ms 再试（`FailedReturnStaysOnTheBooks`）；退出时当场多试 |
| 剪切的文件 | 类型全在，还是移动 | 带上 `Preferred DropEffect`，还是移动 |
| 没粘成 | 当场放回 | 同 |
| 图和文件一起来 | 只有一个静态图文件、同时有图、没有字 → 记图 | 同；后缀表 png / jpg / jpeg / tif / tiff / heic / bmp（`OneStillImageFileWithPixelsIsAnImage`） |
| 读空几轮 | 3 轮 | 3 轮，每轮隔 `SettleMs` |
| 等上屏 | 每 20 ms 一次、最多 16 次 | 同 |
| 恢复被挡住的话 | 「已恢复 N 条，现在的筛选里看不到」，大卡开着走岛 | 同一句，大卡开着走顶上的提示 |
| 日志 | — | `clipboard.returned` `clipboard.return-failed` `clipboard.return-dropped` `clipboard.borrow-refused` `clipboard.skip-unread` `snippet-typing.skip reason=…`，只有数字和哪一种 |

## 8. 复查（第二轮，2026-12-31）

独立复查 16 条：必修 3、该修 8、可不修 5。每条都在代码里走通了：**改了 14 条、归 trans 1 条（第 4 条）、没改 1 条**。第 1、2 条的划词那一半也在 trans 手上的 `SelectionReader.cs`，这边把接口备好了（§3.9 第 1 条）。

| # | 说的是什么 | 结论 | 改在哪 |
|---|---|---|---|
| 必修 1 | 到点放回时剪贴板打不开，原内容就没了 | 改了：留在账上，隔 300 毫秒再试；退出时当场多试；粘贴队列等它放回来才粘 | `ClipboardFormats.PutBack`、`ClipboardService.ReturnAgainAsync`、`PasteQueueHost` |
| 必修 2 | 存原内容没成也照借 | 改了：null = 不借；片段先存、再删关键词 | `CaptureSnapshot`、`SnippetTyping.Borrow` |
| 必修 3 | 快照空的 / 缺一块也当存好了 | 改了：说有却没给、图太大、只有元文件、整个是空的都给 null | `CaptureSnapshot`、`ClipboardRestore.Loses`（单测） |
| 该修 4 | 划词没选中东西也把剪贴板换成缩水的一份 | 归 trans | `SelectionReader.cs` |
| 该修 5 | 剪切的文件借完变成复制 | 改了 | 快照的 `DropEffect` |
| 该修 6 | 展开的片段进了 Win+V、云剪贴板 | 改了：三个标记；放回去也补上不上云 | `ClipboardWriter.WriteText(borrowed:)`、`MarkQuiet` |
| 该修 7 | 没粘成时不放回 | 改了，照 mac 当场放回 | `SnippetTyping.ExpandAsync` |
| 该修 8 | 接着打字还是会删错 | 改了：慢的几步挪到删字之前，核完马上删 | 同上 |
| 该修 9 | 等上屏时切走了窗口，退格发到别处 | 改了：退格前核窗口，每次问 UIA 最多 300 毫秒 | `StillThere`、`WaitTypedAsync` |
| 该修 10 | 图「没给」当成「太大」，也不再试 | 改了 | `ReadBlobWithin` 的 `Miss` |
| 该修 11 | 删除、撤销后列表当场跳 | 改了：snap，两种样式都是 | `ClipboardPanel.Refresh` |
| 可不修 1 | 勾选圈、筛选标签的时长用了感知时长 | 改了：用停稳时长 | `ClipRowView.SetChecked`、`UpdateFilterChips` |
| 可不修 2 | 放大预览换条目，旧正文当场没 | 改了：垫在新的下面 0.12 秒淡掉 | `ClipQuickLook.Show` |
| 可不修 3 | 放大预览长出来时窗口的底第一帧就是实的 | **没改**：露面的同时四条边还在每帧动，替身盖不住一扇正在变大的窗口；露面也叠分层窗口，会把 R416 最大的风险（分层 + 亚克力变黑）从收起带到打开。底板第一帧只有选中那一行那么大，0.12 秒的差别看不大出来。R416 ② 真机过了可以再加 | — |
| 可不修 4 | 写剪贴板失败还去等放回 | 改了：没写成就不等，当场结清 | `SnippetTyping.Borrow` |
| 可不修 5 | 8 位字节的 RTF 借一次变问号 | 改了：HTML、RTF 存原字节 | `ClipboardSnapshot` |

**顺着同类再过一遍，自己又找到的**（放大预览收起的几条路，第一轮只看了 Ctrl+Y）：
- 开菜单、开对话框时大卡带着动画缩回去；mac 是当场没 → 改了（`OpenPalette`、页脚「操作」、`OnDialogOpened`）。
- 面板固定着时点别的窗口，大卡不收；mac 收（大卡自己听「点了外面」，不看固定）→ 改了（`OnForegroundChanged`）。
- 选中的那条不在眼前时，mac 是整扇窗口淡掉，这边是分层窗口淡 0.24 秒 → 换成 input 的 `PanelStandIn`（input 留的话，PLAN-v74）。

**别的块留给 clip 的**：input 的大卡那条（上一行）做了；launch 的 `ClipListView.DimWhilePressed` 签名没动；notes 的 `shots/` 一起挪进 `damaged-…/` pin 已经做好（`Storage/Recovery.cs`）。

**查漏补的（第三份，gap-5 第 14 条）**：列表的行读屏只念标题和右侧小字 → 收藏夹、带格式、片段、已收藏接在后面一起念。展开的那块本来就另念「类型 · 前 200 字」（名字挂在透镜那层上，WinUI 会补读屏对象），不对的只有图片：念的是「图片 宽×高」，改成念识别出的字。
