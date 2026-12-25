# 启动器 + 脚本命令 + 窗口布局 + 全局热键 + 面板焦点

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

- 我们的代码：`仓库根目录`（HEAD bcd1f4c3），下面的路径都在 `macos/KittyTools/` 下。
- 对标：Rectangle、Loop、KeyboardShortcuts、sol（源码 + issue / PR），ueli、Wox（只看 issue 里和 mac 有关的）。
- 全程只读：没构建、没跑单测和探针。跑过的只有 `dyld_info -exports`（看系统导出了哪些常量）和一小段 Swift（看折叠后的字节）。标「确认」的意思是从入口跟到系统调用、说得出步骤，不等于真机复现过。

---

## A. 确认有的问题

### A1｜P1｜27.3 只允许控制几个 App 时，我们当成「全部授权了」
- **位置**：`Shell/Permissions.swift:90` `static var isAccessibilityTrusted: Bool { AXIsProcessTrusted() }`，全仓库约 70 处靠它判断。
- **步骤 → 结果**：macOS 27.3，系统设置 › 隐私与安全 ›「系统与App保护覆盖」里给 Kitty 选「选取 App」、只勾一个（比如 Safari）。设置、欢迎引导、插件「权限」组都显示已授权。之后：
  - 在没勾的 App 里：窗口布局只响一声（`WindowLayout/WindowLayout.swift:48` 过了，55 行读不到窗口）；App 快捷键、程序坞预览、划词读不到东西，都不说为什么。
  - 会话级的事件拦截**建得起来，但一个事件也收不到**：音量亮度键（`Shell/MediaKeys.swift:235`）、平滑滚动（`SmoothScroll/ScrollTap.swift:177`）、鼠标按键（`Shell/MouseButtons.swift:457`）、访达 ⌘X / ⌘V（`FinderMenu/FinderKeys.swift:189`）、片段展开（`SnippetExpand/KeywordTap.swift:80`）、触控板边缘（`TrackpadGestures/EdgePointer.swift:209`、`:334`）。界面显示开着，实际没反应。
  - 状态屏（`StatusScreen/InputBlock.swift:66`）：`enter` 只在「建不起来」时拒绝进入，这时照样进去，但 ⌘Tab、调度中心、别的 App 的快捷键都没拦住。退出不受影响（按键另有 key 面板接，`StatusScreenView.swift:84`）。
- **为什么**：27.3 起系统头文件写明 `AXIsProcessTrusted()` 在「至少允许过一个 App」时就返回 true；没允许的 App 每个辅助功能请求都回 `kAXErrorAPIDisabled`。全仓库没有处理这个错误码，也没用新常量。
- **我们已经知道多少**：`Permissions.accessibilityPath` 已跟着改了栏目名；PLAN:5153 写着「验不了：27.3 的『有限授权』查询（本机不管问谁都答有）」——那是因为本机给的是全部授权。HANDTEST 里没有这一条。
- **对方**：Rectangle issue #1974、PR #2015、PR #2022（2026-12-22 合并）；Loop #1212、Maccy #1682、Mos #1107 是同一次系统改动带来的反馈。Rectangle 的做法：一处判断「是不是只允许了几个 App」和「能不能控制这一个」；目标 App 没允许时弹一次说明、带去系统设置；拦截改成对每个允许了的 App 单独建（会话级的收不到，单个 App 的收得到）。
- **最小修法**：
  1. `Permissions` 里用 `dlsym` 取 `kAXTrustedCheckOptionTargetBundleIdentifier` 和 `kAXTrustedCheckTargetAllApplications`（本机 HIServices 已导出；装的 SDK 是 27.0，编译期没有），加 `isLimitedToChosenApps` 和 `mayControl(bundleID)`。取不到就照旧。
  2. 设置、引导、权限组：有限授权时显示「只允许了几个 App」，不显示已授权。
  3. 靠会话级拦截的功能和状态屏，按「全部」判断；有限授权时当缺授权处理，状态屏不进入。
  4. 窗口布局、划词、App 快捷键：目标 App 没允许时岛上说「没允许控制『X』」，每个 App 每次运行说一次。
  5. 不建议照搬「每个 App 单独建拦截」：六条拦截都要改写，先把话说清楚就够。
- **怎么验**：27.3 上 `tccutil reset Accessibility com.yy.kitty-tools.native.dev`，重新授权时选「选取 App」只勾 Safari，逐个功能在 Safari 和访达里各试一遍。

### A2｜P1（27.0.x）/ P2｜前台 App 的进程号是 −1，窗口布局和 App 快捷键失灵
- **位置**：`WindowLayout/WindowLayout.swift:50–57`、`:113–120`；同一个根因还在 `AppShortcuts/AppShortcuts.swift:248`、`:351`、`DockPreview/WindowSwitcher.swift:127`、`:190`、`:202`、`:220`、`:267`、`Shell/IslandFullScreen.swift:44`、`Transcribe/HoldToTalk.swift:87`、`:675`、`Launcher/SystemCommands.swift:351`。
- **步骤 → 结果**：macOS 27.0 / 27.0.1 上，前台是 Chrome 的第二个实例（`--user-data-dir`）、用 Parall 建的快捷方式、装成 App 的网页、「预览」看 PDF、LibreOffice 之一 → 按 ⌃⌥←，只响一声，日志「读不到前台窗口」。按住 ⌘ 的 App 快捷键不弹。
- **为什么**：这些情况下 `NSWorkspace.shared.frontmostApplication` 不是 nil，但 `processIdentifier == -1`。我们只挡了「是自己」：
  ```swift
  let pid = app.processIdentifier              // -1
  let element = AXUIElementCreateApplication(pid)
  guard let window = Self.focusedWindow(of: element), ... else { return fail(action, "读不到前台窗口") }
  ```
  焦点窗口、第一扇窗口两步都从这个坏元素往下读，全失败。Rectangle 出问题的那一版也正好只有这两步退路，和我们一样。全仓库没有任何 −1 的防护。
- **对方**：Rectangle #1860（23 条评论，有人量到 −1）、#1891（27.0.1，「预览」、LibreOffice）、#1915（Google Meet 网页 App）。修在两个提交里（cfb98c169b、4003736040）：−1 当作没有前台 App；然后问系统级的焦点元素，取它所在的窗口；还没有就取窗口列表里最前面的那扇。
- **最小修法**：写一个共用的取前台进程的函数：进程号有效就用；是 −1 时用系统级元素的 `AXFocusedUIElement` → `AXUIElementGetPid` 拿真的进程号（设 0.3 s 超时）。上面各处换成它，`restores.record(owner:)` 也要用真的进程号，否则 `WindowLayout.swift:62` 会把刚记的「还原」当成已退出的 App 扔掉。
- **不受影响**：粘贴走会话级的 ⌘V，不看进程号。
- **怎么验**：开发机是 27.3，先看还复不复现：`open -na "Google Chrome" --args --user-data-dir=/tmp/x` 后按 ⌃⌥←。不复现时在 27.0.x 的机器上试「预览」。

### A3｜P2｜调度中心开着时，窗口布局会去摆后面的窗口
- **位置**：`WindowLayout/WindowLayout.swift:47`（`perform` 没有判断）；`App/AppDelegate+Entry.swift` 的 `run` 也没有，直接 `windowLayout.perform(action)`。
- **步骤 → 结果**：打开调度中心，按 ⌃⌥← → 进调度中心之前的那扇窗口被改了大小，缩略图被拉变形；退出后窗口已经挪了位置。
- **对方**：Rectangle #1739，PR #1935（2026-10-29 合并）：调度中心开着时不响应快捷键。
- **最小修法**：`perform` 开头加 `guard !LaunchpadMissionControl.isActive() else { return }`。这个判断是现成的，`AppShortcuts.swift:280` 已经在用。它只认得出 27 的调度中心，15 / 26 维持现状。
- **怎么验**：27 上开调度中心按 ⌃⌥←，窗口不动；退出后照常。

### A4｜P2｜计算器把小数逗号当千分位，得出错的数
- **位置**：`Launcher/Calculator.swift:75–78`：`.replacing(/(\d)[,，](?=\d)/) { String($0.1) }`。
- **步骤 → 结果**：地区是德国 / 法国 / 西班牙等（小数点是逗号）的用户输入 `1,5*2` → 显示 30，应该是 3；↩ 粘出去的也是 30。单位换算、汇率走同一个 `normalize`，`1,5 kg to lb` 按 15 kg 算。没有任何提示。
- **已有口径**：PLAN:5748 只写了「去千分位逗号」，没有关于小数逗号的拍板（查过 PLAN、源码、单测、规则）。
- **对方**：sol PR #331（2026-09-06 合并）：认 `123,45`、`1.234,56`；输入用逗号时结果也用逗号。
- **最小修法**：`Locale.current.decimalSeparator == ","` 时，逗号当小数点、数字间的点当千分位；中国、美国等地区一个字不变。地区当参数传进来，单测各锁一条。
- **怎么验**：单测 `de_DE`：`1,5*2` = 3、`1.234,5+1` = 1235.5；`zh_CN`：`1,299*2` = 2598。

### A5｜P2｜同一个字的两种 Unicode 写法对不上，韩文、日文假名搜不到
- **位置**：`Launcher/LauncherMatch.swift:12–23`（`fold` + 按字节找），用在设置项、菜单项、书签和浏览历史的粗筛；`Clipboard/Search.swift:24` 的 `fold` 同一个根因（归剪贴板那一族）。
- **步骤 → 结果**：访达里拷贝一个名字是「拆开写法」的韩文文件（从 HFS+ 磁盘映像、旧系统或某些 App 存出来的都是），到剪贴板历史里用输入法打同样的字 → 搜不到。菜单项、书签标题是拆开写法时，启动器同样搜不到。
- **为什么**：`folding(options:)` 不统一写法。实测「캘린더」「한글」「が」两种写法折叠后字节不同，「é」相同，汉字不受影响。注释里「字一样字节就一样」在这里不成立。
- **对方**：sol PR #329（2026-09-05 合并）：系统自带「日历」的韩文名就是拆开写法，搜不到。
- **影响面**：主要是韩文、日文用户；App 名的开头匹配走 Swift 的 `hasPrefix`，不受影响。
- **最小修法**：两处 `fold` 先 `text.precomposedStringWithCanonicalMapping` 再折叠。剪贴板那边每条要多做一次，先用现有的搜索耗时单测看代价。
- **怎么验**：单测：`LauncherMatch.contains(fold("캘린더".decomposed), fold("캘린더"))` 为真；剪贴板同样一条。

### A6｜P2｜子文件夹里第二层的 App，启动器和启动台都找不到
- **位置**：`Launcher/AppCatalog.swift:60`、`:69`（`visit(directory, depth: 1)`，只进一层子文件夹）；启动台复用同一份（`Launchpad/LaunchpadCatalog.swift:36`）。
- **步骤 → 结果**：App 装在 `/Applications/<厂商>/<产品>/<产品>.app` 这种两层的位置 → 启动器搜不到，启动台里也没有。按厂商安装器的惯例，Native Instruments、Autodesk 的一部分产品、Creative Cloud（在「实用工具」下两层）、Unity 的各版编辑器属于这一类（凭常识列的，本机没装，没有逐个核对路径）。
- **对方**：sol #58、#161：先是只扫一层，用户报「子文件夹里的找不到」，现在扫到 4 层（`ApplicationSearcher.swift` 的 `searchDepth = 4`），`.app` 包里面不进。
- **最小修法**：把 `depth: 1` 改成 `3`。遇到 `.app` 已经停下，扫描在主线程外，多出来的只是几次读目录。`location(of:)`（`:134`）里「标准目录及一层子文件夹」的副标题口径跟着放宽，或者不动（更深的会显示所在位置，也说得通）。子文件夹里装新 App 不改顶层的修改时间，靠现有的 5 分钟重扫接住。
- **怎么验**：单测在临时目录里建 `A/B/C.app`，扫得到；真机 `mkdir -p ~/Applications/a/b`，放一个 App 的替身链接进去再搜。

---

## B. 需真机确认

### B1｜P2｜换屏后大小差一截，再按一次才对
- **位置**：`WindowLayout/WindowLayout.swift:141–146`（只在读回来不对时**马上**再摆一遍）。
- **怀疑**：窗口刚挪到另一块屏时，系统可能还按旧屏限制它的大小，**读回来却是要的大小**，过一会儿才变。这样我们读到「对了」，不会再摆。Loop 的代码注释就是这么写的；Rectangle 有同样的第二次重试。
- **对方**：Rectangle `WindowManager.swift` 的 `crossDisplayRetries`（马上一次、25 毫秒后再一次）；Loop #1148 和它的 `WindowEngine.resizeWindow`（换屏后等 25 毫秒重读，不对再摆）。
- **最小修法**：换屏时等 25 毫秒重读一次，不对再摆一遍，并把记账的 `placed` 换成最后读到的。
- **怎么验**：内建屏 + 竖着的外接屏，两块高度差得多；窗口在矮的那块上最大化，⌃⌥⌘→ 来回 20 次，看有没有一次高度没拉满。

### B2｜P2｜刚把窗口拖到另一块屏，马上按快捷键没反应
- **位置**：`WindowLayout/WindowLayout.swift:92` `guard wanted != current else { return }`（静默返回，不响、不记日志）。
- **怀疑**：拖过去之后辅助功能短时间里还报旧位置，算出来「已经在那儿了」就不动。
- **对方**：Rectangle PR #1951（写了根因，没合并）。
- **最小修法**：能复现时，`current` 和窗口列表（`CGWindowListCopyWindowInfo`）里的框对一下，不一样用后者。至少把这一行的静默返回记进日志。
- **怎么验**：窗口在内建屏最大化 → 拖到外接屏 → 一秒内按 ⌃⌥↩，重复 10 次。

### B3｜P2｜程序坞设置刚变过，窗口摆进程序坞底下或留一条空
- **位置**：`WindowLayout/WindowLayout.swift` 用 `visibleFrame`；文件头已有 ponytail 说明没补，PLAN「窗口布局」E3 也写了「真遇到再补」。
- **对方**：Rectangle #467（10 条评论）、#1674、#1922，PR #1823（2026-08-31 合并）：系统在程序坞变化后可能一直给旧的可用区域，用程序坞自己的辅助功能位置校正，读不到就用原值。
- **怎么验**：开着自动隐藏时，改程序坞大小、换边、关掉再打开自动隐藏、插拔外接屏，各按一次 ⌃⌥↩。出现一次就值得补，`DockWatcher` 已经会读程序坞的位置。

### B4｜P2｜切换用户后快捷键全没了
- **位置**：`Shell/HotKeyCenter.swift:1258` 等处的 `RegisterEventHotKey`；没有跟着 `sessionDidResignActive` / `sessionDidBecomeActive` 注销和重新注册。
- **对方**：Rectangle #351，PR #1797（2026-08-03 合并）：另一个用户也开着同一个 App 时，后登录的那份注册不上；改成会话不活跃时放掉、回来时重新注册。
- **怎么验**：两个账户都开 Kitty，快速切换用户来回两次，各按一次 ⌥Space。

### B5｜P2｜摆过一次窗口后 Chrome 变慢
- **位置**：`WindowLayout/WindowLayout.swift:186–189`：`AXEnhancedUserInterface` 原来开着就关掉、摆完写回 true。
- **对方**：Rectangle #1751（浏览器跑分明显掉），PR #1822（2026-08-31 合并）：给 Chromium 系浏览器写回 true 会让它打开完整的辅助功能模式；现在认得出是 Chromium 系、又没开旁白这类辅助工具时，就不写回。
- **触发条件**：要先有别的工具把它打开过，所以多数人碰不到。
- **怎么验**：用另一个工具给 Chrome 打开这个属性，⌃⌥← 之后看 `chrome://accessibility` 的状态、跑一次 Speedometer。成立就照它的条件不写回。

### B6｜P2｜带动画改大小的 App，「还原」回不到最初
- **位置**：`WindowLayout/WindowPlacement.swift:314` 要求 `entry.placed == current` 一模一样。
- **怀疑**：窗口自己带动画、或者晚一拍才改大小时，读回来的是半路的框。再摆一次时两边对不上，当成「用户手动挪过」，从半路重新记；⌃⌥⌫ 就只退到半路。终端这类按行列取整的不受影响（读回来的就是取整后的）。
- **对方**：Loop #355、#830（窗口动画相关），只是思路，没有一模一样的报告。
- **最小修法**：比较时放宽到 `sizeTolerance`（1 点）；动画中读到半路的，隔一小会儿再读一次补记。
- **怎么验**：VS Code、Slack、微信里连按 ⌃⌥← ⌃⌥→ ⌃⌥⌫，看回没回到最初。

### B7｜P2｜「应用程序」里放的是访达替身文件时，App 搜不到或没有图标
- **位置**：`Launcher/AppCatalog.swift:48–62` 只解开符号链接，不认访达的替身文件；名字不带 `.app` 的替身直接跳过，带 `.app` 的读不到 bundle id。
- **对方**：ueli #268（Homebrew 装的 Emacs 在「应用程序」里放的是替身，9 条评论）；sol 会先解开替身再读。
- **怎么验**：访达里给 `~/Applications` 放一个 App 的替身，分别叫「X」和「X.app」，搜一下、打开一下。成立的话 `add` 里加一次 `URL(resolvingAliasFileAt:options:)`，带不挂载、不弹框的选项，免得去连网络盘。

---

## C. 他们做得更好、值得考虑的

1. **自己加 App 搜索文件夹**（sol #353、ueli #876「索引别的盘」10 条评论）。我们只有文件搜索能加范围（PLAN:376，issue #107），App 目录写死在 `AppCatalog.swift:25`。PLAN 没有拍板不做。可以和文件搜索共用同一个文件夹列表，不另做一页。sol #353 举的例子对开发者有用：Instruments、FileMerge 在 `Xcode.app/Contents/Applications` 里，我们也搜不到；只想解决这一个的话，在 `extraApps` 里加一个目录就行。
2. **程序坞位置校正**（Rectangle PR #1823，#467 / #1674 / #1922 三条 issue）。见 B3；PLAN 写的是「真遇到再补」，不是不做。

看过、不建议做的：连按切换尺寸、窗口间距、台前调度让位——PLAN「窗口布局」E3 已拍板不搬。登录后马上能搜（sol PR #337、ueli #1342）——他们慢在启动和扫描，我们后台扫一遍约 65 毫秒，用不上。

---

## D. 他们踩过、我们已经挡住的（回归清单）

**窗口布局**
- Rectangle #1852 / #1853 差一点点就反复重摆 → 允许差 1 点，`WindowPlacement.swift:260`
- Rectangle #1821 / #1064 换屏后大小没对上 → 马上再摆一遍，`WindowLayout.swift:141`
- Rectangle #1778 / #1789 最小尺寸的窗口伸出屏幕 → 照贴边对齐再挪回屏里，`WindowPlacement.swift:269`
- Rectangle #1961 三分之一取整留缝 → 往下取整前加 0.0001（PLAN E3），单测锁住
- Rectangle #1272 / #1583 / #1960 / #192 屏幕先后不对 → 按上下分排、每排从左到右，单测锁住
- Rectangle #1788 / #640 同一扇窗口认错、还原错 → 按辅助功能对象相等认，`WindowRestores`
- Rectangle #1988 目标 App 卡住拖住自己 → 每次读写都设超时，写超时就停，`WindowLayout.swift:176` 一带
- Rectangle #54 / #1080 / #1264 压菜单栏、程序坞 → 用 `visibleFrame`
- Rectangle 全屏窗口被乱动 → 直接不摆，`WindowLayout.swift:59`
- Loop #349 / #292 换屏后再摆又跳回主屏 → 每次现读窗口在哪块屏，不缓存目标屏
- Loop #1131 / PR #1132、AltTab 782f1fe 让窗口当 key 的合成事件坐标是非数字，网页 App 直接退出 → 坐标写有限值、缓冲区开大，`DockPreview/WindowServer.swift:88–103`
- Loop PR #1240 27.3 上查桌面的桥接调用被拒 → 我们用的是普通的 `CGSCopySpacesForWindows`，不是那一个，`WindowServer.swift:205`

**热键**
- KeyboardShortcuts #176 / #195、Rectangle #1592 macOS 15 起只带 ⌥ 的键注册不上 / 收不到 → 录制框单独说明，安全输入时临时加挂带 ⌃ 的替身（`secureInputFallbacks`）
- KeyboardShortcuts #235、Loop #1128 安全输入时快捷键不响 → 同上，另有「帮我关掉」`Shell/SecureInputRelease.swift`
- KeyboardShortcuts #120 系统保留键 → 录制框拦下
- KeyboardShortcuts #144 / #41 录到一半关窗、清空后不能再录 → `HotKeyRecorder` 失去 key、消失时停录并重新注册
- KeyboardShortcuts #241 本地监听没存住就失效 → 强引用存着
- KeyboardShortcuts #243 / #244 菜单开着时不响、响两次 → `HotKeyCenter.watch(menu)` 只取队列里那一个事件
- Rectangle #1801、Mos / Karabiner 同类 事件拦截没作废，残留在系统里 → 停的时候都 `CFMachPortInvalidate`：ScrollTap、InputBlock、KeywordTap、EdgePointer、MediaKeys、MenuBarMover、MouseButtons、FinderKeys 各一处
- Rectangle #1935 的同类：App 快捷键在调度中心里不弹 → `AppShortcuts.swift:280`

**启动器**
- sol #96 / #229 系统 App 在 Cryptexes、CoreServices 里漏掉 → `AppCatalog.swift:25`
- sol #195 / #206 / #239 符号链接、死链接 → `AppCatalog.swift:43–45`
- sol #22、#161 的 `~/Applications` 和它的一层子文件夹 → 同上（更深的见 A6）
- sol #315 / PR #316 用过一次就压过更像的结果 → 先分档，使用加成有上限，`LauncherMatch.swift` 文件头
- sol #332 读偏好文件崩溃 → 用 `PropertyListSerialization`
- sol #351 / #305 网页搜索里的 `&`、`+`、`#` 没转义 → `WebSearch.url`
- sol #303 脚本没按第一行的解释器跑 → `ScriptRunner.run`
- sol #230 小数显示一长串 → 最多 12 位有效数字，`Calculator.format`
- sol #346 面板压住程序坞 → 按 `visibleFrame` 摆
- sol #350 一类 浏览器库被锁 → 连 `-wal` 一起克隆到临时目录再读，`Browsers.clone`
- ueli #728 重建目录时整机卡 → 后台扫，先比修改时间，`AppCatalog.scanInBackground`
- Wox #4560 / #4482 / #4667 文件搜索卡住输入 → Spotlight 查询在自己的串行队列上，`FileSearch.swift`
- 子进程输出多了互相等死、留下僵尸 → 输出写临时文件，停不掉的 1 秒后强制结束，`Shell/Subprocess.swift`

**面板焦点**
- sol #5 / #156，ueli、Wox 同类 收起后焦点没还给原 App → 面板从不激活本 App；慢启动的 App 抢键盘由 `Shell/LaunchSteal.swift` 处理
- ueli #278 / #640、#300 / #303 全屏空间里不出来、每个桌面不跟 → 面板能进所有桌面和全屏空间，`OverlayPanel` 初始化
- sol #67 系统授权框、文件选择框被面板压住 → 面板层级低于菜单栏，`FilePanel` 更高
- Loop #1230 / PR #1234 两份同时启动互相关掉 → 单实例检查在 `Main`（这条只看了规则说明，没逐行核）

---

## E. 改动前先查的关键词

- **Rectangle**：`multiple displays`、`Mission Control`、`dock visibleFrame`、`minimum size`、`AXEnhancedUserInterface`、`restore`、`option shortcut Sequoia`、`secure input`、`Choose Apps 27.3`、`frontmost window`
- **Loop**：`next screen`、`animate windows`、`padding`、`memory leak`、`thread limit`、`PWA`、`Spaces 27.3`、`Quick Look`、`Secure Input`
- **KeyboardShortcuts**：`option only`、`menu open`、`NSEvent monitor`、`-9868`、`conflict system shortcut`、`keyboard layout`、`recorder focus`、`repeat`
- **sol**：`app not found`、`subdirectories`、`Cryptexes`、`symlink`、`calculator`、`NFC`、`focus`、`frontmost screen`、`after login`、`custom application search paths`
- **ueli**：`macOS application`、`index`、`alias`、`fullscreen`、`focus`、`delay after reboot`、`icon`
- **Wox**：`macOS`、`hotkey`、`Spotlight`、`permission`、`crash macOS`、`file search slow`
- 跨项目：每出一个 macOS 小版本，先搜版本号（`27.3`、`26C62`）。A1、A2 都是这样冒出来的。
