# plugins：提醒、状态屏、保持唤醒、睡眠关蓝牙、App 快捷键、触控板手势、键位映射、录屏按键显示、文件暂存、压缩解压

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

我们的代码：`仓库根目录/macos/KittyTools/`（下面的路径都省去这一段）。只读，没构建、没跑单测、没进过状态屏、没动屏幕键鼠剪贴板。
这一族的文件除 `AppShortcuts/AppShortcutsView.swift`、`FinderMenu/FinderMenuItem.swift`、`StatusScreen/StatusPicker.swift`（界面和数据表）外都读过，`StatusEmoji.swift`、`StatusScreenView.swift` 后半（动画）只略读。
对照：stretchly、Keka、keycastr、NotchDrop、KeyCluCask、Jitouch、bluesnooze、KeepingYouAwake、reminders-menubar 的标题全扫；正文看了约 220 条。源码看了 keycastr 的事件和键名部分、NotchDrop 的暂存部分、bluesnooze 全部、Jitouch 的设备和事件拦截部分。**stretchly 和 Keka 的源码没拉下来，KeyCluCask 只有 issue**，这三家只看了 issue / PR 的文字。
能用小脚本证实的都跑了，脚本在 `scratchpad/bin/plugins/`。标「实测」的是跑过的，标「走通」的是只按代码推的。

「状态屏会不会把人锁在里面」逐条走过一遍，结论在 D 节开头：没找到确定会锁死人的路，只有 B1 一条要真机确认。

---

## A. 确认有的问题

### A1｜P2｜状态屏定了自动结束，中途睡过一觉，到点不结束（自己发现，走通）
- **文件**：`StatusScreen/StatusScreen.swift:475-481`（建定时器）、`:789-796`（每秒那一下）、`:225-227`（还剩几秒）。自带的「清洁屏幕」「清洁键盘」都是 5 分钟（`StatusPreset.swift:186-198`）。
- **触发 → 结果**：进「清洁键盘」，1 分钟后合盖（或自己睡着），系统设的是「睡眠后过一会儿才要密码」。10 分钟后开盖，没锁屏 → 早过了 5 分钟，键盘还被拦着；状态屏还在，要再醒着待满剩下的 4 分钟才结束。告示、透出样式的小字这时写着「还剩 0 秒」。
- **原因**：`Timer(fire: end, …)` 到点靠的是睡着时不走的时钟；`tick()` 用墙上时间更新「还剩几秒」，但只更新、不看到没到点：
  `elapsed = seconds; guard minuteChanged else { return }; drift = …; block?.ensureEnabled()`。
  醒来要密码的人不受影响：解锁就结束。按住 Esc 能退，所以不算锁死。
- **对方**：KeepingYouAwake #157、#68、#267（剩余时间变负、过点不停）。我们自己的 `KeepAwake.swift:359` 已经用连续时钟 + 醒来通知，状态屏没跟上。
- **最小修法**：`tick()` 开头加一句：定了自动结束且 `seconds >= autoEndMinutes * 60` 就 `exit(.autoEnd)`；`Watcher.start()` 里再听 `didWakeNotification` 调一次 `tick()`（没有小字的样式一分钟才走一下）。
- **怎么验**：系统设置把「需要密码」调成 1 小时后；进「清洁键盘」，合盖 6 分钟，开盖 → 应马上结束。

### A2｜P2（很少见，但是悄悄少文件）｜包里同一个名字有两种 Unicode 写法时，解出来只剩一个，照说「已解压」（自己发现，实测）
- **文件**：`FinderMenu/Archives.swift:488-517`（`caseClashes`）、`:1160-1169`（用它的地方）、`:1580`（「解压后移到废纸篓」）。
- **触发 → 结果**：zip / tar 里同一层有 `café.txt`（é 一个字符）和 `café.txt`（e + 重音符两个字符），Linux 上打的包、从 Mac 和 Windows 两边同步过来的文件夹会这样；日文浊音、韩文同理 → 解出来只有后一个，刘海岛说解好了，没有「N 个没能另存」；开着「解压后移到废纸篓」时原包也进废纸篓。
- **原因**：PLAN 第 2438 行写明这个检查「不分合成形式」，想管这种情况，但管不到：系统 tar 的 `-v` 把两个名字都打成拆开的写法，**两行逐字节一样**（实测），于是落进「写法一模一样的不算（tar 包本来就是后一个为准）」那一条。单测只有大小写的例子（`ArchivesTests.swift:318-326、740-742`）。
- **对方**：Keka #1705（同名 / 只差大小写的条目解出来不对、又不报错，还开着）。
- **最小修法**：光把 `!=` 改成按字节比**没用**（两行本来就一样）。zip：我们已经读了中央目录（`ZipNames.entries`），原始名字字节不同、规整后相同的就是这种；用 `tar -x -q`（只取第一个匹配的）能把被盖掉的那个单独取出来（实测 zip、tgz 都取得到第一个），再走现有的另存「 2」。嫌麻烦就只做一半：认出来就照实说「有 N 个同名的没能另存」、不扔原包。tar 包分不清是「追加更新」还是两种写法，可以不管。
- **怎么验**：`python3 -I scratchpad/bin/plugins/nfd_mk.py <目录>` 生成 `n.zip`，右键解压 → 应有两个文件。

### A3｜P2｜几种键名显示不对：胶囊、快捷键页、菜单都受影响（实测取字，界面没看）
- **文件**：`Shell/HotKeyCenter.swift:174-177`（`keyName`）、`:222-229`（`specialKeys`）；录屏的按键胶囊从 `Screenshot/InputOverlay.swift:220-225` 走同一处。
- **触发 → 结果**：
  1. 用「Dvorak - QWERTY ⌘」布局录屏，按 ⌘C → 胶囊写 ⌘J；快捷键页、菜单里同样写错。
  2. 外接 PC 键盘按 Insert、菜单键，日文键盘按「英数」「かな」→ 胶囊里一段空白。
  3. 德语键盘上带 ß 那个键 → 写成「SS」；它当快捷键时菜单里不显示。
- **原因**：`Self.character(for: UInt16(keyCode))?.uppercased() ?? "#\(keyCode)"`。① 取字时没把 ⌘ 传进去（这个函数本来就收修饰键；面板认键那边 E2 已经按 ⌘ 那一层取，只漏了显示），实测这个布局键 8 平时是 j、按着 ⌘ 是 c；② 键码 114 取出来是 U+0005，110、102、104 是 U+0010，都不是 nil，所以退不到「#键码」，`specialKeys` 只补过小键盘的 Enter / Clear；③ Swift 里 `"ß".uppercased()` 是两个字符。
- **对方**：keycastr #117（Dvorak + QWERTY ⌘，还开着）、#283 / #74（Insert）、#248（英数 / かな）；它的键名表里已有 help、英数、かな，对 ß 那个键单独不转大写。
- **最小修法**：`character(for:modifiers: modifiers & UInt32(cmdKey))`；`specialKeys` 加 114「Insert」（或「?⃝」）、102「英数」、104「かな」；取出来是控制字符时退回「#键码」；大写后变长就用原字。
- **怎么验**：`KeyboardChecksTests` 里已有按 id 取这个布局的写法，加四条断言。

### A4｜P2（用日文、韩文、法德文名字的人）｜解压出来的文件名被拆成分开的写法，再发给 Windows 就散架（自己发现，实测）
- **文件**：`FinderMenu/Archives.swift:465-477`（`extractArguments`，用系统 tar 解）、`:1155` 之后没有收拾名字的一步。
- **触发 → 结果**：别人从 Windows 发来的 zip 里有「한글.txt」「が.txt」「Résumé.txt」，右键「解压到这里」→ 本机看着正常，但盘上的名字变成了拆开的写法（`한글` 从 2 个字符变 6 个）。再压缩发回 Windows、传网盘、放进 git，对方看到「ㅎㅏㄴ…」或两个分开的浊点。
- **原因**：系统 tar 解包时一律把名字拆开（zip、7z、tar.gz 都一样，实测）；访达双击用的那条路（`ditto -x -k`）和 `unzip` 保持原样（实测）。压缩那一头没问题：盘上是什么写法就写进包里什么写法（实测），所以拆开的会原样传出去。纯中文名字不受影响。
- **最小修法**：解好、挪出来之前，在临时文件夹里从里往外走一遍，名字规整后字节不同的改名成合起来的写法（APFS 上直接改名就行，实测）。只对 zip 且中央目录里原本就是合起来的写法时做，最稳。
- **怎么验**：`scratchpad/bin/plugins/xx/our.zip` 右键解压，`ls | xxd` 看字节。

### A5｜P2｜暂存架按「/Volumes/名字」认盘：两块盘重名时，拔着的那块上的文件被悄悄拿掉（自己发现，走通）
- **文件**：`Shell/IslandShelf.swift:64-82`（`prune`）、`:101-103`（`isMounted`）、`:106-110`（`volume(of:)`）。
- **触发 → 结果**：U 盘 A（名字「NO NAME」，没起名的 U 盘多半叫这个）上的文件放进暂存，推出 A，插上另一块也叫「NO NAME」的 B，点开刘海那一张 → A 的几个文件从架子上没了，再插 A 也不回来。同理：盘没正常推出，`/Volumes/NO NAME` 留下一个空文件夹时。
- **原因**：`isMounted` 只看 `fileExists("/Volumes/NO NAME")`，于是当成「盘在、文件不在」，照「被删了」拿掉。注释写的本意是「暂时用不了：画淡、留着」。文件本身不丢，丢的是架子上的记录。
- **最小修法**：放进来时把卷的 UUID（`.volumeUUIDStringKey`）和路径一起记；核对时挂载点的 UUID 对不上就当「没接上」。没 UUID 的网络盘照旧。
- **怎么验**：两个磁盘映像起同一个名字，挂 A、放文件、推出、挂 B、点开那一张。

---

## B. 需真机确认

### B1｜可能 P1（这一族里最重的一类）｜状态屏开着时辅助功能授权被撤，键盘可能没反应，状态屏自己不知道
- **文件**：`StatusScreen/StatusScreen.swift:909-929`（`Watcher` 只听锁屏、切用户、换屏）、`StatusScreen/InputBlock.swift:71-77、120-123`（收到「拦截被停用」就无条件重新打开）。
- **触发 → 可能的结果**：进「清洁键盘」（鼠标没拦）→ 用鼠标去系统设置关掉 Kitty 的授权 → 拦截可能还收得到、系统却不要它交回的事件（`FinderMenu/FinderKeys.swift:111-112`、`Shell/MediaKeys.swift:130` 自己记的 Thaw #1930）。鼠标也拦着的样式碰不到系统设置，只有 `tccutil`、公司的设备管理、远程登录能撤。
- **为什么说不准**：我们本来就全吞，这种情况下按住 Esc 多半照样认得（拦截收得到就行），退出时会作废拦截；另外面板当着 key，拦截真停了按键也会落到面板上、照样能退（`StatusScreenView.swift:84-112`）。最坏的一种（收不到、也不放过去）只有真机看得出来。
- **对照**：全仓库能吞事件、会长时间开着的拦截都听 `com.apple.accessibility.api`（SmoothScroll、TrackpadGestures、MediaKeys、MouseButtons、FinderKeys、SnippetExpander……），只有它没听。Jitouch #5（撤授权后整机键鼠没反应，只能强制重启）、PR #6（收到停用就作废重建，不再硬开）；MiddleClick #63 / PR #121。
- **最小修法**：`Watcher.start()` 加听它（立即送达），1 秒后 `Permissions.isAccessibilityTrusted` 是假就退出、当场作废拦截，不等按键松开。不管验出来怎样都值得加。
- **怎么验**：先开好 ssh 当退路。进「清洁键盘」，用鼠标关掉 Dev 版授权，看 ① 键盘回没回来；② 按住 Esc 退不退得出。

### B2｜可能 P1｜锁屏后切到别的用户、再切回来，提醒从此不响，长截图不动（自己发现）
- **文件**：`Reminders/ReminderCenter.swift:70-73、873-890`、`Shell/ScreenWake.swift:22-48`；等它的地方有 `Screenshot/ScrollCapture.swift:229-236`、`Reminders/ReminderGlow.swift:45`、`ReminderScreen.swift:202`、`Shell/IslandActivity.swift:298`。
- **触发 → 可能的结果**：⌃⌘Q 锁屏 → 在登录窗口切到另一个用户 → 再切回来输密码。如果系统这时没发「解锁」，`isLocked` 就一直是真 → 到点的提醒全被压着、一声不吭；长截图停在「等醒来」的循环里；刘海岛上的倒数停住。下一次正常锁屏再解锁才恢复。
- **原因**：两处都只在收到「解锁」时清标记；切回来的通知收到了，但提醒只做 `cameBack(); check()`，`ScreenWake` 只清 `away`。`KeepAwake.swift:20-21` 和 PLAN 第 2818 行自己写着「快速切换用户切回来时不一定发『解锁』」，它为此每次现读会话状态，这两处没跟上。
- **最小修法**：切回来、醒来时把标记改成现读的 `InputBlock.isSessionAway`（同保持唤醒），两处各一行。读的是现状，不会误清。
- **怎么验**：照上面走一遍，前面先建一个 3 分钟后的提醒；看它响不响、日志里切回来那一刻有没有解锁那一行。HANDTEST 2563 的那条是没锁屏直接切，走不到这里。

---

## C. 他们做得更好、值得考虑的

都查过 PLAN，没有拍板不做。

1. **正在打字、拖着鼠标时，全屏提醒晚几秒再出。** stretchly #1007（6 个赞，还开着）、#1094；#1217 要的是先预告一声。我们现在：出来后 1 秒内的按键不算（`ReminderScreen.swift:4`），免得误关，但还是会盖住正在写的字。做法：到点时最近 2 秒有按键就等，最多等 30 秒；读空闲时长的函数现成（`ReminderCenter.swift:1003`）。
2. **压缩、解压几十 GB 时别让电脑自己睡着。** 录屏、录音都有 `beginActivity`，访达右键那条队没有；人走开十分钟，包就停在一半（醒了会接着做，不丢）。在 `FileMoves.enqueue` 那一条队开着时拿一个就够。
3. **录屏：按着修饰键点鼠标时，把修饰键也显示出来。** keycastr #85（9 个赞）、#155（5 个赞）、#243，它已经做了（点按时写「⌘🖱」）。我们点按圈和按键胶囊各管各的，教人「按住 ⌥ 拖一份」时看不出按了 ⌥。
4. **录屏：只按修饰键也显示。** keycastr #110（16 个赞，还开着，它自己也没做）。我们写了 `ponytail:`，留了做法（`InputOverlay.swift` 的 `monitorKeys` 注释）。3 做了这条就不急。

---

## D. 他们踩过、我们已经挡住的

**状态屏的退出路径（逐条走过）**
- 按住 Esc / 按住提示 2 秒：拦截和 key 面板两条路都喂同一个判断（`StatusScreen.swift:565、607`、`StatusScreenView.swift:84-112`）；安全输入开着、拦截被停时靠面板那条。
- 锁屏、切用户：拦截暂停、面板收掉；解锁就退出，通知没来有 2 秒一次的兜底（`:807-846`）。
- 插拔显示器：`arrangePanels` 重摆，还在的挪过去、没了的收掉、再把 key 拿回来（`:547-577`）。系统弹窗、来电抢走 key：0.3 秒后拿回来（`:588-603`）。
- 忘了退出密码：锁屏再解锁即结束；钥匙串读不到就当没设（`StatusScreen.swift:430`）。
- App 退出 / 闪退：拦截随进程没了。主线程卡死：系统停掉拦截、按键放行，醒过来再开（`InputBlock.swift:8-10`）。
- 退出后键还按着：拦截最多再留 2 秒（`lingerLimit`）。

**stretchly**
- #743 #1585 #919 换屏后遮罩错位 → `ReminderScreen.screensChanged`、`StatusScreen.arrangePanels`。
- #1800 #1904 #1806 #1919 PR #1909 全屏遮罩掉出当前桌面、藏程序坞出毛病 → 我们不藏程序坞菜单栏，用不激活的面板 + `canJoinAllSpaces`（`StatusScreenView.swift:32`）。
- PR #1908（27 上勿扰认不出来）→ `Shell/SystemFocus.swift` 读系统日志。
- PR #1052（勿扰结束时正锁着，休息不恢复）→ 解锁时 `check()` 里 `releaseHeld`（`ReminderCenter.swift:297`）。
- PR #1783（每次醒来多挂一份监听）→ `observe()` 只在起动时挂一次。
- #1724 #1310 离开回来该重新数 → `awayAfter` 5 分钟。#969 #1479 开会时别弹 → 开会算专注模式。
- 夏令时、改时区、合盖几天、时间往回拨：`ReminderCheck` 按日历推下一次，错过的合成一条；往回拨听 `NSSystemClockDidChange`（`ReminderCenter.swift:898` 起）。推演过，没发现重复响。

**Keka**
- #1801 #1502（反斜杠当文件名）→ 系统 tar 自己转成层级，5 种「哪个系统打的」标记都试过（实测）。
- #1705 只差大小写 → `caseClashes` + `recover`（两种 Unicode 写法那一半见 A2）。
- #1409 解到一半停掉的残留 → `FileMoves.discard`、下次启动清 `.kitty-<UUID>`。
- #885 压完先核对再删原件 → `Archives.verify`。#1631 覆盖同名 → 在临时名里做、`land` 不覆盖。
- #758 密码不对也留一堆空文件 → 退出码不是 0 整个扔掉、再问一次密码。
- #488 #1236 路径里有 `*` → `./名字` + `-C`，排除名单和解压写法都转义（`escapedForTar`）。
- #176 #285 #571 #1046 .app 解出来签名坏了、属性丢了 → 用我们的参数实测签名还在。
- #1747 超过 4 GB 的单个文件、6 万多个文件的 zip → 实测正常。
- 恶意包（`../`、绝对路径、先放符号链接再往里写、硬链接指到外面）→ 实测外面一个文件都没写到，退出码 1，我们整个扔掉。
- 跳过名单碰到韩文、带重音字母的文件夹名（两种写法）→ 实测照样跳过。

**NotchDrop**
- #60 #58 暂存把文件整份拷走、占空间 → 我们只记路径。#32 #48 拖出去变成文本 → 拖的是文件 URL。
- #33 #37 #64 放不进去 → 只在暂存那一格开着时收。#23 #61 #8 挡住菜单栏点击 → 平时点穿。
- 临时目录里的文件过一会儿就没 → `isTemporary` 不收。

**keycastr**
- #245 #238 #115 全屏里看不见 → 面板能进全屏空间。#171 #278 长按刷屏 → 「×n」。
- #242 中文输入法下取不到字 → 取 ASCII 布局。#128 #323 密码进画面 → 本 App 的密码框不显示、系统安全输入收不到；终端里的 `sudo` 不一定挡得住，规则里写明了不承诺（mac-overlay-panel 第 206 行）。

**KeyCluCask**
- #39 读菜单时把 Firefox 一起卡住 → 主线程外读、整次 1 秒封顶、按了别的键就不要了（`MenuShortcuts.swift:84`）。
- #82 #103 #60 松手后前台换了 App → 面板不激活、不拿键盘。#110 切桌面时弹出来 → 听桌面切换作废。#111 灰着的不准 → 不信「能不能点」。#10 非 ASCII 键名 → 按键码还原。

**Jitouch**
- #40 #28 #46、PR #4 #49 拔插、醒来后失灵 → `Shell/Touchpad.swift` 听设备进出和醒来，整份重新列。
- PR #50 没碰到的手指被算进去 → 只认按着的状态。#31 PR #33 点按和手势各来一下 → `ClickCapture`。
- #20 PR #22 界面冻住 → 拦截在自己的线程上，接点按的那个平时关着。#99 设置和识别抢同一份数据 → 识别器只读不可变的一份。

**bluesnooze / KeepingYouAwake**
- bluesnooze #26（18 个赞，醒来重连设备）、#45（9 个赞，只在合盖时关）、#14 #39 睡前关着的别打开、PR #61 缺用途说明闪退、PR #62 接着外接屏别关 → 都做了（`BluetoothSnooze.swift:8-24`、`Config/Info.plist:63`）。
- KYA #98 #108 锁屏时停 → `KeepAwake.swift:149`。#157 #68 #267 过点不停 → 保持唤醒用时刻算（状态屏没有，见 A1）。断言没有漏放。

---

## E. 以后改动前该查哪些关键词

- **stretchly**：`fullscreen macOS Space`、`kiosk`、`Do Not Disturb detection`、`resume unlock powerMonitor`、`external monitor`、`idle time`、`typing`、`screen sharing`、`break window black`
- **Keka**：`case-sensitivity`、`backslash`、`charset`、`Shift-JIS`、`split volume`、`passphrase`、`.DS_Store`、`resource fork`、`damaged app signature`、`Finder extension external volume`、`verification`
- **keycastr**：`dvorak qwerty command`、`Insert help key`、`eisu kana`、`secure input password`、`modifier alone`、`mouse modifier`、`fullscreen`、`input monitoring`
- **NotchDrop**：`file promise`、`drag out`、`AirDrop`、`fullscreen`、`menu bar click`、`multiple screens`、`storage`
- **KeyCluCask**：`freeze`、`Electron`、`dynamic menu`、`non-ASCII`、`Hyper`、`Spaces`、`disabled item`
- **Jitouch**：`CGEventTap timeout`、`accessibility revoked`、`Magic Trackpad reconnect`、`wake`、`palm`、`family ID`
- **bluesnooze**：`wake reconnect`、`lid only`、`external display`、`usage description crash`、`private API`
- **KeepingYouAwake**：`negative time`、`low power`、`lock screen`、`display sleep`、`lid closed`
- **reminders-menubar**：`Mission Control empty window`、`completes next day`（重复提醒点完成算到了下一次）、`today parsed as next year`、`timezone`、`menu dismisses while typing`

我们自己知道、写了 `ponytail:` 的：日文 Shift-JIS 的 zip 会按中文编码解（`ZipNames.swift:44`）；zip 中文密码只按 UTF-8 交给 tar；触控板手势、粘贴、访达剪切按键位发键，Dvorak / Colemak 下是别的键。真有人报再动。

---

## F. 对第一轮的更正

- `findings/input.md` B3 写「提醒、状态屏、亮屏也听了（会话切回）」。听是听了，但提醒（`ReminderCenter.swift:887-890`）和亮屏（`ScreenWake.swift:35-40`）切回来时都没清「锁着」那个标记，锁屏后再切用户同样可能卡住，见 B2。状态屏和保持唤醒是对的。
