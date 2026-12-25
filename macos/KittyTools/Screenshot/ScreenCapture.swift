// 截图与截图翻译的冻结帧：按下热键时先把每块屏幕截成静止图，框选、裁剪、取色都只读这一帧（先截后选，PLAN §10）。
// ScreenCaptureKit 逐屏截：各屏的缩放比例可以不同，一屏一张、各按自己的像素尺寸（修旧版混合缩放错位，§11 #14）；
// 几块屏同时截（体检 B47：以前一块截完才截下一块，热键到遮罩的等待随屏幕数线性增加）。
// 同一时刻拍一份窗口快照（CGWindowList，从前到后），截图模式悬停高亮、单击截整窗都按它命中（§11 #41）；每扇窗口记着
// 归哪个进程，悬停时只问那个 App 窗口里的元素（ElementFinder，2026-11-08）。
// 本 App 开着的窗口（浮层、设置窗、引导、钉图）照常截进去、能悬停选中；截图自己的装饰排除（keptOwnWindows）。
// 设置 › 截图的两个开关（第四轮体检 X8 X9）：带上鼠标指针（只有截图这一路，cursor 参数）、截图录屏时隐藏桌面图标
// （访达画桌面图标的那扇窗口排除在外，desktopIconWindows；录屏那边见 ScreenRecorder.makeFilter）。
// 「只冻结鼠标所在的屏幕」（2026-12-20，默认关）开着时只截一块屏（pointerScreen），别的屏不盖遮罩、照常显示。

import AppKit
import ScreenCaptureKit

enum ScreenCapture {
  struct Shot {
    let screen: NSScreen
    /// 该屏的物理像素图
    let image: CGImage
    /// 冻结那一刻与该屏相交的窗口（该屏视图坐标，点，原点左下），从前到后
    var windows: [CGRect] = []
    /// 和 windows 一一对应：悬停时问哪几个进程要窗口里的元素（ElementFinder；按顺序，第一个问出东西的算）
    var owners: [[pid_t]] = []
    /// 和 windows 一一对应：窗口号（单击窗口出图时单独截它、带透明圆角和阴影，WindowShot）；菜单栏那条、程序坞、
    /// 自家窗口里只算一块的（便签那叠）是 nil
    var windowIDs: [CGWindowID?] = []
  }

  /// 悬停列表里的一扇窗口：矩形（AppKit 全局坐标）、问哪几个进程要里面的元素（一般就是窗口的主人；菜单栏那条见
  /// hoverWindows），和窗口层级（程序坞那一条按它插进去）
  struct Window: Equatable {
    var frame: CGRect
    var pids: [pid_t]
    var layer = 0
    /// 窗口号（WindowShot 单独截它）；菜单栏那条、程序坞、只算一块的自家窗口没有
    var id: CGWindowID? = nil
  }

  /// 本 App 窗口的几项特征（取自 NSApp.windows），决定它留不留在冻结帧里
  struct OwnWindow {
    let id: CGWindowID
    let className: String
    let level: Int
    let isVisible: Bool
    let alpha: CGFloat
    /// 挂在哪个窗口上（sheetParent ?? parent 的窗口号）：sheet、确认框、弹出框这类子窗口
    var parent: CGWindowID? = nil
    /// 窗口里真有东西的那一块（AppKit 全局坐标）；**nil = 整个窗口**（别的窗口都是）。便签屏幕边缘那叠的面板
    /// （NoteDeckPanel）是一大块透明窗口，悬停列表里只算它里面的便签 / 标签列；它这时什么都没画（收着、正在收）给的是
    /// .zero——太小的（windowFrames 按 20 pt 筛）不进悬停列表，不是「整个窗口」
    var content: CGRect? = nil
    /// 状态栏层级、却是截图录屏要照拍的内容（打了 captureMark 的：刘海岛、启动台、程序坞预览；2026-12-14 用户：截图、录屏要
    /// 拍得到刘海岛）。岛的「截图、录屏时藏起来」开着（sharingType 是 .none）时不算
    var inCaptures = false

    /// 菜单的窗口（菜单栏、右键、⋯、弹出按钮的菜单、子菜单）：在弹出菜单层级的自家窗口，**不看类名**——macOS 27.3 起
    /// 菜单画在 AppKit 包的一层玻璃窗口里（`_NSGlassEffectWindow`，屏上只有它；原来是 NSMenuWindowManagerWindow），
    /// 按「类名带 Menu」认，菜单开着照样被当成装饰排除（2026-12-21 用户：设置里「+」的菜单还是截不到，系统日志对上了窗口号）。
    /// 这一层另外只有分享菜单的 1 点透明锚点（SharePicker），留下也拍不出东西
    var isMenu: Bool { level == NSWindow.Level.popUpMenu.rawValue }
  }

  /// 截下所有屏幕。调用前先确认有「屏幕录制」授权（Permissions），否则每块屏幕会各弹一个系统框。
  /// 本 App 的窗口只留 keptOwnWindows 认下的，其余排除。menus：本 App 有菜单正开着（HotKeyCenter.openMenu），
  /// 它的窗口留下；没开着时屏上的自家菜单是刚点完、正在淡出的那份，不留。
  /// only：只截这一块屏（pointerScreen 挑的）；nil = 每块屏
  static func freeze(cursor: Bool = false, menus: Bool = false, only: CGDirectDisplayID? = nil)
    async throws -> [Shot]
  {
    let content = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: true)
    let hidesIcons = UserDefaults.standard.bool(forKey: Prefs.captureHideDesktopIcons)
    let own = ownWindows()
    // 菜单开着时，窗口服务器说在弹出菜单层级的自家窗口一律留：不指望 AppKit 画菜单的窗口都在 NSApp.windows 里（27.3 换成了
    // 玻璃窗口，见 OwnWindow.isMenu）
    let popUp = Int(CGWindowLevelForKey(.popUpMenuWindow))
    let menuWindows =
      menus
      ? Set(
        content.windows.filter {
          $0.owningApplication?.processID == getpid() && $0.windowLayer == popUp
        }.map(\.windowID)) : []
    let kept = keptOwnWindows(own, menus: menus).union(menuWindows)
    let known = Set(own.map(\.id))
    if menus {
      let named = own.filter { menuWindows.contains($0.id) }.map { "\($0.className)@\($0.level)" }
      // 日志可记：本 App 自己窗口的类名和层级
      Log.screenshot.info(
        "冻结：本 App 的菜单开着，留下弹出菜单层级的窗口 \(menuWindows.count) 扇（NSApp.windows 里的：\(named.joined(separator: ", "))）"
      )
    }
    let listed = windowFrames(
      CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]] ?? [],
      ownPID: getpid(), keeping: kept, primaryHeight: NSScreen.screens.first?.frame.height ?? 0,
      raised: raisedOwnWindows(own, kept: kept),
      contents: Dictionary(
        own.compactMap { window in window.content.map { (window.id, $0) } },
        uniquingKeysWith: { first, _ in first }))
    // 菜单栏那条问前台 App（它自己的菜单）和控制中心（Wi‑Fi、时钟这些系统图标）；程序坞那一条要辅助功能才读得到
    let menuBar = [
      NSWorkspace.shared.frontmostApplication?.processIdentifier,
      NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.controlcenter")
        .first?.processIdentifier,
    ].compactMap { $0 }
    // 菜单栏自动隐藏、全屏 App 的桌面上，那一条还在窗口列表里却看不见：不收，免得挡住窗口顶上
    let mainMenu = Int(CGWindowLevelForKey(.mainMenuWindow))
    let windows = hoverWindows(
      listed.filter { $0.layer != mainMenu || isReserved($0.frame) }, menuBar: menuBar,
      dock: Permissions.isAccessibilityTrusted ? ElementFinder.dockBar() : nil)
    // 不在 NSApp.windows 里的自家窗口（系统画的快照等）也排除；只有状态栏层级的照旧留（菜单栏图标，以防它不在列表里）
    let ownWindows =
      content.windows.filter {
        $0.owningApplication?.processID == getpid() && !kept.contains($0.windowID)
          && (known.contains($0.windowID)
            || $0.windowLayer != NSWindow.Level.statusBar.rawValue)
      }
      + (hidesIcons ? desktopIconWindows(in: content.windows) : [])
    let jobs = content.displays.compactMap { display -> (NSScreen, SCContentFilter)? in
      // 要的那块屏刚拔掉、不在列表里了：照旧截每块屏
      guard
        only == nil || display.displayID == only
          || !content.displays.contains(where: { $0.displayID == only }),
        let screen = NSScreen.screens.first(where: { $0.displayID == display.displayID })
      else { return nil }
      return (screen, SCContentFilter(display: display, excludingWindows: ownWindows))
    }
    // 几块屏一起等系统截（真正的活在 ScreenCaptureKit 的进程里）：每块屏一个任务，都留在主 actor 上，只带着
    // Filters（主 actor 隔离的类是 Sendable）和下标走——SCContentFilter 不是 Sendable，不能直接捕获进任务
    // （TaskGroup 的 @MainActor 子任务在 Swift 6.2 的区域检查器里报「不认识的模式」，所以用一组 Task）。
    // 按屏幕原来的顺序收；一块失败就取消其余的，整个抛出去
    let filters = Filters(jobs.map(\.1))
    let tasks = jobs.indices.map { index in
      Task {
        let filter = filters.items[index]
        let configuration = SCStreamConfiguration()
        let scale = CGFloat(filter.pointPixelScale)
        configuration.width = Int(filter.contentRect.width * scale)
        configuration.height = Int(filter.contentRect.height * scale)
        configuration.showsCursor = cursor
        return try await SCScreenshotManager.captureImage(
          contentFilter: filter, configuration: configuration)
      }
    }
    defer { for task in tasks { task.cancel() } }
    // 铺满整块屏的窗口一起单独截一小张：几乎全透明的（语音输入、自动化工具每块屏铺一扇）不进悬停列表，不然单击只选得中整块屏
    // （对标排查 screenshot-A5）。只看大小不行：第二块屏上全屏的播放器、放映也铺满
    let covers = screenCovers(windows, screens: NSScreen.screens.map(\.frame), ownPID: getpid())
    let suspects = content.windows.filter { covers.contains($0.windowID) }
    let looks = Filters(suspects.map { SCContentFilter(desktopIndependentWindow: $0) })
    let peeks = suspects.indices.map { index in Task { await peek(looks.items[index]) } }
    var images: [CGImage] = []
    for task in tasks { images.append(try await task.value) }
    var clear = Set<CGWindowID>()
    for (window, peek) in zip(suspects, peeks) {
      if let image = await peek.value, !WindowShot.fits(image) { clear.insert(window.windowID) }
    }
    if !clear.isEmpty { Log.screenshot.info("冻结：\(clear.count) 扇铺满屏幕的透明窗口不进悬停列表") }
    return zip(jobs, images).map { job, image in
      let screen = job.0
      let origin = screen.frame.origin
      let here = windows.filter {
        $0.frame.intersects(screen.frame) && $0.id.map(clear.contains) != true
      }
      return Shot(
        screen: screen, image: image,
        windows: here.map { $0.frame.offsetBy(dx: -origin.x, dy: -origin.y) },
        owners: here.map(\.pids), windowIDs: here.map(\.id))
    }
  }

  /// 盖住整块屏的别家窗口（freeze 里单独截一小张看是不是透明的）。纯函数，配单测
  static func screenCovers(_ windows: [Window], screens: [CGRect], ownPID: pid_t) -> Set<CGWindowID>
  {
    Set(
      windows.filter { window in
        !window.pids.contains(ownPID) && screens.contains { window.frame.contains($0) }
      }.compactMap(\.id))
  }

  /// 单独截一扇窗口的一小张（只看有没有东西）；半秒没回就不等了（nil = 当它有东西）
  private static func peek(_ filter: SCContentFilter) async -> CGImage? {
    let shot = try? await within(.milliseconds(500)) { () async throws -> CGImage? in
      let configuration = SCStreamConfiguration()
      configuration.width = 64
      configuration.height = 64
      configuration.scalesToFit = true
      configuration.preservesAspectRatio = false
      configuration.showsCursor = false
      configuration.ignoreShadowsSingleWindow = true
      configuration.shouldBeOpaque = false
      return try await SCScreenshotManager.captureImage(
        contentFilter: filter, configuration: configuration)
    }
    return shot ?? nil
  }

  /// 截图遮罩的层级：盖住菜单栏、程序坞和开着的弹出菜单（popUpMenu + 1）；屏上有别家的窗口更高（置顶小窗实测有 99999 的）就抬到
  /// 它上面，不然那一块不压暗、也没法从那里起框（对标排查 screenshot-A6）。录屏的点按圈、摄像头小窗在它上面一层
  static func coverLevel() -> NSWindow.Level {
    let info =
      CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
      as? [[String: Any]] ?? []
    return NSWindow.Level(rawValue: coverLevel(info, ownPID: getpid()))
  }

  /// 纯函数，配单测：全透明的、自家的、归 WindowServer 的（光标、屏幕边上的指示灯）不算，封顶在光标下面
  static func coverLevel(_ info: [[String: Any]], ownPID: pid_t) -> Int {
    let cursor = Int(CGWindowLevelForKey(.cursorWindow))
    let highest =
      info.filter {
        $0[kCGWindowOwnerPID as String] as? Int32 != ownPID
          && $0[kCGWindowOwnerName as String] as? String != "Window Server"
          && ($0[kCGWindowAlpha as String] as? Double ?? 1) > 0
      }.compactMap { $0[kCGWindowLayer as String] as? Int }.filter { $0 < cursor }.max() ?? 0
    return min(max(NSWindow.Level.popUpMenu.rawValue, highest) + 1, cursor - 2)
  }

  /// 设置 › 截图「只冻结鼠标所在的屏幕」开着时只冻哪块屏（freeze 的 only）；关着、只有一块屏、哪块都对不上时 nil = 每块屏。
  /// region：一开始就选中的上次区域（截取上次区域），冻结它所在的那块屏
  static func pointerScreen(region: CGRect?) -> CGDirectDisplayID? {
    let screens = NSScreen.screens
    guard screens.count > 1, UserDefaults.standard.bool(forKey: Prefs.captureFreezesPointerScreen),
      let index = frozenScreen(
        mouse: NSEvent.mouseLocation, region: region, in: screens.map(\.frame))
    else { return nil }
    return screens[index].displayID
  }

  /// 冻结哪块屏（frames 的下标）：给了上次区域就是和它相交最多的那块，否则鼠标所在的那块（含上边，同 SelectionSession.start）
  static func frozenScreen(mouse: CGPoint, region: CGRect?, in frames: [CGRect]) -> Int? {
    if let region, let placed = RegionSelector.placement(of: region, in: frames) {
      return placed.index
    }
    return NSScreen.index(containing: mouse, in: frames)
  }

  /// 访达画桌面图标的那扇窗口（X9）：访达的、层级正好是桌面图标那一层（27.0.1 实测就一扇，铺满整块屏）
  static func isDesktopIcons(bundleID: String?, layer: Int) -> Bool {
    bundleID == "com.apple.finder" && layer == Int(CGWindowLevelForKey(.desktopIconWindow))
  }

  static func desktopIconWindows(in windows: [SCWindow]) -> [SCWindow] {
    windows.filter {
      isDesktopIcons(bundleID: $0.owningApplication?.bundleIdentifier, layer: $0.windowLayer)
    }
  }

  /// 冻结这一步最多等多久（第四轮体检 E22）：截屏的系统服务偶尔不返回，一直等下去 isCapturing 就一直为真、
  /// 截图家族的热键全被静默忽略。平常几十毫秒
  static let freezeTimeout: Duration = .seconds(5)

  /// 等 work 最多 limit：超时返回 nil；work 照样跑完，晚到的结果丢掉（系统调用取消不了）。work 抛错就抛出去。配单测
  static func within<T>(_ limit: Duration, _ work: @escaping @MainActor () async throws -> T)
    async throws -> T?
  {
    let race = Race<T>()
    await withCheckedContinuation { (wake: CheckedContinuation<Void, Never>) in
      race.wake = wake
      race.timer = Task {
        try? await Task.sleep(for: limit)
        race.finish(nil)
      }
      Task {
        do {
          race.finish(.success(try await work()))
        } catch {
          race.finish(.failure(error))
        }
      }
    }
    // 交出去就放手：race 还被没跑完的那个任务拿着（超时后晚到的 work），别让它多拖着整屏的冻结帧
    let result = race.result
    race.result = nil
    return try result?.get()
  }

  /// within 里先到的那一个（结果或超时）：先到的叫醒等着的、停掉计时，后到的不算
  private final class Race<T> {
    var wake: CheckedContinuation<Void, Never>?
    var result: Result<T, any Error>?
    var timer: Task<Void, Never>?

    // Xcode 26.3 / Swift 6.2.4 的 EarlyPerfInliner 会在合成的 deinit 上崩溃；
    // 显式空 deinit 让优化器走稳定的 SIL 路径。
    deinit {}

    func finish(_ result: Result<T, any Error>?) {
      guard let wake else { return }
      self.wake = nil
      self.result = result
      timer?.cancel()
      timer = nil
      wake.resume()
    }
  }

  /// NSWindow.windowNumber → CGWindowID；不是窗口服务器里的窗口号时 nil。两种情况：没显示过的窗口是负数（defer 建的
  /// 面板第一次露出来之前）；macOS 27 上菜单栏图标的窗口（NSStatusBarWindow）给 2³²（0x1_0000_0000，实测崩溃报告），
  /// 装不进 UInt32——直接 CGWindowID(_:) 会让截图、录屏一开始就闪退（0.4.0）。窗口号一律经这里转
  static func windowID(_ number: Int) -> CGWindowID? {
    number > 0 ? CGWindowID(exactly: number) : nil
  }

  /// 鼠标在 point（AppKit 全局坐标）按下会点中的窗口归哪个进程（别的 App 的也认）；没点中窗口时 nil。
  /// 浮层和便签那叠的「点别处」用它认出点的是输入法的窗口（OverlayPanel.isInputMethodClick）
  static func ownerPID(at point: CGPoint) -> pid_t? {
    guard let id = windowID(NSWindow.windowNumber(at: point, belowWindowWithWindowNumber: 0)),
      let info = (CGWindowListCopyWindowInfo([.optionIncludingWindow], id) as? [[String: Any]])?
        .first
    else { return nil }
    return info[kCGWindowOwnerPID as String] as? pid_t
  }

  /// 截图录屏照拍的自家窗口的记号（OwnWindow.inCaptures）：刘海岛（Island.makeWindow）、启动台（LaunchpadPanel）、
  /// 程序坞预览（DockPreview.makePanel）建窗口时打上。以后新加的状态栏层级窗口默认不打，就照旧不进画面
  static let captureMark = NSUserInterfaceItemIdentifier("kitty.inCaptures")

  /// 本 App 此刻的窗口（NSApp.windows），窗口号转不成 CGWindowID 的不列（见 windowID）
  static func ownWindows() -> [OwnWindow] {
    let number = { (window: NSWindow) in windowID(window.windowNumber) }
    return NSApp.windows.compactMap { window in
      number(window).map {
        OwnWindow(
          id: $0, className: String(describing: type(of: window)), level: window.level.rawValue,
          isVisible: window.isVisible, alpha: window.alphaValue,
          parent: (window.sheetParent ?? window.parent).flatMap(number),
          content: (window as? NoteDeckPanel)?.contentFrame(),
          inCaptures: window.identifier == captureMark && window.sharingType != .none)
      }
    }
  }

  /// freeze 里各屏截图任务共用的 filter（见 freeze）
  private final class Filters {
    let items: [SCContentFilter]
    init(_ items: [SCContentFilter]) { self.items = items }
  }

  /// 本 App 哪些窗口留在冻结帧和悬停列表里（用户 2026-09-26：截图要能截到本 App 自己）：开着的普通窗口都留——
  /// 剪贴板面板、翻译浮窗、启动器、⌘Y 放大预览、设置窗、引导、钉图、便签屏幕边缘那叠的面板（NoteDeckPanel，浮动层级：
  /// 打开着的便签是内容；边上的药丸在状态栏层级，按层级不留）、浮动便签（NoteFloatPanel，普通或浮动层级；它收回时的
  /// 替身是 PanelStandIn，不留），截图时能悬停、单击选中；菜单栏图标也留
  /// （状态栏层级、类名带 StatusBar）。其余排除：刚 orderOut 的（不可见或全透明）、面板淡出中的替身（PanelStandIn）、状态栏层级及以上的
  /// 截图装饰（刘海岛、飞行卡片、常驻缩略图、长截图 / 录屏的边框、上一次的遮罩、菜单），以及按类名认的遮罩、长截图面板、
  /// 不在弹出菜单层级的菜单窗口。录屏时菜单栏的停止项（NSStatusBarWindow）同菜单栏图标一样留在冻结帧里（它本来就在菜单栏上，
  /// 不在悬停列表里：windowFrames 只收程序坞以下的层、弹出菜单和菜单栏那一条），可以接受。
  /// menus：本 App 的菜单正开着（热键在菜单开着时按的，2026-12-11 用户：截不到弹出菜单）时菜单的窗口（isMenu）也留，
  /// 能悬停、单击选中；没开着时的是正在淡出的那份，照旧排除。
  /// 工具提示看得见就留（2026-12-21：同别的 App 的工具提示、系统截图；原来按类名一律排除）：系统把它摆在它挂的窗口上面一层，
  /// 挂在状态栏层级装饰上的那份层级也到了状态栏以上，按层级照旧不留。
  /// 状态栏层级里打了记号的（inCaptures：刘海岛、启动台、程序坞预览，2026-12-14）看得见就留；启动台和程序坞预览冻结完才收
  /// （AppDelegate.closeAfterFreeze）。纯函数，配单测
  static func keptOwnWindows(_ windows: [OwnWindow], menus: Bool = false) -> Set<CGWindowID> {
    let status = NSWindow.Level.statusBar.rawValue
    let chrome = ["SelectionOverlay", "ScrollCapturePanel", "PanelStandIn", "Menu"]
    return Set(
      windows.filter { window in
        if window.inCaptures { return window.isVisible && window.alpha > 0 }
        if window.isMenu { return menus && window.isVisible && window.alpha > 0 }
        if window.level == status { return window.className.contains("StatusBar") }
        return window.isVisible && window.alpha > 0 && window.level < status
          && !chrome.contains { window.className.contains($0) }
      }.map(\.id))
  }

  /// 悬停列表里不看层级也收的自家窗口（windowFrames 的 raised）：留下的、在状态栏以下的（浮层在程序坞之上一层，
  /// OverlayPanel.windowLevel，2026-12-21 抬上去的；普通、浮动层级的本来就收），和打了记号的启动台、程序坞预览——
  /// 刘海岛不进（窗口比形状大，悬停是一大块透明框）；菜单栏图标在状态栏层级，照旧不进。纯函数，配单测
  static func raisedOwnWindows(_ windows: [OwnWindow], kept: Set<CGWindowID>) -> Set<CGWindowID> {
    Set(
      windows.filter { window in
        kept.contains(window.id)
          && (window.inCaptures
            ? window.className != "IslandPanel"
            : window.level < NSWindow.Level.statusBar.rawValue)
      }.map(\.id))
  }

  /// 录屏时本 App 哪些窗口录进去（R4-a，白名单）：过滤器排除整个本 App，只把这几类面板列进例外——OverlayPanel（剪贴板、
  /// 启动器、翻译浮窗、两个 ⌘Y）、钉图 PinPanel、便签屏幕边缘那叠的面板 NoteDeckPanel（扇出的标签和打开的便签是内容，
  /// 同钉图；边上的药丸是状态栏层级的普通 NSPanel，不列）、浮动便签 NoteFloatPanel（同样是内容）、设置窗（普通 NSWindow）和它的 SwiftUI sheet（引导、速查表，实测类名
  /// SheetPresentationWindow）、选文件夹 / 另存为（NSOpenPanel / NSSavePanel，不挂在窗口上），以及挂在这些窗口上的子窗口
  /// （确认框 _NSAlertPanel 的 sheet、弹出框 _NSPopoverWindow，一层套一层也跟着）。**不看可见不可见**：收起着的、开过又
  /// 收起的开录后露出来照样录进去（第 0 批实测）。本 App 的菜单（isMenu：设置里的弹出菜单、右键菜单、菜单栏图标的菜单）
  /// 同别的 App 的菜单一样录进去（2026-12-11 用户：录不到弹出菜单；原来永远不列）。刘海岛、飞行卡片、常驻缩略图、截图遮罩、
  /// 长截图面板、录制边框和停止项、工具提示永远不列：以后新加的装饰窗口默认不进画面。除菜单外层级到状态栏及以上的一律不列
  /// （同名类也不行）；打了记号的（inCaptures：刘海岛、启动台、程序坞预览，2026-12-14）例外，照样录。纯函数，配单测
  static func recordedOwnWindows(_ windows: [OwnWindow]) -> Set<CGWindowID> {
    let status = NSWindow.Level.statusBar.rawValue
    let panels: Set = [
      "OverlayPanel", "PinPanel", "NoteDeckPanel", "NoteFloatPanel", "NSWindow",
      "SheetPresentationWindow", "NSOpenPanel", "NSSavePanel",
    ]
    var ids = Set(
      windows.filter {
        (panels.contains($0.className) && $0.level < status) || $0.isMenu || $0.inCaptures
      }.map(\.id)
    )
    while true {
      let children = windows.filter { window in
        !ids.contains(window.id) && window.level < status
          && window.parent.map(ids.contains) == true
          && !["Menu", "ToolTip"].contains { window.className.contains($0) }
      }
      if children.isEmpty { return ids }
      ids.formUnion(children.map(\.id))
    }
  }

  /// 长截图时本 App 哪些窗口照拍（2026-11-20：以前整个本 App 都滤掉，对着设置窗、全部便签窗口长截图拍到的是它们后面的东西）：
  /// 录屏白名单里去掉浮层和屏幕上的那几样——设置窗、全部便签、截图历史（NSWindow）、它们的 sheet、选文件 / 另存为框，和挂在
  /// 上面的确认框、弹出框照拍；浮层（没固定的开始前收了，固定着的压在选区上会吞滚轮）、钉图（压在选区上的淡到 0.3 让开，拍进去
  /// 是一块鬼影）、浮动便签和那叠不拍；边框、长截图面板、轻提示这些装饰本来就不在白名单里。打了记号的（刘海岛、启动台、
  /// 程序坞预览）也不拍：长截图一帧帧拼，岛上的东西一变就被拼进好几段，那两块开始前就收了。纯函数，配单测
  static func scrolledOwnWindows(_ windows: [OwnWindow]) -> Set<CGWindowID> {
    let onScreen: Set = ["OverlayPanel", "PinPanel", "NoteDeckPanel", "NoteFloatPanel"]
    return recordedOwnWindows(windows.filter { !onScreen.contains($0.className) && !$0.inCaptures })
  }

  /// 窗口列表（CGWindowListCopyWindowInfo 的结果，从前到后）→ 可截的窗口矩形（AppKit 全局坐标，原点在主屏左下）和
  /// 归哪个进程，顺序不变。只要普通层到浮动面板（低于程序坞）、展开着的弹出菜单和菜单栏那一条（主菜单层级，归 WindowServer，
  /// 2026-11-08 用户：程序坞和菜单栏截不到；程序坞那扇是盖满整屏的透明窗口，不在这里收，见 hoverWindows）；去掉全透明、太小的和自家窗口
  /// （keeping 里的除外：keptOwnWindows 留下的）。contents：自家窗口里只算哪一块（OwnWindow.content，已经是 AppKit
  /// 全局坐标；太小的同样不要）。raised：不看层级也收的自家窗口（raisedOwnWindows：浮层在程序坞之上一层；启动台、程序坞预览
  /// 在状态栏层级，拍进了冻结帧，悬停时得盖住它们后面的窗口，2026-12-14）。纯函数，配单测
  static func windowFrames(
    _ info: [[String: Any]], ownPID: pid_t, keeping: Set<CGWindowID>, primaryHeight: CGFloat,
    raised: Set<CGWindowID> = [], contents: [CGWindowID: CGRect] = [:]
  ) -> [Window] {
    let popUpMenu = Int(CGWindowLevelForKey(.popUpMenuWindow))
    let dock = Int(CGWindowLevelForKey(.dockWindow))
    let mainMenu = Int(CGWindowLevelForKey(.mainMenuWindow))
    return info.compactMap { window in
      guard let layer = window[kCGWindowLayer as String] as? Int,
        (0..<dock).contains(layer) || layer == popUpMenu
          || (window[kCGWindowOwnerPID as String] as? Int32 == ownPID
            && windowID(window[kCGWindowNumber as String] as? Int ?? 0).map(raised.contains) == true)
          // 主菜单层级只要 WindowServer 的那一条（别的 App 也能把窗口放在这一层）
          || (layer == mainMenu
            && window[kCGWindowOwnerName as String] as? String == "Window Server"),
        (window[kCGWindowAlpha as String] as? Double ?? 1) > 0,
        let bounds = window[kCGWindowBounds as String] as? [String: Any],
        let rect = CGRect(dictionaryRepresentation: bounds as CFDictionary),
        rect.width >= 20, rect.height >= 20
      else { return nil }
      let pid = window[kCGWindowOwnerPID as String] as? Int32 ?? 0
      let id = window[kCGWindowNumber as String] as? Int ?? 0
      if pid == ownPID, !keeping.contains(CGWindowID(id)) { return nil }
      if pid == ownPID, let content = contents[CGWindowID(id)] {
        return content.width >= 20 && content.height >= 20
          ? Window(frame: content, pids: [pid], layer: layer) : nil
      }
      // CG 全局坐标原点在主屏左上、y 向下。菜单栏那一条不给窗口号：它不是一扇能单独截的窗口
      return Window(
        frame: CGRect(
          x: rect.minX, y: primaryHeight - rect.maxY, width: rect.width, height: rect.height),
        pids: [pid], layer: layer, id: layer == mainMenu ? nil : windowID(id))
    }
  }

  /// 这一块（AppKit 全局坐标）是不是屏幕给菜单栏、程序坞留出来的地方：它的中心在某块屏里、又在那块屏的可用区外面。
  /// 菜单栏、程序坞自动隐藏（或者全屏 App 的桌面上）时可用区不给它们留地方，冻结时多半也看不见，悬停列表不收
  static func isReserved(_ frame: CGRect) -> Bool {
    let center = CGPoint(x: frame.midX, y: frame.midY)
    return NSScreen.screens.contains {
      $0.frame.contains(center) && !$0.visibleFrame.contains(center)
    }
  }

  /// 悬停列表的最后一步（纯函数，配单测）：菜单栏那条（主菜单层级）归 WindowServer，问它没用，换成 menuBar 这几个进程；
  /// 程序坞那一条（dock，ElementFinder.dockBar 读的）插在第一扇比它层级低的窗口前面（在菜单栏、弹出菜单后面）
  static func hoverWindows(_ windows: [Window], menuBar: [pid_t], dock: Window?) -> [Window] {
    let mainMenu = Int(CGWindowLevelForKey(.mainMenuWindow))
    var result = windows.map {
      $0.layer == mainMenu ? Window(frame: $0.frame, pids: menuBar, layer: $0.layer) : $0
    }
    if let dock {
      result.insert(dock, at: result.firstIndex { $0.layer < dock.layer } ?? result.endIndex)
    }
    return result
  }
}

extension NSScreen {
  /// ScreenCaptureKit 的 SCDisplay.displayID 对得上的屏幕编号
  var displayID: CGDirectDisplayID? {
    (deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.uint32Value
  }
}
