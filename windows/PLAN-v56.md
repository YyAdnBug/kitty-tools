# Kitty Tools Windows 版：第五十六版方案（鼠标按键、平滑滚动、保持唤醒自动停、睡眠关蓝牙）

2026-12-23。`PLAN-v47.md` 的「input」块：mac 更新日志 0.12.0 第 22 23 26 38 52 55 59 81 82 条，加上 0.11.0 第 38 条（鼠标的中键、侧键能设成快捷键，Windows 一直没跟）。

**2026-12-25 在 Windows 上编过、单测全过、核过一遍**，改了什么、哪些没测在 `REVIEW.md`「PLAN-v47」的核验结果；下面是当时写的：
**状态：审查方在 Mac 上写的，一行没编译、没跑单测、没上机。** 分支 `claude/win-v47-input`（从 `claude/win-v47` `d20f762e` 切），规格三个提交（`f0228067` `5896f633` `3e5955e3`），代码四个：
`333ddc6b` 鼠标按键整段，和平滑滚动共用一个鼠标钩子；`cb2c5a71` 平滑滚动六项、设置登记、英文；`eb37613b` 保持唤醒自动停、睡眠关蓝牙改字、截图自检；`01d43064` 两处收尾；本页是最后一个。
没有 .NET，能查的另写小脚本查过：平滑滚动那套公式的单测期望值用 Python 照公式算过一遍；clip 块那套静态检查（同名变量、缺 `using`、参数个数、成员在不在）只剩认得出的误报；锚点各挂一次；英文没有漏翻、没有重复的键；代码写完后对着规格从头读过。
类型转换、可空、XAML 运行时的问题这样查不出来，**照旧先编译**。REVIEW 号 R313–R320，手测 3950–4009。

- **对照的 mac**：鼠标按键 `2a1142d5` → `1f7e96d4`；平滑滚动 `d59a20eb` → `5106674f` → `21a5effd` → `4f332c22` → `5367d9a3`；保持唤醒 `71ee1c3a` → `57a57ac7` → `06d08b14`；睡眠关蓝牙 `f3b411bc` → `ade3af1f` → `66785efd`。现在的样子以 `f50c5fbe`（0.12.0）为准。
  逐条的数、文案、期望值抄在 `reference/mac-0.12/f-input.md`（下面简称「规格」，F1–F12、S1–S13、K1–K7、B1–B4）。
- **对照的 Windows**：`claude/win-v47`（0.6.0 + 共用底子）。路径相对 `windows/`；`KittyTools/` 省掉，`Core/` = `KittyTools.Core/`，`Tests/` = `KittyTools.Tests/`。

## 1. 逐条对照

| # | mac（提交、日志号） | Windows 原来 | 怎么做 | 规模 | 交接 |
|---|---|---|---|---|---|
| I1 | **鼠标按键**（`2a1142d5`，0.11.0 第 38 条）：设置 › 快捷键 多一组，给中键、侧键（能带修饰键）设一个动作或启动器命令；只吞设了的那一下 | 没有 | **照做**。规则搬到 `KittyTools.Core`（单测期望值照 mac）；低级鼠标钩子和平滑滚动合成一处，不依赖平滑滚动插件开着，两样都没用时不装 | 大 | R313 R314 R315 |
| I2 | **发送快捷键、系统动作**（`1f7e96d4`，26） | 没有 | **照做**。「发送快捷键」录一个组合、发给前台程序；系统动作六种换成 Windows 的九种（§2 第 2 条） | 中 | R314 R315 |
| I3 | **平滑滚动页多一行「鼠标按键 ›」**，设置里搜「按键映射」「侧键映射」找得到（`1f7e96d4`，38） | — | **照做**。mac 键位映射页也有一行，那个插件用户定过不跟 | 小 | R315 |
| I4 | **高分辨率滚轮**（`d59a20eb`，52） | delta 不是 120 的整数倍就当触控板：这种鼠标不平滑、也不反向 | **照做，换个认法**：看此刻有没有手指搭在触控板上（Raw Input），再加上松手后那串惯性；mac 按发送设备认 | 中 | R316 |
| I5 | **停用按指针下面的 App 算**（`5106674f` `4f332c22`，55） | 按前台 | **照做**。远程桌面、虚拟机的窗口里，和这台电脑正被远程桌面连着时，只反向不平滑 | 中 | R316 |
| I6 | **别的滚轮工具先看到原来那一格**（`21a5effd`，59） | 抢在它们前面 | **照做**：回调里先叫后面的钩子，它吞了就不管 | 小 | R313 |
| I7 | **按住修饰键滚快 4 倍 / 滚慢 4 倍，能关加速，左右能照系统**（`5367d9a3`，81） | 按着 Ctrl、Alt 都是临时不平滑，没得选；Win 不管 | **照做**。⌥ 换成 Alt，⌃ 换成 Win，⌘ 换成 Ctrl（固定交给程序），理由在 §2 第 9 条 | 中 | R317 |
| I8 | **写出拨一格滑几秒、起步更柔和**（`5367d9a3`，81 82） | 第一帧就是最大的一步 | **照抄**公式、常数、期望值 | 小 | R317 |
| I9 | **帧率跟着屏幕**（`5106674f`，55 末尾） | 固定每秒 120 帧 | **照做**：跟拨滚轮的那块屏，夹在 60–240 | 小 | R317 |
| I10 | **保持唤醒自动停**（`71ee1c3a` `57a57ac7` `06d08b14`，22）：锁屏、低电量模式、电量低于设定值 | 没有 | **照做**，低电量模式换成节能模式 | 中 | R318 |
| I11 | **睡眠关蓝牙：醒来把睡前连着的外设逐个连回**（`f3b411bc` `ade3af1f` `66785efd`，23） | 醒来只打开蓝牙 | **做不到**，没有公开的办法；说明里写清现在会怎样 | 小 | R319 |
| I12 | 四样的设置页、介绍页、搜索词对着 0.12.0 整个再过一遍 | — | 行、话、顺序、搜索词改齐；插件页的外形归 settings、calm 块 | 小 | R315 R317–R319 |

**不跟 / 做不到的**（§6 写进 MAC-DIFF）：
- **醒来逐个连回蓝牙外设**：公开接口里没有「连上这个已配对的键盘 / 鼠标」。`Windows.Devices.Radios` 只管整个蓝牙开关；`GattSession.MaintainConnection` 是给程序自己读写的低功耗设备用的，文档没说管得到键盘鼠标这类输入设备；经典蓝牙的键鼠由它自己发起重连。
  现在的行为是打开蓝牙，键盘鼠标自己连回来（多半动一下就连上）。
- **远程控制软件注入的滚轮「只反向」**：mac 按发出这一下的进程认。Windows 的钩子只知道「是注入的」，不知道是谁发的，和自动化工具、鼠标驱动、我们自己发的帧分不开，照旧原样放过（不平滑、不反向）。系统自带的远程桌面看得出来，照做了。
- **帧上不带修饰键**：mac 发出去的每一帧能清空修饰键。Windows 上程序读到的就是此刻真按着的键，没有公开办法去掉：滑到一半按下 Ctrl 就停掉（不然变成缩放），按着 Alt / Win 滑的那几帧程序看得见 Alt / Win。
- 「辅助功能」授权那几句（去授权、授权显示给了却接不住）：Windows 不要授权，只留「装不上鼠标钩子」一句。
- 按下、拖动、抬起三样里的「拖动」：Windows 拖动没有单独的消息，指针照常走，吞按下和抬起就够。
- 键位映射（插件不跟）；iPhone 镜像、通用控制、妙控鼠标、系统启动台一格一页：Windows 上没有。
- 睡眠关蓝牙「权限」组的页脚（手表解锁、查找网络）：苹果自家的功能。

## 2. 替用户定的

**要用户看一眼的是第 2、9 条**（系统动作换成什么、修饰键怎么换），别的照这样做就行。

鼠标按键：
1. **能设的是中键和两颗侧键**。Windows 只给这三颗发消息；更多的键（比如鼠标侧面的一排）由鼠标驱动翻译成键盘按键，录的时候会说「这一下是键盘按键 X」，到上面对应的动作那一行直接录它。能加按 Ctrl、Alt、Shift、Win，写成「Alt+侧键 4」。
2. **系统动作怎么换**：

   | mac | Windows | 发的是 |
   |---|---|---|
   | 静音 / 取消静音 | 静音 / 取消静音 | 静音键 |
   | 系统截图：选区 | 系统截图：选区 | Win+Shift+S |
   | 系统截图：整个屏幕 | 系统截图：整个屏幕 | Win+PrtScn（存进「图片 › 屏幕截图」） |
   | 截图和录屏选项（⇧⌘5） | 打开系统的截图工具 | 直接打开截图工具，它没有对应的键 |
   | 切换全屏（⌃⌘F） | 切换全屏（F11） | F11：浏览器、资源管理器这些认，不是每个程序都认 |
   | 调度中心 | 任务视图 | Win+Tab |
   | （没单列，录 F11 就行） | 显示桌面 | Win+D |
   | （没单列，录 ⌃← / ⌃→ 就行） | 切换到左边 / 右边的桌面 | Ctrl+Win+← / → |

   多出来的三样：mac 上用「发送快捷键」录就行，Windows 上带 Win 的组合系统先拿走、录不到，所以直接放进菜单。
3. **发快捷键时，按着的修饰键先松开、发完再按回去**。设的是「Ctrl+侧键 4 发 Alt+←」时，前台只收到 Alt+←；按着 Ctrl 不放再点一下还认得出。按着 Alt、Win 点的，松手时不亮菜单栏、不弹开始菜单。
4. **按谁让出**：指针下面那扇窗口的程序在「在这些应用里停用」里，或者是自带的虚拟机、远程桌面，就整次放过去。商店应用、浏览器的窗口外面一层和里面一层可能是两个程序，任一个停用都算。
   只停了某几个快捷键的程序，只让出设成那几个动作的键；启动器命令、发送快捷键、系统动作跟「全部」走（同 mac）。
   全屏游戏在前台、指针也在它上面时让出，跟着「全屏游戏时停用快捷键」那个开关。
5. **在我们自己的窗口上按也归我们**（设置窗、面板上按侧键照样做）。
6. **注入的鼠标键也认**：有的鼠标驱动自己注入侧键。
7. **「添加别的键…」等着按的时候，按左右键就算结束**（mac 是点到别处才停）：左右键本来就不能设，点到哪里都不会有别的意思。
8. **不同步**（同 mac，跟着这台电脑的鼠标）。导出时用 Windows 自己的键名 `mouseButtonWinBindings`：修饰键的编码、快捷键的键码、动作都和 mac 对不上，互相读到了都不认。

平滑滚动：
9. **修饰键怎么换**：Ctrl 固定交给程序，因为 Windows 上「Ctrl + 滚轮」就是缩放，和 mac 的 ⌘ 一样；Shift 照样平滑、由程序自己左右滚；**Alt、Win 各自能选**临时不平滑（默认）、滚快 4 倍、滚慢 4 倍。
   设置存的还是 mac 的两个键（⌥ 那个给 Alt，⌃ 那个给 Win），两边同步得上。「按住 Win 时」的第一项也写「临时不平滑」：mac 那里写「交给 App（缩放这类）」，是因为 ⌃ + 滚轮在 mac 上是系统的缩放。
10. **「快速拨时滚得更远」的意思换了**：mac 有滚轮加速，拨快了一格滚得更远；Windows 不给鼠标滚轮加速，只是有的鼠标拨快了把几格并成一下发。开着（默认）照着滚，关掉后一下只滚一格。小字照 Windows 的写。
11. **帧率按拨滚轮的那块屏**（mac 取最快的那块），夹在每秒 60–240 帧，同一块屏 10 秒内不重查：换了刷新率、刚醒来都跟得上，不用另听通知。
12. **认触控板的两个时间**：150 毫秒内有手指搭着，或者离上一个触控板滚轮不到 250 毫秒，都算触控板。前者管手指在动的时候，后者管松手后的惯性。正好是 120 整数倍的，不是紧接在触控板那一串里就算鼠标（精确式触控板默认发 1 起步的小数目，偶尔才凑得出一个整数倍）——**触控板这一半没有真机数据，看 R316 ①**。
    笔记本上很老的触控板、键盘中间的指点杆，驱动把它们当鼠标报上来，会一起被平滑和反向（发整格的那种以前就是这样）。
13. **这台电脑正被远程桌面连着时只反向、不平滑**：送来的滚轮对面已经平滑过。人回到电脑前就恢复。
14. **自己的窗口照常平滑**，不看停用名单。全屏游戏、放映只在指针就在它上面、它又在前台时算停用。
15. **「方向」只有一种说法**，ⓘ 多一句：新一点的 Windows 11 自己也能改滚动方向，两边都反过来就等于没反。mac 按系统的「自然滚动」开没开说两种话，Windows 读不到各只鼠标此刻是哪种。

保持唤醒：
16. **低电量模式换成节能模式**（24H2 以前叫节电模式），同样只在没接电源时算。台式机没有电池，电量和节能模式都不看；接没接电源读不出来的，当成接着（宁可不停）。
17. **锁没锁只看会话锁**（Win+L、自动锁屏），屏幕熄了不算锁。
18. 「自动停」的 ⓘ 里，合盖那句照 Windows 写（看 设置 › 系统 › 电源 里「合上盖子时」），另说一句节能模式的旧名字。

睡眠关蓝牙：
19. **不主动连设备**，两份 ⓘ 的最后一句换成：键盘、鼠标自己连回来，要几秒到几十秒；耳机、音箱连不连由系统决定，Kitty Tools 不去连。

其他：
20. **低级鼠标钩子全 App 只有一处长期装着的**，线程优先级最高，每分钟、醒来、解锁各换一个新的：Windows 发现钩子回得慢会把它悄悄摘掉、不通知程序，换新的就是检查。框选、录制、状态屏那几处是用时才装、用完就摘的，不并进来。
21. **日志**只记哪颗键、哪一种、哪个动作，不记发的组合、启动器命令的编号（脚本的编号里带路径）、程序名。

## 3. 交接（REVIEW「PLAN-v56」，审查方在 Mac 上写的，没编译）

**核验顺序**：R313 → R314 → R315 → R316 → R317 → R318 → R319 → R320。每条照 `AGENTS.md`「每一批的流程」和自查清单。
**设置项**：Shared +7（137 → 144），C 组没变（26）；另有一个不同步的 `MouseButtonBindings`。**没有迁移**（`Settings.Version`、库都没动），没有新依赖，没往 `NativeMethods.txt` 加名字（新的系统接口是各文件自己的 `[LibraryImport]`），没用热键号，字形表没加新的。
**日志**（全都不带程序名、标题、路径）：
- `mouse-buttons.start / stop / hook-failed / run button= kind= [action=] / fullscreen-swallowed / send-failed`；
- `smooth-scroll.start / stop / hook-failed / touchpad-failed on= error= / first-wheel from=touchpad|notched|hires delta= horizontal= / frames-failed`；
- `keep-awake.start power-notifications= paused= / auto-stop reason= session= / begin-refused reason=`，别的 `keep-awake.*`、`brightness.*`、`bluetooth-snooze.*` 照旧。

### R313（I1 I6）鼠标钩子合成一处
- 改了什么：新文件 `Shell/MouseHook.cs`（钩子线程 `kitty-mouse-hook`、触控板的 Raw Input、「指针下面是哪个程序」）；`SmoothScroll/ScrollHook.cs` 里原来的钩子拿掉，只剩判断和发帧；`Shell/ShellRuntime.cs` 启动、功能开关变了、设置变了三处叫 `MouseButtonsHost.Apply()`。谁要用谁 `MouseHook.Want(…)`，都不要了钩子摘掉、线程退出。
- 先核对：
  ① 平滑滚动没添加、一颗鼠标键都没设时，**一个钩子都没有**（日志没有 `smooth-scroll.start`、`mouse-buttons.start`；截图自检里有一行 `ui-snapshots v56 mouse-hook=False`）；只开一样时另一样不受影响，关掉一样时另一样照常；
  ② 回调第一句就是 `CallNextHookEx`，后面的钩子回了非 0 就不再管那一下：先装一个别的滚轮工具对一遍；
  ③ 换新钩子在钩子线程自己的消息里做（先装新的、再摘旧的），中间不会漏、也不会一格算两遍；
  ④ 装钩子时界面线程最多等 2 秒（线程起来就回），平常是几毫秒，启动时间不该多出来；
  ⑤ 触控板的 Raw Input（用途页 0x0D、用途 0x05）登记在一扇只收消息的窗口上，**每个进程每种设备只能登记给一扇窗口**，别处现在没有登记这一种；`smooth-scroll.touchpad-failed` 平常不该出现；
  ⑥ 1000 Hz 以上的游戏鼠标一直晃：每个移动事件都过一遍回调，量一下 CPU。
- 要你们做：编译；手测 3950、3969、3983、3988、3989。

### R314（I1 I2）鼠标按键：规则和执行
- 改了什么：新文件 `Core/MouseButtons.cs`（键、目标的写法、列表、成对、让出、橙字、系统动作）、`Shell/MouseButtonsHost.cs`（哪一下归我们、做什么）；`Shell/Paster.cs`（`Keyboard.SendChordThrough`、`TapUnassigned`、`IsExtended`）；
  `Shell/HotKeys.cs`（热键停着时鼠标键也停，`SyncListeners` 末尾）；`Core/HotKeyRules.cs`（补 PageUp、PageDown、Home、End、Insert、PrtScn 六个键名，以前显示「VK24」这样的；老写法照样读得进）。
- 先核对：
  ① 按下时吞掉的那一下，抬起也吞；没设的、修饰键对不上的整次放过，程序收到的是完整的一对；
  ② `SendChordThrough` 一次 `SendInput` 发完：按着的修饰键抬起 → 组合 → 按回去。发完马上打字正常，没有哪颗修饰键一直算按着；**读状态和发出去之间正好松手的话会卡住那一颗**（再按一下就好，注释里写了），真碰上了告诉我；
  ③ 带 Win 的几个组合（Win+Tab、Win+D、Win+Shift+S、Win+PrtScn、Ctrl+Win+方向键）用 `SendInput` 发得动；
  ④ `SnippingTool.exe`：Windows 11 是商店应用的别名，Windows 10 在 System32，两边都打得开；
  ⑤ 锁屏在另一个桌面，钩子收不到那里的鼠标：没另外挡，真机按一下确认；
  ⑥ 前台是管理员窗口时收不到，写在 ⓘ 里。管理员窗口在**后面**、指针停在它上面按时归谁，文档没说清，记一下。
- 要你们做：单测 `MouseButtonsTests`（12 个）、`HotKeyRulesTests.NamedKeysRoundTrip`；手测 3951–3965。

### R315（I1 I2 I3 I12）鼠标按键：设置、速查表、搜索、英文
- 改了什么：新文件 `Settings/SettingsWindow.MouseButtons.cs`、`App/Settings.Input.cs`（这一块的 8 个设置）、`Core/L10n/L10nTable.Input.cs`、`App/UiSnapshotProbe.Input.cs`；`Settings/SettingsWindow.cs`（录制框认这一种，8 处小改）、`Settings/SettingsWindow.HotKeyBlock.cs`（停用名单的页脚多一句）、
  `Settings/ShortcutsSheet.cs`（全局动作那一行多写鼠标键）、`Core/SettingsIndex.cs`（搜索）、`Storage/ArchiveService.cs`（导出导入）；这一块七个同步的键也登记在 `Core/Sync/SettingsSyncMap.cs`、`Storage/SettingsSyncFields.cs`。
- 先核对：
  ① 「添加别的键…」：录的时候热键停着，鼠标键整个放过去，设置窗自己在按下时收中键、侧键（`TakesMouseButton`，排在「侧键 4 = 返回上一页」前面）；
  ② 菜单有上百项（各节动作 + 系统 + 启动器命令），第一次打开卡不卡、够不够长、滚得动；分组的小标题是点不了的一项，讲述人念得出它是标题就行；
  ③ 选了「发送快捷键」后录制框出现、焦点进去；选完别的，焦点回到这一行的菜单按钮；
  ④ 设置里指着自己的脚本、这次开机还没打开过启动器时：先显示「现在用不了」，后台读完脚本会自己变回来；
  ⑤ 最上面的橙字每次设置窗拿到焦点时重看一遍正在跑的程序。
- 要你们做：单测 `SettingsIndexTests` `SettingsDiscoverabilityTests` `SettingsSyncTests`（144 / 26）`ArchiveInteropTests` `L10nTests`；出图用 `KITTY_SNAPSHOT_ONLY=settings-v28,settings-v56`（只写后一个开不了设置窗，settings 块并进来以后就行），四页各一张；手测 3950、3953、3955–3958、3966–3968、4001–4006。

### R316（I4 I5）平滑滚动：认滚轮、按指针停用
- 改了什么：`Core/ScrollSmoothing.cs`（`WheelOrigin`、`Decide`、`IsExcluded`）、`SmoothScroll/ScrollHook.cs`、`SmoothScroll/SmoothScrollHost.cs`；`REVIEW.md` R137 问的「触控板的 delta 是不是 120 的倍数」现在不影响结果，但仍要真机看。
- 先核对（**没见过真机的地方数这一条最多**）：
  ① **精确式触控板的滚动进不进低级鼠标钩子、delta 多少、带不带注入标记，微软的文档都没写**。重新打开 Kitty Tools，先别碰鼠标滚轮（每种只记第一次），两指滑几下看日志：`first-wheel from=touchpad` = 认对了；一行都没有 = 根本不进钩子，也对；**写成 `from=hires` 或 `notched` = 认错了**，触控板会被多平滑一遍，把那几行发过来（多半是 Raw Input 没来，或者两个时间短了，改 `WheelOrigin.TouchWindow` / `StreakWindow` 两个数）；
  ② 高分辨率滚轮的鼠标（MX Master、G502 自由滚动）：日志 `from=hires`，滚多远、反向都对。它和触控板交替用时各管各的；
  ③ 「指针下面是哪个程序」在钩子回调里查，没见过的进程当场查一次、记 10 秒；商店应用（外壳 + 内核两个进程）、浏览器都认得出；
  ④ `SM_REMOTESESSION` 在远程桌面连上、断开、回到本机时跟得上；
  ⑤ 指针在后面的窗口上、前台是全屏放映或远程桌面时，后面的照样平滑（两块屏才试得出）。
- 要你们做：单测 `SmoothScrollTests` 里 `OnlyMouseWheelsAreSmoothed` `HiResWheelIsSmoothed` `OriginTellsTouchpadFromHiResWheel` `ExcludedAppsStillReverse` `ExcludedPrograms`；手测 3970–3975、3984、3985，旧的 2430–2457 照 §4「平滑滚动」末尾那几处改动再走一遍。

### R317（I7 I8 I9）平滑滚动：修饰键、加速、左右、曲线、帧率
- 改了什么：`Core/ScrollSmoothing.cs`（`WheelModifierAction`、`ScrollMotion` 两级缓动）、`SmoothScroll/ScrollHook.cs`（`FrameSecondsAt`、`Tick`）、`Settings/SettingsWindow.SmoothScroll.cs`（新四行、小字、ⓘ、组序）、`Core/PluginCatalog.cs`（介绍页两条）。
- 先核对：
  ① 滑着时按下 Ctrl：当场停，不缩放；
  ② 「按住 Alt 滚快」时每一帧 Alt 都按着：VS Code 自己把 Alt + 滚轮当成滚得更快，两边叠起来会很快；Photoshop 的 Alt + 滚轮是缩放。这类程序放进「在这些程序里停用」，或者把那一项选回「临时不平滑」；
  ③ 按着 Alt / Win 滑完松手：菜单栏不亮、开始菜单不弹；
  ④ 帧率：144 / 165 Hz 的屏上看着更顺，`EnumDisplaySettings` 读到 0 或 1（默认）时按 60；高刷屏上滑着时量一下 CPU；
  ⑤ 起步不该让人觉得慢半拍：第一帧当场就发，只是小一点。
- 要你们做：单测 `SmoothScrollTests` 其余的；手测 3976–3982、3986、3987。

### R318（I10）保持唤醒自动停
- 改了什么：`Core/KeepAwakePlan.cs`（`Pause`、`Power`、`KeepAwakePause`）、`KeepAwake/KeepAwakeHost.cs`（听电源和锁屏、停、说话）、`Settings/SettingsWindow.KeepAwake.cs`（「自动停」一组、「现在」那一行）、`App/KeepAwakeProbe.cs`（装成没接电源的笔记本再走一遍）。
- 先核对：
  ① 测试档跑 `KittyTools.exe --keep-awake-probe=<目录>`，`report.md` 末尾写「全部通过。」（不用拔电源，最后几步它自己装成没接电源的笔记本；锁屏那一半要按 Win+L 看，手测 3991–3993）；
  ② 日志 `keep-awake.start power-notifications=4`；24H2 以前的系统可能是 3（最后那个通知是新的，文档标着预发布，注册不上不影响）；
  ③ **24H2 上打开节能模式，`GetSystemPowerStatus` 的 `SystemStatusFlag` 还是不是 1，文档没说**。没接电源、开了节能模式却没停，就是它：在 `ReadPower` 里改成记住 `GUID_ENERGY_SAVER_STATUS` 通知带来的值（0 = 没开），只改这一处；
  ④ 锁屏那一刻就停、解锁后才说（锁着看不见提示）；`powercfg /requests` 里那一条锁屏后就没了；
  ⑤ 电量每变 1% 来一次通知，什么都没变时托盘、设置页不跟着重画。
- 要你们做：单测 `KeepAwakeTests.PauseReasons` `BatteryReadings`；手测 3990–3999。

### R319（I11 I12）睡眠关蓝牙
- 改了什么：`Settings/SettingsWindow.BluetoothSnooze.cs` 两份 ⓘ 的最后一句。别的一行没动。
- 先核对：醒来以后经典蓝牙的鼠标、低功耗的键盘各要多久连回来（那句写的是「几秒到几十秒」，差得远就改字）；耳机连着手机时，电脑醒来会不会抢过来（「由系统决定」）。
- 要你们做：手测 4000，旧的 2460–2472。

### R320 并的时候，和给别的块的接口
- **给 island 块**：想知道「左键按着没有、指针在哪」时，先 `MouseHook.Want(MouseHook.Needs.Watch, true)`，再读 `MouseHook.LeftIsDown`、`MouseHook.Pointer`（只读，物理像素），不用了 `Want(…, false)`。它现在没用上。以后别的功能要看全局的鼠标也接在这里，**不要另装长期的鼠标钩子**。
- 顺手看到、没改的：给自己的脚本设了快捷键（启动器「命令和别名」）时，开机后要先打开一次启动器那个键才响——`HotKeys.RegisterAll` 注册命令的键时脚本还没读过。鼠标按键这边已经补了一次后台读，那边照样补一次就行。
- `Core/ScrollPacer.cs` 是长截图自动滚动量速度用的，和平滑滚动没关系，没动。

### 并的时候（主会话）

2026-12-23 中午拿各块当时的分支头试并过（`git merge-tree`，没真并；clip `94ad1571`、calm `5e7c56b2`、windows `1bdb4006`、upload `491e9a04`、log `bca81f97`、camera `667c3ac1`、shot `054c2e15`、island `72d1f199`、settings `087c81d6`、launch `4545f0fa`、底子 `64421181`）。后来又动过的再看一眼。底子没有冲突。
另写脚本查过「文本合得上、编不过」的那种：我用到的成员在别的分支里还在不在、签名变没变，我改掉的成员别的分支有没有在用，同一个类里、同一张英文表里有没有两边新加了同名的——只有两处，下面标了**编不过**。

**条数**：Shared 137 + clip 1 + calm 2 + windows 10 + upload 1 + camera 1 + shot 3 + island 1 + **input 7** = **163**（log、settings、launch 没加）；C 组 26 + calm 1 + windows 2 = **29**。PLAN-v55 和共享笔记里写的 155 是 input、island 还没收尾时算的。`SettingsSyncTests.cs` 每块都改了这两个数，键名那几段都留着。

1. **clip**：`Settings/ShortcutsSheet.cs` 只有文件头那段注释撞，两边都要。
2. **calm**
   - `L10nTable.cs` 都留。`L10nTable.Kept.cs`：「普通鼠标的滚轮像触控板那样滑着滚；滑多久、一格滚多远都能调」那一行删掉（介绍页的话换了，新英文在 `L10nTable.Input.cs`）。
   - 它「主界面开着时按快捷键，先收起主界面」那一步在 `ShellRuntime.OnHotKey` 里：鼠标键设的动作走 `RunAction`，就是同一条路，不用接。启动器命令的快捷键它没加（`HotKeys.CommandPressed` 直接接 `LauncherCommandKeys.Run`）；以后加的话，`MouseButtonsHost.Fired` 里做命令那一支跟着加。
3. **windows**
   - `Shell/HotKeys.cs` 两处：注释写成「连按两下的监听、Win+V 和 Alt+Tab 的钩子、鼠标按键」；`SyncListeners` 末尾两段都留（`SwitcherHook.Replace(…)` 和 `MouseButtonsHost.SetPaused(_suspended)`）。
   - `App/UiSnapshotProbe.cs` 两行 `await ShootInputPagesAsync(…)`、`await ShootWindowPagesAsync(…)` 都留。`L10nTable.cs` 都留。
   - **编不过**：它把 `RebuildKeepingRecorder(action, page)` 改成了一个参数，`Settings/SettingsWindow.MouseButtons.cs` 的 `StoreMouseKeys` 里那一句改成 `RebuildKeepingRecorder(action);`。
   - 它的十九个窗口布局动作、两个「切换窗口」自己进鼠标按键的菜单（菜单用的就是快捷键页那几节），做的时候走 `RunAction`，正是 R312 要的接法，手测 3934 可以做了。
   - 它让启动器命令的快捷键先收切换器（`ShellRuntime` 里 `HotKeys.CommandPressed` 那一处的 `WindowSwitcherHost.Close()`）：`MouseButtonsHost.Fired` 里做命令前也加这一句。速查表的 `GlobalKeys` 换成它的 `SettingsDefaults.EffectiveBinding`。
4. **log**
   - `KeepAwake/KeepAwakeHost.cs` 一处：它那行 `keep-awake.state` 日志放在 `var pause = CurrentPause();` 前面，两边都要。
   - `App/ShellLog.cs` 的 `Local` 里补一行 `new("MouseButtonBindings", s => SettingValue.Of(s.MouseButtonBindings)),`。这一块的日志前缀它都登记好了。
5. **camera、upload**：只有 `SettingsSyncTests.cs`。**shot、island**：再加 `L10nTable.cs` 都留。**launch**：只有 `L10nTable.cs`。
6. **settings**（最后并，六处）
   - `Settings/SettingsWindow.SmoothScroll.cs`：「快速拨时滚得更远」「左右滚动也平滑」两行和「方向」那两句取我的；停用名单换成它的写法（**编不过**：`BuildExcludedApps` 它删了）：
     `AddAppList("smoothScroll.excluded", T("在这些程序里停用"), <我那句 ⓘ>, settings.SmoothScrollExcludedApps, "smoothScroll", T("没有停用平滑滚动的程序"));`
   - `Core/SettingsIndex.cs`：我的四行留着。`SettingsDiscoverabilityTests.cs`：两边都要，「滚轮反向」那句只留一份。
   - `App/UiSnapshotProbe.cs`：我那一行调用留着，注释取它的。`Settings/ShortcutsSheet.cs`：只留我的 `GlobalPresses`，它去掉了的 `Family(page)` 不要带回来。
   - `L10nTable.Kept.cs`：两边删的都删，那一段只剩「等着下一条提醒…」「能做什么」「藏了 {0} 格」三行。
   - 自己落得对、不用管：`BuildMouseButtons();` 在它的「通用」那一类里、停用名单前面；搜「鼠标按键」跳得到。合完把 `App/UiSnapshotProbe.Input.cs` 里拍快捷键页那一处的 `settings.RebuildForProbe();` 换成 `settings.ShowHotKeyKindForProbe(HotKeyKind.General);`，不然拍到的是别的一类。

## 4. 手测（`HANDTEST.md` 新一节「PLAN-v56：鼠标按键、平滑滚动、保持唤醒自动停、睡眠关蓝牙」，3950–4009）

审查方在 Mac 上写代码时一起写的（没编译、没上机）。3950–3969 鼠标按键，3970–3989 平滑滚动，3990–3999 保持唤醒，4000–4009 睡眠关蓝牙、搜索、导出同步、英文。
要一只有两颗侧键的鼠标、一台有精确式触控板的笔记本；有高分辨率滚轮的鼠标（罗技 MX Master、G502 这类）最好也试一只。没有的那几条写「没有设备」，别空着。
settings 块并进来以后快捷键页分成四类，「鼠标按键」在「通用」那一类。

### 鼠标按键（R313 R314 R315）（3950–3969）

3950. 设置 › 快捷键，往下找到「鼠标按键」（在「面板里的按键」和「在这些应用里停用」之间）→ 三行：中键、侧键 4、侧键 5，右边都是「不设」，下面一行「添加别的键…」，没有橙字。这时浏览器里按侧键照常后退、前进，日志里没有 `mouse-buttons.start`。
3951. 「侧键 4」选「剪贴板历史」→ 在记事本、浏览器上按侧键 4 都弹出剪贴板面板，浏览器不后退；再按一下收起；Enter 粘得进原来那个程序。Alt+C 照旧能用。选回「不设」→ 浏览器又后退了。
3952. 按住侧键 4 不放两秒再松开 → 只做一次，松开时什么也不发生；按着它挪鼠标 → 指针照常走，不选中文字、不拖东西。
3953. 「中键」设一个动作 → 键帽下面多一句小字「中键原来在浏览器里开新标签……」；浏览器里中键点链接不再开新标签。把浏览器加进「在这些应用里停用」（全部快捷键）→ 在浏览器上中键又开新标签，在别的窗口上还是我们的。
3954. 上一条接着做，记事本和浏览器左右并排、**前台是记事本**，指针挪到浏览器的链接上按中键 → 开新标签（看的是指针下面那扇，不是前台）；指针挪回记事本上按 → 做我们的动作。
3955. 点「添加别的键…」→ 那一行换成「指针放在这扇窗口里，按一下要加的鼠标键……」和「取消」。按住 Alt 按一下侧键 4 → 多出一行「Alt+侧键 4」，给它选「启动器」。单独按侧键 4 还是它自己的，Alt+侧键 4 打开启动器；松开 Alt，记事本、资源管理器的菜单栏不亮。换成 Win+侧键 4 再试 → 开始菜单不弹。
3956. 「添加别的键…」等着时：按已经有的那颗 → 不多行，那一行描一圈；按键盘上的 A → 下面橙字「这一下是键盘按键 A：鼠标的驱动把这颗键改成了键盘组合……」，还在等；按左键 → 停下；点「取消」、按 Esc、切到别的窗口、换一页 → 都停下，别的快捷键恢复响应。
3957. 「侧键 5」选「发送快捷键」→ 菜单左边出现录制框「按下快捷键」，焦点在里面；按 Ctrl+W → 写成 Ctrl+W，不提示撞键。浏览器里按侧键 5 → 关掉当前标签页。再点一下框、按 Esc → 不变；按 Backspace → 清掉，那一行还是「发送快捷键」，这时侧键 5 回到浏览器自己的「前进」。
3958. 录 Shift+Esc、Alt+←、PageDown、F5 各一次 → 都收得下，写成 Shift+Esc、Alt+←、PageDown、F5（不是「VK22」这样）；小键盘 7、播放键写成「Num 7」「Play/Pause」。录 Win+D → 收不到（系统先拿走了），ⓘ 里写了用菜单里「系统」那几个。
3959. 「Ctrl+侧键 4」发 Alt+← → 浏览器里按着 Ctrl 点一下侧键 4 退一页，按着不放连点三下退三页；松开 Ctrl 后马上打字正常、点链接不会当成 Ctrl+点击。
3960. 「系统」九种各试一次 → 静音；选区截图的灰色遮罩；整个屏幕（「图片 › 屏幕截图」里多一张）；打开截图工具；浏览器全屏 / 退出；任务视图；显示桌面，再按一次回来；两个桌面之间左右切。哪一样没反应记下来（日志有没有 `mouse-buttons.send-failed`）。
3961. 启动器命令：选「锁定」→ 锁屏。选一个要参数的命令 → 启动器打开、填好别名等着输入。选一条自己的脚本 → 跑一次。退出 Kitty Tools 再打开，**先不打开启动器**，直接按那颗键 → 脚本照样跑。
3962. 设了侧键后：录快捷键时、截图框选着、状态屏开着时按它 → 都不做（状态屏里照旧被拦着）；Win+L 锁屏后在锁屏上按 → 没反应，解锁后没有补做一次。
3963. 全屏游戏里按侧键 → 归游戏（第一下可能被我们吞掉，日志 `fullscreen-swallowed`，后面几下都到游戏）；退出全屏后又是我们的。关掉「全屏游戏时停用快捷键」再进游戏 → 归我们。
3964. 远程桌面、虚拟机窗口上按侧键 → 归里面那台；指针挪到旁边的本机窗口上按 → 归我们，不用切前台。
3965. 任务管理器（管理员）在前台时按侧键 → 不响应，键还是系统的。切到记事本、指针停在后面的任务管理器上按一下 → 记下归谁（R314 ⑥）。
3966. 设置 › 通用 › 功能 关掉「剪贴板」→ 那一行写「剪贴板历史（现在用不了）」，侧键 4 回到系统的后退；打开回来 → 又是我们的。
3967. 设置 › 通用 › 快捷键速查表：「剪贴板历史」那一行写着 Alt+C 和「侧键 4」两枚；搜「侧键」找得到它。
3968. 装着 X-Mouse Button Control 并且开着：设了键时这一组最上面一行橙字「「X-Mouse Button Control」也在处理鼠标按键……」；一颗都没设时没有这行。退出它、点一下设置窗 → 没了。
3969. 设着侧键：睡一下再醒来、锁屏再解锁、放着一两个小时，侧键都还响。任务管理器里结束 Kitty Tools → 侧键马上回到系统原样，鼠标不卡。

### 平滑滚动（R316 R317）（3970–3989）

3970. 重新打开 Kitty Tools，先别碰鼠标滚轮。精确式触控板两指上下、左右滑、甩一下让它惯性滑：和移除插件时一样，不额外滑、不反向。日志里找 `smooth-scroll.first-wheel`：写 `from=touchpad` 或者没有这一行都对；**写成 `from=hires` / `notched` 就是认错了**，把那几行记下来交审查方（R316 ①）。
3971. 高分辨率滚轮的鼠标：普通档、自由滚动各拨几下 → 都滑着走，停手后自己停稳；「鼠标上下反向」打开后也反过来；日志 `from=hires`（整格的那一档可能是 `notched`）。「滚动距离」拉到 200% 远一倍。
3972. 触控板和鼠标来回换着用：触控板刚滑完马上拨鼠标、鼠标刚拨完马上滑触控板 → 各是各的，触控板从不被平滑。
3973. 把记事本加进「在这些程序里停用」，记事本和浏览器左右并排：**前台是记事本**、指针在浏览器上拨 → 照样滑；前台是浏览器、指针在记事本上拨 → 一下一下跳。开着「鼠标上下反向」时两边都反。
3974. 远程桌面（mstsc）、虚拟机窗口：指针在里面拨 → 不额外滑，开着反向时反过来；指针挪到旁边的本机窗口 → 照样滑，不用切前台。
3975. 从另一台电脑用远程桌面连到这台，在里面拨滚轮 → 和没装插件时一样跟手，不会滑两遍；开着反向时反过来。断开、回到这台前面 → 又滑了。
3976. 「修饰键」一组：「按住 Alt 时」选「滚快 4 倍」→ 按着 Alt 拨一格滚四倍远；「按住 Win 时」选「滚慢 4 倍」→ 只挪一点点。两种都是滑着走的。松开后菜单栏不亮、开始菜单不弹。两个都选回「临时不平滑」→ 按着时一下一下跳。
3977. 按住 Ctrl 拨 → 浏览器照常一档一档缩放。先拨几格让它滑着、马上按下 Ctrl → 当场停下，不缩放。
3978. 「快速拨时滚得更远」关掉，使劲快拨 → 比开着时滚得近（有的鼠标本来就一格一格发，那就一样，记一下是哪只）。高分辨率滚轮不受影响。
3979. 「左右滚动也平滑」关掉 → 横着的滚轮、按着 Shift 拨都一下一下跳，竖着的照样滑；「鼠标左右反向」照样管用。
3980. 「平滑程度」的小字：默认写「拨一格约滑 0.4 秒，越往右越久」，拖到最右 0.6 秒，跟着滑块当场变；拖到最左写「拉到最左：不平滑，只按下面的开关反向」。
3981. 拨一格仔细看：起步是软的，不是猛地冲一下，也不觉得慢半拍；连着拨越滑越远，停手后慢慢停下。
3982. 高刷屏（144 Hz 以上）上拨 → 比 0.6.0 更顺；两块屏刷新率不一样时，指针在哪块屏就按哪块。滑着时 CPU 记一下。
3983. 开着 X-Mouse Button Control 这类工具，给滚轮设「在任务栏上拨滚轮调音量」→ 平滑滚动开着也照样调；它不管的窗口上照样滑。
3984. 后面那扇窗口：浏览器全屏放视频在一块屏上、另一块屏上是文档（没有第二块屏就跳过），前台是全屏的那个，在文档上拨 → 照样滑。
3985. 屏幕边上设了「音量」：高分辨率滚轮在边上拨、停用名单里的程序盖着那条边时拨 → 都照常滚，不调音量；普通滚轮在边上拨 → 一格调一档。
3986. 设置页从上到下：滚动、修饰键、方向、鼠标按键 ›、屏幕边上的滚轮、在这些程序里停用、关于这个插件；各组的 ⓘ 读一遍，没有说不通的。「恢复默认」只管两条滑块，拨过的开关不动。
3987. 新一点的 Windows 11：在 设置 › 蓝牙和其他设备 › 鼠标 里把滚动方向反过来 → 平滑滚动开着时也跟着反；再打开我们的「鼠标上下反向」→ 又反回来。没有那一项的系统写「没有」。
3988. 睡一下再醒来、锁屏再解锁、放着一两个小时 → 滚轮照样滑，日志没有 `smooth-scroll.hook-failed`。
3989. 平滑滚动和侧键都开着：在桌面上快速晃鼠标十秒（最好是 1000 Hz 以上的游戏鼠标）、拖窗口、连点文件 → 跟手，Kitty Tools 的 CPU 记一下；不碰鼠标静置一分钟 → 0。

旧的 2430–2457 里这几条的期望变了：2433（日志换成 `from=…`）；2435（Alt 能另选；滑着时按下 Ctrl 就停，不用再拨一格）；2439（停用的程序里照样反向，看指针下面那扇；远程桌面、虚拟机同样只是不平滑）；2441（全屏的程序里反向也照旧）；2447（橙字在页底）；2448（导出的文件里多四个 `smoothScroll…` 键）；2455（「在前台时」换成「指针在它上面时」）。

### 保持唤醒（R318）（3990–3999）

3990. 设置 › 保持唤醒：从上到下是 现在、屏幕、定时、这些 App 开着时、**自动停**、关于这个插件。「自动停」两行：「锁屏后停」「电量低时停」，后一行里「电量低于」20%。关掉「电量低时停」→ 那个下拉变灰、点不开；打开回来。
3991. 「屏幕也不熄」开着，开始「无限期」，Win+L 锁屏，等几秒解锁 → 底部提示「锁屏时停了保持唤醒」「要接着保持唤醒就再开一次」；「现在」写「没在保持唤醒」；管理员终端 `powercfg /requests` 里没有 Kitty Tools。
3992. 关掉「屏幕也不熄」，开始「无限期」，锁屏再解锁 → 没停、没提示。「屏幕也不熄」开着但「锁屏后停」关掉，同样没停。
3993. 打开「按时段自动保持唤醒」、时段包住现在，锁屏再解锁 → 接着保持唤醒，没有提示；日志有一行 `keep-awake.auto-stop reason=Locked session=False`。
3994. 笔记本拔掉电源，开始「无限期」，在快速设置里打开节能模式 → 底部提示「已停止保持唤醒」「开着节能模式」。再点「开始」→「没有开始保持唤醒」「开着节能模式 · 在保持唤醒设置里能改」。没反应的话看 R318 ③，写明系统版本。
3995. 接着上一条，插上电源 → 点「开始」开得了，节能模式还开着也不停。
3996. 拔掉电源、关掉节能模式，「电量低于」选一个比现在电量高的（比如现在 45% 就选 50%），定时开着、在时段里 → 托盘「保持唤醒」子菜单最上面一行灰字「暂停 · 电量低于 50%」，设置「现在」写「没在保持唤醒」「自动停着 · 电量低于 50%」；手动点「开始」→ 不开、说为什么。插上电源 → 定时马上接着来。
3997. 台式机：打开节能模式也不停，只有锁屏会停；日志 `keep-awake.start power-notifications=` 是几，记一下。
3998. 「自动停」两个开关都关掉 → 锁屏、节能模式、电量低都不停。笔记本合上盖子照样按系统的设置睡（ⓘ 里写了）。
3999. 手动开着一段时移除插件 →「已停止保持唤醒」「插件移除了，电脑会照常睡」；再添加回来，拔插一次电源 → 只提示一次，不会一下出两条。

### 睡眠关蓝牙、搜索、导出同步、英文（R315 R319）（4000–4009）

4000. 睡眠关蓝牙页：组标题的 ⓘ 最后写「醒来后，蓝牙键盘、鼠标自己连回来，要几秒到几十秒；耳机、音箱连不连由系统决定，Kitty Tools 不去连」，「只在合上盖子时关」开和关时前面差一句。连着蓝牙鼠标和键盘合盖睡下去，打开 → 各过几秒能用，记一下；耳机当时连着手机的，看电脑抢不抢。
4001. 设置左上角搜「按键映射」「侧键映射」「鼠标侧键」→ 第一条都是「鼠标按键」，点了滚到那一组描一圈；搜「加速」「修饰键」「节能模式」「电量」→ 找得到新的那几行。启动器里打「鼠标按键」也找得到这一条设置。
4002. 设置 › 平滑滚动「鼠标按键 ›」：一颗都没设时行尾「未设置」，设了写「设了 2 颗」；点了换到快捷键页那一组。
4003. 设两颗侧键、改几个新开关，导出设置 → 文件里有 `mouseButtonWinBindings`、`smoothScrollAccelerates`、`smoothScrollHorizontal`、`smoothScrollOptionAction`、`smoothScrollControlAction`、`keepAwakeStopOnLock`、`keepAwakeStopOnLowBattery`、`keepAwakeBatteryThreshold`；全改掉再导入 → 都回来，侧键不用重启就响。导入 Mac 导出的文件 → Mac 的鼠标按键不进来，别的照常。
4004. 和一台 0.12.0 的 Mac 同步：Mac 上「按住 ⌥ 时」选「滚快 4 倍」→ 这边「按住 Alt 时」跟着变，⌃ 对应 Win；「电量低于」两边一起变；鼠标按键、反向各管各的。
4005. 英文界面：快捷键页 Mouse Buttons、平滑滚动、保持唤醒 Auto Stop、睡眠关蓝牙四处没有中文，按钮和下拉里的字没截断。
4006. 讲述人开着，用键盘走到「侧键 4」那一行 → 念出是哪颗键、现在设的是什么；Enter 打开菜单、方向键挑、Esc 收起，焦点回到这一行。「添加别的键…」按下去会念那句提示。
4007. （空）
4008. （空）
4009. （空）

## 5. 更新日志建议（主会话收进 `changelog.json` 的 0.7.0）

- feat · 快捷键（`scopeEn` Shortcuts）：鼠标的中键、侧键能当快捷键用：设置 › 快捷键「鼠标按键」里选一颗键（可以加按 Ctrl、Alt、Shift、Win），设一个动作或启动器命令；也能发一个快捷键给前台的程序（比如 Ctrl+W 关掉标签页），或者做系统动作：任务视图、显示桌面、切换桌面、切换全屏、静音、系统截图。键盘上的组合照旧能用
  / The middle and side mouse buttons can now be shortcuts: in Settings › Shortcuts › Mouse Buttons, pick a button (optionally with Ctrl, Alt, Shift or Win) and give it an action or a launcher command. A button can also send a shortcut to the app in front (such as Ctrl+W to close a tab) or do a system action: Task View, Show Desktop, switch desktops, full screen, mute or a system screenshot. Keyboard shortcuts keep working too
- feat · 保持唤醒（Keep Awake）：锁屏后（开着「屏幕也不熄」时）、没接电源时开了节能模式、或电量低于设定值（默认 20%）时自动停，底部提示说为什么；在 设置 › 保持唤醒「自动停」里能关
  / Keep Awake now stops when you lock the screen (with Display stays on), when energy saver is on while running on battery, or when the battery drops below a set level (20% by default), and a notice says why; turn this off under Settings › Keep Awake › Auto Stop
- feat · 平滑滚动（Smooth Scrolling）：按住 Alt 或 Win 拨滚轮能选滚快 4 倍或滚慢 4 倍；能关掉「快速拨时滚得更远」，也能单独让左右滚动照系统原样；平滑程度那一行写出拨一格大约滑几秒
  / Holding Alt or Win while scrolling can make the wheel 4× faster or 4× slower; you can turn off scrolling farther when you spin fast, or leave horizontal scrolling the way the system does; the Smoothness row shows roughly how long each notch glides
- fix · 平滑滚动：支持罗技 MX Master 这类高分辨率滚轮：自由滚动时也会平滑，反向等设置照常生效
  / Smooth Scrolling now works with high-resolution wheels such as Logitech MX Master, including free-spin scrolling; reverse and other settings apply as usual
- fix · 平滑滚动：「在这些程序里停用」按指针下面的程序算，不再看前台：前台是游戏或远程桌面时，后面别的窗口照常平滑；这台电脑正被远程桌面连着时只反向不平滑；滑动的帧率跟着屏幕的刷新率
  / Turn Off in These Apps now follows the app under the pointer instead of the one in front, so other windows behind a game or remote desktop still scroll smoothly; while someone is connected to this PC over Remote Desktop, the wheel is reversed but not smoothed; and the glide follows the screen’s refresh rate
- fix · 平滑滚动：不再抢在别的鼠标工具前面，它们给滚轮设的动作照常生效
  / Smooth Scrolling no longer gets ahead of other mouse tools, so the actions they assign to the wheel keep working
- ui · 平滑滚动：滑起来起步更柔和，不再第一下就冲出最大的一步
  / Glides start more gently instead of jumping their biggest step right away
- ui · 设置（Settings）：设置 › 平滑滚动 多一行「鼠标按键」，点了直接到给中键、侧键设动作的地方；设置里搜「按键映射」「侧键映射」也找得到
  / Settings › Smooth Scrolling has a Mouse Buttons row that takes you straight to where you set the middle and side buttons; searching Settings for button mapping finds it too

「新」标不标由主会话定（`Core/WhatsNew.cs` 没动）；要标的话挑「鼠标按键」：`WhatsNew.Entry` 用快捷键页那一节，设了一颗就算看过。mac 0.12.0 没标它。

## 6. `MAC-DIFF.md` 要加 / 要改（行号是 `d20f762e` 的）

**改**：

- 第 83–85 行（保持唤醒）：接一句「自动停」：低电量模式换成节能模式（24H2 以前叫节电模式），没有电池的电脑不看；锁没锁看会话锁；合上盖子看系统的设置。
- 第 86–90 行（平滑滚动）：
  - 「认触控板看 delta 是不是 120 的整数倍……没有「妙控鼠标只反向」那一档」换成「认触控板看有没有手指搭着（Raw Input）和松手后那串惯性（mac 按发送设备）；很老的触控板、指点杆会被当成鼠标」；
  - 「帧率固定 120」换成「帧率跟着拨滚轮的那块屏（mac 取最快的那块）」；
  - 加：「⌘ 换成 Ctrl、⌥ 换成 Alt、⌃ 换成 Win；滑到一半按下 Ctrl 就停（发出去的帧去不掉按着的修饰键）；「快速拨时滚得更远」管的是一下发好几格的鼠标（Windows 不给滚轮加速）；被系统的远程桌面连着时只反向，别的远程控制软件注入的滚轮认不出是谁发的、原样放过；「方向」只有一种说法；低级鼠标钩子和鼠标按键共用一处」。
- 第 102–103 行（睡眠关蓝牙）：加「醒来只打开蓝牙，不逐个连回设备：Windows 没有对已配对的键盘、鼠标发起连接的公开接口；键盘鼠标自己会连回来」。

**加**（「快捷键」那一节里，或新的一节「PLAN-v56」）：

- **鼠标按键**：能设中键和两颗侧键（更多的键驱动翻译成键盘键）；系统动作六种换成九种（多显示桌面、切换到左 / 右边的桌面，「截图和录屏选项」是打开截图工具，「切换全屏」是 F11，「调度中心」是任务视图）；带 Win 的组合录不到，用菜单里那几个；
  没有授权那几句，换成「以管理员身份运行的程序在前台时不响应」；「添加别的键…」等着时按左右键就停；导出用 `mouseButtonWinBindings`，和 mac 互不认；会提醒的工具只有 X-Mouse Button Control。

## 7. 细节核对表

规格 `reference/mac-0.12/f-input.md` 里每一条 → 代码在哪。路径写法同开头；写成员名、不写行号（合并以后会挪）。
状态：已做 / 换做法（为什么在 §2、§6）/ 不跟 / 不适用（Windows 上没有那回事）/ 归别的块。

### 鼠标按键 · 键和目标（F1 F2）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 1 | 键号从 1 数，中键 3、侧键 4 5、到 32；左右键不能设 | `Core/MouseButtons.cs` `MouseButton.Of` `MouseButton.Parse`；`Shell/MouseHook.cs` `Number` | 已做；6 以上读得进、Windows 上不会响 |
| 2 | 能带 ⌘ ⌥ ⌃ ⇧，完全对上才算；大写锁定这些不算 | `Shell/MouseButtonsHost.cs` `HeldModifiers` `Takes` | 已做：Ctrl Alt Shift Win |
| 3 | 一颗键（连修饰键）只做一件事；一个动作可以同时有键盘组合和鼠标键 | `Core/MouseButtons.cs` `MouseButtonBindings` | 已做 |
| 4 | 名字「中键」「侧键 4」「鼠标键 6」，前面写修饰键 | `MouseButton.Name` `MouseButton.Display`；`Core/HotKeyRules.cs` `ModifierPrefix` | 已做：「Alt+侧键 4」 |
| 5 | 按键号排，不带修饰键的在前 | `MouseButton.CompareTo` | 已做 |
| 6 | 默认一颗都不设 | `App/Settings.Input.cs` `MouseButtonBindings` | 已做 |
| 7 | 目标四种写法 `action:` `command:` `keys:` `system:` | `MouseTarget.Parse` `MouseTarget.Stored` | 已做；`keys:` 后面是 Windows 的虚拟键码和修饰键位 |
| 8 | 此刻用得上才听：功能开着、启动器开着、录好了；用不上的存着、不吞 | `MouseButtonBindings.Active`；`MouseButtonsHost.IsOn` | 已做 |
| 9 | 菜单里的动作 = 快捷键页各节，别处新加的自动出现 | `Settings/SettingsWindow.MouseButtons.cs` `FillMouseMenu`（`VisibleHotKeySections`） | 已做 |

### 鼠标按键 · 存法（F3）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 10 | 一行一颗键；`4=action:clipboard`，点后面是修饰键 | `MouseButtonBindings.Parse` `MouseButtonBindings.Text`；`MouseButton.Key` | 已做，修饰键位是 Windows 的 |
| 11 | 导出、备份跟着走，不同步 | `Storage/ArchiveService.cs`（`mouseButtonWinBindings`，最长 `MouseButtonBindings.MaxLength`）；`Tests/SettingsSyncTests.cs` 的 `MacLocalKeys` | 已做，键名另起 |
| 12 | 最多 64 行；没有等号的跳过；同一颗只认第一行，「4.0」和「4」算同一颗 | `MouseButtonBindings.Parse` | 已做 |
| 13 | 认不出的原样留着，写回时排在后面 | `MouseButtonBindings.Parse` `Text` | 已做 |
| 14 | 改一颗：现读、改这一颗、写回；它原来认不出的行一起换掉 | `MouseButtonBindings.Change`；`Settings/SettingsWindow.MouseButtons.cs` `StoreMouseTarget` | 已做 |

### 鼠标按键 · 什么时候归我们（F4 F5 F6）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 15 | 按下就做，不等松手 | `MouseButtonsHost.Takes` → `Fired` | 已做 |
| 16 | 归我们的按下、拖动、抬起全吞；抬起丢了下一次重新算；没头的抬起放行 | `MouseCapture.Down` `MouseCapture.Up` | 已做；拖动没有单独的消息 |
| 17 | 对不上、没设、用不上的整次放过 | `MouseButtonsHost.Takes` | 已做 |
| 18 | 热键停着（录快捷键、框选、状态屏）整条放行 | `Shell/HotKeys.cs` `SyncListeners` → `MouseButtonsHost.SetPaused` | 已做 |
| 19 | 锁着屏不做 | — | 换做法：锁屏在另一个桌面，钩子收不到（手测 3962） |
| 20 | 投回主线程那一刻再核一遍 | `MouseButtonsHost.Fired` | 已做 |
| 21 | 按这一下送去的进程判，不看前台 | `MouseHook.ProgramsAt`；`MouseButtonsHost.Takes` | 已做：指针下面那扇，里外两层都看 |
| 22 | 停了某几个动作的只让出那几颗；命令、快捷键、系统动作只跟「全部」 | `MouseTarget.IsBlocked`；`MouseButtonRules.Yields` | 已做 |
| 23 | 自带的虚拟机、远程桌面和游戏全让出 | `MouseButtonRules.Yields`；`ScrollSmoothing.BuiltInExcluded` | 已做；游戏按「全屏 D3D / 放映」认 |
| 24 | 主线程算好整份表，回调里只查表 | `MouseHook.Program`（没见过的当场查，记 10 秒） | 换做法：Windows 上查一次几十微秒 |

### 鼠标按键 · 做那一下（F7 F8）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 25 | 状态屏开着、录快捷键时不做；日志只写种类 | `MouseButtonsHost.Fired` | 已做 |
| 26 | 动作走全局动作那条路，不算「按着」的键 | `Fired` → `ShellRuntime.RunAction` | 已做 |
| 27 | 命令走命令快捷键的同一个入口 | `Fired` → `LauncherCommandKeys.Run` | 已做 |
| 28 | 快捷键发给前台，不带此刻按着的修饰键 | `Shell/Paster.cs` `Keyboard.SendChordThrough` | 已做：先松开、发完按回去 |
| 29 | 六种系统动作 | `MouseSystemActions.All` `Title` `Chord`；截图工具在 `Fired` | 换做法：九种（§2 第 2 条） |

### 鼠标按键 · 设置（F9 F10 F11 F12）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 30 | 在「面板里的按键」和停用名单之间；色块、颜色 | `Settings/SettingsWindow.cs` `BuildHotKeys` → `BuildMouseButtons` | 已做；页里的组不画色块（同别的组） |
| 31 | 组标题的 ⓘ | `BuildMouseButtons` | 已做：例子换成 Ctrl+W，加「系统占着的组合录不到」「管理员程序在前台时不响应」 |
| 32 | 三行一直在，加上设了的、刚按出来的 | `MouseButtonRules.Rows` `FixedRows` | 已做 |
| 33 | 左边键帽、右边菜单；不带修饰键的中键设了时下面一句小字 | `MouseRow` `MousePicker` | 已做 |
| 34 | 菜单：不设 →（现在用不了的）→ 各节动作 → 系统 → 启动器命令按组 | `FillMouseMenu` `MouseOffers` `MouseTargetText` | 已做 |
| 35 | 「发送快捷键」的录制框：什么都收、不查重、不认连按两下；Esc 取消，⌫ 清掉；再选一次不清 | `MouseKeysRecorder` `RecordMouseKey` `StoreMouseKeys` `PickMouseTarget` | 已做 |
| 36 | 选「不设」= 删掉；固定三行还在 | `PickMouseTarget` `StoreMouseTarget` | 已做 |
| 37 | 「添加别的键…」：提示、取消；按到已有的描一圈 | `MouseAddRow` `ShowMouseAdd` `TakesMouseButton` | 已做；按左右键就停 |
| 38 | 按了键盘：橙字说是哪个键，读屏念一遍 | `RecordMouseKey` `SetMouseMessage` | 已做 |
| 39 | Esc、失焦、关窗、换页、点别处停；录的时候热键停着 | `Settings/SettingsWindow.cs`（和别的录制框同一套） | 已做 |
| 40 | 最上面的橙字：没授权、接不住、别的工具也在处理 | `MouseButtonRules.Warning` `OtherTools`；`RefreshMouseWarning` | 已做；没有授权那句 |
| 41 | 停用名单的页脚多一句 | `Settings/SettingsWindow.HotKeyBlock.cs` | 已做 |
| 42 | 平滑滚动页「鼠标按键 ›」，行尾「未设置」/「设了 N 颗」 | `AddMouseButtonsRow` | 已做；小字不写「不用填编号」 |
| 43 | mac 键位映射页也有一行 | — | 不跟（没有这个插件） |
| 44 | 搜索词；「按键映射」「鼠标侧键」「侧键映射」第一条是它 | `Core/SettingsIndex.cs` `hotkeys.mouse`；`Tests/SettingsDiscoverabilityTests.cs` | 已做 |
| 45 | 速查表那一行并排写鼠标键，搜得到「侧键」 | `Settings/ShortcutsSheet.cs` `GlobalPresses`；`MouseButtonRules.KeysOf` | 已做 |
| 46 | mac 不做的：双击、长按、按住拖、按住拨滚轮、按 App 各绑各的、多只鼠标分开 | — | 同样不做 |
| 47 | 单测期望值 | `Tests/MouseButtonsTests.cs`（12 个） | 已做；系统动作那个是 Windows 自己的 |

### 平滑滚动 · 认滚轮和判断（S1–S4）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 48 | 四个新设置，默认开 / 开 / raw / raw；同步 + 导出 | `App/Settings.Input.cs`；`Core/Sync/SettingsSyncMap.cs`；`Storage/SettingsSyncFields.cs`；`Storage/ArchiveService.cs` | 已做 |
| 49 | τ 和「滑几秒」的公式 | `Core/ScrollSmoothing.cs` `ScrollSettings.Tau` `GlideSeconds` | 已做 |
| 50 | 一行 40 点 × 滚动距离 | `ScrollSettings.UnitsPerNotch` | 换做法：一格 120 × 滚动距离，几行由系统定 |
| 51 | 高分辨率滚轮按设备认，归它管 | `WheelOrigin.IsTouchpad`；`MouseHook.ListenTouchpad`；`ScrollHook.Touched` | 换做法：反过来认触控板 |
| 52 | 高分辨率滚轮的距离不放大成一格 | `ScrollSmoothing.Decide` | 已做：按 delta 占一格的几分之几 |
| 53 | 触控板、合成的不归它 | `ScrollHook.Swallows` | 已做 |
| 54 | 妙控鼠标只反向；通用控制传来的触控板；iPhone 镜像 | — | 不适用 |
| 55 | 反向：⇧ 拨的还是上下那个滚轮 | `ScrollSmoothing.Decide` | 已做 |
| 56 | ⌥ / ⌃ 各查各的：有一个原样就原样；都不是时用先列的 | `ScrollSmoothing.Decide` `Factor` | 已做：Alt 在前 |
| 57 | 按着 ⌘ 不平滑 | `ScrollSmoothing.Decide` | 已做：Ctrl |
| 58 | 一格一页的界面不平滑（系统启动台） | — | 不适用 |
| 59 | 「左右滚动也平滑」关着时，滚出来是左右的只反向 | `ScrollSmoothing.Decide` | 已做 |
| 60 | 加速开关：至少一行 / 只算一格；高分辨率的不管这一项 | `ScrollSmoothing.Decide` | 换做法：并在一起的几格算不算（§2 第 10 条） |
| 61 | ⇧ 时把上下换到左右 | — | 换做法：仍是竖着的，程序自己左右滚 |
| 62 | 平滑程度 0 + 滚快 / 滚慢：一帧放完 | `ScrollSmoothing.Decide`；`ScrollMotion.Step`（τ = 0） | 已做 |
| 63 | 什么时候停掉正在滑的；鼠标按下也停 | `ScrollSmoothing.Halts`；`ScrollHook.Pressed` | 已做 |
| 64 | 停用按这一格送去的进程，不看前台 | `MouseHook.ProgramsAt`；`ScrollSmoothing.IsExcluded` | 已做 |
| 65 | 没见过的进程先照前台、算好写回来 | `MouseHook.Program` | 换做法：当场就查得到 |
| 66 | 停用的里面反向照旧 | `ScrollSmoothing.Decide` | 已做 |
| 67 | 被远程控制时注入的只反向 | `ScrollHook.Swallows`（`SM_REMOTESESSION`） | 系统的远程桌面已做；别的软件不跟 |
| 68 | 截图框选当着键盘时当停用 | `ScrollHook.Swallows`（`ScreenshotSession.IsActive` `ScrollingCapture.Active`） | 换做法：整个放过，也不反向 |

### 平滑滚动 · 怎么滑（S5–S9）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 69 | 两级缓动、三个数、零头攒着、最后一帧四舍五入 | `ScrollMotion`（`EaseIn` 0.012、`MaxStep` 0.05） | 已做 |
| 70 | 换了地方清空（40 点）；反方向先清那个轴 | `ScrollMotion.Add`；`ScrollTarget.IsSamePlace` `Moved` | 已做，单位是像素 |
| 71 | 滚轮抖一下不理（0.05 秒） | `WheelBounce.Accept` | 已做 |
| 72 | 帧间隔跟屏幕，60–240 | `ScrollHook.FrameSecondsAt` `WaitFrame` | 换做法：拨滚轮那块屏 |
| 73 | 帧投给那一格去的地方，不跟着指针走 | `ScrollHook.Emit` `TargetAt` | 已做：挪走了用 `PostMessage` 投回去 |
| 74 | 帧上清空修饰键 | `ScrollHook.Tick`（按下 Ctrl 就停）；`Keyboard.TapUnassigned` | 换做法 |
| 75 | 别的工具先看到原来那一格 | `MouseHook.MouseProc` | 已做 |
| 76 | 拦截只收滚轮，点击走只听的 | `MouseHook.Handle` | 换做法：Windows 的钩子没有「只收滚轮」，点击只看一眼就放 |
| 77 | 屏幕边上的滚轮：先判边，再判平滑；停用、带修饰键、高分辨率照常滚 | `ScrollHook.Swallows`；`ScrollSmoothing.EdgeStep` `EdgeAt` | 已做 |
| 78 | 状态屏开着时不调 | `ScrollHook.Swallows` | 已做 |

### 平滑滚动 · 设置（S10–S13）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 79 | 组序：滚动、修饰键、方向、鼠标按键 ›、屏幕边上的滚轮、停用、关于 | `Settings/SettingsWindow.SmoothScroll.cs` `BuildSmoothScroll` | 已做；没有「权限」 |
| 80 | 平滑程度的小字跟着滑块变 | `StrengthHint` | 已做 |
| 81 | 滚动距离、快速拨、左右滚动三行的小字 | `BuildSmoothScroll` | 已做；距离那句指到系统的「一次滚动多少行」，加速关着也一样写 |
| 82 | 「恢复默认」只管两条滑块 | `BuildSmoothScroll`（`Put`） | 已做，带「撤销」 |
| 83 | 修饰键两行，各三档 | `AddWheelModifier` | 已做；Win 的第一档也写「临时不平滑」 |
| 84 | 方向两行；小字按「自然滚动」说两种话 | `BuildSmoothScroll` | 换做法：一种说法 + ⓘ |
| 85 | 屏幕边上的滚轮：ⓘ、四个下拉、页脚 | `BuildSmoothScroll` | 已做；最不容易碰到的是下边（任务栏） |
| 86 | 停用名单的 ⓘ | `BuildSmoothScroll` | 已做：写「指针在列表里的程序上时」（mac 那句还是「在前台时」） |
| 87 | 别的工具也在处理滚轮：橙字 | `ScrollSmoothing.Warning`；`SmoothScrollHost.RunningOtherTools` | 已做，在页底 |
| 88 | 介绍页三条、怎么用、后台 | `Core/PluginCatalog.cs` | 已做 |
| 89 | 登记四行，补搜索词 | `Core/SettingsIndex.cs` | 已做；`edges` 没有「菜单栏」，`reverseVertical` 没有「启动台滚轮方向」 |
| 90 | 单测期望值 | `Tests/SmoothScrollTests.cs` | 已做，单位换成 120 = 一格 |
| 91 | mac 查过不做的：每个 App 一套参数、按设备分、跟屏幕刷新对齐 | — | 同样不做 |

### 保持唤醒自动停（K1–K7）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 92 | 该不该停、为什么，先后就是规格 | `Core/KeepAwakePlan.cs` `Pause` | 已做 |
| 93 | 锁屏只在「屏幕也不熄」开着时算 | `KeepAwakePlan.Pause` | 已做 |
| 94 | 没有电池：电量、低电量模式都不算 | `KeepAwakePlan.Power` | 已做 |
| 95 | 回差 2 个百分点；四档，别的按 20 | `KeepAwakePlan.BatteryHysteresis` `BatteryThresholds` `Threshold` | 已做 |
| 96 | 三种原因的话 | `KeepAwakePause.Reason` | 已做：「开着节能模式」 |
| 97 | 手动那一段停了就清掉；定时、App 只是先停着 | `KeepAwake/KeepAwakeHost.cs` `Evaluate` `IsActive` | 已做 |
| 98 | 每次重算现读锁没锁，通知来的那一下用通知给的 | `KeepAwakeHost.Evaluate`（`lockedNow`）；`SessionLock.IsLocked` | 已做 |
| 99 | 锁屏、电源、电量、低电量模式变了就重算，不轮询 | `KeepAwakeHost.Listen` `OnMessage` | 已做；名单里的 App 照旧 5 秒看一次 |
| 100 | 停的那一刻说原因；锁屏的解锁时才说 | `KeepAwakeHost.Evaluate`（`_stoppedByLock`） | 已做，在底部提示上 |
| 101 | 新开时正赶上：不开、说为什么 | `KeepAwakeHost.Begin` | 已做 |
| 102 | 手动开着时移除插件说一声 | `KeepAwakeHost.Stop` | 已做（本来就有） |
| 103 | 停着时进出时段、App 开关都不说 | `KeepAwakeHost.Evaluate` | 已做 |
| 104 | 状态那句「暂停 · …」 | `KeepAwakeHost.Status` | 已做 |
| 105 | 日志只写种类 | `KeepAwakeHost.Evaluate` `Begin` | 已做 |
| 106 | 三个设置的默认；导出、同步 | `App/Settings.Input.cs`；同第 48 条那几处 | 已做 |
| 107 | 「自动停」一组两行；关着时选单变灰 | `Settings/SettingsWindow.KeepAwake.cs` `BuildKeepAwakeStops` | 已做 |
| 108 | 「现在」第二行「自动停着 · …」 | `RefreshKeepAwake` | 已做 |
| 109 | 「自动停」的 ⓘ；「定时」的 ⓘ 去掉合盖那半句 | `BuildKeepAwakeStops`；同文件「定时」那一组 | 已做，合盖那句照 Windows 写 |
| 110 | 登记两行 | `Core/SettingsIndex.cs` `keepAwake.stopOnLock` `keepAwake.lowBattery` | 已做，搜索词多「节能模式」「节电模式」 |
| 111 | 介绍页 | `Core/PluginCatalog.cs` | 一样，没改 |
| 112 | 单测期望值 | `Tests/KeepAwakeTests.cs` `PauseReasons` | 已做；`BatteryReadings` 是 Windows 自己的 |

### 睡眠关蓝牙（B1–B4）

| # | mac | Windows | 状态 |
|---|---|---|---|
| 113 | 睡前记下连着的外设，醒来逐个连回，音频设备不连 | — | 不跟（没有公开接口） |
| 114 | 醒来打开蓝牙、没开再试一次、再没开说一声 | `BluetoothSnooze/BluetoothSnoozeHost.cs` | 本来就有，没动 |
| 115 | 两个开关的小字、「上次」 | `Settings/SettingsWindow.BluetoothSnooze.cs` | 一样，没改 |
| 116 | 组标题的 ⓘ，开关开着时多一句 | 同上，两份 | 已做，最后一句是 Windows 的 |
| 117 | 单测：要连回哪些 | — | 不适用 |
| 118 | 介绍页 | `Core/PluginCatalog.cs` | 一样，没改 |
