// 刘海岛听刘海和鼠标（第五轮体检 H1 从 Island.swift 拆出）：启动时建窗口、屏幕变了重算刘海，点刘海 / 停在刘海上鼓起、停一下自动展开，鼠标在形状上才接事件。
// 岛的家（2026-12-08，设置 › 刘海岛「显示在」，拍板页 https://claude.ai/artifact/EnChJxeo1yP6LLoGKeuwgR「全部按推荐」）：耳朵挂在哪块屏、
// 点 / 停 / 下滑认哪一块。「有刘海的屏」是原来的样子；「主显示器」在它没有硬件刘海时在菜单栏正中画一个（和菜单栏一样高、180 宽，
// 空闲时不画），那块屏全屏、菜单栏藏着、是系统灵动岛时没有家，活动照旧进菜单栏那一项。提示照旧跟着指针走。
// 「所有显示器」（2026-12-30）：每块屏都算家（homes），岛在指针那块、别的屏上是副本（Island+Echo.swift）。

import AppKit
import OSLog
import SwiftUI

extension Island {
  /// 开始听刘海（AppDelegate 启动后调一次）：指针停在刘海上鼓起一点，点刘海打开 / 收起那一张。监听从此一直装着
  /// （只看位置、不吞事件；鼠标移动和点击都不要授权）
  func start() {
    updateNotches()
    prepareWindow()
    rewatchShelf()
    screenObserver = NotificationCenter.default.addObserver(
      forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.updateNotches() }
    }
    spaceObserver = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.activeSpaceDidChangeNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated {
        self?.verifyOnScreen(again: true)
        self?.verifyEchoes()
      }
    }
  }

  /// 有家的 Mac：启动时先把窗口建好、按家里收着的样子排一遍（不显示）——第一次停到刘海上就有现成的窗口和
  /// 动画的起点，也不用在那一下当场建窗口
  private func prepareWindow() {
    guard !isStaged, window == nil, let home else { return }
    geometry = home.geometry
    drawnNotch = home.drawn
    placedAtHome = true
    let window = makeWindow()
    self.window = window
    window.contentView?.layoutSubtreeIfNeeded()
  }

  /// 屏幕变了（接上 / 拔掉外接屏、合盖、改分辨率）：重算刘海在哪；没有刘海屏就不常驻监听。
  /// 每块屏的几何写进日志（`log show --predicate 'category == "island"'`）：新机型我们没有真机，靠用户发来这几行
  private func updateNotches() {
    for screen in NSScreen.screens {
      let kind =
        Self.hasSystemIsland(screen)
        ? "系统灵动岛" : Self.notchRect(of: screen) == nil ? "胶囊" : "刘海"
      // 日志可记：显示器的型号名
      Log.island.info(
        "\(screen.localizedName)：\(kind)，frame \(screen.frame.debugDescription)，菜单栏 \(Double(screen.frame.maxY - screen.visibleFrame.maxY))，安全区顶 \(Double(screen.safeAreaInsets.top))，辅助区 \((screen.auxiliaryTopLeftArea ?? .zero).debugDescription) / \((screen.auxiliaryTopRightArea ?? .zero).debugDescription)"
      )
    }
    // 合盖只用外接屏、又打开：耳朵跟着收掉 / 长回来、挪到新的家（主显示器换了、主显示器进出全屏另由 fullScreens 跟）
    rehome()
    if let home {
      // 日志可记：显示器的型号名
      Log.island.info(
        "家：\(home.screen.localizedName)\(home.drawn ? "（画出来的刘海）" : "")"
      )
    }
    if !fullScreenObservers.isEmpty { checkFullScreenSoon() }
    // 屏幕一变，窗口可能就掉出了所有桌面（issue #55，报告人是切过外接屏之后）：没显示着的直接换一扇新的（同启动时，
    // 下一次停到刘海上用新的），显示着的查一下
    if let window, !window.isVisible, !isStaged {
      window.close()
      self.window = nil
      prepareWindow()
    } else {
      verifyOnScreen(again: true)
    }
    verifyEchoes()
    settleAfterScreenChange()
  }

  /// 屏幕变了、稳下来以后再摆一遍（issue #84：外接主屏重连后，挂着耳朵的岛留在外接屏顶上、菜单栏下面，指针碰到刘海才回来）。
  /// 接上 / 拔掉显示器、换主显示器时系统先自己挪一遍岛的窗口：AppKit 把 frame 改成「在那块屏上的相对位置不变」，窗口服务器
  /// 那边却可能另摆一处——2026-12-10 本机 27.0.1 探针（IslandScreensLiveTests）：拔掉外接屏的那一拍 AppKit 记着岛在内建屏的
  /// 刘海上，窗口服务器把它放在外接屏顶上，约 0.5 s 后才自己跟上。推断报告人那边（15.7.4）它没跟上：rehome 算出来的位置和
  /// AppKit 记着的一样（内建屏前后都是 1512 × 982 的话就是这样；本机两种布局下内建屏分辨率不同，每次都真改了高度，所以复现
  /// 不出），setFrame 不算改动、没有什么再去告诉窗口服务器，就一直错着；指针经过 AppKit 记着的那块刘海时岛鼓起、窗口重摆一次、
  /// 排到最前，才回来（「鼠标一移上去就跳回」）。
  /// 所以最后一次通知之后过 1 秒：再 rehome 一次（中间几次通知时的屏幕参数可能还不是最后的样子），再问窗口服务器岛在哪，
  /// 对不上就真改一次 frame 逼它跟上（resyncWindowServer）；再过 2 秒再问一次（报告人那边窗口服务器什么时候摆错的不知道）
  // ponytail: 只在屏幕变了之后对两回；窗口服务器要是更晚才摆错，照旧等指针碰到刘海。真碰到再加别的时机（问一次约 0.7 ms，
  // 不能每次鼠标移动都问）
  private func settleAfterScreenChange() {
    screenSettle?.cancel()
    screenSettle = Task { [weak self] in
      for (index, delay) in Self.screenSettleDelays.enumerated() {
        try? await Task.sleep(for: delay)
        guard !Task.isCancelled, let self else { return }
        if index == 0 { self.rehome() }
        for island in [self] + self.echoes { await island.resyncWindowServer() }
      }
      if !Task.isCancelled { self?.screenSettle = nil }
    }
  }

  /// 最后一次屏幕变化之后隔多久对一遍（本机窗口服务器自己跟上用了 0.1–0.5 s）
  static let screenSettleDelays: [Duration] = [.seconds(1), .seconds(2)]

  /// 窗口服务器摆的位置和 frame 对不上：先挪 1 pt 再挪回来——两次都是真的改动，都会交给窗口服务器（直接设同一个 frame 不算
  /// 改动）。中间等一拍，免得两次并成一次
  func resyncWindowServer() async {
    guard let window, window.isVisible,
      let server = IslandFullScreen.serverFrame(window.windowNumber),
      let mainTop = NSScreen.screens.first?.frame.maxY,
      IslandFullScreen.displaced(frame: window.frame, server: server, mainTop: mainTop)
    else { return }
    let frame = window.frame
    // 日志可记：窗口的几何
    Log.island.warning(
      "岛的窗口在窗口服务器那边摆错了，重摆一次：frame \(frame.debugDescription)，窗口服务器 \(server.debugDescription)"
    )
    let nudged = frame.offsetBy(dx: 1, dy: 0)
    window.setFrame(nudged, display: false)
    try? await Task.sleep(for: .milliseconds(50))
    // 这一拍里别处摆过它（换了屏、弹了提示）就听别处的
    guard self.window === window, window.frame == nudged else { return }
    window.setFrame(frame, display: false)
  }

  /// 岛的窗口真的在当前桌面上吗（issue #55）。设了 .canJoinAllSpaces 的窗口，窗口服务器有时会丢掉它「所有桌面」的归属、
  /// 只留在一个桌面上：报告人（15.7.4、台前调度、6 个桌面）切过外接屏之后，窗口服务器里岛的窗口只属于一个 Space，
  /// orderFrontRegardless 只是在那个桌面里拿到前面，别的桌面上停在刘海上、点刘海都没反应。GitHub 上别的项目记过同样的事
  /// （有一家说退出全屏空间的那一刻窗口正被排下去就会这样），起因没有公开的说法；重设 collectionBehavior、排下去再排上来
  /// 都救不回来，只有换一扇新窗口能救（别家实测）。岛的窗口整个进程只建一次、每次收起都排下去，坏了就一直坏到重启——
  /// issue #51「边框亮着、刘海上的提醒卡没出来」也是它：边框是到点新建的窗口，每个桌面上都在。
  /// 所以排上去之后（showWindow）、换了桌面、屏幕变了时过 0.3 s 问一次窗口服务器，不在就再等 0.3 s 问一次（排上去那一拍
  /// 可能还没交给它、换桌面的动画可能还没走完），还不在就换一扇新的（rebuildWindow）。
  /// again：换桌面、屏幕变了——正在查的那一次作废、从头查（不然查的是换之前的样子）；showWindow 来的正在查就不重来
  /// （内容一换就调一次，进度条这类连着换的会让它一直查不完）
  func verifyOnScreen(again: Bool = false) {
    if again {
      spaceCheck?.cancel()
      spaceCheck = nil
    }
    guard spaceCheck == nil, !isStaged, let watched = window, watched.isVisible else { return }
    spaceCheck = Task { [weak self] in
      let lost = await Self.stillLost(watched)
      guard !Task.isCancelled, let self else { return }
      self.spaceCheck = nil
      if lost, self.window === watched { self.rebuildWindow() }
    }
  }

  /// 查一次的间隔
  static let spaceCheckDelay = Duration.milliseconds(300)
  /// 换过一次窗口之后多久内不再换（换了还不在：调度中心开着这类窗口服务器本来就不给看的时候，不来回换）
  static let rebuildGap = Duration.seconds(10)

  /// 隔 spaceCheckDelay 问两次，两次都说掉出了当前桌面才算
  static func stillLost(_ window: NSWindow) async -> Bool {
    for _ in 0..<2 {
      try? await Task.sleep(for: spaceCheckDelay)
      guard !Task.isCancelled,
        IslandFullScreen.lostSpace(
          visible: window.isVisible, onScreen: IslandFullScreen.isOnScreen(window.windowNumber),
          hasScreens: !NSScreen.screens.isEmpty)
      else { return false }
    }
    return true
  }

  /// 换一扇新窗口顶上（issue #55）：新窗口排上去时窗口服务器重新把它放进所有桌面。旧的排下去关掉，内容、接不接鼠标照旧
  /// （新窗口的内容直接画成现在的样子，没有长出来的动画）。键盘在它上面时（快捷键叫出的那一张、交给按钮的键盘）不换，
  /// 收起后下一次显示再查
  // ponytail: 只能事后救（掉出去的那一次最多晚 0.6 s 出现）；要从根上避开得改成收起时不排下去（透明度 0 留在屏上），
  // 那要重新量窗口常驻的内存、点穿和截图里会不会带上，等这个救法不够再说
  private func rebuildWindow() {
    guard let old = window, !holdsKeyboard else { return }
    let now = ContinuousClock.now
    if let rebuiltAt, now - rebuiltAt < Self.rebuildGap {
      Log.island.error("岛的窗口换过一扇还是不在当前桌面上")
      return
    }
    rebuiltAt = now
    Log.island.warning("岛的窗口不在当前桌面上，换一扇新的")
    let ignoresMouse = old.ignoresMouseEvents
    let screen = old.screen
    old.orderOut(nil)
    old.close()
    window = nil
    showWindow(on: screen)
    window?.ignoresMouseEvents = ignoresMouse
    syncBackdrop()
  }

  /// 重算家在哪（屏幕变了、「显示在」变了、插件添加 / 移除、主显示器进出全屏）：点 / 停认的那几块、耳朵挂哪、菜单栏那一项
  func rehome() {
    guard !isStaged else { return }
    let display = hasExtras ? self.display : .notched
    homes = Self.findHomes(
      display: display, fullScreens: display == .notched ? [] : fullScreens)
    home = Self.pickHome(
      homes.map(\.screen.frame), current: (isOpen ? window?.screen : home?.screen)?.frame,
      pointer: NSEvent.mouseLocation, stays: isOpen
    ).map { homes[$0] }
    // 「有刘海的屏」认每块硬件刘海（原来的样子）；「主显示器」只认家那一块（内建屏的真刘海这时不认点和停，拍板 C4）；
    // 「所有显示器」每块屏的都认
    notchRects =
      display == .notched
      ? NSScreen.screens.compactMap(Self.notchRect(of:))
      : homes.compactMap { Self.zone($0.geometry, on: $0.screen.frame) }
    // 指针正停在旧家上鼓着（主显示器进了全屏、家换了块屏）：先收回去——不然监听一卸，鼓起的那块就一直挂在全屏画面上、
    // 吃掉那一片点击，排着的「停一下自动展开」到点还会把卡片开出来（评审 1）
    if isPeeking, home.map({ !isPlaced(at: $0) }) ?? true { peek(false) }
    rewatchNotch()
    refreshWings()
    refreshIdleNotch()
    // 耳朵露着、没展开（放歌、录制、保持唤醒挂一整天的那种）：按现在的家重摆一次——改了「更多空间」这类缩放、接上
    // 外接屏让内建屏的坐标变了，刘海的位置和宽高都可能变，窗口不挪的话耳朵就不对着真刘海（第五轮体检 E12）；家换了
    // 一块屏（「显示在」改了、主显示器换了）也是这里挪过去。展开着的只有挂着的提醒跟屏走（issue #51）：
    // 系统可能已经挪了窗口，window.screen 已是目标屏，仍要按这块屏重排。其余提示和卡片等收起时 dismiss 挪回家。
    if isShowingPinned {
      followPointer(recheck: true)
    } else if isShowingWings || isShowingIdleNotch, !isOpen, let window, let home {
      place(window, on: home.screen)
    } else if placedAtHome, home.map({ !isPlaced(at: $0) }) ?? true {
      // 展开着的时候家换了（合盖、换了主显示器、改了缩放）：窗口还摆在旧家上，标成「不在家」，收起时 dismiss 挪回新家；
      // 不标的话 dismiss 以为在家，耳朵按旧几何长在旧屏上（评审 2）
      placedAtHome = false
    }
    syncEchoes()
  }

  /// 窗口现在就照这个家摆着（同一块屏、同样的几何）
  private func isPlaced(at home: Home) -> Bool {
    placedAtHome && window?.screen?.frame == home.screen.frame && geometry == home.geometry
      && drawnNotch == home.drawn
  }

  /// 刘海岛显示在哪块屏（设置 › 刘海岛「显示在」）
  enum Display: String, CaseIterable {
    /// 有硬件刘海的屏（原来的样子；没有刘海屏的 Mac 上耳朵进菜单栏那一项）
    case notched
    /// 主显示器（系统设置 › 显示器里「用作主显示器」的那块、有菜单栏的那块）；没有刘海时画一个
    case main
    /// 每块显示器（2026-12-30）：没有刘海的画一个，岛跟着指针在哪块屏就在哪块屏展开
    case all

    var titleResource: LocalizedStringResource {
      switch self {
      case .notched: "有刘海的屏"
      case .main: "主显示器"
      case .all: "所有显示器"
      }
    }

    /// 偏好里现在的（设置页、插件介绍的说法用；岛自己由 AppDelegate 给）
    static var current: Display {
      UserDefaults.standard.string(forKey: Prefs.islandDisplay).flatMap(Display.init) ?? .notched
    }
  }

  /// 家：哪块屏、照什么样子摆（画出来的刘海也是 .notch，宽高是我们定的）
  struct Home {
    let screen: NSScreen
    let geometry: Geometry
    let drawn: Bool

    /// 还是同一块屏、同样的位置和几何（NSScreen 每次屏幕变化可能换一个对象，比 frame）
    func matches(_ other: Home) -> Bool {
      screen.frame == other.screen.frame && geometry == other.geometry && drawn == other.drawn
    }
  }

  /// 挑家时一块屏要看的几样（纯数据，单测摆）
  struct ScreenSpec: Equatable {
    var frame: CGRect
    /// 硬件给的样子（geometry(of:)：系统灵动岛的屏也是胶囊）
    var geometry: Geometry
    var systemIsland = false
  }

  /// 挑出来的家：第几块屏、照什么样子摆、是不是画出来的
  struct Spot: Equatable {
    var index: Int
    var geometry: Geometry
    var drawn: Bool
  }

  /// 画出来的刘海多宽（拍板 B2：比 M3 Air 的真刘海窄一点，加两只耳朵约 252）
  static let drawnNotchWidth: CGFloat = 180
  /// 菜单栏至少这么高才画（拍板 C3：菜单栏自动隐藏、「显示器使用不同空间」关着时的副屏，菜单栏那一条是 0）
  static let drawnMinMenuBar: CGFloat = 20

  /// 哪几块屏算家（纯函数）。有刘海的屏：第一块有硬件刘海的。主显示器：screens 的第一块。所有显示器：每一块。
  /// 后两档里一块屏有硬件刘海就用它；是系统灵动岛、菜单栏藏着、前台全屏（拍板 C1–C3）时不算；否则在菜单栏正中画一个和菜单栏一样高的
  static func homes(display: Display, screens: [ScreenSpec], fullScreens: [CGRect]) -> [Spot] {
    if display == .notched {
      return screens.firstIndex { $0.geometry.notchWidth != nil }.map {
        [Spot(index: $0, geometry: screens[$0].geometry, drawn: false)]
      } ?? []
    }
    return screens.prefix(display == .main ? 1 : screens.count).enumerated().compactMap {
      index, screen in
      if screen.geometry.notchWidth != nil {
        return Spot(index: index, geometry: screen.geometry, drawn: false)
      }
      guard !screen.systemIsland, case .capsule(let menuBar) = screen.geometry,
        menuBar >= drawnMinMenuBar, !fullScreens.contains(screen.frame)
      else { return nil }
      return Spot(
        index: index, geometry: .notch(width: drawnNotchWidth, height: menuBar), drawn: true)
    }
  }

  /// 这台 Mac 现在的家（「所有显示器」时好几块，主显示器在最前）
  static func findHomes(display: Display, fullScreens: [CGRect] = []) -> [Home] {
    let screens = NSScreen.screens
    let specs = screens.map {
      ScreenSpec(frame: $0.frame, geometry: geometry(of: $0), systemIsland: hasSystemIsland($0))
    }
    return homes(display: display, screens: specs, fullScreens: fullScreens).map {
      Home(screen: screens[$0.index], geometry: $0.geometry, drawn: $0.drawn)
    }
  }

  /// 照偏好里的「显示在」，这台 Mac 上岛有没有家（能不能点刘海；设置页、插件介绍挑说法用，不管全屏）
  static var hasHome: Bool { !findHomes(display: .current).isEmpty }

  /// 刘海那一块在屏幕上的位置（屏幕坐标）：顶边正中、刘海那么宽那么高；胶囊是 nil
  static func zone(_ geometry: Geometry, on frame: CGRect) -> CGRect? {
    guard case .notch(let width, let height) = geometry else { return nil }
    return CGRect(x: frame.midX - width / 2, y: frame.maxY - height, width: width, height: height)
  }

  /// 有家、插件也添加着才常驻监听（点刘海、停在刘海上、耳朵的悬停要它们）；否则照旧显示时装、收起后卸
  func rewatchNotch() {
    watchesNotch = hasExtras && !notchRects.isEmpty
    if watchesNotch { watchMouse() } else if !isOpen { unwatchMouse() }
  }

  /// 硬件刘海在屏幕上的那一块（屏幕坐标）；没有刘海的屏是 nil
  static func notchRect(of screen: NSScreen) -> CGRect? {
    zone(geometry(of: screen), on: screen.frame)
  }

  /// 某块屏上刘海那一块：家那块屏照家的（画出来的刘海也算——晾衣绳给它让位、停在那里归岛，拍板 C6），别的屏只认硬件刘海
  func notchZone(on screen: NSScreen) -> CGRect? {
    if let home = homes.first(where: { $0.screen.frame == screen.frame }) {
      return Self.zone(home.geometry, on: screen.frame)
    }
    return Self.notchRect(of: screen)
  }

  /// 某块屏上岛占着的那一块（晾衣绳的悬停让给它，2026-12-14）：刘海，加上岛这时真画在这块屏上的样子——挂着活动时
  /// 两边的耳朵、提示、那一张。停在耳朵上是岛的悬停展开，绳子不该跟着下来
  func occupiedZone(on screen: NSScreen) -> CGRect? {
    // 真的岛和「所有显示器」的副本里，这时画在这块屏上的那几份
    ([self] + echoes).reduce(notchZone(on: screen)) { zone, island in
      guard let window = island.window, window.isVisible, window.alphaValue > 0,
        !island.shapeFrame.isEmpty
      else { return zone }
      let shape = island.shapeOnScreen(window)
      guard shape.intersects(screen.frame) else { return zone }
      return zone.map { $0.union(shape) } ?? shape
    }
  }

  /// 指针在不在某块刘海上：只认刘海本身（鼓起那一圈是画出来的样子，不算——离刘海最近的菜单栏项可能就在那一圈里），
  /// 按指针的算法含屏幕最顶那一行、不往上越过顶边（上面摆着的外接屏底边那一条不算）
  static func onNotch(_ point: CGPoint, notches: [CGRect]) -> Bool {
    notches.contains { NSMouseInRect(point, $0, false) }
  }

  /// 听鼠标：别的 App 上的走全局监听，本 App 窗口上的（包括接了鼠标的岛自己）走本地监听。只看位置，不吞事件；
  /// 鼠标移动和点击都不要辅助功能授权。指针不动就不算悬停：岛冒在静止的指针下面时，那一下点击照旧落到后面（B6）
  func watchMouse() {
    guard monitors.isEmpty else { return }
    let events: NSEvent.EventTypeMask = [.mouseMoved, .leftMouseDown]
    let local = NSEvent.addLocalMonitorForEvents(matching: events) { [weak self] event in
      let swallow = MainActor.assumeIsolated { self?.handle(event, local: true) ?? false }
      return swallow ? nil : event
    }
    let global = NSEvent.addGlobalMonitorForEvents(matching: events) { [weak self] event in
      _ = MainActor.assumeIsolated { self?.handle(event, local: false) }
    }
    monitors = [local, global].compactMap { $0 }
  }

  /// 一个鼠标事件；返回本地监听要不要吞掉它：落在岛自己窗口上、已经当成开 / 关那一张处理掉的那一下吞掉（不然它接着发给岛，
  /// 从鼓起点开时窗口刚加高，按旧位置会点中列表里的某一行）
  private func handle(_ event: NSEvent, local: Bool) -> Bool {
    guard event.type == .leftMouseDown else {
      track()
      return false
    }
    // 本 App 别的窗口盖着刘海时（截图遮罩、启动台），点在它们上面不算点刘海；双击只认第一下
    let ownsClick = !local || event.window == nil || event.window === window
    let toggled = click(onNotch: ownsClick, repeated: event.clickCount > 1)
    return toggled && local && event.window === window
  }

  /// 点了一下：点在刘海上 = 没开着东西时打开（openTop：有活动是它的卡片，没有是那一张）、那一张开着时收起、活动的卡片
  /// 开着时轮到下一个（rotate）；别的提示开着时不管（屏幕最顶那一行窗口收不到点击，全局监听收得到）。
  /// 那一张、活动的卡片（播放卡片没有 ×）开着时点在它外面 = 收起。返回这一下处理掉了没有（本地监听据此吞掉它）。
  /// repeated：双击的第二、三下——不算点刘海（不然开了又关、连轮两个）；卡片开着时照样吞掉，别落到卡片上被当成
  /// 点它的打开类按钮（tapped，评审 3）
  private func click(onNotch allowed: Bool, repeated: Bool = false) -> Bool {
    let mouse = NSEvent.mouseLocation
    if allowed, respondsToNotch, !isSuppressed(), Self.onNotch(mouse, notches: notchRects) {
      if repeated {
        if content != nil, cardActivity != nil { return true }
      } else {
        // 「所有显示器」：卡片开在别的屏上时，点这块屏的刘海是点在卡片外面（下面收起），不在那边轮下一个
        let here = window?.screen.map { NSMouseInRect(mouse, $0.frame, false) } ?? true
        switch Self.notchClick(
          hasContent: content != nil, boardOpen: isBoardOpen,
          cardOpen: cardActivity != nil && here)
        {
        case .open:
          presses += 1
          openTop()
          return true
        case .closeBoard:
          presses += 1
          toggleBoard()
          return true
        case .rotate:
          // 刚换过面时不轮（rotate 自己挡），这一下照样吞掉
          presses += 1
          rotate()
          return true
        case .ignore: break
        }
      }
    }
    if isBoardOpen || (content != nil && cardActivity != nil), let window,
      !NSMouseInRect(mouse, shapeOnScreen(window), false)
    {
      dismiss()
    }
    return false
  }

  /// 指针停在刘海上（没有提示、没开那一张）：鼓起一点，窗口这时接住点击；离开就缩回、移走窗口
  /// 鼓起 / 缩回的曲线由 IslandView 定（鼓起 0.2 s easeOut，缩回同收起）
  private func peek(_ on: Bool) {
    guard on != isPeeking, !isStaged else { return }
    if on {
      // 先摆好窗口（新建的先按收着的样子排一遍），再鼓：顺序反了第一次鼓起没有动画
      showWindow()
      window?.ignoresMouseEvents = false
      isPeeking = true
      return
    }
    isPeeking = false
    hoverExpand?.cancel()
    hoverExpand = nil
    window?.ignoresMouseEvents = true
    Task { [weak self] in
      try? await Task.sleep(for: Self.retractTime)
      guard let self, !self.isOpen, !self.isPeeking, !self.isShowingWings, !self.isShowingIdleNotch
      else { return }
      self.window?.orderOut(nil)
    }
  }

  enum NotchClick { case open, closeBoard, rotate, ignore }

  /// 点在刘海上该做什么（纯函数）：那一张开着 = 收起；什么都没开 = 打开；活动的卡片开着 = 轮到下一个；别的提示开着不管
  static func notchClick(hasContent: Bool, boardOpen: Bool, cardOpen: Bool) -> NotchClick {
    if boardOpen { return .closeBoard }
    if !hasContent { return .open }
    return cardOpen ? .rotate : .ignore
  }

  /// 停在耳朵 / 刘海上多久自动展开
  static let hoverExpandDelay = Duration.milliseconds(300)

  /// 指针在鼓起的岛上：排「停一下自动展开」（C1）。只在有活动露着时（没有活动时悬停只鼓起、点了才开那一张）；刘海
  /// 正中和两只耳朵都算（2026-11-14：原来刘海正中不算，点它出的是另一张面）；正在播放的右耳是播放 / 暂停钮，停在它
  /// 上面不展开（不然正要点，卡片先盖上来）。到点时还鼓着、岛上没别的东西、没在框选才展开；展开后当指针在岛上（它就停在那儿，没有鼠标移动来报）：
  /// 不然窗口不接鼠标、卡片照没人看的提示 2 秒就收
  private func armHoverExpand(_ mouse: NSPoint) {
    guard hoverExpands, isPeeking, content == nil, !isBoardOpen, let top = activity, let window,
      Self.hoverExpands(
        pointerX: mouse.x, shape: shapeOnScreen(window), onMedia: top.media != nil,
        slot: slot, notch: respondsToNotch)
    else {
      hoverExpand?.cancel()
      hoverExpand = nil
      return
    }
    guard hoverExpand == nil else { return }
    let delay = hoverDelay
    hoverExpand = Task { [weak self] in
      try? await Task.sleep(for: delay)
      guard let self, !Task.isCancelled else { return }
      self.hoverExpand = nil
      guard self.isPeeking, self.content == nil, !self.isBoardOpen, !self.isSuppressed() else {
        return
      }
      self.expandWing(
        self.window.flatMap {
          self.activity(at: NSEvent.mouseLocation.x, in: self.shapeOnScreen($0))
        })
    }
  }

  /// 指针在这个横坐标上停着算不算要展开（纯函数）：左耳算；右耳算，除非是正在播放（那一截是播放 / 暂停钮）；中间的
  /// 刘海也算，除非设置里关了「点刘海打开」（notch）。耳朵 = 形体两头往里一只耳朵宽（另加鼓起的那一圈 wingPeekGrow；
  /// 左边第二件事另占着一格时再加 slot）
  static func hoverExpands(
    pointerX: CGFloat, shape: CGRect, onMedia: Bool, slot: CGFloat = 0, notch: Bool = true
  ) -> Bool {
    if pointerX > shape.maxX - wing - wingPeekGrow { return !onMedia }
    return pointerX < shape.minX + slot + wing + wingPeekGrow || notch
  }

  func shapeOnScreen(_ window: NSWindow) -> CGRect {
    let frame = window.frame
    return CGRect(
      x: frame.minX + shapeFrame.minX, y: frame.maxY - shapeFrame.maxY,
      width: shapeFrame.width, height: shapeFrame.height)
  }

  func unwatchMouse() {
    monitors.forEach(NSEvent.removeMonitor)
    monitors = []
  }

  // ponytail: 指针停在本 App 不收鼠标移动的窗口（设置窗）上、又正好在岛下面时，本地监听收不到移动，不会展开
  // （离开由 hoverCheck 兜住）；岛在屏幕最顶上，和面板、设置窗叠到的机会很小，真碰到再给那几扇窗口开 acceptsMouseMovedEvents
  func track() {
    // 拖着时不算进出。兜底：松手那一下没送到窗口（拖着时锁屏、切桌面）就照按键的实际状态放开，不然卡片永远不收
    if isDragging, NSEvent.pressedMouseButtons & 1 == 0 { isDragging = false }
    guard !isDragging else { return }
    followHome()
    // 全屏时藏着：不接鼠标（不然看不见的岛会吞掉全屏时滑下来的菜单栏上的点击）
    if hidesNow { return }
    let mouse = NSEvent.mouseLocation
    // 音量 / 亮度的提示上没有能点的东西：不算悬停（不停计时、窗口不接鼠标，底下的菜单栏照常点）
    if isShowingLevel { return }
    if content != nil || isBoardOpen {
      if let window {
        let shape = shapeOnScreen(window)
        let inside = NSMouseInRect(mouse, shape, false)
        if inside, makeWay(for: shape) { return }
        hover(inside)
      }
      // 挂着的提醒跟着指针换屏（issue #51）
      followPointer()
      return
    }
    // 刚收起、还在缩回时不鼓
    guard !isOpen, !isRetracting else { return }
    let onWings =
      isShowingWings && window.map { NSMouseInRect(mouse, shapeOnScreen($0), false) } == true
    peek(
      !isSuppressed() && (onWings || (respondsToNotch && Self.onNotch(mouse, notches: notchRects))))
    armHoverExpand(mouse)
  }
}
