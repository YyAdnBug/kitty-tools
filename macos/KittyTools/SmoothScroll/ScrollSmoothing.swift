// 平滑滚动（插件，2026-11-17，issue #14；拍板页 C1 C2，PLAN §10「平滑滚动」）的纯函数，单测锁住（SmoothScrollTests）。
// 行为对标 Mos（CC BY-NC 4.0：只看行为、不拷代码），做法是通用的「目标 + 指数逼近」：
// - 归不归它管（decide）：平滑只管鼠标滚轮——一格一格的、不连续的事件，和高分辨率滚轮发的连续、不带阶段的像素滚动（issue #103：
//   罗技 MagSpeed 这类电磁滚轮自由滚动时就是这样，按发送设备认，ScrollTap.device：真的设备、不是多点触控的才算；合成的照旧放过）；
//   带滚动 / 惯性阶段的（触控板、妙控鼠标）不平滑。高分辨率的按像素算（App 不平滑时按它滚），不按行：一下只有几个像素，按行算
//   会放大成一行 40 点。
//   妙控鼠标（按发送设备认，ScrollTap.device）只照两个反向开关就地反过来，同一下从开始到惯性的每个事件都反（开始那个
//   行数是 0、像素不是 0，2026-11-18 用户的妙控鼠标实测）；触控板原样放过。Mos 按「有阶段就是触控板」认，分不出妙控鼠标。
//   停用的 App 在前台时不平滑、照样反向（issue #89：原来连反向一起不管，远程桌面、虚拟机里反向不起作用；反向是这只鼠标的
//   方向，哪个 App 里都一样）。修饰键：⇧ 按着时改成左右滚（照样平滑）；⌘ 按着时不平滑（缩放这类交给 App 和系统），设了
//   「平滑缩放」时换成双指捏合（zoomStep，2026-12-30）；
//   ⌥、⌃ 各自可选（2026-12-21 对标优化，ModifierAction）：原样（默认，⌥ 临时不平滑、⌃ 交给 App 和系统缩放）、滚快、滚慢。
//   反向不看修饰键，照样反；⇧ 按着时拨的还是上下那个滚轮，跟着「上下反向」。
//   平滑程度拉到 0 = 不平滑、只反向（按着设了滚快 / 滚慢的修饰键时照样放大缩小，一帧放完）。
//   「左右滚动也平滑」关着时，滚出来是左右的那一下（横着的滚轮、⇧ 换过来的）照原样、只反向（同类工具都能按轴分开；
//   访达分栏这类左右滚不动的地方的退路，全局优化 B8）。
//   一格一页的系统界面（paged，issue #72：15 及以前的系统启动台，程序坞画的）同样不平滑、只反向：这类界面把一串像素滚动当成
//   手指拖着页面走、停下时按拖了多远多快决定翻不翻，平滑后的一格只拖几十点就弹回去，要连拨好几格才翻页。
// - 滚多远：系统给的行数（FixedPt：带着系统设置里「滚动速度」的加速，有小数；一格至少按一行算）× 每行 40 点 × 「滚动距离」。
//   40 点一行是浏览器内核给滚轮定的换算：100% 时在网页里和不平滑时滚得差不多远。「快速拨时滚得更远」关着时不要系统的加速：
//   一格一行（同类工具呼声最高的一条是「让我关掉加速」）；高分辨率滚轮的像素不管这一项。开着时连着快拨几下还会一下比一下远
//   （Flicks，2026-12-30：长文档拨到底）。
// - 怎么滑（Motion）：每格加进「还没滚完的」，按屏幕刷新一帧帧放出去，每帧放剩下的 1 - e^(-dt/τ)（先快后慢），τ 由「平滑程度」
//   定；放出来的再过一道很短的低通（easeIn，约一帧半）才发，起步是软的、不是第一帧就最大的那一步（全局优化 B1 的后一半，同类工具
//   都有：低通、easeInOut、pulse 缓动）；剩不到一个点就一次放完、停下。像素只能整数地发，零头攒着下一帧补：放出去的加起来一点不差。
//   往回拨一格把没滚完的扔掉、马上往回走；但紧跟在一串里的单独一格反向当成滚轮抖了一下，不理（Bounce）。
// - 屏幕边上的滚轮（issue #71，edgeStep / edge）：指针顶在设了动作的那条外沿上时，一格一格的鼠标滚轮换成调一档亮度或音量
//   （ScrollTap 吞掉这一格、主线程发系统的音量 / 亮度键，SmoothScroll.edgeScrolled）；按着修饰键、停用的 App、触控板、妙控鼠标照常，
//   高分辨率滚轮连续的那种也照常（一下只是一格的几分之一，换成一档就太快了；ponytail：要的话按像素攒够一格再调）。
// ponytail: 每行 40 点、一格至少一行是按浏览器内核的换算定的，没拿真鼠标量过系统给的行数（SmoothScrollProbeTests 的
// record() 能量）；量出来不对就改 pointsPerLine 和 lines(_:)。

import CoreGraphics
import Foundation

nonisolated enum ScrollSmoothing {
  enum Mode: String, Codable, Sendable { case classic, soft }

  /// 设置（主线程读偏好拼好，交给滚动线程；Prefs.smoothScroll*）
  struct Settings: Equatable, Sendable {
    /// 平滑程度 0…100（0 不平滑、只反向；100 滑得最久）
    var strength = 50
    var mode = Mode.classic

    func mode(for wheel: Wheel) -> Mode {
      smooths && wheel.isMouseWheel && !wheel.continuous ? mode : .classic
    }

    /// 滚动距离（百分比，50…300）
    var speed = 100
    var reverseVertical = false
    var reverseHorizontal = false
    /// 快速拨时滚得更远（系统按拨的快慢给的加速，加上连着快拨的那一份，Flicks）；关掉 = 一格一行
    var accelerates = true
    /// 左右滚动也平滑；关掉 = 左右的照原样（只反向）
    var smoothsHorizontal = true
    /// 按住 ⌥ / ⌃ 时
    var optionAction = ModifierAction.raw
    var controlAction = ModifierAction.raw
    /// 按住 ⌘ 拨滚轮换成双指捏合、平滑缩放（zoomStep）；关着 = 交给 App
    var commandZooms = false

    static let strengthRange = 0...100
    static let speedRange = 50...300

    var smooths: Bool { strength > 0 }
    /// 指数逼近的时间常数（秒）：1 → 约 40 ms，50 → 120 ms（约 0.36 秒滑完九成五），100 → 200 ms；平滑程度 0 是 0（一帧放完：
    /// 只在按着设了滚快 / 滚慢的修饰键时用得上）
    var tau: Double { smooths ? 0.04 + Double(min(strength, 100)) / 100 * 0.16 : 0 }
    /// 拨一格大约滑多久（秒，滑完九成五：两级低通 ≈ 3τ + easeIn），设置页那一行写出来
    var glideSeconds: Double { smooths ? 3 * tau + Motion.easeIn : 0 }
    /// 「滚动距离」的倍数（夹进 0.5…3）
    var scale: Double { Double(min(max(speed, 50), 300)) / 100 }
    /// 一行滚多少点
    var pointsPerLine: Double { 40 * scale }
  }

  /// 按住 ⌥ / ⌃ 拨滚轮时做什么（偏好里存原始值；认不出的当原样）
  enum ModifierAction: String, CaseIterable, Sendable {
    /// 原样：不平滑（⌥ 临时关掉；⌃ 交给 App 和系统缩放）
    case raw
    /// 滚快：一格滚 fastFactor 倍远（长文档一路拨下去）
    case fast
    /// 滚慢：一格滚 slowFactor（对齐、选到某一行）
    case slow

    static let fastFactor = 4.0
    static let slowFactor = 0.25

    var factor: Double {
      switch self {
      case .raw: 1
      case .fast: Self.fastFactor
      case .slow: Self.slowFactor
      }
    }
  }

  /// 一个滚轮事件里要看的几样（从 CGEvent 取成值，纯函数好测）
  struct Wheel: Equatable, Sendable {
    /// 连续的（触控板、妙控鼠标、高分辨率滚轮）
    var continuous = false
    /// 带滚动阶段 / 惯性阶段的（触控板的一下）
    var phased = false
    /// 妙控鼠标发的（连续、带阶段，同触控板；按发送设备认）
    var magicMouse = false
    /// 滚轮鼠标发的：发送设备是真的、不是多点触控的（按发送设备认；只在连续的事件上认，issue #103）
    var wheelMouse = false
    /// 系统给的行数（含系统的加速，有小数；正 = 往上滚 / 往左滚，和 CGEvent 同号）：上下、左右
    var dy = 0.0
    var dx = 0.0
    /// 像素（连续的事件 App 按它滚，NSEvent.scrollingDeltaY；同号）：上下、左右
    var py = 0.0
    var px = 0.0
    var option = false
    var shift = false
    /// ⌘
    var command = false
    /// ⌃
    var control = false

    /// 归平滑管的鼠标滚轮：一格一格的，或滚轮鼠标发的连续、不带阶段的（高分辨率滚轮，issue #103）
    var isMouseWheel: Bool { !phased && (!continuous || wheelMouse) }
    /// 鼠标滚轮的距离：高分辨率滚轮（连续的）按像素，一格一格的按行
    var distance: (y: Double, x: Double) { continuous ? (py, px) : (dy, dx) }
  }

  enum Decision: Equatable, Sendable {
    /// 原样放过
    case pass
    /// 不平滑，只把这一个事件的距离反过来（上下、左右哪个要反）
    case flip(vertical: Bool, horizontal: Bool)
    /// 吞掉原事件，把这段距离（点，已经反过向、换过轴）交给 Motion 慢慢放；flipped = 方向被反向那两个开关反过
    /// （合成的帧上「方向已经翻过」的标记要跟着翻，见 ScrollTap.invertedField）
    case smooth(dx: Double, dy: Double, flipped: Bool)
  }

  /// excluded：前台 App 停用了平滑滚动（isExcluded）；paged：这一格投给一格一页的界面（pagedProcesses）。两样都是不平滑、
  /// 照样反向（同按着 ⌥ 的一格）
  static func decide(_ wheel: Wheel, settings: Settings, excluded: Bool, paged: Bool = false)
    -> Decision
  {
    guard wheel.isMouseWheel else {
      // 妙控鼠标本来就滑着滚：不平滑，只照开关反向（不看距离是不是 0：同一下的每个事件都反，开头才不会倒着动一个点）
      let (flipY, flipX) = (settings.reverseVertical, settings.reverseHorizontal)
      return wheel.magicMouse && (flipY || flipX)
        ? .flip(vertical: flipY, horizontal: flipX) : .pass
    }
    let (y, x) = wheel.distance
    guard x != 0 || y != 0 else { return .pass }
    // 哪个轴要反：⇧ 按着时拨的还是上下那个滚轮（系统换没换到左右那一轴都一样），跟着「上下反向」
    let flipY = settings.reverseVertical && y != 0
    let flipX = (wheel.shift ? settings.reverseVertical : settings.reverseHorizontal) && x != 0
    // 按着的 ⌥ / ⌃ 设了什么：有一个是原样就原样（两个一起按、一快一慢的照先列的 ⌥）
    let held = [
      wheel.option ? settings.optionAction : nil, wheel.control ? settings.controlAction : nil,
    ]
    .compactMap { $0 }
    let factor = held.first?.factor ?? 1
    // 滚出来只是左右的那一下（横着的滚轮，或 ⇧ 把上下换过来的）
    let horizontal = y == 0 || (wheel.shift && x == 0)
    if wheel.command || paged || excluded || held.contains(.raw)
      || (!settings.smooths && factor == 1) || (horizontal && !settings.smoothsHorizontal)
    {
      return flipY || flipX ? .flip(vertical: flipY, horizontal: flipX) : .pass
    }
    // 像素只按「滚动距离」乘；一格至少一行（不要加速时就是一行）、一行 pointsPerLine 点；按着滚快 / 滚慢的再乘
    func points(_ value: Double, flip: Bool) -> Double {
      let signed = flip ? -value : value
      let base =
        wheel.continuous
        ? signed * settings.scale
        : (settings.accelerates ? lines(signed) : notch(signed)) * settings.pointsPerLine
      return base * factor
    }
    var dy = points(y, flip: flipY)
    var dx = points(x, flip: flipX)
    // ⇧：上下滚换成左右滚（系统已经换好了的，左右那一轴本来就有值，不再换）
    if wheel.shift, dx == 0 { (dx, dy) = (dy, 0) }
    return .smooth(dx: dx, dy: dy, flipped: flipY || flipX)
  }

  /// 这一下不归平滑管（触控板、妙控鼠标、按着修饰键的、平滑程度 0、停用的 App 里的），又是连续的或真有距离：鼠标滑着的
  /// 那一段先停下。触控板一碰就停；按着 ⌘ / ⌃ 缩放时剩下那截不接着滚（issue #37：不然一边缩放一边往下滚）。
  /// 鼠标滚轮没有距离的不停（高分辨率滚轮一串里不到一个像素的那下，issue #103）
  static func halts(_ wheel: Wheel, decision: Decision) -> Bool {
    if case .smooth = decision { return false }
    guard wheel.isMouseWheel else { return true }
    return wheel.distance.x != 0 || wheel.distance.y != 0
  }

  /// 一格至少按一行算：系统的加速在慢慢拨时可能给不到一行
  static func lines(_ value: Double) -> Double {
    value == 0 ? 0 : (value < 0 ? -1 : 1) * max(abs(value), 1)
  }

  /// 不要加速：拨多快一格都是一行
  static func notch(_ value: Double) -> Double {
    value == 0 ? 0 : (value < 0 ? -1 : 1)
  }

  // MARK: 按住 ⌘ 平滑缩放

  /// 一格放大 / 缩小多少（倍数的自然对数）：约一成，同浏览器 ⌘+ 一档；对数的话放大几格再缩小几格正好回到原样。
  /// ponytail: 没拿真鼠标试过手感，嫌快嫌慢改这一个数
  static let zoomPerNotch = 0.1

  /// 这一格要不要换成捏合：返回放大（正）/ 缩小（负）多少（对数），nil = 照常（⌘ 交给 App）。只认单独按着 ⌘、拨上下那个滚轮的。
  /// 往前拨（远离自己）一律是放大，同 edgeStep：不管「自然滚动」和反向开关（系统里缩放的方向也不跟着自然滚动）。
  /// 一格就是一格、不乘系统的加速和「滚动距离」（拨得快本来格数就多，再乘会一下缩到底）；高分辨率滚轮按像素折算，40 点一格、
  /// 一下最多算一格
  static func zoomStep(_ wheel: Wheel, settings: Settings, inverted: Bool, excluded: Bool)
    -> Double?
  {
    guard settings.commandZooms, !excluded, wheel.isMouseWheel, wheel.command, !wheel.option,
      !wheel.shift, !wheel.control
    else { return nil }
    let y = wheel.distance.y
    guard y != 0 else { return nil }
    let notches = wheel.continuous ? min(max(y / 40, -1), 1) : notch(y)
    return (inverted ? -notches : notches) * zoomPerNotch
  }

  /// 捏合开头要先发的那一截
  enum Pinch: Equatable, Sendable {
    /// 直接捏
    case direct
    /// 浏览器内核（Chromium 系）对捏合开头的一段不理：攒到 1.5 倍以上 / 0.667 倍以下才开始动（它的源码）。先发一截正好不到
    /// 那条线的，第一格就动。ponytail: 自己处理缩放的网页（地图、设计工具）照样收到这一截，按下 ⌘ 的第一格会多缩放约一半
    case primed
    /// 按着修饰键时不认捏合的（Firefox 系：会变成慢慢滚）：⌘ 滚轮照旧交给它，它自己能设成缩放
    case unsupported

    /// 开头先发多少（倍数减一），zoom 是第一格的方向
    func opening(zoom: Double) -> Double? {
      self == .primed ? (zoom > 0 ? 0.4995 : -0.3325) : nil
    }
  }

  /// 目标进程（可执行文件的路径）怎么收捏合。Chromium 系按名字开头认，测试版、开发版（Google Chrome Canary 这类）也算
  static func pinch(executable path: String?) -> Pinch {
    guard let path, let slash = path.lastIndex(of: "/"), path.contains(".app/Contents/MacOS/")
    else { return .direct }
    let name = path[path.index(after: slash)...]
    if ["firefox", "zen", "librewolf", "waterfox"].contains(name.lowercased()) {
      return .unsupported
    }
    let chromium = [
      "Google Chrome", "Chromium", "Microsoft Edge", "Brave Browser", "Vivaldi", "Opera", "Arc",
      "Dia",
    ]
    return chromium.contains { name == $0 || name.hasPrefix($0 + " ") } ? .primed : .direct
  }

  // MARK: 屏幕边上的滚轮（issue #71）

  /// 离屏幕外沿多近算「顶在边上」（点）：指针推到边上就停在最边上那一两个点里
  static let edgeWidth: CGFloat = 2

  /// 这一格要不要换成调一档（issue #71）：一格一格的鼠标滚轮、没按修饰键、前台没停用、拨的是上下那个滚轮才换；返回调高（+1）还是
  /// 调低（-1），nil = 照常滚。按手上的方向算——往前拨（远离自己）是调高，不管「自然滚动」：inverted 是滚轮上「方向已经按
  /// 自然滚动翻过」的标记（ScrollTap.invertedField），翻过的翻回来；也不管插件里的反向开关
  static func edgeStep(_ wheel: Wheel, inverted: Bool, excluded: Bool) -> Int? {
    guard !excluded, !wheel.continuous, !wheel.phased, !wheel.option, !wheel.shift, !wheel.command,
      !wheel.control, wheel.dy != 0
    else { return nil }
    return (inverted ? -wheel.dy : wheel.dy) > 0 ? 1 : -1
  }

  /// 指针顶在哪条外沿上（issue #71）：在某块屏里、离它这条边不到 edgeWidth 点，且这条边外面紧挨着的不是别的屏（两块屏相接的
  /// 那一段不算）；角上几条都沾到时先看离得近的。只认设了动作的边（wanted），离得近的那条没设就看另一条。
  /// displays 是全局坐标（左上角是主屏的左上角，y 往下，同 CGEvent.location），由 globalFrames 换好
  static func edge(at point: CGPoint, displays: [CGRect], wanted: Set<FingerGesture.Edge>)
    -> FingerGesture.Edge?
  {
    guard !wanted.isEmpty, let screen = displays.first(where: { $0.contains(point) }) else {
      return nil
    }
    // 每条边：离它多远、它外面紧挨着的一点（CGRect 右、下两边是开的：外面那一点就是 maxX / maxY 本身）
    let sides: [(edge: FingerGesture.Edge, distance: CGFloat, outside: CGPoint)] = [
      (.left, point.x - screen.minX, CGPoint(x: screen.minX - 1, y: point.y)),
      (.right, screen.maxX - point.x, CGPoint(x: screen.maxX, y: point.y)),
      (.top, point.y - screen.minY, CGPoint(x: point.x, y: screen.minY - 1)),
      (.bottom, screen.maxY - point.y, CGPoint(x: point.x, y: screen.maxY)),
    ]
    return
      sides
      .filter { side in
        wanted.contains(side.edge) && side.distance < edgeWidth
          && !displays.contains { $0.contains(side.outside) }
      }
      .min { $0.distance < $1.distance }?.edge
  }

  /// 各块屏在 AppKit 里的 frame（左下角原点、y 往上，第一块是主屏）换成全局坐标（左上角原点、y 往下）
  static func globalFrames(_ frames: [CGRect]) -> [CGRect] {
    guard let main = frames.first else { return [] }
    return frames.map {
      CGRect(x: $0.minX, y: main.maxY - $0.maxY, width: $0.width, height: $0.height)
    }
  }

  // MARK: 一格一页的界面（issue #72）

  /// 一格滚轮翻一页的系统界面所在的进程（可执行文件的路径）：程序坞——15 及以前的系统启动台是它画的（程序坞本身、叠放、
  /// 15 上的调度中心也是它，滚轮原样给它们不碍事）。
  /// 按这一格的目标进程认（ScrollTap 在加了注解的那一点读）、不按前台 App：程序坞是 LSUIElement，启动台开着时前台是不是它没准。
  /// 26 起没有系统启动台；Kitty 自己的启动台当 key 时另由 SmoothScroll.pausesSmoothing 停。
  /// ponytail: 只认程序坞；别的 App 里一格一页的视图（幻灯片、相册翻页）从事件上认不出，用户把那个 App 加进「在这些 App 里停用」
  static let pagedProcesses: Set<String> = [
    "/System/Library/CoreServices/Dock.app/Contents/MacOS/Dock"
  ]

  // MARK: 按行滚的终端

  /// 帧上的定点行数要写成整行的 App（可执行文件的路径结尾）：iTerm2 默认设置下把 deltaY（就是定点行数）往外取整，一帧零点几行
  /// 也算一行，一格拆成二三十帧就滚二三十行（翻屏、开着鼠标的 vim / tmux 都是，它 3.7 的源码；加滚动阶段也没用）。写成 Motion
  /// 攒够的整行后，没攒够的帧它收到 0 行、不动。它本来就一行一行地滚，不会变得不平滑。
  /// ponytail: 一格默认四行（10 像素一行）；嫌多嫌少再按它的行高换算
  static func wantsWholeLines(executable path: String) -> Bool {
    path.hasSuffix("/Contents/MacOS/iTerm2")
  }

  // MARK: 停用的 App

  /// 自己管滚轮、不该平滑的：虚拟机、远程桌面（一格变成几十个小滚动传过去；反向照旧，issue #89）。游戏另按 App 的分类认（isGame）。
  /// 快捷键页「鼠标按键」也照这份让出中键、侧键（MouseButtons.yields）
  static let builtInExcluded: Set<String> = [
    "com.parallels.desktop.console", "com.vmware.fusion", "com.utmapp.UTM",
    "org.virtualbox.app.VirtualBox", "org.virtualbox.app.VirtualBoxVM",
    "com.microsoft.rdc.macos", "com.apple.ScreenSharing", "com.teamviewer.TeamViewer",
    "com.philandro.anydesk", "com.realvnc.vncviewer", "tv.parsec.www",
    "com.moonlight-stream.Moonlight", "com.citrix.receiver.icaviewer.mac",
    // 2026-12-25 补的控制端：RustDesk 在 mac 上每收到一个滚动事件就让对面滚一整格（它的源码），一格会变成二三十格；
    // ToDesk、向日葵、UU 远程不开源、没核过，按同一类先停
    "com.carriez.rustdesk", "com.youqu.todesk.mac", "com.oray.sunlogin.macclient",
    "com.netease.uuremote",
    // iPhone 镜像：一格一格的滚轮平滑过去，手机上一格滑太远（同类工具 issue 区约 11 条，B5）；只反向
    "com.apple.ScreenContinuity",
  ]

  /// 远程控制软件被控那一端的进程（可执行文件的路径里有这些名字，不分大小写）：它们把对面的滚轮注入到这台 Mac，对面已经平滑过（B7）。
  /// ponytail: 按名字认的这几家（系统屏幕共享（screensharingd / ScreensharingAgent，哪个发事件没在真机核过）、TeamViewer、AnyDesk、ToDesk、向日葵、UU 远程、RustDesk、Parsec、Splashtop、
  /// Chrome 远程桌面、CrossDesk）；认不出的照常平滑，有人报了再加
  static let remoteControlNames = [
    "screensharingd", "screensharingagent", "teamviewer", "anydesk", "todesk", "sunlogin",
    "uuremote", "rustdesk",
    "parsec", "splashtop", "remoting_me2me_host", "crossdesk",
  ]

  static func isRemoteControl(executable path: String) -> Bool {
    let lower = path.lowercased()
    return remoteControlNames.contains { lower.contains($0) }
  }

  /// 替用户发滚轮的程序：截图工具的自动滚动、拿键盘滚动的工具。滚多远、往哪滚它们自己算好了，再平滑、反向一遍长图就拼错、方向
  /// 就反（同类工具的 issue 区）：它们发的整个放过，反向也不做。按发出这一格的进程的可执行文件认（.app 的名字，不分大小写）。
  /// 别的工具用户加进「在这些 App 里停用」也一样放过（ScrollTap.sender）
  static let scrollSenderNames = ["/cleanshot x.app/", "/shottr.app/", "/homerow.app/"]

  /// 发出一格滚轮的程序里要另外对待的
  enum Sender: Sendable, Equatable {
    /// 远程控制软件：对面平滑过了，只反向（B7）
    case remoteControl
    /// 自己定好滚多远的：整个放过
    case scroller
  }

  static func sender(executable path: String) -> Sender? {
    if isRemoteControl(executable: path) { return .remoteControl }
    let lower = path.lowercased()
    return scrollSenderNames.contains { lower.contains($0) } ? .scroller : nil
  }

  /// App 自己在 Info.plist 里写的分类（LSApplicationCategoryType）是游戏：「游戏」和它下面的各类（…-games）
  static func isGame(category: String?) -> Bool {
    guard let category, category.hasPrefix("public.app-category.") else { return false }
    return category.hasSuffix("games")
  }

  /// 一个目标进程停没停用平滑（主线程按系统认的 bundle id 和分类算，滚动线程查表）
  enum TargetExclusion: Sendable, Equatable {
    case excluded, allowed
    /// 系统认不出它是哪个 App（没有 bundle id、也读不到分类）：照前台 App 判
    case unknown

    var excluded: Bool? {
      switch self {
      case .excluded: true
      case .allowed: false
      case .unknown: nil
      }
    }
  }

  /// 主线程认出来的 App（bundle id、分类；都没有 = 认不出）→ 停没停用
  static func targetExclusion(app: String?, category: String?, list: Set<String>)
    -> TargetExclusion
  {
    guard app != nil || category != nil else { return .unknown }
    return isExcluded(app: app, category: category, list: list) ? .excluded : .allowed
  }

  /// 不是滚轮的指针设备：通用控制的虚拟鼠标（Transport UniversalControl、厂商号 0xff00）、数位板（主用途页 0x0D 数字化仪）
  static func isForeignPointer(transport: String?, vendor: Int?, usagePage: Int?) -> Bool {
    transport == "UniversalControl" || vendor == 0xff00 || usagePage == 0x0D
  }

  /// 这个 App 停没停用平滑（反向照旧）：用户的名单、自带的那几个、游戏
  static func isExcluded(app: String?, category: String?, list: Set<String>) -> Bool {
    if let app, list.contains(app) || builtInExcluded.contains(app) { return true }
    return isGame(category: category)
  }

  // MARK: 别的改滚轮的工具

  /// 认得出的、也会改鼠标滚轮的工具（bundle id；界面上只显示它们自己的名字，不写进文案）：两边一起开会平滑两次、反向两次
  static let otherTools: Set<String> = [
    "com.caldis.Mos", "com.pilotmoon.scroll-reverser", "com.lujjjh.LinearMouse",
    "com.nuebling.mac-mouse-fix.helper", "com.theron.UnnaturalScrollWheels",
    "com.naotanhaocan.BetterMouse",
  ]

  /// 正在运行的 App（bundle id、名字）里属于 otherTools 的那几个的名字
  static func runningOtherTools(_ apps: [(id: String?, name: String?)]) -> [String] {
    apps.compactMap { app in
      guard let id = app.id, otherTools.contains(id) else { return nil }
      return app.name ?? id
    }
  }

  // MARK: 滑

  /// 一格滚轮要去的地方：目标进程（ScrollTap 在会话层加了注解的那一点从滚轮上读；读不到是 0）和位置（全局坐标）
  struct Target: Equatable, Sendable {
    var pid: Int32 = 0
    var location = CGPoint.zero

    /// 离上一格挪开多远（点）算换了地方：一边拨一边手会带着鼠标晃几个点；挪到另一扇窗口、同一扇里的另一块（侧栏和正文、
    /// 左右分屏）都远过它。光标下是哪扇窗口在这一点上读不到（字段 91 / 92 是 0，实测），只能按距离
    static let moved = 40.0

    func isSamePlace(as other: Target) -> Bool {
      pid == other.pid
        && hypot(location.x - other.location.x, location.y - other.location.y) <= Self.moved
    }
  }

  /// 正在滑的那一段：还没放出去的距离、整数像素的零头、投给谁。两级：拨下去的先进 pending，每帧按 τ 放一份进 staged，staged 再按
  /// easeIn 放出去发掉——两级低通，起步是软的（第一帧不是最大的那一步），之后照 τ 先快后慢
  struct Motion: Equatable, Sendable {
    /// 小位移保留原响应，大位移额外延长滤波；切换点两边的输出连续。
    private struct Filter {
      let fast: Double
      let slow: Double
      let allowance: Double
      private static let responsiveSpeed = 120.0

      init(mode: Mode, elapsed: Double, tau: Double) {
        let fastTime = min(Motion.easeIn, tau)
        fast = fastTime > 0 ? 1 - exp(-elapsed / fastTime) : 1
        let slowTime = min(Motion.softEaseIn, tau)
        slow = mode == .classic || slowTime <= fastTime ? fast : 1 - exp(-elapsed / slowTime)
        allowance = Self.responsiveSpeed * elapsed
      }

      func output(_ staged: Double, starting: Bool) -> Double {
        let original = staged * fast
        guard slow < fast else { return original }
        let filtered = abs(staged) * slow + allowance
        // 首次输出前，若滤波会使整点推迟，仍按原响应累积。
        if starting && filtered < 1 { return original }
        return copysign(min(abs(original), filtered), staged)
      }
    }

    /// 新曲线按时间分配距离。默认 τ 为 120 ms，9 点 / τ 对应 75 点每秒。
    private static let coastPoints = 9.0
    /// 短行程适当放慢中段。末段在接近停止前才到达匀速，避免减速后再滑一大段。
    private static let decayScale = 1.25
    private static let shortGlidePoints = 52.0
    private static let endSpeedFraction = 0.35
    private static let referenceRate = 75.0
    private static let minimumRate = 60.0

    /// 用标称周期选末速，真实 dt 只决定本步释放量，避免抖动时不断换曲线。
    private struct Coast {
      let speed: Double
      let scale: Double
      let elapsed: Double
      let tau: Double

      init(interval: Double, elapsed: Double, tau: Double) {
        let rate = interval > 0 ? 1 / interval : referenceRate
        self.elapsed = elapsed
        self.tau = tau
        scale = min(1, max(minimumRate, rate) / referenceRate)
        speed = min(maxCoastSpeed, coastPoints * scale / tau)
      }

      func release(distance: Double, start: Double) -> Double {
        // 速度随余量线性下降，按真实 dt 积分，最后才由最低速度接管。
        let duration = tau * (decayScale + shortGlidePoints * scale / start)
        let offset = duration * speed * endSpeedFraction
        return max(speed * elapsed, (distance + offset) * -expm1(-elapsed / duration))
      }
    }
    /// 强度很低时限制末速下限，避免一帧放完太多。
    private static let maxCoastSpeed = 180.0

    /// 一个轴：还在第一级的、第二级里的、整数像素的零头、这一段一共发了多少像素（整数行数按它攒）
    private struct Axis: Equatable, Sendable {
      var pending = 0.0
      var staged = 0.0
      var carry = 0.0
      var sent = 0
      private var startDistance = 0.0

      mutating func add(_ distance: Double) {
        pending += distance
        startDistance = abs(pending)
      }

      var remaining: Double { pending + staged }
      private var supportsSoftMode: Bool { startDistance >= Motion.minimumSoftDistance }

      func release(share: Double, coast: Coast?) -> Double {
        let distance = abs(pending)
        // 短距离和首个整点输出沿用经典模式。
        guard let coast, supportsSoftMode, sent != 0 else {
          return distance < 1 ? pending : pending * share
        }
        let amount = coast.release(distance: distance, start: startDistance)
        return copysign(min(distance, amount), pending)
      }

      mutating func step(share: Double, filter: Filter, coast: Coast?) -> (
        pixels: Int, lines: Int
      ) {
        guard remaining != 0 else { return (0, 0) }
        let part = release(share: share, coast: coast)
        pending -= part
        staged += part
        let out: Double
        if pending == 0, abs(staged) < 1 {
          out = staged
          staged = 0
        } else {
          out = supportsSoftMode ? filter.output(staged, starting: sent == 0) : staged * filter.fast
          staged -= out
        }
        let pixels = Motion.whole(out, carry: &carry, last: remaining == 0)
        return emit(pixels)
      }

      private mutating func emit(_ pixels: Int) -> (pixels: Int, lines: Int) {
        let before = Motion.lines(sent)
        sent += pixels
        return (pixels, Motion.lines(sent) - before)
      }
    }

    private var x = Axis()
    private var y = Axis()
    /// 这一段投给谁（issue #50）：帧照最近那一格投过去，滑着时鼠标挪到别的窗口不跟着走
    private(set) var target = Target()

    /// 两帧之间最多按多久算（线程被耽搁了一阵，不一下子跳过去）
    static let maxStep = 0.05
    /// 第二级的时间常数（秒）：约一帧半，起步多大约一帧的延迟（不超过 τ：平滑程度很轻时不拖）
    static let easeIn = 0.012
    private static let softEaseIn = 0.048
    /// 小幅定位仍采用经典曲线，两个轴独立判断。
    private static let minimumSoftDistance = 35.0
    /// 帧上几个像素算一行：和系统给像素滚动算的定点行数一样
    static let pixelsPerLine = 10.0

    /// 还没发出去的（两级加起来）
    var remainingX: Double { x.remaining }
    var remainingY: Double { y.remaining }
    var isIdle: Bool { remainingX == 0 && remainingY == 0 }

    /// 再滚了一格：换了地方（Target.isSamePlace）先把没滚完的扔掉——原来那截不跟着鼠标过去、新地方只滚新拨的这一格；
    /// 方向反了的话也先扔掉（往下滑着时往上拨一格，马上往上走，不先把下面那截滚完）；换了轴的也是（上下滑到一半改拨左右、
    /// 按下 ⇧：只拨了一个轴，另一个轴剩下的不接着滚，不然画面斜着走；两个轴都有的一格各管各的）。帧投到最近这一格（同一个
    /// 地方里手晃的那几个点跟着走）
    mutating func add(dx: Double, dy: Double, to target: Target = .init()) {
      if !target.isSamePlace(as: self.target) {
        x = Axis()
        y = Axis()
      }
      self.target = target
      if dx == 0 { x = Axis() }
      if dy == 0 { y = Axis() }
      if dy != 0, y.remaining != 0, (dy > 0) != (y.remaining > 0) { y = Axis() }
      if dx != 0, x.remaining != 0, (dx > 0) != (x.remaining > 0) { x = Axis() }
      x.add(dx)
      y.add(dy)
    }

    /// 放一帧：dt 是离上一帧多久（秒），返回这一帧发出去的整数像素（左右、上下）和帧上该写的整数行数；像素都是 0 时这一帧
    /// 不用发（行数也都是 0）。τ 是 0 时一帧放完
    mutating func step(
      dt: Double, tau: Double, mode: Mode = .classic, nominalInterval: Double? = nil
    ) -> (
      dx: Int, dy: Int, lines: (x: Int, y: Int)
    ) {
      let elapsed = min(max(dt, 0), Self.maxStep)
      let share = tau > 0 ? 1 - exp(-elapsed / tau) : 1
      let filter = Filter(mode: mode, elapsed: elapsed, tau: tau)
      let coast =
        mode == .soft && tau > 0
        ? Coast(interval: nominalInterval ?? dt, elapsed: elapsed, tau: tau) : nil
      let across = x.step(share: share, filter: filter, coast: coast)
      let down = y.step(share: share, filter: filter, coast: coast)
      return (across.pixels, down.pixels, (across.lines, down.lines))
    }

    /// 发了这么多像素一共算几行（四舍五入：半格也写得出一行）
    fileprivate static func lines(_ pixels: Int) -> Int {
      Int((Double(pixels) / pixelsPerLine).rounded())
    }

    /// 小数像素攒着：发整数的那部分，零头记下（下一帧补）；这一段放完了（last）就把零头四舍五入一起发掉
    fileprivate static func whole(_ value: Double, carry: inout Double, last: Bool) -> Int {
      let total = value + carry
      let rounded = last ? total.rounded() : total.rounded(.towardZero)
      carry = last ? 0 : total - rounded
      return Int(rounded)
    }
  }

  /// 连着快拨（拨一下、手指抬回来、再拨一下……）：第三下起一下比一下远，用在长文档、长列表里拨到底（2026-12-30；同类工具
  /// 都有这一样）。只看一格一格的滚轮；停一会儿、拨慢了、换方向、换地方就从头算。
  /// 一下 = 同方向、两格之间不超过 gap 秒的一串；至少 minNotches 格、快过 minSpeed 才算快拨，慢慢翻着读的、一次拨一两格的不算。
  /// ponytail: 几个数没拿真鼠标量过；拨着拨着突然窜出去就调大 minNotches、调小 pause，够不着底就调大 growth / limit
  struct Flicks: Equatable, Sendable {
    static let gap = 0.16
    /// 两下之间最多停多久（秒）
    static let pause = 0.4
    static let minNotches = 3
    /// 一下里每秒至少几格
    static let minSpeed = 16.0
    /// 从第三下起每下再乘多少，最多几倍
    static let growth = 1.5
    static let limit = 8.0

    private var target = Target()
    private var direction = 0
    private var start = 0.0
    private var last = -Double.infinity
    private var notches = 0
    /// 这一下之前已经连着快拨了几下
    private var streak = 0

    /// 来了一格（dx、dy 是要滑的距离，time 是事件的时刻，秒）：返回这一格该乘几倍
    mutating func factor(dx: Double, dy: Double, time: Double, to target: Target = .init())
      -> Double
    {
      let direction = dy != 0 ? (dy > 0 ? 1 : -1) : (dx > 0 ? 2 : -2)
      let idle = time - last
      if direction != self.direction || idle > Self.pause || !target.isSamePlace(as: self.target) {
        (streak, notches, start) = (0, 0, time)
      } else if idle > Self.gap {
        let fast =
          notches >= Self.minNotches
          && Double(notches - 1) >= Self.minSpeed * (last - start)
        (streak, notches, start) = (fast ? streak + 1 : 0, 0, time)
      }
      self.target = target
      self.direction = direction
      last = time
      notches += 1
      return min(pow(Self.growth, Double(max(streak - 1, 0))), Self.limit)
    }
  }

  /// 滚轮抖一下（便宜的滚轮在一串里夹一格反向）：离上一格不到 window 秒、和上一格反向的单独一格不理；连着两格反向才算
  /// 真的往回拨（真往回拨也只丢第一格）
  /// ponytail: 按一格一格的滚轮定的；高分辨率滚轮（issue #103）停下时要是连着往回抖两下，Motion.add 会把没滚完的整截扔掉。
  /// 没有真鼠标定不了阈值，手测（HANDTEST「高分辨率滚轮」1）看出停得突兀再改成「往回的距离够大才扔」
  struct Bounce: Equatable, Sendable {
    static let window = 0.05

    private var lastTime = -Double.infinity
    /// 上一格认下的方向：上下 ±1、左右 ±2；0 = 还没有
    private var lastDirection = 0
    /// 上一格是当成抖动扔掉的
    private var suspect = false

    /// 这一格（dx、dy 是要滑的距离，time 是事件的时刻，秒）认不认
    mutating func accept(dx: Double, dy: Double, time: Double) -> Bool {
      defer { lastTime = time }
      let direction = dy != 0 ? (dy > 0 ? 1 : -1) : (dx > 0 ? 2 : -2)
      if lastDirection != 0, direction == -lastDirection, time - lastTime < Self.window, !suspect {
        suspect = true
        return false
      }
      suspect = false
      lastDirection = direction
      return true
    }
  }
}
