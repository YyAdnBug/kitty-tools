// 菜单栏收纳读别的 App 在菜单栏上的图标（PLAN §10「菜单栏收纳」）：谁有图标、有几个，和「此刻有没有菜单开着」。
// - 有没有图标：辅助功能读每个 App 的 AXExtrasMenuBar（收着的 App 照样在，位置是旧的；27.0.1 实测第一次问一个 App 20–60 ms、
//   Chrome 一个能卡到超时），所以在主线程外问（mac-native §3 @concurrent「AX 读」那一类），每个 App 0.25 s、整次 3 s 封顶，
//   只收值类型、交回值类型。没有辅助功能授权时什么都读不到（交回空的）。
// - 有没有菜单开着：窗口列表里有没有弹出菜单那一层（101）的窗口——只读层级和属主，不要授权（同 SnippetExpander 看候选窗）。
//   自动收回前看一眼：用户正在点某个刚露出来的图标的菜单时不收。
// - **主线程外不问本 App 自己的元素**（2026-12-11，0.11.0 测试包日志里一串 NSMenu.m:1660 断言）：同一个进程的辅助功能请求不走
//   进程间，在调用的那条线程上直接由 AppKit 答，后台线程上就碰了 NSMenu / 视图。前台是 Kitty 自己（设置窗开着）时 appMenus 交回空的
//   （同 AppShortcuts），它的菜单标题由 ownMenus 在主线程读（2026-12-18：Kitty 在前台时点菜单栏也要认得出空白处）；
//   读系统菜单栏那一路走到 Kitty 自己的图标就停（它们不是系统图标）。

import AppKit
import Carbon.HIToolbox

nonisolated enum MenuBarItems {
  /// 一个在菜单栏上有图标的 App
  struct App: Sendable, Equatable, Identifiable {
    let bundleID: String
    let name: String
    let pid: pid_t
    /// 它在菜单栏上有几个图标（27 上只能整个 App 一起收）
    let count: Int
    /// 装在「应用程序」文件夹外面：收起时系统不认它的放行，总是被藏（27.0.1 实测）
    let outsideApplications: Bool
    /// 每个图标的位置（辅助功能的坐标，左上角为原点；收着的是旧的）：15–26 上算谁被刘海挡住
    var frames: [CGRect] = []
    /// 控制中心托管的系统菜单，序号与 frames 共用同一次排序。
    var extras: [Int: Extra] = [:]
    /// 系统菜单的辅助功能标识（com.apple.menuextra.…），序号同 extras：27 上能单独收的系统图标靠它拆出来、在画着的格子里找它
    var identifiers: [Int: String] = [:]

    var id: String { bundleID }
  }

  /// 只读系统菜单的名称，第三方图标仍用 App 名，避免把动态状态当成标题。
  struct Extra: Sendable, Equatable {
    let name: String
    let symbol: String?
    var resource: LocalizedStringResource?

    private static func named(_ resource: LocalizedStringResource, _ symbol: String) -> Self {
      Self(name: String(localized: resource), symbol: symbol, resource: resource)
    }

    static func resolve(identifier: String?, label: String?) -> Self? {
      let title = label?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
      // 27.3 的写法带连字符（now-playing、screen-mirroring、keyboard-brightness），旧的连着写：去掉连字符一起认
      // （原来只认连着写的，27.3 上正在播放、屏幕镜像都落成灰格子，2026-12-21 用户「有些系统图标还是不会展示」）。
      // 符号照系统自己用的（控制中心可执行文件里的符号名，2026-12-21 本机 27.3 读的）；蓝牙、隔空投送、语音控制、能耗模式
      // 系统用的是私有符号，名字照写，画的时候从系统的符号包里取（systemGlyph）。声音、电池、专注模式在菜单栏上是活的，
      // 画的时候换成此刻的样子（MenuBarLiveIcons）；时钟、天气、能耗模式也是活的，这里是固定的一个
      let key = identifier?.lowercased().replacingOccurrences(of: "com.apple.menuextra.", with: "")
        .replacingOccurrences(of: "-", with: "")
      switch key {
      case "battery": return named("电池", MenuBarLiveIcons.battery)
      case "wifi", "airport": return Self(name: "Wi-Fi", symbol: "wifi")
      case "bluetooth": return named("蓝牙", "bluetooth")
      case "volume", "sound":
        return named("声音", MenuBarLiveIcons.sound)
      case "clock": return named("时钟", "clock")
      case "display": return named("显示器", "display")
      case "focusmode", "focus", "donotdisturb":
        return named("专注模式", MenuBarLiveIcons.focus)
      case "nowplaying": return named("正在播放", "playpause.fill")
      case "screenmirroring", "airplay":
        return named("屏幕镜像", "rectangle.on.rectangle")
      case "airdrop": return named("隔空投送", "airdrop")
      case "controlcenter": return named("控制中心", "switch.2")
      case "spotlight": return named("聚焦", "magnifyingglass")
      case "siri":
        // siri 这个符号 26 起才有（SF Symbols 2025）
        if #available(macOS 26, *) { return Self(name: "Siri", symbol: "siri") }
        return Self(name: "Siri", symbol: "waveform.circle.fill")
      case "accessibilityshortcuts": return named("辅助功能快捷键", "accessibility")
      case "hearing": return named("听觉", "ear")
      case "keyboardbrightness": return named("键盘亮度", "light.max")
      case "energymode":
        return named("能耗模式", "bolt.bottomhalf.filled.striped.horizontal.tophalf")
      case "facetime": return named("FaceTime 通话", "rectangle.inset.filled.and.person.filled")
      case "musicrecognition": return named("音乐识别", "shazam.logo.fill")
      case "timer": return named("计时器", "timer")
      case "user": return named("快速用户切换", "person.crop.circle")
      case "voicecontrol": return named("语音控制", "voice.control")
      case "audiovideo": return named("视频与音频", "video.fill")
      case "com.apple.weather.menu", "weather": return named("天气", "cloud.sun.fill")
      // SystemUIServer 的旧式菜单（/System/Library/CoreServices/Menu Extras）：27.3 上只给描述（「VPN」），
      // 没有自己的 App 图标，不配符号时几格都是一样的灰网格（2026-12-19 用户；Codex 在 codex/menubar-97-98 上做的，并进测试版）
      case "vpn": return Self(name: "VPN", symbol: "network.badge.shield.half.filled")
      case "eject": return named("推出", "eject")
      case "timemachine":
        return named("时间机器", "clock.arrow.trianglehead.counterclockwise.rotate.90")
      default:
        // 旧版有的按钮只给描述，后面还可能带电量、网络名等当前状态。描述跟着系统语言（Menu Extras 里的 zh_CN 写法）
        let normalized = title.lowercased().replacingOccurrences(of: "‑", with: "-")
        let prefixes = [
          ("wi-fi", "wifi"), ("wifi", "wifi"), ("电池", "battery"), ("battery", "battery"),
          ("vpn", "vpn"), ("eject", "eject"), ("推出", "eject"), ("time machine", "timemachine"),
          ("时间机器", "timemachine"),
        ]
        if let match = prefixes.first(where: { normalized.hasPrefix($0.0) }) {
          return resolve(identifier: match.1, label: nil)
        }
        guard !title.isEmpty, title.count <= 40, !title.contains("\n") else { return nil }
        return Self(name: title, symbol: nil)
      }
    }
  }

  /// 当前输入法自己的菜单栏图标（面板里输入法那一格画它）：TIS 读当前输入源的 `kTISPropertyIconImageURL`，只读，
  /// **只能主线程调**（同 SnippetExpander）。苹果自带的键盘布局只给 IconRef、没有这个网址，交回 nil，调用方画键盘符号
  @MainActor static func inputSourceIcon() -> NSImage? {
    guard let source = TISCopyCurrentKeyboardInputSource()?.takeRetainedValue(),
      let raw = TISGetInputSourceProperty(source, kTISPropertyIconImageURL),
      let image = NSImage(contentsOf: Unmanaged<CFURL>.fromOpaque(raw).takeUnretainedValue() as URL)
    else { return nil }
    image.isTemplate = true
    return image
  }

  /// 系统菜单栏用的私有符号 → 取不到时的公开替身。私有的按名字从系统自己的符号包（CoreGlyphsPrivate）里取：
  /// 公开的 Bundle.image(forResource:)、取出来就是系统画菜单栏用的那个（NSSymbolImageRep、模板图），只读、不随 App 带走；
  /// 名字是私有的，以后改名、旧系统上没有就用替身（2026-12-21 用户「缺的图标帮我找一下」，本机 27.3 四个都取得到）
  static let privateGlyphs: [String: String] = [
    "bluetooth": "antenna.radiowaves.left.and.right",
    "airdrop": "dot.radiowaves.up.forward",
    "voice.control": "waveform.and.mic",
    "bolt.bottomhalf.filled.striped.horizontal.tophalf": "bolt.fill",
  ]

  @MainActor private static var glyphCache: [String: NSImage] = [:]

  /// 私有符号按 pointSize、medium 配好的样子；不是私有的、取不到的交回 nil（调用方画公开符号 publicSymbol）
  @MainActor static func systemGlyph(_ name: String, pointSize: CGFloat) -> NSImage? {
    guard privateGlyphs[name] != nil else { return nil }
    let base =
      glyphCache[name]
      ?? Bundle(path: "/System/Library/CoreServices/CoreGlyphsPrivate.bundle")?.image(
        forResource: name)
    guard let base else { return nil }
    glyphCache[name] = base
    return base.withSymbolConfiguration(.init(pointSize: pointSize, weight: .medium))
  }

  /// 能交给 Image(systemName:) 的名字：私有的换成替身
  static func publicSymbol(_ name: String) -> String { privateGlyphs[name] ?? name }

  /// 当前输入法的菜单栏图标，换输入法时跟着换（面板的格子、设置页读它）：第一次读时开始听系统的分布式通知，之后一直听
  /// （只是一个通知，不轮询）。2026-12-21 用户「收起了键盘，切换键盘不会实时更新」：原来画格子时读一次，格子不重画就一直是旧的
  @MainActor @Observable final class InputSourceIcon {
    static let shared = InputSourceIcon()
    private(set) var image = MenuBarItems.inputSourceIcon()
    @ObservationIgnored private var observer: DistributedObserver?

    private init() {
      observer = DistributedObserver(
        .init(kTISNotifySelectedKeyboardInputSourceChanged as String)
      ) { [weak self] in
        self?.image = MenuBarItems.inputSourceIcon()
      }
    }
  }

  /// 要问的一个 App（主线程上从 NSRunningApplication 取好的值）
  struct Candidate: Sendable {
    let bundleID: String
    let name: String
    let pid: pid_t
    let path: String
    /// 苹果自己的进程都按系统菜单认名字和符号（27 上聚焦、Siri、天气各有自己的进程；认不出的照旧画 App 图标）
    var hasSystemLabels: Bool { bundleID.hasPrefix("com.apple.") }
  }

  /// 一个在跑的 App 可能有菜单栏图标：普通 App 和只住在菜单栏里的（accessory）；纯后台的（各种 Web Content、XPC 服务）
  /// 建不了菜单栏图标，输入法、SystemUIServer 例外。白名单只按这些算：纯后台的进程起起落落不用跟着换名单（每换一次系统菜单栏
  /// 要重排一遍）
  @MainActor static func mayShowItems(_ app: NSRunningApplication) -> Bool {
    guard let bundle = app.bundleIdentifier else { return false }
    return app.activationPolicy != .prohibited || MenuBarSections.systemExtras.contains(bundle)
      || background.contains(bundle)
  }

  /// 标成纯后台、菜单栏上却画着图标的（用 Python 之类写的小工具，Hidden Bar #465）：27 上见过一次就记进来，不然收着时白名单不放行它，
  /// 设置和面板里又没有它。启动时从名单里带上见过的
  @MainActor static var background: Set<String> = []

  /// 在跑的、可能有菜单栏图标的 App 的 bundle id（白名单按它算）
  @MainActor static func runningBundles() -> [String] {
    NSWorkspace.shared.runningApplications.filter(mayShowItems).compactMap(\.bundleIdentifier)
  }

  /// 还在这台电脑上：开着，或者系统找得到它、又不在废纸篓里（外接盘上的废纸篓叫 .Trashes）
  @MainActor static func isInstalled(_ bundle: String) -> Bool {
    if !NSRunningApplication.runningApplications(withBundleIdentifier: bundle).isEmpty {
      return true
    }
    guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundle) else {
      return false
    }
    return !url.path.contains("/.Trash")
  }

  /// 在跑的 App 里可能有菜单栏图标的（不问自己）。主线程调
  @MainActor static func candidates() -> [Candidate] {
    let own = ProcessInfo.processInfo.processIdentifier
    return NSWorkspace.shared.runningApplications.compactMap { app in
      guard app.processIdentifier != own, mayShowItems(app), let bundle = app.bundleIdentifier
      else { return nil }
      return Candidate(
        bundleID: bundle, name: app.localizedName ?? bundle, pid: app.processIdentifier,
        path: app.bundleURL?.path ?? "")
    }
  }

  /// 列表可能是一次完整快照，不能把收到通知时正在跑的所有进程都当成刚启动。
  struct Processes {
    private var bundles: [pid_t: String] = [:]

    mutating func update(_ candidates: [Candidate]) -> [Candidate] {
      let previous = bundles
      bundles = Dictionary(
        candidates.map { ($0.pid, $0.bundleID) }, uniquingKeysWith: { first, _ in first })
      return candidates.filter { previous[$0.pid] != $0.bundleID }
    }

    func contains(_ app: App) -> Bool { bundles[app.pid] == app.bundleID }

    /// 搜索、分组、设置都按 bundle id 寻址。同一 App 多开时优先保留已有进程，不能产生重复的格子编号。
    func current(_ found: [App]) -> [App] {
      var seen = Set<String>()
      return found.filter { contains($0) && seen.insert($0.bundleID).inserted }
        .sorted { $0.name.localizedStandardCompare($1.name) == .orderedAscending }
    }
  }

  /// 扫描有总时限。先问控制中心，再问已有图标的进程，避免被排在前面的慢 App 挤掉。
  static func scanOrder(_ candidates: [Candidate], known: [App]) -> [Candidate] {
    let previous = Set(known.map(\.pid))
    func priority(_ app: Candidate) -> Int {
      if app.hasSystemLabels { return 0 }
      return previous.contains(app.pid) ? 1 : 2
    }
    return candidates.sorted { priority($0) < priority($1) }
  }

  /// 哪些在菜单栏上有图标，保留询问顺序，由 Processes.current 在合并多开进程后按名字排序。
  @concurrent static func scan(_ candidates: [Candidate]) async -> [App] {
    await read(candidates).found
  }

  /// silent：没答上来的（忙着、到点了还没问到、没授权）——和「没有图标」不是一回事，不能当它的图标没了。empty：答了、说没有图标的，
  /// 报别的错的也算（27 上都不一定真没有，见 recover；Thaw #1494）
  @concurrent static func read(_ candidates: [Candidate]) async -> (
    found: [App], silent: Set<pid_t>, empty: [Candidate]
  ) {
    guard Permissions.isAccessibilityTrusted else {
      return ([], Set(candidates.map(\.pid)), [])
    }
    let deadline = Date.now.addingTimeInterval(3)
    var found: [App] = []
    var silent: Set<pid_t> = []
    var empty: [Candidate] = []
    for (index, candidate) in candidates.enumerated() {
      guard Date.now < deadline, !Task.isCancelled else {
        silent.formUnion(candidates[index...].map(\.pid))
        break
      }
      let (raw, failure) = copy(AXUIElementCreateApplication(candidate.pid), "AXExtrasMenuBar")
      guard let raw, CFGetTypeID(raw) == AXUIElementGetTypeID() else {
        if failure == .cannotComplete {
          silent.insert(candidate.pid)
        } else {
          empty.append(candidate)
        }
        continue
      }
      let (slots, trouble) = copy(raw as! AXUIElement, kAXChildrenAttribute)
      if trouble == .cannotComplete { silent.insert(candidate.pid) }
      var items = ordered(slots as? [AXUIElement] ?? [])
      // 系统放不下时画的「«」不是谁的图标（标识可能在里面一层，见下）
      if candidate.hasSystemLabels {
        items.removeAll { item in
          ([item.element] + children(item.element).prefix(1)).contains {
            string($0, kAXIdentifierAttribute)?.hasPrefix(overflowIdentifier) == true
          }
        }
      }
      // 有哪个图标的位置没答上来：整个当没答上来。记成没有位置的话，它从设置、面板、搜索里就没了
      guard !items.contains(where: \.busy) else {
        silent.insert(candidate.pid)
        continue
      }
      let frames = items.map(\.frame)
      guard !frames.isEmpty else {
        if trouble != .cannotComplete { empty.append(candidate) }
        continue
      }
      var extras: [Int: Extra] = [:]
      var identifiers: [Int: String] = [:]
      if candidate.hasSystemLabels {
        for (index, item) in items.enumerated() {
          guard Date.now < deadline, !Task.isCancelled else { break }
          // 27.3 的系统菜单栏进程每一格外面包着一层组，名字在里面那个 AXMenuBarItem 上（本机辅助功能实测）
          let element =
            string(item.element, kAXIdentifierAttribute) == nil
              && string(item.element, kAXDescriptionAttribute) == nil
            ? children(item.element).first ?? item.element : item.element
          let identifier = string(element, kAXIdentifierAttribute)
          identifiers[index] = identifier
          extras[index] =
            Extra.resolve(identifier: identifier, label: nil)
            ?? Extra.resolve(identifier: nil, label: string(element, kAXDescriptionAttribute))
            ?? Extra.resolve(identifier: nil, label: string(element, kAXTitleAttribute))
        }
      }
      found.append(
        App(
          bundleID: candidate.bundleID, name: candidate.name, pid: candidate.pid,
          count: frames.count,
          outsideApplications: !MenuBarSections.isInApplications(candidate.path), frames: frames,
          extras: extras, identifiers: identifiers))
    }
    return (found, silent, empty)
  }

  /// 27 上答「没有图标」的（read 的 empty）不一定真没有：被系统收进「«」的（27.3，Thaw #1914）、菜单栏自动隐藏着的（27.2，
  /// Hidden Bar #607）也这么答，当真的话它从设置、面板、搜索里就没了。菜单栏上画着它那一格的、此刻看不出来的（菜单栏没露着、
  /// 正被 Kitty 收着）都照上一次的留着；没见过、却画着一格的补一条。
  /// 收着时才打开的、从没露过面的（parked：名单里记着收起、此刻又没放行它），系统不建它的图标，要等放行一次才有（2026-12-24 用户
  /// 「有些图标在收起里不展示，过一会儿才展示，比如 cc-switch、magpie」；27.3 实测一直答没有，露过面的收着也答得上来）：
  /// 照名单补一条，点它时放出来，系统这时才建。一直没答上来、又没见过的（silent）也一样补：画着它，或者名单里收着它。
  /// ponytail: 补的那条只当它有一个图标（27 上本来就一个 App 一格），下一次答得上来就对了
  static func recover(
    _ empty: [Candidate], silent busy: [Candidate] = [], known: Set<pid_t>, drawn: [Drawn],
    barShown: Bool, concealed: (String) -> Bool, parked: (Candidate) -> Bool
  ) -> (found: [App], silent: Set<pid_t>) {
    var found: [App] = []
    var silent: Set<pid_t> = []
    for app in empty + busy.filter({ !known.contains($0.pid) }) {
      let slot = drawn.first { $0.pid == app.pid }
      if known.contains(app.pid) {
        if slot != nil || !barShown || concealed(app.bundleID) { silent.insert(app.pid) }
      } else if slot != nil || parked(app), !MenuBarSections.systemHosts.contains(app.bundleID) {
        found.append(
          App(
            bundleID: app.bundleID, name: app.name, pid: app.pid, count: 1,
            outsideApplications: !MenuBarSections.isInApplications(app.path),
            frames: slot.map { [$0.frame] } ?? []))
      }
    }
    return (found, silent)
  }

  /// 扫描和按下都按从左到右数，始终把元素和它自己的位置放在一起。busy：位置没答上来（忙着）
  private static func ordered(_ slots: [AXUIElement]) -> [(
    element: AXUIElement, frame: CGRect, busy: Bool
  )] {
    slots.map { slot in
      let place = place(of: slot)
      return (element: slot, frame: place.frame, busy: place.busy)
    }
    .sorted { $0.frame.minX < $1.frame.minX }
  }

  /// 元素的位置和大小（辅助功能的坐标）；读不到的记成零
  private static func frame(_ element: AXUIElement) -> CGRect { place(of: element).frame }

  /// busy：有一样是忙着没答上来的——和本来就没有位置、宽是 0 不是一回事
  private static func place(of element: AXUIElement) -> (frame: CGRect, busy: Bool) {
    var origin = CGPoint.zero
    var size = CGSize.zero
    let position = copy(element, kAXPositionAttribute)
    let extent = copy(element, kAXSizeAttribute)
    if let value = value(position.value) { AXValueGetValue(value, .cgPoint, &origin) }
    if let value = value(extent.value) { AXValueGetValue(value, .cgSize, &size) }
    return (
      CGRect(origin: origin, size: size), [position.error, extent.error].contains(.cannotComplete)
    )
  }

  /// 读一个属性。读之前都给那个元素设 0.25 s 超时：超时按元素记（设在 App 上的管不到它的子元素），卡住的 App 不能等默认的 6 秒
  private static func copy(_ element: AXUIElement, _ attribute: String) -> (
    value: CFTypeRef?, error: AXError
  ) {
    AXUIElementSetMessagingTimeout(element, 0.25)
    var raw: CFTypeRef?
    let error = AXUIElementCopyAttributeValue(element, attribute as CFString, &raw)
    return (error == .success ? raw : nil, error)
  }

  private static func element(_ parent: AXUIElement, _ attribute: String) -> AXUIElement? {
    guard let raw = copy(parent, attribute).value, CFGetTypeID(raw) == AXUIElementGetTypeID()
    else { return nil }
    return (raw as! AXUIElement)
  }

  private static func value(_ raw: CFTypeRef?) -> AXValue? {
    guard let raw, CFGetTypeID(raw) == AXValueGetTypeID() else { return nil }
    return (raw as! AXValue)
  }

  private static func children(_ element: AXUIElement, _ attribute: String = kAXChildrenAttribute)
    -> [AXUIElement]
  {
    copy(element, attribute).value as? [AXUIElement] ?? []
  }

  /// 有刘海的屏上刘海那一块，换成辅助功能的坐标（左上角为原点，以主屏的顶边为 0）
  /// 给了 island：换成它在每块屏上占着的那一块（画出来的刘海、挂着活动时的耳朵、提示，Island.occupiedZone）
  /// toEdge：连刘海左边到屏幕边的那一截（15–26：图标多到整扇挤过了刘海，系统一样不画，那里是 App 的菜单；Hidden Bar #626）
  @MainActor static func notchesInAXSpace(island: Island? = nil, toEdge: Bool = false) -> [CGRect] {
    guard let top = NSScreen.screens.first?.frame.maxY else { return [] }
    return NSScreen.screens.compactMap { screen in
      (island?.occupiedZone(on: screen) ?? Island.notchRect(of: screen)).map {
        let left = toEdge ? screen.frame.minX : $0.minX
        return CGRect(x: left, y: top - $0.maxY, width: $0.maxX - left, height: $0.height)
      }
    }
  }

  /// 系统菜单栏进程画着的一格：主人、位置（辅助功能的坐标）、是不是系统自己的（时钟、电池、Wi‑Fi……）、系统的那几格带它的
  /// 辅助功能标识（com.apple.menuextra.…，同一个进程名下有好几格，按它认是哪一格）
  struct Drawn: Sendable, Equatable {
    let pid: pid_t
    let frame: CGRect
    let system: Bool
    var identifier: String?
  }

  /// 菜单栏上此刻画着的每一格（27：系统菜单栏进程的辅助功能窗口一次读完，第一次约 0.24 s、之后约 5 ms；每块屏一扇窗口，
  /// 每扇里一份）。主线程外，每个元素 0.25 s 超时；agent：系统菜单栏进程
  @concurrent static func drawnItems(agent: pid_t?) async -> [Drawn] {
    guard let agent else { return [] }
    let own = getpid()
    var found: [Drawn] = []
    for slots in bars(of: agent) {
      for slot in slots {
        // 槽里一层层往下，最里面那个元素的进程才是图标的主人（槽本身都属于系统菜单栏进程）；系统项在哪一层带着
        // com.apple.menuextra. 开头的 AXIdentifier。走到本 App 自己的元素就停（文件头）
        var leaf = slot
        var pid = owner(of: slot)
        var identifier = systemIdentifier(slot)
        for _ in 0..<4 where pid != own {
          guard let first = children(leaf).first else { break }
          leaf = first
          pid = owner(of: leaf)
          if pid != own, identifier == nil { identifier = systemIdentifier(leaf) }
        }
        found.append(
          Drawn(
            pid: pid, frame: frame(slot), system: identifier != nil || pid == agent,
            identifier: identifier))
      }
    }
    return found
  }

  /// 系统菜单栏进程画的每一条菜单栏上的格子。一块屏一条——27.3 上别家见过每个空间各一扇窗口、摆在同一个地方，前头还有一扇空的：
  /// 都数进来的话每个图标都有好几份，面板里点哪个都认不准，只会说「放不下」。同一个地方只取第一扇有东西的；
  /// everySpace：每个空间的都要（点「«」时）
  private static func bars(of agent: pid_t, everySpace: Bool = false) -> [[AXUIElement]] {
    var places: [CGRect] = []
    return children(AXUIElementCreateApplication(agent), kAXWindowsAttribute).compactMap { window in
      let slots = children(window)
      let place = frame(window)
      guard !slots.isEmpty,
        everySpace || !places.contains(where: { MenuBarSections.isSameBar($0, place) })
      else { return nil }
      places.append(place)
      return slots
    }
  }

  /// 菜单栏放不下时系统画的「«」：点开了后面多一截 -expanded
  private static let overflowIdentifier = "menu-bar-overflow-indicator"

  /// 27：图标被系统收进「«」时画不出来、点不到——替用户点开它（opening），用完再点一下收回。这一条上没有它、或已经是要的样子 false。
  /// 27.3 上每个空间各有一扇窗口、「«」各开各的，看不出哪扇是眼前这个空间的：都点（Thaw #1948：只点第一扇，点到了别的空间上）
  @concurrent static func pressOverflow(agent: pid_t?, on strip: CGRect, opening: Bool) async
    -> Bool
  {
    guard let agent else { return false }
    let own = getpid()
    let wanted = opening ? overflowIdentifier : overflowIdentifier + "-expanded"
    var pressed = false
    for slot in bars(of: agent, everySpace: true).joined() where strip.intersects(frame(slot)) {
      var element = slot
      for _ in 0..<4 where owner(of: element) != own {
        if string(element, kAXIdentifierAttribute) == wanted {
          let result = AXUIElementPerformAction(element, kAXPressAction as CFString)
          if result == .success || result == .cannotComplete { pressed = true }
          break
        }
        guard let first = children(element).first else { break }
        element = first
      }
    }
    return pressed
  }

  /// 元素属于哪个进程（不跨进程问）
  private static func owner(of element: AXUIElement) -> pid_t {
    var pid: pid_t = 0
    AXUIElementGetPid(element, &pid)
    return pid
  }

  /// 系统项的辅助功能标识（com.apple.menuextra. 开头的），别的 nil
  private static func systemIdentifier(_ element: AXUIElement) -> String? {
    string(element, kAXIdentifierAttribute).flatMap {
      $0.hasPrefix("com.apple.menuextra.") ? $0 : nil
    }
  }

  private static func string(_ element: AXUIElement, _ attribute: String) -> String? {
    copy(element, attribute).value as? String
  }

  /// 某个 App 的第 index 个图标（从左到右）
  private static func statusItem(pid: pid_t, index: Int) -> AXUIElement? {
    guard let bar = element(AXUIElementCreateApplication(pid), "AXExtrasMenuBar") else {
      return nil
    }
    return ordered(children(bar))[safe: index]?.element
  }

  /// 那个图标此刻开着的菜单（没开、不是菜单——弹出的是一扇窗口——nil）
  private static func openMenu(of item: AXUIElement) -> AXUIElement? {
    children(item).first { string($0, kAXRoleAttribute) == kAXMenuRole }
  }

  /// 按一下某个 App 的第 index 个图标（按从左到右）：showMenu = 右键（它的右键菜单，没有就照常按）。
  /// 27 上要先放出来、等它画出来再按：按一个没画出来的图标会把系统菜单栏卡在点菜单的状态里（Thaw 碰到过）。主线程，0.25 s 超时
  @MainActor @discardableResult static func press(pid: pid_t, index: Int, showMenu: Bool) -> Bool {
    guard let item = statusItem(pid: pid, index: index) else { return false }
    AXUIElementSetMessagingTimeout(item, 0.25)
    // 菜单开着时它要等菜单关了才回话，0.25 s 一到报 cannotComplete——那也是送到了，不再补按一次
    if showMenu {
      let shown = AXUIElementPerformAction(item, kAXShowMenuAction as CFString)
      if shown == .success || shown == .cannotComplete { return true }
    }
    let pressed = AXUIElementPerformAction(item, kAXPressAction as CFString)
    return pressed == .success || pressed == .cannotComplete
  }

  /// 读到的一个菜单：各条路径，和读没读完（到点了、项太多停下的是 false）
  struct MenuRead: Sendable, Equatable {
    var paths: [[String]] = []
    var finished = true
  }

  /// 读那个图标此刻开着的菜单（D9）：一项一条路径（子菜单往下，最多 MenuBarSections.menuDepth 层），分隔线、没标题的不要。
  /// 没开着菜单 nil。主线程外，整次 0.5 s 封顶（菜单是点开时才建的，没打开过的读不到）
  @concurrent static func readMenu(pid: pid_t, index: Int) async -> MenuRead? {
    guard let item = statusItem(pid: pid, index: index), let menu = openMenu(of: item) else {
      return nil
    }
    let deadline = ContinuousClock.now + .milliseconds(500)
    var read = MenuRead()
    func walk(_ menu: AXUIElement, _ path: [String]) {
      for child in children(menu).prefix(200) {
        guard ContinuousClock.now < deadline, read.paths.count < MenuBarSections.menuLimit else {
          read.finished = false
          return
        }
        guard string(child, kAXRoleAttribute) == kAXMenuItemRole,
          let title = string(child, kAXTitleAttribute), !title.isEmpty
        else { continue }
        if let submenu = children(child).first {
          if path.count + 1 < MenuBarSections.menuDepth { walk(submenu, path + [title]) }
        } else {
          read.paths.append(path + [title])
        }
      }
    }
    walk(menu, [])
    return read
  }

  /// 按那个图标开着的菜单里的一项（按标题一级级找，标题照 MenuBarSections.menuTitle 收拾了再比）：按了 / 菜单里没有它了 /
  /// 有、此刻灰着 / App 不接 / 打开的不是菜单
  enum MenuPress: Sendable { case pressed, missing, disabled, refused, notOpen }

  @concurrent static func pressMenuItem(pid: pid_t, index: Int, path: [String]) async -> MenuPress {
    guard let item = statusItem(pid: pid, index: index), var menu = openMenu(of: item) else {
      return .notOpen
    }
    let deadline = ContinuousClock.now + .milliseconds(500)
    for (depth, title) in path.enumerated() {
      // 同级有同名命令时不能猜第一个。比如「打开」和「打开…」去掉省略号后相同。
      var match: AXUIElement?
      for child in children(menu) {
        guard !Task.isCancelled, ContinuousClock.now < deadline else { return .refused }
        guard MenuBarSections.menuTitle(string(child, kAXTitleAttribute) ?? "") == title else {
          continue
        }
        guard match == nil else { return .refused }
        match = child
      }
      guard let match else { return .missing }
      if depth == path.count - 1 {
        AXUIElementSetMessagingTimeout(match, 0.25)
        var enabled: CFTypeRef?
        if AXUIElementCopyAttributeValue(match, kAXEnabledAttribute as CFString, &enabled)
          == .success, (enabled as? Bool) == false
        {
          return .disabled
        }
        guard !Task.isCancelled, ContinuousClock.now < deadline else { return .refused }
        let result = AXUIElementPerformAction(match, kAXPressAction as CFString)
        return result == .success || result == .cannotComplete ? .pressed : .refused
      }
      guard let submenu = children(match).first else { return .missing }
      menu = submenu
    }
    return .missing
  }

  /// 收起那个图标开着的菜单（要按的那一项没了时）
  @concurrent static func closeMenu(pid: pid_t, index: Int) async {
    guard let item = statusItem(pid: pid, index: index), let menu = openMenu(of: item) else {
      return
    }
    AXUIElementSetMessagingTimeout(menu, 0.25)
    AXUIElementPerformAction(menu, kAXCancelAction as CFString)
  }

  /// 本 App 自己的菜单标题的位置（前台是 Kitty 自己时用）：只能在主线程读，同一个进程里由 AppKit 当场答（文件头）
  @MainActor static func ownMenus() -> [CGRect] {
    guard let bar = element(AXUIElementCreateApplication(getpid()), kAXMenuBarAttribute) else {
      return []
    }
    return children(bar).map(frame)
  }

  /// 前台 App 菜单栏上各个菜单标题（苹果菜单、文件、编辑……）的位置：算菜单栏哪里是空白处
  /// 本 App 自己在前台时不读（文件头），交回空的
  @concurrent static func appMenus(pid: pid_t?) async -> [CGRect] {
    guard let pid, pid != getpid(),
      let bar = element(AXUIElementCreateApplication(pid), kAXMenuBarAttribute)
    else { return [] }
    return children(bar).map(frame)
  }

  /// 15–26 上菜单栏里各个图标的窗口（25 层）的位置；本 App 撑开的分隔线（很宽）不算——只在 15 上：26 起它的窗口归控制中心，照样在里面，
  /// 用的地方按宽去掉。只读窗口列表的位置和属主，不要授权
  static func statusWindows() -> [CGRect] {
    guard
      let windows = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]]
    else { return [] }
    let level = Int(CGWindowLevelForKey(.statusWindow))
    let own = getpid()
    return windows.compactMap { info in
      guard (info[kCGWindowLayer as String] as? Int) == level,
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat],
        let rect = CGRect(dictionaryRepresentation: bounds as CFDictionary)
      else { return nil }
      let owner = info[kCGWindowOwnerPID as String] as? pid_t
      if owner == own, rect.width > 60 { return nil }
      if rect.width >= 500, isForeign(owner) { return nil }
      return rect
    }
  }

  /// 图标那一层上很宽的窗口（≥ 500 点）是不是别的 App 铺的面板（刘海工具这类）：不是图标，也不是撑开的分隔线（15 上归本 App，
  /// 26 起归控制中心）
  private static func isForeign(_ owner: pid_t?) -> Bool {
    guard let owner, owner != getpid() else { return false }
    let bundle = NSRunningApplication(processIdentifier: owner)?.bundleIdentifier
    return bundle.map(MenuBarSections.systemHosts.contains) != true
  }

  /// 此刻画着菜单栏的那几块屏上菜单栏那一条（辅助功能的坐标）：高取菜单栏的高、刘海屏的安全区、可见区上沿让出来的三样里
  /// 最大的。全屏 App、自动隐藏菜单栏、「显示器具有单独的空间」关着时的副屏，顶上那一条是 App 的内容，不算（评审：不然在
  /// 浏览器标签栏上点一下就收起 / 展开）——认窗口服务器画的那一扇 24 层的菜单栏窗口在不在那里（27.0.1 本机：
  /// 「Window Server」的「Menubar」，和屏一样宽；只读层级和位置，不要授权）
  @MainActor static func strips() -> [CGRect] {
    let bars = menuBarWindows()
    return NSScreen.screens.compactMap { strip(of: $0, bars: bars) }
  }

  /// 某一点（屏幕坐标）所在那块屏露着的菜单栏那一条（辅助功能的坐标）：面板里点开时按用户这块屏找那一格；
  /// 只有「显示器具有单独的空间」关着、共用一条菜单栏时才用另一块屏。全屏和拔屏时不猜。
  @MainActor static func strip(at point: NSPoint) -> CGRect? {
    guard let screen = NSScreen.containing(point) else { return nil }
    let bars = menuBarWindows()
    if let strip = strip(of: screen, bars: bars) { return strip }
    guard !NSScreen.screensHaveSeparateSpaces else { return nil }
    let shown = NSScreen.screens.compactMap { strip(of: $0, bars: bars) }
    return shown.count == 1 ? shown.first : nil
  }

  /// 一块屏的菜单栏那一条（辅助功能的坐标：左上角为原点，以主屏的顶边为 0；刘海屏的菜单栏比别的高）；bars 里没有它的、
  /// 菜单栏此刻没画着 nil。自动隐藏、全屏时可用区到顶，量不出多高，照画着的那一扇：原来只算 22 点，比图标的窗口还矮，借位时
  /// 每一扇都当成不是菜单栏图标
  @MainActor private static func strip(of screen: NSScreen, bars: [CGRect]) -> CGRect? {
    guard let top = NSScreen.screens.first?.frame.maxY else { return nil }
    let reserved = screen.frame.maxY - screen.visibleFrame.maxY
    var strip = CGRect(
      x: screen.frame.minX, y: top - screen.frame.maxY, width: screen.frame.width,
      height: max(NSStatusBar.system.thickness, screen.safeAreaInsets.top, reserved))
    guard
      let bar = bars.first(where: {
        $0.minY <= strip.minY + 2 && $0.maxY > strip.minY + 4 && $0.intersects(strip)
          && $0.width >= strip.width * 0.5
      })
    else { return nil }
    if reserved < 1, bar.height <= 60 { strip.size.height = max(strip.height, bar.height) }
    return strip
  }

  /// 菜单栏自动隐藏、全屏时替用户把指针推到屏幕顶边，让它放下来。from：推之前指针在哪，to：推到哪
  struct Nudge {
    let from: CGPoint
    let to: CGPoint
  }

  /// 要点 / 要拖的图标都在菜单栏上，它没画着（自动隐藏、全屏）就先放下来。本来就在的 nudge 是 nil；放不下来 shown 是 false。
  /// 用完 putBack
  @MainActor static func showBar(at point: NSPoint) async -> (shown: Bool, nudge: Nudge?) {
    if strip(at: point) != nil { return (true, nil) }
    // 「显示器具有单独的空间」关着时只有主屏有菜单栏
    guard NSEvent.pressedMouseButtons == 0, let from = CGEvent(source: nil)?.location,
      let main = NSScreen.screens.first,
      let screen = NSScreen.screensHaveSeparateSpaces ? NSScreen.containing(point) : main
    else { return (false, nil) }
    // 让开屏幕的角：触发角、苹果菜单
    let nudge = Nudge(
      from: from,
      to: CGPoint(
        x: min(max(from.x, screen.frame.minX + 60), screen.frame.maxX - 60),
        y: main.frame.maxY - screen.frame.maxY))
    movePointer(to: nudge.to)
    for _ in 0..<30 {
      try? await Task.sleep(for: .milliseconds(50))
      guard strip(at: point) != nil else { continue }
      // 滑到位约 0.25 秒：没停稳时读的位置是错的
      try? await Task.sleep(for: .milliseconds(300))
      return (true, nudge)
    }
    putBack(nudge)
    return (false, nil)
  }

  /// 推上去的指针放回原处；中间用户自己动过就不放了（那是抢鼠标）
  @MainActor static func putBack(_ nudge: Nudge?) {
    guard let nudge, let now = CGEvent(source: nil)?.location,
      hypot(now.x - nudge.to.x, now.y - nudge.to.y) < 3
    else { return }
    movePointer(to: nudge.from)
  }

  /// 只挪指针，不发事件。挪完系统有 0.25 秒不理真的鼠标，手正动着的话像卡了一下：重新接上就没有这一段
  @MainActor static func warp(to point: CGPoint) {
    CGWarpMouseCursorPosition(point)
    CGAssociateMouseAndMouseCursorPosition(1)
  }

  /// 挪指针，也发一个「移动」：它排在前面发的点按后面，送得再慢最后也停在这里（只挪的话先到，后面那几个又把指针带走）；
  /// 指针离开的那个图标也才知道它走了，不然提示条一直挂着（Thaw #1994）
  @MainActor private static func movePointer(to point: CGPoint) {
    mouseEvent(.mouseMoved, at: point)?.post(tap: .cghidEventTap)
    warp(to: point)
  }

  /// 借用指针 ⌘-拖菜单栏图标（要几百毫秒，点图标不走这里）：全程藏着，做完放回原处再露出来。
  /// Kitty 多半不在最前面，这时系统不理它藏光标、还照样回成功（2026-12-25 本机 27.3 截图核对：光标还在）：指针飞上去、飞回来
  /// 全看得见。藏着的这一会儿让它算数（同钉图换光标；Ice、Thaw 是一启动就开着）。
  /// 手正动着的不放回去：真的鼠标从它自己原来的位置接着走，不从发事件的地方走，这时指针已经在用户手里，再放就是拽回来
  @MainActor static func borrowingPointer<T>(_ body: () async -> T) async -> T {
    let pointer = CGEvent(source: nil)?.location
    WindowServer.setsCursorInBackground(true)
    let hidden = CGDisplayHideCursor(CGMainDisplayID()) == .success
    let result = await body()
    // 等最后一个事件过完：先放回去的话又被它带走
    await pause(.milliseconds(20))
    let away = CGEvent(source: nil)?.location
    let held = MenuBarSections.isHand(at: away, screens: MenuBarMover.displays)
    if let pointer, !held {
      movePointer(to: pointer)
      // 放回去的那一下也要等系统收到，早露出来会看到它跳
      await pause(.milliseconds(20))
    }
    if hidden { CGDisplayShowCursor(CGMainDisplayID()) }
    WindowServer.setsCursorInBackground(false)
    let back = CGEvent(source: nil)?.location
    Log.menuBarTidy.info(
      "借用指针：原来在 \(pointer ?? .zero)，去了 \(away ?? .zero)，\(held ? "手在动，没放回" : "放回后在 \(back ?? .zero)")"
    )
    return result
  }

  /// 等一会儿；外面取消了也等完：指针正借着，半路放回去的话后到的事件又把它带走
  private static func pause(_ duration: Duration) async {
    await Task { try? await Task.sleep(for: duration) }.value
  }

  /// 一个自己发的鼠标事件：带记号，不带用户正按着的修饰键，发完不压住用户真的鼠标（系统默认压 0.25 秒，手正动着像卡了一下）
  @MainActor static func mouseEvent(
    _ type: CGEventType, at point: CGPoint, button: CGMouseButton = .left
  ) -> CGEvent? {
    guard let source = CGEventSource(stateID: .hidSystemState) else { return nil }
    source.userData = eventMark
    MenuBarMover.permitRealInput(after: source)
    let event = CGEvent(
      mouseEventSource: source, mouseType: type, mouseCursorPosition: point, mouseButton: button)
    event?.flags = []
    event?.setIntegerValueField(.eventSourceUserData, value: eventMark)
    return event
  }

  /// 菜单栏这一点上盖着别的东西（别家的刘海面板、截图的遮罩）：点的是它，不是菜单栏。和图标同一层的宽面板也算（statusWindows 不列）
  @MainActor static func isCovered(_ point: NSPoint) -> Bool {
    let number = NSWindow.windowNumber(at: point, belowWindowWithWindowNumber: 0)
    guard let id = CGWindowID(exactly: number), let info = MenuBarMover.windowInfo(id),
      let layer = info[kCGWindowLayer as String] as? Int
    else { return false }
    let status = Int(CGWindowLevelForKey(.statusWindow))
    guard layer == status else { return layer > status }
    let bounds = info[kCGWindowBounds as String] as? [String: CGFloat]
    return (bounds?["Width"] ?? 0) >= 500 && isForeign(info[kCGWindowOwnerPID as String] as? pid_t)
  }

  /// 这几个进程此刻在屏上的窗口（全局坐标，左上角为原点）：里面有菜单栏图标开出来的弹窗（MenuBarSections.hangs、isPopup 挑）。
  /// 弹窗不一定在菜单那一层，有的就在菜单栏图标那一层（25）；同一层里矮的是图标自己，不算（有的 App 点一下会重建状态栏项、换一个
  /// 窗口编号）。只读窗口列表，不要授权
  @MainActor static func windows(of pids: Set<pid_t>) -> [CGWindowID: (
    pid: pid_t, layer: Int, frame: CGRect
  )] {
    guard !pids.isEmpty,
      let windows = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]]
    else { return [:] }
    let status = Int(CGWindowLevelForKey(.statusWindow))
    var found: [CGWindowID: (pid: pid_t, layer: Int, frame: CGRect)] = [:]
    for info in windows {
      guard let pid = info[kCGWindowOwnerPID as String] as? pid_t, pids.contains(pid),
        let layer = info[kCGWindowLayer as String] as? Int,
        let id = info[kCGWindowNumber as String] as? CGWindowID,
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat],
        let frame = CGRect(dictionaryRepresentation: bounds as CFDictionary),
        layer != status || frame.height >= 60
      else { continue }
      found[id] = (pid, layer, frame)
    }
    return found
  }

  /// 让 MenuBarReveal 忽略自己投递的点击和借位拖动。
  static let eventMark = Int64.random(in: 1...Int64.max)

  /// #97 只发一对按下、抬起，发完当场把指针放回去、不藏它：点哪里照事件里写的位置算，不看指针那时在哪（2026-12-25 本机 27.3 拿
  /// 自己的图标量的：12 次都收到，录屏里指针多半一帧都没离开原处）。原来藏着等 80 ms 再放回：光标空了 7 帧，看着是闪一下；手正动着的
  /// 又被拽回原处，像动不了。ponytail: 照当前指针（不照图标）摆弹窗的 App 会开在指针那边；真有人报再按 App 等一等
  @MainActor static func click(at point: CGPoint, right: Bool) async -> Bool {
    // 手还按着：混在一起会成了拖（调用的地方先等它松开）
    guard NSEvent.pressedMouseButtons == 0 else { return false }
    let types: [CGEventType] =
      right ? [.rightMouseDown, .rightMouseUp] : [.leftMouseDown, .leftMouseUp]
    let events = types.compactMap { mouseEvent($0, at: point, button: right ? .right : .left) }
    guard events.count == types.count else { return false }
    let pointer = CGEvent(source: nil)?.location
    for event in events {
      event.setIntegerValueField(.mouseEventClickState, value: 1)
      event.post(tap: .cghidEventTap)
    }
    guard let pointer else { return true }
    movePointer(to: pointer)
    // 系统忙的时候点击送得慢，会把放回去的指针又带到图标上：这一会儿还停在那一点的再放一次，手挪开了的不碰
    var again = 0
    for _ in 0..<5 {
      await pause(.milliseconds(20))
      guard let now = CGEvent(source: nil)?.location, hypot(now.x - point.x, now.y - point.y) < 1,
        hypot(pointer.x - point.x, pointer.y - point.y) >= 1
      else { continue }
      movePointer(to: pointer)
      again += 1
    }
    let back = CGEvent(source: nil)?.location
    Log.menuBarTidy.info("点图标 \(point)：指针原来在 \(pointer)，现在 \(back ?? .zero)，又放了 \(again) 次")
    return true
  }

  /// 屏上的菜单栏窗口（24 层）的位置
  private static func menuBarWindows() -> [CGRect] {
    guard
      let windows = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]]
    else { return [] }
    let level = Int(CGWindowLevelForKey(.mainMenuWindow))
    return windows.compactMap { info in
      guard (info[kCGWindowLayer as String] as? Int) == level,
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat]
      else { return nil }
      return CGRect(dictionaryRepresentation: bounds as CFDictionary)
    }
  }

  /// 101 层的窗口第一次看到的时刻（MenuBarSections.freshPopUps）
  @MainActor private static var popUpsSeen: [CGWindowID: Date] = [:]

  /// 此刻有没有弹出菜单开着（菜单栏图标的菜单、App 的菜单、控制中心的面板都在 101 层），或者通知中心开着
  /// （它那一扇差不多和屏幕一样高、不在 101 层；同一个进程画的桌面小组件矮得多，不算）。
  /// **通知横幅不算**（2026-12-20 本机 27.3 实测：横幅弹出来时也是 notificationcenterui 一扇整屏、同名的窗口）：原来横幅一出来，
  /// 自动收回、面板临时放出的收回、指针离开系统图标后收回（D5）、晾衣绳都跟着等，「提醒」样式的通知不点掉就一直露着
  @MainActor static func menuIsOpen() -> Bool {
    guard
      let windows = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
        as? [[String: Any]]
    else { return false }
    let popUp = Int(CGWindowLevelForKey(.popUpMenuWindow))
    let tall = (NSScreen.screens.map(\.frame.height).min() ?? 800) * 0.8
    let center = NSRunningApplication.runningApplications(
      withBundleIdentifier: "com.apple.notificationcenterui"
    ).first?.processIdentifier
    var centerWindows: [CGWindowID] = []
    var popUps: [CGWindowID] = []
    for info in windows {
      let id = info[kCGWindowNumber as String] as? CGWindowID ?? 0
      // 几个点大的不算（看不见的锚点：Kitty 自己的分享面板没回话时挂着一个 1×1 的，能挂 10 分钟）
      if (info[kCGWindowLayer as String] as? Int) == popUp {
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat]
        if (bounds?["Width"] ?? 0) >= 4 && (bounds?["Height"] ?? 0) >= 4 { popUps.append(id) }
        continue
      }
      guard let center, (info[kCGWindowOwnerPID as String] as? pid_t) == center,
        let bounds = info[kCGWindowBounds as String] as? [String: CGFloat],
        (bounds["Height"] ?? 0) >= tall
      else { continue }
      centerWindows.append(id)
    }
    if MenuBarSections.freshPopUps(popUps, seen: &popUpsSeen, now: .now) { return true }
    guard let center, !centerWindows.isEmpty else { return false }
    return !bannersOnly(center, windows: centerWindows, tall: tall)
  }

  /// 辅助功能树上的一个元素（认通知横幅用：先读出来，再由纯函数 onlyBanners 判断）
  struct AXNode: Equatable, Sendable {
    var role: String
    var subrole: String?
    var children: [AXNode] = []

    /// 横幅：通知弹出来的那一条（AXNotificationCenterBanner，27.3 实测），「提醒」样式的按同一个前缀算（没实测）
    var isBanner: Bool { subrole?.hasPrefix("AXNotificationCenter") == true }
  }

  /// 只往里看的容器：横幅外面套着的窗口、组、滚动区（27.3 实测：窗口 › 组 › 组 › 滚动区 › 横幅，旁边一个空的组）
  static let bannerContainers: Set<String> = [kAXWindowRole, kAXGroupRole, kAXScrollAreaRole]

  /// 通知中心那几扇整屏的窗口里只有横幅（纯函数）：横幅以外只能是一层层的容器（空的也行），至少一条横幅。通知中心真打开时
  /// 有小组件、「编辑小组件」按钮、文字这些别的东西，就不是
  static func onlyBanners(_ windows: [AXNode]) -> Bool {
    var banners = 0
    func walk(_ node: AXNode) -> Bool {
      if node.isBanner {
        banners += 1
        return true
      }
      return bannerContainers.contains(node.role) && node.children.allSatisfy(walk)
    }
    return !windows.isEmpty && windows.allSatisfy(walk) && banners > 0
  }

  /// 上一次认的结果（同一组窗口 1 秒内不再读：自动收回、D5 每 0.3–1 秒问一次）
  @MainActor private static var bannerCheck: (windows: [CGWindowID], only: Bool, at: Date)?

  /// 通知中心那几扇整屏的窗口里只有横幅。辅助功能读不到（读不全、超时）就当通知中心开着：宁可多等，不在用户点开
  /// 通知中心时收起。ponytail: 在主线程读（menuIsOpen 是同步的；只在有一扇整屏的通知中心窗口时读，最多 60 个元素、0.3 s
  /// 封顶，结果留 1 秒）；通知中心进程卡住时每秒卡主线程约半秒，碰上了改成后台读、主线程用上一次的结果
  @MainActor private static func bannersOnly(_ pid: pid_t, windows: [CGWindowID], tall: CGFloat)
    -> Bool
  {
    if let check = bannerCheck, check.windows == windows, Date.now.timeIntervalSince(check.at) < 1 {
      return check.only
    }
    // 没授权就分不出来：当成横幅。15–26 不授权也能收，「提醒」样式的通知挂着时一直收不回去（Hidden Bar #580）
    var only = !Permissions.isAccessibilityTrusted
    if !only {
      var budget = 60
      let deadline = Date.now.addingTimeInterval(0.3)
      let read = children(AXUIElementCreateApplication(pid), kAXWindowsAttribute)
        .filter { frame($0).height >= tall }
        .map { node($0, depth: 0, budget: &budget, deadline: deadline) }
      only = !read.contains(nil) && onlyBanners(read.compactMap { $0 })
    }
    bannerCheck = (windows, only, .now)
    return only
  }

  /// 读一个元素：容器往下读，横幅和别的元素读到自己为止；深 8 层、共 budget 个、过了 deadline 就交回 nil（= 读不全）
  private static func node(
    _ element: AXUIElement, depth: Int, budget: inout Int, deadline: Date
  ) -> AXNode? {
    budget -= 1
    guard budget >= 0, depth < 8, Date.now < deadline,
      let role = string(element, kAXRoleAttribute)
    else { return nil }
    var node = AXNode(role: role, subrole: string(element, kAXSubroleAttribute))
    guard !node.isBanner, bannerContainers.contains(role) else { return node }
    for child in children(element) {
      guard let read = self.node(child, depth: depth + 1, budget: &budget, deadline: deadline)
      else { return nil }
      node.children.append(read)
    }
    return node
  }
}
