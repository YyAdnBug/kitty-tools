# mac-dock-preview：程序坞预览红线

Kitty 的第九族「程序坞预览」（拍板页 `macos/build/research/dock-preview-2026-10-22/decisions.html`，17 项全部按推荐；
0.7.0）：鼠标停在程序坞的 App 图标上，图标上方弹出它所有窗口的缩略图，点一张切过去、✕ 关掉。对标 wins.cool 的
Dock Preview；开源的 DockDoor、AltTab 是 GPL，**只借做法、一行代码都不拷**。代码在 `KittyTools/DockPreview/`，设置页
`Settings/DockPreviewTab.swift`；长相和动效见 `mac-whisker/dock-preview.md`；本机实测和每批的做法在 PLAN §10「程序坞预览」。

## 1. 私有接口（`WindowServer.swift`，全仓库只有它碰）
- 用户拍板的五个 + 两个配套（2026-12-14 窗口切换器又加一个 `CGSSetSymbolicHotKeyEnabled`，拍板 B3，§5⅞；2026-12-25 另加 `CGSSetConnectionProperty`，只给钉图边上换光标（mac-overlay-panel §9）和菜单栏收纳 15–26 上拖图标时藏光标用）：`_AXUIElementGetWindow`、`CGSHWCaptureWindowList`、`CGSCopySpacesForWindows`、
  `_SLPSSetFrontProcessWithOptions` + `SLPSPostEventRecordTo`，配套 `CGSMainConnectionID`、`GetProcessForPID`（废弃的公开函数）。
  一律跑起来时 `dlopen` / `dlsym`，**取不到就退回公开做法**（按标题 + 位置配编号、ScreenCaptureKit 截当前桌面的、不列别的
  桌面的、`NSRunningApplication.activate`），不崩、不弹框；设置页用大白话说缺了会怎样（`WindowServer.consequences`）。
  **要加新的私有接口先问用户**（mac-native §3）。
- 第一次取符号要在主线程、NSApplication 起来之后（`CGSMainConnectionID` 太早调会断言崩溃）：用的地方先调 `prepare()`。
- 「当 key」的事件照 AltTab 踩过的坑写，别改回 yabai / Hammerspoon 的老写法：缓冲区 0x100 清零（0xf8 会让系统读到堆上的
  垃圾闪退）、**按下、松开成对发**（2026-12-25 对标排查 dock-A3 改：只发按下时抓鼠标的游戏一直以为左键按着、鼠标锁不回去）、
  坐标在窗口右下方很远，**屏幕坐标和窗口内坐标两处都写**（只写窗口内那处时有的 App 拿到 (0, 0)，成对的一下就点到 Figma / Telegram
  左上角的按钮；NaN 会被纠成 (0, 0)，贴着窗口边在 macOS 27 上会把窗口拉大），左键真按着时松开那条也写明还按着。`keyWindowEvent` 的单测锁住字节。
- 掩码、选项位、事件格式都是逆向来的：系统升级后跑 `DockPreviewProbeTests`、走 HANDTEST「程序坞预览手测」1–4。

## 2. 听程序坞（`DockWatcher.swift`）
- 听程序坞 AXList 的 `kAXSelectedChildrenChangedNotification`，只认 `AXApplicationDockItem` 和最小化的窗口那一格
  `AXMinimizedWindowDockItem`（文件夹、废纸篓、分隔线算没停在 App 上）。
- **最小化的那一格只弹那一扇**（2026-12-09 拍板）：格子只有标题和位置（没有 AXURL、没有子元素，本机探针 `minimized()`），标题是
  窗口服务器全表里的名字、不是辅助功能的标题（Chrome「New Tab」对「New Tab - Google Chrome」）；按 `DockWindows.minimizedCandidates`
  找全表里名字一样、不在屏上、在当前桌面的，几扇同名时按 App 列出来只留辅助功能里真最小化的（`minimizedWindow`：微信全表里还有
  一扇同名、没上屏的小窗口），剩**唯一一扇**才弹、只列它。真最小化的同名几扇、没有屏幕录制授权（全表里名字是空的）不弹，**配不上宁可不弹、不猜**。认「是不是同一格」用 `Item.identity`（App 图标按 URL、这一格按标题）。图标的位置在收到通知那一刻读，**摆面板只用 `DockPreview.settled` 等程序坞滑完之后给的框**（§5「程序坞滑出、滑回」）；别处要它现在在哪用 `currentFrame` 现读。
- **程序坞是 LSUIElement，系统不发它的启动通知**：每 5 秒体检（进程号变了、列表换了一份、上次没挂上就重挂），别改回
  盯 `didLaunchApplicationNotification`。观察者拿的是不持有的 self，`isolated deinit` 里摘干净。
- 读别的进程的辅助功能一律经 `DockWatcher.value`（每次读先给那个对象设 0.3 秒超时：超时只管设了的那一个对象）。

## 3. 列窗口、切、关（`DockWindows.swift`）
- 列 = 辅助功能 `kAXWindows`（当前桌面 + 最小化）+ 窗口服务器全表里在别的桌面上的（辅助功能看不到它们）。只要标准窗口和
  对话框、宽高 ≥ 100 点（子角色不认识的，角色是窗口、有标题、在普通层级才列：Steam、安卓模拟器、部分 Adobe；全透明的不列；不在普通层级的
  只在它是主窗口或全屏时列——代价是用户自己置顶的非主窗口列不到；辅助功能里标题空着时用全表里的名字。`DockWindows.lists`，
  2026-12-25 对标排查 dock-A5 / A6 / A7）；**不在任何桌面上的不列**（微信关掉的聊天窗口还留在窗口服务器里）；全表里没标题、整个套在同一 App
  另一扇别的桌面上的窗口里的当成表单不列；没标题、又扁又宽（宽 ≥ 高 × 4）、搭在同一 App 一扇更高的窗口上（相交或贴边）的
  当成附属条不列（2026-11-06：全屏 Chrome 在别的桌面上多出两张扁卡片）。按编号（= 打开先后）排，最小化的最后。并表和配编号是纯函数，单测锁住。
- **隐藏着却向辅助功能一扇都不报的 App**（微信 ⌘H；2026-12-25 本机 27.3 实测，对标排查 dock-A2）：主窗口在全表里还在（当前桌面、不在屏上），`merge` 从那里认，没标题的不要（不少 App 常年留着没标题的看不见的大窗口），同名的只留最大那扇（另有一扇 280 × 380 的同名小窗口一直留着）；光 `app.unhide()` 它不把窗口摆回来，要像点程序坞图标那样再打开一次——让隐藏的 App 回来一律走 `DockWindows.unhide`。
- 切 = 显示隐藏的 App → 还原最小化的 → 按编号拿到最前并当 key（不成就 activate）→ 设主窗口、抬起。关 = 按关闭钮，
  别的桌面上的拿不到辅助功能对象，不给 ✕。最小化（第四轮体检 X15，2026-11-17）= 设 `AXMinimized`，只给当前桌面上、
  显示着、拿得到辅助功能对象的那几扇（✕ 旁边一颗 −，旁白动作「最小化窗口」）；鼠标中键点卡片 = 关（同 ✕，只认
  中键事件，别的照常穿过去）。
- **那扇在别的桌面上时要跟过去**（`WindowFollow.swift`，2026-12-28 用户反馈「在别的桌面的好像无法跳过去」；`DockWindows.focus` 切完就调，三个入口
  和本 App 自己的窗口都走它）：「App 到前台 + 当 key」不会切桌面——App 在当前桌面也有窗口、或者本来就在前台时系统不动；都没有时才看
  系统设置 › 桌面与程序坞「切换到某个应用程序时，会切换到……空间」（`AppleSpacesSwitchOnActivate`）。要让那扇**排到最前**，窗口服务器才一定跟着切、
  不看那项设置：它当上 key 以后从 App 的「焦点窗口 / 主窗口」拿到辅助功能对象（这两个不按桌面滤，`kAXWindows` 滤），编号对得上才 AXRaise——
  **对不上别抬**，那是它在当前桌面上的另一扇。每 0.1 秒看一眼到没到屏上，没动静再排一次，1.5 秒还没到记一行日志；用户换去别的 App 就不跟。
  只有程序坞的 `workspaces-auto-swoosh` 被终端命令关掉时真切不动：岛上说一次、给恢复命令，**不替用户改系统设置**。每一下做什么是纯函数
  （`WindowFollowTests`），屏上自检 `liveReachesOtherDesktops()`（真的切桌面，跑之前先问用户）。
- 在主线程列（中位约 20 ms），换一次图标列一次；觉得卡了再加防抖（ponytail 在 `DockPreview`）。

## 4. 缩略图（`WindowShots.swift`）
- 一律私有接口 1x 截、`@concurrent` 缩进 8 位 BGRA（mac-native §3 第 1 类），一扇中位约 15 ms；全透明当没截到。私有接口
  不在时当前桌面上的退回 ScreenCaptureKit。**一扇扇串行截**，不并发几十个（窗口切换器开三路，§5⅞）。
- 内存里最多 20 张（先进先出；窗口切换器自己一份 40 张，§5⅞），空闲回收、关掉功能时清；没有屏幕录制授权时不截、也不拿缓存里的旧图。
- **2 秒内截过的不再截**（`WindowShots.fresh` / `freshness`，第三轮体检 P5：来回划过同一个 App 原来每次都整个重截）：
  窗口的标题、大小变了，或者这次的缩略图框比上次大，照样重截。

## 5. 面板和时机（`DockPreview.swift`、`DockPreviewLayout.swift`）
- 面板是**普通 NSPanel 实例**（mac-overlay-panel §1）：无边框、不激活本 App、**永不当 key**、`.statusBar` 层级、弹在哪个桌面就属于哪个桌面（`moveToActiveSpace` + `fullScreenAuxiliary`，**不用 `canJoinAllSpaces`**：切桌面时面板会被带到新桌面上、收到通知再收就闪一下），全屏 App 的桌面上也能弹；
  宿主只改 `acceptsFirstMouse`。收起直接淡掉窗口自己的透明度（不当 key，不用替身）。
- 停 0.4 秒弹（设置 › 程序坞预览「停多久再弹出」0.2 / 0.4 / 0.7 / 1 秒，`Prefs.dockPreviewDelay`，读它用 `DockPreview.showDelay`，认不出的值按 0.4；2026-11-06 用户「悬停一下再出预览」，原来定死 0.2 秒；只管收着时第一次弹）；弹着时换到别的图标**停稳 80 毫秒才换**（`switchDelay`；滑过去、交叉淡变；到点时鼠标不在待换的那个图标上、或者已经挪进面板就不换——从图标往上挪进面板时程序坞的选中可能顺路落到旁边的图标上，`DockPreviewLayout.switches`，第四轮体检 E22③；收着时到点也要鼠标还停在图标上才弹），**0.3 秒内连着换的不淡变、直接换**
  （`crossfadeGap`）。顺着程序坞快速划过时路过的图标不列窗口、不重排、不淡变（2026-10-26 用户报：一路冒出好几个预览、
  动画卡顿——原来每路过一个都在主线程列一遍窗口、开一段淡变，几段叠在一起）；等着换过去的那个图标也算在附近（`keepsOpen` 的
  `pending`），面板不收。**收不收按鼠标位置**：弹着时 0.1 秒看一次鼠标在不在面板、图标、
  两者之间那道缝里（`keepsOpen`），离开满 0.3 秒收（`Linger`）。**不用追踪区的进出、不全信程序坞的选中**（评审 H1：
  面板改尺寸重建追踪区、淡出时进来的事件会丢，状态卡住面板收不掉）。收着时这个定时器不跑。
- **切到别的桌面立刻收**（弹着时盯 `NSWorkspace.activeSpaceDidChangeNotification`）：鼠标还停在面板那块、按位置一直算「在附近」，
  不收回到原来的桌面时还在（2026-10-23 手测报的）；面板只属于弹出时的桌面，切的时候跟着旧桌面滑走，新桌面上不闪。
- 点面板以外（全局 + 本地监听）立刻收；点的是那个图标就记下，鼠标离开它之前不再弹；按着鼠标拖东西经过程序坞不弹。
  **等着弹的时候按过鼠标也不弹**（到点时看 `CGEventSource.secondsSinceLastEventType` 的左 / 右 / 别的键按下，比等的时间短
  就当点了这个图标，同样记下；2026-10-29：停上去 0.2 秒内点图标切 App，原来照样弹出来盖在刚切过来的 App 上，DockDoor
  也是按下就取消）。监听只在弹着时挂，等的那一下不另挂监听。
- **收着时停稳一半（默认 0.2 秒）就列窗口、开始截图**（`prepare` + `capture`，只进缓存），到点弹出时从缓存取、截到一半的接着截，
  晚到的淡入（2026-10-29：原来弹出来先是一排 App 图标、再一张张蹦成缩略图）。到点弹之前图标位置再读一次，挪了只重摆位置（`placed`）、
  不重列。停不到一半的路过图标不列；换了图标、离开程序坞就停掉没用上的那份截图。弹着时换图标照旧停稳 80 毫秒再列。
- **程序坞滑出、滑回**（自动隐藏、全屏 App 里推到屏幕边、几块屏之间搬；2026-12-25 用户报，按位置认、不读「自动隐藏」那个设置）：
  - 滑的约 0.3 秒里辅助功能给的是**走到一半的位置**。停够了还要等 `DockPreviewLayout.Settling` 说停稳才弹 / 换：图标贴屏幕边那一侧
    （`reveal`，放大时不动）露在屏幕上、连着 0.03 秒没变。从收到通知那一刻的位置算起，**程序坞本来就停着时到点第一次读就算停稳，
    不多等**，以后改这里别丢了这一点。到点后最多再等 1.5 秒；一直没露出来、鼠标已经走了就不弹。
  - 面板的位置只有 `placed` / `layout` 一处算，`present` 里不再另读、另摆。鼠标在哪块屏就摆在哪块屏（藏着的图标在屏幕外，按框认会认错屏）。
  - 图标的框离屏幕边有 5 点，鼠标顶在最边上也算在图标上（`hovers`）：叫出藏着的程序坞就是这么推的。
  - 鼠标从图标挪进面板后系统会把程序坞收走，面板留着；`keepsOpen` 看的是图标**现在**的框，程序坞滑走后原来那块空地不算「在附近」。
    换图标同样要等新的图标停稳。
- 启动台开着、状态屏、截图框选时不弹，弹着时它们一来就收（同一个定时器里查 `isSuppressed`）。
- **不用滚动视图**：面板不当 key，滚动视图里的点击、只有竖滚轮的鼠标都靠不住。一排放不下先缩（最小高 90），再换行；
  排满这块屏还放不下的不列。排法、选屏、`keepsOpen`、`Linger` 都是纯函数，单测锁住。
- **压住程序坞的名字提示**：提示画在程序坞自己那块窗口里（层级 20，面板 25 在它上面），面板往图标框里压 6 点（`gap = -6`）、
  至少和提示一样宽（`labelWidth`）。离图标框留缝的话提示的三角和气泡下沿会从缝里露出来（2026-10-23 手测报的）。数是程序坞在下面、
  没开放大时屏上量的，左右两边和开着放大的要手测。
- 程序坞的 AXURL 和进程的 bundleURL **都解开链接再比**（/Applications/Safari.app 是链接），比不上按 bundle id。

## 5½. ⌘Tab 切换时（2026-11-06 拍板 C1–C5，`SwitcherWatcher.swift`）
- **系统的 ⌘Tab 照旧**，不拦截、不换掉（拦截只许状态屏建，mac-native §3）；唯一例外是窗口切换器的「换掉系统的 ⌘Tab」（§5⅞，默认关，关的是系统的符号热键、不建拦截）。系统切换器是程序坞进程画的，辅助功能里是子角色
  `AXProcessSwitcherList` 的列表、只在切换器开着时有（DockDoor 同样这么读）。**macOS 27 上切换器的项没有 AXURL**（2026-11-06
  本机探针：列表是程序坞顶层的第二个 AXList，项只有 AXTitle、AXPosition、AXSize 这些，标题是「DingTalk」「WeChat」这种包名、
  不是界面上的钉钉、微信；切换器窗口在程序坞的层 20）：有 AXURL 按它配，没有按标题配（`DockPreview.runningApp(titled:)`：
  普通 App 的显示名、CFBundleDisplayName、CFBundleName、.app 文件名哪个对上都算，包里的名字按路径记下）。第一版只认 AXURL，
  27 上一直不弹。
- **只在按着 ⌘ 时找**：全局 + 本地监听修饰键变化（只听不拦），按下 ⌘ 才每 0.1 秒在程序坞的辅助功能树里找那个列表（只往不是列表的
  元素里钻、最多三层：程序坞自己的图标列表也是 AXList，钻进去要读几十个图标），找到就挂观察者听选中变化（和列表没了），不再找；
  松开 ⌘ / 列表没了 = 切换器收起，报 nil。每按一次 ⌘ 现读 `Prefs.dockPreviewCmdTab`（设置 › 程序坞预览「按 ⌘Tab 时也显示」，
  默认开），关着不找；窗口切换器换掉了系统的 ⌘Tab（§5⅞）时也不找。
- 面板是程序坞预览那一块，一律按「程序坞在下面」摆，锚点是切换器那一排加高后的框（`DockPreviewLayout.switcherAnchor`：底边在它上面
  `switcherGap` 12 点、对着它居中；放不下就换行缩小，不翻到下面——ponytail）。选中停稳 `switchDelay`（80 毫秒）就弹 / 换，
  不等「停多久再弹出」那一档。**切换器开着时不按鼠标位置收**（`fromSwitcher`，`check` 里跳过 keepsOpen），收起就收；它开着时
  程序坞的选中变化不理。点一张：先给系统切换器发一个带 ⌘ 的 Esc（取消它，松开 ⌘ 时不会再切一次 App），再切到那扇窗口。
- 读不到那个列表（哪个系统版本改了结构）就一直不弹、不崩；设置页不提示（ponytail：按着 ⌘ 分不清「没按 Tab」和「读不到」）。
  探针 `TEST_RUNNER_KITTY_SWITCHER_PROBE=1` 跑 `DockPreviewProbeTests/switcher()`：要人在场按 ⌘Tab，只读、打出读到的结构。

## 5¾. 点图标收起前台 App（issue #75，2026-12-08；12-09 加最小化和「有多扇窗口时」，`DockClick.swift`）
- 设置 › 程序坞预览「点图标收起前台 App」（`Prefs.dockPreviewClickHide`，默认关）+「收起方式」（`Prefs.dockPreviewClickStyle`，
  `DockClick.Style`：隐藏 / 最小化，默认隐藏）+「有多扇窗口时」（`Prefs.dockPreviewClickMultiple`，`DockClick.Multiple`：全部收起 all（默认）/ 只收最前面的 front（单击收
  最前面那一扇、双击收全部；只管最小化，隐藏时不列、存着也按全部）/ 不收 ignore（多扇照系统原样，同 Windows 任务栏合并的多窗口按钮）；
  「几扇」= 此刻屏上看得见的普通窗口（`DockWindows.visibleCount`），自己最小化的不算；只有一扇时三种都是点一下收、再点回来）：
  点已经在前台、屏上有看得见的窗口的 App 的程序坞图标就收起它，再点回来。
  - 隐藏：同 ⌘H（辅助功能 `AXHidden`，退回 `hide()`），没有动画；**再点由程序坞自己显示回来**，不补。访达照收：隐藏访达时桌面那一层（第 -2147483603 层，每块屏一扇）不跟着藏
    （2026-12-14 本机 27 实测：访达隐藏着，两块屏的桌面窗口仍在屏上；0.11.0 当成会连桌面图标一起藏、跳过了访达，用户报「访达点了不收」）。
  - 最小化：当前桌面上看得见的标准窗口 / 对话框设 `AXMinimized`（`DockWindows.minimizeVisible`；只收最前面时收主窗口，不是其中一扇
    就收排在最前的），按进程记下收了哪几扇。访达照收。
  - 还原：记录里还有最小化着的，单击就由 `DockWindows.restore` 从后往前还原、原来最前面那扇抬到最前（程序坞自己最多还原一扇）。
    **不看屏上还有没有窗口**：只收最前面时，再点一下是放回那一扇，不是接着收下一扇。记录里的都不再最小化着了（自己点回来、关掉）就扔掉。
    之前就最小化着的不在记录里、不还原。关掉开关清记录。
  - **最小化收完、这个 App 一扇没最小化的普通窗口都不剩时，把前台交给屏上最上面那扇别的 App 的窗口**（`DockWindows.bringNextToFront`：
    在屏列表从前到后挑、按进程排除刚收的那几扇——动画没走完时它们还在列表里；用切窗口那套 `WindowServer.bringToFront`，不成就
    activate；只剩桌面时不动）。不然它没窗口了还占着前台，菜单栏和键盘都还在它身上（12-09 用户「也做这个」）。只收了最前面一扇、
    还剩别的时不交；隐藏时系统自己交，不用管。
  - **双击的第二下接着第一下做**（12-09 真机反馈：收起后双击只回来一扇）：第二下按下时第一下多半还没动手，**别让第二下的按下把第一下
    取消了就算完**。第一下是还原 → 第二下还原全部；第一下是收起 → 第二下把还没收的收掉（只收最前面时就是「双击收全部」；第一下已经
    收完时程序坞会把第二下当成点了窗口全最小化 / 隐藏着的 App、放回一扇或显示回来，这一下再收一次，慢的双击会闪一下）。
- **「在前面」= 在前台，或者最前面那扇窗口没被别的 App 的窗口挡住**（12-09 用户：Chrome 最小化后它还占着前台，露在最上面的 Claude
  要点两下才收）：`DockWindows.look` 读一次在屏列表（从前到后），它最前面那扇之前有别的 App 的普通窗口跟它相交就算挡住（宁可严）。
  露着的第一下就收：程序坞先把它切到前台，等切过去（最多 1 秒）再等 0.15 秒（让它处理完程序坞的「重新打开」，不然收完又自己放回
  一扇）才收；被挡住时第一下照系统先切过来。
- **只听不吞**：`NSEvent` 全局监听左键按下 / 抬起，开关打开、插件起着时才挂（自己看偏好变化）。**别改成事件拦截去吞点击**：吞掉才挡得住
  程序坞的激活，但会吞的拦截里收鼠标按下会拖慢全系统点击（mac-overlay-panel §11）。
- 时序：按下那一刻记「点之前在不在前台、屏上有没有窗口、记录里还有没有最小化着的」（`DockWindows.showsWindow`：窗口服务器在屏列表，
  不碰辅助功能；记录只在有的时候读辅助功能）；**松开后 0.15 秒**才收 / 还原（程序坞在松开时激活 App；按下后就收的话按得慢会被激活回来）。
  最坏是收了又被激活回来，等于没收。
- 做什么（纯函数 `action` / `counts` / `onIcon`，单测锁住）：单击——有要还原的 → 还原；点之前在前台、屏上有窗口 → 收起；
  选「不收」时屏上不止一扇就照系统；双击第二下——接着第一下（收起 → 收剩下的，还原 → 还原）。别的照系统原样：带 ⌘⌥⌃⇧ 的、第一下不归我们管的双击、按住 ≥ 0.5 秒、按着挪了超过
  4 点、点之前不在前台又没有要还原的、屏上没窗口又没有要还原的、当前窗口全屏（AX `AXFullScreen`）、Kitty 自己。图标靠
  `DockWatcher.current`，鼠标在它选中时读的框四周各放宽一个图标以内才算（防程序坞没清的旧选中；不再读程序坞，免得每点一下都跨进程；自动隐藏时那个框可能还在屏幕外，先用 `pulledIn` 挪回屏里）。
- 悬停卡片不用管：点图标时卡片按 §5 照旧立刻收。

## 5⅞. 窗口切换器（2026-12-14 用户「像 AltTab 那样直接看到所有窗口」，拍板页 https://claude.ai/artifact/YEzdTa8RzyWqXvjLyveC7o「B」全部按推荐；`WindowSwitcher.swift`、`WindowSwitcherView.swift`）
- **Kitty 自己的切换器**（对标 AltTab，GPL：只借做法）：全局快捷键 `.windowSwitcher`（默认 ⌥Tab）列所有 App 的普通窗口、`.windowSwitcherApp`（默认 ⌥`）只列前台 App 的，归 `Feature.dockPreview`（关着不注册）。⌥Tab 不出字、输密码时照样收得到；⌥` 只带 ⌥、会被安全输入挡（同别的单 ⌥ 键）。两项**在菜单栏、启动器、主界面一直不列**（`ActionState.lists`、`Home.unlisted`：按住修饰键连按、松开就切的东西，菜单里点开没有可松的键；触控板手势、鼠标键的选单里照列，从那里开的一直开着），快捷键页、速查表照列；清掉快捷键就是不用它（不另设开关）。
- **按住 / 松开**：按出来的那个组合里的 ⌘⌥⌃ 是要一直按着的（`WindowSwitcher.holding`，⇧ 是往回挑不算；连按两下修饰键、没有快捷键的一直开着，↩ 或点一张切）。列完窗口（主线程）先看一眼修饰键还按没按着：松开了就不弹、直接切到选中的那扇（按一下马上松开 = 切回上一扇）。修饰键的变化挂**本地 + 全局**两个监听（面板当上 key 之前、W 关窗口时那个 App 弹出表单抢走键盘，那一下发给了别的 App；全局监听要辅助功能，切换器本来就要），面板出来之前挂上、出来之后再看一眼，中间没有空当；W / M 之后面板 `makeKey` 把键盘拿回来。开着时：再按一次快捷键（Carbon 热键）往后挑；⇧+快捷键没注册成热键、作为按键进面板往前挑（快捷键自己带 ⇧ 的不算往回）；本地监听（keyDown，**不建拦截**）收打开它的那个键 / Tab / ` / 方向键 / ↩ 空格 / Esc / W / M，别的键也吃掉；**W、M 按打出来的字认**（`typedKeyCode`，mac-overlay-panel §2），多按了 ⌘ / ⌃（快捷键自己要按着的不算）的只认 ⌘W——收起面板、不关窗口（按着 ⌥ 时是 ⌘⌥W，面板自己认不出，切换器自己收），别的吃掉。开着时按了本 App 别的功能键（⌥C、⌥Space…），切换器先收起、不切（`AppDelegate.run`）。列窗口时排着的热键事件（按住连按两下马上松开）按按下的时刻丢掉：比上一次切过去还早的不再开（`pressedAt` < `lastCommit`）。开着时按另一种范围的键（⌥Tab 开着按 ⌥`）：收起、按新范围重新开（列空了响一声）。
- **面板**：`OverlayPanel` 实例（不激活本 App、当 key 收按键、`.clickOutside` 点外面收、不切），在鼠标所在屏正中；内容复用程序坞预览的 `PreviewCard` 和 `DockPreviewLayout.plan`（横排、放不下先缩再换行，最多占可见区 90% 宽、80% 高，排不下的不列、选不到），顶上一行是选中那扇的 App 图标和名字，卡片标题前多一个小 App 图标。选中的那张是中性选中高亮（`Style.selectedFill` + 增强对比度时的描边），**跟键盘走、不跟悬停**（键盘挪 `snap`、按住连发 `instant`，旁白带「已选中」）；**鼠标真挪过才认悬停**（面板出在鼠标所在屏正中，鼠标多半停在某张上，一出来就会把选中的「上一扇」顶掉），挪过后停到一张上就选中它，卡片不抬起；每打开一次卡片整个重建（`generation`）。
- **列窗口**：一次把所有普通 App（`.regular`）用 `DockWindows.list(_:slowAfter:)` 列（**本 App 自己的不走辅助功能**——在主线程读自己的会卡到超时——开着的普通窗口直接问 NSApp：`DockWindows.own` 列，切、关、最小化、全屏都先按编号 `NSApp.window(withWindowNumber:)` 认，切走 `NSApp.bringForward`；2026-12-22 以前整个不列，用户换掉系统的 ⌘Tab 之后设置窗切走就切不回来。H 藏不了本 App，会连面板一起藏掉，响一声）：窗口服务器全表只读一次，各 App 的辅助功能照旧在主线程读（本机 7 个 App 冷启动第一遍 160 ms、之后每遍 15–18 ms，`DockPreviewProbeTests/switcherList()`）；读一个 App 超过 `slowRead`（0.25 秒）的 `slowFor`（30 秒）内不列。**顺序**（`WindowSwitcher.ordered`，纯函数）：**按一扇扇窗口最近用过的先后**（`WindowRecency`，2026-12-25 对标排查 dock-A1；功能开着时一直记：换 App、换桌面时，和听前台 App 的 `kAXFocusedWindowChangedNotification`，把正在用的那扇挪到最前），在哪个桌面都一样。**别退回「屏上谁压着谁」**：到了全屏、别的桌面，原来那边的窗口都不在屏上；点程序坞图标会把那个 App 的窗口全抬上来。没记到的才按屏上的前后、再按 App 最近被激活的先后、同一 App 保持 DockWindows 的顺序；切桌面的动画里焦点窗口可能还不在屏上，记过的照样认它（`WindowRecency.current`）；最小化、隐藏的至少排在屏上露着的、别的桌面上用过的后面（刚收起来的不当「上一扇」）。**一开始选哪张**（`initialSelection`）：排第一的是前台 App 露着的那扇时选第二张，否则第一张（本 App 在前台时第一张就是上一扇）。
- **缩略图**：自己一个 `WindowShots(capacity: 40)`，先摆缓存里的，再从选中那张起**三路同时截**（`captureLanes`，每路一扇扇按顺序，`shoot`，2 秒内截过的不再截），**截到直接换上、不淡入**；**面板出来前最多等 80 毫秒**（`waitForShots`）把第一屏截齐——等的这一下也算开着（`pending`：再按快捷键照样挑、松开修饰键照样切）。2026-12-15 用户报：原来先出面板、截到一张淡入一张，从左往右像一道白光扫过去，闲两分钟缓存清掉后每次打开都这样。空闲回收时清缓存、收着的面板整块放掉；关掉功能 `stop()`。
- **W / M**：`DockWindows.close` / `minimize`（别的桌面上的拿不到辅助功能对象，响一声不动）；关掉的从面板上拿掉、对着原来的中心重排缩小，最小化的卡片换角标。
- **加强第 1 批**（2026-12-15，拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz）：设置都在 `SwitcherOptions`（`DockPreview/SwitcherOptions.swift`，**每次打开读一次**、之后传值；认不出的值按默认），
  页面是 设置 › 程序坞预览 › 切换窗口 ›「外观与窗口」子页（`WindowSwitcherPage`，SubpageForm；程序坞预览页因此把页头画在自己的 NavigationStack 里）。
  - 大小：`WindowSwitcher.plan`——自动从 200 起、一排放不下缩到 90 再换行；小 / 中 / 大（100 / 140 / 200）就用那个高、放不下换行；**几档都一样**排满屏还放不下就每次缩 4 点、不低于 `fixedFloor` 60（自动停在 90 会比「小」列得还少）。
  - 显示在：鼠标所在 / 前台窗口所在（`DockWindows.frontFrame`，前台 App 屏上没窗口退回鼠标）/ 主屏（`NSScreen.screens.first`）。面板自己按鼠标摆，`reveal` 里 `move(to:animated: false)` 挪到选的屏——**用 move，不要直接 setFrame**：面板的自愈只认 move 定的位置（`anchoredTop` 清掉）。
  - 松开后：保持开着 = `holding` 置空（同手势打开的），↩ / 点一张才切。
  - 列哪些：`WindowSwitcher.keeps`（纯函数）——别的桌面、最小化和隐藏的看开关；别的屏幕 = 窗口中心（`DockWindow.frame`，窗口服务器坐标，最小化的是收起前的位置）落在另一块屏上，不知道在哪的、不在任何屏上的照列。不列的 App 按 bundle id 在列之前就去掉。
  - 没有窗口的 App（默认不列）：只在 ⌥Tab（所有 App）时、辅助功能读出来是零扇、又不是读超时的、屏上也没露着普通窗口的（`Listing.onScreen`：读失败也是空表）才占一格；一开始选中跳过它（按一下马上松开不替它开窗口），`DockWindow.State.windowless`、编号 `placeholderID`（从最大往下按进程号编）；不截图、不能关 / 最小化 / 全屏；切 = `NSWorkspace.openApplication`（同点程序坞图标，多数 App 开新窗口）。
  - 排序：`ordered` 先按最近用过，再分档（最小化和隐藏的「排在最后」时挪后，没有窗口的 App 总在最后），按 App 分组（`grouped`）时 App 按它头一张的位置排、「排在最后」只在组里往后挪。一开始选中的「上一扇」**按最近用过那一份认**，再找它分组后在哪（分组后的第二张常是前台 App 自己的另一扇）。
  - 面板里的键：Q 退出 App（`terminate`，访达响一声，它的几张拿掉）、H 隐藏 / 显示 App（卡片换角标；「不列」时隐藏的拿掉；之后 `makeKey` 拿回键盘）、F 只对露着的那几扇：先切过去再设 `AXFullScreen`（`DockWindows.toggleFullScreen`；最小化、隐藏的还原有动画，同一刻设全屏多半只还原了，别的桌面上的拿不到辅助功能对象，都响一声）、1–9 按**键位**（`digits`，上排和小键盘）直接切。和 W、M 一样只在没多按 ⌘⌃ 时认——**「多按」按快捷键自己带的算（`holding(opener)`），不按 `holding`**：「保持开着」时 `holding` 是空的，⌘Tab 打开后还按着 ⌘ 照样认 W、Q。
- **加强第 2 批**：
  - 三种样式（`SwitcherOptions.Look`）：缩略图（默认，`PreviewCard`）/ App 图标（`IconCell`：每扇一个大图标，最下面一行写选中那扇的标题；最小化、隐藏、没有窗口的淡一些、右下角小角标）/ 标题列表（`TitleRow`：一列列「小图标 + 标题 + App 名」，没有顶上那一行；↑↓ 挨个挑、←→ 换列）。**后两种不截图**（`showsThumbnails` 只在缩略图样式、有屏幕录制授权时为真，`capture` 看它），也就不用等缩略图。排法：缩略图照旧 `plan`；另两种走 `grid`（一样大的格子，排满一条另起一条、排满屏的不列）——`iconPlan` 自动从 96 起一排放不下缩到 48 再换行、几档都接着缩到 `iconFloor` 32；`titlePlan` 行高 = 图标 + 10、宽按档位（340 / 420 / 540，不超过能用的）。
  - 同一 App 合成一格（只在 App 图标样式、⌥Tab 列所有 App 时，默认关；⌥` 只有一个 App，合成了只剩一格）：`merged` 每个 App 留排在最前的那张当这一格，`members` 记它所有的、`inner` 记这一格摆的是第几扇；**换一扇 = 把 `model.entries[选中]` 换成那一扇**（下标照旧，切、关、最小化、全屏不用另写）。` 和 ↓↑ 在它的窗口里挑（`cycle`；按着 ⌥ 时 ` 是 ⌥` 热键，开着、合成时 `trigger(.frontApp)` 也走 `cycle`，不换范围）；一开始选中按格算（按一下松开 = 上一个 App，同系统的 ⌘Tab）；W 关掉的那一格还剩窗口时换成下一扇、不拿掉；右上角写有几扇（`counts`）。
  - 更多：缩略图下面写不写标题（`titled`，卡片不留那一行；没有屏幕录制授权、只有图标位时总写）、角标、出现前等多久（0 / 100 / 200 ms，`pending` 至少等这么久——这期间松开修饰键直接切、面板不闪；ponytail：这期间面板不是 key，别的字母落到前台 App）。设置搜索里只在某种样式才有的两行落到「样式」（`landing`）。
  - 悬停卡片时 ✕ − 旁边多一颗进出全屏（`PreviewCard.fullScreen`，只有切换器传；露着、拿得到辅助功能对象、卡片不窄于 90 点的才有）；滚轮（本地监听 `.scrollWheel`，只认面板上的）攒够一格（触控板 24 点、鼠标一下）翻一排，只有一排、标题列表时挨个挑。
- **加强第 3 批**：
  - 预览所选窗口（`Prefs.dockPreviewSwitcherPreview`，默认关；`WindowPreviewOverlay.swift`）：选中的那扇在它原来的位置（`DockWindow.frame` 换成 AppKit 坐标）盖一层图，透明度 0.85、圆角 10；一块无边框、不接鼠标、不当 key 的 NSPanel 实例（**`hidesOnDeactivate = false`**：切换器从不激活本 App，默认的 true 会让它一出来就被藏起来），`order(.below, relativeTo: 切换器面板)`。挪选中停稳 50 ms 再截，**按真实像素截**（`shoot(fullResolution: true)` → `WindowServer.capture` 不带 1x 那一位；1x 拉满整扇窗口字是糊的）、**不进缩略图缓存**（`remembers: false`，长边最多 2560 像素，一张最多约 16 MB，只留当前这一张，收起时放掉、空闲回收时连面板放掉）；没有位置的（没有窗口的 App）、截不到的（多半是最小化、隐藏的）不盖。三种样式都行，要屏幕录制授权。选中变了一律走 `selectionChanged`（`select`、`cycle`、`remove`、`reveal`、搜索）；选中那扇自己变了（M、H）走 `refreshPreview`（编号没变，先收掉再盖）。
  - 打字搜索：面板开着按 /（按打出来的字认）→ 顶上那一行换成搜索框（`CommandTextField`，`isDialogField` 出现就拿焦点），**搜着时键都交给框**（`handle` 直接放行；↩ 切、Esc 清掉搜索回到全部、Tab / ↑↓ 挑由框的 `onCommand` 回来——输入法组字时这些键归输入法，不会被抢），**松开修饰键不再切过去**（`holding` 置空）。配法同启动器（`LauncherItem.searchTerms`：标题和 App 名，中文认拼音全拼和首字母，`LauncherMatch.score`），按对上的好坏排、一样好保持原来的先后；合成一格时格里每一扇都比、这一格改摆对得最好的那扇（↩ 切到的就是对上的那扇；一样好留现在摆的）。搜索词在开始搜时按编号算好（`searchTerms`：拼音转写一条几毫秒，不每打一个字都算）。一个都没对上时 ↩ 响一声、面板留着。开始时的那一份记在 `searchBase`，搜着时关掉 / 最小化 / 换一扇也改它（`replace`、`remove`），清掉搜索时不回到旧样子。重排走 `relayout`：搜着时面板至少 360 宽、标题列表多出框那一行、一个都没对上时多一行「没有对上的窗口」；重排后缩略图按新的框再截一次（卡片变大了；`fresh` 看框，没变大的不白截）。
  - 实时刷新：缩略图样式下面板开着时选中那张每 0.5 秒重截一次（`shoot(refresh: true)`，不看 fresh；只这一张，一扇约 15 ms），收起时停。
- **加强第 4 批：启动器里搜窗口**（`WindowSwitcher.launcherRows` / `focusLauncherWindow`，结果种类 `LauncherItem.Kind.window`：目标是窗口编号、payload 是 App 路径画图标、行右侧写「窗口」、↩「切换到窗口」、不记使用）：
  归程序坞预览插件（`features` 里没有它不列，AppDelegate 另看 `Feature.dockPreview.isOn`）、要辅助功能授权（没有时空，不弹框）、切换器开着时不列（共用一份辅助功能对象）；同书签至少 2 个字才搜。
  **不在打字那一下读辅助功能**：每次呼出启动器第一次要用时排一个任务（`LauncherModel.loadWindows`，同菜单项的 `loadMenu`）在主线程列一次（冷的约 160 ms、热的 15–18 ms）、建好行和搜索词，列完重搜——用户挪过选中就留在原来那一项，没挪过就照新的排法。**收起、再呼出时清掉**（窗口开开关关，上一次的不可信）。配法同 / 搜索，最多 6 行。
  排法：有本地结果时接在它们后面；没有本地结果时**只有对得好的（词首以上，≥ 60）排第一行**（↩ 切过去），只是子串对上的排在兜底搜索、「在文件里搜」后面（浏览器的窗口标题就是标签页标题，普通的网页搜索词常被接住）。↩：启动器先收起，再核对这扇窗口还开着（`DockWindows.exists`：在屏列表里有就算，不在屏上的重列一遍那个 App；关掉了、App 退了响一声。**别按窗口号问窗口服务器**：`optionIncludingWindow` 只回在屏上的，最小化、隐藏的不回；`CGWindowListCreateDescriptionFromArray` 连刚关掉的也回、桌面还答「当前」，2026-12-24 本机 27.3 实测），按编号 `DockWindows.focus`。
- 开着时程序坞预览不弹（`isSuppressed`）。设置 › 程序坞预览：「停在图标上时弹出」（`Prefs.dockPreviewHover`，默认开；关了 `dockChanged` 不弹，⌥Tab 照常）、「切换窗口」一组两个快捷键 +「换掉系统的 ⌘Tab」（下一条）。
- **换掉系统的 ⌘Tab**（第 3 批，拍板 B3，`Prefs.dockPreviewReplaceCmdTab` 默认关，`AppDelegate.applyCommandTab`）：功能开着、开关打开、接口在、
  有辅助功能时，`WindowServer.setSystemCommandTab(enabled: false)` 关掉系统的 ⌘Tab / ⇧⌘Tab（符号热键 1、2；系统切换器在窗口服务器里先收走
  这两个键，热键拿不到；会话层的事件拦截看得到，但拦截只许状态屏建——AltTab 同做法），`HotKeyCenter.commandTab` 多挂一个 ⌘Tab，走
  `run(.windowSwitcher, pressed: ⌘Tab)`（同 ⌥Tab 先收启动台、主界面；要按着的是 ⌘）。⇧⌘Tab 系统的关了，开着时作为按键进面板往回挑；
  按着 ⌘ 时 ⌘W、⌘M 就是 W、M（关、最小化选中那扇，同 AltTab），不是收起面板。
  - **只还本 App 关掉的**：关成了记 `Prefs.dockPreviewCmdTabTaken`（这台 Mac 自己的状态，不注册默认值），关掉开关 / 关掉功能 / 撤掉辅助功能
    （听 `com.apple.accessibility.api`，同 HotKeyCenter.watchTrust）/ 退出时还回去；开的方向只开回一半时不销账、下次再试，关的方向一半成时
    退回去（`setSystemCommandTab`）。**退出**：`isTerminating` 先置上再还——`UserDefaults.didChangeNotification` 是当场同步送的，监听里会
    重入 `applyCommandTab`，不看它的话刚还回去的又被关上；退出途中不再动热键。闪退后系统的 ⌘Tab 一直关着，下次启动看到记着、又不要了就还；
    要换时每次运行第一次**不信旧账**、照样关一次（注销、重启后系统可能已经复位）。纯函数 `WindowSwitcher.commandTabChange` 单测。
  - 换掉时（真换掉了 = `dockPreviewCmdTabTaken`）`SwitcherWatcher` 不找系统切换器；设置页不列「按 ⌘Tab 时也显示」，设置搜索点它落到「换掉系统
    的 ⌘Tab」（`SettingsItem.landing`）。⌘Tab、⇧⌘Tab 录制框一律拒掉（`HotKey.isSystemSwitcherKey`：换掉之后录快捷键时它会落进录制框）。
  - ponytail：不看系统的 ⌘Tab 在本 App 关之前是不是已经被别的工具（AltTab、同时开着换掉的 Dev 版）关了，本 App 换过又还回去时会把它开回来
    （要分清得再读私有的 `CGSIsSymbolicHotKeyEnabled`，先问用户）；快捷键停着时（录快捷键、框选）⌘Tab 什么都不做。

## 6. 开关、授权、内存
- 功能开关 `Feature.dockPreview`，**默认关**（`Feature.defaultOn`，拍板 A3）；菜单栏、启动器、主界面没有入口（D1）；2026-12-14 起有窗口切换器的
  两个全局快捷键（§5⅞），它们在菜单栏、启动器、主界面也不列。
  运行中打开时缺辅助功能就弹系统授权框，有了再要屏幕录制；启动时不问。没有屏幕录制时面板最底下那行是按钮（宿主接第一下点击），点了去授权（`Permissions.grant`）、面板收起（第四轮体检 U12③）。
- 弹过一次面板约 +10 MB（14 扇、976 × 417 点，屏上量），收起后照样占着；**空闲回收时收着的面板整块放掉**（回落约 6 MB，
  下次弹时再建），连同缩略图缓存；功能关着也放（AppDelegate 看 `builtDockPreview`，没建过不建）。**关掉功能（`stop()`）
  时面板一起放掉**（R10：原来只清缓存、面板留到退出）。收起时排空闲回收（`onHide`）。

## 7. 测试口径
- 单测只测纯函数（`DockPreviewTests`）：并表、配编号、排法、选屏、`keepsOpen`、`Linger`、`Settling`（喂一串滑出 / 滑回 / 折返的位置）、事件字节、缺接口的说法。
- 按需探针 `TEST_RUNNER_KITTY_DOCK_PROBE=1`：`DockPreviewProbeTests/measure()`（只读：私有接口、程序坞结构、列 / 截的耗时）、
  `DockPreviewMemoryProbeTests/memory()`（**屏幕右上角有一块透明度 0.02 的面板约两秒**，不接鼠标）。
- 截图自检 `SnapshotProbeTests/dockPreview()`；单测和探针**不切窗口、不关窗口、不挪鼠标**（停上去的手感、切窗口准不准只能手测）。
