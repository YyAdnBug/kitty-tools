# mac-launchpad：启动台红线

Kitty 的第八族「启动台」（SPEC 在 `macos/build/research/launchpad/SPEC.md`，0.6.0）：复刻 macOS 15 的全屏图标网格。
**和现有的「启动器」（`Launcher/`，⌥Space 的搜索框）是两个东西**：名字、设置、快捷键都分开，不共用面板和入口。
代码在 `KittyTools/Launchpad/`，设置页 `Settings/LaunchpadTab.swift`；长相和动效见 `mac-whisker/launchpad.md`。

## 1. 模型（纯函数，全部单测）
- `LaunchpadLayout`：页数组 → 格子数组 → App（`bundleID` 优先，没有就按解开链接后的路径）或文件夹（名字 + 内部的页）。
  文件夹内部固定 7 × 5 = 35 个一页（`folderColumns = 7`，`folderCapacity = 35`），不跟顶层行列数走。`Codable`，整份 JSON 存进 `Prefs.launchpadLayout`（注册空串默认值：
  SettingsArchive 的「设置」一类据此知道它是字符串，用户存过才跟着导出；空串 = 还没存过）。
- **不变式**（`LaunchpadFuzzTests` 随机操作锁住）：每个本机 App（去掉设置里隐藏的，见 §2）恰好出现一次；没有空页（整份为空除外；只剩空格的也算空页）、页尾没有空格、没有空文件夹、
  只剩一个 App 的文件夹；顺序稳定。加新 App 追加到最后一页末尾；卸掉的拿掉；文件夹剩一个当场解散、空了消失。
  **拿掉过 App 时另存一份拿掉之前的整个布局**（`LaunchpadLayout.Recall`、`Prefs.launchpadRecall`，这台电脑自己的状态、不注册默认值；
  2026-12-25 对标排查 misc-A2）：正在换新版、外接盘没插的那个 7 天内回来，就从那份重新合一遍、放回原处（解散了的文件夹连名字一起回来）；
  用户动过布局、过了期就不管，照旧追加到末尾。
  **同一个路径上换了 bundle id 的是同一个 App**（2026-12-28 对标，`rekeyed`，合并前先做、那份「拿掉之前的」也过一遍）：原地换身份，
  不当成「卸一个、装一个」——不然它掉到最后一页，两个 App 的文件夹还被解散。隐藏名单记的是旧 id，换了会重新出现。
- 挪格子、建 / 加 / 拖出 / 解散文件夹、改名、按行列数重新分页、默认排法、合并本机 App 全在 `LaunchpadLayout` 的纯函数里，
  界面和总控不许自己拼页数组。拖动传的是**格子的 id**（`LaunchpadTile.id`，`app\n<id>` / `folder\n<uuid>`）。
- 把一页的最后一个图标拖到后面的页，那一页就没了、后面的页号都少一个：`commit(_:sourcePageGoes:)` 跟着减页号，屏上还是放下去的那一页
  （2026-12-28；原来跳到再后面一页，刚放下的不见了）。
- 行列数改了（设置里，`Launchpad.reflow(from:)`）**页边界保住**（第四轮体检 E12，`LaunchpadLayout.tidied`）：容量变大什么都不动（页本来就可以不满，同系统启动台），变小只把每页挤出来的顺到下一页开头（日常编辑的 `pushed`），**不从头紧排**（`repaginated` 只给导入时每页比容量多的库、默认排法用）；真挪了图标才存盘、留撤销点（连同改之前的行列数 `Prefs.launchpadUndoGrid`，撤销时一起换回去——只换布局的话下次打开又按现在的容量挤一遍），岛上带「撤销」。启动台没开着也生效；打开时（`openingPlan`）同样走 `tidied`。
- **留空位**（`Prefs.launchpadKeepsGaps`，设置 › 启动台「允许留空位」，**默认关** = 照 macOS 15；issue #76，2026-12-28）：页里可以有空格
  `LaunchpadTile.gap`（存成 `{"kind":"gap"}`，**格式号不升**：0.12.0 及以前按「不认识的格子」跳过 = 自动挤紧，App 不丢）。
  - 开关只管一件事：拿走一格（挪走、建 / 加进文件夹、卸掉、隐藏、文件夹空了）以后那里**留成空格还是后面的往前补**（各纯函数的 `keepsGaps`）。
    怎么挤是同一套规则、不看开关（`filled`、`pushed`）：插进去的往后挤到第一个空格为止，放不下先补掉这一页的空格，一个都没有了才顺到下一页开头，
    下一页也只挤到它的第一个空格；没有空格时算出来就是原来的样子。
  - 开着时挪格子走 `putting`（目标是**第几格**，手里那个原来的格子当空格；文件夹里拖出来的一步放到位，**别先 `draggingOut` 再挪**，
    会多挤一次、多留一个空格）；关着时照旧 `moving`（插入位置）。拖动时画的（`LaunchpadModel.preview`）和松手后存的都走 `filled`，所见即所得。
  - 指针在空格上落点马上换、不等让位那 0.15 s（没有图标要让；等的话快快地拖过去松手会落回原处，而空格上看不出落点还没换）。
  - 新装的、再显示的照旧接在最后一页末尾，不填中间的空格。关掉开关当场挤紧（`Launchpad.closeGaps`，页边界不动）、留撤销点；
    撤销换回来的布局里有空格就把开关一起打开（同行列数那一条的道理）。开关跟着别的路关上的（导入设置），打开启动台时挤紧。
  - 记着「拿掉之前那份」（Recall）的合并，开着时只有这次真有回来的才从那份重新合（不然开关关着时卸掉、隐藏的，一打开开关就都冒出空格）；
    关掉开关挤紧不算用户动过布局（`Recall.following`）。
  - `tiles` / `apps` 不含空格，`pages`、`currentTiles`、`locate` 含（下标 = 第几格）；方向键只停在有图标的格子上（`neighbor` / `entry`）。
- **合并本机 App 时空列表 = 还不知道**（App 刚启动、后台扫目录还没回来）：`merged(apps: [])` 原样返回，打开时不合并、不存盘，
  扫完再接（G2：当成「全卸了」会把用户的布局清空并存盘）。恢复默认排列在目录为空时不做。
- 拖动的落点（G3，纯函数 `LaunchpadModel.dropTarget`）：拿起时空位留在原处；指针在某个**画出来的**图标的左 / 右半 = 插到它前 / 后，
  在它的中心区（内缩 20%）= 合成候选、空位不动，在空位上什么都不变（留空位开着时：放到那一格，见上）。合成候选永远是指针下面画着的那个，不按原布局的下标取；
  只有拖 App 才合成（拖文件夹照常挪，G11；从文件夹里拖出来的 App 也能直接合进别的文件夹、别的 App，2026-12-28：`folding` / `adding` 直接从文件夹里拿、不先 `draggingOut`，不然满页时会先挤走一个）。最后一页的右边缘停够 = 松手新开一页（G10）。
- 2026-10-18 交互对齐（方案 `build/research/launchpad/INTERACT.md`、调研 `github-survey.md`；时长都在 `LaunchpadDragTiming`，单测用 `.immediate`
  让位不等）：落点要变时等 0.15 s 才换（`scheduleReflow`），**松手执行屏上正显示的**落点 / 合成，不按松手那一刻的指针重算；
  停在文件夹上（合成底板出来后再 0.6 s）它自己打开，能放进任意一格、文件夹里也能挪（`LaunchpadLayout.placing`，满了顺到下一页）；
  进过面板再拖出 14 pt 就关文件夹、接着在主网格里拖（松手时先 `draggingOut` 再挪）；边上 60 pt 停 0.4 s 翻页、一直停着每 0.6 s 再翻；
  文件夹开着时拖到面板里左右 40 pt（`folderEdgeZone`，在面板里面、不和拖出去的 14 pt 撞）同样翻文件夹的页，只翻到已有的页；
  文件夹面板的位置按算式（`folderPanelRect`），不量（长出来的那一下量到的是缩着的框）。
- 网格和文件夹里的图标**按格子的 id** 建（`PlacedTile`，`.position` 摆到第几格），不按位置建：落点一变让位的图标才会滑过去。
  按住的手势挂在每个图标上（只管按下），被拿起、被拆掉都没关系，挪和松手看下一条。主网格的图标一直是 `JigglingIcon`（NSImageView、
  图层抖动），文件夹面板里平时是 SwiftUI 的 Image、抖动时换成 `JigglingIcon`（`AppIconView`）：**两种视图之间换必须不带动画**
  （带着进抖动的动画换会淡出淡入，进出编辑闪一下；改了这里跑屏上实录自检）。
  量图标位置的单测：主网格量 NSImageView，文件夹里按像素看。屏外的 `cacheDisplay` 画不出动画中途的变换和离场视图的层次，
  要看真动画只能屏上录（ScreenCaptureKit 只录那一个窗口；屏外窗口录不到，报 -3811），先问用户：按需的 `LaunchpadAnimationLiveTests`
  （`TEST_RUNNER_KITTY_LIVE_LAUNCHPAD_ANIM=<目录>`，命令在 AGENTS.md）录开关文件夹、进出抖动、让位，查开关有中间帧、进出抖动不闪。
- **拖动的「挪 / 松手」在 LaunchpadView 最外层另收一份**（`simultaneousGesture`）：格子只负责按下。拖出文件夹时文件夹那块界面收完会被拆掉，
  挂在格子上的手势跟着被取消、松手收不到（同 G30）；最外层一直在。两份都喂进去没关系（同一个指针位置；松手第二次进来时已经没有拖动）。
  单测 `LaunchpadInteractTests.realDragOutOfAFolderStillDrops` 拆掉最外层那份就红。

## 2. App 目录
- 复用 `AppCatalog.scan()`（同一份目录、去重、中文名、拼音、首字母），**只留 `.app`**，目录扫描在后台（`@concurrent` 的 `LaunchpadCatalog.loadInBackground`，回来接上；打开路径不扫）：不要系统设置的面板（kind `.url`），
  不要访达，也不要 `/System/Library/CoreServices/Applications` 里的（启动器 2026-10-30 起扫它：钥匙串访问、归档实用工具这些，
  系统的启动台不列；`LaunchpadCatalog.shows`：`/System/Library/CoreServices/` 下的一律不要，第四轮体检 E9）。`LaunchpadCatalog.load()` 顺带读 bundle id、`LSApplicationCategoryType`（本地化名给文件夹起名）、
  `Contents/_MASReceipt/receipt`（只有 App Store 装的才给删）。目录修改时间（`AppCatalog.signature`）变了、或者离上次扫超过 5 分钟（`LauncherModel.rescanInterval`，
  第三轮体检 U4：装进 /Applications 子文件夹里的、子文件夹里升级的，顶层目录的修改时间不变）才重扫，都在打开时后台扫、不挡打开。
- **访达的替身也列**（2026-12-28 对标，`AppCatalog.aliasTarget`，启动器同一份）：替身是普通文件、名字多半不带 `.app`，按它指的那个 App 列
  （和本体去重）；指的在外接盘、网络盘、桌面 / 文稿 / 下载 / iCloud 云盘里的（`readingAsks`）不去读里面（会弹授权框），按替身自己的路径、
  名字、图标列，打开时系统自己跟到目标（2026-12-28 实测）。解替身一律 `.withoutUI, .withoutMounting`。
- **没有 `Info.plist` 的「.app」文件夹不列**（同日，`LaunchpadCatalog.isBareFolder`；命令行工具安装包带进来的，点了没反应）：只在启动台挡，
  启动器照旧搜得到——自己写的脚本 App 可以没有 Info.plist，打得开。
- 图标 `NSWorkspace.shared.icon(forFile:)`（文档写明任何线程能调），**在后台画成一张位图、常驻**在 `LaunchpadIcons`
  （2026-10-18 真机反馈「第一次打开卡一阵」后改的，用户定常驻：本机 111 个、185 px 见方约 15 MB）。系统图标是多尺寸的，交给界面
  每画一次都重渲染（111 个第一次 1.8 s、之后每遍 0.25 s，全在主线程），所以界面只拿位图。目录扫完就预热；边长 = 所有屏里最大的图标 × 缩放倍数，
  屏变大了重画（旧图先留着）；还没画好的给透明占位、画好一批界面自己刷新。单测和截图自检用 `synchronous: true`（缺了当场画）。
  **位图按 App 包的修改时间认**（`LaunchpadProjectApp.modified`：包本身和 `Contents/Info.plist` 取晚的；第三轮体检 B3）：升级换了图标的照新的重画，
  画好之前旧图照样显示；扫完目录已经不在的（卸掉的）放掉（`LaunchpadIcons.prune`）。启动器那边重扫 App 目录时清掉 App 路径的图标缓存（`LauncherIcons.forget`）。
- **搜索排序和启动器学同一份使用记录**（2026-11-10，论坛反馈「输 s 回车开了 Safari」）：`LaunchpadModel.boost` 由总控接
  `LauncherUsage.boost`（`LauncherMatch.rank` 同一个公式，同分按 `LauncherItem.systemUse`——系统记的使用——再标题短的在前）；
  打开 App **成功后**记一次（`Launchpad.open(_:query:)`：搜着时连输入一起记，直接点格子只记全局，会进启动器的「常用」）。
  单测、截图自检不接，只按匹配分。
- **右键菜单**（2026-12-30，`LaunchpadMenu.swift`；对标里别家都有、我们没有）：入口只有一处——`LaunchpadPanel.sendEvent` 认右键 / ⌃ 点 /
  触控板两指点（`ActionSystemMenu.Source.opensMenu`），点到谁由 `LaunchpadModel.menuTarget(at:)` 按模型的格子算式认（图标连名字；空白处不弹、
  照旧当点空白）。**不往格子上挂 `.contextMenu`**：格子上有按下 / 拖动的手势，三种格子（主网格、文件夹里、常用那一排）还得各挂一份。
  项目按「这个 App 此刻在哪」出：在文件夹里才有「移出文件夹」，有别的文件夹才有「移到文件夹」，搜索时才有「显示它在哪儿」，隐藏着的只给
  「在启动台里显示」，「删除…」同抖动的 ✕ 只给 App Store 装的（§5，走同一个确认）。隐藏、解散文件夹在岛上带「撤销」。
  **不做「移到第 N 页」**（macos-launchy #13：页数一多菜单没法用，拖更快）。改布局的一律走 `commitFromMenu`，别直接写 `layout`。
- **隐藏的 App**（issue #44，`Prefs.launchpadHiddenApps`）：只在排布时去掉——`Launchpad.layoutApps` 是目录减隐藏的，打开时合并、默认排法、
  导入后合并都用它（等于没装，布局纯函数不用知道隐藏这回事）；**目录本身不减**：搜索、按 id 打开、图标照旧用整个目录（隐藏的照样搜得到），
  导入读旧库给的也是整个目录（不然隐藏的被算进「已经卸掉」）。全隐藏了时 `merged(apps: [])` 当「还不知道」原样返回，布局不动。
- **常用的一排**（issue #44，`Prefs.launchpadFrequentRow`，默认关）：打开时总控按 `systemUse` + `LauncherUsage` 全局分排好塞进 `model.frequent`
  （`Launchpad.frequent` 纯函数，0 分的不上、隐藏的不上、最多列数个），这次开着时不变；`model.metrics` 跟着它多留一排（`LaunchpadMetrics.frequentRow`），
  落点、格子中心都走同一份尺寸。这一排不在布局里、不能拖、方向键不进，点了走 `model.open(app:)`（照样记使用）。
- 背景的壁纸（`LaunchpadWallpaper`）只读 `NSWorkspace.desktopImageURL` 那个文件，后台缩着读、裁、模糊，缓存一套（全糊的一张 + 开 / 收半路垫底的轻糊一张，`Blurred`）；不截屏、不要权限。
- 第一次自动导入、设置里重新导入时，岛上先挂「正在按原来的启动台排列…」（`.progress`），排好换成结果（第一次自动导入先看旧库的文件在不在：系统里根本没有就直接按默认排法、不挂进行中也不出结果提示，第四轮体检 U13⑦）；导入期间用户动过布局就不覆盖、换成「已保留你刚才的排列」。打开到第一帧、翻页每帧的时间要量（R11），写进 PLAN。

## 3. 窗口
- `LaunchpadPanel` 固定 `darkAqua`（浅色系统下搜索框也是白字，F16）；先摆面板再出岛（F14）。它是「浮层只有 OverlayPanel 一种」的新例外（mac-overlay-panel §1）：无边框、`.nonactivatingPanel`、
  `canBecomeKey`、`canBecomeMain = false`、`hidesOnDeactivate = false`、`animationBehavior = .none`、`isReleasedWhenClosed = false`。
  层级 `.statusBar`（高过菜单栏和程序坞，低于截图遮罩 `popUpMenu + 1`；#93 起从程序坞那个独立图标打开时例外：降到程序坞下一层、网格按 `visibleFrame` 排，菜单栏和程序坞露在上面，再点同一个图标收起），`[.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]`，
  `constrainFrameRect` 原样返回（别被挪到菜单栏下面）。
- **拖进程序坞**（2026-12-30，`LaunchpadDockDrop.swift`）：我们自己的拖动出不了窗口，指针到了程序坞那一条就换成系统的拖拽
  （`beginDraggingSession`，布局不动、手里那份收掉）。四条别改回去（Liftoff 实测过的）：剪贴板上只放 App 的文件网址；**只给 `.link`**（给了 `.copy`
  程序坞不收）；面板先降到程序坞下一层再起拖，不然松手落在我们自己身上；**拖完（`endedAt`）才拆窗口**，拖到一半拆了发起方，这次拖拽就断了。
  哪儿算程序坞是纯函数 `LaunchpadDockDrop.zone`：程序坞在底边（常驻或自动隐藏）→ 屏幕底边一条；**在左右两边而且被盖着时不算**——那两条边是拖着
  翻页的（要放进去就从独立图标打开启动台，程序坞露着）。不改 `com.apple.dock` 的偏好、不重启程序坞（LaunchNext PR #291 那种做法）。
- 每屏一块：**每次打开在鼠标所在的那块屏新建、收起后放掉**（`Launchpad` 自己拿着，不是 `TransientPanel`——它认的是
  `OverlayPanel`）。换屏 / 拔屏通知到了就收起，下次按新的鼠标所在屏重开。
- **永远不调 `NSApp.activate`**：`orderFrontRegardless()` + `makeKey()` 只把键盘拿过来。打开 App 时那个 App 自己激活，
  面板先收起（不留动画）。
- 键盘：搜索框（`CommandTextField`）挂进窗口时登记成 `initialFirstResponder`，一打开就能打字；方向键 / ↩ / Esc 走
  `doCommandBy`（组字期间归输入法，不抢）；⌘← / ⌘→ / ⌘W 走面板的 `performKeyEquivalent`（**只比 ⌘⌃⌥⇧ 四个修饰键**：真的方向键带 `.numericPad` `.function`、大写锁定带
  `.capsLock`，整个 `modifierFlags` 比永远对不上；单测造事件要带上这几个标志，2026-12-28）；焦点不在搜索框时走面板 `keyDown`。
  **不装全局按键监听**。两指滑 / 滚轮从面板的 `sendEvent` 进（`.scrollWheel`），别处不许装事件监听。滚轮单独反向（`Prefs.launchpadWheelReversed`，#93）只在 `LaunchpadModel.scroll` 没有阶段的那一支里做一次：上下拨的和按着 ⇧ 拨的反，横着的滚轮不反。
- **触控板上拖着翻页**（2026-12-11，用户反馈「三指滑会卡住，松手才按距离翻」，又要求「其他手势也考虑到」）：三指拖移、单指轻点两下拖移
  对 App 来说就是按住拖，空白处起手本来就翻页；补齐两处——① 按下时触控板上有三根以上手指（`LaunchpadModel.fingersOnTrackpad`）、
  起手在图标上、不在抖动：这一下是翻页（`swipe`；文件夹开着翻文件夹的页），不拿起图标；没挪够 5 pt 就抬手 = 点了这个图标
  （三根手指搭着、另一根按下去的点击）；抖动时、鼠标和单指按住拖照旧拖图标。松开由格子和**界面最外层那份**一起收（`isSwiping`；
  只收松开、不收挪动——同一位置喂两遍会把速度压下去）：关了文件夹、换了布局，格子被拆掉、它的松开收不到，不收的话 `swipe` 卡住、
  下一次点图标被吃掉。② 系统的三指拖移和轻点两下拖移抬手后约半秒才发松开（好让手指放回去接着拖）：拖着翻页起手时触控板上有手指
  （`liftEnds`；鼠标拖时没有，不管）、手指**全抬起来**的那一刻（`fingersLifted`）就按松手翻 / 弹回、接着手指的速度，晚到的松开只收尾
  （`awaitingMouseUp`），不再算一次、也不当成点了空白。只认全抬起来：拇指按着、食指抬起来挪位接着拖是常见拖法，不能当松手。
  拖着翻页的时间一律用挂钟（`Date()`），不用 DragGesture 值里的时间：和抬手那一下的时间混用，松手算出的停顿不对、速度变 0。
  手指数来自 `LaunchpadFingers`（`TouchpadWatcher.swift`）：启动台开着时在 `Shell/Touchpad` 上另订一份（key `launchpad.fingers`），
  框架线程上只数手指、全抬起来那一下才派回主线程；收起时退订。
  别的手势：两指滑、鼠标滚轮（含横向、⇧ 滚轮）、妙控鼠标单指左右扫都是滚动事件，走上面那条 `.scrollWheel`。
  **没有阶段的都当滚轮、不跟手**（2026-12-28 对标）：一格一格的一格一页；精确的（高分辨率滚轮、别的平滑滚动工具发的）走 `LaunchpadWheel`——
  连着的一串攒够 12 点翻一页，之后每 240 点再翻一页，停过 0.15 秒或反向重新攒（两个数没在真的高分辨率滚轮上试过，手感不对调它们）。
  往下、往右拨 = 下一页，横竖一样。四指左右扫（切桌面）、
  四指上推 / 下推、两指从右边缘滑、查询、智能缩放是系统的，App 收不到；它们出来时启动台靠丢 key 收起（F23）。**没另接换桌面的通知**：
  多块屏各有各的桌面时焦点换屏也报换桌面、捏合松手那一刻才拿键盘也会碰上，误收；真机看到切了桌面启动台还盖着再说
  （HANDTEST「启动台里三指拖移翻页、各种手势」第 9、10 条）。
- 点空白处收起：由界面的背景层收（面板盖满整块屏）；文件夹开着时点空白只收文件夹。
- 失去 key 就收起（F23，`LaunchpadPanelShouldClose`：新的 key 窗口是自己的 sheet / 子窗口不收）。**例外**（2026-12-08 面板焦点，
  PLAN §10「面板焦点」）：打开启动台之前点开的慢 App 启动完自己跳上来抢走的那一下不收，前台还给原 App、把键盘拿回来——判据和做法在
  `Shell/LaunchSteal.swift`，一次打开一份（`open` 建、`close` 放），丢 key 后 50 ms 才判，所以别的失焦也晚 50 ms 收。
- 搜索框的焦点按面板自己的 `firstResponder` 拿放（`LaunchpadPanel.setSearchFocus`，model 的 `onSearchFocus` 接，模型里一律走 `setSearchFocus`）：
  开文件夹、进抖动时放掉，关掉 / 退出时还回去（G9：原来只放不还，之后打字只会响一声）。不用 `NSApp.keyWindow`。
- 点在搜索框上：面板 `sendEvent` 收到 `.leftMouseDown` 时按点 hitTest，落在搜索框（`initialFirstResponder`，**只认 NSTextField**：界面刚挂上时那里先是
  整个界面视图）或它的字段编辑器里就报 `onSearchClick`（不拦，照常派发）→ `model.searchClicked()`，界面把占位挪到左边、亮出插入点
  （焦点本来就在框里，点了没变化，用户以为没点中；2026-10-19）。屏外单测等 `initialFirstResponder is NSTextField` 再取，别拿整个界面视图当搜索框。
- 收起后晚一拍拆界面：面板在 async 里强持一拍，只放**这块面板自己的**模型（中间又开了新的，新模型不能被放掉，G20）。
- **界面只建当前页和左右各一页**（第四轮体检 F4⑥，`LaunchpadModel.builtPages`）：翻到哪补到哪、建了不拆（收起时整块放掉）；一下跳好几页（点页点、⌘← ⌘→）时两页之间整段都补上（`pagesToBuild`，中间那几页是滑过去的）；没建的页是同样大的空位，网格框照样量。屏外量的（`LaunchpadProbeTests`，300 个 App 8 页）：一次全建第一帧约 140 ms、多占约 90 MB，改后约 40 ms、约 26 MB。
- 拖动 / 搜索中来的布局（导入、恢复默认）和扫完的目录先压着，松手 / 清空搜索时（model 的 `onSettled`）再换（G14 / G26）；
  压着的布局在模型里（`LaunchpadModel.replaceWhenIdle`），松手换上时**再交给总控存一次盘**——松手那一挪已经把「拖之前那份 + 这一挪」存下去、
  盖掉了总控先存的那份（第三轮体检 B4：第一次自动导入恰好在拖的时候排好，下次打开导入的排法就没了）；
  点一下打开 App 按**目录**找，不按布局（搜索结果里刚装、布局里还没有的也开得了）。
- 收起后放掉窗口和界面；还在跑的动画、计时、追踪区先停再放（别在回调里碰已经放掉的面板）。
- **开 / 收只有一个数**（2026-10-19）：每块面板一个 `LaunchpadZoom`（0 = 收着、1 = 摆好），窗口透明度和上面那层的缩放都只听它（`apply`），
  跟手时屏幕刷新回调（`NSView.displayLink`）每帧取识别器的进度，松手和所有按键入口都走它的临界阻尼弹簧（打开 0.4、收起 0.3，
  接着手指的速度、不冲过头）。**别再给窗口透明度单独上 `NSAnimationContext`、给缩放单独上 SwiftUI 动画**：两套交接不上。
  收起时这一份从总控手里交给那块面板自己走完（只有刷新回调拿着它；作废刷新回调晚一拍，别在它自己的回调里把自己放掉），
  新开的面板用新的一份（同 F20）；收起那一段面板 `ignoresMouseEvents`，点击落到后面。刷新回调不来时到点兜底落定。

## 4. 入口和互斥
- 入口：菜单栏（`HotKeyAction.sections` 里「启动台」一节）、现有启动器里的「启动台」一条、全局快捷键（**默认不设**，
  设置 › 快捷键 里录）、触控板捏合（§6，主入口）、触发角（§7，默认关）。
- **F4 打开启动台**（2026-12-30，`Prefs.launchpadF4` 默认关、留在本机，`AppDelegate.applyLaunchpadKey`）：Apple 键盘的 F4 发的不是 F4（键码 118），
  是媒体键：177（放大镜，系统符号热键 187 = 系统搜索）、老键盘 131（启动台图标，符号热键 173）。系统先收走，所以照「换掉系统的 ⌘Tab」那套
  （mac-dock-preview）：`WindowServer.setSystemLaunchpadKeys` 关掉那两个系统动作，`HotKeyCenter.launchpadKey` 自己挂上（带不带 fn 标志各一份，
  同一下只认一次）；关开关、移除插件、退出都还回去，`Prefs.launchpadF4Taken` 记账（不注册默认值），闪退后下次启动认出来还。
  **不要辅助功能授权、不建事件拦截**。录制框录不进这两个键（`HotKey` 只认 128 以下的键码），别的键盘的 F4 直接录。快捷键停着时（截图框选、
  录快捷键）按 F4 什么都不做。
- 和别的浮层互斥：打开启动台前先收主界面（第四轮体检 E24⑦）、剪贴板面板、启动器、选状态面板、快速记一条、翻译浮窗（`Launchpad.willOpen`）；
  按别的功能键、开设置窗 / 全部便签、进状态屏、开始截图 / 录屏时先收起启动台（`hidePanels` / `beginCapture` / `run`）。
- 截图框选、长截图、录屏选区 / 倒数、状态屏、正在录快捷键、读选中文字、**锁着屏 / 切到别的用户时**（`InputBlock.isSessionAway`：触控板的帧那时照样收得到，2026-12-28）**不响应**（`Launchpad.canOpen`，同便签边缘的 `canFan` 路数）。
- **调度中心开着时打开 = 先让调度中心退掉**（2026-10-19 真机反馈：调度中心给窗口画的 ✕ 盖在启动台上、还点得到；它不是普通窗口，调高层级也盖不住）。
  `LaunchpadMissionControl`：认法只认 macOS 27 起 WindowManager 那块整屏大小的 19 层窗口（纯函数单测）；退法是打开系统的「调度中心」App
  （开着时再打开 = 退出，`activates = false`）。启动台照常马上出来（捏合照样跟手），但**等它退干净（那块 19 层窗口没了）才收鼠标、makeKey**
  （`waitForMissionControl`）：退场中途就 makeKey，WindowManager 的窗口排序会乱——之后某个应用的窗口一直压在最上面、切到别的应用也盖不过它，
  要 `killall WindowManager` 才好（2026-10-19 真机两次；独立小程序分开试过：光让它退、等退干净再盖面板、马上盖但退干净再 makeKey 都不乱）。
  1.5 s 还没退掉就把启动台收起来（真机见过第一下没退掉、启动台拿着键盘压在调度中心上 3 s，随后那次就乱了）。
  26 上不认（总览归程序坞的整屏 18 层，「显示桌面」时也有，认错会反过来打开调度中心）；App Exposé 也是 19 层、退不退得掉没验。
- 启动台关掉（功能开关 `Feature.launchpad`，设置 › 通用 › 功能 和启动台页第一行；2026-10-21 起，原来的 `launchpadEnabled` 并进来，
  `Prefs.migrate` 挪一次）：入口都不响应、不建窗口、不读触控板、没有触发角；`turnOff()` 收起开着的、放掉常驻的图标位图，再打开时
  `prepare()` 在后台补画（`AppDelegate.applyFeatures` 调；mac-native §1「功能开关」）。
- **只在 macOS 26 起有**（`Launchpad.isAvailable`，2026-10-19 用户定：15 有系统自带的启动台，26 起删了）：15 上整个藏起来——
  `HotKeyAction.sections`（菜单栏、快捷键页、启动器）、`SettingsPage.visible`（设置侧栏和搜索）、`ShortcutsSheet.groups`（速查表）里都没有它，
  快捷键不注册、不参与查重，`prepare()` / `applySettings()` 直接返回（不扫目录、不找私有框架、不起捏合和触发角），开不开看 `Launchpad.isOn`。
  排法和快捷键照旧存着、导出导入照旧带上（升到 26 就出来）。**新加入口一律走上面这几处或看 `isOn`**，别直接读功能开关的偏好键。

## 5. 删 App
- 抖动模式里只有 **App Store 装的**（有 `_MASReceipt/receipt`、路径不在 `/System` 下）显示 ✕；点了先确认（破坏性按钮，
  说清会进废纸篓），确认后 `NSWorkspace.shared.recycle`（异步回调；成了才改布局和目录，失败岛带「在访达中显示」，
  `LaunchpadRecycle` 的回收器可注入，单测不真删；**等回收的这会儿启动台可能已经收起、模型放掉了**：结果照样在岛上说，布局下次打开时合，2026-12-28）；系统 App 和别的 App 不给删。

## 6. 触控板捏合（第 3 批）
- 私有 `MultitouchSupport.framework` 只许**运行时 `dlopen` / `dlsym`**，不链接、不写进工程设置；找不到符号 / 设备就退回，
  设置里那一行写明「这台 Mac 上用不了，用快捷键或触发角」，别的入口照常。
- 框架、设备归 `Shell/Touchpad`（2026-11-28，issue #59：几个识别器共用一路，启动台的捏合是其中一个订阅者 `TouchpadWatcher`）：
  第一个订阅者来了才枚举、注册，最后一个走了注销 + `MTDeviceStop`；按传感器尺寸只认触控板（Touch Bar、妙控鼠标不收；量不了尺寸就都收）；
  `MTDeviceStart` 起不来的跳过，一个都没有 = 用不了，但照样听插拔。
- 回调在框架自己的线程上：回调里只把这一帧拷成值类型，交给每个订阅者；捏合那一份（`PinchTracker`）交给 `Mutex` 里的 `PinchRecognizer`，
  跟着的那一下的进度每帧写进它的 `progress`（`Mutex`），**只有开始 / 松手 / 取消三件事** `DispatchQueue.main.async`（每帧都派的话触控板约 8 ms 一帧、屏幕 60 / 120 Hz，
  节奏对不上会抖）。**不在回调里碰主线程状态**。
- **默认 MainActor 隔离下，框架线程碰到的东西一律显式 `nonisolated`**（G1）：快照 `TouchpadBridge`、全局 `delivery` /
  `contactCallback`、回调本体 `handleContactFrame`、`PinchTracker`、收帧的 `consumer(feeding:)` 和派回主线程的 `forwarder`。C 函数指针的字面量里**不写任何闭包**，只调一个
  nonisolated 函数——不写的话它们会被推成 @MainActor，框架线程一调进来就被 Swift 6 的隔离检查 trap（一碰触控板就崩）。
  单测在后台线程上直接调那个 C 回调（`Touchpad.contactCallbackForTesting`）锁住。
- 已经开着、灵敏度没变时 `start` 什么都不做（G8；同一个 key 重订只换快照、不重起设备）；醒来、`AppleMultitouchDevice` 插 / 拔时 Touchpad
  在最后一个通知之后 0.3 s 重新枚举、注册，再叫各订阅者的 `onReset`——捏合换一个新识别器、报一次取消（G24：醒来那一下没起来的，设备回来时的通知再试）。
- 手势选哪种（`Prefs.launchpadPinchGesture` = `PinchFingers` 的 off / four / five，默认 four，2026-10-19 照用户给的同类设置加的）：
  四指认 4 指及以上（同系统的「应用程序」；2026-10-19 前是正好 4 指，真机日志里捏的时候常常多碰到一根、捏到一半就断），五指认 5 指及以上（和四指的横扫 / 上推完全错开）；
  跟着的时候手指数在认的范围里跳（4 → 5 → 4）接着跟：按现在的进度换成这几根手指的起点，进度不跳，少到不认了才是松手；关闭 = 不注册回调。手指数和灵敏度一样进 `start` 的「没变就不动」判断（G8）。
  设置页那一组的页脚写清怎么认：系统的捏合手势开着时（27 是「App」或「显示桌面」任一行）让给系统，关掉后自己读触控板，唤醒后自己接上（不用像同类那样给「唤醒后重启」的开关）。
- 功能开着、框架能用就注册回调，**不看系统手势开没开**（2026-10-19：原来系统的开着就不注册，系统设置改了我们收不到——Kitty 启动时系统的开着、
  之后用户关掉，捏合一直没反应，要开一次设置页才接上）；**识别到之后先问 `canOpen()`**（状态屏 / 截图 / 录屏 / 录快捷键时不打开），再读系统手势（开着就不打开）；
  关掉时注销 + `MTDeviceStop`。
- 识别器是纯状态机，单测喂造好的帧序列。**跟手**（2026-10-19，拍板页 `build/research/launchpad/GESTURE.md` A，数都在 `PinchRecognizer`）：
  比例 = 到质心的平均距离 ÷ 落指时的；缩 / 涨 4%、质心挪动 ≤ 0.05 且距离的变化不小于质心的挪动（横扫是平移）、落指后 ≥ 40 ms = 开始；
  进度 = 走了多少 ÷ 满格（满格就是灵敏度那两个比例），夹 0…1；跟着时质心挪过 0.22 = 横扫，取消、这把手指不再认；手指数变少 = 松手
  （带松手前那一帧的进度和速度，抬手那一帧的位置会跳，不用），变多 = 取消；落指后放了 1.4 s 还没开始就以现在为新起点。
  松手：进度 ≥ 0.5，或朝前 ≥ 1.5 满格 / 秒 → 走完；朝回 ≤ −1 → 退回（`completes`）。
- 跟手的画面（`Launchpad.pinch` / `finishPinch`）：关着时开始捏 → `open(interactive: true)` 建面板（透明、`ignoresMouseEvents`、**不 makeKey**），
  `LaunchpadZoom` 每帧取进度；松手走完才 `activate`（收鼠标、makeKey、焦点进搜索框），退回就按 `close` 收掉（倒着走打开那一段，`forward: false`）。
  开着时开始张开 → 同一个 `LaunchpadZoom` 跟 1 − 进度，松手走完 = `close`、退回 = 弹回 1。开着时捏合、关着时张开都不理。
  监听停掉 / 重新枚举时 `TouchpadWatcher` 两种各报一次取消（`abandonGesture`）；跟手期间每 0.5 s 看一眼 `Touchpad.framesSeen`（手指放着不动也一直有帧），
  没涨 = 设备断了，当取消（`watchPinch`）——别让捏到一半的面板一直半透明地挂着。捏合建的面板**松手走完之前不算打开**（`awaitingCommit`）：
  第一次自动导入、「排列读不出来」的提示都等松手定了再做，退回去的不导入。
- **面板和模型的回调只认现在这块**（2026-10-19 评审）：收起要走约 0.35 s、这期间旧面板还是 key，新的那块可能已经被捏出来（还没当过 key）。
  `onResignKey` 比 `panel === self.panel`、`onOpenApp` 比 `model === self.model`，不然旧面板 orderOut 失去 key、或在旧面板上按 ↩，
  会把新开的那块当成「别的 App 到前台」收掉。拆模型按收起那一刻取的那个（`finishClose(_:model:)`，G20）。
  `Launchpad.release` 是松手之后走到哪的纯函数（四种：走完 / 退回 × 捏合 / 张开），单测锁住。**单测里不注册回调、不读真触点**；「真的读得到」是按需探针
  `TEST_RUNNER_KITTY_LIVE_TOUCH=1`（真的注册回调、读这台机器的触控板；跑的时候放四根手指捏一下；测试进程里读到的键是
  `KITTY_LIVE_TOUCH`——xcodebuild 去掉 `TEST_RUNNER_` 前缀，G16）。
- 系统的应用程序捏合开没开（`TrackpadSystemGesture`）：**macOS 26 只读 `com.apple.dock` 的 `showSpotlightGestureEnabled`，没存过默认开**。
  26 的旧四指 / 五指键不再决定这个手势，`showDesktopGestureEnabled` 只管原生「显示桌面」，不能拿它当应用程序开关。
  其他版本沿用 `com.apple.AppleMultitouchTrackpad`（蓝牙触控板是 `com.apple.driver.AppleBluetoothMultitouch.trackpad`）的
  `TrackpadFourFingerPinchGesture` / `TrackpadFiveFingerPinchGesture`；几个域合起来（`combined`，G5）：任一域显式开 = 开；有域显式关、没有显式开 = 关；所有域都没信息才默认开。
  **27 上这两个键是「App」（捏拢）和「显示桌面」（张开）两行共用的**（系统设置扩展里同一个 `multiFingerPinch`；2026-12-10 用户反馈：只关「App」
  提示不消失、捏不出启动台）：开着哪一行键都是 2，都算系统占着、让给系统——只开着显示桌面也让（不让的话张开收启动台会连带显示桌面，
  显示桌面时捏合还原窗口会连带捏出启动台）。「App」那一行写的 `showSpotlightGestureEnabled` 在 27 的程序坞和共享缓存里找不到读它的地方，不拿它判断。
  设置页每次出现、要被捏合打开时读一次，**不轮询、不写系统设置、不重启 Dock**；设置页只在读到的值变了时重起监听（G8）。
  系统的应用程序捏合还开着时，识别到了也不打开。**26 没有独立的「应用程序」设置行**，设置页显示命令并给「复制命令」：
  `defaults write com.apple.dock showSpotlightGestureEnabled -bool false; killall Dock`，由用户自行在终端执行（`Launchpad.copyPinchCommand`：写剪贴板、岛上说「已复制命令」，设置页和岛上的按钮都走它；**不替用户执行**）；说明会重启程序坞、「显示桌面」不受影响，不引导关闭它。
  其他版本仍给「打开触控板设置」，引导把「App」和「显示桌面」两行都关掉（27 的行名；英文是 “Apps” / “Show Desktop”）。**第一次让给系统时刘海岛说一次**（第四轮体检 U5，`Prefs.launchpadPinchYieldTold`，不注册默认值）：
  不当场说（系统的应用程序视图正盖着），下次打开启动台再说；26 带「复制命令」，其他版本带「打开触控板设置」。
  那次岛上已有读不出来的提示或第一次导入时就再等一次（在 `autoImportIfNeeded` 前判断）；系统的应用程序捏合已经关掉就不说（`Launchpad.pinchHint`）。

## 7. 触发角（第 3 批）
- 触发后要等真的离开才重新武装（`CornerArm`）；启动台开着时全屏面板盖住了角，那时的离开收不到也不算——**收起时鼠标已经不在角里就当离开过**
  （`LaunchpadCorner.launchpadDidClose`，总控在 `close` 里调；2026-10-18 真机反馈「第一次打开后第二次马上推进角里不开、第三次才开」），
  还在角里（按 Esc 收起、鼠标没动）就照旧等真离开（G7）。
- 选中的角每屏放一个 4 × 4 pt 的 `NSPanel` 实例（照便签边缘药丸，不子类化；`LaunchpadCorner.makeSensorPanel`）：层级 `.statusBar`
  （顶上两角不被菜单栏盖住）、**真画一层 1% 的底色**（`backgroundColor = NSColor(white: 0, alpha: 0.01)`，窗口 alpha 留 1——整块透明的
  窗口会被系统点穿，追踪区收不到进出，G6）、`ignoresMouseEvents = false`、`sharingType = .none`（截图 / 录屏里不收）、
  `[.canJoinAllSpaces, .fullScreenAuxiliary]`；用追踪区感应进入，停够 0.15 s 打开（`LaunchpadCorner.dwell`；2026-12-10 用户嫌 0.3 s 不灵敏改的，再短甩指针去点角边上的菜单时容易误开）；**不挂全局鼠标监听、不轮询**。
  代价：那 4 × 4 pt 里的点击被它吃掉（左上角是苹果菜单的最边上），所以只做这么小。
- 触发一次后，要等鼠标**真的离开**角（启动台没开着时的离开；开着时全屏面板盖住了角，离开 / 进来都不算）才重新武装；`apply` 不复位
  武装状态（G7）。
- 和系统的触发角撞了（`com.apple.dock` 的 `wvous-*-corner` 大于 1；0 和 1 都是没设，选「—」写的是 1）：这个角上启动台不装感应窗口、
  设置页提示一句（免得两个一起出来）。

## 8. 旧库导入（第 3 批）
- 路径 `/private$(getconf DARWIN_USER_DIR)com.apple.dock.launchpad/db/db`（`confstr(_CS_DARWIN_USER_DIR, …)` 取）。
  **先把 `db` / `db-shm` / `db-wal`（有的话）拷进临时目录，用 `file:<拷贝>?mode=ro` 只读打开拷贝**（直接只读打开原件会失败；
  **不能加 `immutable=1`**：SQLite 会跳过 -wal，读到的是旧排法，F8），
  读完删拷贝；用 `Storage/Database.swift` 现成的封装，**不直接碰 sqlite3 C API**。
- 自动导入只在「还没存过布局」时做一次（存过布局的判定见 §1：持久域里那个键非空）；设置里的「从系统启动台导入」随时可做。导入、恢复默认都不先问（2026-12-30，岛上和设置里能撤销一次）；排出来和现在一样时什么都不换、**撤销点也不动**——连点两次，原来的排法才换得回来。
  导入前把现在的布局留一份，可在设置里撤销一次（那一份存在偏好 `launchpadUndoLayout` 里；设置页的「撤销上一次导入或恢复默认」按钮（第四轮体检 U13⑦ 改的名；改行列数挤过的也能撤，E12）看着这个偏好（`@AppStorage`）变可用 / 不可用，能不能撤仍问 `canUndoLayout`——闭包不可观察，导入、恢复、岛上撤销之后按钮要立刻跟着变，第四轮体检 E19）。库里有的本机没装 → 跳过；本机有的库里没有 → 按 §1 追加到最后。
- 单测自己按 `items` / `apps` / `groups` 三张表造小库，**不拿用户的库进测试**。

## 9. 测试口径
- 布局纯函数、默认排法、旧库导入、识别器、搜索（中文 / 拼音 / 首字母）、键盘导航（到页边翻页）、删 App 的判断、
  系统手势开关的读法（注入的 UserDefaults）、面板在屏外建出来不当 key、点空白收起的判定，全部单测。
- 随机操作测试：`TEST_RUNNER_KITTY_LAUNCHPAD_FUZZ=<步数>`（种子 `TEST_RUNNER_KITTY_LAUNCHPAD_FUZZ_SEED`；测试进程里读 `KITTY_…`），
  每步查 §1 的不变式，挪动还查「源页和目标页之间的那几页不变」（页边界）；过 model 的那一层走合成那一支（`armCombineForTesting`）。
- 真的 SwiftUI 手势：屏外 `NSWindow` + `NSHostingView`（宿主 `acceptsFirstMouse`），**进程内** `window.sendEvent(NSEvent.mouseEvent(…))`
  ——不发系统事件、不 makeKey、不动用户的鼠标（`LaunchpadRecheckTests.realGestureClickOpensAndDragReorders`，G29）。
  这类测试不验计时的，模型用 `LaunchpadDragTiming.patient`（按住进抖动 `hold`、合成、翻页都等一分钟）、事件之后按轮数等到状态成立再断言：
  全量单测满载时两次事件之间可能隔一秒多，1 s 的按住、0.4 s 的合成会抢在松手前面（第四轮体检第 5 批追加）。
- 单测不许替真代码喂答案：取名、合成这些用生产的那个函数（G12：注入了自己写的闭包，真代码没改也绿）；格子 id 用 `LaunchpadTile.id`
  （G18：拿 `"b"` 当 id，`locate` 找不到、原样返回，怎么都过）。
- **排版 / 布局的矩形对 ≠ 画出来对**：画进位图看颜色的单测（`cacheDisplay`，屏外）要覆盖「不在第一页 / 不在第一行 / 不在左上角」。
- 右键菜单、程序坞那一条的判定在 `LaunchpadMenuTests`；真的弹菜单、真拖进程序坞、真按 F4 只在 HANDTEST。
- 单测里不 `makeKey`、不启动 App、不合成鼠标键盘；截图自检只跑 `SnapshotProbeTests.launchpad()`。
