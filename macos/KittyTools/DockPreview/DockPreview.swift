// 程序坞预览（第九族，2026-10-22；拍板页 build/research/dock-preview-2026-10-22/decisions.html，PLAN §10「程序坞预览」）：
// 鼠标停在程序坞的 App 图标上 0.4 秒（设置 › 程序坞预览能改成 0.2–1 秒），图标上方弹出它所有窗口的缩略图；弹着时换到别的图标、停稳 80 毫秒就换（面板滑过去、
// 内容交叉淡变；0.3 秒内连着换的不淡变，直接换）；
// 鼠标离开图标和面板 0.3 秒后收起（留时间从图标挪到面板上）；点程序坞图标、点别处立刻收（拍板 B1–B3）。
// 点一张切到那扇窗口，点 ✕ 关掉那扇。没窗口的 App、不是 App 的图标不弹（B4）。停在程序坞右边最小化的窗口那一格上只弹那一扇
// （2026-12-09 用户「只弹那一扇」：点了还原并切过去，✕ 不还原直接关；配不上唯一一扇的不弹，DockWindows.minimizedCandidates）。
// 启动台开着、状态屏、截图框选时不弹，
// 弹着时它们一来就收（D2）；切到别的桌面也收。
// 收不收按鼠标在哪定：弹着时每 0.1 秒看一眼鼠标还在不在面板、图标和两者之间那道缝里（DockPreviewLayout.keepsOpen /
// Linger），收着时不看。不用追踪区的进出：面板改尺寸会重建追踪区、淡出时进来的事件会丢，进出状态会卡住（评审 H1）；
// 也不全信程序坞的选中（鼠标离开程序坞时它不一定清选中）。
// 面板是普通 NSPanel 实例（不子类化，mac-overlay-panel §1）：无边框、不激活本 App、永不当 key（键盘一直在前台 App 里）、
// 状态栏层级（盖住程序坞的名字提示）、弹在哪个桌面就属于哪个桌面（全屏 App 的桌面上也能弹）；内容第一下点击就给（宿主 acceptsFirstMouse）。
// 永不当 key，收起直接淡掉窗口自己的透明度（OverlayPanel 要替身是因为淡出时它还当着 key）。
// 第一次弹时才建，收起时清掉内容、面板留着（弹过一次 14 扇的约 +10 MB，收起后照样占着，屏上量的，PLAN §10）；空闲回收
// 时收着的面板整块放掉（回落约 6 MB）、连同缩略图缓存，下次弹时再建；关掉功能时清缓存。开关是功能开关 Feature.dockPreview（默认关，拍板 A3），
// 起停在 AppDelegate.applyFeatures。
// 顺着程序坞快速划过一排图标（2026-10-26 用户报：一路冒出好几个预览、动画卡顿掉帧）：原来每路过一个图标就在主线程列一遍
// 窗口（辅助功能，约 20–50 ms）、重排一遍、开一段 0.24 s 的交叉淡变，几段淡变叠在一起、主线程被堵；现在路过的不换，停稳
// switchDelay 才换（这期间鼠标停着的那个图标也算「在附近」，面板不收），连着换的不淡变。
// 2026-10-29 用户说「说不上来哪里不对劲」，对照 DockDoor 和系统菜单改了三处时机：等着弹的那 0.2 秒里按过鼠标（点图标切 App、
// 按住拖、右键开菜单）就不弹（原来照样弹出来、盖在刚切过来的 App 上）；收着时停稳一半就列窗口、开始截图，弹出来时图多半已经
// 截到了（原来先摆一排 App 图标、再一张张蹦成缩略图），晚到的淡入；面板直接出现、不淡入（同系统菜单：淡入那 0.12 秒里程序坞
// 自己的名字提示会从半透明的面板里透出来）。
// ⌘Tab（2026-11-06 拍板 C1–C5）：系统的切换器照旧，SwitcherWatcher 报它选中了哪个 App，停稳 switchDelay 就在切换器上方
// 弹同一块面板（对着那一排居中、底边在它上面 12 点）；切换器开着时不看鼠标在哪，松开 ⌘ / Esc（切换器收起）就收。
// 点一张：先给系统切换器发一个 Esc 取消它，再切到那扇窗口。不受「停多久再弹出」那一档影响。
// 点前台 App 的图标就收起它（隐藏或最小化，issue #75，设置里默认关）：DockClick，只认点击、不碰面板。
// ponytail: 换一次还是在主线程同步列一次窗口（中位约 20 ms、最长约 50 ms，PLAN §10）；缩略图一扇扇串行截（一扇约
// 15 ms，二十扇约 0.3 s，先显示上次的图；2 秒内截过的不再截，WindowShots.fresh）。停稳了换还嫌顿，再把列窗口挪到
// 截图那样的后台、截图开两三路并发。

import AppKit
import SwiftUI

@MainActor final class DockPreview {
  /// 别的功能占着屏幕时不弹（AppDelegate 给：启动台开着、状态屏、截图框选）
  var isSuppressed: () -> Bool = { false }
  /// 收起了（AppDelegate 拿它排空闲回收：两分钟没再弹就清缩略图缓存）
  var onHide: () -> Void = {}

  private let watcher = DockWatcher()
  private let switcher = SwitcherWatcher()
  /// 现在弹着的是跟着 ⌘Tab 切换器的那一块（不按鼠标位置收，切换器收起就收）
  private var fromSwitcher = false
  private let lister = DockWindows()
  private let shots = WindowShots()
  /// 点前台 App 的图标就收起它（issue #75，设置里打开才听）
  private let click = DockClick()
  /// 探针在屏上量面板时直接填它（DockPreviewProbeTests/memory()）
  let model = DockPreviewModel()
  private var panel: NSPanel?
  private var host: PreviewHost?
  /// 正在预览的：哪个 App、哪个图标（位置是程序坞停稳之后的）、哪块屏（nil = 收着）
  private var shown: (app: NSRunningApplication, item: DockWatcher.Item, screen: NSScreen)?
  /// 等着出现 / 换过去的那一下（新的到来就作废旧的）
  private var pendingShow: Task<Void, Never>?
  /// 鼠标停着、还没换过去的那个 App 图标（等 switchDelay 的这段时间它也算「在附近」，面板不收）
  private var pendingItem: DockWatcher.Item?
  /// 上一次换 App 的时刻：0.3 秒内连着换的不做交叉淡变
  private var lastSwitch: TimeInterval = 0
  private var capturing: Task<Void, Never>?
  /// capturing 截的是哪一份、面板上显示着哪一份（Prepared.token）：截到的图只顶到显示着的那一份上
  private var capturingToken = 0
  private var shownToken = 0
  private var preparations = 0
  /// 弹着时看鼠标在哪的定时器（收着时不跑）
  private var watch: Timer?
  private var linger = DockPreviewLayout.Linger()
  private var clickMonitors: [Any] = []
  /// 弹着时盯着切桌面（收着时不盯）
  private var spaceObserver: NSObjectProtocol?
  /// 点了程序坞图标（或别处）收起之后，程序坞可能对着同一个图标再报一次选中：鼠标离开那个图标之前不再弹（Item.identity）
  private var dismissed: String?
  /// 图标的 URL → bundle id（路径经过符号链接时按它配进程；读一次 Info.plist 就记下）
  private var bundleIDs: [URL: String] = [:]
  /// App 的路径 → 包里的名字（⌘Tab 切换器按标题配 App 用；读一次 Info.plist 就记下）
  private var appNames: [URL: [String]] = [:]

  /// 收着时停多久才弹（纯函数配单测）：设置 › 程序坞预览「停多久再弹出」（Prefs.dockPreviewDelay，毫秒），认不出的值按 400。
  /// 原来定死 0.2 秒（同 DockDoor 的默认），2026-11-06 用户嫌往程序坞点 App 时一路冒预览，要「悬停一下再出」：
  /// 默认 0.4 秒（系统任务栏缩略图的默认也是 0.4 秒），能改成 0.2–1 秒
  static func showDelay(_ stored: Int) -> Duration {
    .milliseconds(Prefs.dockPreviewDelayChoices.contains(stored) ? stored : 400)
  }
  /// 弹着时换到别的图标要停稳多久：路过的图标不换（不列窗口、不重排、不淡变）
  static let switchDelay: Duration = .milliseconds(80)
  /// 两次换 App 隔得比这短就不做交叉淡变（Whisker §1：连发瞬时），不然几段淡变叠在一起
  static let crossfadeGap: TimeInterval = 0.3
  static let watchInterval: TimeInterval = 0.1
  /// 等程序坞滑完时多久看一次图标的位置（读一次约 0.03 毫秒，2026-12-25 本机），和到点前多早开始看
  static let settleStep: TimeInterval = 0.016
  static let settleLead: TimeInterval = 0.04
  /// 到点以后最多再等程序坞滑这么久（正常约 0.3 秒滑完，用 defaults 调慢了的也够）
  static let settleLimit: TimeInterval = 1.5

  /// 列好、排好、等着弹的一份：收着时停稳一半就备好、开始截图，到点弹出来时图多半已经截到了
  private struct Prepared {
    let token: Int
    let target: NSRunningApplication
    let item: DockWatcher.Item
    let screen: NSScreen
    let edge: DockPreviewLayout.Edge
    let showsThumbnails: Bool
    let plan: DockPreviewLayout.Plan
    let frame: NSRect
    /// 列出来的全部；windows 是排得下的那几扇（和 plan.thumbs 一一对应）
    let listed: [DockWindow]
    var windows: [DockWindow] { Array(listed.prefix(plan.thumbs.count)) }
  }

  init() {
    model.onOpen = { [unowned self] in open($0) }
    model.onClose = { [unowned self] in close($0) }
    model.onMinimize = { [unowned self] in minimize($0) }
    // 没有屏幕录制授权时底下那行（U12③）：去授权（没请求过弹系统框，请求过了打开系统设置那一页），面板收起
    model.onGrant = { [unowned self] in
      Permissions.grant(.screenRecording)
      hide(animated: true)
    }
    click.hovered = { [unowned self] in watcher.current }
    click.app = { [unowned self] url in
      // 同一个 App 开着几份（open -n）：分不清点的图标是哪一份的，收起不管、照系统原样（对标排查 dock-A4）。
      // ponytail: 悬停的卡片仍只列第一份的窗口；要都列得让预览同时挂几个进程
      runningApp(at: url).flatMap { app in
        let copies = NSWorkspace.shared.runningApplications.filter {
          $0.activationPolicy == .regular && $0.bundleURL == app.bundleURL
        }
        return copies.count > 1 ? nil : app
      }
    }
  }

  /// 起：挂上程序坞。没有辅助功能授权时这一下挂不上，之后程序坞那边每 5 秒体检时接着试（授权了就挂上）
  func start() {
    WindowServer.prepare()
    watcher.onChange = { [unowned self] in dockChanged($0) }
    watcher.start()
    switcher.onChange = { [unowned self] in switcherChanged($0) }
    switcher.start()
    click.start()
  }

  /// 停：摘掉程序坞、收起，缩略图缓存和面板跟着还（关掉功能 = 占着的都放掉；R10：原来面板留到退出）
  func stop() {
    watcher.stop()
    switcher.stop()
    click.stop()
    hide(animated: false)
    reclaim()
  }

  /// 空闲回收：丢掉缩略图缓存；收着时整块面板也放掉（下次弹时再建）。照 NoteDeck.releasePanel 的写法：
  /// 先拿到局部变量、属性置空，再拆
  func reclaim() {
    shots.clear()
    guard shown == nil, let old = panel else { return }
    panel = nil
    host = nil
    old.orderOut(nil)
    old.contentView = nil
    old.close()
  }

  // MARK: 什么时候弹

  private func dockChanged(_ item: DockWatcher.Item?) {
    // ⌘Tab 切换器开着时归它管（鼠标顺路划过程序坞别打断）
    guard !switcher.isActive else { return }
    // 设置里关了「停在图标上时弹出」（2026-12-14：只用窗口切换器的人）：每次现读，弹着时关掉的由 watch 按鼠标位置收
    guard UserDefaults.standard.bool(forKey: Prefs.dockPreviewHover) else { return }
    pendingShow?.cancel()
    // 离开了程序坞、停在不是 App 的图标上：收不收由 watch 按鼠标在哪定
    pendingItem = nil
    // 收着时为上一个图标备好的截图还没用上就换走了：别截了
    if shown == nil { capturing?.cancel() }
    guard let item else {
      dismissed = nil
      return
    }
    if item.identity != dismissed { dismissed = nil }
    // 按着鼠标（拖东西经过程序坞）不弹；没开着的 App 不弹（最小化的那一格到列窗口时才配是哪扇，路过的不配）
    guard dismissed == nil, NSEvent.pressedMouseButtons == 0,
      item.minimizedWindow || runningApp(at: item.bundleURL) != nil
    else { return }
    // 收着时停 0.4 秒（设置里能改）才弹；弹着时停稳 80 毫秒才换：快速划过去的图标一个都不列、不画
    pendingItem = item
    let opening = shown == nil
    let start = CACurrentMediaTime()
    let delay = Self.showDelay(UserDefaults.standard.integer(forKey: Prefs.dockPreviewDelay))
    // 等的这段时间里按过鼠标（点这个图标切 App、按住开始拖、右键开程序坞的菜单）：不弹，鼠标离开这个图标之前也不再弹
    // （同 DockDoor 按下就取消；弹着时的点击归 watchClicks 管，等的时候原来没人管，照样弹出来盖在刚切过来的 App 上）。
    // 点了的 App 正忙着把窗口拿到前面，这时也别去列它的窗口（辅助功能可能卡到超时）
    let clicked = {
      NSEvent.pressedMouseButtons != 0 || Self.secondsSinceClick() < CACurrentMediaTime() - start
    }
    let due = start + (opening ? delay : Self.switchDelay) / .seconds(1)
    pendingShow = Task { [weak self] in
      var prepared: Prepared?
      if opening {
        // 收着时停稳一半就列窗口、开始截图（路过的图标停不到这么久，不列），到点弹出来时图多半已经在了
        try? await Task.sleep(for: delay / 2)
        guard !Task.isCancelled, let self else { return }
        guard !clicked() else {
          self.pendingItem = nil
          self.dismissed = item.identity
          return
        }
        prepared = self.prepare(item)
        if let prepared, prepared.showsThumbnails { self.capture(prepared) }
      }
      // 停够了，还要等程序坞滑完（自动隐藏、全屏 App 里推出来的）：滑到一半的位置不能用
      let rest = await self?.settled(item, since: start, due: due)
      guard !Task.isCancelled, let self else { return }
      self.pendingItem = nil
      if clicked() {
        if self.shown == nil { self.capturing?.cancel() }
        self.dismissed = item.identity
        return
      }
      guard let (frame, screen) = rest,
        self.stays(on: frame, screen: screen.frame, opening: opening)
      else {
        if self.shown == nil { self.capturing?.cancel() }
        return
      }
      var item = item
      item.frame = frame
      guard let prepared = opening ? prepared : self.prepare(item) else {
        return self.hide(animated: true)
      }
      self.present(self.placed(prepared, at: item, on: screen))
    }
  }

  /// 到点时鼠标还停在图标上才弹、才换。收着时是等的这段时间里挪走了，自动隐藏的程序坞正往回滑；弹着时是从图标往上挪进
  /// 面板，程序坞的选中顺路落到了旁边的图标上（E22③）。收着时放宽到 8 点：停在图标外面那圈程序坞的底上也算
  private func stays(on frame: CGRect, screen: CGRect, opening: Bool) -> Bool {
    let (mouse, edge) = (NSEvent.mouseLocation, Self.dockEdge())
    guard !opening, let panel else {
      return DockPreviewLayout.hovers(mouse, over: frame, edge: edge, screen: screen, slack: 8)
    }
    return DockPreviewLayout.switches(
      mouse: mouse, pending: frame, panel: panel.frame, edge: edge, screen: screen)
  }

  /// 等到 due，而且程序坞滑完了（DockPreviewLayout.Settling），返回图标停稳后的框和它在哪块屏。程序坞本来就停着时正好在 due
  /// 返回，不多等。取消了、鼠标挪进弹着的面板了、程序坞又缩回去了（一直没露出来）是 nil。面板的位置只从这里给的框算
  private func settled(_ item: DockWatcher.Item, since start: TimeInterval, due: TimeInterval) async
    -> (CGRect, NSScreen)?
  {
    let edge = Self.dockEdge()
    guard let first = Self.mouseScreen() else { return nil }
    var settling = DockPreviewLayout.Settling(
      reveal: DockPreviewLayout.reveal(of: item.frame, edge: edge, screen: first.frame), now: start)
    let wait = due - Self.settleLead - CACurrentMediaTime()
    if wait > 0 { try? await Task.sleep(for: .seconds(wait)) }
    while !Task.isCancelled, let screen = Self.mouseScreen() {
      if shown != nil, let panel, panel.frame.contains(NSEvent.mouseLocation) { return nil }
      let frame = Self.live(item)
      let now = CACurrentMediaTime()
      let isShown = DockPreviewLayout.isShown(frame, edge: edge, screen: screen.frame)
      let still = settling.update(
        reveal: DockPreviewLayout.reveal(of: frame, edge: edge, screen: screen.frame),
        isShown: isShown, now: now)
      if now >= due + Self.settleLimit { return isShown ? (frame, screen) : nil }
      if now >= due, still { return (frame, screen) }
      try? await Task.sleep(
        for: .seconds(now < due ? min(Self.settleStep, due - now) : Self.settleStep))
    }
    return nil
  }

  /// 图标现在的框（读不到时用收到通知那一刻的）
  private static func live(_ item: DockWatcher.Item) -> CGRect {
    DockWatcher.currentFrame(of: item) ?? item.frame
  }

  /// 鼠标所在的屏 = 停着的程序坞图标所在的屏。不按图标的框认：还没滑出来时它在屏幕外，上下叠着的屏会认成下面那块
  private static func mouseScreen() -> NSScreen? {
    screen(for: CGRect(origin: NSEvent.mouseLocation, size: .zero))
  }

  private static func screen(for frame: CGRect) -> NSScreen? {
    let screens = NSScreen.screens
    return DockPreviewLayout.screenIndex(for: frame, in: screens.map(\.frame)).map { screens[$0] }
  }

  /// ⌘Tab 切换器选中的 App 变了（nil = 切换器收起）：停稳 switchDelay 就在切换器上方弹 / 换（拍板 C3），
  /// 收着时也不等「停多久再弹出」那一档；没窗口的 App 收起
  private func switcherChanged(_ selection: SwitcherWatcher.Selection?) {
    pendingShow?.cancel()
    pendingItem = nil
    guard let selection else {
      if fromSwitcher { hide(animated: true) }
      return
    }
    // 有 AXURL 按它配（旧系统），没有按标题配（macOS 27：切换器的项只有标题）
    guard
      let target = runningApp(at: selection.bundleURL) ?? runningApp(titled: selection.title)
    else {
      if fromSwitcher { hide(animated: true) }
      return
    }
    // 不带辅助功能对象：位置就是切换器那一排，它出来就停在那儿、不滑（不用等 settled）
    let item = DockWatcher.Item(
      title: "", bundleURL: selection.bundleURL,
      frame: DockPreviewLayout.switcherAnchor(selection.listFrame), element: nil)
    pendingShow = Task { [weak self] in
      try? await Task.sleep(for: Self.switchDelay)
      guard !Task.isCancelled, let self else { return }
      guard let prepared = self.prepare(target, at: item, edge: .bottom) else {
        return self.hide(animated: true)
      }
      self.fromSwitcher = true
      self.present(prepared)
    }
  }

  /// 标题是 title 的那个开着的普通 App（⌘Tab 切换器的项在 macOS 27 上没有 AXURL，2026-11-06 本机探针）：
  /// 切换器写的不一定是界面上的名字（中文系统里标题是「DingTalk」「WeChat」，显示名是钉钉、微信），所以显示名、
  /// 包里的 CFBundleDisplayName / CFBundleName、.app 的文件名哪个对上都算；包里的名字按 App 的路径记下
  private func runningApp(titled title: String) -> NSRunningApplication? {
    guard !title.isEmpty else { return nil }
    return NSWorkspace.shared.runningApplications.first { app in
      guard app.activationPolicy == .regular else { return false }
      let url = app.bundleURL
      if let url, appNames[url] == nil {
        appNames[url] = Self.names(
          // 按网址读 Info.plist，不建 Bundle（T3：Bundle(url:) 会常驻一份）
          localizedName: nil,
          info: CFBundleCopyInfoDictionaryForURL(url as CFURL) as? [String: Any],
          url: url)
      }
      let names = [app.localizedName].compactMap(\.self) + (url.flatMap { appNames[$0] } ?? [])
      return names.contains(title)
    }
  }

  /// 一个 App 能被切换器叫成什么（纯函数，配单测）：显示名、CFBundleDisplayName、CFBundleName、.app 的文件名
  nonisolated static func names(localizedName: String?, info: [String: Any]?, url: URL?)
    -> [String]
  {
    let candidates: [String?] = [
      localizedName, info?["CFBundleDisplayName"] as? String, info?["CFBundleName"] as? String,
      url?.deletingPathExtension().lastPathComponent,
    ]
    return candidates.compactMap { $0?.isEmpty == false ? $0 : nil }
  }

  /// 离上一次按下鼠标（左键、右键、别的键）过了几秒
  private static func secondsSinceClick() -> TimeInterval {
    let types: [CGEventType] = [.leftMouseDown, .rightMouseDown, .otherMouseDown]
    return types.map {
      CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: $0)
    }.min() ?? .infinity
  }

  /// 程序坞图标指向的那个开着的 App：先按路径配（不碰磁盘），配不上再按 bundle id（/Applications/Safari.app 是指向别处的
  /// 链接，两边路径不一样；bundle id 读一次 Info.plist 就记下）。每路过一个图标都要配一次，所以不逐个解开所有 App 的链接
  private func runningApp(at url: URL?) -> NSRunningApplication? {
    guard let url else { return nil }
    let path = url.standardizedFileURL
    let apps = NSWorkspace.shared.runningApplications
    if let match = apps.first(where: { $0.bundleURL?.standardizedFileURL == path }) {
      return match
    }
    if bundleIDs[url] == nil { bundleIDs[url] = AppCatalog.bundleID(at: url.path) }
    guard let id = bundleIDs[url] else { return nil }
    return apps.first { $0.bundleIdentifier == id }
  }

  // MARK: 弹出、换、收

  /// 程序坞上停着的那一格：App 图标列它的全部窗口；最小化的窗口那一格只列那一扇（全表里叫这个名字的唯一一扇，
  /// 列出来核对确实是最小化的），配不上就是 nil
  private func prepare(_ item: DockWatcher.Item) -> Prepared? {
    guard item.minimizedWindow else {
      return runningApp(at: item.bundleURL).flatMap { prepare($0, at: item) }
    }
    let candidates = DockWindows.minimizedCandidates(titled: item.title)
    guard
      let window = DockWindows.minimizedWindow(
        among: candidates,
        minimized: { [lister] pid in
          guard let app = NSRunningApplication(processIdentifier: pid) else { return [] }
          return Set(lister.list(app).filter { $0.state == .minimized }.map(\.id))
        }),
      let target = NSRunningApplication(processIdentifier: window.pid)
    else { return nil }
    return prepare(target, at: item, only: window.id)
  }

  /// 列窗口（主线程，中位约 20 ms）、排好。没窗口、找不到屏、别的功能占着屏幕时是 nil
  /// edge：程序坞在哪一边（nil = 照系统设置读）；⌘Tab 切换器的面板一律按「在下面」摆。only：只要这一扇、而且得是最小化的
  private func prepare(
    _ target: NSRunningApplication, at item: DockWatcher.Item, edge: DockPreviewLayout.Edge? = nil,
    only: CGWindowID? = nil
  ) -> Prepared? {
    guard !isSuppressed() else { return nil }
    var windows = lister.list(target)
    if let only { windows = windows.filter { $0.id == only && $0.state == .minimized } }
    guard !windows.isEmpty,
      let screen = item.element == nil ? Self.screen(for: item.frame) : Self.mouseScreen()
    else { return nil }
    let edge = edge ?? Self.dockEdge()
    let showsThumbnails = Permissions.isScreenRecordingAllowed
    let (plan, frame) = layout(
      windows, item: item, edge: edge, screen: screen, compact: !showsThumbnails)
    preparations += 1
    return Prepared(
      token: preparations, target: target, item: item, screen: screen, edge: edge,
      showsThumbnails: showsThumbnails, plan: plan, frame: frame, listed: windows)
  }

  /// 备好的那份按图标停稳后的框重新排、摆（不重列）：收着时是停稳一半就备的，那时程序坞可能还在滑
  private func placed(_ prepared: Prepared, at item: DockWatcher.Item, on screen: NSScreen)
    -> Prepared
  {
    guard item.frame != prepared.item.frame || screen != prepared.screen else { return prepared }
    let (plan, frame) = layout(
      prepared.listed, item: item, edge: prepared.edge, screen: screen,
      compact: !prepared.showsThumbnails)
    return Prepared(
      token: prepared.token, target: prepared.target, item: item, screen: screen,
      edge: prepared.edge, showsThumbnails: prepared.showsThumbnails, plan: plan, frame: frame,
      listed: prepared.listed)
  }

  private func present(_ prepared: Prepared) {
    guard !isSuppressed() else { return hide(animated: false) }
    Log.dockPreview.info(
      "弹出：\(prepared.target.bundleIdentifier ?? "-") · \(prepared.plan.thumbs.count) 扇\(prepared.showsThumbnails ? "" : " · 不画缩略图")"
    )
    let target = prepared.target
    let (plan, frame, edge) = (prepared.plan, prepared.frame, prepared.edge)
    let listed = prepared.windows
    let showsThumbnails = prepared.showsThumbnails
    // 同一格（同一个 App 图标、同一格最小化的窗口）才算没换：App 图标和它最小化的那一格之间换照样交叉淡变
    let sameApp =
      shown?.app.processIdentifier == target.processIdentifier
      && shown?.item.identity == prepared.item.identity
    let panel = self.panel ?? makePanel()
    let switching = shown != nil && panel.isVisible
    shown = (target, prepared.item, prepared.screen)
    shownToken = prepared.token
    linger = DockPreviewLayout.Linger()

    let update = {
      self.model.appName = target.localizedName ?? ""
      self.model.appIcon = target.icon
      self.model.windows = listed
      // 没有屏幕录制授权（撤销过）时别拿缓存里的旧图
      self.model.images =
        showsThumbnails ? listed.reduce(into: [:]) { $0[$1.id] = self.shots.cached($1.id) } : [:]
      self.model.closable = Set(listed.filter(self.lister.canClose).map(\.id))
      self.model.plan = plan
      self.model.edge = edge
      self.model.showsThumbnails = showsThumbnails
      if !sameApp { self.model.generation += 1 }
    }
    let reduced = Style.reduceMotion
    let now = CACurrentMediaTime()
    let quick = now - lastSwitch < Self.crossfadeGap
    if !sameApp { lastSwitch = now }
    if switching {
      // 连着换的直接换内容（不叠几段淡变），面板照样滑过去
      if quick || sameApp {
        update()
      } else {
        withAnimation(Style.Motion.settle.animation(reduced: reduced)) { update() }
      }
      move(panel, to: frame, animated: !reduced)
    } else {
      update()
      panel.setFrame(frame, display: false)
      if panel.isVisible {
        // 还在淡出（刚收、马上又叫出来）：不再淡入，直接不透明（Whisker §4 面板进出）
        NSAnimationContext.runAnimationGroup { context in
          context.duration = 0
          panel.animator().alphaValue = 1
        }
      } else {
        // 直接出现、不淡入（同系统菜单）：淡入那 0.12 秒里程序坞自己的名字提示会从半透明的面板里透出来
        host?.layoutSubtreeIfNeeded()
        panel.alphaValue = 1
        panel.orderFrontRegardless()
        animateIn(edge: edge, reduced: reduced)
      }
      startWatching()
    }
    // 停稳一半时已经开始截这一份的就接着截，不重来
    let capturingThis = capturingToken == prepared.token && capturing?.isCancelled == false
    if showsThumbnails, !capturingThis { capture(prepared) }
  }

  /// 排好、算出面板的帧（夹进这块屏）
  private func layout(
    _ windows: [DockWindow], item: DockWatcher.Item, edge: DockPreviewLayout.Edge, screen: NSScreen,
    compact: Bool
  ) -> (DockPreviewLayout.Plan, NSRect) {
    let room = DockPreviewLayout.room(
      item: item.frame, edge: edge, screen: screen.frame, visible: screen.visibleFrame)
    let plan = DockPreviewLayout.plan(
      windows.map(\.size), edge: edge, along: room.along, across: room.across, compact: compact,
      minimumWidth: DockPreviewLayout.labelWidth(item.title))
    let origin = DockPreviewLayout.origin(
      panel: plan.panel, item: item.frame, edge: edge, screen: screen.frame,
      visible: screen.visibleFrame)
    return (plan, NSRect(origin: origin, size: plan.panel))
  }

  /// 入场：窗口已经直接不透明（不淡入，见 present），内容从图标那边错开 6 点弹回（弹簧 0.24 / 0.12；剪贴板、启动器那些面板 2026-12-21 起已经不下落，这里是从程序坞那边出来，留着），
  /// 材质本身不动；减弱动态效果时直接出现、不动
  private func animateIn(edge: DockPreviewLayout.Edge, reduced: Bool) {
    guard !reduced, let layer = host?.layer else { return }
    // AppKit 图层 y 向上：程序坞在下面时从下方 6 点升上来，在左右两边时从那一侧出来
    guard
      let rise = Style.Motion.settle.caAnimation(
        keyPath: edge.isHorizontal ? "transform.translation.y" : "transform.translation.x",
        reduced: false, bounce: 0.12) as? CABasicAnimation
    else { return }
    rise.fromValue = edge == .right ? 6 : -6
    rise.toValue = 0
    layer.add(rise, forKey: "enter")
  }

  /// 换图标、关掉一扇后面板滑到新位置、改尺寸：glide 的真弹簧（2026-12-09 设置焕新 B4，原来是贝塞尔近似），
  /// 指针在程序坞上一路划过去时中途换目标接着速度。内容铺满宿主，大小只跟着窗口走，不另走一条曲线
  private func move(_ panel: NSPanel, to frame: NSRect, animated: Bool) {
    panel.animateFrame(frame, with: animated ? Style.Motion.glide.curve : nil) {
      panel.invalidateShadow()
    }
  }

  /// 一张张当场截（主线程外缩小），截到的进缓存；这一份正显示着就顶到卡片上，晚到的淡入（原来一张张蹦出来）。
  /// 收着时停稳一半就开始截（还没显示，只进缓存，弹出时从缓存取）；换了一份、收起了就停
  private func capture(_ prepared: Prepared) {
    capturing?.cancel()
    capturingToken = prepared.token
    let scale = prepared.screen.backingScaleFactor
    capturing = Task { [weak self] in
      for (window, thumb) in zip(prepared.windows, prepared.plan.thumbs) {
        guard let self, !Task.isCancelled else { return }
        let box = CGSize(width: thumb.width * scale, height: thumb.height * scale)
        guard let image = await self.shots.shoot(window, maxPixels: box) else { continue }
        guard !Task.isCancelled else { return }
        // 刚截过的（WindowShots.fresh）就是弹出时顶上的那张：不再赋一遍，免得每张卡片白重画
        guard self.shownToken == prepared.token, self.model.images[window.id] !== image else {
          continue
        }
        withAnimation(.easeOut(duration: Style.fadeIn)) { self.model.images[window.id] = image }
      }
    }
  }

  func hide(animated: Bool) {
    pendingShow?.cancel()
    pendingItem = nil
    capturing?.cancel()
    stopWatching()
    shown = nil
    fromSwitcher = false
    guard let panel, panel.isVisible else { return clearContent() }
    onHide()
    guard animated, !Style.reduceMotion else {
      panel.orderOut(nil)
      return clearContent()
    }
    NSAnimationContext.runAnimationGroup { context in
      context.duration = Style.fadeOut
      context.timingFunction = CAMediaTimingFunction(name: .easeIn)
      panel.animator().alphaValue = 0
    } completionHandler: { [weak self] in
      MainActor.assumeIsolated {
        // 淡的时候又弹出来了就别收
        guard let self, self.shown == nil else { return }
        panel.orderOut(nil)
        self.clearContent()
      }
    }
  }

  private func clearContent() {
    model.windows = []
    model.images = [:]
    model.closable = []
  }

  // MARK: 弹着时

  /// 每 0.1 秒：别的功能来了就收；鼠标离开面板、图标和中间那道缝 0.3 秒就收
  private func startWatching() {
    guard watch == nil else { return }
    let timer = Timer(timeInterval: Self.watchInterval, repeats: true) { [weak self] _ in
      MainActor.assumeIsolated { self?.check() }
    }
    RunLoop.main.add(timer, forMode: .common)
    watch = timer
    watchClicks()
    // 切到别的桌面（触控板横扫、⌃← →、点了别的桌面上的窗口）就收：鼠标还停在面板那块，按位置判断一直算「在附近」，
    // 不收回到原来的桌面时它还在（2026-10-23 用户手测报的）。面板只属于弹出时的那个桌面（makePanel 的
    // moveToActiveSpace），切的时候跟着旧桌面一起滑走，这个通知到的时候（切换动画走完）新桌面上本来就没有它
    spaceObserver = NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.activeSpaceDidChangeNotification, object: nil, queue: .main
    ) { [weak self] _ in
      MainActor.assumeIsolated { self?.hide(animated: false) }
    }
  }

  private func stopWatching() {
    watch?.invalidate()
    watch = nil
    linger = DockPreviewLayout.Linger()
    for monitor in clickMonitors { NSEvent.removeMonitor(monitor) }
    clickMonitors = []
    if let spaceObserver { NSWorkspace.shared.notificationCenter.removeObserver(spaceObserver) }
    spaceObserver = nil
  }

  private func check() {
    guard let shown, let panel else { return stopWatching() }
    if isSuppressed() { return hide(animated: false) }
    // 跟着 ⌘Tab 切换器的：切换器开着就留着，收起由 switcherChanged(nil) 管
    if fromSwitcher { return }
    let inside = DockPreviewLayout.keepsOpen(
      mouse: NSEvent.mouseLocation, panel: panel.frame, item: Self.live(shown.item),
      edge: model.edge, screen: shown.screen.frame, pending: pendingItem.map(Self.live))
    if linger.update(inside: inside, now: CACurrentMediaTime()) { hide(animated: true) }
  }

  /// 弹着时点了面板以外的任何地方（别的 App、程序坞的图标、本 App 自己的别的窗口）就收；点那个图标收起的，
  /// 鼠标离开它之前不再弹
  private func watchClicks() {
    let mask: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown, .otherMouseDown]
    let global = NSEvent.addGlobalMonitorForEvents(matching: mask) { [weak self] _ in
      MainActor.assumeIsolated { self?.clickedOutside() }
    }
    let local = NSEvent.addLocalMonitorForEvents(matching: mask) { [weak self] event in
      MainActor.assumeIsolated {
        if let self, event.window !== self.panel { self.clickedOutside() }
      }
      return event
    }
    clickMonitors = [global, local].compactMap { $0 }
  }

  private func clickedOutside() {
    dismissed = shown?.item.identity
    hide(animated: false)
  }

  // MARK: 点了

  private func open(_ window: DockWindow) {
    // 换 App 交叉淡变时点到的可能是旧那排的卡片：不是现在列着的就不理
    guard let shown, model.windows.contains(where: { $0.id == window.id }) else { return }
    // 从 ⌘Tab 弹出来的：先让系统的切换器收起（不然松开 ⌘ 时它再切一次 App）
    if fromSwitcher { SwitcherWatcher.dismissSystemSwitcher() }
    lister.focus(window, of: shown.app)
    hide(animated: false)
  }

  /// 卡片上的「最小化」（X15）：最小化那扇窗口，卡片留着、角标换成「已最小化」（再点就是还原、切过去）
  private func minimize(_ window: DockWindow) {
    guard let index = model.windows.firstIndex(where: { $0.id == window.id }),
      window.state == .shown, lister.minimize(window)
    else { return }
    model.windows[index] = DockWindow(
      id: window.id, title: window.title, state: .minimized, size: window.size, frame: window.frame)
  }

  private func close(_ window: DockWindow) {
    guard let shown, let panel, model.windows.contains(where: { $0.id == window.id }),
      lister.close(window)
    else { return }
    // 关掉的先拿掉（App 要是弹「要不要存」，那扇其实还在，下次停上去再列出来）；按同一个图标重新排、夹进屏幕
    let windows = model.windows.filter { $0.id != window.id }
    guard !windows.isEmpty else { return hide(animated: true) }
    let (plan, frame) = layout(
      windows, item: shown.item, edge: model.edge, screen: shown.screen,
      compact: !model.showsThumbnails)
    withAnimation(Style.Motion.settle.animation()) {
      model.windows = Array(windows.prefix(plan.thumbs.count))
      model.plan = plan
    }
    move(panel, to: frame, animated: !Style.reduceMotion)
  }

  // MARK: 窗口

  /// 探针也用（屏上量面板占多少）
  func makePanel() -> NSPanel {
    let panel = NSPanel(
      contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: true)
    panel.hidesOnDeactivate = false
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = true
    panel.level = .statusBar
    // 截图拍得进冻结帧（冻结完才收，AppDelegate.closeAfterFreeze）、录屏照样录（2026-12-14 用户）
    panel.identifier = ScreenCapture.captureMark
    // 不用 canJoinAllSpaces：那样切桌面时面板会被带到新桌面上，等切完收到通知再收就闪一下（2026-10-23 手测报的）。
    // moveToActiveSpace：每次 orderFront 挪到当前桌面；fullScreenAuxiliary：全屏 App 的桌面上程序坞滑出来时也能弹
    panel.collectionBehavior = [.moveToActiveSpace, .fullScreenAuxiliary, .ignoresCycle]
    panel.animationBehavior = .none
    panel.isReleasedWhenClosed = false
    panel.becomesKeyOnlyIfNeeded = true
    let (root, background) = OverlayPanel.makeBackground()
    let host = PreviewHost(rootView: DockPreviewView(model: model))
    host.sizingOptions = []
    host.wantsLayer = true  // 入场的错开弹回动在它的图层上
    host.frame = background.bounds
    host.autoresizingMask = [.width, .height]
    background.addSubview(host)
    panel.contentView = root
    self.panel = panel
    self.host = host
    return panel
  }

  /// 程序坞在哪一边（系统设置 › 桌面与程序坞「在屏幕上的位置」，存在 com.apple.dock 的 orientation）
  private static func dockEdge() -> DockPreviewLayout.Edge {
    DockPreviewLayout.Edge(
      orientation: UserDefaults.standard.persistentDomain(forName: DockWatcher.bundleID)?[
        "orientation"] as? String)
  }
}

/// 面板的宿主：第一下点击就给（本 App 不激活，面板永不当 key）
private final class PreviewHost: NSHostingView<DockPreviewView> {
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
