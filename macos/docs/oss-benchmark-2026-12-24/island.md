# 刘海岛 + 正在播放 + 音量亮度键 + 日程 + 系统提示 + 提醒：对标排查

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

代码基准：`仓库根目录`，下面的路径都相对 `macos/KittyTools/`（服务在 `macos/KittyToolsNowPlaying/`）。只读排查：没构建、没跑单测、没跑实机探针，没往 GitHub 发东西。A3 用一小段只在内存里跑的 `osascript`（NSDataDetector）核对过链接认出来的先后。

**覆盖**：boring.notch 648 条、Atoll 533 条、MonitorControl 635 条、MeetingBar 533 条标题全扫，正文认真看了 100 多条（重点是已合并的修复 PR）；对方源码看了对应的几处。
**没读的**：`Shell/Island+Pull.swift`、`IslandView` / `IslandBoard` 的画法、`IslandBackdrop`、`ReminderGlow` / `ReminderPhrase` / `ReminderSound` / `ReminderSync`。这几块没有结论，不等于没问题。

## A. 代码里能确认的

### A1｜P1（跨全 App）｜27.3 只给了「选取 App」的部分授权时，我们以为有辅助功能授权
- **位置**：`Shell/Permissions.swift:90` `isAccessibilityTrusted { AXIsProcessTrusted() }`；这一族的后果在 `Shell/MediaKeys.swift:179-196`。
- **触发 → 结果**：27.3「系统与App保护覆盖」里给 Kitty 选「选取 App」而不是「覆盖系统保护」→ 判断照样是 true，`MediaKeys.status` 报 running、设置页不提示，但事件拦截收不到键，音量 / 亮度键还是系统的提示。同一个判断还管着粘贴 ⌘V、片段展开、访达 ⌘X、平滑滚动等，全仓库 80 来处用到。
- **依据分两半**：只查 `AXIsProcessTrusted()` 是代码确认的；「有一个 App 就返回 true」是 27.3 SDK `AXUIElement.h` 的说明（Rectangle PR #2015 引的），「拦截建得起来、但一个事件都收不到」来自 Rectangle PR #2022（已合并）、VoiceInk #1089 → PR #1096（已合并）。**没在本机切授权复现**；`macos/PLAN.md:5153` 记着别的会话试过查询、本机给的是完整授权所以问谁都答有，「验不了」。
- **对方**：VoiceInk #1089 / #1096，Rectangle #1974 / #2015 / #2022，DockDoor #1772，boring.notch #1803 / #1813 / #1814，Loop #1212，MonitorControl #1945 / #1956，Mos #1070 / #1107。做法：27.3 起用 `AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionTargetBundleIdentifier": "*"])` 查「对全部 App」，分成没有 / 部分 / 完整三态。
- **最小修法**：`isAccessibilityTrusted` 在 27.3 起改查全部 App；只有部分授权时提示写明「只给了选中的 App，要选『覆盖系统保护』」。
- **怎么验**：27.3 上给 Dev 版只选一两个 App，开「音量和亮度」按音量键，再试粘贴；设置页应当说是部分授权。
- 和 `findings/recording.md` 的 A2 是同一处，改一次就行。

### A2｜P2｜电量已经 ≤10% 时，低电量提示会弹两遍
- **位置**：`Shell/SystemNotices.swift:134-137`（`warned.insert(threshold)`）、`:175-178`（`lowBattery`）。
- **触发 → 结果**：电量 8% 时拔掉电源（或这时启动 App、打开这个开关）→ 先弹 10% 那一档，`warned = [10]`；下一次电源回调（一般一两分钟内）20 这一档还没记过、8 ≤ 20 → 又弹一遍「电量低」。
- **原因**：`return [10, 20].first { percent <= $0 && !warned.contains($0) }`，弹了低的那档没把高的一起记上。单测 `KittyToolsTests/SystemNoticesTests.swift:11-19` 测了 `[20]` 和 `[10, 20]`，没测 `[10]`。
- **对方编号**：没有，读代码看出来的。
- **最小修法**：`warned.formUnion([10, 20].filter { $0 >= threshold })`。
- **怎么验**：把「记哪几档」并进纯函数，单测补「8%、已记 [10] → nil」。

### A3｜P2｜「加入会议」只认主机不看路径，会打开录像、频道、帮助页
- **位置**：`Shell/NextEvent.swift:574-604`（`meetingHosts` + `meetingURL`）：依次看日程网址、地点、备注，取第一个主机对得上的。
- **触发 → 结果**：备注里真的入会链接前面有同一家的别的链接——上次录像 `…zoom.us/rec/share/…`、`support.zoom.us/hc/…`、Teams 频道 `teams.microsoft.com/l/channel/…`、`help.webex.com`——「加入会议」打开的是那一个。开始时的边框 / 全屏卡（`:353`）用的也是它。标准邀请信里入会链接在最前，不受影响；自己写的例会备注最容易碰上。
- **原因**：`meetingHosts.contains(where: { host == $0 || host.hasSuffix("." + $0) })` 对上就返回。用同样三条链接核对过，挑中的是录像。#1068 原文那种（帮助页包在 `google.com/url?q=` 里）我们反而不会中：google.com 不在名单里。
- **对方**：MeetingBar #1068 → PR #1087（未合并，挡掉 `/hc/`）、#755（Teams 挑成只打开 App 的那条，还开着）。
- **最小修法**：先在候选里找路径像入会的（`/j/`、`/w/`、`/my/`、`/wc/`、`l/meetup-join`、`/meet/`、`j.php` 等），一个都没有再退回现在的「第一个」。不会让现在能用的变成不能用。
- **怎么验**：`NextEventTests` 加一条：录像、频道、入会依次排，要挑中入会；原有几条不变。

### A4｜P2｜开始和结束是同一刻的日程，边框 / 全屏卡一闪就没
- **位置**：`Shell/NextEvent.swift:358` `alertEnds = min(entry.start + grace, entry.end)`；`:259`、`:274-280`；`pick` 的 `$0.end > now`（`:520`）。
- **触发 → 结果**：「日程开始时」选边框或全屏，建一个 15:00–15:00 的日程（别的日历同步来的时间点提醒常是这样）→ 到点卡片出来，`alertEnds` 就是开始那一刻，50 ms 到 1 秒后下一次 `refresh` 把它收掉；刘海上的「已开始」也不挂。提示音照响，人抬头时已经没了。
- **对方编号**：没有，读代码推的。
- **最小修法**：结束不晚于开始的，结束时刻按 `start + grace` 算（放在 `entry(_:)` 里换一次最省，但第二行的时间会跟着变，得另留原来的结束时刻）。
- **怎么验**：把收起时刻抽成纯函数加一条单测；真机建一个零时长日程看卡片停不停 5 分钟。

## B. 需要真机确认的

### B1｜P1（跨全 App）｜27 上用 Siri App 时可能莫名弹出主界面，或把设置窗拉到前面抢键盘
- **位置**：`App/AppDelegate+Lifecycle.swift:922-948`（`applicationShouldHandleReopen`）：不看是谁发的；没有普通窗口就 `showHome()`，有就 `NSApp.activate()`。
- **触发 → 结果**：对方报的是 macOS 27 打开 Siri App、新建对话、切历史时，系统给在跑的菜单栏 App 发一次「再打开」，每次都弹出窗口。我们收到会照样出主界面。
- **对方**：MonitorControl #1894 / #1917（27.0 beta 和 RC 多人复现）→ 4.4.0：读当前苹果事件的发送方进程，bundle id 含 workflow / shortcut 的不理。
- **没确认的**：Siri App 会不会给 Kitty 发、27.3 上还有没有。
- **最小修法**：同样看发送方，用黑名单，只挡 workflow / shortcut；认不出发送方的照旧打开——别照它「认不出就不理」，访达、程序坞、第二个实例转过来的都要靠这条回来。
- **怎么验**：27.3 上开着 Kitty，打开 Siri App、新建对话、点两条历史，看主界面出不出；再开着设置窗做一遍。顺手把发送方的 bundle id 记进日志。

### B2｜P2｜换歌后封面整首都是上一首的
- **位置**：`macos/KittyToolsNowPlaying/MediaRemote.swift` 的 `artwork(id:inline:)`。
- **触发 → 结果**：换歌那一下歌曲信息已经是新的，`MRNowPlayingRequest` 要回来的还是上一首的图 → 按**新**编号存进 `artworkCache`，这一首里再来通知也直接用缓存，岛上还照它取色。`main.swift` 的补读只管「没要到」，不管「要错了」。
- **对方**：boring.notch #1713（换歌后封面没换）；Atoll #404 / #738 / #957 是同类现象，但它读音乐靠脚本，不是同一条路。
- **没确认的**：系统会不会先给编号、后换图。
- **最小修法**：要回来的字节和上一首的一样、编号却不同时先不记账，1 秒后再要一次（同专辑本来就一样，多要一次没害处）。
- **怎么验**：Spotify、音乐、Safari 里跨专辑连着快切 20 次，每次停 3 秒，比岛上和控制中心的封面。

### B3｜P2｜27 上右边的耳朵盖住系统的「«」，点「«」变成了暂停
- **位置**：`Shell/IslandActivity.swift:167`（`wing = 36`）、`:263-266`（正在播放时整块右耳是播放 / 暂停钮）。
- **触发 → 结果**：刘海屏上菜单栏图标多到系统画出「«」，它紧挨刘海右边 → 放歌时右耳盖住它 → 收着的图标点不开，点下去是暂停。左耳同理可能盖住前台 App 靠近刘海的菜单。
- **对方**：boring.notch #1796 → PR #1797（未合并，指针靠近就把那一侧收回去）；Atoll #793 → #798、#942（都合并了：量前台 App 的菜单，放不下就收起耳朵）。
- **我们定过的**：拍板 B1 只定了每侧不超过 36 pt，没提「«」。
- **最小修法**：只在 27 上、量到「«」或菜单进了那 36 pt 时，指针靠近那一侧就把那只耳朵收回去。`MenuBarTidy/MenuBarItems` 已经会读这些位置。
- **怎么验**：27 刘海屏多开菜单栏 App 到出现「«」，放歌，点「«」。

## C. 他们做得更好、值得考虑的

1. **拆开 Outlook SafeLinks 和 Google 跳转里包着的会议链接**。公司 Exchange 的邀请常把链接换成 `*.safelinks.protection.outlook.com/?url=…`；我们只看外层主机，对不上 → 卡片上没有「加入会议」。MeetingBar #183、#964、#1000 都做了并合并。PLAN 里没定过不做。做法：`meetingURL` 里遇到这两种主机，取 `url` / `q` 参数再照原来的名单核一遍（最多拆三层），几行加一条单测，和 A3 一起改最省。
2. **同一刻的几个会各给一个「加入」**。MeetingBar #1075 → PR #1038（未合并）。我们写「已开始：A 等 2 个」，链接取第一个有的（`macos/PLAN.md:4429-4430` 写明这样定的），另一个会从卡上进不去。要的人不多，等有人提再做。

没列进来的：暂停的播放器顶掉还在放的那个（boring.notch #1394）——维护者说和控制中心一致、是有意的，我们也跟系统走；全屏日程卡加「稍后」（MeetingBar #1090）——PLAN 定过不要。

## D. 他们踩过、我们已经挡住的

**音量亮度键**
- 按下吞了、抬起没吞，键卡住（boring.notch #1825 / #1754）→ `Shell/MediaKeys.swift:85, 394`
- 只响左声道、左右平衡乱（boring.notch #1390 / #961，Atoll #70 / #73）→ `Shell/OutputVolume.swift:94`
- 拦截超时、醒来、授权变了以后失效（Atoll #751，boring.notch #898，MonitorControl #872 / #1868）→ `Shell/MediaKeys.swift:278` 和 `refresh`
- 运行中关掉授权后键盘事件全丢（Thaw #1930）→ 已补听授权变化，`macos/PLAN.md:5149`
- 音量自己一直往下掉（Atoll #892）→ 没有自己的连发定时器，只跟系统的连发
- 最大音量时按 + 不解除静音（MonitorControl #1936 / #1937）→ `Shell/MediaKeys.swift:331`
- 一格一格不匀（MonitorControl #1898）→ `Shell/MediaKeys.swift:401`
- 系统提示和自己的一起出（Atoll #87 / #419 / #668 / #908）→ 只吞键，不去停系统的提示进程
- 自动亮度后数不对（Atoll #852）→ `Shell/DisplayBrightness.swift` 每次现读

**正在播放**
- 服务进程残留（boring.notch #1560 / #1728）→ `macos/KittyToolsNowPlaying/main.swift` 的 `detach`
- 拖进度条后跳回去（boring.notch #1737，Atoll #965 / #553 / #957）→ `Shell/NowPlaying.swift:545`
- 时长、进度是怪数时闪退（Atoll #762）→ `Shell/NowPlaying.swift:602`
- 进度漂移（boring.notch #332）→ `Shell/NowPlaying.swift:587`，按时间戳算、不累加
- 随机 / 循环按钮不跟手（boring.notch #1807）→ 换档 300 ms 后再读
- 封面太大（Atoll #866）→ 缩到 256 的 JPEG
- 没封面时空着（boring.notch #1404）→ 用 App 图标

**岛的位置和窗口**
- 接拔屏、改分辨率、合盖、唤醒后跑位或不见（boring.notch #336 / #370 / #352 / #283 / #219 / #174 / #456 / #363，Atoll #327 / #836 / #696）→ `Shell/Island+Notch.swift:85, 103, 132, 189`
- 全屏时认错（boring.notch #706 / #1630 / #1763，Atoll #757 / #531）→ `Shell/Island.swift:483`
- 挡住菜单栏点击（boring.notch #1788 / #926）→ `Shell/Island.swift:893, 1606`
- 换内容时约束绕圈崩（Atoll #1003）→ `Shell/Island.swift:1613`
- 拖标签页误开、占位卡住、临时文件不清（boring.notch #875 / #1530 / #1127 / #1744，Atoll #682）→ `Shell/Island+Shelf.swift`
- 清掉旧活动误伤新的（Atoll #644 / #584）→ 活动按编号、任务可取消
- 倒数在合盖时停住（Atoll #271 / #381）→ 按绝对时刻算
- 空转耗电（boring.notch #1260 / #1607，Atoll #641 / #853）→ 图层动画，锁屏熄屏停（`ScreenWake`）

**系统提示**
- 日志流断了以后空转占满一个核（Atoll #891）→ `Shell/Subprocess.swift:254`
- 专注模式卡住、认错（Atoll #1014 / #332 / #249 / #992）→ `Shell/SystemFocus.swift:287, 321`；#1014 是 27.3 上的，它读的日志和我们不同，升级后顺手核一遍开和关
- 麦克风误报（Atoll #884 / #967 / #858 / #973）→ `Shell/OutputVolume.swift:132-164`
- 蓝牙一直轮询（Atoll #1025）→ `Shell/Headphones.swift` 只在连上时读一次

**日程**
- 重复日程编号一样，第二天不响（MeetingBar #946）→ `NextEvent.occurrence`
- 下一个会挑错（MeetingBar #967 / #351）→ `Shell/NextEvent.swift:513, 548`
- 别人拒绝被当成我拒绝（MeetingBar #224）→ `Shell/NextEvent.swift:404`
- 全屏卡接拔屏后错位（MeetingBar #941 / #1041 / #892 / #859）→ `Reminders/ReminderScreen.swift` 的 `screensChanged`
- 倒数停住（MeetingBar #181 / #243 / #6）→ 连续时钟，醒来、改时间、换时区都重算
- 备注转富文本泄漏（MeetingBar #953 / #984）→ 不转，只认链接、最多看 8000 字
- 入会链接尾巴多一个「>」（MeetingBar #727）→ NSDataDetector 认得对，核对过
- 启动就弹旧的（MeetingBar #695）→ 只在挂着的那一条刚开始时出

**提醒**：每月 31 号取月末、夏令时跳过的时刻往后取、回拨不响两遍、换时区照当地钟点、睡过头合成「错过了」→ `Reminders/ReminderSchedule.swift`、`ReminderCenter.swift`（这几条是照任务单逐项读代码核的，四个对标项目没有对应的提醒功能）

## E. 这一族改动前该查的关键词

- **boring.notch**：`notch position` `external display` `full screen` `album art` `now playing` `menu bar` `OSD` `CPU` `sleep wake` `27.3`
- **Atoll**：`live activity` `menu bar layout` `focus mode` `seek` `artwork` `HUD volume` `lock screen` `drag shelf` `battery drain`
- **MonitorControl**：`media keys` `accessibility` `HDMI volume` `mute` `built-in display` `sleep` `aggregate device` `Siri` `System & App Protection`
- **MeetingBar**：`meeting link detection` `safelinks` `zoom` `teams` `fullscreen notification` `overlapping` `recurring` `declined` `wake` `memory`
