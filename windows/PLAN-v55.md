# Kitty Tools Windows 版：第五十五版方案（窗口布局、窗口切换器、启动器搜开着的窗口）

2026-12-23。`PLAN-v47.md` 的「windows」块：mac 更新日志 0.12.0 第 1 2 条（窗口布局）、第 7 8 15 条（窗口切换器）、第 16 条（启动器搜开着的窗口）。
两样都做成**默认不添加的插件**，新代码各放一个文件夹（`WindowLayout/`、`WindowSwitcher/`），用户看完说不要时整个删掉（怎么删在 R312）。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-windows`（从 `claude/win-v47` `d20f762e` 切），规格两个提交（`f668a483` `c0729e70`），代码十个：
`2c82e9f2` 窗口布局的公式、动作表、单测，`841b884d` 窗口布局插件整段，`fa2213d3` 切换器的排法、规则、按键判断、单测，`6bc5069c` 列开着的窗口和切过去，`049e4ba6` 切换器的钩子、活缩略图、面板、流程，
`f9fad69a` 设置页、示意图、同步、自检画面，`4a80ae91` 启动器搜窗口，`89c94973` 英文，`e476f2cc` 设置页就地录快捷键、两个插件标「新」，`6c4482c7` 示例便签里写的键照实际生效的。
独立复查以后又改了七个：`374a4dac` 点过浮动面板不丢整个程序、管理员窗口在前台也能挑，`1680c7ae` 方向键写成箭头、两句提醒画进框里、读屏认讲述人，`5971c10e` 窗口布局的提醒、让键、还原和恢复默认，
`ee6d96c3` 切换器的滚轮、淡入淡出、换肤和收起，`cd6a592e` 插件页一行念全说明、截图自检补两张，`44e45936` `7d267343` 快捷键页跟着让键换字的那一段挪进窗口布局的文件；本页是最后一个。
没有 .NET，能查的另写小脚本查过：两套排法的单测期望值用 Python 照公式算过一遍；clip 块那套静态检查（同名变量、缺 `using`、参数个数、成员在不在）；锚点各挂一次；英文没有漏翻、没有重复的键。
搜索、按键、钩子判断的期望值是人照 mac 推的。类型转换、可空、XAML 运行时的问题这样查不出来，**照旧先编译**。REVIEW 号 R305–R312，手测 3890–3949。

- **对照的 mac**：窗口布局 `2acf3a92` → `97bc73f8`；切换器 `e715931a` → `00b8680a` → `b8007e8b` → `fe4fd3ea` → `f78ace2d` → `89078175` → `39bedacc`；启动器 `4de580a6`。现在的样子以 `f50c5fbe`（0.12.0）为准。
  逐条的数、文案、期望值抄在 `reference/mac-0.12/h-windows.md`（下面简称「规格」，H1–H23）。
- **对照的 Windows**：`claude/win-v47`（0.6.0 + 共用底子）。路径相对 `windows/`。

## 1. 逐条对照

| # | mac（提交） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| W1 | **窗口布局**（`2acf3a92`，日志 1）：插件，十九个动作——左右上下半屏、四个角、三分之一、三分之二、最大化、几乎最大化、居中、还原、移到上一块 / 下一块屏；添加就带一套快捷键 | 没有 | **照做**。公式、动作表、图标、还原的记账搬到 `KittyTools.Core`（单测期望值照 mac），摆窗口用 `SetWindowPos` / `SetWindowPlacement`，按看得见的框摆（系统在窗口四周留了看不见的边） | 大 | R305 |
| W2 | **没添加的插件不挡别处录键**、添加时默认键让给别处设了的（`97bc73f8`，日志 2） | 没添加的插件的默认键也算撞键 | **照做**，管所有插件（`HotKeyConflicts.Counts` `HotKeyConflicts.DefaultYields`、`SettingsDefaults.EffectiveBinding`） | 小 | R306 |
| W3 | **旁白开着时让键**：修饰键恰好是 ⌃⌥ 的十六个不注册（`97bc73f8`，日志 2） | — | **换成**让给放大镜（它的导航就是 Ctrl+Alt）和 AltGr 打得出字的键盘布局 | 中 | R306 |
| W4 | **别的摆窗口工具也在跑**时设置页、介绍页说一声（`97bc73f8`，日志 2） | — | **照做**，名单换成 Windows 上的（AquaSnap、DisplayFusion 等十来个；PowerToys 的 FancyZones 的键都带 Win、撞不上，不算），界面上不写名字 | 小 | R306 |
| W5 | **窗口切换器**（`e715931a`，日志 7）：按住 ⌥ 连按 Tab 一次看所有窗口的缩略图，松开切过去；⌥\` 只看当前 App | 没有 | **照做**，单独一个插件「窗口切换器」（mac 归程序坞预览，Windows 没有程序坞）；默认键 Alt+\`、Ctrl+Alt+\`；缩略图用系统的活缩略图（`DwmRegisterThumbnail`），每张一直是活的 | 大 | R307 R308 |
| W6 | **换掉系统的 ⌘Tab**（`00b8680a`，日志 8），默认关 | — | **换成**「换掉系统的 Alt+Tab」，默认关：低级键盘钩子，照 `Shell/WinVHook.cs` 的写法 | 中 | R309 |
| W7 | **大小、选屏、保持开着、筛选，Q H F 1–9**（`b8007e8b`，日志 15） | — | **照做**；Q = 关掉那个程序的全部窗口，H = 全部最小化 / 还原，F = 切过去并最大化 / 还原（Windows 没有「退出程序」「隐藏程序」和统一的全屏） | 中 | R308 R310 |
| W8 | **三种样式、同一个 App 合成一格**（`fe4fd3ea`，日志 15） | — | **照做**：排法公式和期望值都照 mac | 中 | R308 |
| W9 | **预览所选窗口、打字搜索、缩略图实时刷新**（`f78ace2d`，日志 15） | — | **照做**；实时刷新不用做（活缩略图本来就是活的） | 中 | R308 |
| W10 | **不再一道白光**（`89078175`）、**自己的窗口也列**（`39bedacc`） | — | **照做**：整块一起淡入；设置、全部便签这些普通窗口列，浮层不列 | 小 | R307 R308 |
| W11 | 设置：窗口布局一页；「切换窗口」一组 + 子页「外观与窗口」 | — | **照做**：两页 + 一个子页，13 + 1 行登记进搜索，十样跟 Mac 同步 | 中 | R310 |
| W12 | **启动器搜开着的窗口**（`4de580a6`，日志 16） | — | **照做**，跟着窗口切换器插件走（mac 跟着有切换器的那个插件） | 中 | R311 |
| W13 | 两样都标「新」（`WhatsNew.Entry(plugin:)`） | 「新」不认插件 | **补上**插件条目：没添加时标在托盘、侧栏「插件」、插件页那一行，添加的那一刻各处一起没 | 小 | R310 |

**不跟 / 做不到的**（§6 写进 MAC-DIFF）：
- 触控板手势那个入口（用户定过不跟）；切换器「更多」三项（缩略图下写不写标题、角标、出现前等多久：mac 自己删了界面，效果 = 默认值）；两样的演示舞台（mac 2026-12-21 全删）。
- 「没有窗口的 App」那一行和那一格：Windows 上没有窗口的程序就是后台进程或托盘图标，列不出、也没法「打开它」。
- 「已隐藏」状态：Windows 没有隐藏程序这回事。
- 「辅助功能」「屏幕录制」两项授权的各种样子：Windows 不要授权。换成一条——以管理员身份运行的窗口摆不动，说一声。
- 输密码时让出来的替身键：Windows 没有安全输入。录制框里按 ⌘Tab 的那句提示：Alt+Tab 系统先拿走，录制框本来就收不到。
- `AXEnhancedUserInterface` 先关再开、宽高不到 100 点的不列、读一个 App 超过 0.25 秒就跳过它 30 秒：都是 mac 辅助功能接口的事，Windows 上列一遍窗口不用问别的程序。
- 面板换大小时的滑动：窗口逐帧改大小会抖，当场到位。

## 2. 替用户定的

**要用户看一眼的是第 1 2 13 14 条**（默认键），别的照这样做就行。

窗口布局：
1. **默认键是 Ctrl+Alt 一套**，和 mac 的 ⌃⌥ 一一对应：← → ↑ ↓ 半屏，U I J K 四个角，D F G 三分之一，E T 三分之二，Enter 最大化，C 居中，Backspace 还原；换屏是 Ctrl+Alt+**Shift**+← →（mac 多按 ⌘；Win 键录制框不收，系统留着），
   「几乎最大化」不设（同 mac）。和自家别的默认键不撞（那些都是单独一个 Alt）。
2. **会和别的程序撞的**：全局键先归注册得早的那个。网易云音乐、QQ 音乐的全局键正是 Ctrl+Alt+方向键，老的 Intel 显卡驱动用它转屏幕——被占着的那一行写「被占用」；VS Code（Ctrl+Alt+↑↓）、JetBrains（Ctrl+Alt+← →）、
   Word（Ctrl+Alt+C / E / T / F / D / Enter）里的同一个键会被我们拿走。插件默认不添加，添加的人就是要这一套，撞了在快捷键页换。
3. **「最大化」就是系统的最大化**（标题栏的钮跟着变、能拖下来还原），没有最大化钮的窗口铺满工作区。mac 只有铺满。
4. **不许改大小的窗口只挪位置**，不硬改它的大小（PowerToys 的 FancyZones 也这样）；有最小尺寸、摆不进去的，贴着该贴的那条边（同 mac）。
5. **全屏的不摆**，响一声；已经最大化的按「居中」什么都不做。摆不了的一律只响一声，只有管理员窗口多一条提示「摆不了这扇窗口」「它是以管理员身份运行的，Kitty Tools 挪不动它」。
6. **自己的普通窗口也能摆**（设置、全部便签；mac 前台是本 App 时响一声）。前台是桌面、任务栏、我们的浮层时，摆最后用过的那扇外部窗口——启动器、托盘菜单里点的就靠它。
7. **两块屏缩放不同**时按各自的缩放换算，挪过去看着一样大（mac 各屏同一种点，不用换）。「还原」时原来那块屏拔掉了：在现在这块屏上照原来的大小居中。
8. **让键**：只有修饰键恰好是 Ctrl+Alt 的十六个让。放大镜开着全让（照 mac 让给旁白）；装着的键盘布局里（不只看正在用的那个：全局键不跟着切换），AltGr（系统当成 Ctrl+Alt）加这个键打得出字的让给打字，比如德文键盘的 E（€）。换成别的修饰键的不让。
   放大镜没有「开了 / 关了」的通知：前台一换、打开设置页时看一眼。
   **讲述人、NVDA 开着时先不让**（mac 让给旁白）：它们也用 Ctrl+Alt+方向键在表格里挪格子，讲述人的 Ctrl+Alt+Shift+方向键念行、念列；但它们靠低级钩子收键，排在系统的全局快捷键前面，多半先拿到，
   那样的话让出去，用读屏的人反而没了这套键。谁先拿到看代码定不了，要上机看（手测 3905 最后一段）；窗口真被摆走了再让，改法在 R306 ⑤。

两个插件：
9. **没添加的插件还带着默认键的，不挡别处录同一个组合**；添加的时候，它的默认键让给别处已经设了的（那一行当没设）。同 mac，而且管所有插件，便签的 Alt+N 也一样。
10. **添加状态不同步**（同 mac）：一添加就占一整套键。设置同步。
11. 插件页都归「桌面」组；窗口切换器排在状态屏后面，窗口布局排在最后（同 mac 的先后）。
12. **主界面、托盘、启动器里不列「切换窗口」两项**（同 mac）：要按住修饰键连按的东西，点开没有可松的键。鼠标按键能选它，那样打开的面板一直开着，Enter 或点一张才切。

窗口切换器：
13. **默认键 Alt+\`（所有窗口）、Ctrl+Alt+\`（只看当前程序）**。mac 的 ⌥Tab 在 Windows 上就是系统的 Alt+Tab，注册不到；Win 开头的录制框不收；Ctrl+Tab 是各程序自己换标签的；Ctrl+Alt+Tab 是系统的「停着不走」那种。
    \` 紧挨着 Tab，一只手按得住。代价：微软日文输入法在美式键盘上用 Alt+\` 开关输入法；\` 按美式键盘（中文键盘就是它）的位置认，日文、德文、英式键盘上这个键码是别的键——那里录一个顺手的就好。
14. **「换掉系统的 Alt+Tab」默认关**，只在 Windows 电脑之间同步（mac 那个换的是 ⌘Tab）。开着时 Alt+Tab、Alt+Shift+Tab 打开这个切换器；Ctrl+Alt+Tab 照旧是系统的。
    前台是管理员窗口、正在玩全屏游戏、快捷键被停用的程序在前台时，Alt+Tab 还是系统的。
15. **W 是请那扇窗口关**（没存的它自己会问）：请得动就从面板上拿掉，请不动（管理员窗口）响一声；**Q 关掉那个程序的全部窗口**，资源管理器响一声（桌面和任务栏也是它，同 mac 的访达）；
    **H 把它露着的都最小化，再按一下还原**；**F 切过去并最大化，已经最大化的还原**。W M Q H 做完 0.4 秒内要是被别的窗口抢走前台，键盘拿回来接着挑。
16. **列的和系统的 Alt+Tab 一样**（一扇主窗口一张，弹着对话框时列的是对话框；工具窗、藏着的商店应用外壳、我们的浮层不列，点过程序自己的浮动面板以后列的还是主窗口）。同一个程序按 exe 认，商店应用按它的应用编号认。
17. **最近用过的先后是自己记的**：插件添加着时听前台变化，记 256 扇。刚添加、刚开机时还没记过，先按窗口的上下层。记过的窗口最小化了也按真正用过的先后排（mac 上最小化的只能按它那个 App 的先后）。
18. **按着 Shift 打开从最后一张开始**（同系统的 Alt+Shift+Tab）。开着时按另一种范围的键：原地换一批（mac 是收起再开，看到的一样），那边一扇都没有就响一声、收起；合成一格时按「只看当前程序」那个键 = 在那个程序的窗口里挑。
19. **「合成一格」的说明写「按 ↓ 在它的窗口里挑」**：mac 写「\` 或 ↓」，Windows 上 \` 就是打开它的键。
20. 两句话换成 Windows 说得通的：图标、标题两种样式的小字说样子（mac 写「不截图，不用屏幕录制授权」）；「主屏幕」写「系统设置里设成主显示器的那块」（Windows 每块屏都能有任务栏）。
21. **按着 Alt 时面板不认的键吃掉**（同 mac）；是自家别的快捷键的，先收起面板、再做它的事；和面板认的键撞上（W、数字、空格……）归面板。
22. **「不列这些程序」按 exe 文件名**，默认空；启动器里搜窗口也看它。「外观与窗口」最下面的「恢复默认」连这份名单一起清（同 mac），提示上有「撤销」。

启动器：
23. **搜窗口跟着窗口切换器插件走**：没添加就没有这一组。mac 归「有切换器的那个插件」，两边是同一句话；「不列这些程序」也只有那一处能设。
24. **先切过去、再收起启动器**（mac 反过来）：先收起的话前台会先还给原来那扇，闪一下。

其他：
25. **两个插件都标「新」**，版本写 0.7.0；同一版的几个新插件只在「插件」一处标，按 mac 的规矩算一个。
26. **日志**：`window-layout.*` `switcher.*` `windows.*`，只记做了哪个动作、成没成、几扇、多少毫秒，不记标题、程序名、路径。

## 3. 交接（REVIEW「PLAN-v55」，审查方在 Mac 上写的，没编译）

**核验顺序**：R305 → R306 → R307 → R308 → R309 → R310 → R311 → R312。每条照 `AGENTS.md`「每一批的流程」和自查清单。
**设置项**：Shared +10（137 → 147）、C 组 +2（26 → 28）；两个插件添没添加不同步。**没有迁移**（`Settings.Version`、库都没动），没有新依赖，没往 `NativeMethods.txt` 加名字（新的系统接口是各文件自己的 `[LibraryImport]` / `[DllImport]`），临时热键号 951–957 一个没用上。
**日志**（全都不带标题、程序名、路径）：`window-layout.start / stop / perform <动作> <结果> / yields / failed`；`switcher.start / stop / open count= listed= ms= / focus-missed / hook-on / hook-off / hook-failed / thumbnail-* / layer-* / badge-failed`；`windows.list-failed`；`screen-reader.tool-unreadable`。

### R305（W1）窗口布局：公式和摆窗口
- 改了什么：新文件 `KittyTools.Core/WindowPlacement.cs`（公式、`WindowRestores` 还原的记账）、`KittyTools.Core/WindowLayoutActions.cs`（十九个动作和默认键）、`KittyTools.Core/WindowLayoutGlyphs.cs`（图标）、`WindowLayout/WindowLayoutHost.cs`（摆前台那扇）、
  `Resources/rectangle-LICENSE.txt`（公式改写自 Rectangle，MIT，和 mac 同一份）；`Shell/Feature.cs`、`Core/PluginCatalog.cs`、`Shell/ShellRuntime.cs`（起停、`OnHotKey`）、`Core/ActionSections.cs`、`Core/HomeLayout.cs`、`Core/TrayMenuLayout.cs`、`Launcher/LauncherActions.cs`、`Settings/ShortcutsSheet.cs`、`Settings/SettingsWindow.cs`（页名、颜色、关于页致谢）、`KittyTools.csproj`。
- 先核对：
  ① 坐标：公式里 y 往上（照搬 mac），`WindowPlacement.Flipped` 和屏幕坐标互换；副屏在主屏上面、左边时 y、x 是负的，左右上下别摆反；
  ② **看得见的框**：`WindowLayoutHost.Margins` 用 DWM 的扩展边框减去系统留在窗口四周的看不见的边，两扇左右半屏之间不该有缝、也不该压住任务栏；
  ③ 整段在 `Task.Run` 里做，一次一扇（`Gate`，等不到 1 秒就响一声）；卡住的程序靠 `IsHungAppWindow` 先挡掉；
  ④ 两块屏缩放不同时，过去以后程序会按那边的缩放自己改大小，所以一律摆两遍，看结果对不对；
  ⑤ 最大化走 `SetWindowPlacement`，坐标是相对工作区的（`WindowLayoutHost.WorkOffset`），任务栏在左边 / 上边时最容易错。
- 要你们做：编译、单测 `WindowPlacementTests`（前 14 个是公式、动作表、别处认不认得、图标）；手测 3890–3904、3908。

### R306（W2 W3 W4）键让给谁
- 改了什么：`Core/HotKeyConflicts.cs`（`HotKeyChord`、`Counts`、`DefaultYields`）、`App/HotKeyDefaults.cs`（`SettingsDefaults.EffectiveBinding`：注册、显示都用它，存、比、同步照旧用 `BindingFor`）、`Shell/HotKeys.cs`（让路的不注册、原因写在那一行下面，`Reregister`）、
  `WindowLayoutHost` 后半（放大镜、AltGr、别的工具）、`Notes/NotesHost.cs`（示例便签里写的那个键）、`Settings/SettingsWindow.cs`（`GlobalOwners`）、`SettingsWindow.WindowLayout.cs`（`FollowYields`：快捷键页开着时放大镜开了、关了，让路的那几行就地换下面的话，不重建整页）、`SettingsWindow.Plugins.cs`（介绍页那句橙字）；
  `Core/HotKeyRules.cs` 的 `Display`（界面上方向键写成 ← ↑ → ↓；存的、导出的、同步的还是 `Format` 的 Left / Up）、`Shell/ScreenReader.cs`（`ToolRunning`：讲述人、放大镜开着没有，顺带修好只开讲述人时不念选中的那一行）。
- 先核对：
  ① **这条管所有插件**：没添加便签时，别处能录 Alt+N 了；录完再添加便签，「快速记一条」那一行是没设的样子，不是两边抢；
  ② 放大镜的注册表项 `HKCU\Software\Microsoft\ScreenMagnifier` 的 `RunningState`，在 Windows 10 / 11 上开着是 1、关了是 0（**我没在真机上看过**；不是的话只改 `ScreenReader.ToolRunning` 一处，只看进程在不在也行）；讲述人看的是 `HKCU\Software\Microsoft\Narrator\NoRoam` 的同名一项（Chromium 也这么认）；
  ③ `ToUnicodeEx` 带了「不改死键状态」那一位，添加这个插件以后正打着的死键（德文 ´、法文 ^）不该被吃掉；
  ④ 下面几处看的还是存着的键，没换成 `EffectiveBinding`，是有意的：同步、导出；「全部恢复默认」；引导里试按的那几个键（那时还没人改过键）；粘贴队列认「粘贴下一条」的那一处（它没有默认键，让不出去）；
  ⑤ **读屏开着要不要也让**：看手测 3905 最后一段。窗口没被摆走 → 代码不动，把 §2 第 8 条的「要上机看」改成看过的结果。被摆走了 → `WindowLayoutHost.YieldReason` 加一支：`ScreenReader.IsOn`、键是 ← → ↑ ↓、修饰键恰好是 Ctrl+Alt 或 Ctrl+Alt+Shift 时返回
     「读屏开着，这个键让给它（它在表格里也用这组键）；关掉读屏就回来」。这一支放在开头 `YieldsCtrlAlt` 那个判断**前面**（它只认恰好 Ctrl+Alt，带 Shift 的会先被挡掉）；`RefreshYields` 多记一个读屏开没开，变了就重新注册；
     快捷键页就地换字的 `FollowYields` 也只看恰好 Ctrl+Alt 的，跟着放宽；窗口布局设置页那行次要字（`Look`）、`L10nTable.WindowTools.cs` 的英文、手测 3905、单测 `WindowPlacementTests` 各补一句。
- 要你们做：单测 `WindowPlacementTests.OtherWindowManagers` `AbsentPluginDefaultsDoNotBlockRecording` `DefaultKeysYieldToKeysSetElsewhere`；手测 3905–3907、3909。

### R307（W5 W10）列开着的窗口、切过去
- 改了什么：新文件 `Shell/OpenWindows.cs`（列、认程序、记先后、切过去、关、最小化、还原、最大化）；`Clipboard/ClipIcons.cs`（`WindowIcon`：直接按要的大小从 exe 里取，图标样式要 96）；`Shell/WindowReveal.cs`（`SetCloaked` 放开给切换器用）。
- 先核对：
  ① 列出来的和系统的 Alt+Tab 对一遍：多了哪扇、少了哪扇（商店应用、挂起的商店应用、带所有者的对话框、点过浮动面板的程序、别的虚拟桌面上的）；
  ② 列一遍多久（日志 `switcher.open … ms=`），几十扇窗口时不该超过 30 毫秒；
  ③ `OpenWindows.Focus` 切得过去：最小化的先还原，别的桌面上的系统跟着换桌面，管理员窗口（最小化着的、露着的各一次）；`switcher.focus-missed` 平常不该出现；
  ④ 商店应用认的是它自己，不是外壳 `ApplicationFrameHost.exe`；名字、图标取自开始菜单那份目录（`AppCatalog`）；
  ⑤ 前台变化是用现成的 `HotKeyBlocker.ForegroundChanged` 听的，没有另装钩子；插件移除就不听了。
- 要你们做：编译；手测 3911–3913、3918–3922。

### R308（W5 W7 W8 W9 W10）切换器的面板
- 改了什么：新文件 `Core/SwitcherOptions.cs`、`Core/SwitcherLayout.cs`（三种样式怎么排）、`Core/SwitcherRules.cs`（先后、一开始选哪张、筛选、搜索、按键认什么）、`WindowSwitcher/WindowSwitcherHost.cs`（流程）、`WindowSwitcher/WindowSwitcherPanel.cs`（面板）、
  `WindowSwitcher/LiveThumbnail.cs`（一扇活缩略图 = 一扇分层小窗）、`WindowSwitcher/SwitcherLayer.cs`（盖在缩略图上面的角标和三颗钮）；`Shell/HotKeys.cs` 的 `Later` + `Shell/TrayMenu.cs` `CloseThen`（托盘菜单收了再做的那一下，做的时候还算是按快捷键来的，松开照样切）。
- 为什么是一堆小窗：系统的活缩略图画在它那扇窗口的**最上面**，同一扇窗口里的 XAML 角标、按钮会被它盖住。所以每张缩略图、每个角标、那三颗钮各是一扇点得穿的分层窗口，盖在面板上；点、悬停都落在面板自己的透明按钮上。
- 先核对（**这一条最多没见过真机的地方**）：
  ① 分层小窗里的活缩略图出得来、圆角对（Windows 11 的小圆角是系统裁的，Windows 10 是直角）；
  ② 鼠标穿得过缩略图，点得到卡片，也点得到悬停出来的三颗钮；系统的提示气泡会不会被缩略图盖住；
  ③ 面板、缩略图、角标是一起淡入的（面板用合成器，小窗逐帧调透明度），不该一先一后；收起时也一起没。悬停的三颗钮自己淡入、淡出（`SwitcherLayer.Fade`：拿画好的那张换个透明度再交一次），从一张挪到另一张不闪；
  ④ W 关掉一张以后重排：卡片当场挪、缩略图跟着挪，差不差一帧；
  ⑤ 裁边（`OpenWindows.Insets`）：缩略图四周不该露出窗口那圈看不见的边；不管缩放的老程序在 150% 屏上裁得对不对；
  ⑥ 最小化的窗口：系统给得出最后一帧就显示它，给的是一条标题栏（小于 200 × 50）就换成图标；
  ⑦ 高 22 的搜索框里字切不切；
  ⑧ 关掉一扇、它弹出「要不要保存」时，面板还在不在、键盘在谁手里；
  ⑨ 收着的面板空闲回收时整块放掉（`WindowSwitcherHost.DropPanel` 挂在 `IdleReclaimer`），放掉以后第一次打开慢多少。
- 要你们做：单测 `WindowSwitcherTests`；`KITTY_SNAPSHOT_ONLY=windowswitcher` 出 12 张图（活缩略图拍不到，图上是图标位）；手测 3911–3926、3932–3934。

### R309（W6）换掉系统的 Alt+Tab，按住时的键盘
- 改了什么：新文件 `Core/SwitcherKeyGate.cs`（一个键放过去还是吞掉，纯的）、`WindowSwitcher/SwitcherHook.cs`（低级键盘钩子，照 `WinVHook`：单独一条线程，回调里只判断、发一个消息就回）；`Shell/HotKeys.cs`（`SyncListeners` 里起停）、`Shell/ShellRuntime.cs`（醒来、解锁换新钩子）。
- **钩子只在两种时候装着**：开关「换掉系统的 Alt+Tab」开着；或者面板开着、打开它的修饰键还按着（不要了再留 1 秒，连着按不反复装拆）。别的时候一个钩子都没有。
- 先核对：
  ① 关掉开关、移除插件、退出、在任务管理器里结束自己：下一下 Alt+Tab 就是系统的（进程一没，系统自己把钩子收走）；
  ② 松开 Alt 时原来的程序不亮菜单栏、不弹开始菜单（吞掉 Tab 之后敲了一下没分配的键 0xE8）；
  ③ 带钩子的输入法（微信输入法、搜狗）抢在前面时：Alt 一按下、前台一换都会换一个新钩子排到最前面，还换不掉的把日志发过来；
  ④ 全屏游戏：第一下 Alt+Tab 被吞、不开面板，钩子当场摘掉，第二下就是系统的；
  ⑤ 回调里只判断一下、往界面线程投一声就回，不等任何东西；打字时量一下 CPU；
  ⑥ 管理员窗口在前台时按 Alt+\`：系统一律说「没按着」，先当还按着（`WindowSwitcherHost._blind`），面板露出来、前台换成我们以后再看。**那时读不读得到 Alt 要上机看**：读不到的话还是当场切走（和没改之前一样）。
- 要你们做：单测里 `ReplacesAltTabOnly` `CapturesEverythingWhileHolding` `KeysInsideThePanel` `SearchKeysStayWithTheBox` `HoldingFollowsTheShortcut` `DigitsPickDirectly`；手测 3927–3931（3928 的第二行是⑥）。

### R310（W11 W13）设置、搜索、同步、英文、「新」
- 改了什么：新文件 `Settings/SettingsWindow.WindowLayout.cs`、`Settings/SettingsWindow.WindowSwitcher.cs`、`App/Settings.WindowSwitcher.cs`（12 个设置）、`WindowSwitcher/SwitcherSketch.cs`（示意图）、`Core/L10n/L10nTable.WindowTools.cs`（56 句）、`App/UiSnapshotProbe.Windows.cs`；
  `Settings/Thumbnails.cs`（整行大卡 `fill`）、`Core/SettingsIndex.cs`（14 行）、`Core/Sync/SettingsSyncMap.cs`、`Storage/SettingsSyncFields.cs`、`Settings/SettingsWindow.Find.cs`、`Settings/SettingsWindow.Subpages.cs`、`Core/WhatsNew.cs`、`Shell/WhatsNewHost.cs`、`Settings/SettingsWindow.Plugins.cs`、`Settings/SettingsWindow.Sidebar.cs`。
- 顺带改的一处共用的：**录快捷键之后重画的是正看着的那一页**（`RebuildKeepingRecorder` 不再写死「快捷键」页；`Settings/SettingsWindow.LauncherCommands.cs`、`Settings/SettingsWindow.ShotKeys.cs` 两处调用跟着改），因为切换器这一页也有两行录制框；按下快捷键那一行亮一下，同样是哪页有那一行就亮哪页（`Settings/SettingsWindow.Motion.cs`）。
- 复查时顺手改的两处：插件页一行的读屏名把说明也接上（名字，说明，要授权，新功能；`Settings/SettingsWindow.Plugins.cs` `PluginRow`）；「资源管理器右键」那句说明照 mac 的先后，「新建文件」在前（`Shell/Feature.cs`、`Core/L10n/L10nTable.Shell.cs`）。
- 先核对：
  ① 在窗口切换器页录一个键：录完留在这一页、焦点回到那个框；快捷键页、启动器的命令别名、截图时的键照旧留在各自的页；
  ② `settings.json` 里手写一个认不出的 `SwitcherLook` 能打开、按默认；
  ③ 「外观与窗口」里换样式、大小，页头那一句跟着换；「合成一格」只在图标样式时出现，藏着时设置搜索落到「样式」；
  ④ 「an」这种很短的英文搜索会多出 1 行（`SettingsDiscoverabilityTests` 有个上限），超了把上限加上去就行；
  ⑤ 「新」：`KITTY_FAKE_VERSION=0.7.0` + `KITTY_WHATS_NEW_LAST=0.6.0`（测试档认）。
- 要你们做：单测（`SettingsSyncTests` 147 / 28、`SettingsIndexTests`、`SettingsDiscoverabilityTests`、`L10nTests`、`WhatsNewTests.PluginEntriesShowUntilAdded`、导出导入的 `ArchiveInteropTests`）；`KITTY_SNAPSHOT_ONLY=settings-v55` 出五页、深浅各一张（没添加时的介绍页、两句提醒都亮着的窗口布局页、平常的窗口布局页、窗口切换器、外观与窗口），日志里应有 `ui-snapshots v55 switcher-hook=False`、不该有 `window-layout.yields`；手测 3935–3941。

### R311（W12）启动器搜开着的窗口
- 改了什么：新文件 `Launcher/LauncherModel.Windows.cs`；`LauncherModel.cs`（插进去六处，每处一两行）、`Core/LauncherItem.cs`（`LauncherKind.Window`，不记使用）、`Core/PanelFooterText.cs`、`Shell/Ui/KindTile.cs`、`LauncherPanel.xaml.cs`（图标）；排法、副标题在 `SwitcherRules`。
- 先核对：
  ① 列窗口在界面线程上、低优先级排一次，打第二个字那一下不该顿（几十扇窗口时看一眼）；列完重搜时手动挪过的选中不跑；
  ② Enter 之后原来那扇不闪、启动器收干净；
  ③ 同一次呼出不重列，再呼出重列（单测盖不到，看手测）。
- 要你们做：单测 `LauncherSubtitleCarriesTheState` `LauncherPlacesWindows`；手测 3942–3949。

### R312 合并时要接的，和怎么整个删
- 下面「并的时候」那几条照做。**「鼠标按键」选「切换窗口」不用另接**：input 块的菜单列的就是快捷键页那几节，两个「切换窗口」和十九个窗口布局动作自己出现，做的时候走 `ShellRuntime.RunAction`；没有要松开的键，面板一直开着。合完照手测 3934 试。
- **用户说不要时整个删**：删这些新文件——`WindowLayout/`、`WindowSwitcher/`、`Shell/OpenWindows.cs`、`Launcher/LauncherModel.Windows.cs`、`Settings/SettingsWindow.WindowLayout.cs`、`Settings/SettingsWindow.WindowSwitcher.cs`、`App/Settings.WindowSwitcher.cs`、`App/UiSnapshotProbe.Windows.cs`、
  `Core/WindowPlacement.cs`、`Core/WindowLayoutActions.cs`、`Core/WindowLayoutGlyphs.cs`、`Core/Switcher*.cs`、`Core/L10n/L10nTable.WindowTools.cs`、两份单测、`Resources/rectangle-LICENSE.txt`；再在别的文件里搜 `PLAN-v55`、`WindowLayout`、`WindowSwitcher`、`windowLayout`、`windowSwitcher`、`SwitcherRules`、`SwitcherHook`，把那几行去掉。
  留着也有用的三样别跟着删：`HotKeyConflicts.Counts` / `DefaultYields` + `EffectiveBinding`（便签的 Alt+N 也靠它）、`RebuildKeepingRecorder` 重画正看着的那页、「新」的插件条目。只要一样时：窗口布局和切换器互不依赖，各删各的（`HotKeyChord` 在 `HotKeyConflicts.cs`，两边都用）。
- 顺手发现、不归这一块的：Ctrl+K 动作表第一行，「剪贴板」「翻译历史」「菜单项」「保持唤醒」「提醒」这几种结果的图标会画成一长串字符（那里用的是字体图标，给它的是路径数据，`Clipboard/ClipPalette.cs` 画条目那里；到今天别的块也没改）。

### 并的时候（主会话）

2026-12-23 13 点拿各块当时的分支头试并过（`git merge-tree`，没真并；clip `acdbbf1e`、calm `3d5702e4`、camera `780b9b8a`、input `007224cf`、island `d2b62adf`、launch `d0139db5`、log `266a27cd`、settings `f1305520`、shot `22a7f0c1`、upload `eea831ee`、底子 `64421181`），后来又动过的再看一眼。底子、log 没有冲突。
另用脚本查了「文本合得上、编不过」的，下面标了**编不过**：calm 一处（两份都留会重名）、input 一处（它调的函数，我这边去掉了一个参数）、settings 两处（我用的东西，它那边删了）。

**条数**：Shared 137 + clip 1 + calm 2 + shot 3 + camera 1 + upload 1 + island 1 + input 7 + windows 10 = **163**；C 组 26 + calm 1 + windows 2 = **29**（log、launch、settings 没加）。`SettingsSyncTests.cs` 每块都改了这两个数，键名那几段都留着，数以合完跑出来的为准。

1. **clip**
   - `Core/PluginCatalog.cs`：`Keys` = `"snippets", "notes", "reminders", "statusScreen", "windowSwitcher", "finderMenu", "keepAwake", "bluetoothSnooze", "smoothScroll", "appShortcuts", "windowLayout"`；`Group` 两行都取并集；`SyncsAddition` 的注释两段接上。
   - `Shell/Feature.cs`（头注释、`IsPlugin`）、`L10nTests.cs` 的白名单：并集。
   - `SettingsDiscoverabilityTests.cs`：`snippets` 在 `record` 后面，`windowSwitcher`、`windowLayout` 在 `finderMenu` 后面。
   - 它的「速查表只列开着的功能」不用我再接：我的两组页名就是插件的键，没添加时自己不列。
   - 切换器「程序图标」样式最下面那行标题换成它建的中间截断（mac 从中间截，现在从末尾截）：`Shell/Ui/MiddleTrim.cs` 的 `Fit` 从 private 放开成 internal，`WindowSwitcher/WindowSwitcherPanel.cs` `Describe` 里那一句换成
     `_footer.Text = MiddleTrim.Fit(_footer, entry?.Label ?? string.Empty, _footer.Width);`（宽在 `Render` 里先设好了）。别用 `Attach`：它只记挂上那一刻的字，这一行的字跟着选中换。
2. **log**：`Shell/ShellRuntime.cs` 醒来那一段自己合得上，看一眼 `UpdateService.Resumed();` 和 `SwitcherHook.Refresh();` 都在。日志前缀它已经登记好了，日志窗口里两个功能的名字就是设置页名，自己出来；`ShellLog.Local` 不用补（我的设置都在同步表里）。
3. **calm**
   - `Core/HomeLayout.cs`：分组和上面的注释取它的；「不摆的」那个集合里，它写的十九个动作名换成 `.Concat(WindowLayoutActions.Ids).ToHashSet(StringComparer.Ordinal)`，`windowSwitcher`、`windowSwitcherApp` 留着。
   - `Core/TrayMenuLayout.cs`：取它的（没有写死的 `Top` 了），「不列的」里留我加的两个。`L10nTable.cs`：都留。
   - `Settings/SettingsWindow.cs` 的 `HotKeyFamily`、`FamilyForPage`：**整个取它的**，两份都留会重名、**编不过**。
   - 合得上、位置不对：介绍页「别的摆窗口工具」那一段（`NoteRow` + `LookWhenActive`，一共四行）会落到动作行后面，整段挪到 `BuildPluginIntro` 里 `foreach (var id in main)` 前面（`PLAN-v54.md` 也写了；那边说的「包一层 `SettingsUi.Row`」已经做了）。
   - 它的介绍页里筛动作行、画键帽用的是 `SettingsDefaults.BindingFor(…)`，换成 `SettingsDefaults.EffectiveBinding(…)`：默认键让给了别处时要当没设。
   - `Shell/TrayMenu.cs` `CloseThen` 里那句 `HotKeys.Later(next)` 留着，它的 `LeavesOpener` 不用改：菜单、主界面收了再做的那一下还算是按快捷键来的，切换器松开照样切。
4. **launch**
   - `L10nTable.cs`：都留。
   - `Launcher/LauncherModel.cs` 两处：脚本那一段的「别的结果」取我的（多了 `windows.Select(window => window.Item)`），再留它的 `var head = …`；最后一句把它的 `MenuSearch.Place(head, menus, tail)` 换成 `SwitcherRules.PlaceInLauncher(head, windows, menus, tail)`。合完看一眼 `var windows = …`、`case LauncherKind.Window:`、`PrepareForShow` 和 `DidHide` 里的 `ForgetWindows();` 都在。
   - 打分可以顺手改用它收 `LauncherQuery` 的那个重载（一次查询只拆一遍字）；不改也编得过。
5. **shot**：`L10nTable.cs`、`L10nTests.cs` 的白名单都留；`Settings/SettingsWindow.Find.cs` 两个分支都留。**island**：`L10nTable.cs` 都留。**camera、upload**：只有 `SettingsSyncTests.cs`。
6. **input**
   - `Shell/HotKeys.cs` 的 `SyncListeners` 两处：注释合成「连按两下的监听、Win+V 和 Alt+Tab 的钩子、鼠标按键」；末尾 `SwitcherHook.Replace(…)` 和 `MouseButtonsHost.SetPaused(_suspended);` 两段都留。`L10nTable.cs`、`App/UiSnapshotProbe.cs` 里两行调用都留。
   - `Settings/SettingsWindow.MouseButtons.cs` 的 `StoreMouseKeys`：那一句改成 `RebuildKeepingRecorder(action);`（**编不过**：我去掉了第二个参数，重画的是正看着的那一页）。
   - `Shell/MouseButtonsHost.cs` 的 `Fired`：做启动器命令那一支（`MouseTargetKind.Command`）前面加一句 `WindowSwitcherHost.Close();`，同命令的快捷键（`ShellRuntime` 里 `HotKeys.CommandPressed` 那一处）。选「切换窗口」不用另接，见上面 R312 第一条。
7. **settings**（最后并；它的 `PLAN-v53.md` §3「并的时候」写得更细）
   - `Settings/SettingsWindow.cs`：自己合得上。`BuildBody` 的 `case "hotkeys":` 里 `FollowYields();` 留着，**后面补一句 `_page.Returns.Add(FollowYields);`**：它把快捷键页切走后先放着 30 秒、回来不重建，不补的话回来以后开关放大镜，那几行下面的话不再当场换。
     别写进 `FollowYields` 里面：回来时 `Returns` 正挨个跑，往里加会抛异常。`PLAN-v53.md` 说的「`BuildHotKeys` 里听 `hotKeys.Reregistered` 的那一段」是 `5971c10e` 的样子，已经挪走了，按这里的做。
   - `Settings/Thumbnails.cs`：**整个取它的**，我加的 `fill`、`LargeHeight` 不要了；我那一页的「样式」改用它的整行大卡（不改**编不过**）：
     `Anchor("windowSwitcher.look", AddCard(Thumbnails.LargeRow(T("样式"), index => captions[index], null, LookNames(), (index, _) => SwitcherSketch.Look((SwitcherLook)index), (int)now.Look, index => …, out _)))`，
     选了以后做的事照原来那一段（存 `SwitcherLook`、`SettingsService.Save()`、`ShowMerges()`），局部函数 `Pictures` 去掉 `fill` 参数。
   - `Settings/SettingsWindow.WindowSwitcher.cs`：`BuildExcludedApps` 它去掉了（**编不过**），「不列这些程序」的标题、名单、页脚三句换成一句
     `AddAppList("windowSwitcher.excluded", T("不列这些程序"), T("比如虚拟机、远程桌面：它们的窗口不出现在切换器里。"), () => settings.SwitcherExcludedApps, "windowSwitcher", T("没有不列的程序"), T("不列"));`（页脚那句进了 ⓘ；同步换了名单以后再加、删不丢）。
     页头换成会自己跟着变的 `AddSubpageHeader("windowSwitcher", "windows", () => new SettingsSummary.RowValue(SwitcherStatus()));`，局部函数 `Retitle` 就不要了（不换也对，只是多画一遍）。
   - `Settings/SettingsWindow.Subpages.cs`：取它的（只剩字形），补一行 `("windowSwitcher", "windows") => Glyphs.WindowStack,`。合完在「外观与窗口」里改一样，看页底「恢复默认」亮不亮。
   - `Settings/ShortcutsSheet.cs`：取它的（`Family` 那个函数它去掉了，颜色按页取）。
   - `App/UiSnapshotProbe.cs`：留我的 `await ShootWindowPagesAsync(settings, dark, directory);`，注释取它的（没有演示舞台了）。
   - `KittyTools.Tests/SettingsIndexTests.cs`（`EveryPageAndSubpageHasRows`）：取它的（换了行、多了几个子页的那份），列表里补一个 `("windowSwitcher", "windows"),`。
   - 它把快捷键页分成了四类（`Core/HotKeyKinds.cs`，按 `PluginCatalog.Keys` 归）：我的两节自己落在「插件」那一类，不用接。
8. **版本号**：「新」的两条写的是 0.7.0（`Core/WhatsNew.cs`），发版时不是这个号就改；0.7.0 一共标哪几样由主会话定（两个插件算一个，另外最多再标 2 个）。
9. **字形表**（`UiSnapshotProbe` 的字形总览）没往里加，好几块都在改它：合完把 E923（一叠窗口）加上。
10. 别的块、底子新加的三条扫源码的单测（log 的 `LogContentTests`、底子的 `FontScaleTests`、settings 改过的 `SettingsIndexTests`）照它们的规则手查过：我的日志行、字号、锚点都不会被报。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v55：窗口布局、窗口切换器、启动器搜窗口」，3890–3949）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。3890–3909 窗口布局，3910–3934 窗口切换器，3935–3941 设置和「新」，3942–3949 启动器。
用真程序验：记事本、资源管理器、计算器和「设置」（商店应用）、任务管理器（管理员权限）、字符映射表 `charmap.exe`（不许改大小）、微信、一个浏览器、一个全屏游戏。标「两块屏」的要外接一块，最好一块 100%、一块 150%。
settings 块并进来以后快捷键页分成四类：窗口布局、窗口切换器两节都在「插件」那一类，「在这些应用里停用」（3930）在「通用」。

### 窗口布局（R305 R306）（3890–3909）

3890. 设置 › 插件，在「桌面」那一组点「窗口布局」→ 介绍页，「怎么用」下面列着十九个动作和键（「几乎最大化」写「未设置」）；点「添加」→ 换到它的设置页。设置 › 快捷键 多一节「窗口布局」、十九行，没有一行写「被占用」（写了的记下来是哪一行、当时开着什么程序）。方向键写成 ← → ↑ ↓：快捷键页、介绍页、托盘、启动器、速查表都是；给一条启动器命令录 Ctrl+Alt+Shift+↑，那一行也写箭头，重开 Kitty Tools 还在、还好用。
3891. 记事本在前台，按 Ctrl+Alt+← 再把另一个记事本按 Ctrl+Alt+→ → 两扇各占一半，中间没有缝、不重叠，底边贴着任务栏、不压住它。↑ ↓ 是上下半屏。Kitty 自己的设置窗、全部便签窗口在前台时也能摆。
3892. 资源管理器在前台，Ctrl+Alt+U / I / J / K → 左上、右上、左下、右下四分之一。
3893. Ctrl+Alt+D / F / G → 左、中、右三分之一；E / T → 左、右三分之二。把一块屏在系统设置里转成竖的再按 → 变成上、中、下三分。
3894. Ctrl+Alt+Enter → 真的最大化：标题栏那颗钮变成「向下还原」，拖标题栏能拖下来，Win+↓ 也认；再按一次没反应、也不响。计算器（商店应用）、字符映射表（没有最大化钮、不许改大小）各试一次 → 计算器最大化，字符映射表大小不变、放到正中。
3895. Ctrl+Alt+C → 大小不变、放到正中。给「几乎最大化」录一个键（比如 Ctrl+Alt+M）→ 四周各留一圈。最大化着按「居中」→ 不动。
3896. 窗口先放在一个随便的位置，按 Ctrl+Alt+←、→、Enter，再按 Ctrl+Alt+Backspace → 回到最早那个位置和大小；再按一次 → 响一声。摆好以后用手拖一下，再按 ←、再还原 → 回到手拖之后的位置。原来就最大化着的，摆成半屏再还原 → 又最大化。
3897. 微信（有最小尺寸）按 Ctrl+Alt+D 摆到左三分之一、放不下 → 靠左贴着；G → 靠右贴着；F → 在中间；都不伸出屏幕。
3898. 字符映射表按 Ctrl+Alt+→ → 只挪位置：靠右、大小不变。
3899.（两块屏、缩放一样）Ctrl+Alt+Shift+→ / ← → 挪到另一块屏，左半屏的到那边还是左半屏，最大化的到那边也最大化，随便放的按比例落位；头尾相接。只有一块屏时按 → 响一声。
3900.（两块屏，100% 和 150%）从一块挪到另一块再挪回来 → 看着大小差不多，不会越挪越大或越小；半屏的两边都正好是一半。
3901. 任务栏放在左边或上边（Windows 10），或者开「自动隐藏任务栏」→ 半屏、四分之一、最大化都避得开它（自动隐藏的按整块屏算）。
3902. 浏览器按 F11 全屏后按 Ctrl+Alt+← → 响一声、不动。退出全屏再按就好了。先按 Ctrl+Alt+Enter 最大化、再 F11，也一样响一声。
      （两块屏，副屏不显示任务栏）自己画标题栏的程序（微信、QQ 音乐、网易云音乐）在副屏上按 Ctrl+Alt+Enter 铺满 → 再按 Ctrl+Alt+Backspace 还原得了，按 ← 也摆得动，不会当成全屏只响一声。
      Win+Ctrl+D 新建一个空桌面，在桌面上点一下，按 Ctrl+Alt+← → 响一声；切回原来的桌面，那边的窗口没被悄悄挪过。
3903. 任务管理器（或「以管理员身份运行」的记事本）在前台按 Ctrl+Alt+← → 底部提示「摆不了这扇窗口」「它是以管理员身份运行的，Kitty Tools 挪不动它」，窗口不动。
3904. 用 PowerShell 开一扇卡住 30 秒的窗口（`Add-Type -A System.Windows.Forms; $f = New-Object Windows.Forms.Form; $f.Add_Shown({ Start-Sleep 30 }); $f.ShowDialog()`），点它几下、等标题栏写「未响应」再按 Ctrl+Alt+← → 响一声；这时别的快捷键、面板照常，不跟着卡。
3905. 打开放大镜（Win 和 +）→ 快捷键页那十六行下面写「放大镜开着，这个键让给它（它的导航也是 Ctrl+Alt）；关掉放大镜就回来」，Ctrl+Alt+方向键归放大镜平移，换屏那两行照常；窗口布局的设置页「快捷键 ›」下面、同一个框里多一行「放大镜开着：只带 Ctrl+Alt 的键让给放大镜，带 Shift 的照常」（正文字号）。
      关掉放大镜（Win+Esc）、换一下前台 → 都回来。快捷键页开着、滚到窗口布局那一节时开一次、关一次放大镜（各换一下前台再回来）→ 行下面那句当场出来、收掉，页面不跳回顶上。快捷键页开着时先切到别的设置页、10 秒内切回来，再开、关一次放大镜 → 照样当场换。
      （要看的，两种结果都不算错）开讲述人（Win+Ctrl+Enter），在浏览器里打开一个带表格的网页、把光标挪进表格，按 Ctrl+Alt+→、Ctrl+Alt+Shift+→ → 记下是讲述人挪格子、念行列，还是窗口被摆走、换屏了；关掉讲述人换 NVDA 再来一遍。
      都没被摆走 → 不用改代码。有一个被摆走了 → 照 R306 ⑤ 让键，改完再按一遍：窗口不动、快捷键页那几行下面写着让给了读屏，关掉读屏就回来。
3906. 系统里加一个德语键盘布局 → 「左三分之二」那一行写「装着的键盘布局里有用 AltGr 加这个键打字的，让给它；要用就换一个组合」（正用着中文输入法时也写，看的是装着的每一种），在记事本里切到德语按 AltGr+E 打得出 €；Ctrl+Alt+← 照常。删掉德语布局 → 回来。
3907. 开着 AquaSnap 或 DisplayFusion → 窗口布局的设置页、没添加时的介绍页都有一行橙字「另一个摆窗口的工具也在运行，同样的快捷键会撞；在那边关掉或改掉这些键」（正文字号，在框里）。关掉它，切走再切回设置窗 → 两页上那行都没了。
      只开着 PowerToys（FancyZones）→ 没有那一行。
3908. 别的入口：托盘右键「窗口布局 ▸」十九项、右边写着键，点「左半屏」摆的是刚才那个程序的窗口；Alt+Space 打「左半」「最大化」「left half」→ 第一行就是它，Enter 摆的是启动器后面那扇；速查表有「窗口布局」一组；主界面**没有**多出十九个格子（鼠标按键的入口等 input 块合进来再看）。
      Alt+Space 打「窗口」→「窗口布局」设置页排在那十九项前面；打「放大」→ 系统的放大镜排在「最大化」前面。
3909. 设置 › 插件 › 窗口布局 页底「移除」→ 快捷键页那一节没了，Ctrl+Alt+← 不再摆窗口。没添加时给「截图」录 Ctrl+Alt+C → 录得上；再添加窗口布局 → 「居中」那一行是没设的样子、「截图」照旧；右键它 →「恢复默认」能点，点了那一行下面写「和「截图」重复」、键不变。关于页有「窗口布局的位置算法改写自 Rectangle（MIT 许可）」，「许可全文」打得开。

### 窗口切换器（R307 R308 R309）（3910–3934）

3910. 设置 › 插件 › 窗口切换器 →「添加」。快捷键页多「窗口切换器」一节：「切换窗口」Alt+\`、「切换当前程序的窗口」Ctrl+Alt+\`（\` 在美式键盘上是数字 1 左边那颗）。托盘、主界面、启动器里都没有这两项。
3911. 开着记事本、资源管理器、浏览器（正放视频）、计算器，按住 Alt 按一下 \` 别松 → 屏幕正中出一块面板，每扇窗口一张缩略图、下面是图标和标题，选中的是上一个用的窗口，顶上写着它的程序名；视频那张**在动**。接着按 \` 往后挑，加按 Shift 往前，到头绕回来；松开 Alt → 切到选中的那扇。
3912. 快按一下 Alt+\`（按下马上松开）→ 不弹面板，直接回上一扇；连着快按几次 → 在最近两扇之间来回。
3913. 三扇记事本开着、前台是记事本，按 Ctrl+Alt+\` → 只列这三扇。前台点到桌面上再按 → 响一声；还在桌面上，按住 Alt 按 \` 出了面板，加按 Ctrl 再按一下 \` → 响一声、面板收起，松开也不切。
3914. 面板开着（按住 Alt）时：← → 挪一张，↑ ↓ 换排；1–9 直接切到第几张，没有那么多响一声；Enter、空格切过去；Esc 收起、前台还是原来那扇。按 A 这种没用的键 → 没反应、不响，也没打进原来的程序。
3915. W → 选中那扇关掉、从面板上拿掉，别的重排、面板对着原来的中心变小；画图里画两笔不存、按 W，它弹「要不要保存」→ 面板还在，能接着挑。M → 最小化，缩略图左下角写「已最小化」。H → 那个程序露着的都最小化，再按还原，上下层不乱。
      F → 切过去并最大化，最大化着的变回原来大小。Q → 那个程序的窗口全关；选中资源管理器按 Q → 响一声。
3916. 鼠标：面板刚出来时鼠标正好停在某一张上，选中不跑；挪一下才选中它。悬停的那张左上角出三颗圆钮（关闭、最小化、最大化 / 还原），点得到、点了是那颗钮的事；停上去淡入、挪开淡出，从一张直接挪到另一张不闪；窄的那种（竖长窗口）只有两颗。点一张 → 切过去；点面板外面 → 收起、不切；中键点一张 → 关掉它。
3917. 滚轮：窗口多、分了几排时往下滚一格选中换到下一排；只有一排时往后挪一张。触控板两指上下滑也认，横着滑选中不动。
3918. 最小化的窗口默认排在最后，图上是它最后的样子或者程序图标；切过去会还原（原来最大化的还是最大化）。
3919. Win+Ctrl+D 新建一个桌面、在上面开计算器，回到第一个桌面按 Alt+\` → 计算器那张也在，左下角写「在别的桌面」；切过去 → 系统换到那个桌面、计算器在前台。
3920. 商店应用（计算器、照片、「设置」）→ 名字和图标是它们自己的，不是「Application Frame Host」；同时开两扇照片，按程序分组时算一个程序；关掉计算器后它不在列表里（Windows 会把它藏在后台）。
3921. 任务管理器（管理员）：列得到、有缩略图；从记事本切到它、最小化着时切到它，都切得过去。W 关它 → 响一声、还在面板上。
      带浮动面板的程序：用 PowerShell 开一个（`Add-Type -A System.Windows.Forms; $m = New-Object Windows.Forms.Form; $m.Text = '主窗口'; $m.ShowInTaskbar = $false; $t = New-Object Windows.Forms.Form; $t.Text = '浮动面板'; $t.FormBorderStyle = 'SizableToolWindow'; $t.ShowInTaskbar = $false; $m.Add_Shown({ $t.Show($m) }); $m.ShowDialog()`），点一下「浮动面板」、再点别的程序 → Alt+\` 里还有「主窗口」（没有「浮动面板」），启动器搜「主窗口」也有；切过去它在前台。
3922. 前台是记事本、资源管理器、VS Code 时各来几次 Alt+\` → 松开以后原来的程序菜单栏不亮、不弹菜单，接着打字正常。
3923. 开三四十扇窗口（多开几个记事本和资源管理器）→ 缩略图变小、换行，面板不超过屏幕的九成宽、八成高；打开不觉得慢，日志 `switcher.open` 那一行的 `ms=` 记一下。
3924.（两块屏，100% 和 150%）鼠标分别在两块屏上打开 → 面板在鼠标那块屏正中，缩略图、角标和卡片对得齐，圆角没有白边；缩略图、左下角的字和面板一起淡入，不是一张张冒出来；收起时也一起没。
3925. 深色、浅色、高对比度各开一次：选中那张看得清、字看得清。开过一次以后马上换系统的深浅色再开 → 顶上的程序名、按 / 出来的搜索框、「程序图标」样式最下面那行标题也跟着换了。系统「动画效果」关掉 → 面板直接出来、选中直接跳、三颗钮直接出来。讲述人开着：念窗口标题、「已选中」、状态，三颗钮有名字。
3926. 面板开着按 / → 顶上变成搜索框，这时松开 Alt 不切。打「记事」「jsb」（拼音首字母）「待办」（标题里的字）→ 只剩对上的；中文输入法组着字按 Enter 是上屏、不是切；Esc 清掉搜索回到全部，再按收起；一个都没对上写「没有对上的窗口」，Enter 响一声。
3927. 打开「换掉系统的 Alt+Tab」→ Alt+Tab 是我们的面板，Alt+Shift+Tab 从最后一张往回；Ctrl+Alt+Tab 还是系统的；Win+Tab 还是任务视图。关掉开关 → 下一下就是系统的。再打开：移除插件、从托盘退出、在任务管理器里结束 Kitty Tools，每样之后马上按 Alt+Tab → 都是系统的。
3928. 开着「换掉」，前台是任务管理器（管理员）按 Alt+Tab → 系统的那个；切到记事本再按 → 我们的。Alt+\` 在管理员窗口上照样打得开我们的：
      按住 Alt 不放 → 出面板、能接着按 \` 挑，松开才切。快按一下 → 面板会闪一下再切，正常。按住也不出面板、当场切走的话记下来（R309 ⑥）。
3929. 开着「换掉」，全屏游戏里按 Alt+Tab → 第一下可能没反应，第二下是系统的，游戏正常切出来；回到桌面 → 又是我们的。
3930. 设置 › 快捷键「在这些应用里停用」加上记事本（全部快捷键）→ 记事本在前台时 Alt+Tab、Alt+\` 都不归我们；切到别的程序 → 回来。
3931. 微信输入法、搜狗输入法、微软拼音各开着打几个字，再按 Alt+Tab（开着「换掉」）→ 都是我们的面板，没有多打出字、没有切换中英文。锁屏再解锁、睡眠醒来后第一下也是。
3932. 截图框选着、状态屏开着时按 Alt+\` → 不弹。面板开着（按住 Alt）按 Alt+C → 面板收起、剪贴板面板出来。启动器开着时按 Alt+\` → 启动器收起、切换器出来，选中的是启动器后面那扇的上一扇。
      剪贴板面板用图钉固定着时按 Alt+\` → 它先收起、切换器再出来，不叠在一起。把「切换窗口」录成 Ctrl+\`，托盘菜单开着时按住 Ctrl 按 \` → 菜单收起、面板出来，松开 Ctrl 切过去（不是一直开着）；试完恢复默认。
3933. 面板用「松开后保持开着」留在屏幕上，这时 Win+L 锁屏再解锁、插拔显示器 → 面板都已经收了，没留下孤零零的缩略图小窗。
3934.（等 input 块合进来）鼠标按键设成「切换窗口」→ 面板一直开着，点一张或 Enter 才切，Esc 收起。

### 设置和「新」（R310）（3935–3941）

3935. 设置 › 插件 › 窗口切换器：两行录制框就在这一页，把「切换窗口」录成 Ctrl+Alt+Q → 留在这一页、焦点还在那个框上；按一下 Ctrl+Alt+Q，那一行亮一下。右键「恢复默认」回 Alt+\`。快捷键页、启动器「命令和别名」、截图时的键各录一个 → 录完都留在各自的页。
3936.「外观与窗口 ›」行尾写「缩略图 · 自动大小」。三张整行的大卡，换成「程序图标」→ 切换器是一排大图标、标题在最下面，下面多一行「同一个程序合成一格」；打开它 → 一个程序一格、右上角写着几扇，按住 Alt 按 ↓ 在它的几扇里挑、最下面的标题跟着换，W 关一扇数字减一。大小选「小」、只留一扇窗口开着 → 面板就一格宽，右边不空一截。换成「标题列表」→ 一行一扇，写得最全。
3937. 大小四档各看一眼；「显示在」三种（两块屏）；「预览所选窗口」打开 → 选中那扇在原来的位置盖着一层半透明的图，挪选中跟着换，最小化的没有；「松开修饰键后 › 保持开着」→ 松手不切，Enter 或点一张才切；「排序 › 按程序分组」→ 同一个程序的挨着，快按一下照样回上一扇。
3938. 列哪些窗口：关掉「别的桌面上的」「别的屏幕上的」、「最小化的」选「不列」→ 都立刻生效。「不列这些程序」加上记事本 → 切换器里、启动器里都没有它。「恢复默认」→ 全回去、名单清空，提示上「撤销」点了都回来。
3939. 设置左上角搜「Alt Tab」「窗口切换」「任务切换」「分屏」「合并」「虚拟机」→ 找得到、点了滚到那一行；「合成一格」藏着时搜「合并」落到「样式」。英文界面搜「window switcher」「snap」也行。
3940. 导出设置 → 文件里有 `dockPreviewSwitcherLook` 这一族；和一台 Mac 同步（两边都添加了插件）→ 样式、大小跟着走；「换掉系统的 Alt+Tab」「不列这些程序」只在 Windows 之间跟着走；添没添加插件两边各管各的。
3941.（测试档，`KITTY_FAKE_VERSION=0.7.0` + `KITTY_WHATS_NEW_LAST=0.6.0`）→ 托盘「设置…」、设置侧栏「插件」、插件页「窗口布局」「窗口切换器」两行都有「新」；添加其中一个 → 它那一行的没了，另一个还在；两个都添加 → 各处都没了，再移除也不再出现。全新安装一个「新」都没有。
      讲述人停在插件页「窗口布局」那一行 → 念名字、那句说明、「新功能」（没添加时）；「资源管理器右键」那一行的说明是「新建文件、拷贝路径、移动复制、压缩解压」。

### 启动器搜窗口（R311）（3942–3949）

3942. 窗口切换器添加着，开一个名叫「周报.txt」的记事本，切到别的程序，Alt+Space 打「周报」→ 有一行，图标是记事本、右边写「窗口」、副标题是程序名，Enter 切过去、启动器收起，原来那扇没有闪一下。打「zhoubao」「zb」「记事本」也出来。底栏写「切换到窗口」。
3943. 只打一个字母「z」→ 不出窗口；一个汉字「周」就出（同书签、浏览历史）。
3944. 把它最小化 → 副标题写「记事本 · 已最小化」，Enter 还原并切过去；放到另一个桌面 → 「在别的桌面」，Enter 系统跟着换桌面；计算器（商店应用）同样。
3945. 启动器开着、已经列出「周报.txt」那一行时，用任务管理器把它结束掉，再按 Enter → 响一声、启动器收起，不出错。
3946. 排在哪：打「周报」没有别的本地结果时它是第一行；窗口标题里中间才对上的（比如浏览器标题「我的周报草稿」）排在网页搜索那一行后面；有同名的程序或文件时窗口排在它们后面。Ctrl+K 菜单的第一行显示一叠窗口的图标、不是一串字符。
3947. 开着三四十扇窗口时在启动器里快速打字 → 不卡；最多列六行窗口。手快、列出来之前已经按了 ↓ 挪过选中 → 选中的还是那一行。
3948. 移除窗口切换器插件 → 打标题搜不到窗口，只剩别的结果；打「窗口切换」→ 有一行「添加「窗口切换器」插件」，Enter 打开它的介绍页。
3949. 打「周报」、Esc 收起，马上再呼出（上次的字还在）→ 窗口那一行晚一点出来，选中回到上次停的那一行。
      只开讲述人（Win+Ctrl+Enter），在启动器、剪贴板里按 ↑ ↓ → 停下来的那一行念「标题，种类」（以前只有 NVDA、JAWS 念）；关掉讲述人再按 → 不念、不卡。

## 5. 更新日志建议（主会话收进 `changelog.json` 的 0.7.0）

- feat · 窗口布局：新插件「窗口布局」：把当前窗口摆到左右上下半屏、四个角、三分之一、三分之二、最大化、居中，还原到摆之前，或挪到另一块屏幕。添加就带一套快捷键：Ctrl+Alt+方向键半屏、Enter 最大化、C 居中、U I J K 四个角、D F G 三分之一、E T 三分之二、Backspace 还原、Ctrl+Alt+Shift+← → 换屏，在 设置 › 快捷键 里改；托盘菜单和启动器（打「左半」「最大化」）里也能摆
  / New Window Layout plugin: move the current window to a half, a corner, a third, or two thirds of the screen, maximize or center it, restore it, or send it to another display. It comes with a set of shortcuts: Ctrl+Alt+arrow keys for halves, Enter to maximize, C to center, U I J K for corners, D F G for thirds, E T for two thirds, Backspace to restore, and Ctrl+Alt+Shift+← → to change displays, all changeable in Settings › Shortcuts; the tray menu and the Launcher (type “left half” or “maximize”) work too
- feat · 窗口布局：开着放大镜时，窗口布局的 Ctrl+Alt 快捷键让给放大镜；德语这类用 AltGr 打字的键盘布局，打得出字的键也让；还在用别的摆窗口工具时，设置页会提醒同样的快捷键会撞
  / Window Layout leaves its Ctrl+Alt shortcuts to Magnifier while it’s on, and to AltGr on keyboard layouts that type with it, such as German; its settings page warns you when another window tool is running, since shortcuts set in both would clash
- feat · 窗口切换器：新插件「窗口切换器」：按住 Alt 连按 \`（美式键盘上数字 1 左边那颗），屏幕正中一次摆出所有窗口的活缩略图，别的桌面上的、最小化的也在，松开就切过去，快按一下回到上一扇；Ctrl+Alt+\` 只看当前程序的窗口。面板上 W 关掉、M 最小化、F 最大化、1–9 直接切、/ 打字搜索
  / New Window Switcher plugin: hold Alt and keep pressing \` (left of 1 on a US keyboard) to see live thumbnails of every window in the middle of the screen, including minimized ones and those on other desktops; release to switch, or press once quickly to go back to the previous window. Ctrl+Alt+\` shows only the current app’s windows. In the switcher, W closes, M minimizes, F maximizes, 1–9 jump straight to a window, and / searches
- feat · 窗口切换器：「换掉系统的 Alt+Tab」（默认关）：打开后 Alt+Tab 也打开窗口切换器，关掉开关、移除插件或退出 Kitty Tools 就还给系统
  / Replace the system Alt+Tab (off by default): Alt+Tab opens the window switcher too, and goes back to the system when you turn it off, remove the plugin, or quit Kitty Tools
- feat · 窗口切换器：「外观与窗口」里能换成程序图标或标题列表、调大小、选显示在哪块屏幕、松开后保持开着、按程序分组、预览所选窗口，还能挑哪些窗口不列
  / Under Appearance & Windows you can switch to App Icons or a Title List, change the size, choose which display it shows on, keep it open after you release, group by app, preview the selected window, and choose which windows to leave out
- feat · 启动器：打窗口标题或程序名（中文认拼音）能搜到开着的窗口，Enter 直接切过去（先添加「窗口切换器」插件）
  / Search open windows by title or app name in the Launcher (Chinese matches pinyin) and press Enter to switch to one (add the Window Switcher plugin first)
- fix · 快捷键：没添加的插件不再占着它的默认快捷键，别处能录同一个组合（比如没添加便签时的 Alt+N）
  / Plugins you haven’t added no longer hold on to their default shortcuts, so you can use the same keys elsewhere (such as Alt+N when Notes isn’t added)
- fix · 读屏：只开着讲述人时，启动器、剪贴板里按方向键换选中也会念出来了
  / With only Narrator on, moving through the Launcher or the clipboard with the arrow keys now reads out the selected item

## 6. `MAC-DIFF.md` 要改的（行号是 `d20f762e` 的）

**删**：没有。

**已经改了的**（就在这个分支里，并的时候别丢）：第 393 行，讲述人不置系统的「屏幕阅读器在运行」标记，另看它自己记的那一项。

**改**：
- 第 68 行「mac 独有的几页没有」：「程序坞预览」后面加「（它里面的「切换窗口」单独做成了插件「窗口切换器」，PLAN-v55）」。
- 第 79–80 行「插件」的名单：「App 快捷键」后面加「、窗口切换器（mac 归程序坞预览）、窗口布局（PLAN-v55）」。
- 第 81–82 行「添加状态」：「资源管理器右键、睡眠关蓝牙、平滑滚动不同步」后面加「、窗口切换器、窗口布局也不同步（同 mac：一添加就占一整套键）」。
- 第 104 行「新功能标记」：句末加「新插件的「新」标在托盘「设置…」、侧栏「插件」和插件页那一行，添加的那一刻各处一起没（PLAN-v55，同 mac）」。

**加**（文件最后，新的一节「PLAN-v55 的长期例外（窗口布局、窗口切换器、启动器搜窗口）」）：

- **窗口布局**
  - 默认键 Ctrl+Alt（mac ⌃⌥），换屏多按 Shift（mac 多按 ⌘）：Win 键系统留着，录制框不收。
  - 不要授权（mac 要辅助功能）；以管理员身份运行的窗口摆不动，说一声。
  - 「最大化」是系统的最大化（mac 铺满可用区域）；不许改大小的窗口只挪位置；自己的设置窗、全部便签也能摆（mac 前台是自己时响一声）；几块屏缩放不同时按缩放换算（mac 各屏同一种点）；「还原」时原来那块屏拔掉了就在现在这块上居中。
  - 让键让给放大镜和 AltGr（mac 让给旁白）；放大镜开没开在前台一换时看一眼（没有通知）。讲述人、NVDA 开着时不让：它们用低级钩子收键，多半先拿到（上机看过再定，手测 3905）。
  - 没有触控板手势那个入口（用户定过不跟）。
- **窗口切换器**
  - 单独一个插件（mac 是程序坞预览里的一组）；默认键 Alt+\` 和 Ctrl+Alt+\`（mac ⌥Tab 和 ⌥\`：Alt+Tab 是系统的）；「换掉系统的 Alt+Tab」（mac ⌘Tab）用低级键盘钩子，前台是管理员窗口、全屏游戏、停用名单里的程序时还是系统的。
  - 缩略图是系统的活缩略图，每张一直在动（mac 选中那张每半秒重截）；没有「屏幕录制」授权那一态；圆角 Windows 11 是系统裁的（Windows 10 直角）；「预览所选窗口」的圆角是窗口自己的 8（mac 10）。
  - Q 是关掉那个程序的全部窗口、H 是全部最小化 / 还原、F 是切过去并最大化 / 还原（mac 退出 App、隐藏 App、进出全屏）；没有「没有窗口的 App」「已隐藏」；W 按下去就从面板上拿掉，不等它真的关掉。
  - 最近用过的先后自己记（mac 问窗口服务器），刚添加时先按窗口上下层；记过的窗口最小化了也按真正用过的先后。
  - 开着时按另一种范围的键原地换一批（mac 收起再开）；按着 Shift 打开从最后一张开始。
  - 面板换大小当场到位（mac 有一段滑动）。
  - 「/」只认美式布局的那颗和小键盘的（mac 认打出来的字）；读屏没有自定义动作（WinUI 没有），按键写在帮助文字里。
  - 「不列这些程序」按 exe 名、只在 Windows 之间同步；名单里的商店应用，插件启动后还没露着被列到过就最小化了的，认不出 exe，会照列。
- **启动器搜窗口**：跟着窗口切换器插件走（mac 跟着程序坞预览插件）；先切过去再收起启动器（mac 反过来）；切换器开着时照样列（mac 不列）。

## 7. 细节核对表

规格 `reference/mac-0.12/h-windows.md` 里每一条 → 代码在哪。`KittyTools/` 省掉，`Core/` = `KittyTools.Core/`，`Tests/` = `KittyTools.Tests/`；写成员名、不写行号（合并以后会挪）。
状态：已做 / 换做法（为什么在 §2、§6）/ 不跟 / 不适用（Windows 上没有那回事）/ 归别的块。

### 窗口布局 · 是什么、在哪（H1）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 1 | 插件，新装、升级都不添加，添加后才注册快捷键 | `Shell/Feature.cs` `IsPlugin` `DefaultOn`；`Shell/HotKeys.cs` 按 `Features.IsOnFor` 注册；`WindowLayout/WindowLayoutHost.cs` `Apply` | 已做 |
| 2 | 归「桌面」组，排在菜单栏收纳后面 | `Core/PluginCatalog.cs` `Group` `Keys`（最后一个） | 已做 |
| 3 | 添加状态不同步 | `Core/PluginCatalog.cs` `SyncsAddition` | 已做 |
| 4 | 名字、一句话、四格窗格的符号、「桌面」色 | `Shell/Feature.cs` `Title` `Blurb`；`Core/WindowLayoutGlyphs.cs` `Plugin`；`Settings/SettingsWindow.cs` `HotKeyFamily` | 已做 |
| 5 | 启动器里打这些词出「添加…插件」 | `Shell/Feature.cs` `PluginWords` | 已做 |
| 6 | 侧栏搜索词 | `Settings/SettingsWindow.cs` `PageKeywords` | 已做（去掉「辅助功能」） |
| 7 | 介绍页「能做什么」三条、「怎么用」、「后台」、移除那一句；下面自动列十九行动作和键 | `Core/PluginCatalog.cs` `Points` `HowTo` `Background` `RemoveDetail`；`Settings/SettingsWindow.Plugins.cs` `BuildPluginIntro` | 已做（⌃⌥ 换成 Ctrl+Alt，去掉触控板手势，「后台」照实写会看一眼放大镜） |
| 8 | 要「辅助功能」授权，没有时岛上警告 + 授权框 | `WindowLayoutHost.cs` `Report`：管理员窗口说一声 | 不适用，换成这一句 |
| 9 | 标「新」，0.12.0 | `Core/WhatsNew.cs` `Entries`（0.7.0） | 已做 |

### 窗口布局 · 十九个动作（H2）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 10 | 十九个动作、先后、中英名字 | `Core/WindowLayoutActions.cs` `All` | 已做 |
| 11 | 默认键 ⌃⌥ 一套，换屏多 ⌘，几乎最大化不设 | `Core/WindowLayoutActions.cs` `All`；`App/HotKeyDefaults.cs` `DefaultHotKeys` | 换做法：Ctrl+Alt，换屏多 Shift |
| 12 | 启动器别名，中英都认；拼成一整串，打「窗口」只算词首对上 | `Core/WindowLayoutActions.cs` `All` 每一项后面那串 | 已做 |
| 13 | 快捷键页、菜单、速查表里自成一节 | `Core/ActionSections.cs` `All`；`Settings/SettingsWindow.cs`（快捷键页的节） | 已做 |
| 14 | 符号两两不同；三分之二借半边实心 | `Core/WindowLayoutGlyphs.cs` `For` | 已做（三分之二画的是真的三分之二） |

### 窗口布局 · 摆法（H3）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 15 | 坐标 y 往上；`floored` `rounded` | `Core/WindowPlacement.cs` `Floored` `Rounded` | 已做 |
| 16 | 半屏、四分之一 | `WindowPlacement.cs` `Columns` `Rows` `Corner` | 已做 |
| 17 | 三分之一 / 三分之二，竖屏换成上中下，中间那份吃余数 | `WindowPlacement.cs` `Frame` `CenterThird` | 已做 |
| 18 | 最大化、几乎最大化 0.9、居中 | `WindowPlacement.cs` `Frame` `AlmostMaximized` `Centered` | 已做；最大化执行时用系统的最大化（`WindowLayoutHost.cs` `Place`） |
| 19 | 换屏：两个方向各算各的，4 点以内算贴边，铺满的还是铺满，横竖互换时别拉成一条 | `WindowPlacement.cs` `Transferred` `Transfer` `CenteredSpan` | 已做；4 点按那块屏的缩放换成像素，过不同缩放的屏先换算（`Rescaled`） |
| 20 | 窗口算在哪块屏 | `WindowPlacement.cs` `ScreenOf` | 已做 |
| 21 | 几块屏的先后、上一块 / 下一块头尾相接 | `WindowPlacement.cs` `Ordered` `Neighbor` | 已做 |
| 22 | 坐标互换 | `WindowPlacement.cs` `Flipped` | 已做 |
| 23 | 大小设没设上（≤ 1）、设不进去怎么对齐 | `WindowPlacement.cs` `SizeMatches` `Settled` | 已做 |
| 24 | 没搬 Rectangle 的偏好、重复按切换、间隙、动画 | — | 同 mac |

### 窗口布局 · 执行和还原（H4 H5）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 25 | 摆的是焦点窗口（没有取第一扇，表单不摆）；前台是本 App 或没有 → 响一声 | `WindowLayoutHost.cs` `Target` `Placeable` | 换做法：摆前台那扇（对话框是单独的窗口，照摆；自己的普通窗口也摆），前台是桌面、任务栏、浮层时摆最后用过的那扇，都没有才响 |
| 26 | 全屏的响一声；没摆过就按还原响一声 | `WindowLayoutHost.cs` `Place`（`WindowPlacement.IsFullScreen`） | 已做（上次就是我们铺满的不算全屏） |
| 27 | 目标 = 现在 → 什么都不做，也不记账 | `WindowLayoutHost.cs` `Place` | 已做 |
| 28 | 设大小 → 位置 → 大小；换屏后没对上再摆一遍；读回来还不对只挪位置 | `WindowLayoutHost.cs` `Apply` `Move` | 换做法：`SetWindowPos` 一次设好；没对上的、过不同缩放的屏的再摆一遍，还不对照 `Settled` 只挪位置 |
| 29 | `AXEnhancedUserInterface` 先关再开 | — | 不适用 |
| 30 | 一下最多等 1 秒；摆不了一律响一声；读不回来的记要的那个 | `WindowLayoutHost.cs` `PerformAsync` `Report` `Place`；没响应的程序先挡掉 | 已做（不在界面线程上摆） |
| 31 | 日志：动作、换没换屏、读没读回来，不写 App 名 | `WindowLayoutHost.cs` `Report`：动作和结果 | 已做 |
| 32 | 记摆之前的框，手动挪过重新记，还原一次就忘，最多 64 扇 | `WindowPlacement.cs` `WindowRestores` `Before` `Record` `Restore` `Limit` | 已做（连「原来最大化着」一起记） |
| 33 | App 退了的扔掉，插件移除全忘 | `Core/WindowPlacement.cs` `WindowRestores` `Forget` `ForgetAll`；`WindowLayoutHost.cs` `ForgetAsync` | 已做（窗口关了、编号给了别的程序的也扔） |

### 窗口布局 · 键让给谁（H6）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 34 | 输密码时让给「加 ⌃」的替身 | — | 不适用 |
| 35 | 没添加的插件、没改过的默认键不算撞键 | `Core/HotKeyConflicts.cs` `Counts`；`Settings/SettingsWindow.cs` `GlobalOwners` | 已做 |
| 36 | 添加时默认键让给别处设了的 | `Core/HotKeyConflicts.cs` `DefaultYields`；`App/HotKeyDefaults.cs` `EffectiveBinding` | 已做 |
| 37 | 别的摆窗口工具在跑：设置页、介绍页一行橙字，不写名字，打开页面和设置窗回到前台时看一次 | `Core/WindowLayoutActions.cs` `OtherManagers`；`WindowLayoutHost.cs` `OtherManagerRunning`；`Settings/SettingsWindow.WindowLayout.cs` `OtherManagerNote` | 已做 |
| 38 | 旁白开着：⌃⌥ 的十六个不注册，那一行写为什么，设置页一行次要字 | `Core/WindowLayoutActions.cs` `YieldsCtrlAlt`；`WindowLayoutHost.cs` `YieldReason` `RefreshYields` `AltGrTypes`；`Shell/ScreenReader.cs` `ToolRunning`；`Shell/HotKeys.cs` `Reregister` `Reregistered`；`Settings/SettingsWindow.WindowLayout.cs` `FollowYields` | 换做法：放大镜、AltGr（读屏先不让，§2 第 8 条） |

### 窗口布局 · 设置页和别的入口（H7 H8 H9）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 39 | 一组「窗口布局」：ⓘ、「快捷键 ›」、橙字、次要字、页脚；没有别的设置 | `Settings/SettingsWindow.WindowLayout.cs` `BuildWindowLayout` | 已做（没有「权限」组） |
| 40 | 登记一行、搜索词 | `Core/SettingsIndex.cs` 的 `windowLayout.hotKeys` | 已做 |
| 41 | 菜单里一行子菜单，十九项带键，摆的是前台那扇 | `Core/TrayMenuLayout.cs` `Entries`；`Shell/TrayMenu.cs` | 已做 |
| 42 | 启动器打名字出那一项，↩ 收起再摆 | `Launcher/LauncherActions.cs` `WindowLayoutPrefix` `StartLater` | 已做 |
| 43 | 触控板手势、鼠标按键的动作表多一组 | — | 触控板手势不跟；鼠标按键的菜单里自己有（input 块，R312） |
| 44 | 速查表一组：十九个键 + 两行 | `Settings/ShortcutsSheet.cs` 的「窗口布局」 | 已做 |
| 45 | 主界面不摆 | `Core/HomeLayout.cs` `Unlisted` | 已做 |
| 46 | 关于页致谢 +「许可全文」 | `Settings/SettingsWindow.cs`（关于页）；`Resources/rectangle-LICENSE.txt` | 已做 |
| 47 | 单测期望值 | `Tests/WindowPlacementTests.cs` 十七个 | 已做（没跑） |

### 窗口切换器 · 什么时候打开（H10 H11）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 48 | 两个动作：所有 App 的、只当前 App 的；清掉快捷键就是不用它，不另设开关 | `App/HotKeyDefaults.cs`；`WindowSwitcher/WindowSwitcherHost.cs` `Trigger` | 已做，默认键换成 Alt+\`、Ctrl+Alt+\` |
| 49 | 菜单、启动器、主界面不列；快捷键页、速查表列 | `Core/TrayMenuLayout.cs` `Unlisted`；`Core/HomeLayout.cs` `Unlisted`；启动器的动作表里没有它们 | 已做 |
| 50 | 截图框选、状态屏开着时不弹；打开前先收起剪贴板面板（固定着的也收）、启动器；开着时按别的功能键先收起 | `WindowSwitcherHost.cs` `Trigger`；`Shell/ShellRuntime.cs` `OnHotKey` | 已做 |
| 51 | 列出来是空的 → 响一声 | `WindowSwitcherHost.cs` `Trigger` | 已做 |
| 52 | 要按着的 = 组合里的修饰键，⇧ 不算；连按两下、鼠标键打开的一直开着 | `Core/SwitcherRules.cs` `Holding` `IsHolding` | 已做 |
| 53 | 列完已经松开 → 不弹直接切；面板出来后再看一眼 | `WindowSwitcherHost.cs` `Trigger` `Commit` `OnRevealed` `CheckHeld` | 已做，另有 50 毫秒一次的兜底（`Watch`） |
| 54 | 再按往后、加 ⇧ 往前、绕回、连发 | `WindowSwitcherHost.cs` `Trigger` `Step` | 已做；按着 Shift 打开从最后一张开始 |
| 55 | 按另一种范围的键 → 收起、按新范围重开 | `WindowSwitcherHost.cs` `Trigger` | 换做法：原地换一批；那边一扇都没有就响一声、收起 |
| 56 | 上一次切过去之前按的不再开 | `WindowSwitcherHost.cs` `Trigger`（按下的时刻比 `Commit` 记下的早） | 已做 |

### 窗口切换器 · 面板里的键和鼠标（H12）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 57 | Tab、\`、← → ↑ ↓、↩、小键盘 Enter、空格、Esc；标题列表里 ← → 换列、↑ ↓ 挨个挑 | `Core/SwitcherRules.cs` `CommandFor`；`WindowSwitcherHost.cs` `HandleKey` `Run` | 已做 |
| 58 | ↑ ↓ 换排停在同一个位置，短的停最后，到头不动 | `Core/SwitcherLayout.cs` `Vertical`；`WindowSwitcherHost.cs` `Vertical` | 已做 |
| 59 | 合成一格时 ↓ ↑ 和 \` 在它的窗口里挑 | `WindowSwitcherHost.cs` `Cycle` | 已做（\` 是打开它的键，用 ↓） |
| 60 | W 关掉、拿掉、对着原来的中心重排、键盘拿回来；关不掉响一声，拿光了收起 | `WindowSwitcherHost.cs` `CloseWindow` `Remove` `KeepKeyboard`；`WindowSwitcherPanel.cs` `Place` | 已做（请得动就拿掉，不等它真关） |
| 61 | M 最小化，卡片换「已最小化」；不行响一声 | `WindowSwitcherHost.cs` `Minimize` `SetState` | 已做 |
| 62 | Q 退出 App，访达响一声 | `WindowSwitcherHost.cs` `Quit` | 换做法：关掉它的全部窗口，资源管理器响一声 |
| 63 | H 隐藏 / 显示 App；最小化的选了「不列」时拿掉 | `WindowSwitcherHost.cs` `ToggleHidden` | 换做法：全部最小化 / 还原 |
| 64 | F 切过去并进出全屏，只对露着的；别的响一声、面板不收 | `WindowSwitcherHost.cs` `ToggleFullScreen` | 换做法：最大化 / 还原 |
| 65 | 1–9 上排和小键盘；没有响一声 | `Core/SwitcherRules.cs` `Digit`；`WindowSwitcherHost.cs` `Pick` | 已做 |
| 66 | / 搜索 | `Core/SwitcherRules.cs` `CommandFor`；`WindowSwitcherHost.cs` `StartSearch` | 已做（按键位认，见 §6） |
| 67 | ⌘W 收起；多按了修饰键不认字母和数字；字母按打出来的字认；别的键吃掉 | `Core/SwitcherRules.cs` `CommandFor`；`Core/SwitcherKeyGate.cs` `Feed` | 已做（Ctrl+W） |
| 68 | 真挪过才认悬停；点一下切；点外面收起；中键关掉 | `WindowSwitcherPanel.cs` `OnPointerMoved` `OnPointerReleased`；`WindowSwitcherHost.cs` `OnDismissed` | 已做 |
| 69 | 悬停的卡片左上角 ✕ − 和全屏，淡入淡出，宽 ≥ 90 才有第三颗 | `WindowSwitcherPanel.cs` `Tool` `ShowTools` `PaintTools` `FadeTools` | 已做（按图的宽算；第三颗是最大化 / 还原） |
| 70 | 滚轮一格一排；只有一排、标题列表时挨个挑 | `WindowSwitcherPanel.cs` `OnWheel`；`WindowSwitcherHost.cs` `Scroll` | 已做（横着滑的不算） |

### 窗口切换器 · 列哪些、怎么排（H13）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 71 | 每个 App 的普通窗口，最小化的、别的桌面的也列 | `Shell/OpenWindows.cs` `List` `Switchable` `StateOf` `OnOtherDesktop` | 已做：规矩同系统的 Alt+Tab |
| 72 | 自己的普通窗口列，浮层不列 | `Shell/OpenWindows.cs` `Switchable`（浮层是工具窗） | 已做 |
| 73 | 宽高 ≥ 100 点；读得慢的 App 跳过 30 秒 | — | 不适用：列的时候不问别的程序 |
| 74 | 状态：露着 / 已最小化 / 已隐藏 / 在别的桌面 / 没有窗口 | `Core/SwitcherRules.cs` `SwitcherState` `StateName` | 已做三种，另两种不适用 |
| 75 | 顺序：露着的按最近用过，其余按 App 最近被激活；最小化的分档 | `Core/SwitcherRules.cs` `Ranks` `RecentApps` `Ordered`；`Shell/OpenWindows.cs` `Track` `Ordered` | 已做；先后自己记（§2 第 17 条） |
| 76 | 按 App 分组 | `Core/SwitcherRules.cs` `Grouped` | 已做 |
| 77 | 一开始选哪张 | `Core/SwitcherRules.cs` `InitialSelection`；`WindowSwitcherHost.cs` `Trigger` | 已做 |
| 78 | 筛选：别的桌面、别的屏（看中心）、最小化「不列」；不列的 App 列之前就去掉 | `Core/SwitcherRules.cs` `Keeps`；`Shell/OpenWindows.cs` `List` | 已做 |

### 窗口切换器 · 样式和排法（H14 H15）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 79 | 四周 10、顶上 26、间距 4、90% × 80%、屏正中；排不下的不画、也选不到 | `Core/SwitcherLayout.cs` `Padding` `Header` `Spacing` `WidthShare` `HeightShare`；`WindowSwitcherHost.cs` `Plan`；`WindowSwitcherPanel.cs` `Open` `Place` | 已做 |
| 80 | 顶上一行：App 图标 16 + 名字，半粗、居中 | `WindowSwitcherPanel.cs` `Describe` | 已做 |
| 81 | 缩略图：宽按比例夹在 80…260，卡片四周 6，标题一行带 14 的图标 | `Core/SwitcherLayout.cs` `Thumb` `Card`；`WindowSwitcherPanel.cs` `Card` | 已做（标题 12 号，行高 16；mac 11 号、15） |
| 82 | 大小：小 100、中 140、大 200，自动 200 起每次缩 1 到 90；都放不下再每次缩 4 到 60 | `Core/SwitcherLayout.cs` `Height` `Plan` `Rows` | 已做 |
| 83 | 图标样式：48 / 64 / 96，自动每次缩 4，最小 32；最下面一行标题 | `Core/SwitcherLayout.cs` `IconSide` `IconPlan`；`WindowSwitcherPanel.cs` `IconCell` | 已做（最下面那行标题现在从末尾截，合并后由主会话换成 clip 块建的中间截断，见 §3「并的时候」；底下那一行连缝 24，mac 19） |
| 84 | 最小化的图标 0.55、右下角 18 的小角标；合成一格右上角写几扇 | `WindowSwitcherPanel.cs` `IconCell` `Mark` | 已做（小角标是最小化的横线 / 一叠窗口） |
| 85 | 标题列表：一列列排，行宽 340 / 420 / 540，App 名和状态整个留着 | `Core/SwitcherLayout.cs` `RowWidth` `TitlePlan` `Arrange`；`WindowSwitcherPanel.cs` `TitleRow` | 已做 |
| 86 | 选中：中性高亮、圆角 6、增强对比度多一圈描边；按住连发当场到位 | `WindowSwitcherPanel.cs` `Highlight` `Select` | 已做（淡入淡出，同 mac 不滑） |
| 87 | 缩略图圆角 4 + 发丝线；角标在图的左下（高 16、左右 6、离边 4）、✕ − 在左上（圆钮 22、间距 4、按着缩一点），永远深色 | `WindowSwitcher/LiveThumbnail.cs` `SmallCorner`；`WindowSwitcherPanel.cs` `ShowBadges` `ShowTools`；`WindowSwitcher/SwitcherLayer.cs` | 已做（盖在缩略图上面，另开小窗画） |
| 88 | 截不到：控件底 + 32 的图标 | `WindowSwitcherPanel.cs` `Card` `IconOf`；`LiveThumbnail.cs` `Create`（小于 200 × 50 的当没有） | 已做 |
| 89 | 没有屏幕录制授权那一态 | — | 不适用 |
| 90 | 合成一格：只在图标样式、列所有 App 时；W 关一扇数字减一；一开始选上一个 App | `Core/SwitcherRules.cs` `Merged`；`WindowSwitcherHost.cs` `Trigger` `Remove` | 已做 |
| 91 | 入场只淡入；缩略图直接换上，不一张张淡入；收起直接收 | `WindowSwitcherPanel.cs` `Open` `FadeIn` `Vanish` | 已做（缩略图、角标这些小窗和面板同一段淡入） |
| 92 | 选中那张每 0.5 秒重截 | `WindowSwitcher/LiveThumbnail.cs` | 换做法：每张一直是活的 |
| 93 | 面板换大小滑过去 | `WindowSwitcherPanel.cs` `Place` | 换做法：当场到位 |
| 94 | 预览所选窗口：0.85、在面板下面、停 50 毫秒再换、最小化的不盖、收起时收掉 | `WindowSwitcherHost.cs` `UpdatePreview` `ShowPreview` `HidePreview` | 已做（圆角是窗口自己的） |

### 窗口切换器 · 搜索（H16）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 95 | 顶上换成搜索框，占位、放大镜 12、高 22、至少 360 宽；标题列表多出这一行，面板对着原来的中心变大 | `WindowSwitcherPanel.cs` `SwitchSearching`；`Core/SwitcherLayout.cs` `SearchMinWidth` `Arrange` | 已做 |
| 96 | 标题和 App 名，中文认拼音，好的在前；合成一格时每扇都比 | `Core/SwitcherRules.cs` `Searched` `ToLauncher`；`WindowSwitcherHost.cs` `Search` | 已做 |
| 97 | 搜着时松开不切；↩ 切、Tab ↑ ↓ 挑、Esc 先清掉；组字时归输入法 | `Core/SwitcherRules.cs` `SearchCommandFor`；`WindowSwitcherHost.cs` `StartSearch` `EndSearch`；`WindowSwitcherPanel.cs` `OnPreviewKeyDown` | 已做 |
| 98 | 没有对上的一行 28 高，↩ 响一声 | `Core/SwitcherLayout.cs` `EmptyHeight`；`WindowSwitcherPanel.cs` `Render` | 已做 |

### 窗口切换器 · 换掉系统的那一对键（H17）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 99 | 默认关；开着且插件添加着才接管；关掉、移除、退出还给系统 | `WindowSwitcher/SwitcherHook.cs` `Replace` `Sync`；`Shell/HotKeys.cs` `SyncListeners` | 已做（没有「闪退后按记账还」：进程没了钩子自己就没了） |
| 100 | 要按着的是 ⌘；列所有 App | `WindowSwitcherHost.cs` `OnSignal` | 已做（Alt） |
| 101 | 录制框拒掉 ⌘Tab 并说去哪开 | — | 不适用：Alt+Tab 到不了录制框 |

### 窗口切换器 · 设置、速查表、读屏、资源、单测（H18–H22）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 102 | 「切换窗口」一组：两行录制框、开关、「外观与窗口 ›」、页脚 | `Settings/SettingsWindow.WindowSwitcher.cs` `BuildWindowSwitcher` `SwitcherStatus` | 已做（自己一页） |
| 103 | 子页三组；随选项换的那一句 | `Settings/SettingsWindow.WindowSwitcher.cs` `BuildSwitcherWindows` | 已做（没有「没有窗口的 App」） |
| 104 | 样式是整行大卡；示意图 | `Settings/Thumbnails.cs` `Row`（`fill`）；`WindowSwitcher/SwitcherSketch.cs` `Look` `Size` `Screen` `Release` `Tucked` | 已做 |
| 105 | 认不出的值按默认；打开时读一次；导出、同步 | `Core/SwitcherOptions.cs` `Parse`；`App/Settings.WindowSwitcher.cs` `SwitcherChoices`；`Core/Sync/SettingsSyncMap.cs`；`Storage/SettingsSyncFields.cs` | 已做（十样跟 Mac，两样只在 Windows 之间） |
| 106 | 登记、搜索词；「合成一格」藏着时落到「样式」 | `Core/SettingsIndex.cs`；`Settings/SettingsWindow.Find.cs` | 已做 |
| 107 | 不列的名单，「＋」给正在运行的和选一个；页脚「比如虚拟机、远程桌面…」 | `Settings/SettingsWindow.cs` `BuildExcludedApps` | 已做（现成的那一个） |
| 108 | 速查表 14 行 | `Settings/ShortcutsSheet.cs` 的「窗口切换器」 | 已做（13 行：\` 那种走法去掉，中键写进滚轮那一行） |
| 109 | 读屏：按钮、名字、状态、「已选中」、自定义动作 | `WindowSwitcherPanel.cs` `Press` `Status` `Announce` | 换做法：动作写在帮助文字里（WinUI 没有自定义动作） |
| 110 | 缓存 40 张、空闲回收、插件移除全放 | `WindowSwitcherHost.cs` `DropPanel`；`WindowSwitcherPanel.cs` `Vanish` | 已做（活缩略图收起就撤） |
| 111 | 单测期望值 | `Tests/WindowSwitcherTests.cs` 二十个；`Tests/WhatsNewTests.cs` `PluginEntriesShowUntilAdded` | 已做（没跑） |

### 启动器搜开着的窗口（H23）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 112 | 标题、App 名、拼音；够长才搜；一行的样子、「窗口」、「切换到窗口」；不记使用、不能收藏、没有复制 | `Launcher/LauncherModel.Windows.cs` `WindowMatches`；`Core/SwitcherRules.cs` `ToLauncher` `LauncherSubtitle`；`Core/PanelFooterText.cs`；`Shell/Ui/KindTile.cs` | 已做 |
| 113 | 归有切换器的那个插件，没添加不列；「不列这些 App」里的不列 | `Launcher/LauncherModel.Windows.cs` `WindowMatches` `LoadWindows` | 已做 |
| 114 | 要授权，没有时空着；切换器开着时不列 | — | 不适用；切换器开着时照样列 |
| 115 | 每次呼出第一次要用时排一个任务列一次，列完重搜，挪过选中的留在原来那一项 | `Launcher/LauncherModel.Windows.cs` `LoadWindows` `ForgetWindows` | 已做 |
| 116 | 最多 6 行，好的在前、一样好按最近用过 | `Core/SwitcherRules.cs` `LauncherLimit` `LauncherMatches` | 已做 |
| 117 | 排在本地结果后面；没有本地结果时 60 分起的排第一行 | `Core/SwitcherRules.cs` `PlaceInLauncher` | 已做 |
| 118 | ↩：核对还在，切过去；关掉了响一声 | `Launcher/LauncherModel.Windows.cs` `RunWindow` | 已做（先切再收） |
| 119 | 单测 | `Tests/WindowSwitcherTests.cs` `LauncherPlacesWindows` `LauncherSubtitleCarriesTheState`；「再打字不重列、再呼出重列」只能手测（3947、3949） | 已做（没跑） |
