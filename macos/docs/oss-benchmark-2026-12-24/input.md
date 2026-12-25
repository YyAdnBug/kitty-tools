# 输入一族：平滑滚动、触控板手势、鼠标按键、键位映射、保持唤醒、睡眠关蓝牙、全 App 的事件拦截

> 2026-12-24 对标排查的原始报告，归档只查不改。**修法以同目录 `README.md` 为准**（这里的「最小修法」有的会误伤别处，理由在 `refute.md`）；提到的 `scratchpad/bin/…` 小脚本没进仓库。

看的是 `仓库根目录`（`claude/v0120`，bcd1f4c3）。路径从 `macos/KittyTools/` 起。
对标：Mos、linearmouse、mac-mouse-fix（下称 MMF）、MiddleClick、KeepingYouAwake（KYA）读了源码和 issue；Karabiner-Elements 只读 issue；
另为核对 27.3 授权看了 VoiceInk、Rectangle、Thaw 的几条。认真看过的 issue / PR 约 90 条。

**全程只读代码，没构建、没跑测试、没做实机探针。**「触发步骤 → 错误结果」是照代码路径推出来的；靠对方报告的部分都写明了。

---

## A 确认有的问题

### A1｜P1｜macOS 27.3 只「选取 App」的部分授权，被当成已授权
- **我们的文件**：`Shell/Permissions.swift:90`（`static var isAccessibilityTrusted: Bool { AXIsProcessTrusted() }`），全 App 约 77 处用它；
  例：`Shell/Paster.swift:150,165`、`Translate/SelectionReader.swift:67`、`Shell/MouseButtons.swift` `apply()`、`Shell/MediaKeys.swift` `apply()`。
- **触发 → 结果**：27.3 上把 Kitty 加进 系统设置 › 隐私与安全 › 系统与App保护覆盖，系统问「覆盖系统保护」还是「选取App」，用户选了后者（看着更稳妥）
  → 设置里各处显示「已授权」「在跑」，但：剪贴板 ↩ 粘贴没反应也不报错、划词取不到、平滑滚动 / 鼠标按键 / 音量键 / 访达 ⌘X⌘V / 片段展开都不生效，
  没有一处告诉用户为什么。设置页现有的退路是「关掉再打开」，关了再开还是同一档，修不好。
- **为什么**：部分授权时 `AXIsProcessTrusted()` 照样答 true（VoiceInk、linearmouse、Rectangle 都这么记）；会话层拦截建得出来但一个事件也收不到、
  HID 层的返回 NULL，合成按键被系统丢掉。我们的代码只在 27.3 上改了那一栏的名字（:83–88）和弹框的退路（:97–114），没有「只给了一部分」这个状态。
- **本机能核到的**：27.3 的 `SecurityPrivacyExtension` 文案表里确有 `ACCESSIBILITY_ADD_CHOOSE_APPS`「选取App」、`ACCESSIBILITY_ADD_BYPASS`「覆盖系统保护」。
  PLAN.md:5153 记过「27.3 的有限授权查询验不了（本机不管问谁都答有）」——那台机器给的是完整授权，答有是对的；所以这是知道、但没做的一条。
- **对方**：VoiceInk #1089 / PR #1096（分 完整 / 只选了几个 App / 没给 三态）；linearmouse PR #1572、#1573；Rectangle #1974 / PR #2022；MMF #2141、#2147、#2140、#2138；
  Karabiner #4625。
- **最小修法**：27.3 起再问一次 `AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionTargetBundleIdentifier": "*"])`（这两个常量老 SDK 里没有，用字面量，
  同 :96 的写法），`isAccessibilityTrusted` 只认完整的；另加一个「只给了几个 App」的状态，权限那几行写「现在只能控制选中的几个 App，
  要改成『覆盖系统保护』」。集中在 `Permissions` 一处改，77 处不动。VoiceInk 特意不用 `CGPreflightPostEventAccess()`：它会一直记着第一次的答案。
- **怎么验**：27.3 上把 Dev 版从名单里删掉，用「+」加回来、选「选取App」只勾一个 App → 设置里应显示「只给了一部分」；再改成「覆盖系统保护」→ 约一秒后各功能自己起来。

### A2｜P2（高回报率鼠标上明显）｜边缘滑动只要设了一条边，全系统每次指针移动都要等 Kitty 回话
- **文件**：`TrackpadGestures/EdgePointer.swift:277`（`pinTypes = [.mouseMoved]`）、`:334–347`（会吞事件的拦截，建好就 `tapEnable(… true)` 一直开着）。
  同类：`Shell/MouseButtons.swift:432`，设了任何一颗鼠标键，中键 / 侧键的**拖动**也全程经过会吞事件的拦截。
- **触发 → 结果**：触控板手势里给任一条边设了动作（默认关），再用 1000–8000 Hz 的鼠标快速移动 → WindowServer 每个移动事件都同步等我们这条线程，
  CPU 高、指针和拖窗口发涩。没碰触控板也一样付这个代价。鼠标按键那条是 CAD、Blender 里按住中键平移时。
- **为什么**：同一个文件里接点按的拦截已经因为这个理由做成「平时关着、有手指搭着才开」（`settleClicks`，文件头写着原因），钉指针的那个没跟着做。
- **对方**：linearmouse #1380（采样栈停在 `add_event_vector_to_tap`）、#1166、#915，PR #1412 改成只在要用时才收移动事件；MMF 只在拖动手势进行中才开移动拦截。
- **最小修法**：钉指针的拦截建出来先关上；`PointerPinShared.frame` 里 `phase != .none`（手指落在设了动作的边上）时开、松开时关，套用 `ClickTapPort` 那套开关。
  被系统停用后的重开（:385）改成「该开着才开」。鼠标按键：拖动那种放进第二个拦截，只在吞着一次按下时打开。
- **怎么验**：`CGGetEventTapList` 只读列一遍，手指离开触控板时那一条应是关着的（可并进现成的 `EdgePointerLiveTests/clickTapIdlesOff()`）；高回报率鼠标画圈看 WindowServer 的 CPU。

### A3｜P2｜睡眠关蓝牙：开盖几秒内又合上，蓝牙可能整晚开着，外设名单也丢了
- **文件**：`BluetoothSnooze/BluetoothSnooze.swift:106–143`（`restore`）、`:86–104`（`willSleep`）、`:146–153`（`reconnect`）。
- **触发 → 结果**（两个窗口）：
  1. 开盖后蓝牙还没真的打开（最多等 10 秒）就又合盖 → `willSleep` 看到 `isOn == false` 直接返回，这次不记账；而「打开」的命令已经发出去了，蓝牙可能在睡着时开起来
     （耳机被抢走，正是插件要防的），或者一直关着、下次醒来也不再开（`held` 已经清掉）。
  2. 蓝牙开了、还在 `reconnect` 开头那 2 秒里又合盖 → 这时 `pending` 还是空的，没自己连回来的键盘 / 鼠标不会被记进新名单，下次醒来不连。
- **为什么**：`:109`、`:111` 在确认蓝牙开了**之前**就把 `held` 和 `devices` 删了；`pending = addresses` 在 `:153`，晚于 `:148` 的 `sleep(2)`。
- **对方**：Bluesnooze #43、#52 一类（我们文件头引过）；Karabiner #4612 是同一种形状（醒来后的延时把睡着的时间也算进去、状态先清后确认）。
- **最小修法**：① `restore` 里先 `pending = devices`；② `held` 等看到 `Bluetooth.isOn == true` 再删；`willSleep` 开头若 `held` 还在（上一轮没恢复完），
  把 `pending` 写回 `devices`、`setOn(false)`，不看 `isOn`。
- **怎么验**：把「记账」抽成纯函数加两条单测（恢复到一半又睡：held 还在、名单不丢）；真机开盖 1 秒合上、等一分钟，看手机上耳机有没有被抢。

### A4｜P2（概率很低，一行的事）｜挪菜单栏图标时第二个拦截建不起来会漏掉第一个
- **文件**：`MenuBarTidy/MenuBarMover.swift:372–381`：`guard let firstPort…, let secondPort… else { return finish(false) }`，这时 `first` 还没赋值，`finish` 里的
  `CFMachPortInvalidate` 轮不到它。
- **触发 → 结果**：第二个 `tapCreate` 返回 nil（授权刚被关掉、系统拒绝）→ 每试一次漏一个拦截登记，直到退出 Kitty。
- **对方**：Karabiner #4498 / PR #4508 量过：拦截端口创建时引用计数是 2，只放手不作废就一直挂在窗口服务器上，一次漏一个，攒到上千个时全系统拖窗口延迟约 1 秒；出错的那条路同样漏。
- **最小修法**：建出 `firstPort` 就先存进 `first`，再建第二个。其余七处每条退出路径都有 `CFMachPortInvalidate`，逐个看过。

---

## B 需真机确认

### B1｜P1（很可能是真的）｜开着平滑滚动，在弹出列表里拨一格滚过去二三十项
- **文件**：`SmoothScroll/ScrollTap.swift:260`（`decide`，只有程序坞算「一格一项」）、`:501`（`frame`：连续、不带阶段的像素帧）、`SmoothScroll/ScrollSmoothing.swift:245`。
- **触发 → 结果**：网页里的长 `<select>`（国家、时区）、Office 的字体列表、系统的长弹出菜单，拨一格 → 预计一格跳过 20 多项。
- **为什么**：这类控件按**收到几个滚动事件**走，不看像素。我们一格拆成约 28 帧（PLAN 平滑滚动「测试」那条：3 行 = 120 点、28 帧），帧的形状和对方出问题的那种完全一样。
  ScrollSmoothing.swift:244 的 ponytail 只写了幻灯片、相册翻页，没提弹出列表；HANDTEST 里也没有这一条。
- **对方**：MMF #746（21 条评论，作者复现，「一格 29 项」）、linearmouse #785、Mos #1085（维护者认定：按事件帧数响应的控件会被成倍放大，和 #518 预览单页、#737 PPT 放映同类）。三家都没修好，只让用户按修饰键或停用。
- **最小修法**：一段滑动开始时（`timer == nil`）看有没有弹出菜单那一层（101）的窗口开着，有就原样放过（只反向）；现成的判断在 `MenuBarTidy/MenuBarItems.swift` `menuIsOpen()`。
  别在拦截回调里列窗口：主线程听系统的菜单开合，写一个布尔给滚动线程。
- **怎么验**：普通鼠标，Safari / Chrome 打开有国家下拉框的网页拨一格；对照按住 ⌥。顺手看「日历」月视图会不会顿、倒着跳一下（linearmouse #1290，作者复现；Mos #793）。

### B2｜P2｜两个用户都登录、都开着 Kitty 时，触控板手势 / 启动台捏合在其中一个用户里失灵
- **文件**：`Shell/Touchpad.swift` `listen()`（约 :365–390）：只听醒来和插拔，会话切走时不放开设备。
- **为什么 / 对方**：MiddleClick #127、#75、PR #172（已合）：两个会话同时占着同一块触控板，私有框架就不再可靠地送帧，macOS 26.5.2 上复现；它、Mos、linearmouse、MMF 都是切走就停、切回再起。
- **最小修法**：`sessionDidResignActive` → `stopDevices()`，`sessionDidBecomeActive` → `restartSoon()`。
- **怎么验**：两个账户各开一份，来回快速切换，看三指轻点。

### B3｜P2｜快速切换用户回来后，鼠标按键、音量 / 亮度键可能不归 Kitty 管了
- **文件**：`Shell/MouseButtons.swift:238,252,300`、`Shell/MediaKeys.swift:122,138,151`：`locked` 只在收到「解锁」通知、醒来、Kitty 到前台时才改回 false。
- **触发 → 结果**：切到另一个用户，期间电脑睡过又醒（`refresh` 读到会话不在前台，写成 true），切回来时系统不一定发「解锁」→ 设好的侧键交回给系统、音量键不走岛，直到下次醒来或点开 Kitty。
- **旁证**：我们自己在 `KeepAwake/KeepAwake.swift:19–21` 写过「切回来时不一定发解锁」，那边另听了会话切回；提醒、状态屏、亮屏也听了，这两处没有。对方 Mos #324、PR #500，linearmouse #112。
- **最小修法**：两处各加一个 `sessionDidBecomeActiveNotification` → `refresh`。

### B4｜P2｜锁着屏时在触控板上捏一下，启动台在锁屏后面开了
- **文件**：`Launchpad/Launchpad.swift:425`，`App/AppDelegate.swift:348` 的 `canOpen` 没看 `InputBlock.isSessionAway`；触控板手势那边挡了（`App/AppDelegate+Entry.swift:369`）。
- **触发 → 结果**：启动台开着捏合、系统捏合关着，锁屏时四指捏 → 解锁后一整屏启动台。锁屏时帧来不来要实测（PLAN.md:3392 的说法是会来）。
- **对方**：MiddleClick #75 / PR #87（后台会话照样收到手势）。**修法**：`canOpen` 加一句 `!InputBlock.isSessionAway`。

### B5｜P2｜合成事件被系统拒收时，鼠标滚轮整个不动
- **文件**：`SmoothScroll/ScrollTap.swift:260–275`：吞掉真的那一格、再 `postToPid` 发帧，不知道帧有没有送到。
- **触发 → 结果**：系统拒绝本进程合成事件（日志「Sender is prohibited from synthesizing events」）而拦截还活着 → 所有 App 里滚轮没反应，直到退出 Kitty。
- **对方**：MMF #2065：从「下载」文件夹直接运行、或连续开机 35 天后出现，用户以为鼠标坏了。
- **最小修法**：线程起来和醒来时，发一个距离为 0、带记号的滚动到会话层，看它回不回得到拦截里（记号的识别现成有）；回不来就记 `failed`、滚轮原样放过。
  这一招顺带能认出 A1 的部分授权。**怎么验**：很难人为复现，先只加自检和日志。

### B6｜P2｜键位映射：ISO 键盘（英国、欧洲的 Mac）上「`」映到的可能是 § 键
- **文件**：`KeyRemapping/HIDKey.swift:36–37`：0x35 写成「`」，0x64 写成「Non-US \」。
- **触发 → 结果**：ISO 键盘的人想改左 Shift 旁边那颗 ` 键，在列表里选「`」→ 改到了左上角的 §；选不到「§」，也看不懂「Non-US \」。目标键选「`」同理。
- **对方**：Karabiner #2027、#1032、#4566（系统在 ISO 键盘上把这两颗的键码对调）、#1322、#2841、#2985（反复有人问 § 是哪一个）。
- **最小修法**：只改两个名字：「`（ISO 键盘上是 §）」「ISO 键盘左 Shift 右边那颗」。**怎么验**：要一把 ISO 键盘。

### B7｜P2｜键位映射对这台 Mac 上别的登录用户也生效
- **文件**：`KeyRemapping/HIDKeyMapping.swift:88`、`KeyRemapping.swift` `start` / `stop`：写的是键盘服务的系统属性，只在移除插件和退出时撤。
- **触发 → 结果**：A 把 Caps Lock 映成 Control，快速切换到 B → B 的 Caps Lock 也变了；B 也开着 Kitty、设了不同的 → 报「已有其他映射」，B 的不生效。
- **修法**：会话切走时撤掉、切回时 `refresh(recheck: true)`。**怎么验**：两个账户来回切。

### B8｜P2｜触控板手势发的快捷键，在 Wine / CrossOver 的程序里可能卡住修饰键
- **文件**：`TrackpadGestures/TrackpadGestures.swift:586`：`CGEvent(keyboardEventSource: nil, …)`；别处（`Paster` 等）都带事件源。
- **对方**：linearmouse PR #1370（已合）：没有事件源的按键没有 HID 状态和键盘类型，Wine 会把 Control 认成一直按着、按着的鼠标键失效。
- **修法**：换成 `CGEventSource(stateID: .hidSystemState)`，一行。

---

## C 他们做得更好、值得考虑的

1. **三指轻点 = 鼠标中键**：MiddleClick 整个 App 就做这一件事（自述 22 万次下载）。我们的触控板手势什么都能绑，偏偏没有中键
   （`TrackpadSystemAction` 只有静音、截图、全屏、调度中心）。在 `TrackpadSystemAction` 里加一项，在指针处发中键按下 / 抬起。PLAN 2731 否掉的是「鼠标按键里模拟中键」，触控板这边没拍过。
2. **接着电源 / 接着外接屏时自动保持唤醒**：KYA #104（11 个赞、8 条评论）、#84（5 个赞，PR #186 已做）。我们的自动条件只有时段和「这些 App 开着时」；
   电源的监听（`PowerWatch`）已经在用，差一个开关。PLAN 没有否过。
3. **拦截的定时自检**：linearmouse 每 5 秒看一眼自己的拦截还开着没有，关了就重开、作废了就重建；理由是系统有时停掉拦截却不发通知。
   我们只有状态屏这样做（每分钟），别的靠醒来和回到前台——Kitty 几乎从不到前台。可以挂在现有的换日 / 空闲检查上，不必 5 秒。和 B5 的自检一起做。
4. **屏幕边滚轮认高分辨率滚轮**：罗技 MX 系列自由滚动时，边上调音量不起作用（`ScrollSmoothing.swift:199` 只认一格一格的，注释里写了是有意留的）。
   linearmouse #1028、#1408，PR #1433、#1479：攒够半格先走一步、之后每满一格一步，另限频。
5. **远程控制名单加 CrossDesk**：`ScrollSmoothing.remoteControlNames` 没有它（Mos #1087）。滚轮不动的那个原因我们没有（见 D），但对面平滑过的会再平滑一遍，加一个词。

---

## D 他们踩过、我们已经挡住的

**拦截的死活**
- 被系统停用后没重开（Mos、linearmouse、MMF 多条）：`ScrollTap.swift:209`、`EdgePointer.swift:385`、`MouseButtons.swift:487`、`FinderKeys.swift:280`、`InputBlock.swift:120`、`MediaKeys` / `KeywordTap` 的 `handle`。
- 授权运行中被关、整机输入卡死（Thaw #1930、MiddleClick #63 / PR #121）：各处都听 `com.apple.accessibility.api`，一秒后重建。
- 拦截越攒越多、越用越卡（MiddleClick #77 #105 #111 / PR #133、Karabiner #4498）：每次停都 `CFMachPortInvalidate`（例外见 A4）。
- 停拦截时等线程退出、死锁（Karabiner #4649、#4655）：停只排一个唤醒，`waitUntilDone: false`，主线程从不等。
- 拦截建不起来就崩（MMF #2122、#2129）：都先判空、记成失败。
- 从别的线程开关拦截崩（Mos #1092）：`ClickTapPort` 的开关、作废在同一把锁里（`EdgePointer.swift:205–245`）。
- 后台用户收到手势照做动作（MiddleClick #75）：`AppDelegate+Entry.swift:369`、`AppDelegate+Lifecycle.swift:275`。
- 睡醒后不管用（linearmouse #1204、Karabiner #4567）：醒来整条重建；刷新率 2、4、8 秒各再看一次（`SmoothScroll.swift:108`）。

**滚动**
- 点击也要等拦截（Mos #870 #882 #885 #890）：鼠标按下走只听的那一个（`ScrollTap.swift:157`）。
- 合成帧的记号写不进去（Mos #1077 #1087 / PR #1078）：换自己的事件源再写（`ScrollTap.swift:501` `frame`）。
- iOS / Catalyst 类 App 第二次滚不动（Mos #384 #438 #539 #641 #668）：帧不带阶段。
- 目标进程编号被复用（linearmouse PR #1298）：App 退出就从表里去掉（`SmoothScroll.swift:79`）。
- 远程控制二次平滑（Mos #879 #899 #1016）：`ScrollSmoothing.swift:264`。虚拟机 / 远程桌面 / Moonlight（Mos #677）：`:250`。
- iPhone 镜像（Mos #655 #662 #762，MMF #1015 #1886）：`ScrollSmoothing.swift:258` + `ScrollTap.swift` `rawFields`。
- 通用控制、数位板被当成滚轮（MMF #1233）：`ScrollSmoothing.swift:306`。
- 高分辨率滚轮（Mos、MMF #226 一类）：按发送设备认，`ScrollTap.swift` `device(sender:)`。
- 触控板和妙控鼠标分不清（MMF #12、linearmouse #79）：同上。
- 横滚变成网页前进后退（MMF #372）：帧不带手势阶段。
- 去不掉加速（MMF #1512 #533，呼声最高）：`Prefs.smoothScrollAccelerates`。
- ⌘ / ⌃ 滚轮缩放（MMF #235 #397、linearmouse #684）：⌘ 交给 App，⌃ 默认原样。
- 按住 ⌘Tab 时滚不动切换器（Mos #1033）：按着 ⌘ 一律放过。
- 按 App 停用（MMF #933 #973 #1084）：有名单，按指针下面的 App 判。

**手势、键**
- 27 上发快捷键叫不出调度中心（MMF #2123）：直接打开系统的「调度中心」App（`TrackpadGestures.swift:607`）。
- 27 上「按住拖动切桌面」全坏（MMF #1871 等二十多条）：没走那条私有手势事件。
- 手掌误触（MiddleClick #11）：打字后一秒不认长按，角和边另挡。三指拖移冲突（MiddleClick #48 #125）：`TrackpadGestures.swift:338`。
- 键位映射重连后丢（Karabiner 多条）：键盘连上后 0.5、2 秒各核一次，醒来再核；退出时撤掉（`AppDelegate+Lifecycle.swift:869`、`:93`）。
- HID 对象越积越多（Karabiner #4591）：每次现建、用完即放，在主线程的释放池里。

**保持唤醒**
- 睡过头剩余时间变负数、到点不停（KYA #68 #157 #267）：存结束时刻、连续时钟，醒来和改系统时间都重算（`KeepAwake.swift` `evaluate`）。
- 起一堆 caffeinate（KYA #203）：不起子进程。锁屏时停（KYA #98，16 个赞）、低电量停（#24）、定时（#189）、到某一刻（#161）：都有。
- 合着盖子照样睡：系统限制，设置页写明了。KYA 对 #262、PR #269、#270（要管理员权限改系统设置）都关掉没收。

**查过、不用管**
- MMF #2053「27 上拉不动窗口边」：后来有没装它的人也遇到，是系统的问题。
- linearmouse #1331「用久了点击失灵」：它会吞点击再重发；我们不重发点击。

---

## E 以后改动前该查的关键词

- **Mos**：`continuous` `scrollPhase` `eventSourceUserData` `二次平滑` `远程` `iPhone Mirroring` `单页` `下拉` `UniversalControl` `macOS 27 Finder`
- **linearmouse**：`event tap disabled` `mouseMoved` `high resolution` `dropdown` `Calendar` `PID reuse` `process metadata` `System & App Protection` `wake` `Wine`
- **mac-mouse-fix**：`scroll stopped working` `dropdown` `prohibited from synthesizing` `SLEventTapEnable` `Mission Control` `click and drag` `acceleration` `Firefox zoom` `Logi Options` `exclude apps`
- **MiddleClick**：`fast user switching` `restart listeners` `after sleep` `lag after days` `tap to click` `three finger drag` `palm` `revoke accessibility` `Magic Mouse`
- **Karabiner-Elements**：`CGEventTap accumulate` `after wake` `grave_accent non_us_backslash` `ISO` `Caps Lock LED` `reconnect` `fn` `keeps Mac from sleeping` `accessibility drag` `27.3 permission`
- **KeepingYouAwake**：`negative duration` `lid closed` `plugged in` `external display` `lock screen` `low power mode` `after restart` `until time`
- 跨项目：`AXTrustedCheckOptionTargetBundleIdentifier`、`Choose Apps`、`sessionDidResignActive`、`tapDisabledByTimeout`、`CFMachPortInvalidate`
