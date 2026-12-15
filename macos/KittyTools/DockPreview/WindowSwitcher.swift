// 窗口切换器（程序坞预览这一族，2026-12-14 用户「像 AltTab 那样直接看到所有窗口的预览」；拍板页
// https://claude.ai/artifact/YEzdTa8RzyWqXvjLyveC7o「B」全部按推荐，PLAN §10「程序坞预览」窗口切换器）。对标 AltTab（GPL：只借做法，一行代码都不拷）。
// 按快捷键（默认 ⌥Tab；⌥` 只列前台 App 的）在鼠标所在屏正中弹一块面板：所有 App 的普通窗口——连别的桌面、最小化、隐藏的——
// 一次摆成缩略图（同程序坞预览的卡片和排法），按最近用过排，选中第二张（上一扇）；按住修饰键连按 Tab 往后挑（⇧Tab 往前、
// 方向键也行），松开就切过去；Esc 取消；W 关掉选中的那扇、M 最小化。按一下马上松开（列完窗口时修饰键已经放了）= 直接切到
// 上一扇，不弹面板。没有要松开的键的（触控板手势、鼠标键打开的，快捷键是连按两下修饰键的）一直开着，↩ 或点一张切过去。
// 开着时按了本 App 别的功能键，它先收起（AppDelegate.run）。
// 面板是 OverlayPanel 实例（不激活本 App、当 key 收按键、点外面收起）；按键用本地监听（keyDown、flagsChanged），修饰键松开另挂
// 全局监听（面板当上 key 之前、或者 W 关窗口时别的 App 弹出表单抢走键盘，那一下变化发给了别的 App）；不建拦截。
// 选中开头是第二张；鼠标真挪过才认悬停（面板出在鼠标所在屏正中，鼠标多半就停在某张上，一出来就把选中顶掉了）。
// 列窗口复用 DockWindows（全表只读一次，各 App 的辅助功能在主线程读）、缩略图复用 WindowShots（先摆上次截的，再一扇扇重截）、
// 切过去、关、最小化复用 DockWindows。本 App 自己的窗口不列（在主线程读自己的辅助功能会卡到超时）。
// ponytail: 每次打开在主线程把所有 App 的窗口列一遍（量的数在 PLAN §10）；读辅助功能卡住的 App（一次超过 slowRead）
// slowFor 之内不列。要更快就像 AltTab 那样常驻听各 App 的窗口变化、打开时直接拿。

import AppKit
import Carbon.HIToolbox
import SwiftUI

@MainActor final class WindowSwitcher {
  enum Scope: Equatable {
    /// 所有 App 的窗口
    case all
    /// 只列前台 App 的（⌥`）
    case frontApp
  }

  /// 别的功能占着屏幕时不弹（AppDelegate 给：同程序坞预览）
  var isSuppressed: () -> Bool = { false }
  /// 收起了（AppDelegate 拿它排空闲回收）
  var onHide: () -> Void = {}
  /// 没有辅助功能授权（列不出窗口）：AppDelegate 在岛上说、带去授权
  var onNeedsAccess: () -> Void = {}

  let model = WindowSwitcherModel()
  private let lister = DockWindows()
  /// 一次可能几十扇：比程序坞预览的缓存大一些（缩略图最大 520 × 280 像素，40 张最坏约 23 MB），空闲回收时清。
  /// ponytail: 先进先出，一屏排得下的超过 40 张时选中那张可能先被挤掉、再截一遍；常这样再换成按用过的先后
  private let shots = WindowShots(capacity: 40)
  private var panel: OverlayPanel?
  private var monitors: [Any] = []
  /// 这一次是按哪个快捷键打开的：它自己的键也往后挑（改过快捷键的照样能加 ⇧ 往回），它自己带 ⇧ 时 ⇧ 不算往回
  private var opener: HotKey?
  /// 上一次切过去的时刻（开机以来的秒数）：列窗口那几十毫秒里排着的热键事件，按下得比它早的不算
  private var lastCommit: TimeInterval = 0
  /// 面板出来时鼠标在哪：挪过了才认悬停
  private var shownMouse: NSPoint?
  /// 几路截缩略图（captureLanes 路同时截）
  private var capturing: [Task<Void, Never>] = []
  /// 第一屏还没截到的：面板出来前等它们（最多 waitForShots）
  private var waitingShots: Set<CGWindowID> = []
  /// 等缩略图的那一下（面板还没出来）：这时也算开着——再按快捷键照样往后挑、松开修饰键照样切
  private var pending: Task<Void, Never>?
  private var activation: NSObjectProtocol?
  /// 这一次列出来的 App（切过去、关窗口要用）
  private var apps: [pid_t: NSRunningApplication] = [:]
  /// 要一直按着的修饰键：松开就切过去。空 = 一直开着（手势、鼠标键打开的，或者快捷键是连按两下修饰键）
  private var holding: NSEvent.ModifierFlags = []
  private var scope = Scope.all
  /// App 最近被激活的先后（最近的在前）：不在屏上的窗口（别的桌面、最小化、隐藏的）按它排
  private var recent: [pid_t] = []
  /// 读辅助功能慢的 App → 到这一刻之前不列
  private var slow: [pid_t: TimeInterval] = [:]
  static let slowRead: TimeInterval = 0.25
  static let slowFor: TimeInterval = 30

  var isOpen: Bool { pending != nil || panel?.isVisible == true }
  /// 面板出来前最多等缩略图多久、同时截几路（2026-12-15 用户报打开时一道白光从左扫到右：原来先出面板、缩略图一张张淡入，
  /// 闲两分钟缓存清掉后每次都这样。现在第一屏多半在面板出来前就到齐，晚到的直接换上、不淡入）
  static let waitForShots: Duration = .milliseconds(80)
  static let captureLanes = 3

  init() {
    model.onOpen = { [unowned self] in
      select($0)
      commit()
    }
    model.onHover = { [unowned self] index in
      guard isOpen, let shownMouse, NSEvent.mouseLocation != shownMouse else { return }
      select(index, motion: .snap)
    }
    model.onClose = { [unowned self] in close($0) }
    model.onMinimize = { [unowned self] in minimize($0) }
    model.onGrant = { [unowned self] in
      Permissions.grant(.screenRecording)
      panel?.dismiss()
    }
  }

  /// 起：开始记 App 被激活的先后（功能打开时）
  func start() {
    guard activation == nil else { return }
    WindowServer.prepare()
    if let front = NSWorkspace.shared.frontmostApplication {
      recent = [front.processIdentifier]
    }
    activation = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
    ) { [weak self] note in
      let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
      guard let pid = app?.processIdentifier else { return }
      MainActor.assumeIsolated { self?.activated(pid) }
    }
  }

  /// 停：关掉功能（收起、缓存和面板都放掉）
  func stop() {
    if let activation { NSWorkspace.shared.notificationCenter.removeObserver(activation) }
    activation = nil
    recent = []
    shut()
    reclaim()
  }

  /// 空闲回收：丢掉缩略图缓存；收着时面板也放掉（下次打开再建）
  func reclaim() {
    shots.clear()
    guard !isOpen else { return }
    model.images = [:]
    model.icons = [:]
    panel = nil
  }

  private func activated(_ pid: pid_t) {
    recent.removeAll { $0 == pid }
    recent.insert(pid, at: 0)
    if recent.count > 64 { recent.removeLast() }
  }

  // MARK: 打开、挑、切

  /// 快捷键（hotKey 是设好的那个组合，pressedAt 是按下的时刻）；手势、鼠标键打开的两样都是 nil：一直开着
  func trigger(_ scope: Scope, hotKey: HotKey?, pressedAt: TimeInterval? = nil) {
    // 列窗口时排着的热键事件（按住连按两下马上松开）：上一下已经切过去了，这一下不再开
    if !isOpen, let pressedAt, pressedAt < lastCommit { return }
    if isOpen {
      if scope == self.scope { return step(isBackward(NSEvent.modifierFlags) ? -1 : 1) }
      // 开着时按另一种范围（⌥Tab 开着时按 ⌥`）：收起，按新范围重新开
      shut()
    }
    guard !isSuppressed() else { return }
    guard Permissions.isAccessibilityTrusted else { return onNeedsAccess() }
    let entries = list(scope)
    guard !entries.isEmpty else { return NSSound.beep() }
    self.scope = scope
    opener = hotKey
    holding = Self.holding(hotKey)
    model.entries = entries
    model.motion = .instant
    model.selected = Self.initialSelection(
      entries, front: NSWorkspace.shared.frontmostApplication?.processIdentifier)
    // 按一下就松开了（列窗口那几十毫秒里）：不弹，直接切到选中的那扇（上一扇）
    if !holding.isEmpty, !Self.isHolding(holding, NSEvent.modifierFlags) { return commit() }
    show()
  }

  private func list(_ scope: Scope) -> [WindowSwitcherModel.Entry] {
    let now = CACurrentMediaTime()
    let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
    let candidates = NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated && $0.processIdentifier != getpid()
        && (scope == .all || $0.processIdentifier == front)
        && (slow[$0.processIdentifier] ?? 0) <= now
    }
    let listing = lister.list(candidates, slowAfter: Self.slowRead)
    for pid in listing.slow { slow[pid] = now + Self.slowFor }
    var found: [pid_t: NSRunningApplication] = [:]
    var entries: [WindowSwitcherModel.Entry] = []
    for (app, windows) in listing.groups where !windows.isEmpty {
      found[app.processIdentifier] = app
      let name = app.localizedName ?? ""
      if model.icons[app.processIdentifier] == nil { model.icons[app.processIdentifier] = app.icon }
      entries += windows.map { .init(window: $0, pid: app.processIdentifier, appName: name) }
    }
    // 列空了不动上一次的（调用方响一声就走）
    if !entries.isEmpty { apps = found }
    return Self.ordered(entries, zOrder: listing.zOrder, recent: recent)
  }

  private func show() {
    let screen = NSScreen.containing(NSEvent.mouseLocation) ?? NSScreen.main
    guard let screen else { return }
    let visible = screen.visibleFrame
    let compact = !Permissions.isScreenRecordingAllowed
    model.showsThumbnails = !compact
    let plan = DockPreviewLayout.plan(
      model.entries.map(\.window.size), edge: .bottom, along: visible.width * Self.widthShare,
      across: visible.height * Self.heightShare, compact: compact)
    model.plan = plan
    // 排不下、没列出来的不能被选中
    if model.selected >= plan.thumbs.count { model.selected = max(plan.thumbs.count - 1, 0) }
    model.images =
      compact ? [:] : model.entries.reduce(into: [:]) { $0[$1.id] = shots.cached($1.id) }
    model.closable = Set(model.entries.filter { lister.canClose($0.window) }.map(\.id))
    // 卡片按下标认：换一批就整个重建（上一次鼠标停过的那个下标不带着悬停的样子）
    model.generation += 1
    shownMouse = NSEvent.mouseLocation
    let panel = self.panel ?? makePanel()
    panel.setContentSize(plan.panel)
    watchKeys()
    capture(screen: screen)
    // 先等第一屏的缩略图（最多 waitForShots），到齐了或到点了再出面板：不然先出一排图标、再一张张换成截图
    pending?.cancel()
    pending = Task { [weak self] in
      let deadline = ContinuousClock.now + Self.waitForShots
      while let self, !Task.isCancelled, !self.waitingShots.isEmpty, ContinuousClock.now < deadline
      {
        try? await Task.sleep(for: .milliseconds(10))
      }
      guard let self, !Task.isCancelled else { return }
      self.reveal()
    }
  }

  /// 出面板（等完缩略图）
  private func reveal() {
    pending = nil
    guard let panel else { return }
    panel.present()
    // 面板当上 key 之前松开的修饰键，那一下变化发给了原来的 App、这里收不到：当上之后再看一眼
    if !holding.isEmpty, !Self.isHolding(holding, NSEvent.modifierFlags) { commit() }
  }

  /// 收起、不切：面板开着就收（onHide → hidden），还在等缩略图就直接收拾
  private func shut() {
    if let pending {
      pending.cancel()
      self.pending = nil
      hidden()
    }
    panel?.hide()
  }

  private func makePanel() -> OverlayPanel {
    let panel = OverlayPanel(
      size: .zero, autoHide: .clickOutside, isPinned: { false },
      content: WindowSwitcherView(model: model))
    panel.onHide = { [unowned self] in hidden() }
    self.panel = panel
    return panel
  }

  /// 面板收了（切过去、Esc、点外面）：摘监听、停截图
  private func hidden() {
    for monitor in monitors { NSEvent.removeMonitor(monitor) }
    monitors = []
    for task in capturing { task.cancel() }
    capturing = []
    waitingShots = []
    holding = []
    shownMouse = nil
    onHide()
  }

  /// 截缩略图：先截选中的那扇，captureLanes 路同时截（每路一扇扇按顺序，WindowShots 的规矩是别一下并发几十个），
  /// 截到的**直接换上、不淡入**——一张张淡入从左往右看着像一道白光扫过去（2026-12-15 用户报）
  private func capture(screen: NSScreen) {
    for task in capturing { task.cancel() }
    capturing = []
    waitingShots = []
    guard model.showsThumbnails else { return }
    let scale = screen.backingScaleFactor
    let shown = Array(zip(model.entries, model.plan.thumbs))
    let first = min(model.selected, shown.count - 1)
    let order =
      shown.indices.contains(first)
      ? [shown[first]] + shown.enumerated().filter { $0.offset != first }.map(\.element) : shown
    waitingShots = Set(order.map(\.0.id).filter { model.images[$0] == nil })
    let lanes = (0..<Self.captureLanes).map { lane in
      order.enumerated().filter { $0.offset % Self.captureLanes == lane }.map(\.element)
    }
    capturing = lanes.filter { !$0.isEmpty }.map { lane in
      Task { [weak self] in
        for (entry, thumb) in lane {
          guard let self, !Task.isCancelled else { return }
          let box = CGSize(width: thumb.width * scale, height: thumb.height * scale)
          let image = await self.shots.shoot(entry.window, maxPixels: box)
          guard !Task.isCancelled else { return }
          self.waitingShots.remove(entry.id)
          if let image, self.model.images[entry.id] !== image {
            self.model.images[entry.id] = image
          }
        }
      }
    }
  }

  /// 换选中：键盘挪的 snap（按住连发时 instant，mac-whisker §4），悬停 snap
  private func select(_ index: Int, motion: Style.Motion? = nil) {
    guard model.plan.thumbs.indices.contains(index), index != model.selected else { return }
    model.motion = motion ?? (Style.isKeyRepeat ? .instant : .snap)
    model.selected = index
  }

  /// 往后 / 往前挑一张（到头绕回来）
  private func step(_ delta: Int) {
    let count = model.plan.thumbs.count
    guard count > 0 else { return }
    select(((model.selected + delta) % count + count) % count)
  }

  /// 按着 ⇧：往回挑（快捷键自己带 ⇧ 的不算）
  private func isBackward(_ flags: NSEvent.ModifierFlags) -> Bool {
    flags.contains(.shift) && (opener?.modifiers ?? 0) & UInt32(shiftKey) == 0
  }

  /// 切到选中的那扇
  private func commit() {
    lastCommit = ProcessInfo.processInfo.systemUptime
    let entry = model.selectedEntry
    shut()
    guard let entry, let app = apps[entry.pid] else { return }
    lister.focus(entry.window, of: app)
  }

  private func cancel() { panel?.dismiss() }

  /// 开着时按了本 App 别的功能键（AppDelegate.run）：收起、不切
  func dismiss() { shut() }

  /// 关掉那扇（W、✕、中键）：关得掉就从面板上拿掉
  private func close(_ index: Int) {
    guard model.entries.indices.contains(index),
      lister.close(model.entries[index].window)
    else { return NSSound.beep() }
    remove(at: index)
    // 那个 App 可能弹出「要不要存」、或者把下一扇设成 key：键盘拿回来，接着挑（拿光了面板已经收了，不拿）
    if isOpen { panel?.makeKey() }
  }

  /// 最小化那扇（M、−）：在当前桌面上的才行，卡片换上「已最小化」
  private func minimize(_ index: Int) {
    guard model.entries.indices.contains(index) else { return }
    let entry = model.entries[index]
    guard entry.window.state == .shown, lister.minimize(entry.window) else { return NSSound.beep() }
    let window = entry.window
    model.entries[index] = .init(
      window: DockWindow(id: window.id, title: window.title, state: .minimized, size: window.size),
      pid: entry.pid, appName: entry.appName)
    if isOpen { panel?.makeKey() }
  }

  private func remove(at index: Int) {
    model.entries.remove(at: index)
    // 拿掉的在选中的前面：选中跟着往前挪一个，还是原来那扇
    if index < model.selected { model.selected -= 1 }
    guard !model.entries.isEmpty, let panel, let screen = panel.screen else {
      panel?.hide()
      return
    }
    let visible = screen.visibleFrame
    let plan = DockPreviewLayout.plan(
      model.entries.map(\.window.size), edge: .bottom, along: visible.width * Self.widthShare,
      across: visible.height * Self.heightShare, compact: !model.showsThumbnails)
    model.plan = plan
    model.selected = min(model.selected, max(plan.thumbs.count - 1, 0))
    // 面板对着原来的中心缩（settle 滑过去，同程序坞预览关掉一扇）
    let center = NSPoint(x: panel.frame.midX, y: panel.frame.midY)
    panel.move(
      to: NSRect(
        x: center.x - plan.panel.width / 2, y: center.y - plan.panel.height / 2,
        width: plan.panel.width, height: plan.panel.height), animated: true)
  }

  // MARK: 按键

  /// 本地：面板收到的键和修饰键变化；全局：修饰键变化发给了别的 App 的时候（面板当上 key 之前、键盘被别的 App 抢走时）。
  /// 都在面板出来之前挂上，出来之后再看一眼修饰键——中间没有漏的空当
  private func watchKeys() {
    guard monitors.isEmpty else { return }
    if let local = NSEvent.addLocalMonitorForEvents(
      matching: [.keyDown, .flagsChanged],
      handler: { [weak self] event in
        guard let self, self.isOpen,
          event.type == .flagsChanged || event.window === self.panel
        else { return event }
        return self.handle(event) ? nil : event
      })
    {
      monitors.append(local)
    }
    if let global = NSEvent.addGlobalMonitorForEvents(
      matching: .flagsChanged,
      handler: { [weak self] event in
        let flags = event.modifierFlags
        MainActor.assumeIsolated { _ = self?.modifiersChanged(flags) }
      })
    {
      monitors.append(global)
    }
  }

  /// 修饰键松开了（要按着的有一个不在了）：切过去
  @discardableResult private func modifiersChanged(_ flags: NSEvent.ModifierFlags) -> Bool {
    guard isOpen, !holding.isEmpty, !Self.isHolding(holding, flags) else { return false }
    commit()
    return true
  }

  /// 面板开着时的键：吃掉了返回 true
  private func handle(_ event: NSEvent) -> Bool {
    if event.type == .flagsChanged { return modifiersChanged(event.modifierFlags) }
    let back = isBackward(event.modifierFlags)
    let code = Int(event.keyCode)
    // 打开它的那个键（默认 Tab，改过的按改过的认）、Tab 和 `：往后挑，加 ⇧ 往前
    if code == opener.map({ Int($0.keyCode) }) || code == kVK_Tab || code == kVK_ANSI_Grave {
      step(back ? -1 : 1)
      return true
    }
    switch code {
    case kVK_RightArrow: step(1)
    case kVK_LeftArrow: step(-1)
    case kVK_DownArrow: select(Self.vertical(model.selected, by: 1, lines: model.plan.lines))
    case kVK_UpArrow: select(Self.vertical(model.selected, by: -1, lines: model.plan.lines))
    case kVK_Return, kVK_ANSI_KeypadEnter, kVK_Space: commit()
    case kVK_Escape: cancel()
    default:
      // 字母按打出来的字认（mac-overlay-panel §2，第五轮体检 E2：AZERTY 上 W、Z 换了位置）。多按了 ⌘ / ⌃（快捷键自己要按着的
      // 不算）：只有 ⌘W 有用——收起面板、不切（mac-overlay-panel §1；按着 ⌥ 时是 ⌘⌥W，面板自己的 ⌘W 认不出，在这里收）
      let extra = event.modifierFlags.intersection([.command, .control]).subtracting(holding)
      switch (extra, event.typedKeyCode) {
      case ([], kVK_ANSI_W): close(model.selected)
      case ([], kVK_ANSI_M): minimize(model.selected)
      case ([.command], kVK_ANSI_W): cancel()
      default: break
      }
    }
    // 别的键也吃掉：面板开着时不该落到别处，也不该叮一声
    return true
  }

  // MARK: 纯函数（单测）

  /// 面板最多占屏幕可见区的多宽、多高
  static let widthShare: CGFloat = 0.9
  static let heightShare: CGFloat = 0.8

  /// 快捷键里要一直按着的修饰键（⇧ 不算：它是往回挑）；连按两下修饰键、没有快捷键 → 空（一直开着）
  static func holding(_ hotKey: HotKey?) -> NSEvent.ModifierFlags {
    guard let hotKey, hotKey.doubleTap == nil else { return [] }
    var flags: NSEvent.ModifierFlags = []
    if hotKey.modifiers & UInt32(cmdKey) != 0 { flags.insert(.command) }
    if hotKey.modifiers & UInt32(optionKey) != 0 { flags.insert(.option) }
    if hotKey.modifiers & UInt32(controlKey) != 0 { flags.insert(.control) }
    return flags
  }

  /// 还按着（快捷键的修饰键一个都没松）
  static func isHolding(
    _ holding: NSEvent.ModifierFlags, _ flags: NSEvent.ModifierFlags
  ) -> Bool {
    flags.intersection([.command, .option, .control]).isSuperset(of: holding)
  }

  /// 排：在当前桌面上露着的按前后（窗口服务器的在屏顺序就是最近用过的先后），别的（别的桌面、最小化、隐藏的）跟在后面，
  /// 按 App 最近被激活的先后，同一个 App 的保持 DockWindows 给的顺序
  static func ordered(
    _ entries: [WindowSwitcherModel.Entry], zOrder: [CGWindowID: Int], recent: [pid_t]
  ) -> [WindowSwitcherModel.Entry] {
    let rank = Dictionary(
      recent.enumerated().map { ($1, $0) }, uniquingKeysWith: { first, _ in first })
    return entries.enumerated().sorted { left, right in
      switch (zOrder[left.element.id], zOrder[right.element.id]) {
      case (let a?, let b?): return a < b
      case (.some, nil): return true
      case (nil, .some): return false
      case (nil, nil):
        let a = rank[left.element.pid] ?? .max
        let b = rank[right.element.pid] ?? .max
        return a != b ? a < b : left.offset < right.offset
      }
    }.map(\.element)
  }

  /// 一开始选中哪张：排第一的是前台 App 露着的那扇（就是现在用着的）时选第二张（上一扇），否则第一张
  static func initialSelection(
    _ entries: [WindowSwitcherModel.Entry], front: pid_t?
  ) -> Int {
    guard entries.count > 1, let first = entries.first, first.pid == front,
      first.window.state == .shown
    else { return 0 }
    return 1
  }

  /// 换掉系统的 ⌘Tab 时多挂的那个键（AppDelegate.applyCommandTab）
  static let commandTab = HotKey(keyCode: kVK_Tab, modifiers: cmdKey)

  /// 系统的 ⌘Tab 这次要不要动：返回要设成的「开不开」；nil = 不动。taken：这台 Mac 上它现在是被本 App 关着的
  /// （Prefs.dockPreviewCmdTabTaken）——只还本 App 关掉的，闪退后下次启动按它还
  static func commandTabChange(wanted: Bool, taken: Bool) -> Bool? {
    wanted == taken ? nil : !wanted
  }

  /// ↑↓：挪到上一排 / 下一排同一个位置（那一排短就停在它最后一张）；到头不动
  static func vertical(_ index: Int, by delta: Int, lines: [Range<Int>]) -> Int {
    guard let line = lines.firstIndex(where: { $0.contains(index) }),
      lines.indices.contains(line + delta)
    else { return index }
    let column = index - lines[line].lowerBound
    let target = lines[line + delta]
    return min(target.lowerBound + column, target.upperBound - 1)
  }
}
