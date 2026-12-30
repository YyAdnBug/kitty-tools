// 程序坞预览要的窗口服务器私有接口（第九族；用户 2026-10-22 拍板 A1「四个都用」，同日又同意加一个查桌面的）。
// 跑起来时才按名字从系统框架里取：不链接、不写进工程设置；哪一个取不到，用到它的函数就返回 nil / false，调用方退回公开做法。
// AltTab、DockDoor 用的是同一组（两家都是 GPL：只照着他们和 yabai / Hammerspoon 公开的声明核对签名，一行代码都不拷）：
//   _AXUIElementGetWindow            辅助功能里的窗口 → 窗口编号（没有公开接口）
//   CGSHWCaptureWindowList           按编号截一扇窗口：别的桌面上的也截得到（公开的 ScreenCaptureKit 截不到，本机 macOS 27.0.1
//                                    实测报错）；当前桌面的也比它直接出缩略图快（数字在 PLAN §10「程序坞预览」），所以一律用这个
//   CGSCopySpacesForWindows          窗口在不在某个桌面上：App 关掉却还留着的窗口（微信的聊天窗口）不在任何桌面，不认它就会
//                                    被当成「在别的桌面」列出来
//   CGSSetSymbolicHotKeyEnabled      关掉 / 还回系统的 ⌘Tab、⇧⌘Tab（窗口切换器「换掉系统的 ⌘Tab」，2026-12-14 用户拍板 B3
//                                    同意加；同 AltTab 的做法：系统的切换器在窗口服务器里先收走这两个键，热键拿不到；会话层的
//                                    事件拦截看得到，但拦截只许状态屏建）；2026-12-30 起也关 / 还 F4 上的系统动作（设置 › 启动台
//                                    「F4 打开启动台」，同一个道理）
//   CGSSetConnectionProperty         只用来设 SetsCursorInBackground：别的 App 在前台时也能换光标（钉图边上改大小的箭头，
//                                    2026-12-25 用户同意加；不设的话系统不理后台 App 换光标），和菜单栏收纳 15–26 上拖图标时
//                                    藏光标（MenuBarItems.borrowingPointer；不设的话藏不住，还照样回成功）
//   CGSCopyManagedDisplaySpaces      每块屏此刻是哪一种桌面，只用来认全屏（issue #120，2026-12-28 用户同意加，只读；DynamicNotch 同一个
//                                    做法）：别的 App 全屏没有，Apple 没有公开接口。用它的是 Shell/IslandFullScreen.swift
//   _SLPSSetFrontProcessWithOptions  按编号把那扇窗口的 App 拿到最前（光靠它不一定切桌面，见 WindowFollow），再用
//   + SLPSPostEventRecordTo          一条「当 key」的事件让那扇窗口当 key；本 App 从不激活，公开的 activate 受 macOS 14 起的
//                                    协作式激活限制，常被驳回
// 第一次用到时才取符号（CGSMainConnectionID 要在 NSApplication 起来之后调，不然断言崩溃）：用的地方先在主线程调一次
// prepare()，别让第一次落到 @concurrent 的截图线程上。
// 配套两个：CGSMainConnectionID（CGS 接口要的连接号）、GetProcessForPID（已废弃的公开函数，SLPS 要的进程序号；直接调有废弃警告）。
// 全仓库只有这个文件碰这些符号（mac-native §3 的 C API 白名单）。
// ponytail: 掩码、选项位、事件记录的格式都是逆向来的（各处注释里写了出处），系统改了要重新核对：跑 DockPreviewProbeTests、
// 走 HANDTEST「程序坞预览手测」1–3；接口在、行为变了时（截出来全透明、切错窗口）调用方的退路接得住，不会崩。

import AppKit
import ApplicationServices

nonisolated enum WindowServer {
  /// 窗口在哪：当前看着的桌面（几块屏各有一个）、别的桌面、哪个桌面都不在（关掉却还留着的、隐藏起来的）
  enum Place: Equatable { case current, other, nowhere }

  /// 辅助功能里的窗口 → 窗口编号；接口不在或问不到时 nil
  static func windowID(of element: AXUIElement) -> CGWindowID? {
    guard let getWindow = symbols.getWindow else { return nil }
    var id: CGWindowID = 0
    return getWindow(element, &id) == .success && id != 0 ? id : nil
  }

  /// 在主线程（NSApplication 起来之后）先把符号取好
  static func prepare() { _ = symbols }

  /// 截窗口的私有接口在不在（不在时当前桌面上的退回 ScreenCaptureKit）
  static var canCapture: Bool { symbols.connection != nil && symbols.capture != nil }

  /// 窗口在哪个桌面；接口不在时 nil（调用方当「不知道」，别的桌面上的就不列）
  static func place(of id: CGWindowID) -> Place? {
    guard let connection = symbols.connection, let copySpaces = symbols.copySpaces else {
      return nil
    }
    func spaces(_ mask: Int32) -> Int {
      let list = copySpaces(connection, mask, [NSNumber(value: id)] as CFArray)?.takeRetainedValue()
      return (list as? [NSNumber])?.count ?? 0
    }
    // 掩码：1 当前桌面、2 别的桌面、4 用户的桌面（不含系统自己的）；5 = 当前的、7 = 全部（AltTab 同样这么问）
    return place(current: spaces(0x5), all: spaces(0x7))
  }

  /// 两次问到的桌面个数 → 在哪。纯函数，配单测
  static func place(current: Int, all: Int) -> Place {
    current > 0 ? .current : all > 0 ? .other : .nowhere
  }

  /// 这块屏此刻是不是全屏的桌面（issue #120）。screens：一共几块屏。认不出时 nil（接口不在、
  /// 给的东西不认得、没有这块屏），调用方退回看窗口
  static func isFullScreenDesktop(display: CGDirectDisplayID, screens: Int) -> Bool? {
    guard let connection = symbols.connection, let copyDesktops = symbols.copyDesktops,
      let uuid = CGDisplayCreateUUIDFromDisplayID(display)?.takeRetainedValue(),
      let name = CFUUIDCreateString(nil, uuid)
    else { return nil }
    return isFullScreenDesktop(
      copyDesktops(connection)?.takeRetainedValue(), display: name as String, screens: screens)
  }

  /// 同上，从接口给的东西到结论（纯函数，配单测）：一块屏一项，「Display Identifier」是屏的 UUID，「Current Space」的 type 是
  /// 0 普通桌面、4 全屏的（2026-12-28 本机 27.3 量过，进出全屏各有约半秒的过渡，见单测 enteringAndLeavingFullScreenFlipsOnce；
  /// 左右分屏照 DynamicNotch 也算 4，没在本机量过，报的是别的就 nil）。没有公开的格式，一层一层认，不认得的当没有。
  /// 「显示器具有单独的空间」关着时几块屏共用一项，名字是「Main」（DynamicNotch PR #316）：普通桌面就都不是全屏；是全屏的时，
  /// 只有一块屏就是它，有几块就说不出是哪一块，nil
  static func isFullScreenDesktop(_ list: Any?, display: String, screens: Int) -> Bool? {
    let entries = (list as? [Any] ?? []).compactMap { $0 as? [String: Any] }
    func entry(_ name: String) -> [String: Any]? {
      entries.first {
        ($0["Display Identifier"] as? String)?.caseInsensitiveCompare(name) == .orderedSame
      }
    }
    let own = entry(display)
    let current = (own ?? entry("Main"))?["Current Space"] as? [String: Any]
    switch current?["type"] as? Int {
    case 0: return false
    case 4: return own != nil || screens == 1 ? true : nil
    default: return nil
    }
  }

  /// 整扇窗口的图，一点一像素（不带阴影；fullResolution：按屏幕的真实像素，Retina 上是两倍——窗口切换器「预览所选窗口」盖在
  /// 原处那张用，1x 拉满整扇窗口时字是糊的）；截不到或接口不在时 nil。同步调用，要在主线程外调（WindowShots）
  static func capture(_ id: CGWindowID, fullResolution: Bool = false) -> CGImage? {
    guard let connection = symbols.connection, let capture = symbols.capture else { return nil }
    var number = id
    // 选项：1<<11 不按全局裁切形状、1<<19 完整尺寸（开着台前调度时不被缩小变形；屏幕外的部分照样截不到）、
    // 1<<9 名义分辨率（1x：缩略图够用，像素只有 2x 的四分之一）
    let options: UInt32 = (1 << 11) | (1 << 19) | (fullResolution ? 0 : 1 << 9)
    let images = capture(connection, &number, 1, options)?
      .takeRetainedValue()
    return (images as? [CGImage])?.first
  }

  /// 把那扇窗口拿到最前并当 key（在别的桌面就切过去）。接口不在或没成功时 false，调用方退回 NSRunningApplication.activate
  static func bringToFront(pid: pid_t, window id: CGWindowID) -> Bool {
    guard let processForPID = symbols.processForPID, let setFront = symbols.setFront,
      let post = symbols.post
    else { return false }
    var process = ProcessSerialNumber()
    guard processForPID(pid, &process) == noErr else { return false }
    // 0x200：当成用户自己点的（kCPSUserGenerated），系统照常切桌面、播切换动画
    guard setFront(&process, id, 0x200) == .success else { return false }
    // 左键正按着（拖着文件切窗口）：松开那条也写明还按着，不然收到它的 App 当成放下了
    let holding = CGEventSource.buttonState(.combinedSessionState, button: .left)
    for down in [true, false] {
      var event = keyWindowEvent(id, down: down, holding: holding)
      _ = post(&process, &event)
    }
    return true
  }

  /// 「让这扇窗口当 key」的事件记录。格式是 Hammerspoon issue #370 里公开的逆向结果（yabai 的写法），按 AltTab 后来踩过的坑改了
  /// 三处：① 缓冲区开 0x100、全部清零（记录本身 0xf8，macOS 14.7.4 起系统编码时会读过记录末尾，读到堆上的垃圾就闪退，
  /// paneru #123）；② 「按下」「松开」成对发（2026-12-25 对标排查 dock-A3：原来只发按下，抓鼠标的游戏一直以为左键按着、
  /// 切回来鼠标锁不回去）；③ 点的位置在窗口右下方很远处，屏幕坐标（0x10）、窗口内坐标（0x20）两处都写——只写窗口内那处时有的 App
  /// 拿到的是 (0, 0)，成对的一下就点到了左上角的按钮（AltTab #5381；不填 NaN；离窗口边一两点会落进拉伸区，macOS 27 上窗口被拉大，
  /// AltTab #5900）。事件按窗口编号投递，不看坐标。
  /// 0x04 记录长度 0xf8、0x08 事件类型（1 左键按下、2 松开）、0x10 和 0x20 起各 16 字节坐标（两个 Double）、0x3a 是 0x10、
  /// 0x3c 起 4 字节窗口编号（小端）、0xc4 此刻按着的鼠标键（真的左键正按着时是 1，AltTab #6214）。纯函数，配单测
  static func keyWindowEvent(_ id: CGWindowID, down: Bool, holding: Bool) -> [UInt8] {
    var bytes = [UInt8](repeating: 0, count: 0x100)
    bytes[0x04] = 0xf8
    bytes[0x08] = down ? 0x01 : 0x02
    for offset in [0x10, 0x18, 0x20, 0x28] {
      withUnsafeBytes(of: 300_000.0.bitPattern.littleEndian) {
        bytes.replaceSubrange(offset..<offset + 8, with: $0)
      }
    }
    bytes[0x3a] = 0x10
    withUnsafeBytes(of: id.littleEndian) { bytes.replaceSubrange(0x3c..<0x40, with: $0) }
    bytes[0xc4] = holding ? 1 : 0
    return bytes
  }

  /// 系统自己的 ⌘Tab（1）、⇧⌘Tab（2）开不开（窗口切换器换掉它们时关、还回去时开）。两个都设成了才 true；接口不在、一个成一个
  /// 不成时 false，调用方当没成。关的方向一半成时把关上的那个开回去（不能只关一半又没记账、以后没人还）；开的方向开回几个算几个、
  /// 不退（退了就是又关上），账留着下次再试
  @discardableResult static func setSystemCommandTab(enabled: Bool) -> Bool {
    guard let set = symbols.setSymbolicHotKey else { return false }
    let first = set(1, enabled) == .success
    let second = set(2, enabled) == .success
    if first != second, !enabled { _ = set(first ? 1 : 2, true) }
    return first && second
  }

  /// 系统登记在 F4 那个键上的两个动作开不开（设置 › 启动台「F4 打开启动台」）：187 = 印着放大镜的（键码 177，系统搜索）、
  /// 173 = 老键盘印着启动台图标的（键码 131）；27.3 的热键表里查到的，两个都带 fn 标志。老键盘那个可有可无：放大镜键设成了就算成
  @discardableResult static func setSystemLaunchpadKeys(enabled: Bool) -> Bool {
    guard let set = symbols.setSymbolicHotKey, set(187, enabled) == .success else { return false }
    _ = set(173, enabled)
    return true
  }

  /// 换得掉系统的 ⌘Tab、F4（接口在）
  static var canReplaceSystemKeys: Bool { symbols.setSymbolicHotKey != nil }

  /// 别的 App 在前台时，本 App 换光标算不算数（系统默认不算）。只在真要换的那一会儿开着，用完就关；接口不在就什么都不做，
  /// 光标照旧是箭头
  static func setsCursorInBackground(_ allowed: Bool) {
    guard let connection = symbols.connection, let set = symbols.setProperty else { return }
    _ = set(
      connection, connection, "SetsCursorInBackground" as CFString,
      allowed ? kCFBooleanTrue : kCFBooleanFalse)
  }

  /// 这几个接口在不在（设置页、探针看；哪个不在就退回哪条公开做法）
  static var missing: [String] {
    let all: [(String, Bool)] = [
      ("_AXUIElementGetWindow", symbols.getWindow != nil),
      ("CGSMainConnectionID", symbols.connection != nil),
      ("CGSHWCaptureWindowList", symbols.capture != nil),
      ("CGSCopySpacesForWindows", symbols.copySpaces != nil),
      ("GetProcessForPID", symbols.processForPID != nil),
      ("_SLPSSetFrontProcessWithOptions", symbols.setFront != nil),
      ("SLPSPostEventRecordTo", symbols.post != nil),
    ]
    return all.filter { !$0.1 }.map(\.0)
  }

  /// 缺了这些接口，用的人会碰到什么（设置页的橙字；同一个后果只说一次，按缺的先后）
  static func consequences(of missing: [String]) -> [String] {
    var result: [String] = []
    for name in missing {
      let consequence =
        switch name {
        case "_AXUIElementGetWindow": String(localized: "缩略图可能对不上窗口")
        case "CGSHWCaptureWindowList": String(localized: "别的桌面上的窗口没有缩略图")
        case "CGSCopySpacesForWindows": String(localized: "别的桌面上的窗口不列")
        case "CGSMainConnectionID": String(localized: "别的桌面上的窗口不列，也没有缩略图")
        default: String(localized: "点缩略图可能切不到那一扇")
        }
      if !result.contains(consequence) { result.append(consequence) }
    }
    return result
  }

  // MARK: 符号

  private typealias GetWindow =
    @convention(c) (AXUIElement, UnsafeMutablePointer<CGWindowID>) ->
    AXError
  private typealias MainConnection = @convention(c) () -> Int32
  private typealias CaptureList =
    @convention(c) (
      Int32, UnsafeMutablePointer<CGWindowID>, Int32, UInt32
    ) -> Unmanaged<CFArray>?
  private typealias CopySpaces = @convention(c) (Int32, Int32, CFArray) -> Unmanaged<CFArray>?
  private typealias CopyDesktops = @convention(c) (Int32) -> Unmanaged<CFTypeRef>?
  private typealias ProcessForPID =
    @convention(c) (
      pid_t, UnsafeMutablePointer<ProcessSerialNumber>
    ) -> OSStatus
  private typealias SetFront =
    @convention(c) (
      UnsafeMutablePointer<ProcessSerialNumber>, CGWindowID, UInt32
    ) -> CGError
  private typealias SetSymbolicHotKey = @convention(c) (Int32, Bool) -> CGError
  private typealias SetProperty = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> CGError
  private typealias PostEvent =
    @convention(c) (
      UnsafeMutablePointer<ProcessSerialNumber>, UnsafeMutablePointer<UInt8>
    ) -> CGError

  private struct Symbols {
    let getWindow: GetWindow?
    /// 连接号本身（不是函数）：取一次就够，整个进程同一个
    let connection: Int32?
    let capture: CaptureList?
    let copySpaces: CopySpaces?
    let copyDesktops: CopyDesktops?
    let processForPID: ProcessForPID?
    let setFront: SetFront?
    let post: PostEvent?
    let setSymbolicHotKey: SetSymbolicHotKey?
    let setProperty: SetProperty?
  }

  /// 第一次用时取一次（静态常量的初始化本身线程安全）；框架句柄不关，进程里本来就加载着
  private static let symbols: Symbols = {
    func load<T>(_ path: String, _ name: String, as type: T.Type) -> T? {
      guard let handle = dlopen(path, RTLD_LAZY), let symbol = dlsym(handle, name) else {
        return nil
      }
      return unsafeBitCast(symbol, to: type)
    }
    let services = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices"
    let graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics"
    let skyLight = "/System/Library/PrivateFrameworks/SkyLight.framework/SkyLight"
    return Symbols(
      getWindow: load(services, "_AXUIElementGetWindow", as: GetWindow.self),
      connection: load(graphics, "CGSMainConnectionID", as: MainConnection.self).map { $0() },
      capture: load(graphics, "CGSHWCaptureWindowList", as: CaptureList.self),
      copySpaces: load(graphics, "CGSCopySpacesForWindows", as: CopySpaces.self),
      copyDesktops: load(graphics, "CGSCopyManagedDisplaySpaces", as: CopyDesktops.self),
      processForPID: load(services, "GetProcessForPID", as: ProcessForPID.self),
      setFront: load(skyLight, "_SLPSSetFrontProcessWithOptions", as: SetFront.self),
      post: load(skyLight, "SLPSPostEventRecordTo", as: PostEvent.self),
      setSymbolicHotKey: load(skyLight, "CGSSetSymbolicHotKeyEnabled", as: SetSymbolicHotKey.self)
        ?? load(graphics, "CGSSetSymbolicHotKeyEnabled", as: SetSymbolicHotKey.self),
      setProperty: load(graphics, "CGSSetConnectionProperty", as: SetProperty.self))
  }()
}
