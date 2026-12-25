// 菜单栏收纳在 15–26 上临时挪一个图标（2026-12-13，用户 15.7.3 反馈「放不下的点不开」，拍板「照 Ice」）：刘海屏上展开了也挤到
// 刘海后面、屏幕外的那个图标，从面板点开时先发合成的 ⌘-拖把它挪到菜单栏上放得下的地方（竖线右边、刘海和前台 App 菜单的右边），
// 按开它的菜单，菜单关了再挪回原来的邻居旁边（MenuBarTidy.prepareLegacy / returnLent 管什么时候挪）。只读了 Ice 的源码、照它的思路自己写的。
// - 只在 15–26：那里的图标是各 App 自己的 25 层窗口，按住 ⌘ 拖得动；27 上 ⌘-拖成了调度中心，也用不着（白名单让系统排）。
// - 事件怎么送到（Ice 实测出来的）：按下、抬起都带图标窗口的编号（指针下的窗口、能处理的窗口、私有字段 0x33）和它的进程；按下的
//   位置不要紧（给一个屏幕外的点），抬起的位置决定落在哪（邻居的左沿 / 右沿）。每一个先往那个进程发一个空事件，第一处拦截（只收
//   空事件）看到它就把真事件发到会话层，第二处拦截（只听）在会话层看到这一下再发给那个进程——**全仓库第七处事件拦截**：只为这一下
//   建、收不到就撤（最多 700 ms），挂在主线程的 run loop 上（回调里 assumeIsolated），第一处只收空事件、只吞自己那一个，第二处只听、
//   只认自己发的那一下（mac-overlay-panel §11）。
// - **26 起按下的位置要紧**（2026-12-22 用户 26 上点开一直说放不下；只读了 Thaw 2.x 的源码：26 起它按在落点、指针先挪过去，
//   不成再按在图标自己身上，26 之前才按在屏幕外）：窗口归控制中心，隔着一个进程。两种按法轮着来，单数次按落点、双数次按图标；
//   15 只用屏幕外。
// - 按下、抬起各等它的窗口挪一下（26 上隔着控制中心，50 ms 不够；头一趟最多 250 ms，忙着的 App 答得慢，一趟比一趟多等，最多
//   700 ms；动了就走），松手后等邻居滑完再认落没落对（MenuBarSections.Landing）：26 上让位要滑约半秒，原来 200 ms 就认，放对了也
//   当没成、又拖走，来回五趟最后报「挪不动」（2026-12-22 用户 26.7.4 的录屏逐帧量的）。不成重来，最多 5 次（15 上 3 次）、4 秒，试了三趟它一步
//   都没动过的就停（系统不让挪的，再试只是多藏几秒指针；Thaw #1312、#1313 同样早停；它在 15 上量过，第一趟超时的后面也没成过，#1187）。
//   挪之前等修饰键、鼠标键松开，发事件的时候藏指针、发完放回原处。要辅助功能授权（插件本来就要）。
// - **往屏幕外发的点按，系统夹到屏幕左上角，那里是苹果菜单**（2026-12-25 用户 15 上的录屏：从面板点开、用完收回去时苹果菜单自己开了
//   八次；PR #116 在 15.7 上量的）。第一趟其实已经放回收起的那一段，只是没贴齐邻居，原来当成没挪成，每趟重来之前还 ⌘-点它「叫醒」
//   （Ice 的 wakeUpItem，Ice #642、Icey #122 都是它），点中的就是苹果菜单。所以：已经在要去的那一段就不再拖（isThere）；不叫醒；
//   还报着屏幕左沿的接着等（MenuBarSections.isAtLeftEdge）；指针等最后一个事件过完再放回去。

import AppKit

@MainActor enum MenuBarMover {
  /// 只在找借位源和归还邻居时读屏外。屏上的落点另读，不能拿屏外位置发普通点击。
  static func statusWindows(
    in strip: CGRect, dividers: Set<CGWindowID>, lines: [CGRect] = [],
    includingOffscreen: Bool = false
  ) -> [MenuBarSections.StatusWindow] {
    guard
      let list = CGWindowListCopyWindowInfo(
        includingOffscreen ? .optionAll : .optionOnScreenOnly, kCGNullWindowID)
        as? [[String: Any]]
    else { return [] }
    let level = Int(CGWindowLevelForKey(.statusWindow))
    let displays = displays
    let notches = includingOffscreen ? MenuBarItems.notchesInAXSpace() : []
    return list.compactMap { info -> MenuBarSections.StatusWindow? in
      // 截图、录屏时窗口服务器会临时冒出图标的影子窗口（Thaw #662 记的「System Status Item Clone」）：同一个位置两扇，就认不准了
      guard (info[kCGWindowLayer as String] as? Int) == level,
        info[kCGWindowOwnerName as String] as? String != "Window Server",
        let number = info[kCGWindowNumber as String] as? Int, number > 0,
        let id = CGWindowID(exactly: number),
        let pid = info[kCGWindowOwnerPID as String] as? pid_t,
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat],
        let frame = CGRect(dictionaryRepresentation: bounds as CFDictionary), frame.width > 0
      else { return nil }
      // 系统会把完全推出屏幕的窗口也标成在屏上（屏外 NSPanel 实测）。按实际坐标分开借位源和点击目标。
      let window = MenuBarSections.StatusWindow(
        id: id, pid: pid, frame: frame,
        onScreen: info[kCGWindowIsOnscreen as String] as? Bool == true)
      guard
        let window = window.inMenuBar(
          strip, displays: displays,
          divider: dividers.contains(id) || MenuBarSections.isLine(frame, lines: lines),
          includingOffscreen: includingOffscreen, notches: notches)
      else { return nil }
      if !window.onScreen && WindowServer.place(of: id) != .current { return nil }
      return window
    }
    .sorted { $0.frame.minX < $1.frame.minX }
  }

  /// 按窗口号单查一扇。只回系统标成在屏上的：屏外、刘海后面的查不到（27.3 实测 98 扇不在屏上的一扇都没回），要它们走 statusInfo。
  static func windowInfo(_ id: CGWindowID) -> [String: Any]? {
    guard
      id != kCGNullWindowID,
      let list = CGWindowListCopyWindowInfo([.optionIncludingWindow], id)
        as? [[String: Any]],
      let info = list.first, info[kCGWindowNumber as String] as? CGWindowID == id
    else { return nil }
    return info
  }

  /// macOS 15 在刘海处和屏外可能不返回分隔线。只为移动菜单栏窗口补查，
  /// 不把屏外窗口当成可点击的目标。Core Graphics 需要原始窗口号，不能装箱成 NSNumber。
  private static func statusInfo(_ id: CGWindowID) -> [String: Any]? {
    guard id != kCGNullWindowID else { return nil }
    if let info = windowInfo(id) { return info }
    var number = UnsafeRawPointer(bitPattern: UInt(id))
    guard let ids = CFArrayCreate(nil, &number, 1, nil),
      let list = CGWindowListCreateDescriptionFromArray(ids) as? [[String: Any]],
      let info = list.first, info[kCGWindowNumber as String] as? CGWindowID == id,
      info[kCGWindowLayer as String] as? Int == Int(CGWindowLevelForKey(.statusWindow)),
      WindowServer.place(of: id) == .current
    else { return nil }
    return info
  }

  /// 一扇窗口此刻的框（全局坐标）；不在了 nil
  static func frame(of id: CGWindowID) -> CGRect? {
    guard let bounds = statusInfo(id)?[kCGWindowBounds as String] as? [String: CGFloat]
    else { return nil }
    return CGRect(dictionaryRepresentation: bounds as CFDictionary)
  }

  private static var inputReleased: Bool {
    NSEvent.modifierFlags.intersection([.command, .option, .control, .shift]).isEmpty
      && NSEvent.pressedMouseButtons == 0
  }

  /// 等待修饰键期间窗口可能已经消失或换了主人。
  private static func current(_ window: MenuBarSections.StatusWindow) -> CGRect? {
    guard
      let info = statusInfo(window.id),
      info[kCGWindowOwnerPID as String] as? pid_t == window.pid,
      info[kCGWindowLayer as String] as? Int == Int(CGWindowLevelForKey(.statusWindow)),
      let bounds = info[kCGWindowBounds as String] as? [String: CGFloat],
      let rect = CGRect(dictionaryRepresentation: bounds as CFDictionary),
      abs(rect.midY - window.frame.midY) <= 4
    else { return nil }
    return rect
  }

  /// 把 item 挪到 neighbor 的左边 / 右边；挪成了 true（落在了那一边）。isThere：没贴着邻居、但已经在要去的那一段了，不用再拖
  /// （结果还是 false，由调用方认）
  static func move(
    _ item: MenuBarSections.StatusWindow, to side: MenuBarSections.Side,
    of neighbor: MenuBarSections.StatusWindow, isThere: () -> Bool = { false }
  ) async -> Bool {
    // 用户还按着修饰键、鼠标键时不动（会混进这一拖），最多等 3 秒：可能正在设置里拖下一格
    for _ in 0..<60 {
      if inputReleased { break }
      try? await Task.sleep(for: .milliseconds(50))
    }
    let deadline = ContinuousClock.now + .seconds(4)
    let start = frame(of: item.id)
    for attempt in 0..<tries where attempt == 0 || ContinuousClock.now < deadline {
      guard inputReleased, !Task.isCancelled, current(item) != nil else { return false }
      let sent = await hidingPointer {
        guard inputReleased, !Task.isCancelled, let current = current(neighbor) else {
          return false
        }
        let target = MenuBarSections.StatusWindow(
          id: neighbor.id, pid: neighbor.pid, frame: current)
        await moveOnce(
          item, to: side, of: target, pressing: pressing(attempt, item.id),
          patience: .milliseconds(min(250 + 150 * attempt, 700)))
        return true
      }
      guard sent else { return false }
      // 不管看没看到它动都认一次落点：已经放对了的再拖一次反而拖走
      if await landed(item, side, of: neighbor) { return true }
      if isThere()
        || MenuBarSections.refuses(attempt: attempt, start: start, now: frame(of: item.id))
      {
        return false
      }
    }
    return false
  }

  /// 最多拖几趟：15 只有一种按法，头一趟没成的后面也少有成的（Thaw #1187 量过），多拖只是多占几次指针
  private static var tries: Int {
    if #available(macOS 26, *) { 5 } else { 3 }
  }

  /// 每块屏的框，左上角为原点（窗口列表的坐标）
  private static var displays: [CGRect] {
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    return NSScreen.screens.map { MenuBarSections.topLeft($0.frame, top: top) }
  }

  /// 报的是指针被夹住的那一点（MenuBarSections.isAtLeftEdge）
  static func isAtLeftEdge(_ frame: CGRect?) -> Bool {
    frame.map { MenuBarSections.isAtLeftEdge($0, screens: displays) } ?? false
  }

  /// 藏着指针发事件，发完马上放回原处、露出来：看落点还要等到一秒，那时候用户可能已经在动鼠标了，再放回去就是抢
  private static func hidingPointer(_ post: () async -> Bool) async -> Bool {
    let pointer = CGEvent(source: nil)?.location
    CGDisplayHideCursor(CGMainDisplayID())
    defer {
      if let pointer { MenuBarItems.warp(to: pointer) }
      CGDisplayShowCursor(CGMainDisplayID())
    }
    let sent = await post()
    // 事件是排着队送的：指针先放回去的话，最后一个到了又把它带走，留在屏幕边上。另起一个 Task：挪到一半被取消了也要等
    await Task { try? await Task.sleep(for: .milliseconds(20)) }.value
    return sent
  }

  private static func landed(
    _ item: MenuBarSections.StatusWindow, _ side: MenuBarSections.Side,
    of neighbor: MenuBarSections.StatusWindow
  ) async -> Bool {
    var landing = MenuBarSections.Landing(screens: displays)
    // 最多约 1 秒；还报着屏幕左沿的多等 1 秒（指针早放回去了，等着不碍事）
    for read in 0..<100 {
      let now = frame(of: item.id)
      if let result = landing.read(now, side, of: frame(of: neighbor.id)) { return result }
      if read >= 50, !isAtLeftEdge(now) { return false }
      try? await Task.sleep(for: .milliseconds(20))
    }
    return false
  }

  /// 落点让开邻居的边（MenuBarSections.dropX）：只在 26 起；15 上正好按边一直是对的
  private static var inset: CGFloat {
    if #available(macOS 26, *) { 1 } else { 0 }
  }

  /// 按下的位置（文件头「26 起按下的位置要紧」）：屏幕外、落点、图标自己身上
  private enum Press { case offscreen, target, item }

  private static func pressing(_ attempt: Int, _ item: CGWindowID) -> Press {
    guard #available(macOS 26, *) else { return .offscreen }
    // 它报着屏幕左沿的时候按在它身上，按的是苹果菜单
    return attempt.isMultiple(of: 2) || isAtLeftEdge(frame(of: item)) ? .target : .item
  }

  private static func isOnScreen(_ point: CGPoint) -> Bool {
    var displays: UInt32 = 0
    return CGGetDisplaysWithPoint(point, 0, nil, &displays) == .success && displays > 0
  }

  /// 按下（带 ⌘）、抬起在落点，各等它的窗口挪一下（最多 patience）
  private static func moveOnce(
    _ item: MenuBarSections.StatusWindow, to side: MenuBarSections.Side,
    of neighbor: MenuBarSections.StatusWindow, pressing: Press, patience: Duration
  ) async {
    guard let source = CGEventSource(stateID: .hidSystemState), let start = frame(of: item.id)
    else { return }
    permitRealInput()
    func edge(_ frame: CGRect) -> CGPoint {
      CGPoint(x: MenuBarSections.dropX(side, of: frame, inset: inset), y: frame.midY)
    }
    let target = edge(neighbor.frame)
    let press =
      switch pressing {
      // 系统把真指针夹到屏幕边上：落在右边中间，别落在右下角碰到触发角（Thaw #1348、#1938）
      case .offscreen: CGPoint(x: 20_000, y: CGDisplayBounds(CGMainDisplayID()).midY)
      case .target: target
      case .item: CGPoint(x: start.midX, y: start.midY)
      }
    // 按在屏幕外时不挪指针：系统会把它夹到苹果菜单下面
    if isOnScreen(press) {
      MenuBarItems.warp(to: press)
      try? await Task.sleep(for: .milliseconds(20))
    }
    guard
      let down = event(
        .leftMouseDown, at: press, window: item.id, pid: item.pid, command: true, source: source)
    else { return }
    // 按下以后邻居可能让了位，抬起按它这时候的边。26 上落点在屏幕外（挪回收着的那一段）时照按下之前算好的：按住的那一会儿
    // 那边读到的位置整段偏开上千点，照它抬起会落到别处、挪不回去（Thaw #1074 的记录）
    let planned = pressing != .offscreen && !isOnScreen(target)
    // 按在它自己身上时它不会先动，等够了照样往下走
    if await deliver(down, to: item.pid, within: patience),
      await moved(item.id, from: start, within: pressing == .item ? .milliseconds(250) : patience)
        || pressing == .item, let lifted = frame(of: item.id),
      let up = event(
        .leftMouseUp, at: planned ? target : edge(frame(of: neighbor.id) ?? neighbor.frame),
        window: pressing == .item ? item.id : neighbor.id, pid: item.pid, command: false,
        source: source),
      await deliver(up, to: item.pid, within: patience),
      await moved(item.id, from: lifted, within: patience)
    {
      return
    }
    // 没成：回它原来那儿抬起，别让一次拖挂着。它的窗口这会儿没了也照样抬：不抬的话，用户下一次点会变成这次拖的结尾。抬在它右沿
    // 外面一点：还拖着的话正好放回原处，没拖起来的也不算点了它（点了弹窗就开出来）。按住时它自己报的位置不准，用按下之前的
    event(
      .leftMouseUp, at: CGPoint(x: start.maxX + 1, y: start.midY), window: item.id, pid: item.pid,
      command: false, source: source)?.post(tap: .cgSessionEventTap)
  }

  /// 拖着时它浮到哪一层记一笔（帘子要比它高，MenuBarCurtain；本机 27 上量不了）
  private static func noteLayer(_ id: CGWindowID) {
    let layer = windowInfo(id)?[kCGWindowLayer as String] as? Int
    if let layer, layer != Int(CGWindowLevelForKey(.statusWindow)) {
      Log.menuBarTidy.info("拖着的图标在第 \(layer) 层")
    }
  }

  /// 等那扇窗口的框变一下；读不到框的（窗口一时不在）当它动了
  private static func moved(_ id: CGWindowID, from start: CGRect, within patience: Duration) async
    -> Bool
  {
    let deadline = ContinuousClock.now + patience
    while ContinuousClock.now < deadline {
      guard let now = frame(of: id) else { return true }
      if now != start {
        noteLayer(id)
        return true
      }
      try? await Task.sleep(for: .milliseconds(5))
    }
    return false
  }

  /// 合成的事件之后别压着用户真的键盘鼠标（同 Ice）
  private static func permitRealInput() {
    guard let session = CGEventSource(stateID: .combinedSessionState) else { return }
    for state in [
      CGEventSuppressionState.eventSuppressionStateRemoteMouseDrag,
      .eventSuppressionStateSuppressionInterval,
    ] {
      session.setLocalEventsFilterDuringSuppressionState(
        [.permitLocalMouseEvents, .permitLocalKeyboardEvents, .permitSystemDefinedEvents],
        state: state)
    }
    session.localEventsSuppressionInterval = 0
  }

  /// 一个送给某个图标窗口的鼠标事件：带它的窗口编号（三个字段）、进程、一个认得出自己的记号
  private static func event(
    _ type: CGEventType, at point: CGPoint, window: CGWindowID, pid: pid_t, command: Bool,
    source: CGEventSource
  ) -> CGEvent? {
    guard
      let event = CGEvent(
        mouseEventSource: source, mouseType: type, mouseCursorPosition: point, mouseButton: .left),
      let windowField = CGEventField(rawValue: 0x33)
    else { return nil }
    source.userData = MenuBarItems.eventMark
    event.flags = command ? .maskCommand : []
    event.setIntegerValueField(.eventTargetUnixProcessID, value: Int64(pid))
    event.setIntegerValueField(.eventSourceUserData, value: MenuBarItems.eventMark)
    for field in [
      CGEventField.mouseEventWindowUnderMousePointer,
      .mouseEventWindowUnderMousePointerThatCanHandleThisEvent, windowField,
    ] {
      event.setIntegerValueField(field, value: Int64(window))
    }
    return event
  }

  /// 把一个事件送到那个 App（见文件头）：送到了 true，patience 里没看到 false
  private static func deliver(_ event: CGEvent, to pid: pid_t, within patience: Duration) async
    -> Bool
  {
    let relay = Relay(event: event, pid: pid, patience: patience)
    let delivered = await withCheckedContinuation { relay.start($0) }
    // 两处拦截拿的是不持有的引用：送完之前它得一直在
    withExtendedLifetime(relay) {}
    return delivered
  }
}

/// 认事件用的几个字段（记号和两个窗口字段）：拦截的回调里先读成值再交给主线程（CGEvent 不能跨过去）
nonisolated private struct EventStamp: Equatable, Sendable {
  let values: [Int64]

  init(_ event: CGEvent) {
    values = [
      CGEventField.eventSourceUserData, .mouseEventWindowUnderMousePointer,
      .mouseEventWindowUnderMousePointerThatCanHandleThisEvent,
    ].map(event.getIntegerValueField)
  }
}

/// 送一个事件的那一趟：两处只为这一下建的拦截，挂在主线程的 run loop 上，送到或 patience 一到就撤
@MainActor private final class Relay {
  let event: CGEvent
  let pid: pid_t
  private let patience: Duration
  private let stamp: EventStamp
  /// 先发给那个进程的空事件的记号
  let mark = Int64.random(in: 1...Int64.max)
  private var first: (port: CFMachPort, source: CFRunLoopSource)?
  private var second: (port: CFMachPort, source: CFRunLoopSource)?
  private var continuation: CheckedContinuation<Bool, Never>?
  private var timeout: Task<Void, Never>?

  init(event: CGEvent, pid: pid_t, patience: Duration) {
    self.event = event
    self.pid = pid
    self.patience = patience
    stamp = EventStamp(event)
  }

  func start(_ continuation: CheckedContinuation<Bool, Never>) {
    self.continuation = continuation
    let info = Unmanaged.passUnretained(self).toOpaque()
    guard let null = CGEvent(source: nil),
      let firstPort = CGEvent.tapCreateForPid(
        pid: pid, place: .tailAppendEventTap, options: .defaultTap,
        eventsOfInterest: CGEventMask(1) << CGEventType.null.rawValue, callback: relayFirst,
        userInfo: info),
      let secondPort = CGEvent.tapCreate(
        tap: .cgSessionEventTap, place: .tailAppendEventTap, options: .listenOnly,
        eventsOfInterest: CGEventMask(1) << event.type.rawValue, callback: relaySecond,
        userInfo: info)
    else { return finish(false) }
    null.setIntegerValueField(.eventSourceUserData, value: mark)
    first = (firstPort, CFMachPortCreateRunLoopSource(nil, firstPort, 0))
    second = (secondPort, CFMachPortCreateRunLoopSource(nil, secondPort, 0))
    for tap in [first, second].compactMap(\.self) {
      CFRunLoopAddSource(CFRunLoopGetMain(), tap.source, .commonModes)
      CGEvent.tapEnable(tap: tap.port, enable: true)
    }
    timeout = Task { [weak self, patience] in
      try? await Task.sleep(for: patience)
      self?.finish(false)
    }
    null.postToPid(pid)
  }

  /// 第一处（那个进程门口，只收空事件）：看到自己的空事件就把真事件发到会话层，空事件吞掉。交回吞不吞
  func passFirst(_ type: CGEventType, mark seen: Int64) -> Bool {
    if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
      if let port = first?.port { CGEvent.tapEnable(tap: port, enable: true) }
      return false
    }
    guard seen == mark else { return false }
    if let port = first?.port { CGEvent.tapEnable(tap: port, enable: false) }
    event.post(tap: .cgSessionEventTap)
    return true
  }

  /// 第二处（会话层，只听）：看到自己发的那一下，再发给那个进程，算送到
  fileprivate func passSecond(_ type: CGEventType, _ seen: EventStamp) {
    if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
      if let port = second?.port { CGEvent.tapEnable(tap: port, enable: true) }
      return
    }
    guard continuation != nil, seen == stamp else { return }
    event.postToPid(pid)
    finish(true)
  }

  private func finish(_ delivered: Bool) {
    timeout?.cancel()
    for tap in [first, second].compactMap(\.self) {
      CGEvent.tapEnable(tap: tap.port, enable: false)
      CFRunLoopRemoveSource(CFRunLoopGetMain(), tap.source, .commonModes)
      CFMachPortInvalidate(tap.port)
    }
    first = nil
    second = nil
    continuation?.resume(returning: delivered)
    continuation = nil
  }
}

/// 第一处拦截的 C 回调：挂在主线程的 run loop 上，所以就在主线程（userInfo 是不持有的 Relay，送完就撤）
nonisolated private func relayFirst(
  _ proxy: CGEventTapProxy, _ type: CGEventType, _ event: CGEvent,
  _ info: UnsafeMutableRawPointer?
) -> Unmanaged<CGEvent>? {
  guard let info else { return Unmanaged.passUnretained(event) }
  let relay = Unmanaged<Relay>.fromOpaque(info).takeUnretainedValue()
  let mark = event.getIntegerValueField(.eventSourceUserData)
  let swallow = MainActor.assumeIsolated { relay.passFirst(type, mark: mark) }
  return swallow ? nil : Unmanaged.passUnretained(event)
}

/// 第二处拦截的 C 回调（只听）
nonisolated private func relaySecond(
  _ proxy: CGEventTapProxy, _ type: CGEventType, _ event: CGEvent,
  _ info: UnsafeMutableRawPointer?
) -> Unmanaged<CGEvent>? {
  guard let info else { return Unmanaged.passUnretained(event) }
  let relay = Unmanaged<Relay>.fromOpaque(info).takeUnretainedValue()
  let stamp = EventStamp(event)
  MainActor.assumeIsolated { relay.passSecond(type, stamp) }
  return Unmanaged.passUnretained(event)
}
