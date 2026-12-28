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
// 切过去、关、最小化复用 DockWindows。本 App 开着的普通窗口（设置、全部便签……）也列（2026-12-22 用户报：换掉系统的 ⌘Tab
// 之后切走就切不回来）。
// 2026-12-15 加强（拍板页 https://claude.ai/artifact/CH6mvPSgZDrQa9mTbeXpFz 全部按推荐，第 1 批）：大小四档、松开后切过去 / 一直开着、
// 出在哪块屏、列哪些（别的桌面 / 别的屏幕 / 最小化和隐藏的 / 没有窗口的 App / 不列的 App）、排法（最近用过 / 按 App 分组），
// 都在 SwitcherOptions（每次打开读一次）；面板里多 Q 退出 App、H 隐藏 App、F 进出全屏、1–9 直接切到第几张。
// 第 2 批：三种样式（缩略图 / App 图标 / 标题列表，后两种不截图）、App 图标样式里同一 App 合成一格（` 或 ↓ 在它的窗口里挑）、
// 更多自定义（卡片下面写不写标题、角标、出现前等多久）、悬停时的进出全屏钮、滚轮翻排。
// 第 3 批：预览所选窗口（WindowPreviewOverlay，默认关）、按 / 打字搜索（标题、App 名，中文认拼音和首字母；搜着时松开修饰键不切）、
// 缩略图样式下选中那张每 0.5 秒重截一次（只这一张，省电）。
// 第 4 批：启动器里搜窗口（launcherMatches / focusLauncherWindow，结果种类 LauncherItem.Kind.window）。
// 列窗口：每个 App 上次读到的记着，窗口服务器的表里没变就不再问它（SwitcherWindowCache，PR #119）；要读的照旧在主线程读，
// 没回话的（一次超过 slowRead、又没读全）slowFor 之内不列。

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
  /// 一次可能几十扇：比程序坞预览的缓存大一些（「大」「自动」档单张最大约 742 × 400 像素，40 张都这么大时最坏约 47 MB——
  /// 一屏排得下的远没这么多，档位大时每张大、张数少），空闲回收时清。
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
  /// 这一次列出来的 App（切过去、关窗口要用）
  private var apps: [pid_t: NSRunningApplication] = [:]
  /// 要一直按着的修饰键：松开就切过去。空 = 一直开着（手势、鼠标键打开的，或者快捷键是连按两下修饰键）
  private var holding: NSEvent.ModifierFlags = []
  private var scope = Scope.all
  /// 这一次的设置（打开时读一次）、面板出在哪块屏
  private var options = SwitcherOptions()
  private var screen: NSScreen?
  /// 同一 App 合成一格时：每个 App 的所有窗口（按排好的先后）、这一格现在摆的是第几扇；没合成时空
  private var members: [pid_t: [WindowSwitcherModel.Entry]] = [:]
  private var inner: [pid_t: Int] = [:]
  /// 滚轮攒着的量（触控板一下下很小，攒够一格才翻）
  private var scrolled: CGFloat = 0
  /// 预览所选窗口的那层盖图
  private lazy var preview = WindowPreviewOverlay(shots: shots)
  /// 选中那张的实时刷新
  private var refreshing: Task<Void, Never>?
  /// 搜索开始时的那一份（清掉搜索时回到它）、每扇的搜索词（开始时算好：拼音转写一条要几毫秒，不每打一个字都算）
  private var searchBase: [WindowSwitcherModel.Entry] = []
  private var searchTerms: [CGWindowID: SearchTerms] = [:]
  /// 选中那张多久重截一次
  static let refreshEvery: Duration = .milliseconds(500)
  /// 搜着时面板至少多宽（搜索框）、一个都没对上时那一行多高
  static let searchWidth: CGFloat = 360
  static let emptyHeight: CGFloat = 28
  /// 一扇扇窗口（和 App）最近用过的先后：开着功能时一直记
  private let recency = WindowRecency()
  private let cache = SwitcherWindowCache()
  /// 这一次列出来的里面关得掉的
  private var closable: Set<CGWindowID> = []
  /// 读辅助功能卡住的 App → 到这一刻之前不列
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
    model.onFullScreen = { [unowned self] in toggleFullScreen($0) }
    model.onQuery = { [unowned self] in search($0) }
    model.onSearchCommand = { [unowned self] in searchCommand($0) }
    model.onGrant = { [unowned self] in
      Permissions.grant(.screenRecording)
      panel?.dismiss()
    }
  }

  /// 起：开始记窗口、App 用过的先后（功能打开时）
  func start() {
    WindowServer.prepare()
    recency.start()
  }

  /// 停：关掉功能（收起、缓存和面板都放掉）
  func stop() {
    cache.clear()
    recency.stop()
    shut()
    reclaim()
  }

  /// 空闲回收：丢掉缩略图缓存；收着时面板也放掉（下次打开再建）
  func reclaim() {
    shots.clear()
    launcherList = nil
    guard !isOpen else { return }
    preview.reclaim()
    model.images = [:]
    model.icons = [:]
    panel = nil
  }

  // MARK: 打开、挑、切

  /// 快捷键（hotKey 是设好的那个组合，pressedAt 是按下的时刻）；手势、鼠标键打开的两样都是 nil：一直开着
  func trigger(_ scope: Scope, hotKey: HotKey?, pressedAt: TimeInterval? = nil) {
    // 列窗口时排着的热键事件（按住连按两下马上松开）：上一下已经切过去了，这一下不再开
    if !isOpen, let pressedAt, pressedAt < lastCommit { return }
    if isOpen {
      if scope == self.scope { return step(isBackward(NSEvent.modifierFlags) ? -1 : 1) }
      // 合成一格时按着 ⌥ 按 `（就是「只列前台 App」那个键）：在选中那个 App 的窗口里挑，不换范围
      if scope == .frontApp, !members.isEmpty {
        cycle(isBackward(NSEvent.modifierFlags) ? -1 : 1)
        return
      }
      // 开着时按另一种范围（⌥Tab 开着时按 ⌥`）：收起，按新范围重新开
      shut()
    }
    guard !isSuppressed() else { return }
    guard Permissions.isAccessibilityTrusted else { return onNeedsAccess() }
    options = .current
    guard let screen = targetScreen() else { return }
    let recency = list(scope, on: screen)
    guard !recency.isEmpty else { return NSSound.beep() }
    // 一开始选中的「上一扇」按最近用过认；按 App 分组时它挪到哪就选哪（不然按一下马上松开会切到前台 App 自己的第二扇）
    let previous = recency[
      Self.initialSelection(
        recency, front: NSWorkspace.shared.frontmostApplication?.processIdentifier)]
    var entries = options.order == .app ? Self.grouped(recency) : recency
    members = [:]
    inner = [:]
    var selection: Int?
    if options.look == .icons, options.merges, scope == .all {
      // 合成一格：一个 App 一格，按一下马上松开切到上一个 App（同系统的 ⌘Tab），不是前台 App 自己的另一扇。
      // ⌥` 本来就只列前台 App：不合成，照旧每扇一格、选第二扇（合成了只剩一格，切换器就没用了，评审 1）
      let merged = Self.merged(entries)
      entries = merged.cells
      members = merged.members
      selection = Self.initialSelection(
        entries, front: NSWorkspace.shared.frontmostApplication?.processIdentifier)
    }
    model.counts = members.compactMapValues { $0.count > 1 ? $0.count : nil }
    self.scope = scope
    self.screen = screen
    opener = hotKey
    // 「松开修饰键后」选了一直开着：不认按着的键，↩ 或点一张才切
    holding = options.release == .stay ? [] : Self.holding(hotKey)
    model.entries = entries
    model.motion = .instant
    model.selected = selection ?? entries.firstIndex { $0.id == previous.id } ?? 0
    // 按一下就松开了（列窗口那几十毫秒里）：不弹，直接切到选中的那扇（上一扇）
    if !holding.isEmpty, !Self.isHolding(holding, NSEvent.modifierFlags) { return commit() }
    show()
  }

  private func list(_ scope: Scope, on screen: NSScreen) -> [WindowSwitcherModel.Entry] {
    let now = CACurrentMediaTime()
    let front = NSWorkspace.shared.frontmostApplication?.processIdentifier
    let candidates = NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated
        && (slow[$0.processIdentifier] ?? 0) <= now
        && !options.excluded.contains($0.bundleIdentifier ?? "")
    }
    cache.reconcile(candidates)
    // 只列前台 App 时，别的 App 记着的也留着
    let listing = lister.list(
      scope == .all ? candidates : candidates.filter { $0.processIdentifier == front },
      slowAfter: Self.slowRead, cache: cache)
    for pid in listing.slow where !cache.holds(pid) { slow[pid] = now + Self.slowFor }
    closable = listing.closable
    let screens = NSScreen.screens.map { Self.serverRect($0.frame) }
    let target = Self.serverRect(screen.frame)
    var found: [pid_t: NSRunningApplication] = [:]
    var entries: [WindowSwitcherModel.Entry] = []
    for (app, windows) in listing.groups {
      let pid = app.processIdentifier
      let kept = windows.filter {
        Self.keeps($0, options: options, screen: target, screens: screens)
      }
      var add = kept
      if windows.isEmpty, options.windowless, scope == .all, !listing.slow.contains(pid),
        !listing.onScreen.contains(pid)
      {
        // 没有窗口的 App 占一格（读辅助功能超时、读失败的读出来也是空的：屏上露着窗口的不算）；有窗口、只是都被筛掉了的不算
        add = [
          DockWindow(
            id: Self.placeholderID(pid), title: "", state: .windowless, size: Self.placeholderSize)
        ]
      }
      guard !add.isEmpty else { continue }
      found[pid] = app
      let name = app.localizedName ?? ""
      if model.icons[pid] == nil { model.icons[pid] = app.icon }
      entries += add.map { .init(window: $0, pid: pid, appName: name) }
    }
    // 列空了不动上一次的（调用方响一声就走）
    if !entries.isEmpty { apps = found }
    recency.refresh(screen: listing.visible)
    Log.dockPreview.info(
      "切换窗口：列出 \(entries.count) 格，\(Int((CACurrentMediaTime() - now) * 1000)) ms，现读 \(cache.reads) 个 App"
    )
    return Self.ordered(
      entries, used: recency.windows, zOrder: listing.zOrder, recent: recency.apps,
      tuckedLast: options.tucked == .last)
  }

  /// 面板出在哪块屏：鼠标所在的、前台窗口所在的（前台 App 在屏上没有窗口就退回鼠标所在的）、主屏（有菜单栏的那块）
  private func targetScreen() -> NSScreen? {
    let mouse = NSScreen.containing(NSEvent.mouseLocation) ?? NSScreen.main
    switch options.screen {
    case .mouse: return mouse
    case .main: return NSScreen.screens.first ?? mouse
    case .front:
      guard let pid = NSWorkspace.shared.frontmostApplication?.processIdentifier,
        let frame = DockWindows.frontFrame(pid: pid)
      else { return mouse }
      let top = NSScreen.screens.first?.frame.maxY ?? 0
      return NSScreen.containing(NSPoint(x: frame.midX, y: top - frame.midY)) ?? mouse
    }
  }

  private func show() {
    guard let screen else { return }
    model.look = options.look
    model.showsTitles = options.showsTitles
    model.showsBadges = options.showsBadges
    model.titleIcon = options.size.titleIcon
    model.titleFont = options.size.titleFont
    // 只有缩略图样式截图、要屏幕录制授权
    model.showsThumbnails = options.look == .thumbnails && Permissions.isScreenRecordingAllowed
    scrolled = 0
    let plan = layout(model.entries, on: screen)
    model.plan = plan
    // 排不下、没列出来的不能被选中
    if model.selected >= plan.thumbs.count { model.selected = max(plan.thumbs.count - 1, 0) }
    model.images =
      model.showsThumbnails
      ? model.entries.reduce(into: [:]) { $0[$1.id] = shots.cached($1.id) } : [:]
    model.closable = closable
    // 卡片按下标认：换一批就整个重建（上一次鼠标停过的那个下标不带着悬停的样子）
    model.generation += 1
    shownMouse = NSEvent.mouseLocation
    let panel = self.panel ?? makePanel()
    panel.setContentSize(plan.panel)
    watchKeys()
    capture(screen: screen)
    // 先等第一屏的缩略图（最多 waitForShots），到齐了或到点了再出面板：不然先出一排图标、再一张张换成截图。
    // 「出现前等多久」再至少等那么久：这期间松开修饰键就直接切过去，面板不闪出来。
    // ponytail: 等的这一下面板还没当 key，除了快捷键（Tab、⌥`）和修饰键，别的键落到前台 App（选 0.2 秒时按 ⌥Tab 马上按 W，
    // 前台文稿里会打出一个字）；要严就先摆一块透明、当 key 的面板收键，再在到点时显出来
    pending?.cancel()
    let start = ContinuousClock.now
    let earliest = start + .milliseconds(options.delay)
    pending = Task { [weak self] in
      let deadline = start + Self.waitForShots
      while let self, !Task.isCancelled,
        ContinuousClock.now < earliest
          || (!self.waitingShots.isEmpty && ContinuousClock.now < deadline)
      {
        try? await Task.sleep(for: .milliseconds(10))
      }
      guard let self, !Task.isCancelled else { return }
      self.reveal()
    }
  }

  /// 排：按这一次的大小档位，最多占这块屏可见区的 widthShare 宽、heightShare 高
  private func layout(_ entries: [WindowSwitcherModel.Entry], on screen: NSScreen)
    -> DockPreviewLayout.Plan
  {
    let visible = screen.visibleFrame
    let along = visible.width * Self.widthShare
    let across = visible.height * Self.heightShare
    switch options.look {
    case .thumbnails:
      // 没有缩略图（图标位）时标题是认窗口的唯一线索：总写
      return Self.plan(
        entries.map(\.window.size), size: options.size, along: along, across: across,
        compact: !model.showsThumbnails, titled: options.showsTitles || !model.showsThumbnails)
    case .icons:
      return Self.iconPlan(count: entries.count, size: options.size, along: along, across: across)
    case .titles:
      return Self.titlePlan(count: entries.count, size: options.size, along: along, across: across)
    }
  }

  /// 面板在 screen 正中的框
  private static func centered(_ size: CGSize, on screen: NSScreen) -> NSRect {
    let visible = screen.visibleFrame
    return NSRect(
      x: visible.midX - size.width / 2, y: visible.midY - size.height / 2, width: size.width,
      height: size.height)
  }

  /// 出面板（等完缩略图）
  private func reveal() {
    pending = nil
    guard let panel else { return }
    panel.present()
    // 面板自己按鼠标所在屏摆；选了别的屏就挪过去（move 定的位置面板不会当成被别人改了再对回去）。还没上屏、同一帧里挪，不闪
    if let screen { panel.move(to: Self.centered(panel.frame.size, on: screen), animated: false) }
    selectionChanged()
    if model.showsThumbnails { startRefreshing() }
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
    members = [:]
    inner = [:]
    refreshing?.cancel()
    refreshing = nil
    preview.hide()
    model.query = nil
    searchBase = []
    searchTerms = [:]
    cache.recheckSoon()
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
    // 没有窗口的 App 那一格没东西可截
    let order =
      (shown.indices.contains(first)
      ? [shown[first]] + shown.enumerated().filter { $0.offset != first }.map(\.element) : shown)
      .filter { $0.0.window.state != .windowless }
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
    selectionChanged()
  }

  /// 选中换了（挑、合成一格里换一扇、拿掉一张、搜索）：「预览所选窗口」跟上
  private func selectionChanged() {
    guard options.preview, let panel, panel.isVisible else { return }
    if let entry = model.selectedEntry {
      preview.show(entry.window, below: panel)
    } else {
      preview.hide()
    }
  }

  /// 选中那扇自己变了（最小化、隐藏）：编号没变，盖层不会自己重来——先收掉再按现在的样子盖（多半截不到、就不盖了）
  private func refreshPreview() {
    guard options.preview else { return }
    preview.hide()
    selectionChanged()
  }

  /// 选中那张每 refreshEvery 重截一次（缩略图样式；只这一张：一扇约 15 ms，全刷占 CPU）
  private func startRefreshing() {
    refreshing?.cancel()
    refreshing = Task { [weak self] in
      while !Task.isCancelled {
        try? await Task.sleep(for: Self.refreshEvery)
        guard let self, !Task.isCancelled else { return }
        guard self.panel?.isVisible == true, let entry = self.model.selectedEntry,
          entry.window.state != .windowless,
          self.model.plan.thumbs.indices.contains(self.model.selected),
          let screen = self.panel?.screen ?? self.screen
        else { continue }
        let thumb = self.model.plan.thumbs[self.model.selected]
        let scale = screen.backingScaleFactor
        let image = await self.shots.shoot(
          entry.window, maxPixels: CGSize(width: thumb.width * scale, height: thumb.height * scale),
          refresh: true)
        guard !Task.isCancelled, let image,
          self.model.entries.contains(where: { $0.id == entry.id })
        else { continue }
        self.model.images[entry.id] = image
      }
    }
  }

  // MARK: 启动器里搜窗口（第 4 批）

  /// 启动器这一次列到的窗口（切过去要用 App 和窗口；每次呼出启动器重列，空闲回收清掉）
  private var launcherList:
    (entries: [WindowSwitcherModel.Entry], apps: [pid_t: NSRunningApplication])?

  /// 启动器的「窗口」一组：所有 App 的普通窗口（「不列这些 App」里的不列），按最近用过排，一扇一行、带好搜索词（同 / 搜索：
  /// 中文认拼音和首字母）；配哪几行由启动器自己做（LauncherModel.windowMatches）。没有辅助功能授权时空（不弹授权框）；切换器开着时
  /// 不列（两边共用一份辅助功能对象）。启动器每次呼出第一次要用时调一次（在主线程，冷启动第一遍约 160 ms、之后 15–18 ms）。
  /// ponytail: 要更快得常驻听各 App 的窗口变化、呼出时直接拿
  func launcherRows() -> [LauncherItem] {
    guard Permissions.isAccessibilityTrusted, !isOpen else { return [] }
    listForLauncher(at: CACurrentMediaTime())
    guard let list = launcherList else { return [] }
    return list.entries.map { entry in
      let terms = Self.searchTerms(for: entry)
      var item = LauncherItem(
        kind: .window, target: String(entry.id), title: WindowSwitcherView.title(entry),
        subtitle: Self.launcherSubtitle(entry), names: terms.names, initials: terms.initials)
      item.payload = list.apps[entry.pid]?.bundleURL?.path
      return item
    }
  }

  /// 启动器里那一行的 ↩（启动器已经收起）：切到那扇窗口。列的时候在、现在关掉了的、App 退了的响一声
  func focusLauncherWindow(_ target: String) {
    guard let id = CGWindowID(target), let list = launcherList,
      let entry = list.entries.first(where: { $0.id == id }), let app = list.apps[entry.pid],
      !app.isTerminated, lister.exists(entry.window, of: app)
    else { return NSSound.beep() }
    focus(entry.window, of: app)
  }

  private func focus(_ window: DockWindow, of app: NSRunningApplication) {
    lister.focus(window, of: app)
    recency.used(window.id)
  }

  private func listForLauncher(at now: TimeInterval) {
    let excluded = SwitcherOptions.current.excluded
    let candidates = NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated
        && (slow[$0.processIdentifier] ?? 0) <= now && !excluded.contains($0.bundleIdentifier ?? "")
    }
    let listing = lister.list(candidates, slowAfter: Self.slowRead, cache: cache)
    for pid in listing.slow where !cache.holds(pid) { slow[pid] = now + Self.slowFor }
    var apps: [pid_t: NSRunningApplication] = [:]
    var entries: [WindowSwitcherModel.Entry] = []
    for (app, windows) in listing.groups where !windows.isEmpty {
      apps[app.processIdentifier] = app
      entries += windows.map {
        .init(window: $0, pid: app.processIdentifier, appName: app.localizedName ?? "")
      }
    }
    recency.refresh()
    launcherList = (
      Self.ordered(
        entries, used: recency.windows, zOrder: listing.zOrder, recent: recency.apps), apps
    )
  }

  /// 启动器那一行的副标题：App 名，最小化、隐藏、在别的桌面的再带上（「Safari · 已最小化」）；窗口没标题时标题已经是 App 名
  static func launcherSubtitle(_ entry: WindowSwitcherModel.Entry) -> String {
    let app = entry.window.title.isEmpty ? nil : entry.appName
    return [app, entry.window.state.name].compactMap(\.self).joined(separator: " · ")
  }

  // MARK: 打字搜索

  /// 「/」：开始搜。搜着时松开修饰键不再切过去（要接着打字），↩ 或点一张才切，Esc 清掉搜索回到全部
  private func startSearch() {
    guard model.query == nil else { return }
    searchBase = model.entries
    let all = searchBase.flatMap { members[$0.pid] ?? [$0] }
    searchTerms = Dictionary(
      all.map { ($0.id, Self.searchTerms(for: $0)) }, uniquingKeysWith: { first, _ in first })
    holding = []
    model.query = ""
    relayout()
  }

  private func search(_ query: String) {
    guard model.query != nil else { return }
    model.query = query
    model.entries = Self.searched(searchBase, query: query, members: members, terms: searchTerms)
    // 合成一格时对上的可能是格里另一扇：这一格就摆它（↩ 切到的是对上的那扇）
    for entry in model.entries {
      if let at = members[entry.pid]?.firstIndex(where: { $0.id == entry.id }) {
        inner[entry.pid] = at
      }
    }
    model.selected = 0
    model.generation += 1
    relayout()
    selectionChanged()
  }

  private func endSearch() {
    guard model.query != nil else { return }
    let current = model.selectedEntry
    model.query = nil
    // 合成的格子摆搜的时候换到的那扇
    model.entries = searchBase.map { entry in
      guard let list = members[entry.pid], let at = inner[entry.pid], list.indices.contains(at)
      else { return entry }
      return list[at]
    }
    searchBase = []
    searchTerms = [:]
    model.selected = model.entries.firstIndex { $0.id == current?.id } ?? 0
    model.generation += 1
    relayout()
    selectionChanged()
  }

  /// 搜索框里的命令键：↩ 切过去、Esc 清掉搜索、Tab / ↑↓ 挑（←→ 留给框里挪插入点）
  private func searchCommand(_ selector: Selector) -> Bool {
    switch selector {
    case #selector(NSResponder.insertNewline(_:)), #selector(NSResponder.insertLineBreak(_:)),
      #selector(NSResponder.insertNewlineIgnoringFieldEditor(_:)):
      commit()
    case #selector(NSResponder.cancelOperation(_:)): endSearch()
    case #selector(NSResponder.insertTab(_:)), #selector(NSResponder.moveDown(_:)): step(1)
    case #selector(NSResponder.insertBacktab(_:)), #selector(NSResponder.moveUp(_:)): step(-1)
    default: return false
    }
    return true
  }

  /// 换一张（合成一格里换一扇、最小化、隐藏）：搜着时开始那一份里的也换，清掉搜索时不回到旧样子
  private func replace(_ old: CGWindowID, with entry: WindowSwitcherModel.Entry) {
    if let index = model.entries.firstIndex(where: { $0.id == old }) {
      model.entries[index] = entry
    }
    if let index = searchBase.firstIndex(where: { $0.id == old }) { searchBase[index] = entry }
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
    // 搜着、一个都没对上：响一声、面板留着（不然什么都没切就收了）
    if model.query != nil, model.selectedEntry == nil { return NSSound.beep() }
    lastCommit = ProcessInfo.processInfo.systemUptime
    let entry = model.selectedEntry
    shut()
    // 按一下就松开的没出过面板，收起那一步不会走到
    cache.recheckSoon()
    guard let entry, let app = apps[entry.pid] else { return }
    if entry.window.state == .windowless { return DockWindows.reopen(app) }
    focus(entry.window, of: app)
  }

  private func cancel() { panel?.dismiss() }

  /// 开着时按了本 App 别的功能键（AppDelegate.run）：收起、不切
  func dismiss() { shut() }

  /// 关掉那扇（W、✕、中键）：关得掉就从面板上拿掉
  private func close(_ index: Int) {
    guard model.entries.indices.contains(index),
      lister.close(model.entries[index].window)
    else { return NSSound.beep() }
    let entry = model.entries[index]
    if var list = members[entry.pid], list.count > 1 {
      // 合成的那一格还剩别的窗口：这一格换成下一扇，不拿掉
      list.removeAll { $0.id == entry.id }
      members[entry.pid] = list
      let at = min(inner[entry.pid] ?? 0, list.count - 1)
      inner[entry.pid] = at
      replace(entry.id, with: list[at])
      model.counts[entry.pid] = list.count > 1 ? list.count : nil
      selectionChanged()
    } else {
      members[entry.pid] = nil
      remove([index])
    }
    // 那个 App 可能弹出「要不要存」、或者把下一扇设成 key：键盘拿回来，接着挑（拿光了面板已经收了，不拿）
    if isOpen { panel?.makeKey() }
  }

  /// 退出选中那扇的 App（Q）：有没存的文稿由它自己问；它的几张都从面板上拿掉。访达退不了（退了系统马上又开），响一声
  private func quit(_ index: Int) {
    guard model.entries.indices.contains(index) else { return }
    let pid = model.entries[index].pid
    guard let app = apps[pid], app.bundleIdentifier != "com.apple.finder", app.terminate() else {
      return NSSound.beep()
    }
    members[pid] = nil
    remove(IndexSet(model.entries.indices.filter { model.entries[$0].pid == pid }))
    if isOpen { panel?.makeKey() }
  }

  /// 隐藏 / 显示选中那扇的 App（H，同 ⌘H）：卡片换角标；「最小化和隐藏的」选了不列时隐藏的从面板上拿掉。
  /// ponytail: 显示回来时原来在别的桌面上的几扇也标成「在当前桌面」（隐藏着时分不出它们在哪），下次打开就对了
  private func toggleHidden(_ index: Int) {
    guard model.entries.indices.contains(index) else { return }
    let pid = model.entries[index].pid
    guard let app = apps[pid], model.entries[index].window.state != .windowless else {
      return NSSound.beep()
    }
    let hiding = !app.isHidden
    // 藏本 App 会连这块面板一起藏掉
    if hiding, pid == getpid() { return NSSound.beep() }
    if hiding { DockWindows.hide(app) } else { DockWindows.unhide(app) }
    func flipped(_ entry: WindowSwitcherModel.Entry) -> WindowSwitcherModel.Entry {
      let window = entry.window
      let state: DockWindow.State =
        switch (hiding, window.state) {
        case (true, .shown), (true, .elsewhere): .hidden
        case (false, .hidden): .shown
        default: window.state
        }
      return .init(
        window: DockWindow(
          id: window.id, title: window.title, state: state, size: window.size, frame: window.frame),
        pid: pid, appName: entry.appName)
    }
    for entry in (model.entries + searchBase) where entry.pid == pid {
      replace(entry.id, with: flipped(entry))
    }
    members[pid] = members[pid]?.map(flipped)
    let mine = model.entries.indices.filter { model.entries[$0].pid == pid }
    if hiding, options.tucked == .hide {
      members[pid] = nil
      remove(IndexSet(mine.filter { model.entries[$0].window.state == .hidden }))
    }
    refreshPreview()
    // 隐藏前台 App 时系统把前台交给下一个 App，键盘可能跟着走：拿回来
    if isOpen { panel?.makeKey() }
  }

  /// 进出全屏（F）：只对当前桌面上露着的那几扇——先切过去，再设 AXFullScreen。最小化、隐藏的还原有动画，同一刻设全屏多半
  /// 只还原了不进全屏；别的桌面上的拿不到辅助功能对象：都响一声、面板不收
  private func toggleFullScreen(_ index: Int) {
    guard model.entries.indices.contains(index) else { return }
    let window = model.entries[index].window
    guard window.state == .shown else { return NSSound.beep() }
    select(index)
    commit()
    if !lister.toggleFullScreen(window) { NSSound.beep() }
  }

  /// 合成一格时：选中那一格换成它的下一扇 / 上一扇（到头绕回来）；这一格只有一扇时 false
  @discardableResult private func cycle(_ delta: Int) -> Bool {
    guard let entry = model.selectedEntry, let list = members[entry.pid], list.count > 1 else {
      return false
    }
    let at = (((inner[entry.pid] ?? 0) + delta) % list.count + list.count) % list.count
    inner[entry.pid] = at
    replace(entry.id, with: list[at])
    selectionChanged()
    return true
  }

  /// 滚轮：攒够一格就往下 / 往上翻一排（只有一排、标题列表时挨个挑）。触控板的增量很小、攒到 24 点；鼠标一格就是一下
  private func scroll(_ event: NSEvent) {
    scrolled += event.scrollingDeltaY
    let notch: CGFloat = event.hasPreciseScrollingDeltas ? 24 : 1
    guard abs(scrolled) >= notch else { return }
    let delta = scrolled < 0 ? 1 : -1
    scrolled = 0
    if options.look != .titles, model.plan.lines.count > 1 {
      select(Self.vertical(model.selected, by: delta, lines: model.plan.lines))
    } else {
      step(delta)
    }
  }

  /// 1–9：直接切到第几张（排不下没列出来的响一声）
  private func pick(_ index: Int) {
    guard model.plan.thumbs.indices.contains(index) else { return NSSound.beep() }
    select(index)
    commit()
  }

  /// 最小化那扇（M、−）：在当前桌面上的才行，卡片换上「已最小化」
  private func minimize(_ index: Int) {
    guard model.entries.indices.contains(index) else { return }
    let entry = model.entries[index]
    guard entry.window.state == .shown, lister.minimize(entry.window) else { return NSSound.beep() }
    let window = entry.window
    let changed = WindowSwitcherModel.Entry(
      window: DockWindow(
        id: window.id, title: window.title, state: .minimized, size: window.size,
        frame: window.frame),
      pid: entry.pid, appName: entry.appName)
    replace(entry.id, with: changed)
    members[entry.pid] = members[entry.pid]?.map { $0.id == changed.id ? changed : $0 }
    refreshPreview()
    if isOpen { panel?.makeKey() }
  }

  /// 从面板上拿掉几张（关掉、退出、隐藏了不列的）：对着原来的中心重排缩小
  private func remove(_ indices: IndexSet) {
    guard !indices.isEmpty else { return }
    // 拿掉的在选中的前面：选中跟着往前挪，还是原来那扇（选中的被拿掉了就落到它后面那张）
    let before = indices.count { $0 < model.selected }
    let gone = Set(indices.map { model.entries[$0].id })
    model.entries.remove(atOffsets: indices)
    searchBase.removeAll { gone.contains($0.id) }
    model.selected -= before
    // 拿光了收起（搜着时还有开始那一份就不收：清掉搜索回到它）
    guard !model.entries.isEmpty || (model.query != nil && !searchBase.isEmpty) else {
      shut()
      return
    }
    relayout()
    selectionChanged()
  }

  /// 换了一批（拿掉几张、搜索）：重排，面板对着原来的中心缩放（settle 滑过去，同程序坞预览关掉一扇）。
  /// 搜着时面板至少 searchWidth 宽，标题列表多出搜索框那一行，一个都没对上时多一行说明
  private func relayout() {
    guard let panel, let screen = panel.screen ?? self.screen else { return }
    var plan = layout(model.entries, on: screen)
    if model.query != nil {
      plan.panel.width = max(plan.panel.width, Self.searchWidth)
      if options.look == .titles { plan.panel.height += DockPreviewLayout.headerHeight }
    }
    if model.entries.isEmpty { plan.panel.height += Self.emptyHeight }
    model.plan = plan
    model.selected = min(model.selected, max(plan.thumbs.count - 1, 0))
    // 卡片可能变大了（搜索筛掉一些、关掉几扇）：按新的框再截（框没变大的 fresh 直接给，不白截）
    if model.showsThumbnails { capture(screen: screen) }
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
      matching: [.keyDown, .flagsChanged, .scrollWheel],
      handler: { [weak self] event in
        guard let self, self.isOpen,
          event.type == .flagsChanged || event.window === self.panel
        else { return event }
        if event.type == .scrollWheel {
          self.scroll(event)
          return nil
        }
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
    // 搜着：键都交给搜索框（↩ Esc Tab ↑↓ 由它的 onCommand 回来，输入法组字时归输入法）
    if model.query != nil { return false }
    let back = isBackward(event.modifierFlags)
    let code = Int(event.keyCode)
    let opens = code == opener.map { Int($0.keyCode) }
    // 合成一格时 `（不是打开它的那个键）在选中那个 App 的窗口里挑
    if code == kVK_ANSI_Grave, !opens, !members.isEmpty {
      cycle(back ? -1 : 1)
      return true
    }
    // 打开它的那个键（默认 Tab，改过的按改过的认）、Tab 和 `：往后挑，加 ⇧ 往前
    if opens || code == kVK_Tab || code == kVK_ANSI_Grave {
      step(back ? -1 : 1)
      return true
    }
    // 标题列表一列列排：↑↓ 挨个挑、←→ 换列；合成一格时 ↑↓ 先在那个 App 的窗口里挑
    let columns = options.look == .titles
    let lines = model.plan.lines
    switch code {
    case kVK_RightArrow:
      if columns { select(Self.vertical(model.selected, by: 1, lines: lines)) } else { step(1) }
    case kVK_LeftArrow:
      if columns { select(Self.vertical(model.selected, by: -1, lines: lines)) } else { step(-1) }
    case kVK_DownArrow:
      if columns {
        step(1)
      } else if !cycle(1) {
        select(Self.vertical(model.selected, by: 1, lines: lines))
      }
    case kVK_UpArrow:
      if columns {
        step(-1)
      } else if !cycle(-1) {
        select(Self.vertical(model.selected, by: -1, lines: lines))
      }
    case kVK_Return, kVK_ANSI_KeypadEnter, kVK_Space: commit()
    case kVK_Escape: cancel()
    default:
      // 字母按打出来的字认（mac-overlay-panel §2，第五轮体检 E2：AZERTY 上 W、Z 换了位置）。多按了 ⌘ / ⌃（快捷键自己要按着的
      // 不算）：只有 ⌘W 有用——收起面板、不切（mac-overlay-panel §1；按着 ⌥ 时是 ⌘⌥W，面板自己的 ⌘W 认不出，在这里收）
      // 快捷键自己带的按 opener 算，不按 holding：「保持开着」时 holding 是空的，⌘Tab 打开后手还按着 ⌘ 也照样认 W、Q
      let extra = event.modifierFlags.intersection([.command, .control])
        .subtracting(Self.holding(opener))
      // 1–9 按键位认（同浏览器的 ⌘1：法语键盘上不按 ⇧ 打出来的是 &é" 这些）
      if extra.isEmpty, let digit = Self.digits[code] {
        pick(digit - 1)
        return true
      }
      switch (extra, event.typedKeyCode) {
      case ([], kVK_ANSI_W): close(model.selected)
      case ([], kVK_ANSI_M): minimize(model.selected)
      case ([], kVK_ANSI_Q): quit(model.selected)
      case ([], kVK_ANSI_H): toggleHidden(model.selected)
      case ([], kVK_ANSI_F): toggleFullScreen(model.selected)
      case ([], kVK_ANSI_Slash): startSearch()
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

  /// 排：按最近用过的先后（recentFirst；最小化、隐藏的至少排在露着的后面）。再分几档：tuckedLast 时最小化和隐藏的挪到最后，
  /// 没有窗口的 App 总在最后；byApp：按 App 分组（App 按它头一张的位置排，组里保持上面的先后）
  static func ordered(
    _ entries: [WindowSwitcherModel.Entry], used: [CGWindowID] = [], zOrder: [CGWindowID: Int],
    recent: [pid_t], tuckedLast: Bool = false, byApp: Bool = false
  ) -> [WindowSwitcherModel.Entry] {
    func tier(_ entry: WindowSwitcherModel.Entry) -> Int {
      switch entry.window.state {
      case .windowless: 2
      case .minimized, .hidden: tuckedLast ? 1 : 0
      case .shown, .elsewhere: 0
      }
    }
    let tiered = recentFirst(entries, used: used, zOrder: zOrder, recent: recent).enumerated()
      .sorted { (tier($0.element), $0.offset) < (tier($1.element), $1.offset) }.map(\.element)
    return byApp ? grouped(tiered) : tiered
  }

  /// 按 App 分组：App 按它头一张的位置排，组里保持原来的先后（「排在最后」因此只在组里往后挪：整个 App 都最小化、隐藏了才排到最后）
  static func grouped(_ entries: [WindowSwitcherModel.Entry]) -> [WindowSwitcherModel.Entry] {
    var groups: [pid_t: [WindowSwitcherModel.Entry]] = [:]
    var apps: [pid_t] = []
    for entry in entries {
      if groups[entry.pid] == nil { apps.append(entry.pid) }
      groups[entry.pid, default: []].append(entry)
    }
    return apps.flatMap { groups[$0] ?? [] }
  }

  /// 记着的（used，WindowRecency）按记着的先后——在哪个桌面都一样，从全屏、别的桌面回去也是刚才那扇；没记到的排在后面：在屏上的
  /// 按窗口服务器的前后，不在屏上的按 App 最近被激活的先后、同一个 App 的保持 DockWindows 给的顺序。
  /// 最小化、隐藏的排在屏上露着的、别的桌面上用过的后面：刚收起来的那扇不该是「上一扇」
  private static func recentFirst(
    _ entries: [WindowSwitcherModel.Entry], used: [CGWindowID], zOrder: [CGWindowID: Int],
    recent: [pid_t]
  ) -> [WindowSwitcherModel.Entry] {
    func ranks<T: Hashable>(_ list: [T]) -> [T: Int] {
      Dictionary(list.enumerated().map { ($1, $0) }, uniquingKeysWith: { first, _ in first })
    }
    let (byUse, byApp) = (ranks(used), ranks(recent))
    func key(_ entry: WindowSwitcherModel.Entry) -> (Int, Int) {
      if let rank = byUse[entry.id] { return (0, rank) }
      if let rank = zOrder[entry.id] { return (1, rank) }
      return (2, byApp[entry.pid] ?? .max)
    }
    let sorted = entries.enumerated().map { (key: key($1), offset: $0, entry: $1) }
      .sorted { ($0.key.0, $0.key.1, $0.offset) < ($1.key.0, $1.key.1, $1.offset) }.map(\.entry)
    guard
      let last = sorted.lastIndex(where: {
        zOrder[$0.id] != nil || ($0.window.state == .elsewhere && byUse[$0.id] != nil)
      })
    else { return sorted }
    let head = sorted[...last]
    let tucked = head.filter { [.minimized, .hidden].contains($0.window.state) }
    return head.filter { ![.minimized, .hidden].contains($0.window.state) } + tucked
      + sorted[(last + 1)...]
  }

  /// 列不列这一扇（设置里的筛选）：别的桌面上的、最小化和隐藏的看开关；别的屏幕上的 = 窗口中心落在另一块屏上（screen、screens
  /// 都是窗口服务器的坐标：原点主屏左上、y 向下）——不知道在哪的、中心不在任何一块屏上的照列
  static func keeps(
    _ window: DockWindow, options: SwitcherOptions, screen: CGRect, screens: [CGRect]
  ) -> Bool {
    switch window.state {
    case .elsewhere where !options.otherSpaces: return false
    case .minimized, .hidden: if options.tucked == .hide { return false }
    default: break
    }
    guard !options.otherScreens, window.frame != .zero else { return true }
    let center = CGPoint(x: window.frame.midX, y: window.frame.midY)
    return screen.contains(center) || !screens.contains { $0.contains(center) }
  }

  /// AppKit 的框（原点主屏左下、y 向上）换成窗口服务器的（原点主屏左上、y 向下）
  static func serverRect(_ frame: NSRect, primaryHeight: CGFloat? = nil) -> CGRect {
    let height = primaryHeight ?? NSScreen.screens.first?.frame.height ?? 0
    return CGRect(x: frame.minX, y: height - frame.maxY, width: frame.width, height: frame.height)
  }

  /// 搜索：标题和 App 名（中文认拼音全拼和首字母，同启动器）对上的，按对上的好坏排、一样好的保持原来的先后；空的给原样。
  /// 合成一格时这一格里任何一扇的标题对上都算
  /// 一扇的搜索词：窗口标题和 App 名（中文另有拼音全拼和首字母，同启动器）
  struct SearchTerms {
    var names: [String] = []
    var initials: [String] = []
  }

  static func searchTerms(for entry: WindowSwitcherModel.Entry) -> SearchTerms {
    var terms = SearchTerms()
    for text in [entry.window.title, entry.appName] where !text.isEmpty {
      let found = LauncherItem.searchTerms(text, chinese: nil, english: text)
      terms.names += found.names
      terms.initials += found.initials
    }
    return terms
  }

  /// 搜索：对上的按好坏排、一样好的保持原来的先后；空的给原样。合成一格时格里每一扇都比，给出的是这一格里对得最好的那扇
  /// （调用方让这一格摆它）。terms 是先算好的（没有的当场算）
  static func searched(
    _ entries: [WindowSwitcherModel.Entry], query: String,
    members: [pid_t: [WindowSwitcherModel.Entry]] = [:],
    terms: [CGWindowID: SearchTerms] = [:]
  ) -> [WindowSwitcherModel.Entry] {
    guard !LauncherMatch.tokens(query).isEmpty else { return entries }
    func score(_ entry: WindowSwitcherModel.Entry) -> Double {
      let terms = terms[entry.id] ?? searchTerms(for: entry)
      return LauncherMatch.score(query, names: terms.names, initials: terms.initials)
    }
    let scored = entries.enumerated().compactMap {
      offset, entry -> (score: Double, offset: Int, entry: WindowSwitcherModel.Entry)? in
      // 一样好时留这一格现在摆的那扇（排在最前，max 遇到相等的留前面的）
      let candidates =
        members[entry.pid].map { [entry] + $0.filter { $0.id != entry.id } } ?? [entry]
      let best = candidates.map { ($0, score($0)) }.max { $0.1 < $1.1 }
      guard let best, best.1 > 0 else { return nil }
      return (best.1, offset, best.0)
    }
    return scored.sorted { ($0.score, -$0.offset) > ($1.score, -$1.offset) }.map(\.entry)
  }

  /// 「没有窗口的 App」那一格的编号：窗口编号从小往上数，这里从最大往下按进程号编，撞不上
  static func placeholderID(_ pid: pid_t) -> CGWindowID {
    CGWindowID.max - CGWindowID(clamping: pid)
  }
  /// 它的卡片按这个比例（16:10）
  static let placeholderSize = CGSize(width: 1280, height: 800)

  /// 排面板：自动 = 从大那一档的高起、一排放不下就缩（最矮到程序坞预览的下限）、再换行；小中大 = 就用这个高、放不下换行，
  /// 排满这块屏还放不下才一点点缩（最矮 fixedFloor）。没有屏幕录制授权时是定死的图标位，不看档位
  static func plan(
    _ windows: [CGSize], size: SwitcherOptions.Size, along: CGFloat, across: CGFloat, compact: Bool,
    titled: Bool = true
  ) -> DockPreviewLayout.Plan {
    guard !compact else {
      return DockPreviewLayout.plan(
        windows, edge: .bottom, along: along, across: across, compact: true, titled: titled)
    }
    // 自动：一排放不下先缩到程序坞预览的下限再换行；定的：就用那个高换行
    var plan =
      size == .auto
      ? DockPreviewLayout.plan(
        windows, edge: .bottom, along: along, across: across, height: size.height, titled: titled)
      : DockPreviewLayout.plan(
        windows, edge: .bottom, along: along, across: across, height: size.height,
        minimumHeight: size.height, titled: titled)
    // 都一样：排满屏还放不下就接着缩，直到全列下或到 fixedFloor（自动停在 90 会比「小」列得还少，评审 5）
    var height = plan.thumbs.first?.height ?? size.height
    while plan.thumbs.count < windows.count, height > fixedFloor {
      height = max(height - 4, fixedFloor)
      plan = DockPreviewLayout.plan(
        windows, edge: .bottom, along: along, across: across, height: height, minimumHeight: height,
        titled: titled)
    }
    return plan
  }

  static let fixedFloor: CGFloat = 60
  /// App 图标样式：图标四周、最下面写选中那扇标题的那一行、图标最小缩到多大
  static let iconPadding: CGFloat = 8
  static let iconFooter: CGFloat = DockPreviewLayout.titleGap + DockPreviewLayout.titleHeight
  static let iconFloor: CGFloat = 32

  /// 一样大的格子排成几排（vertical：排成几列，标题列表），一条排满了另起一条、排满这块屏还放不下的不列。
  /// cell 是一格连四周的大小，chrome 是面板上不放格子的那部分（四周、顶上那一行、底下那一行）；plan.thumbs 每格都是 cell
  static func grid(
    count: Int, cell: CGSize, along: CGFloat, across: CGFloat, chrome: CGSize, vertical: Bool
  ) -> DockPreviewLayout.Plan {
    let gap = DockPreviewLayout.spacing
    func fit(_ room: CGFloat, _ length: CGFloat) -> Int {
      max(Int(((room + gap) / (length + gap)).rounded(.down)), 1)
    }
    func span(_ count: Int, _ length: CGFloat) -> CGFloat {
      CGFloat(count) * length + gap * CGFloat(max(count - 1, 0))
    }
    let room = CGSize(width: along - chrome.width, height: across - chrome.height)
    // 一条放几格、最多几条
    let per = vertical ? fit(room.height, cell.height) : fit(room.width, cell.width)
    let most = vertical ? fit(room.width, cell.width) : fit(room.height, cell.height)
    let shown = min(count, per * most)
    let lines = stride(from: 0, to: shown, by: per).map { $0..<min($0 + per, shown) }
    let long = min(shown, per)
    let content =
      vertical
      ? CGSize(width: span(lines.count, cell.width), height: span(long, cell.height))
      : CGSize(width: span(long, cell.width), height: span(lines.count, cell.height))
    return DockPreviewLayout.Plan(
      thumbs: Array(repeating: cell, count: shown), lines: lines, content: content,
      panel: CGSize(width: content.width + chrome.width, height: content.height + chrome.height))
  }

  /// App 图标样式：自动从 96 起、一排放不下就缩（最小到「小」那一档 48）再换行，小中大就用 48 / 64 / 96；几档都一样，
  /// 排满屏还放不下接着缩到 iconFloor
  static func iconPlan(count: Int, size: SwitcherOptions.Size, along: CGFloat, across: CGFloat)
    -> DockPreviewLayout.Plan
  {
    let padding = DockPreviewLayout.padding
    let chrome = CGSize(
      width: padding * 2, height: padding * 2 + DockPreviewLayout.headerHeight + iconFooter)
    func plan(_ side: CGFloat) -> DockPreviewLayout.Plan {
      let cell = side + iconPadding * 2
      return grid(
        count: count, cell: CGSize(width: cell, height: cell), along: along, across: across,
        chrome: chrome, vertical: false)
    }
    var side = size.iconSide
    var result = plan(side)
    if size == .auto {
      while side > SwitcherOptions.Size.small.iconSide, result.lines.count > 1 {
        side -= 4
        result = plan(side)
      }
    }
    while result.thumbs.count < count, side > iconFloor {
      side = max(side - 4, iconFloor)
      result = plan(side)
    }
    return result
  }

  /// 标题列表：一行 = 小图标 + 标题，行高按图标大小，一列排满了另起一列（宽不超过能用的）
  static func titlePlan(count: Int, size: SwitcherOptions.Size, along: CGFloat, across: CGFloat)
    -> DockPreviewLayout.Plan
  {
    let padding = DockPreviewLayout.padding
    let chrome = CGSize(width: padding * 2, height: padding * 2)
    let cell = CGSize(
      width: min(size.rowWidth, along - chrome.width), height: size.titleIcon + 10)
    return grid(
      count: count, cell: cell, along: along, across: across, chrome: chrome, vertical: true)
  }

  /// 同一个 App 合成一格（App 图标样式）：每个 App 留排在最前的那张当这一格，members 是它所有的（顺序不变）
  static func merged(_ entries: [WindowSwitcherModel.Entry]) -> (
    cells: [WindowSwitcherModel.Entry], members: [pid_t: [WindowSwitcherModel.Entry]]
  ) {
    var members: [pid_t: [WindowSwitcherModel.Entry]] = [:]
    var cells: [WindowSwitcherModel.Entry] = []
    for entry in entries {
      if members[entry.pid] == nil { cells.append(entry) }
      members[entry.pid, default: []].append(entry)
    }
    return (cells, members)
  }

  /// 数字键（上面一排和小键盘）→ 第几张
  static let digits: [Int: Int] = [
    kVK_ANSI_1: 1, kVK_ANSI_2: 2, kVK_ANSI_3: 3, kVK_ANSI_4: 4, kVK_ANSI_5: 5, kVK_ANSI_6: 6,
    kVK_ANSI_7: 7, kVK_ANSI_8: 8, kVK_ANSI_9: 9, kVK_ANSI_Keypad1: 1, kVK_ANSI_Keypad2: 2,
    kVK_ANSI_Keypad3: 3, kVK_ANSI_Keypad4: 4, kVK_ANSI_Keypad5: 5, kVK_ANSI_Keypad6: 6,
    kVK_ANSI_Keypad7: 7, kVK_ANSI_Keypad8: 8, kVK_ANSI_Keypad9: 9,
  ]

  /// 一开始选中哪张（entries 按最近用过排）：排第一的是前台 App 露着的那扇（就是现在用着的）时选第二张（上一扇），否则第一张。
  /// 第二张是「没有窗口的 App」那一格时也选第一张：按一下马上松开不该去替它开一扇新窗口
  static func initialSelection(
    _ entries: [WindowSwitcherModel.Entry], front: pid_t?
  ) -> Int {
    guard entries.count > 1, let first = entries.first, first.pid == front,
      first.window.state == .shown, entries[1].window.state != .windowless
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
