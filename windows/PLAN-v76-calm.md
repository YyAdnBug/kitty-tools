# Kitty Tools Windows 版：第七十六版方案，calm 块（提醒、便签、状态屏、保持唤醒、睡眠关蓝牙）

2027-01-02。总表和约定在 `PLAN-v76.md`；mac 的差异是 `e1117d8a..18e6ef90`（这一块的改动都在 `0fe8ecc0` 里）。

**状态：在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v76-calm`，从 `claude/win-v76` 的 `ec7478f8` 切。交接 R520–R525，手测 5635–5662。
设置同步表：**Shared +0、C 组 +0**，没加设置键，`Settings.Version` 不动；没加 P/Invoke、没加包、没加热键号、没加图标；没有新文件（除了这一份）。

## 1. 逐条对照

mac 的路径都在 `macos/KittyTools/` 下，行号是 `18e6ef90` 的。

| mac | 是什么 | Windows 原来 | 怎么做 | R |
|---|---|---|---|---|
| `Reminders/ReminderPhrase.swift:124`（`Digits`）、`:307`、`:435`、`:645` | 一句话建提醒认汉字数字：「明天下午五点」「三点一刻」「两个半小时后」「十二月二十五日」「每天八点」「每月二十五号」；标题里的字不改写，「买一点水果」「三点水」「十分重要」不算时间 | 同样的毛病：`FixedSpans` 只认「一个半小时」几个固定说法，「明天下午五点」认成 15:00、「十一小时后」认成 1 小时 | **照做**。规则逐条搬；占有量词 .NET 没有，写成原子组 `(?>…)` | R520 |
| 同上，保持唤醒的「两个半小时」「到十八点」 | 跟着提醒的解析认 | 保持唤醒用的就是 `ReminderPhrase.Duration` / `Moment` | **照做**（不用另外改代码，补了单测） | R520 |
| `App/AppDelegate+Entry.swift:401`（`addReminder`） | 提醒全暂停着时新建的、到点早于暂停结束：说「提醒暂停到 X」「要到那之后才响」，带「恢复提醒」 | 照说「提醒建好了」，到点不响（`ReminderCenter.cs` 的 `AddAndAnnounce`） | **照做**。托盘「N 分钟后提醒我」和启动器都走这一个入口 | R520 |
| `Launcher/LauncherModel+Search.swift:1093` | 启动器那一行的副标题说「提醒暂停着，恢复后才响」 | 没有 | **照做**（`ReminderLauncher.Items` 多一个参数） | R520 |
| 设置 › 提醒里新建的 | mac 也不出提示（列表顶上写着暂停到几点） | 一样 | **已有**（一样不出）。便签没有建提醒的入口，两边都没有 | — |
| `Reminders/ReminderCenter.swift:890` `:898` `:928`（`clearStaleLock`） | 「解锁」的通知漏了时，醒来 / 切回会话现读一次，已经不锁了就清掉，不然一条都不响 | 有：`_locked` 只由锁 / 解锁的通知改，`BackIfUnlocked` 看到它是 true 就什么都不做 | **照做**，两处（切回会话、醒来）都从 `BackIfUnlocked` 走 | R520 |
| `Reminders/ReminderCenter.swift:42` `:560`、`StatusScreen/StatusScreen.swift:465` `:502` `:931`、`StatusScreenView.swift:239` `:304` `:390` | 到点进状态屏：标题下面写「提醒：X」，胶囊上写它代替标题，读屏先念它，退出后提示「刚才的提醒：X」；熄屏不写；拦不住了退出的照旧「状态屏已结束」 | 只有状态自己的标题；一次性的进去就删了，看不出提醒的是什么 | **照做**（字号 = 标题 × 0.36、半粗、主文字色、离标题 0.25 倍、最多两行） | R523 |
| `StatusScreen/StatusPicker.swift` 空格进入 | 空格 = Enter | 不认（`StatusPicker.OnKeyDown`） | **照做** | R523 |
| `StatusPicker.swift:236`、`Notes/NoteCaptureView.swift:195`（底栏的字按钮停着 / 按下有底） | 原来没有 | 底栏的动词按钮是系统按钮，停着、按下本来就有底（`Shell/Ui/PanelFooter.cs` 的 `Verb`） | **已有** | — |
| `KeepAwake/KeepAwake.swift:65` `:289` `:357` | 锁着屏时自动停掉的手动那一段（锁屏、电量低、节能模式都算）：解锁时用警告色说，带「接着保持唤醒」，接到原来那个时刻；原因还在的说接上电源再开；过了点的不给按钮 | 只记「因为锁屏停的」，说一句「再开一次」，没按钮；锁着时因为电量低停的不说 | **照做** | R521 |
| `KeepAwake.swift:268` | 定时的时段里按快捷键开成无限期：说「改成一直保持了，不再到 X 自动停」 | 没说 | **照做** | R521 |
| `KeepAwake.swift` 「没有开始保持唤醒」用警告色 | | 普通色 | **照做** | R521 |
| `BluetoothSnooze/BluetoothSnooze.swift:177` `:194` | 醒来没能打开蓝牙：等解锁了再说，带「再试一次」，开没开起来都说 | 醒来就说（锁屏上看不见），只有「打开设置」 | **照做**，两个按钮都留 | R522 |
| `BluetoothSnooze.swift` 里逐个连回外设的改动 | | 没有这一步 | **不适用**（没有对已配对设备发起连接的公开接口，MAC-DIFF 已有） | — |
| `Notes/NotesWindow.swift:1097` `:1102` `:1110`、`NotesWindowView.swift:159` | 搜索框里 ↓ 进列表 / 墙、选中第一条；Enter 打开它、光标进正文；Esc 清掉搜索；输入法组字时归输入法 | Esc 有（组字时也抢，把拼音和搜索词一起清了）；↓、Enter 没有 | **照做**，组字时三个键都不抢 | R524 |
| `NotesWindow.swift:109` `:113`、`NotesWallView.swift:273` | 清掉搜索后滚到选中的那条 | 停在最顶上：`RevealRow` / `RevealWall` 只在选中的换了时滚 | **照做** | R524 |
| `NotesWallView.swift:452` | 墙上 ⌘ / ⇧ 点勾选后墙拿焦点：不然搜着时按 Delete 删的是搜索词 | 有：卡片的按下标成已处理，焦点留在搜索框里（`OnCardPressed`） | **照做**。列表那边点一行系统自己就把焦点拿走了，没有这个毛病 | R524 |
| `NotesWindowView.swift:408`（`NotesList`）、`NoteRow` | 边打字左栏那一行跟着变；列表整个按 == 跳过不重画 | 攒 250 ms 才重排，一直打就一直不变（每个字都重新计时） | 那一行**照做**；跳过重画**不适用**：Windows 的行本来就只换变了的（`FillRows`、`RowKey`） | R524 |
| `Notes/NoteSheet.swift:130` `:205` `:250` | 便签头部：纸色圆点能点的宽 12 → 20、停着按下有底；图标按下有底 | 停着、按下都有底；圆点能点的只有 12 宽 | 圆点 **照做**（20 宽，占的地方还是 12）；按下的底 16% → 18% | R525 |
| `Notes/NoteCaptureView.swift:253` | 快速记一条里图上的「拿掉」能点的 14 → 24，按下缩一点 | 20，不缩 | **照做** | R525 |
| `Notes/NoteDeckView.swift:247` `:263` `:271` | 屏幕边缘那一列底下「+N」「+」停着、按下有底 | 有（`NoteDeckUi.HudSkin`） | **已有** | — |
| `NoteDeckPanel.swift`、`NoteFloatPanel.swift` `allowsToolTipsWhenApplicationIsInactive` | 本 App 不在前台时悬停提示也出 | WinUI 的悬停提示不看前台 | **不适用** | — |
| `Settings/ReminderDetail.swift`、`RemindersTab.swift` 的 `LaterSections` 分批、`remembersScroll` | 一帧里少排几节、返回停在原来的位置 | — | 分批**不适用**（绕 SwiftUI 的，Windows 没有这条卡顿的依据）；停在原来的位置、能点的行按下有底归 settings 块 | — |
| `Settings/StatusPresetDetail.swift`、`StatusScreenTab.swift` | 新建的状态一样没改就返回不留空条 | — | 归 settings 块（PLAN-v76 §1 那一行） | — |
| `StatusScreen/StatusEmoji.swift` | 只改注释 | — | **不适用** | — |

## 2. 替用户定的

1. 「再试一次」旁边把 Windows 原来的「打开设置」留着：再试还是不行时要去系统设置里开，少一步找。
2. 便签搜索框里 Esc：没有搜索词时照旧交给窗口（有勾着的就清掉勾选），mac 这时什么都不做。
3. 搜索框里按 ↓ 到列表以后那一行有系统的键盘焦点框（mac 没有）：Windows 的列表都这样。
4. 蓝牙等解锁时每 2 秒现读一次会话（同状态屏的做法），不只靠解锁的通知——它会漏，正是这一轮修提醒的那一条。

## 3. 交接（先核对、再真机看）

先编过、单测全过。新加和改过的：`ReminderTests.Phrase_ChineseNumerals`（新）、`Phrase_Repeating`、`Launcher_ItemsAndPrompts`、`KeepAwakeTests.ParsePhrases`、`KeepAwakeTests.StoppedOffersToResume`（新）、
`NoteCaptureRulesTests.WindowSelectionAndDragLanding`、`L10nTests` 白名单一行。

- **R520 提醒**：`Core/ReminderPhrase.cs`（嵌套类 `Digits`）、`ReminderSchedule.cs` 的 `ReminderCheck.WaitsForPause`、`ReminderLauncher.Items`、`ReminderCenter` 的 `AddAndAnnounce` / `PauseTitle` / `Resume` / `BackIfUnlocked`、`TrayMenu`（两处去重）。
  怎么核的：把 C# 里的正则抽出来，用 Python 写了一份同样逻辑的镜像，mac 新旧的期望值、Windows 原有的期望值全部对上（0 条不符），「换过的再换一遍还是它」也查了。**.NET 里没跑过**。
  最可能断的：`[GeneratedRegex]` 的写法用 `const` 拼接、`SpanPattern` 的变长后顾（`(?<=(?:小时|钟头)[…]{1,3})`）。单测不过先看这两处。
  静态检查会列 `ReminderPhrase.cs` 的 `match.Groups` 等四条「Match 没有这个成员」：误报，按名字撞上了 `ScrollStitcher` 里嵌套的 `Match`，这里是 `System.Text.RegularExpressions.Match`（同 `ServiceIconRules.cs`）。
- **R521 保持唤醒**：`KeepAwakeHost` 的 `_stoppedWhileLocked`（代替 `_stoppedByLock`）、`SayStopped`、`Resume`；说什么是 Core `KeepAwakePlan.Stopped`。
  先核对：锁着屏时停掉、解锁那一刻只说一次；解锁的那次重算里 `Paused` 已经是新的（不然会一直说「接上电源后可以再开」）。
- **R522 睡眠关蓝牙**：`BluetoothSnoozeHost` 的 `TurnOnAsync` / `FailedAsync` / `RetryAsync`。先核对：等解锁的时候又睡下去，`_generation` 变了就不再接着，`BluetoothSnoozeHeld` 还在、下次醒来重新试；日志 `bluetooth-snooze.not-back` → `retry` → `back`。
- **R523 状态屏**：`StatusScreenHost.Enter(…, reminder:)` → `StatusScreenPanel` → `StatusScreenView.BuildColumn` / `ClearContent`；`StatusPicker` 空格。先核对：告示、透出、不遮屏三种样子里那一行都在；自己进的没有这一行；
  全屏提醒（`ReminderScreen`）也用 `BuildColumn`，没传 `reminder`，样子不该变。
- **R524 便签搜索**：`NotesWindow` 的 `OnSearchKeyDown` / `EnterResults` / `OpenFirstResult` / `FocusRow`、`TextChanged` 里清掉 `_rowRevealed` / `_wallRevealed`、`OnStoreChanged` 里当场换一行；Core `NotesWindowRules.FirstResult`。
  最可能断的：① `FocusRow`——`ScrollIntoView` 之后 `UpdateLayout`，再取那一行的容器给焦点；取不到时焦点给整个列表，接着按 ↓ 会从第一行走。② 微软拼音挑候选时按 Enter / Esc / ↓：靠 `TextCompositionStarted / Ended` 加 0xE5，
  同剪贴板的搜索框；要是上屏的那一下 Enter 在组字结束之后才来，会把第一条便签打开——看手测 5651。③ Enter 之后同一下的回车有没有打进正文（手测 5649）。
- **R525 便签小处**：`NoteSheetView` 圆点 20 宽、左右外边距 −4；`NoteCaptureWindow` 图上的 ×。先核对：圆点左边还和正文的字同一条线，标题没有被挤开；× 画的位置没动。

### 3.9 给别的块

- **settings**：速查表「状态屏」那一组里 Enter 那一行可以添上「空格」（`Settings/ShortcutsSheet.cs:930` 起；mac 的速查表没加）。新建的状态没改就返回不留空条归你们；提醒本来就是第一次改动才存。
- **panels**：没动共用件。`LauncherModel.cs` 只在 `ReminderLauncher.Items(…)` 那一行多传了 `ReminderCenter.PausedUntil`。
- **island**：没动 `Shell/Notice*`。保持唤醒的提示照旧是 `NoticeHost.ShowWith(…, Glyphs.CafeFilled, …)`。

## 4. 手测（5635–5662，写法照 `HANDTEST.md`）

提醒
- 5635 ★ 启动器打「提醒 明天下午五点 开会」→ 那一行写明天 17:00、标题「开会」；Enter 建好。
- 5636 ★ 「提醒 两个半小时后 关火」「提醒 三点一刻 接孩子」「提醒 十二月二十五日八点半 买礼物」→ 时间都对，标题里没有剩字。
- 5637 「提醒 明天三点 买三个苹果」→ 标题还是「买三个苹果」，不变成「买3个苹果」。
- 5638 「提醒 买一点水果」「提醒 十分重要的会」→ 认不出时间，不乱建。
- 5639 「提醒 每天八点 吃药」「提醒 每隔两小时 喝水」「提醒 每月二十五号九点 还信用卡」→「新建提醒：…」，Enter 推进详情页，规则对。
- 5640 保持唤醒插件开着，启动器打「awake 两个半小时」「保持唤醒 到十八点」→ 列出 2 小时 30 分钟 / 到 18:00。
- 5641 ★ 托盘「暂停全部提醒」1 小时，启动器打「提醒 10分钟 喝水」→ 副标题结尾「提醒暂停着，恢复后才响」；Enter → 提示「提醒暂停到 X」「「喝水」建好了，要到那之后才响」，有「恢复提醒」「编辑」。
- 5642 接着按「恢复提醒」→「提醒恢复了」，托盘里不再写暂停；10 分钟后照响。
- 5643 同样暂停 1 小时，打「提醒 2小时 喝水」→ 照旧「提醒建好了」，不提暂停。
- 5644 锁着屏切到别的 Windows 用户、再切回来解锁，等一条到点的 → 照响（原来可能一直不响，直到下次锁屏再解锁）。

状态屏
- 5645 ★ 一条提醒的方式选「状态屏」、到点 → 状态标题下面有一行「提醒：<标题>」，随说明一起淡进来；按住 Esc 退出 → 提示「刚才的提醒：<标题>」。
- 5646 同上，状态的样式换成透出、不遮屏各来一次 → 透出同告示；不遮屏的胶囊上写「提醒：<标题>」。标题很长时最多两行 / 一行截断，不盖住别的。
- 5647 自己从选择面板进状态屏 → 没有这一行，退出照旧「状态屏已结束」。
- 5648 选状态的面板里按空格 → 进入选中的那个。讲述人开着：提醒到点进来时先念「提醒：…」。

便签（全部便签窗口，便签墙和列表各一遍）
- 5649 ★ 搜索框里打两个字、按 Enter → 打开第一条结果（墙上放大成编辑卡），光标在正文里，正文没有多出一个空行。
- 5650 ★ 搜索框里打字、按 ↓ → 选中第一条结果，接着按方向键在结果里走，按 Delete 删的是便签。
- 5651 ★ 微软拼音打搜索词，候选窗开着时按 ↓、Enter、Esc → 都归输入法：换候选、上屏、取消，便签不动、搜索词不清。
- 5652 ★ 搜着时选中靠后的一条，按 Esc（或点 ×）→ 搜索清掉，滚到还选中的那条，看得见。
- 5653 ★ 便签墙上搜着词，Ctrl 点两张卡片、按 Delete → 删的是这两张便签，搜索词没动；提示里能撤销。
- 5654 列表视图，在正文第一行连着打字不停 → 左栏那一行的标题、预览跟着每个字变，别的行不闪。
- 5655 列表视图的最近删除里搜、按 Enter → 只选中第一条、不进正文（只读）。
- 5656 便签头部的纸色圆点：指针停在圆点边上一点点的地方也点得中；停着、按下都有淡底；圆点左边和正文的字对齐。
- 5657 快速记一条里贴一张图，指针停上去点右上角 ×（点偏一点）→ 拿掉，按下时缩一下。

保持唤醒、睡眠关蓝牙
- 5658 ★ 保持唤醒设置里打开「锁屏后停」和「屏幕也不熄」，手动开 2 小时，锁屏再解锁 → 警告色的「锁屏时停了保持唤醒」，按「接着保持唤醒」→ 接到原来那个时刻（不是再来 2 小时）。
- 5659 同上开 1 分钟，锁着等过了点再解锁 → 只说停了，没有按钮。
- 5660 定时的时段里按保持唤醒的快捷键 → 说「改成一直保持了，不再到 X 自动停」；时段外按的照旧。
- 5661 笔记本：锁着屏时拔电源、电量低于阈值，解锁 →「已停止保持唤醒」「… · 接上电源后可以再开」，没有按钮。
- 5662 睡眠关蓝牙：合盖睡下，醒来前把「允许应用控制设备无线电」关掉（或拔掉蓝牙适配器）→ 解锁后才出「蓝牙没能重新打开」，有「再试一次」「打开设置」；恢复以后按「再试一次」→「蓝牙打开了」。

## 5. 更新日志

```json
[
  ["提醒", "feat", "一句话建提醒认得汉字写的时间：「明天下午五点」「三点一刻」「两个半小时后」「每天八点」", "Typed reminders now understand times written in Chinese numerals, such as “明天下午五点” or “两个半小时后”"],
  ["提醒", "fix", "提醒全暂停着时新建的，会说清要到暂停结束才响，能当场恢复；解锁以后提醒不响的情况也修好了", "Creating a reminder while reminders are paused now tells you it won’t go off until the pause ends and lets you resume right there; reminders no longer stay silent after some unlocks"],
  ["状态屏", "feat", "提醒到点进入状态屏时写着是哪条提醒，退出后再说一遍", "When a reminder opens Status Screen, the screen shows which reminder it was, and you’re told again when you leave"],
  ["便签", "feat", "全部便签的搜索框：↓ 进结果、Enter 打开第一条、Esc 清掉搜索并回到选中的那条，用输入法选字时不抢键", "In the All Notes search box, ↓ moves into the results, Enter opens the first one, and Esc clears the search and returns to the selected note, without stealing keys from your input method"],
  ["便签", "fix", "便签墙上搜着时勾选几张再按 Delete，删的是便签不再是搜索词；边打字左边那一行跟着变", "On the note wall, pressing Delete after picking notes during a search now deletes the notes instead of the search text, and the list updates as you type"],
  ["保持唤醒", "ui", "锁屏时停掉的，解锁后能一键接着原来那一段", "If Keep Awake stopped while the screen was locked, you can pick up where it left off after unlocking"],
  ["睡眠关蓝牙", "fix", "蓝牙没能重新打开时，等你解锁了再提示，带「再试一次」", "If Bluetooth doesn’t come back on, you’re told after you unlock, with a Try Again button"]
]
```

## 6. `MAC-DIFF.md` 要加 / 要删的

- 要加一条（便签）：全部便签的搜索框里没有搜索词时按 Esc 交给窗口（清掉勾选），mac 什么都不做。
- 要加一条（睡眠关蓝牙）：没能重新打开的提示多一个「打开设置」。
- 没有要删的。
