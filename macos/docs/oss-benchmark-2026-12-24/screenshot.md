# 静态截图一族：框选遮罩、标注、打码、钉图、长截图、截图历史、缩略图、上传、保存

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

看的是 `仓库根目录`（320636e0）。路径从 `macos/KittyTools/` 起。
对标：macshot（sw33tLie/macshot）、Snapzy（duongductrong/Snapzy）看了源码和 issue / PR；flameshot 只看了带 MacOS 标签的 issue 标题和少数正文。

**全程只读代码，没构建、没跑测试、没做实机探针。** 「触发 → 结果」是照代码路径推出来的，靠对方报告的部分都写明了。
没有通读的：`ShotShelf`、`Clothesline*`、`ScrollStitcher` 260 行以后、`SelectionView+Drawing` / `+Toolbar`（只按关键词查过）。
没报的（别的会话在做）：钉图移动后不能缩放、一键关闭全部钉图。

---

## A 确认有的问题

### A1｜P1｜开着划词类软件时，框完一松手截图就自己拷贝收起了
- **文件**：`Screenshot/SelectionView+Keyboard.swift:130`（`performKeyEquivalent`）→ `:102`（`case .copy: output(.copy)`）；
  `Screenshot/AnnotateOverlay.swift:436–446`（`key(_:)`，拷贝后关掉标注遮罩）；`Screenshot/PinPanel.swift:869`（钉图当 key 时的 ⌘C）。
- **触发 → 结果**：开着同花顺、有道词典这类「鼠标拖完就替你发一次 ⌘C」的软件 → ⌥A 拖出选区松手，约 0.1 秒后合成的 ⌘C 落到当 key 的遮罩上
  → 截图立刻拷贝、收起，来不及标注、存储、钉图。在标注遮罩里画完一笔、拖动钉图之后同理（标注遮罩关掉；钉图盖掉剪贴板）。
- **为什么**：拷贝键只看按键和「是不是 key 窗口」，不看离刚才松开鼠标多久。规则、PLAN、HANDTEST 里都没提过这种情况。
- **对方**：macshot #477（作者贴了事件时间线：松手后 104 ms 来一个 ⌘C），修法在提交 068af55：拖动结束后 0.25 秒内的 ⌘C 吞掉。
  #391（有道词典，仍开着，没有回复）描述的现象相同，但没有证实是同一原因。
- **最小修法**：`mouseUp` 里拖动过的记下 `event.timestamp`；拷贝键到的时候差不到 0.25 秒就吞掉（返回 true、不做事）。三处共用一个判断。
  钉图是交给系统拖的（`performDrag`），不一定收得到 `mouseUp`，改用「窗口刚挪过」的时刻。
- **怎么验**：单测合成「拖动 → 松手 → 100 ms 后 ⌘C」不出结果、300 ms 后照常。真机装有道词典开划词，⌥A 框一次。

### A2｜P1（只影响用这种拖移方式的人）｜触控板「轻点两下拖移」没法拖框、没法挪选区、没法挪钉图
- **文件**：`Screenshot/SelectionView+Mouse.swift:56–60`、`:116–118`；`Screenshot/PinPanel.swift:710`。
- **触发 → 结果**：系统设置 › 辅助功能 › 指针控制 › 触控板选项，拖移样式选「不带拖移锁定」或「带拖移锁定」（轻点两下、第二下按住拖）→
  - ⌥A 后这样拖框：第一下轻点把鼠标下的窗口（或整屏）选中了，第二下一按就拷贝收起；录屏框选是直接开录。
  - 这样挪钉图：钉图直接关掉。
- **为什么**：这种拖移的那一下按下时 `clickCount` 就是 2，而我们在**按下**时就当双击处理：
  `if event.clickCount == 2, tool == nil, hit == nil, selection.contains(point) { return confirm() }`；钉图 `if event.clickCount == 2 { return close() }`。
- **对方**：macshot #467（同一个提交 068af55 修）：第二下松手、且没挪过 3 pt 才算双击；挪了就把那一下当普通按下重放。带单测。
- **我们自己的先例**：HANDTEST 启动台那批有一条专门测这种拖移样式，启动台处理过，截图没有。
- **最小修法**：按下时只记「可能是双击」，`mouseUp` 时没拖开（< 3 pt）才 `confirm()` / `close()`。拖开了：选区是刚才那一下单击选中的 → 从这一点重新拉框；否则当挪选区。
  钉图：第二下先不调 `performDrag`，挪过 3 pt 再调；没挪就松手才关。
- **怎么验**：单测合成 `clickCount == 2` 的按下 + 拖动，断言没出结果、选区变了；真机换一次拖移样式试 ⌥A 和钉图。

### A3｜P2（偏隐私和磁盘）｜截图历史的原图会变成界面里看不见、清不掉的孤儿文件
- **文件**：`Screenshot/ShotHistory.swift:708–723`（删行后另起 Task 删文件）、`:121–151`（打开时只读库、按库清过期）、`:817–840`（先写文件再入库）；
  `Storage/Backup.swift:31`（备份里 `DROP TABLE IF EXISTS shots`）、`:273–299`（`setAside` 只管库、`images/`、`backups/`）；`Settings/ScreenshotTab.swift:488–489`。
- **触发 → 结果**：
  1. 数据库打不开，选「用备份」或「重新开始」→ 截图历史窗口空了，但 `shots/` 里的原图（默认上限 2 GB）全留在盘上，不计入上限，设置里「现在清空…」是灰的，用户没有办法删。
  2. 点「现在清空」或删几条后马上退出、或写完图还没入库时闪退 → 用户以为删了的截图还在盘上。
- **为什么**：文件只跟着库里的行删，没有一步「目录里有、库里没有的删掉」。剪贴板的图片有这一步（`Clipboard/ImageStore.swift:64`，启动时在 `App/AppDelegate+Lifecycle.swift:59` 调），截图历史漏了。
- **对方**：macshot #128（清空历史后临时文件还在，已修）。
- **最小修法**：启动时照 `ImageStore.removeOrphans` 做同一步，认 `<UUID>.png` 和 `<UUID>-t.png`，只删启动之前就有的文件。
  注意：库这次打不开、历史没读出来时不能清。
- **怎么验**：单测在临时目录放「有行的 / 没行的 / 刚写的」三种文件，开库后只有没行的没了。

### A4｜P2｜快门声在主线程同步播放，音频设备起得慢时整个 App 卡住
- **文件**：`Screenshot/FlyCard.swift:317–329`（`shutter = NSSound(contentsOf:byReference:); shutter?.play()`）；调用处 `App/AppDelegate+Screenshot.swift:153、207、788`，都在编码、写剪贴板之前。
- **触发 → 结果**：默认输出是刚从休眠里唤醒的蓝牙耳机、USB 声卡 → 截图后 App 停住，直到设备起来；拷贝成图像时这段时间 ⌘V 还是旧内容。
  卡多久来自对方的报告（采样约 9 秒都停在 `-[NSSound play]`），我们没有实测。
- **对方**：macshot #418（改到后台串行队列用 AVAudioPlayer）；#443 是同一个声音打断正在放的音频。
- **最小修法**：换成 `AudioServicesPlaySystemSound`（交给系统播，按说不等设备，改完要照下面验一遍）。规则只要求跟随开关和系统音效设置（mac-overlay-panel rule.md:162），没有非用 NSSound 的理由。
  同样写法还有 `Shell/Chime.swift`、`Reminders/ReminderSound.swift`、`Shell/MediaKeys.swift`、`Shell/PublicLinks.swift`，可以一起看，但它们不挡在写剪贴板前面。
- **怎么验**：默认输出设成休眠了的蓝牙耳机，截图后立刻 ⌘V；同时 `sample` 主线程。

### A5｜P2｜铺满整屏的透明悬浮窗让「悬停选窗口」失灵
- **文件**：`Screenshot/ScreenCapture.swift:366–402`（`windowFrames`：层级 0 到程序坞之间、alpha > 0、宽高 ≥ 20 就收，没有别的条件）。
- **触发 → 结果**：开着 Aqua Voice、Cua Driver 这类在每块屏上铺一扇透明窗口的软件（对方实测层级 3 / 0，alpha 是 1）→ ⌥A 后悬停、单击永远是整块屏，选不中真正的窗口。拖框不受影响。
- **对方**：Snapzy #753（未修；两个不同软件的报告，建议跳过盖满整屏且没标题 / 截不出内容的候选）。
- **最小修法**：盖满整块屏（含菜单栏那一条）、不是前台 App、后面同一块屏还有普通窗口的那一扇跳过。拿不准就借 `Screenshot/WindowShot.swift:182` 的 `fits`（认得出几乎全透明的窗口）。
- **怎么验**：`windowFrames` 是纯函数，单测加「有透明整屏窗」「真的全屏 App」两组。

### A6｜P2｜比截图遮罩层级还高的置顶窗口露在遮罩上面
- **文件**：`Screenshot/RegionSelector.swift:644`（`popUpMenu + 1`，即 102）。
- **触发 → 结果**：开着哔哩哔哩的置顶小窗（对方实测层级 99999）或层级 1000 的置顶工具 → 按 ⌥A，那一块不压暗、鼠标落到它身上，没法从那里起框。画面本身照样冻结进去。
- **对方**：Snapzy PR #957（未合）：开遮罩时抬到屏上别家最高的窗口 +1，不超过光标那一层。
- **最小修法**：冻结时已经有窗口表，取别家最高层级，`level = max(popUpMenu + 1, 最高 + 1)`，封顶在光标层以下。
  要一起看的：录屏点按圈和摄像头是 `popUpMenu + 2`，得跟着抬；麦克风授权框会被压住（rule.md:134，已经改成遮罩收起后再问）。
- **怎么验**：开一扇层级 1000 的小测试窗口，⌥A 看压没压暗、能不能从它上面起框。

---

## B 需真机确认

### B1｜P2｜框选开着时锁屏、睡眠、拔外接屏、改分辨率
- **文件**：`Screenshot/RegionSelector.swift`、`Screenshot/SelectionView*.swift` 没有任何这类监听；`App/AppDelegate+Lifecycle.swift:70–92` 锁屏 / 睡眠 / 醒来也不收框选；`App/AppDelegate+Screenshot.swift:614` 框选期间热键一直停着。
- **推断**：醒来后旧的冻结帧还盖着整块屏，看着像屏幕卡死，全局热键也没反应，要按 Esc。拔掉的那块屏的遮罩可能被系统挪到剩下的屏上叠着。
  缓解：鼠标一动就拿回键盘（`SelectionView+Mouse.swift:24`），所以 Esc 多半管用。
- **对方**：macshot #231（醒来后看不见的遮罩吞掉一块屏的点击三天）、#522（屏幕变化后遮罩出在错的屏上）。这两条根因是常驻遮罩池，我们每次新建，所以不会一模一样。
- **修法**：没画标注时，锁屏 / 屏幕参数变化就 `finish(nil)`；画了标注的锁屏时留着、屏没了才收。
- **怎么验**：⌥A 后锁屏再解锁；⌥A 后拔外接屏。看遮罩还在不在、Esc 和热键好不好使。

### B2｜P2｜屏幕多时冻结会不会很慢
- **文件**：`Screenshot/ScreenCapture.swift:132–146`（每块屏一个 Task 并发截），`:190`（5 秒超时后岛上说「截屏没有响应」）。
- **对方**：macshot #348 / PR #349：macOS 26、4 块屏，并发时被系统服务排成一串、共 4.2 秒；改成指针所在的屏先截、一块块来，降到 0.2 秒。他们用的是按矩形截的新接口，我们用的是另一种，不一定有同样的问题。
- 规则里写着并发是有意的（rule.md:132，体检 B47），没有附实测数。「只冻结鼠标所在的屏幕」（默认关）能绕开。
- **怎么验**：两块屏以上的 26 / 27 机器上量「并发」和「逐块」各要多久。逐块不慢就改。

### B3｜P2｜访达按空格的快速查看窗口，悬停选不中或选到后面的窗口
- **文件**：`Screenshot/ScreenCapture.swift:366–402`（悬停列表）、`:69–70`（`onScreenWindowsOnly: true`）、`Screenshot/WindowShot.swift:78–102`。
- **对方**：macshot #220（未修）、Snapzy #585 / #380 / PR #588：快速查看的窗口归系统的 QuickLookUIService，系统可能报成「不在屏上」。
- **推断**：我们的冻结帧里多半有它（只排除自家窗口），悬停列表里不一定有。单独截窗口列不到时会退回冻结帧，不会截错。
- **怎么验**：访达里空格预览一个 PDF → ⌥A 悬停、单击；「隐藏桌面图标」开、关各一次。

### B4｜P2｜屏幕外窗口攒到几千扇时，长截图一开始卡几秒
- **文件**：`Screenshot/ScrollCapture.swift:111–112`（`onScreenWindowsOnly: false`，有意的：不这样列不出自己的 App）。
- **对方**：Snapzy #838 / PR #839：一个系统输入法辅助进程开机 20 天攒了 8145 扇窗口，列一次 2–5 秒；只列在屏的 26–59 ms。普通截图我们已经只列在屏的。
- **怎么验**：开机很久的电脑上按 S，看面板多久出来。窗口少的机器上量不出来。

### B5｜P2｜鼠标工具把滚轮反向时，长截图自动滚动可能误报「已经滚到底了」
- **文件**：`Screenshot/ScrollCapture.swift:658`（发到 HID 层）、`:592–599`（连着 3 帧不动就停）。
- **对方**：macshot PR #510、#186：HID 层会被 Mac Mouse Fix、LinearMouse 改方向，改发到会话层就绕过了。
- **推断**：我们发现方向反了会自己翻过来（`wheelSign`），所以平常没事；只剩「正停在页顶、又被反向」时画面不动，三帧后停。我们发的是连续的像素滚动，Mac Mouse Fix 只改一格一格的，要装 LinearMouse 且连触控板也反向才会碰到。
- **修法**：一个词，`.cgSessionEventTap`。**怎么验**：开着 LinearMouse 的反向滚动，在网页顶上开自动滚动。

（macshot #454「外接屏开着夜览时截图发黄」读代码看不出来，有外接屏时顺手看一眼即可。）

---

## C 他们做得更好、值得考虑的

1. **存下来的截图带上系统的「这是截屏」标记**：Snapzy #503 / PR #892 / PR #912、macshot #573 / PR #572。写 `com.apple.metadata:kMDItemIsScreenCapture` 之后，访达桌面叠放会归进「截屏」，聚焦能按种类搜到。
   Snapzy 补了第二刀：改写文件（标注后重存）时要保留。我们全仓库没有写过，PLAN、规则里也没提过。要的人不多（两个项目各一条），但做起来就是存盘后写一个扩展属性。
2. **导出时统一成 sRGB 的选项**：macshot #105（63 条评论）、Snapzy #845 / PR #848。广色域屏或自己校色的屏截的图，贴进不认颜色描述文件的软件会发灰。
   我们现在保留屏幕原来的描述文件（颜色本身没错），没有选项；PLAN、规则里没有拍板不做。

---

## D 他们踩过、我们已经挡住的

**遮罩和多屏**
- macshot #231 #522、Snapzy #467 #499 #561 #888（常驻遮罩池卡住、出在错的屏、旧遮罩截进画面）：每次新建、当场读屏幕列表，自家遮罩不进画面，`Screenshot/RegionSelector.swift:640–648`、`Screenshot/ScreenCapture.swift:125`。
- Snapzy #320（框选中切桌面后键盘失灵）：`RegionSelector.swift:645` 所有桌面都在 + `SelectionView+Mouse.swift:24` 鼠标一动拿回键盘。
- Snapzy #597 #695 #701 #705（27.2 上十字不跟手）：显示链每帧补读光标，`SelectionView+Mouse.swift:508–518`。
- Snapzy #566（框选用的事件拦截越攒越多，全系统鼠标发涩）：框选不建事件拦截。
- flameshot #2292 #2456 #2886（截图时跳到别的桌面）、Snapzy #495 / PR #967（编辑窗口开在别的桌面）：遮罩和标注遮罩都是不激活的面板，`RegionSelector.swift:641`。
- Snapzy #830（框完再截，菜单已经收了）：先冻结再框，rule.md:132。
- Snapzy #943（指针在屏幕最上沿找不到屏）：`Shell/OverlayPanel.swift:1419` 含上边。
- Snapzy PR #697（松手位置不准）：用事件自己的坐标，不现读鼠标。
- flameshot #2945 #3093 #3505（睡醒、拔屏后屏幕列表是旧的）：每次截图现读。
- macshot #437（长截图完了工具栏还留着）：结束只有一条路径，面板在里面收。
- 截屏服务不返回：5 秒超时并提示，`ScreenCapture.swift:190`（HANDTEST 第 19 条）。

**画面**
- macshot #499 #500（26 上按矩形截会欠画）：用的是按显示器过滤的接口。
- Snapzy #308 #414 PR #452、macshot #291 #294（外接屏上画面错位、黑边、被放大）：每块屏按自己的 `pointPixelScale`，`ScreenCapture.swift:136`。
- macshot #204 #228 #261（指针进画面）：`ScreenCapture.swift:139`、`ScrollCapture.swift:121`。
- Snapzy #371 #374（长截图第一帧和后面的对不上）：首帧和后续同一份配置。
- Snapzy #533 #538 #609 #820（长截图接缝错）：逐段复核，对不上不接，`Screenshot/ScrollStitcher.swift`。

**标注**
- macshot PR #583 #590（打码能被还原）：先缩成大格丢掉信息再画，另有涂黑；PR #578（1 倍屏上块大一倍）：块大小按点算。都在 `Screenshot/Annotation.swift:1199`。
- macshot #305（文字标注后 ⌘Z 闪退）：每个输入框自己的撤销栈，`SelectionView+Text.swift:112`。
- macshot #214 #322（别的键盘布局下快捷键错位）：按打出来的字认，`Shell/HotKeyCenter.swift:401`。
- macshot #218（小键盘 Enter 不认）：`SelectionView+Keyboard.swift:39`、`AnnotateOverlay.swift:449`。
- macshot #333（长截图按了 Esc 还是存了）：Esc 两下就是放弃、不出图，`ScrollCapture.swift:429`。

**出图**
- macshot #117 #309 #393 #398 #402 #415（贴进 Teams、远程桌面失败）：剪贴板只写 PNG。
- macshot #483（拷贝写了好几次剪贴板）：一次拷贝只写一次，`Screenshot/ScreenshotOutput.swift:339`。
- macshot #584 #586（DPI 不对，贴进文档大一倍）：`ScreenshotOutput.swift:91`。
- macshot #344（同名覆盖）：`ScreenshotOutput.swift:279`。
- Snapzy PR #486（佛历、和历的年份进文件名）：公历，`ScreenshotOutput.swift:248`。
- Snapzy PR #491 #811（S3 自定义端口、对象名编码）：`Screenshot/ShotUpload.swift:318–327`；#719（对象名撞）：时间 + 随机。

---

## E 以后改这一族之前先查这些词

- **macshot**：`double-click`、`clickCount`、`synthetic Cmd+C`、`replayd`、`under-painted`、`stale overlay`、`wake from sleep`、`capture sound`、`color profile`、`scroll capture`
- **Snapzy**：`Quick Look`、`transparent overlay window`、`window level`、`frozen`、`crosshair 27`、`off-screen windows`、`ICC`、`scrolling capture`、`sticky`、`SigV4`
- **flameshot**（加 `--label MacOS`）：`external display`、`sleep`、`Spaces`、`permission`、`pin`、`resolution`、`memory leak`
