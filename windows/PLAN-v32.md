# Kitty Tools Windows 版：第三十二版方案（插件「App 快捷键」、启动器搜前台程序的菜单项）

2026-12-06。用户：「继续查找，继续对齐 macOS，直至全部完成。你可以开启多个会话」。之前又说过「所有的功能都在当前电脑实现，然后我让 Windows 的 Agent 去核对」。
mac 的插件「App 快捷键」和启动器搜前台 App 的菜单项 Windows 一直「先不跟」（PLAN-v26 §3：Windows 的程序大多没有菜单栏），这一版跟上。

**状态：审查方在 Mac 上写完了，一行没编译、没跑单测、没上机**；Windows 这边核验（编译、单测、手测 2480–2509）。交接在 `REVIEW.md`「PLAN-v32」（R142–R145），
进 0.6.0（还没发布；版本号不改，更新日志在本页 §4，主会话收进 `changelog.json`）。起点是 `claude/win-align-fc540b`，后来变基到它的 `daf96b53`（已并 PLAN-v30、v31、v34、v35），分支 `claude/win-v32-shortcuts-f4e5f1`。

## 0. 对照的 mac

- App 快捷键：0.10.0 `0e7badb0`（第 1 批：插件骨架、单独按住 ⌘、主线程外读菜单、只看的面板、设置页）、`35ec00ac`（第 2 批：点一行执行、点一下留住能搜、全局动作「显示 App 快捷键」、速查表一组）、
  `88231297`（按住的键能换成 ⌥ ⌃ ⇧、0.6 / 1 / 2 秒）、0.10.1 `c2fc5484`（第五轮体检 P1：按住期间一有按键、点按、滚轮、指针挪远就当场作废、取消在读的菜单）、
  `92a057af`（留住时编辑搜索框的组合按打出来的字认）、`5468069d`（↑↓ 时读屏说出选中的那一项）、0.10.2 改版 `ef706e0c` `82cd340f`（去卡片连续分栏、紧凑键位、子菜单小标题、
  搜到的字黄底、收起系统「移动与调整大小」、各栏依次浮现、按着 ⌘ 再按住别的修饰键只亮相关的）。最终样子：`origin/macos` 的 `AppShortcuts/`、`Settings/AppShortcutsTab.swift`、`Shell/Plugin.swift`。
- 启动器搜前台 App 的菜单项：0.10.1 `10875af2`（第五轮体检 N3）：`Launcher/MenuSearch.swift`、`LauncherModel+Search.swift` 的 `menuMatches` / `loadMenu`、`+Execute.swift` 的 `.menuItem`。
- 偏好键：`Storage/Prefs.swift` 的 `appShortcutsHold` / `appShortcutsDelay` / `appShortcutsHoldKey`；设置项 id：`Settings/SettingsIndex.swift` 的 `appShortcuts.hold` / `.key` / `.delay`；
  全局动作 `HotKeyAction.appShortcuts`（mac 在保持唤醒后面一节「App 快捷键」）。单测期望值照 `AppShortcutsTests.swift`、`MenuSearchTests.swift` 搬。

## 1. 清单

规模：小 = 一两天以内；中 = 一批里的一块。

### App 快捷键（A）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| A1 | 读前台 App 菜单栏里的快捷键：AX 读 AXMenuBar 各级菜单（四个 AXMenuItemCmd* 属性还原成 ⌘S），子菜单最多 3 层、一个菜单最多 300 项，主线程外、整次 1 秒封顶；没读完的列读到的、标「没读完」 | 没有 | `AppShortcuts/MenuReader.cs` 两路：**经典菜单**（`GetMenu` + `GetMenuItemInfoW`，文字里 Tab 后面就是快捷键，不发消息、不会被卡住的程序拖住）；没有经典菜单的走 **UI Automation**（窗口往下 4 层里找第一个菜单栏、跳过标题栏的系统菜单栏，读已经建好的菜单项的 Name、AcceleratorKey）。两路合起来去重（Core `MenuText.Merge`），快捷键写法统一成「Ctrl+Shift+S」（Core `MenuText.Accelerator`：认 Strg / Umschalt 这些别的语言的写法，两段式「Ctrl+K, Ctrl+S」写成两段）。线程池上跑，UIA 要 MTA、连接 / 一次调用设时限，整次 1 秒；层数、项数同 mac | 中 |
| A2 | 单独按住 ⌘ 一会儿弹出（默认 1 秒；能换 ⌥ ⌃ ⇧，0.6 / 1 / 2 秒）；0.3 秒起读菜单；按住期间按了键、点了鼠标、滚了滚轮、指针挪出 30 pt 当场作废（P1）；到点再确认一遍（那个键还单独按着、鼠标键没按着、前台没换、没切桌面、不是本 App、截图框选 / 状态屏 / 启动台没开、没在「按 App 停用快捷键」里停了它、没开着安全输入） | 没有 | **默认按住 Ctrl**（能换 Alt、Shift、Win），时长同 mac。键盘用现成的 Raw Input（`ModifierTapListener.RawKey`：只听不拦、滤掉程序发的键）喂 Core `ModifierHold`（同 mac 的状态机，多一个「按了普通键」的作废）；按住期间另挂一个**低级鼠标钩子**（只看、不拦，到点或作废就摘），按键、鼠标键、滚轮、挪出 30 DIP 当场作废、取消在读的。到点确认的几样同 mac（安全输入换成：不是任务栏 / 桌面、不是全屏游戏）。按的是 Alt / Win / Shift 时，弹出来那一刻敲一下没分配的 vkE8：不然松开 Alt 选中菜单栏、松开 Win 开开始菜单、单按 Shift 切输入法 | 中 |
| A3 | 面板（0.10.2 改版后）：顶上图标、名字、多少个快捷键、搜索框；不画卡片、连续分栏（组可以接到下一栏，栏顶写「续」，栏间发丝线，栏宽按最长一行量），子菜单起一行小标题、下面缩进带引导线；修饰键次要色、主键主色对成一列；各栏依次浮现；读不到 / 没有 / 没读完 / 搜不到各一句话 | 没有 | `AppShortcuts/AppShortcutsWindow.cs`，外壳同选状态的面板（亚克力、置顶、不进 Alt+Tab、鼠标所在屏中央）。排版是 Core `AppShortcutsLayout`（照 mac `AppShortcutsLayout` 逐行搬：`Flow` 的二分、「续」、栏底不留光杆组名和小标题、组尾不只剩 1 条，尺寸换成 DIP）；修饰键写成「Ctrl+Shift+」次要色、主键 SemiBold；各栏依次淡入（每栏晚 22 ms）。**mac 收起系统「移动与调整大小」那一段 Windows 不做**（没有系统往每个程序菜单里加的子菜单） | 中 |
| A4 | 弹出来时不拿键盘：按着 ⌘ 再按别的键照常给 App、面板收起；按着 ⌘ 再按住 ⇧ ⌥ ⌃ 只亮带它们的行；松开、点外面、切 App / 桌面收起。点一行执行（AXPress，按位置找回去、标题对得上才按）；点面板别处留住：拿键盘、能搜（标题、子菜单、菜单名，中文认拼音）、↑↓、↩、Esc 先清空再收起；留住时按列表里有的 ⌘ 组合执行那一项，编辑搜索框的照常 | 没有 | 弹出用 WS_EX_NOACTIVATE + SW_SHOWNOACTIVATE（同复制即译的浮窗）；点外面由同一个低级鼠标钩子看（点在面板上交给面板）；点面板别处 = 去掉不激活、拿前台和键盘（这一下是用户点的，系统让它当前台）。执行：**经典菜单先发 WM_INITMENU / WM_INITMENUPOPUP 让程序更新这一刻灰不灰，灰着的不执行（「现在用不了」），再 PostMessage WM_COMMAND**；UIA 的调 Invoke。留住时执行之前先把前台还给那个程序。留住时按 Ctrl / Alt 组合执行列表里的那一项，Ctrl+A / C / V / X / Z / Y、Ctrl+退格 / 方向键这些照常给搜索框（Core `EditsText`），Ctrl+W 收起；Ctrl+Alt 一起对不上时照常给搜索框（AltGr 打字）；↑↓ 时读屏说出选中的那一项 | 中 |
| A5 | 全局动作「显示 App 快捷键」（默认没设；菜单栏、启动器、主界面里也有）：直接打开成留住的样子，再按收起，还在读时再按 = 不要了 | 没有 | 全局动作 `appShortcuts` **加在 `HotKeyDefaults` 表的最后**，归 App 快捷键插件；托盘、主界面跟着 Core `ActionSections` 新的一节「App 快捷键」（保持唤醒后面），启动器内置动作一行（收起启动器、前台还回去之后读），速查表一组。从托盘、主界面点的（前台是任务栏或本 App）用最后一个外部程序（`HotKeyBlocker.LastAppWindow`） | 小 |
| A6 | 插件：全部插件页一张卡（要辅助功能授权）、设置页（按住一个键叫出来、按哪个键、按住多久；缺授权时最上面一组「权限」）、移除；添加不跟着同步 | 没有 | 照保持唤醒：`Feature.AppShortcuts`、全部插件一张卡、`Settings/SettingsWindow.AppShortcuts.cs` 三行 + 移除；**Windows 不用另外授权**，没有「权限」组。按不按住、按多久和 mac 互认同步；按哪个键两边的键不一样，只在 Windows 之间；添加没添加只在 Windows 之间（同保持唤醒） | 小 |

### 启动器搜前台程序的菜单项（L）

| # | mac 做了什么 | Windows 现在 | 怎么做 | 规模 |
|---|---|---|---|---|
| L1 | 插件添加着时，启动器能搜呼出前那个 App 的菜单项（没快捷键的也收）：打字够 2 个字才读，读一次留半分钟，读的时候先用上一回的、读完重搜；标题认拼音，路径里的词要和标题里的词一起打；最多 5 行，排在本地结果后面、浏览历史前面，没有本地结果时排到兜底后面（不当默认选中的第一行）；行首是 App 图标、副标题「App › 菜单 › 子菜单 · ⌥⌘T」、右侧「菜单项」、主动作「执行」 | 没有 | Core `MenuSearch`（`Rows` / `Matched` / `Place`，期望值照 mac `MenuSearchTests`）+ `Launcher/LauncherModel.Menus.cs`；对着的是呼出启动器之前的前台窗口（`OverlayHost.PasteTarget`）；新的结果种类 `LauncherKind.MenuItem`（**加在枚举最后**）：家族色键盘橙、图标是那个程序的 exe 图标 | 中 |
| L2 | ↩：收起启动器、切回那个 App，按位置找回去 AXPress；菜单变了、用不了刘海岛说一声；不记使用 | 没有 | 收起启动器（前台还回去），`MenuReader.PressAsync`；找不回 / 用不了底部轻提示说一声（同面板）；`MenuItem` 不记使用、不能收藏 | 小 |

## 2. 替用户定的

1. **默认按住 Ctrl**（mac 默认 ⌘）：Windows 上和 ⌘ 对应的快捷键修饰键是 Ctrl；能换 Alt、Shift、Win（mac 能换 ⌥ ⌃ ⇧）。按哪个键只在 Windows 之间同步（mac 的 ⌘ 在 Windows 上没有对应，同全局快捷键）；导出文件里用 Windows 自己的键名 `appShortcutsWinHoldKey`（mac 读到不认识的键丢掉，不会把 Ctrl 读成 ⌃）。
2. **按的是 Alt / Win / Shift 时，弹出来那一刻敲一下没分配的 vkE8**：不敲的话松开 Alt 会选中前台程序的菜单栏、松开 Win 会打开开始菜单、中文输入法里松开 Shift 会切中英文。按得不够久就松开（没弹出来）照常是单按，设置页那一行写明。
3. **有经典菜单的程序不再问 UI Automation**（经典菜单读得全、不会被卡住；UIA 那边只多一份同样的顶层菜单名）；结果照样过一遍去重（`MenuText.Merge`），两路都读到的情况以后出现了也不会重复。
4. **浏览器和 Electron 的窗口不读菜单**（`Chrome_WidgetWin_*`、`MozillaWindowClass`）：问一次 UI Automation 它们就为我们一直开着辅助功能（变慢，同截图识别元素 PLAN-v26 S6 的取舍），它们也大多没有菜单栏；面板说「这个程序没有能读的菜单」。
5. **WPF、WinUI、Office 功能区这类菜单要打开才建出来的程序**：只读得到顶层菜单名，算「没有能读的菜单」（不去打开菜单：会闪一下、会动到对方的状态，同 mac「只读、不点菜单」）。
6. **AccessKey（菜单开着时按的那个带下划线的字母）不算快捷键、不收**：它只在菜单打开时有用，按住 Ctrl 时列它会让人以为是全局的组合。
7. **执行经典菜单项前先发 WM_INITMENU / WM_INITMENUPOPUP、灰着的不执行**（mac 的 AXPress 由 App 自己定能不能用；WM_COMMAND 不经过这一道，不先问的话会在没东西可粘贴时也发「粘贴」）。发这两个消息用 SendMessageTimeout（300 ms、对方卡住不等），在线程池上。
8. **以管理员身份运行的程序**：读得到经典菜单（不发消息），执行时系统不让我们发消息（UIPI）——底部说「现在用不了」。面板照常弹（让人看得到快捷键）。
9. **按住时跳过任务栏、桌面**（`Shell_TrayWnd`、`Progman`、`WorkerW` 这些读不到菜单）；mac 的访达桌面有菜单栏，Windows 的没有。从托盘、主界面打开时用最后一个外部程序（mac 从菜单栏点时前台还是那个 App）。
10. **全屏游戏时不弹**（同 设置 › 快捷键「全屏游戏时停用快捷键」的那道检查）：mac 那边对应的是「开着安全输入时不弹」，Windows 没有安全输入。
11. **面板出现在鼠标所在屏中央**（mac OverlayPanel 默认的位置）；不跟启动器、剪贴板面板的「面板位置」设置。
12. **启动器里菜单项的「执行」不切回再等**：收起启动器时前台已经还回去了（`OverlayWindow.HideOverlay` 同步还），紧接着发 WM_COMMAND / Invoke；mac 是「不在前台就先切回去」。

## 3. 不跟的、没做的

- **收起系统「移动与调整大小」**（mac 改版 C2）：Windows 没有系统往每个程序菜单里加的子菜单。（Windows 的窗口贴边是 Win+方向键，不在菜单里。）
- **辅助功能授权、「权限」组、授权变了重挂监听**：Windows 读菜单、Raw Input、低级钩子都不要授权。
- **读屏**：mac 用刘海岛播报「App 名，N 个快捷键」、↑↓ 说选中的；Windows 用 UIA 通知事件（`RaiseNotificationEvent`），讲述人真机没走（同 PLAN-v26 §3 那条「读屏念出选中的那一项」）。

## 4. 更新日志（主会话收进 0.6.0 的 `changelog.json`）

- `feat` 新插件「App 快捷键」：在任何程序里单独按住 Ctrl（能换成 Alt、Shift、Win）一会儿，弹出它菜单里的全部快捷键，按菜单分组；点一行直接执行，点一下搜索框能留住、打字搜；也能在快捷键页设一个组合打开。读得到经典菜单栏和大部分 WinForms、Qt 程序的菜单
- `feat` 启动器：添加了 App 快捷键插件后，打字也搜得到当前程序的菜单项（没有快捷键的也算），Enter 切回那个程序执行
