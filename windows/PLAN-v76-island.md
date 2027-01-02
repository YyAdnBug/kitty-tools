# PLAN-v76 · island：刘海岛、文件暂存、窗口切换器、窗口布局

总表、分工、约定在 `PLAN-v76.md`。mac 的差异：`git diff e1117d8a 18e6ef90 -- macos/KittyTools/<文件>`；下面 mac 的行号是 `18e6ef90` 的。Windows 的行号是改之前的（`ec7478f8`），写「现在」的是改完的。

**状态：在 Mac 上写的，没编译、没跑单测、没上机。** R 号 540–546，手测 5755–5802。Shared +0、C 组 +0（新动作走 `hotkey:<动作>`，从 `SettingsDefaults.DefaultHotKeys` 来，不另加设置键）。没有新的英文（要用的 8 句 Mac 表里都有），没有新图标。

## 1. 逐条对照

### 1.1 刘海岛

| mac | 是什么 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `Shell/Island+Activity.swift` 196–245（`hold` `release` `park`）、`Island.swift` 728–745（`show` 里的 busy、`swap`）、1230、1428 | 带「停止」的长活占着自己那条进行中：来了别的提示不算它的结果，缩进耳朵；没有耳朵可挂的先放一边，那一条收起时换回来 | 谁来都把它收掉：`ShowCore` 一进来就删 `progress` 那件活动（`Notice.cs:975`），刘海岛没添加时（没有两边）一去不回，「停止」跟着没了 | **照做**（R540） |
| 同上 728 | 手停在进行中的那条上时，来的是它的结果就原地换，来的是别的事照样排着 | 一律原地换（`Notice.cs:980`）：正要点「停止」时按钮被换掉 | **照做**：`NoticeRules.Waits`，有单测 |
| `Island+Board.swift` 72 | 那一张收起、换上排着的那条时，也先让占着的挪开 | 同上 | **照做**（都走 `ShowCore`） |
| `FileMoves.swift` 554、594–597、619；`VideoExport` `ShotUpload` 里同名的调用 | 哪些活要占：移动 / 压缩 / 解压、转 GIF / 压缩视频 / 修剪、上传；又排上一批时把缩着的展开几秒 | 没有 | **照做**：`ExplorerQueue` `VideoJobs` `ShotUploader` 各加两行；展开几秒给了 `NoticeHost.ExpandProgress`，由 explorer 那份接（§3.9） |
| `Island.swift` 875 起（`progress`） | 缩着的、排着的、放一边的各改各的进度 | 只认缩着的那一件 | **照做**（`AdvanceAway`） |
| `IslandActivity.swift` 192（卡片的小字） | 缩着的展开成卡片：「42% · 1.2 GB / 2.9 GB」整句在小字里，标题旁边没有读数 | 标题旁边写 42%，说得出百分比时小字整个不要——搬了多少、后面排着几批看不到 | **换做法**：只把「42%」那一段去掉，别的留着（`CapsuleActivities.ProgressDetail`，有单测） |
| `Island+Activity.swift` 67–71（`expandWing`） | 从耳朵上点开的卡片，鼠标没动也算停在上面，移开约 1.5 秒收 | 点开就是停着（`NoticeActivities.cs` `ExpandActivity` 的 `_hovered = !summoned`），离开走 `StartHideTimer(1500)`（:1204），正在播放、录制、提醒都走它 | **已有** |
| `Headphones.swift` 82–104、`OutputVolume.swift` 74–86 | 耳机图标先看型号：改过名的 AirPods 也认得出 | 没有耳机连接提示，播放卡片上没有输出设备和音量滑杆（`MAC-DIFF.md`「挂在刘海两边的活动」），一处都没有按耳机画的图标 | **不适用**。以后要做：Windows 只给得出设备名字和「这是耳机」（`PKEY_AudioEndpoint_FormFactor`）；型号要读蓝牙的厂商号、产品号（设备实例路径里的 `VID&…_PID&…`），只有走 A2DP 的传统蓝牙有 |
| `SystemNotices.swift` 231 起 | 耳机连上的提示用新图标 | 没有这几条系统提示 | **不适用** |
| `NextEvent.swift` 23、102–142、451–474 | 日程：加入会议的网址、开始时的提示怎么收 | 没有「下一个日程」（`PLAN-v61.md:13`，日历接口要包标识） | **不适用** |
| `Island+Echo` `IslandMenuItem` 的改动 | 菜单栏图标跟着变 | 没有菜单栏 | **不适用** |

### 1.2 文件暂存

| mac | 是什么 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `IslandShelf.swift` 79–178（`prune` `refresh` `isOnDisk`）、`Island+Shelf.swift` 260–320（`checked`） | 外接盘、网络盘上的文件看在不在挪出主线程；打开、显示、共享、压缩前先等它核完 | 一直在后台核：一块盘一组、最多等 2 秒、卡住的不再起第二次（`ShelfStore.CheckAsync`）；打开、显示、共享、压缩、拖出去之前都等 `UsableAsync`（`NoticeShelf.cs:599` 起） | **已有** |
| `IslandShelf.swift` 440–450 | 图标在主线程外取；没接上的画淡 0.4 | 没核过、没接上的按扩展名画、不碰盘，淡 0.4（`NoticeShelf.cs:554`） | **已有** |
| `IslandShelf.swift` 325–331 | 开着的时候推出 / 插上一块盘：那几个当场变淡 / 亮起来 | 只在叫出那一排、点一个、拖完之后核：开着时拔掉 U 盘，格子还是亮的 | **照做**（R541） |
| `Island+Shelf.swift` 411 | 拖出去的那一下照先前核好的，等不了盘 | `:786` 拖的时候在线程池里取 `StorageFile` | **已有** |

### 1.3 窗口切换器

| mac | 是什么 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `WindowSwitcher.swift` 9–11、174–190（先 `present(concealed:)` 再列窗口）、`OverlayPanel.swift` 156、437 | 一按快捷键就拿键盘，列窗口、等缩略图那段时间按的键不落到前台 App（原来 ⌘Tab 后马上按 Q 把前台 App 退了） | **有这个毛病，两条路都有**：普通热键——`Trigger` 先列窗口、开面板，最后才 `SwitcherHook.Capture`；换掉 Alt+Tab——钩子吞下 Tab、投给界面线程，界面线程轮到之前 `_capturing` 是 false，Q、W、字母原样放过去；手已经松开的（鼠标按键、「松开后保持开着」）从头到尾不收，面板拿到前台之前的键全给了前台程序 | **换做法**（R542）：mac 摆一块透明面板，Windows 用已经有的低级键盘钩子提前收着——抢前台要等系统让，钩子当场就管用 |
| `WindowFollow.swift` 78–88、120–135、`DockWindows.swift` 450 | 切过去了、键盘也在它身上，却还被别的 App 压着：0.15 秒后再抬一次；用户去了别处不动 | 没有：`OpenWindows.Focus` 拿到前台就算完 | **照做**（R543） |
| `HotKeyCenter.swift` 472、513、650、1040；`WindowSwitcher.swift` 36、174–178、196 | 「切换这块屏幕上的窗口」：没有默认键，这一次只列面板出在的那块屏、当前桌面上的，盖过设置里那两项 | 没有 | **照做**（R544）：托盘、主界面、启动器同样不列 |
| `DockPreviewLayout.swift` 60–130、`WindowSwitcher.swift` 1150–1210、`WindowSwitcherView.swift` 78、104、132 | 排不下时最底下写「还有 N 扇没列出来」，三种样式都有；图标样式在选中标题那一行上面 | 排不下的悄悄不列 | **照做**（R545），排法照 mac 单测 `planWrapsIntoLinesAndDropsWhatDoesNotFit` `plansCountWhatDoesNotFit` 的口径 |
| `WindowSwitcher.swift` 271–281、`DockWatcher.swift` `statusLabels`、`WindowSwitcherView.swift` `UnreadMark` | 程序坞图标上的未读数字 | 没有 | **做不到**：任务栏角标只有写自己的接口（`ITaskbarList3.SetOverlayIcon`、`BadgeUpdateManager`），没有读别人的；从任务栏的辅助功能名字里猜（「微信 - 3 条新通知」）要看系统语言、看程序写没写，不做 |
| `DockWindows.swift` 51–70（`ask`） | 不回话的 App 一遍里只等一次超时 | 列窗口一句都不问别的程序：标题、样式、框都是系统记着的（`OpenWindows.cs` 文件头） | **已有** |
| `DockWindows.swift` 606–632 | 一扇窗口的几个标签收着时只列一张 | 资源管理器、记事本的标签不是顶层窗口，列不出来 | **不适用** |
| `WindowSwitcher.swift` 231（第二遍起走缓存）、`SwitcherWatcher.swift` | 缓存、⌘Tab 上方那一块 | 每次现枚举，几毫秒；没有那一块 | **不适用** |
| `WindowSwitcherPage.swift` 101、`ExcludedAppsSection.swift` | 名单抽成共用的一组，加减钮挪到标题右边 | 一直是共用的 `AddAppList`（`SettingsWindow.cs:2953`），「＋ −」就在标题右边 | **已有** |

### 1.4 窗口布局

| mac | 是什么 | Windows 原来 | 怎么做 |
|---|---|---|---|
| `WindowLayout.swift` 71–97、152–161，`AppDelegate.swift` 183 | 全屏的、没摆过就还原、只有一块屏时移到别的屏：岛上写原因，不响 | 都只响一声（`WindowLayoutHost.cs:196` `Report`） | **照做**（R546），文案照 mac |
| 摆不动的（没焦点窗口、程序不让改） | 照旧响一声 | 响一声；以管理员身份运行的已经会说 | **已有** |
| `WindowPlacement.swift` 3 | 许可文件改了名字 | 归 settings（关于页的开源许可） | — |

### 1.5 归这一块、没有可跟的

- `DockPreview/` 其余（`DockPreview.swift` `DockPreviewView.swift` `DockWatcher.swift`：卡片全屏钮和右键菜单、全部最小化 / 关闭、缩略图大小、停着看整扇、⌘1–9、双开的 App、睡醒重挂），`Settings/DockPreviewTab` `DockPreviewWindowsPage`：Windows 没有程序坞预览，**不适用**。拖着文件停在卡片上切过去（`SpringOpen`，`DockPreviewView.swift` 441）它的窗口切换器也有：**照做**（R551，复查补的；图标样式没有，同 mac）。
- `HotKeyCenter.swift` 其余、`Shell/Plugin.swift` 259（程序坞预览的后台说明）、`AppDelegate+Lifecycle` 355 和 `+Startup` 101–143（访达扩展自己重新登记）：**不适用**。`+Startup` 73–98（报错日志的提示等带按钮的那条走了再出）：Windows 原来就每秒看一次、最多等 30 秒（`App/CrashLog.cs:95`），**已有**。
- `AppDelegate.swift` 288、326、396、413（保持唤醒、蓝牙、提醒进状态屏、剪贴板有没存的字）和 `AppDelegate+Entry` 409（提醒全暂停时新建）：归 calm、panels；958 起截图历史看文件在不在：归 shot。

## 2. 替用户定的

1. 全屏的窗口摆不了时，「全屏时藏起来」开着的话提示多半出不来：这时照旧响一声，别什么都没有（mac 的岛全屏时照出警告）。
2. 收着键盘的那段时间打的字不补给切过去的程序：丢掉（同 mac）。Alt+Tab 之后马上打字的人会少一两个字，比落进原来那扇好。
3. 再抬一次用 `SetWindowPos(HWND_TOP)`，只换叠放的先后、不再抢一遍前台；压着它的是置顶窗口、工具窗、点得穿的不算压着——那是它们本来的位置。
4. 「这块屏幕」是面板出在的那块（设置里「显示在」定的），不是鼠标在的那块（同 mac）。

## 3. 交接（编译后先核对的）

### R540 长活的进度盖住以后自己回来
- 改了：`Shell/NoticeBoard.cs`（`Hold` `Release` `ExpandProgress` `Park` `Unpark` `AdvanceAway`，活动的编号从一个 `progress` 换成 `progress:<标题>`）、`Shell/Notice.cs`（`_pending` 换成 `Waiting` 类、`ShowCore` 的排队和挪开、`Dismiss` `Hide` `HideIfShowing`）、`NoticeActivities.cs` `NoticeQuestion.cs` 各一处 `Park`；`Recording/VideoJobs.cs`、`Screenshot/ShotUploader.cs`、`ExplorerMenu/ExplorerQueue.cs` 各加 `Hold` / `Release`；Core `NoticeRules.Waits`、`CapsuleActivities.ProgressDetail`。
- 怎么走：刘海岛添加着（刘海、胶囊两种外形都一样，两边都能挂）→ 被顶掉时缩到两边，结果来了收掉；刘海岛没添加 → 放在 `_parked`，盖住它的那条收起时换回来；那一张开着、鼠标停在上面 → 来的进行中排着，进度照样往前走；有挂着的提醒、提问 → 先让它们，收了再换回来。没占着的（下载更新、正在保存、翻译中、识字）照旧：被顶掉就算了，再走一格时缩到两边。
- **先核对**：手测 5755、5757、5760。日志里有 `notice.progress-aside tucked=…`。
- **最可能断**：`Release` 没走到——活抛了没料到的错时进度会一直挂到 60 秒没动静才收（`ForgetProgress` 兜底）；三处都放在 `finally` 或者一定会走的 `End` 里，改那几个文件时别挪出来。按标题认：同时传两张图，先传完的那张把两张都放开，后一张退回原来的样子（代码里有 `ponytail:`）。

### R541 暂存跟着插拔盘
- 改了：`ShellRuntime.OnHiddenMessage` 收 `WM_DEVICECHANGE` 的 `DBT_DEVICEARRIVAL` / `DBT_DEVICEREMOVECOMPLETE`，架子上有东西才核一遍（同资源管理器右键那一份的写法）。
- 先核对：手测 5766。最可能断：有的 U 盘「安全弹出」以后盘符还在、读不出来——那是 `IOException`，算没接上，应该也会变淡。

### R542 一按快捷键就拿键盘
- 改了：`WindowSwitcherHost.cs`（`Trigger` 拆成 `Trigger` + `Begin`，新 `SettleKeyboard`）、`SwitcherHook.cs`（打开的那一下在回调里就收着，`Deliver`）。
- 收到什么时候：按着修饰键的收到松开；手已经松开的收到面板露出来（`OnRevealed`，系统一直不画时有 300 毫秒兜底）；没开成的（一扇都没有、正在截图、等菜单收完）`Trigger` 一出来就放。
- **先核对**：手测 5770–5776，尤其 5775（没开成时键盘有没有还回来——**没还的话整台电脑打不了字**，结束进程就恢复）。
- **最可能断**：哪条路出来没经过 `SettleKeyboard`。加新的 `return` 时都在 `Begin` 里加，`Trigger` 的 `finally` 会管。
- 管不到的：前台是以管理员身份运行的程序时钩子收不到键（系统不许）；普通热键从系统认出来到界面线程轮到之间那几毫秒。

### R543 切过去还被压着就再抬一次
- 改了：`OpenWindows.Focus` 末尾起一个 150 毫秒的单次计时器（`RaiseLater`，和 `Follow` 共用 `_following` 那个字段）；Core `SwitcherRules.IsCovered`（期望值照 mac `coveredOnlyByAnotherAppsWindowInFront`）。切换器、启动器搜窗口、截图「贴进 App」、点播放卡片切到播放器都走它。
- 先核对：平时切窗口日志里**不该**有 `windows.raise-again`；有的话看看是谁老压着。最可能断：商店应用的框都归 `ApplicationFrameHost` 一个进程，两个商店应用互相压着认不出来，不抬。

### R544 只列这块屏幕上的窗口
- 改了：动作 `windowSwitcherScreen`（`HotKeyDefaults.cs`，排在最后，没有默认键）、`Feature.cs`、`ShellRuntime.cs`、设置 › 窗口切换器第三行、快捷键页、速查表、托盘 / 主界面的「不列」名单；`SwitcherScope` `SwitcherOptions.Scoped`（有单测）。开着时按另一种范围的键原地换一批，同原来两个。
- 先核对：`SettingsSyncTests` 条数不变；快捷键页这一行的图标是显示器。

### R545 还有 N 扇没列出来
- 改了：Core `SwitcherLayout`（`SwitcherPlan.Hidden`、`NoteHeight` 20、`NotingHidden`），`WindowSwitcherPanel` 多一行 `_note`（12 号次要色，mac 11）。合成一格时 N 是没列出来的格子数（同 mac）。
- 先核对：`WindowSwitcherTests.PlansCountWhatDoesNotFit`。

### R546 窗口布局说清原因
- 改了：`WindowLayoutHost.Report`、`Refuse`，提示左边是窗口布局那个图标、警告色。

### 3.9 给别的块
- **explorer（合并时 `ExplorerQueue.cs` 一定冲突）**：留 explorer 那份，补三处——`Present()` 里 `NoticeHost.ShowProgress(…)` 上面加 `NoticeHost.Hold(title);`；`finally` 里 `ticker.Stop();` 后面加 `NoticeHost.Release(title);`（要在 `Line.Release()` 前面、结果 `report()` 前面）；`_refresh = () => Present();` 换成 `_refresh = () => { Present(); NoticeHost.ExpandProgress(title); };`（缩在两边时又排上一批，展开 6 秒给人看「后面还排着 N 批」）。被盖住的自己会换回来，不用再等 2 秒重挂；那 2 秒一看只剩「第 1 秒时正露着别的」这一种用处，留着。补了这三处，explorer §6「换回来」「不展开」那一条就不加进 `MAC-DIFF.md`。
- **rec（`ShotUploader.cs` 会冲突）**：留 rec 那份，`ShowProgress` 上面加 `NoticeHost.Hold(T("正在上传…"));`，`DeliverAsync` 的 `try` 末尾加 `finally { if (_owner == cancel) { NoticeHost.Release(T("正在上传…")); } }`；文件头「别的提示出来了……不再冒出来」那句照这边改。`VideoJobs.cs` rec 没动，直接并得上。新加的长活（读头尾、挪索引这类）走 `VideoJobs.TryBegin` / `End` 就自己占着。
- **settings**：mac 录快捷键时点别处就停（`HotKeyRecorder.swift` 222–254）；`HotKeyNote` 的「改给这个」、`LogWindow` 的「已拷贝」。
- **panels**：`Style.listStep`、`BarButtonStyle`、`ActionMenu` 静止的鼠标、`OverlayPanel` 不激活也出悬停提示。切换器里 Tab 连发照旧绕圈（mac 同）。

## 4. 手测（5755–5807）

**长活的进度**（刘海岛添加着，默认刘海外形；转一段 1 分钟以上的录屏成 GIF、或往另一块盘移一个几 GB 的文件夹当长活）
5755. ★ 进度露着时在别处截一张图（会出「已拷贝」） → 提示换成截图那条，进度缩到刘海一边、还在走；截图那条收了，刘海边上那圈进度还在，点开有「取消」/「停止」，点了真的停。
5756. ★ 5755 换成「胶囊」外形再来一遍 → 一样。
5757. ★ 把刘海岛插件移除，再来一遍 → 截图那条收起以后，进度那条自己换回来，百分比是最新的，「取消」还在。
5758. 5757 里盖住它的时候长活正好做完 → 直接出「做好了」，收起以后不再冒出一条停着不动的进度。
5759. 5757 里盖住它的那条带按钮（比如「已移到…」带「撤销」）→ 照常停够时间，走了进度再回来。
5760. ★ 鼠标停在进度条上正要点「停止」，这时来了别的提示 → 进度不动、按钮还在；鼠标移开，别的那条才换上来。
5761. 鼠标停在进度条上时长活自己做完 → 当场换成结果。
5762. 长活做着时打开刘海那一张（点刘海）→ 那一张照常开；做完时结果排着，收起以后出来。
5763. 进度露着时提醒到点挂上来 → 提醒在上面，进度在刘海两边 / 点「知道了」以后回来。
5764. 进度点 × 关掉 → 不再冒出来（刘海两边也没有），做完的结果照常出。
5765. 缩着的进度展开成卡片 → 标题旁边写百分比，小字写「1.2 GB / 2.9 GB」，百分比不写两遍。

**文件暂存**
5766. ★ 暂存里放一个 U 盘上的文件，开着那一张拔掉 U 盘 → 那一格当场变淡；插回来 → 亮起来，能打开。
5767. U 盘上的文件变淡时点它 → 说没接上，文件还在架子上。
5768. 放一个断开的网络盘上的文件，点开那一张 → 界面不卡。

**窗口切换器：键不漏**（开一个记事本当前台，随时看里面多没多字；再开几扇窗口）
5770. ★ 设置里「换掉系统的 Alt+Tab」关着：按住 Alt 点一下 \` 马上按 W（尽量快，连着试 20 次）→ 关掉的是切换器里选中的那扇，记事本没关、没有多出字母。
5771. ★ 同上按 Q → 关的是选中的那个程序。
5772. ★ 打开「换掉系统的 Alt+Tab」，Alt+Tab 之后马上按 W、Q、H，各试 20 次 → 都落在切换器上。
5773. 「松开后」选「保持开着」，快按一下 Alt+\` 松开、紧接着打「abc」→ 记事本里没有多出字；面板开着，按「/」以后能打字搜索。
5774. 搜索框里打字、退格、方向键、Enter → 照旧；搜着时再按一次 Alt+\` → 照旧往后挑，之后还能接着打字。
5775. ★ 一扇别的窗口都没有（全关了）时按 Alt+\` → 响一声，接着在记事本里能正常打字；截图框选着时按、设置里正录快捷键时按，同样试一遍。
5776. 给切换窗口设一个鼠标侧键，按一下 → 面板开着，出来之前按的键没落到前台程序；面板上方向键、Enter 管用，Esc 收起以后能正常打字。
5777. 托盘菜单开着时按 Alt+Tab → 菜单收了、面板出来，松开切过去，打字正常。
5778. 按住 Alt 连按 Tab 十几下再松 → 一下不少，切到对的那扇。
5779. 开着切换器时按 Win+L 锁屏、解锁 → 能正常打字。
5780. 前台是以管理员身份运行的窗口时按切换键 → 能切；紧接着按的键会落到它那里（系统不许我们收，照写）。

**切过去还被压着**
5781. ★ 平常来回切二十次 → 日志里没有 `windows.raise-again`。
5782. 切到一扇窗口，0.15 秒以内又点了别的窗口 → 停在点的那扇，不被拉回去。
5783. 切到有对话框的程序 → 对话框还在它自己的窗口上面。
5784. 有置顶的小窗（任务管理器「置于顶层」）压着时切过去 → 小窗照旧在上面。

**只列这块屏幕上的窗口**（接两块屏）
5785. ★ 设置 › 窗口切换器有第三行「切换这块屏幕上的窗口」，没有默认键；设一个 Alt+Q → 只列面板在的那块屏、当前桌面上的。
5786. 设置里「别的屏幕」「别的桌面」都开着 → Alt+Q 照样只列这块屏；Alt+\` 照样全列。
5787. 开着 Alt+\` 的面板、不松 Alt 再按 Q → 原地换成只列这块屏的；再按 \` → 换回来。（Q 这时归这个快捷键，不是「关掉那个程序」）
5788. 图标样式 + 合成一格时 Alt+Q → 也合成。
5789. 托盘菜单、主界面、启动器里都没有这一项；快捷键页、速查表里有。

**还有 N 扇**
5790. ★ 缩略图样式开 60 扇窗口（命令提示符里 `for /l %i in (1,1,60) do explorer C:\`）→ 排满一屏，最底下居中写「还有 N 扇没列出来」，列出来的加 N 等于总数；挑到最后一张再往后回到第一张。
5791. ★ 图标样式（不合成）、标题列表各来一遍 → 都有这一行；图标样式里它在选中标题那一行的上面，不叠。
5792. 搜索把窗口筛到放得下 → 这一行没了；清掉搜索又出来。
5793. 正好排满、一扇不多 → 没有这一行，底下也没有空一截。
5794. 英文界面 → 写「N more windows not shown」（一扇时是 window），不截断；深色、高对比度下看得清。

**窗口布局**
5795. ★ 浏览器按 F11 全屏，按 Ctrl+Alt+← → 「全屏的窗口摆不了」「退出全屏再按一次」。设置里「全屏时藏起来」开着时：响一声。
5796. ★ 没摆过的窗口按「还原」→「没有可还原的位置」，不响。
5797. ★ 只接一块屏时按「移到下一块屏幕」→「移不到别的屏幕」「现在只有一块屏幕」，不响。
5798. 在桌面上、任务视图里按 → 照旧响一声。
5799. 以管理员身份运行的窗口 → 照旧说「摆不了这扇窗口」。

**顺带看**
5800. 下载更新、翻译、识字、导出诊断包的「正在…」→ 和原来一样，做完照常换成结果。
5801. 一次传三张截图 → 进度是最后那张的；三条链接都拷得到。
5802. 右键移动两批大文件（第二批排着）→ 第一批缩在刘海边上时展开几秒，小字有「后面还排着 1 批」（explorer 并进来以后才有）。

**复查补的**
5803. ★ 移除刘海岛插件，右键移动一个几 GB 的文件夹，同时转一段录屏成 GIF → 先做完的那件出结果，收起以后另一件的进度自己回来，按钮还在、点了真的停。
5804. ★ 同时压缩两段录屏（一长一短）→ 短的做完、出了结果以后，剩下那条进度上点「取消」，停的是长的那段（插件添加着、移除了各来一遍）。
5805. 「全屏时藏起来」开着，转 GIF 时放一个全屏视频，等它做完再退出全屏 → 屏幕上没有一条停着不动的进度。
5806. 鼠标停在上传的进度上时，右键移动开始报进度（排着），这时用快捷键打开刘海那一张再收起 → 两件的进度都还在刘海两边。
5807. ★ 从资源管理器拖着一个文件不放，按 Alt+\` 打开切换器，挪到一张卡片上 → 当场选中，停 0.6 秒切过去，接着能把文件放进那扇窗口；直接放在卡片上 → 也切过去，文件不动。标题列表一样；图标样式不切（同 mac）。

## 5. 更新日志

```json
[
  ["刘海岛", "fix", "移动文件、转 GIF、压缩视频、上传时来了别的提示，进度不再被收掉：缩到刘海两边，或者等那一条走了自己回来，「停止」「取消」一直点得到", "Other notices no longer wipe out the progress of moving files, converting to GIF, compressing, or uploading. It tucks beside the notch or comes back on its own, with Stop and Cancel still there"],
  ["文件暂存", "fix", "开着暂存时拔掉 U 盘，上面的文件当场变淡，插回来又亮起来", "Files in the shelf dim as soon as you unplug their USB drive, and light up again when you plug it back in"],
  ["窗口切换器", "fix", "按下快捷键就接管键盘：面板出来之前紧接着按的 W、Q 和字母不再落到原来的程序里，把它关掉或者多打出字", "The switcher takes over the keyboard the moment you press its shortcut, so W, Q, or letters typed right after no longer land in the app you were in"],
  ["窗口切换器", "feat", "新快捷键「切换这块屏幕上的窗口」，只列面板所在那块屏幕上的，在 设置 › 窗口切换器 里设", "New shortcut to switch only among windows on the current display. Set it in Settings › Window Switcher"],
  ["窗口切换器", "ui", "窗口多得排不下时，底下写明还有几扇没列出来；切过去以后还被别的窗口压着，会再抬一次", "When there are too many windows to fit, the switcher tells you how many aren’t shown. If a window is still covered after you switch to it, it’s raised again"],
  ["窗口切换器", "feat", "拖着文件停在一张卡片上，就切到那扇窗口，接着放进去", "Hold a dragged file over a window in the switcher to switch to it, then drop it in"],
  ["窗口布局", "ui", "摆不了窗口时说明原因：它正全屏、还没有可还原的位置、只有一块屏幕", "When a window can’t be arranged, you’re told why: it’s full screen, there’s no earlier position to restore, or there’s only one display"]
]
```

## 6. `MAC-DIFF.md` 要加 / 要改

**加**（「窗口切换器」那一条里）
- 一按快捷键就收着键盘：Windows 用低级键盘钩子（mac 先摆一块透明的面板拿焦点）；前台是以管理员身份运行的窗口时收不到，紧接着按的键会落到它那里。
- 没有程序图标上的未读数字（Windows 没有读别的程序任务栏角标的公开接口）。
- 两个商店应用的窗口互相压着时不再抬一次（框都属于同一个系统进程，认不出是两个程序）。

**加**（「窗口布局」那一条里）
- 全屏的窗口摆不了时说原因（同 mac）；「全屏时藏起来」开着时另响一声，那条提示多半出不来。

**改**
- 「窗口切换器」第一条的默认键后面补「『切换这块屏幕上的窗口』没有默认键（同 mac）」。
- 「挂在刘海两边的活动」里进行中的提示那一句后面补「展开成卡片时百分比写在标题旁边，小字只写别的（mac 整句写在小字里）」。

**删**：没有。
