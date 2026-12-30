// 公开网址的入口（issue #78，2026-12-09 拍板页 https://claude.ai/artifact/6cXH7wst7hDb1ysMeDJQo7「全部按推荐」，PLAN §10「外部推送上岛」）：
// kittytools://（Dev 版 kittytools-dev://；Info.plist 的 CFBundleURLTypes 第二项，xcconfig 的 PUBLIC_URL_SCHEME），任何 App、网页、
// 终端都能打开。现在认两种：notify（NotifyLink：推一条提示上岛）、activity（ActivityLink：把一件进行中的事挂在刘海两边，issue #112，
// PLAN §10「外部的实时活动」）；#59 的 run/<动作> 以后也从这里进，共用来源名单和设置页
// （设置 › 通用 › 其他 App 发来的提示，ExternalNoticesPage）。访达扩展用的那个以 bundle id 命名的网址不走这里（FinderLink，只认自家签名）。
// 一层层挡：
// - 发送方从苹果事件的审计令牌认（同 FinderLink.fromOwnExtension 的读法）：签名里最外层的 .app 是哪个；不在 .app 里的（终端里
//   open、脚本、AI 工具的钩子）都算「命令行」一个来源；发完就退出、查不到签名的（/usr/bin/open 一般等不到）也算「命令行」。团队只认证书链到 Apple、叶子证书 OU 对得上的（verifiedTeam：自签、临时签名
//   里能随便写一个团队），这样的按「团队 + bundle id」记，别的按「bundle id + 位置」（同 #59 D4）。认不出的、本 App 自己的不理。
//   挡不住、也不打算挡的：本机已经在跑的程序（它能自己起 /usr/bin/open 算成「命令行」，本来也能在屏幕上画任何东西）；会把点到的
//   链接交给 /usr/bin/open 的终端、脚本，点开别人给的链接也算「命令行」。这一层挡的是网页和别的 App 里的链接。
// - 浏览器（系统登记成能打开 https 网址的 App，按 bundle id 比：Safari 在 /Applications 里是个替身）一律不认：分不出是哪个网站。
// - 总开关（Prefs.externalNotices，没存过 = 关）。关着时什么都不做。
// - 每个来源第一次：岛上问允许 / 不允许（30 秒，两个按钮一开始就露着），允许了把等着的那条补出来；没点 = 这次不允许、下次再问；
//   不允许的以后不显示、不再问，设置里能改。一次只问一个来源（问着时别的来源来的这次不问、也不显示）；专注模式开着时不问。
//   名单在 Prefs.externalSources。开关和名单是这台 Mac 自己的（不注册默认值）。
// - 限频、去重（NotifyLink.Throttle，按到达时算）；系统专注模式开着时不弹、只记进最近的提示（开关开着时 SystemFocus 一直读）。
// - 岛上正显示着自家进行中的、带按钮的、挂着的提醒（Island.holdsOutside）：外来的排着（最多 5 条、60 秒），空了再出，过期的只记进
//   最近的提示——不让外来的把撤销、重试的按钮换掉，不让它结束进行中。
// - 岛上：前面是来源的图标（Island.Leading.source），展开后最下面一行「来自「X」」+「不再接收」；打开网址的按钮写域名；
//   openUrl 只开 https / http、发送方自己的链接，命令行发来的还能开装在「应用程序」里的 App 自己的链接（issue #113，系统自带
//   App 认领的协议不给，NotifyLink.opens），bundleId 把那个已装的 App 打开 / 切到前面。
// - 来源的名字、域名都过 NotifyLink.clean；提示的字不写日志，只记来源和语气。
// - 提示音（同日用户加）：网址里带 sound 的才响，响设置里选的那一声（Prefs.externalSound，选单同提醒：系统的、个人「声音」
//   文件夹的、自己选的文件，ReminderSound）或者网址里写的那个声音名；提示真的出来那一刻才响（排着、专注模式时不响），录着时不响
//   （同整点报时），全局 soundGap 秒最多一声，最长 soundLimit 秒。
// - 活动（activity）：同一道授权。记在 ActivityLink.Ledger 里（几个封顶、多久没更新收掉），每 syncGap 秒最多往岛上放一次、留最后
//   一次；完成 / 失败时收掉活动、按 notify 一条出；关总开关、来源关掉 / 移除、发送的 App 退出时当场收。更新一秒能来好几条：
//   同一件事只问一次允不允许，日志只记挂上和收掉。
// 收到时本 App 要是被系统拉到了前台（调用方没写 open -g），把前台还回去。
// 和 C 接口打交道的（Security：审计令牌 → 签名）只在这个文件和 FinderLink（mac-native §3）。

import AppKit
import OSLog
import Security

@MainActor final class PublicLinks {
  /// 谁发来的（每次收到网址时从苹果事件认出来）
  nonisolated struct Sender: Equatable, Sendable {
    /// 认来源用的：团队签名的「team:<团队>:<bundle id>」、别的 App「app:<bundle id>@<位置>」、命令行「cli」
    let key: String
    /// App 的名字（收拾过）；nil = 命令行
    let name: String?
    /// 最外层的 .app；nil = 命令行
    let app: URL?
    let bundleID: String?
  }

  /// 名单里的一个来源（设置页列它）
  nonisolated struct Source: Codable, Equatable, Identifiable, Sendable {
    var key: String
    /// App 的名字；nil = 命令行
    var name: String?
    /// .app 的位置（画图标）；nil = 命令行
    var path: String?
    var allowed: Bool
    /// 能不能带按钮问你（PublicLinks+Ask，issue #113）：单独问过才有，nil = 还没问过。allowed 关着时不算数
    var asks: Bool?
    /// 上次发来（问过、允许过、显示过、被挡下）的时刻
    var lastSeen: Date
    var id: String { key }
    /// 没有认得出的团队签名（按 bundle id + 位置认的）：设置页把位置也列出来
    var isUnsigned: Bool { key.hasPrefix("app:") }
  }

  /// 本 App 的公开网址方案（Info.plist 里名字是「<bundle id>.public」的那一项；Release kittytools，Debug kittytools-dev）
  static let scheme: String = {
    let types =
      Bundle.main.object(forInfoDictionaryKey: "CFBundleURLTypes") as? [[String: Any]] ?? []
    let name = (Bundle.main.bundleIdentifier ?? "") + ".public"
    let entry = types.first { $0["CFBundleURLName"] as? String == name }
    return (entry?["CFBundleURLSchemes"] as? [String])?.first ?? "kittytools"
  }()
  /// 本 App 自己的网址方案（公开的、访达扩展用的）：openUrl 不许绕回来
  static var ownSchemes: Set<String> {
    Set(
      [scheme, "kittytools", "kittytools-dev", Bundle.main.bundleIdentifier ?? ""].map {
        $0.lowercased()
      })
  }
  nonisolated static let cliKey = "cli"
  /// 问「允许 / 不允许」那条挂多久（秒）
  static let askTime = 30.0
  /// 名单最多记多少个（按上次发来的先后，旧的挤掉）
  nonisolated static let maxSources = 50
  /// 岛忙着时最多排几条、排多久（秒）
  static let holdLimit = 5
  static let holdTime = 60.0
  /// 提示音：两声之间至少隔几秒、一声最多放几秒（自己选的长文件到点停）
  static let soundGap = 5.0
  static let soundLimit = 5.0
  /// 活动最多多久往岛上放一次（秒）
  static let syncGap = 1.0

  /// 认得出的一条网址
  enum Link {
    case notice(NotifyLink)
    case activity(ActivityLink)
  }

  private(set) weak var island: Island?
  private let defaults: UserDefaults
  /// 系统专注模式开着（单测给定死的）
  let isFocused: () -> Bool
  /// 屏幕亮着、没锁、没切到别的用户（单测给定死的）
  let isAwake: () -> Bool
  /// 按审计令牌认发送方；nil = 还认不出（单测给定死的）
  private let identify: (Data) -> Sender?
  private var throttle = NotifyLink.Throttle()
  /// 收到了、还没交出去的（按到的先后）：发送方一时认不出的那条等着，后面的排在它后面
  private var arriving: [(urls: [URL], token: Data, sender: Sender?, at: Date)] = []
  private var arrival: Task<Void, Never>?
  /// 冷启动时先到的（岛、偏好都起来之前）：发送方当场认好（苹果事件只在这一刻有），起来后照常过一遍
  private var queued: [(url: URL, sender: Sender)] = []
  private var isReady = false
  /// 正在问的那一个来源：等着的那条（问着时又来的换掉它；nil = 又收掉了）、岛上那条问的内容（还在排着时是 nil）、什么时候问的、
  /// 问的是不是「能不能带按钮」（PublicLinks+Ask）
  private(set) var prompt:
    (sender: Sender, waiting: Link?, shown: Island.Content?, at: Date, forButtons: Bool)?
  /// 为哪几件事问过（来源 + id）：活动的更新不再问第二次
  private var asked: Set<String> = []
  /// 挂着的活动；上次放上岛是什么时候、排着的下一次、看过期的
  private var ledger = ActivityLink.Ledger()
  private var synced = Date.distantPast
  private var syncing: Task<Void, Never>?
  private var expiring: Task<Void, Never>?
  /// 一秒能来好几条的那几句日志各是什么时候记的（speaks）
  private var spoken: [String: Date] = [:]
  /// 岛忙着（Island.holdsOutside）时排着的：什么时候排上的、空了要做的、过期时做的（提示记进最近的提示；问的、太频繁的那句没有）
  private var held: [(at: Date, run: () -> Void, expire: (() -> Void)?)] = []
  private var pump: Task<Void, Never>?
  /// 最近发来过的（「不再接收」时名单里要是没有这一项，照它补上）
  private var seen: [String: Sender] = [:]
  private var icons: [String: NSImage] = [:]
  private var lastSound = Date.distantPast
  private var playing: NSSound?
  /// 带按钮的提问（PublicLinks+Ask）：听着的套接字、正显示和排着的（最前面那个是正显示的）、每半秒看一遍的、限频（和提示分开数）
  var socket: AskSocket?
  var questions: [Question] = []
  var tending: Task<Void, Never>?
  var askThrottle = NotifyLink.Throttle()

  init(
    island: Island, defaults: UserDefaults = .standard,
    isFocused: @escaping () -> Bool = { SystemFocus.shared.current != nil },
    isAwake: @escaping () -> Bool = { ScreenWake.shared.isAwake },
    identify: @escaping (Data) -> Sender? = { PublicLinks.identify(auditToken: $0) }
  ) {
    self.island = island
    self.defaults = defaults
    self.isFocused = isFocused
    self.isAwake = isAwake
    self.identify = identify
    island.onMuteOrigin = { [weak self] key in self?.setAllowed(key, false) }
    NSWorkspace.shared.notificationCenter.addObserver(
      forName: NSWorkspace.didTerminateApplicationNotification, object: nil, queue: .main
    ) { [weak self] note in
      let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
      guard let path = app?.bundleURL.map(NotifyLink.realPath) else { return }
      MainActor.assumeIsolated { self?.senderQuit(path) }
    }
  }

  var isOn: Bool { defaults.bool(forKey: Prefs.externalNotices) }

  /// AppDelegate.application(_:open:) 交过来的（scheme 已经是 PublicLinks.scheme）；event 是这一刻的苹果事件
  func receive(_ urls: [URL], event: NSAppleEventDescriptor?) {
    giveBackFront(wasActive: NSApp.isActive)
    guard
      let token = event?.attributeDescriptor(forKeyword: AEKeyword(keySenderAuditTokenAttr))?.data
    else {
      Log.links.info("苹果事件里没有发送方，没理")
      return
    }
    arrive(urls, token: token)
  }

  /// 收到的排进队里，发送方当场先认一次（不是 private：单测直接喂）
  func arrive(_ urls: [URL], token: Data) {
    arriving.append((urls, token, identify(token), .now))
    settleArrivals()
  }

  /// 按到的先后交出去。最前面那条的发送方正在退出（签名查不到了、进程还没被收走）：等它一会儿再认，最多 0.5 s（2026-12-09 真机：
  /// 终端里连发时大约一半走到这里），后面的跟着等——不然「完成」先办了、等着的那条「进行中」后办，活动又挂回去没人收（issue #112）
  private func settleArrivals() {
    while let first = arriving.first {
      if let sender = first.sender ?? identify(first.token) {
        arriving.removeFirst()
        deliver(first.urls, from: sender)
      } else if abs(first.at.timeIntervalSinceNow) > 0.5 {
        arriving.removeFirst()
        Log.links.info("认不出是谁打开的网址，没理")
      } else {
        guard arrival == nil else { return }
        arrival = Task { [weak self] in
          try? await Task.sleep(for: .milliseconds(20))
          self?.arrival = nil
          self?.settleArrivals()
        }
        return
      }
    }
  }

  /// 认发送方：查得到签名的照签名认；发完就退出了的（终端里的 /usr/bin/open、osascript：等不到这里查签名就没了，2026-12-09
  /// 真机实测）同不在 .app 里的，算「命令行」——发网址的 App、浏览器这时都还开着，走不到这一条。还在退出途中的是 nil
  nonisolated static func identify(auditToken: Data) -> Sender? {
    sender(auditToken: auditToken)
      ?? (hasExited(auditToken: auditToken)
        ? Sender(key: cliKey, name: nil, app: nil, bundleID: nil) : nil)
  }

  private func deliver(_ urls: [URL], from sender: Sender) {
    for url in urls {
      if isReady { handle(url, from: sender) } else { queued.append((url, sender)) }
    }
  }

  /// 启动完了（剪贴板、偏好、岛都起来了）：冷启动时先到的照常过一遍
  func ready() {
    isReady = true
    let waiting = queued
    queued = []
    for (url, sender) in waiting { handle(url, from: sender) }
  }

  /// 发送方认好了的一条（不是 private：单测直接喂）
  func handle(_ url: URL, from sender: Sender) {
    guard var link = NotifyLink(url).map(Link.notice) ?? ActivityLink(url).map(Link.activity) else {
      // 日志可记：只有自家网址里的命令名
      Log.links.warning("认不出的网址（\(url.host() ?? "")），没理")
      return
    }
    if sender.app != nil {
      if sender.bundleID == Bundle.main.bundleIdentifier { return }
      if Self.isBrowser(sender) {
        Log.links.info("浏览器（\(sender.key)）发来的提示，没理")
        return
      }
    }
    guard isOn else {
      if speaks("off " + sender.key) { Log.links.info("其他 App 发来的提示关着（\(sender.key)）") }
      return
    }
    if case .activity(var activity) = link, activity.notice.title.isEmpty, activity.state != .end {
      // 标题没写：沿用这件事现在的（挂着的，或者还在等你点允许的）
      guard let title = title(of: activity.id, from: sender.key) else {
        if speaks("title " + sender.key) { Log.links.warning("\(sender.key) 的活动没有标题，没理") }
        return
      }
      activity.notice.title = title
      link = .activity(activity)
    }
    note(sender)
    switch source(sender.key)?.allowed {
    case false?:
      // 被挡下的也刷新「上次发来」：不让它被新来的挤出名单、又问一遍
      touch(sender)
      if speaks("blocked " + sender.key) { Log.links.info("\(sender.key) 不允许，没显示") }
    case true?: open(link, from: sender)
    case nil: ask(sender, link)
    }
  }

  /// 记下最近发来过的（「不再接收」时要照它补进名单）
  func note(_ sender: Sender) {
    if seen.count > 64 { seen.removeAll() }
    seen[sender.key] = sender
  }

  private func open(_ link: Link, from sender: Sender) {
    switch link {
    case .notice(let notice): show(notice, from: sender)
    case .activity(let activity): update(activity, from: sender)
    }
  }

  /// 活动的更新一秒能来好几条：同一句日志一分钟最多记一次
  private func speaks(_ what: String) -> Bool {
    if let last = spoken[what], abs(last.timeIntervalSinceNow) < 60 { return false }
    if spoken.count > 64 { spoken.removeAll() }
    spoken[what] = .now
    return true
  }

  /// 第一次：岛上问「「X」想显示提示」；30 秒没点 = 这次不允许。一次只问一个来源；专注模式开着时不问
  private func ask(_ sender: Sender, _ link: Link) {
    if case .activity(let activity) = link, activity.state != .running {
      // 这件事完了：同一个 id 下次再来算新的一件，照样问
      asked.remove(sender.key + "\n" + activity.id)
      if activity.state == .end {
        // 收掉一件没挂上去的事，不值得问；等着的正是它就不补出来了
        if prompt?.sender.key == sender.key, case .activity(let waiting)? = prompt?.waiting,
          waiting.id == activity.id
        {
          prompt?.waiting = nil
        }
        return
      }
    }
    guard !isFocused() else {
      if speaks("focus " + sender.key) { Log.links.info("专注模式开着，先不问 \(sender.key)") }
      return
    }
    let now = Date.now
    if let open = prompt, now.timeIntervalSince(open.at) < Self.askTime {
      guard open.sender.key == sender.key else {
        if speaks("busy " + sender.key) { Log.links.info("正问着别的来源，\(sender.key) 这次不问") }
        return
      }
      prompt?.waiting = link
      // 问的那条还在岛上（或者还排着）：只换掉等着的那条；被别的提示换走了就再问一次
      if open.shown == nil || island?.content == open.shown { return }
    }
    if case .activity(let activity) = link, activity.state == .running {
      // 同一件事的更新只问一次：每秒来一条的话，没点、点了 × 之后马上又问，就赶不走了
      if asked.count > 64 { asked.removeAll() }
      guard asked.insert(sender.key + "\n" + activity.id).inserted else { return }
    }
    prompt = (sender, link, nil, now, false)
    let content = promptContent(
      sender.name.map { "「\($0)」想显示提示" } ?? "命令行程序想显示提示", dwell: Self.askTime)
    let actions = [
      Island.Action("允许") { [weak self] in self?.answer(sender, allowed: true) },
      Island.Action("不允许") { [weak self] in self?.answer(sender, allowed: false) },
    ]
    whenFree { [weak self] in
      guard let self, self.prompt?.sender.key == sender.key else { return }
      self.prompt?.shown = content
      self.prompt?.at = .now
      self.island?.show(content, actions: actions)
      Log.links.info("问 \(sender.key) 允不允许")
    }
  }

  /// Kitty 自己问「允许 / 不允许」的那条。图标是 Kitty 的：外面来的提示、提问前面永远是它们自己的图标，冒充不了这一句
  func promptContent(_ title: LocalizedStringResource, dwell: Double) -> Island.Content {
    // 不带说明：两个按钮占了地方，标题要放得下（说明会先把标题挤成「…」）
    var content = Island.Content(
      title: title, tone: .info, symbol: "bell.badge.fill",
      leading: .source(NSApp.applicationIconImage))
    // 两个按钮一开始就露着（同挂着的提醒的排法），照常到点收
    content.isPinned = true
    content.dwell = dwell
    return content
  }

  /// 岛上换成问「能不能带按钮」的那条（PublicLinks+Ask）
  func promptForButtons(_ sender: Sender, _ content: Island.Content) {
    prompt = (sender, nil, content, .now, true)
    island?.show(
      content,
      actions: [
        Island.Action("允许") { [weak self] in self?.answer(sender, allowed: true, buttons: true) },
        Island.Action("不允许") { [weak self] in self?.answer(sender, allowed: false, buttons: true) },
      ])
    Log.links.info("问 \(sender.key) 能不能带按钮")
  }

  /// 问「能不能带按钮」的那条没等到回答就没了
  func dropPrompt() { prompt = nil }

  /// buttons：答的是「能不能带按钮」。以前允许过显示提示的，只记这一样；头一次来的，允许就两样都允许、不允许就都不允许
  private func answer(_ sender: Sender, allowed: Bool, buttons: Bool = false) {
    // 先取下来再记：一记名单，偏好的通知当场就回到 defaultsChanged，可能马上接着问下一样
    let open = prompt?.sender.key == sender.key ? prompt : nil
    if open != nil { prompt = nil }
    if buttons {
      record(sender, allowed: source(sender.key)?.allowed ?? allowed, asks: allowed)
    } else {
      record(sender, allowed: allowed)
    }
    // 答过了：以后在设置里移除它，正在跑的那件事也要能再问
    asked = asked.filter { !$0.hasPrefix(sender.key + "\n") }
    if allowed, isOn, let open, let waiting = open.waiting {
      self.open(waiting, from: open.sender)
    }
    tend()
  }

  private func show(_ notice: NotifyLink, from sender: Sender) {
    let leading = Island.Leading.source(icon(of: sender))
    let focused = isFocused()
    switch throttle.admit(sender.key, text: notice.title + "\n" + (notice.body ?? ""), at: .now) {
    case .drop:
      return
    case .mute:
      Log.links.info("\(sender.key) 发得太频繁，停 1 分钟")
      guard !focused else { return }
      let title: LocalizedStringResource
      if let name = sender.name {
        title = "「\(name)」发得太频繁，先停 1 分钟"
      } else {
        title = "命令行程序发得太频繁，先停 1 分钟"
      }
      whenFree { [weak self] in self?.island?.show(title, tone: .warning, leading: leading) }
      return
    case .show:
      break
    }
    touch(sender)
    let tone: Island.Tone =
      switch notice.level {
      case .info: .info
      case .success: .success
      case .warning: .warning
      case .error: .error
      }
    var content = Island.Content(
      title: "\(notice.title)", detail: notice.body.map { "\($0)" }, tone: tone,
      symbol: Island.symbol(for: tone), leading: leading)
    content.dwell = notice.duration
    content.origin = Island.Origin(name: sender.name, key: sender.key)
    let actions = actions(for: notice, from: sender)
    Log.links.info(
      "\(sender.key) 发来一条 \(notice.level.rawValue)")
    // 它正带按钮问着你（PublicLinks+Ask）：这时又来的多半就是催这一问的（Claude Code 等了 6 秒会发「需要你确认」），排到你点完再出
    // 就是一句过时的话
    let isAsking = island?.pinOwner == Self.pinOwner && questions.first?.sender.key == sender.key
    guard !focused, !isAsking else {
      // 专注模式开着：同系统通知，不弹，只记进最近的提示
      island?.remember(content, actions: actions)
      return
    }
    whenFree(
      run: { [weak self] in
        self?.island?.show(content, actions: actions)
        self?.chime(notice.sound)
      },
      expire: { [weak self] in self?.island?.remember(content, actions: actions) })
  }

  // MARK: 活动（issue #112）

  /// 进行中：记下来、稍后放上岛；完成 / 失败：收掉，按 notify 一条出（没挂过的也出）；end：静默收掉
  private func update(_ link: ActivityLink, from sender: Sender) {
    guard link.state == .running else {
      let ended = ledger.remove { $0.link.id == link.id && $0.sender.key == sender.key }
      takeDown(ended, link.state.rawValue)
      if link.state != .end { show(link.notice, from: sender) }
      return
    }
    touch(sender)
    let isNew = ledger.entry(link.id, from: sender.key) == nil
    guard let yielded = ledger.update(link, from: sender, at: .now) else {
      if speaks("full " + sender.key) { Log.links.info("\(sender.key) 的活动挂满了，新的没收") }
      return
    }
    takeDown(yielded, "yielded")
    if isNew, speaks("hung " + sender.key) {
      Log.links.info("\(sender.key) 挂上一个活动，现在 \(ledger.entries.count) 个")
    }
    sync()
    expire()
  }

  /// 这件事现在的标题：挂着的，或者还在等你点允许的
  private func title(of id: String, from source: String) -> String? {
    if let entry = ledger.entry(id, from: source) { return entry.link.notice.title }
    guard prompt?.sender.key == source, case .activity(let waiting)? = prompt?.waiting,
      waiting.id == id
    else { return nil }
    return waiting.notice.title
  }

  /// 记下的放上岛：离上一次不到 syncGap 秒就到点再放（中间的只留最后一次）。刘海岛插件没添加时岛不收，添加了再补
  private func sync() {
    guard syncing == nil else { return }
    let passed = abs(synced.timeIntervalSinceNow)
    guard passed >= Self.syncGap else {
      syncing = Task { [weak self] in
        try? await Task.sleep(for: .seconds(Self.syncGap - passed))
        self?.syncing = nil
        self?.sync()
      }
      return
    }
    guard let island, island.hasExtras else { return }
    let stale = ledger.takeStale { key in !island.activities.contains { $0.id == key } }
    guard !stale.isEmpty else { return }
    synced = .now
    for entry in stale { island.setActivity(activity(for: entry)) }
  }

  private func activity(for entry: ActivityLink.Ledger.Entry) -> Island.Activity {
    let notice = entry.link.notice
    let remove = Island.Action("移除") { [weak self] in
      guard let self else { return }
      self.ledger.dismiss(entry.key)
      self.takeDown([entry], "removed")
    }
    var activity = Island.Activity(
      id: entry.key, kind: .external, title: notice.title, detail: notice.body,
      symbol: Island.symbol(for: .progress),
      trailing: entry.link.progress.map { .fraction($0) } ?? .none,
      actions: actions(for: notice, from: entry.sender) + [remove])
    activity.origin = Island.Origin(name: entry.sender.name, key: entry.sender.key)
    activity.icon = icon(of: entry.sender)
    return activity
  }

  private func takeDown(_ entries: [ActivityLink.Ledger.Entry], _ reason: String) {
    for entry in entries {
      island?.endActivity(entry.key)
      if speaks(reason + " " + entry.sender.key) {
        Log.links.info("\(entry.sender.key) 的一个活动收掉（\(reason)）")
      }
    }
  }

  /// 每分钟看一次，太久没更新的收掉；都没了就停
  private func expire() {
    guard expiring == nil else { return }
    expiring = Task { [weak self] in
      try? await Task.sleep(for: .seconds(60))
      guard let self else { return }
      self.expiring = nil
      self.takeDown(self.ledger.expire(at: .now), "expired")
      if !self.ledger.entries.isEmpty { self.expire() }
    }
  }

  /// 偏好变了（AppDelegate）：总开关关了、来源被关掉 / 移除了，它挂着的、问着的当场收；刘海岛插件刚添加就把还在跑的补上去
  func defaultsChanged() {
    if !questions.isEmpty { tend() }
    if isOn { socket?.start() } else { socket?.stop() }
    guard !ledger.entries.isEmpty else { return }
    let allowed = isOn ? Self.sources(in: defaults).filter(\.allowed).map(\.key) : []
    takeDown(ledger.remove { !allowed.contains($0.sender.key) }, "revoked")
    sync()
  }

  /// 某个 App 退出了（path：解开替身以后的位置；不是 private：单测直接喂）：它挂着的、问着的当场收，没人会来结束了
  func senderQuit(_ path: String) {
    withdraw { $0.app.map(NotifyLink.realPath) == path }
    takeDown(ledger.remove { $0.sender.app.map(NotifyLink.realPath) == path }, "quit")
  }

  // MARK: 排队、出声、按钮

  /// 岛不忙就当场做；忙着（自家进行中的、带按钮的、挂着的提醒、那一张）就排着，每半秒看一次，空了按先后做。
  /// 最多排 holdLimit 条（挤掉最早的）、排 holdTime 秒，过期的做 expire
  private func whenFree(run: @escaping () -> Void, expire: (() -> Void)? = nil) {
    guard island?.holdsOutside == true || !held.isEmpty else { return run() }
    held.append((.now, run, expire))
    if held.count > Self.holdLimit { held.removeFirst().expire?() }
    guard pump == nil else { return }
    pump = Task { [weak self] in
      while let self, !self.held.isEmpty {
        try? await Task.sleep(for: .milliseconds(500))
        while let first = self.held.first, Date.now.timeIntervalSince(first.at) > Self.holdTime {
          self.held.removeFirst().expire?()
        }
        if !self.held.isEmpty, self.island?.holdsOutside != true { self.held.removeFirst().run() }
      }
      self?.pump = nil
    }
  }

  /// 响一声（提示出来的那一刻）：网址里没要、设置里选了「不响」、正在录屏录音、离上一声不到 soundGap 秒时不响。
  /// 网址里写的名字这台 Mac 上没有，响设置里那一声；都没有响玻璃
  private func chime(_ request: NotifyLink.Sound?) {
    guard let request, !Chime.isRecording(), Date.now.timeIntervalSince(lastSound) >= Self.soundGap
    else { return }
    let chosen = defaults.string(forKey: Prefs.externalSound) ?? Reminder.defaultChime
    guard !chosen.isEmpty else { return }
    let named: NSSound? =
      if case .named(let name) = request { ReminderSound.sound(for: name) } else { nil }
    guard
      let sound = named ?? ReminderSound.sound(for: chosen) ?? NSSound(named: Reminder.defaultChime)
    else { return }
    lastSound = .now
    playing?.stop()
    playing = sound
    sound.play()
    Task { [weak self] in
      try? await Task.sleep(for: .seconds(Self.soundLimit))
      guard let self, self.playing === sound else { return }
      sound.stop()
      self.playing = nil
    }
  }

  /// 点岛时做什么：openUrl 能开的（opener）是「打开 <域名>」或「打开「X」」（X 是系统登记的打开方式，不是网址里报的）；
  /// bundleId 是装着的 App 就「打开「X」」（没开着就打开它，开着就切到前面）。两个指到同一个 App 时只留前一个（它还能定位）
  private func actions(for notice: NotifyLink, from sender: Sender) -> [Island.Action] {
    var actions: [Island.Action] = []
    var linked: URL?
    if let url = notice.openURL {
      let scheme = url.scheme?.lowercased()
      if let opener = Self.opener(of: url, from: sender) {
        if scheme == "https" || scheme == "http" {
          // 域名照网址里的写法（国际化域名是 xn-- 那种，认得出是不是长得像的假域名），再收拾一遍
          let host = NotifyLink.clean(
            url.host(percentEncoded: true) ?? "", limit: 60, keepsLines: false)
          actions.append(
            Island.Action("打开 \(host)", opens: true) { NSWorkspace.shared.open(url) })
        } else {
          linked = opener
          actions.append(
            Island.Action(Self.openTitle(Self.appName(opener)), opens: true) {
              // 交给按钮上写的那一个：同一个协议能有几个 App 认领，默认的那个之后也可能换
              NSWorkspace.shared.open(
                [url], withApplicationAt: opener, configuration: NSWorkspace.OpenConfiguration())
            })
        }
      } else if speaks("scheme " + sender.key) {
        // 日志可记：只有协议名
        Log.links.warning("\(sender.key) 给的网址不能打开（\(scheme ?? "")）")
      }
    }
    if let id = notice.bundleID,
      let app = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id),
      linked.map(NotifyLink.realPath) != NotifyLink.realPath(app)
    {
      actions.append(
        Island.Action(Self.openTitle(Self.appName(app)), opens: true) {
          NSWorkspace.shared.openApplication(
            at: app, configuration: NSWorkspace.OpenConfiguration())
        })
    }
    return actions
  }

  /// openUrl 点了交给哪个 App（只问系统的登记，不打开）；nil = 不能开（NotifyLink.opens）
  static func opener(of url: URL, from sender: Sender) -> URL? {
    let handler = NSWorkspace.shared.urlForApplication(toOpen: url)
    return NotifyLink.opens(
      url, handler: handler, claimants: NSWorkspace.shared.urlsForApplications(toOpen: url),
      sender: sender.app, ownSchemes: ownSchemes) ? handler : nil
  }

  /// App 的名字，画到按钮、来源行上之前收拾过
  nonisolated static func appName(_ app: URL) -> String {
    NotifyLink.clean(AppCatalog.systemName(path: app.path), limit: 40, keepsLines: false)
  }

  /// 按钮「打开「X」」（显式 key：目录里原有的「打开「%@」」是说明里的 Opens “%@”）
  static func openTitle(_ name: String) -> LocalizedStringResource {
    LocalizedStringResource(
      "links.openApp", defaultValue: "打开「\(name)」", comment: "岛上的按钮：切到这个 App")
  }

  /// 来源的图标（同一个 App 只读一次）；命令行 nil
  func icon(of sender: Sender) -> NSImage? {
    guard let app = sender.app else { return nil }
    if let icon = icons[app.path] { return icon }
    if icons.count > 64 { icons.removeAll() }
    let icon = NSWorkspace.shared.icon(forFile: app.path)
    icons[app.path] = icon
    return icon
  }

  /// 系统因为这次打开网址把本 App 拉到了前台（调用方没写 open -g）：交还给原来的 App。本 App 本来就在前台、开着自己的
  /// 普通窗口（设置窗……）时是你自己在用，不动；在前台却没有普通窗口（激活比这里先落定）照样还。激活不一定当场落定，盯 0.5 s
  private func giveBackFront(wasActive: Bool) {
    if wasActive {
      let ownWindow = NSApp.windows.contains {
        $0.isVisible && !($0 is NSPanel) && $0.canBecomeMain
      }
      if !ownWindow { NSApp.deactivate() }
      return
    }
    Task {
      for _ in 0..<25 {
        if NSApp.isActive {
          NSApp.deactivate()
          return
        }
        try? await Task.sleep(for: .milliseconds(20))
      }
    }
  }

  // MARK: 名单

  /// 名单里的这一个；没有是 nil
  func source(_ key: String) -> Source? {
    Self.sources(in: defaults).first { $0.key == key }
  }

  /// 问过以后记下允许 / 不允许
  private func record(_ sender: Sender, allowed: Bool, asks: Bool? = nil) {
    var sources = Self.sources(in: defaults)
    sources.removeAll { $0.key == sender.key }
    sources.append(
      Source(
        key: sender.key, name: sender.name, path: sender.app?.path, allowed: allowed, asks: asks,
        lastSeen: .now))
    Self.save(sources, in: defaults)
  }

  /// 发来了一条：更新上次发来的时刻（一分钟内只写一次，免得每条都写偏好）、名字和位置
  func touch(_ sender: Sender) {
    var sources = Self.sources(in: defaults)
    guard let index = sources.firstIndex(where: { $0.key == sender.key }),
      Date.now.timeIntervalSince(sources[index].lastSeen) > 60
        || sources[index].name != sender.name || sources[index].path != sender.app?.path
    else { return }
    sources[index].lastSeen = .now
    sources[index].name = sender.name
    sources[index].path = sender.app?.path
    Self.save(sources, in: defaults)
  }

  /// 改允不允许（卡片上的「不再接收」）；名单里已经没有它（设置里移除了、被挤出去了）就照最近发来的补上
  func setAllowed(_ key: String, _ allowed: Bool) {
    var sources = Self.sources(in: defaults)
    guard let index = sources.firstIndex(where: { $0.key == key }) else {
      if let sender = seen[key] { record(sender, allowed: allowed) }
      return
    }
    sources[index].allowed = allowed
    Self.save(sources, in: defaults)
    defaultsChanged()
  }

  nonisolated static func decode(_ data: Data?) -> [Source] {
    data.flatMap { try? JSONDecoder().decode([Source].self, from: $0) } ?? []
  }

  static func sources(in defaults: UserDefaults) -> [Source] {
    decode(defaults.data(forKey: Prefs.externalSources))
  }

  /// 名单编成存进偏好的样子：新发来的在前，最多 maxSources 个（设置页经 @AppStorage 写它）
  nonisolated static func encode(_ sources: [Source]) -> Data? {
    try? JSONEncoder().encode(
      Array(sources.sorted { $0.lastSeen > $1.lastSeen }.prefix(maxSources)))
  }

  static func save(_ sources: [Source], in defaults: UserDefaults) {
    defaults.set(encode(sources), forKey: Prefs.externalSources)
  }

  // MARK: 认发送方

  /// 审计令牌 → 签名里的位置 → 最外层的 .app（没有就是命令行）
  /// ponytail: 团队取自发网址的那段代码（可能是 .app 里的辅助程序），bundle id 取最外层的 .app：把别家签名的辅助程序塞进
  /// 自己做的同名 .app 里能借到它的团队；要更严就再核最外层 .app 的签名（大包整个验一遍要几百毫秒）
  nonisolated static func sender(auditToken: Data) -> Sender? {
    sender([kSecGuestAttributeAudit: auditToken] as CFDictionary)
  }

  /// 按进程号认（AskSocket 沿父进程往上找到的那个 App；它的子进程正连着，这会儿还开着）
  nonisolated static func sender(pid: pid_t) -> Sender? {
    sender([kSecGuestAttributePid: pid] as CFDictionary)
  }

  nonisolated private static func sender(_ guest: CFDictionary) -> Sender? {
    var code: SecCode?
    guard SecCodeCopyGuestWithAttributes(nil, guest, [], &code) == errSecSuccess, let code
    else { return nil }
    var staticCode: SecStaticCode?
    var location: CFURL?
    guard SecCodeCopyStaticCode(code, [], &staticCode) == errSecSuccess, let staticCode,
      SecCodeCopyPath(staticCode, [], &location) == errSecSuccess, let location
    else { return nil }
    guard let appPath = outermostApp((location as URL).path) else {
      return Sender(key: cliKey, name: nil, app: nil, bundleID: nil)
    }
    let app = URL(filePath: appPath)
    let bundleID = Bundle(url: app)?.bundleIdentifier
    return Sender(
      key: key(
        bundleID: bundleID ?? app.lastPathComponent, team: verifiedTeam(code, staticCode),
        path: appPath),
      name: appName(app), app: app, bundleID: bundleID)
  }

  /// 审计令牌里的进程号（audit_token_t 的第 6 个字；纯函数）
  nonisolated static func pid(auditToken: Data) -> pid_t? {
    guard auditToken.count == MemoryLayout<audit_token_t>.size else { return nil }
    let token = auditToken.withUnsafeBytes { $0.loadUnaligned(as: audit_token_t.self) }
    return pid_t(bitPattern: token.val.5)
  }

  /// 发网址的那个进程已经退出了（查不到签名的原因是它没了，不是别的）。
  /// 已经退出、只剩一个等父进程收走的僵尸也算（它的签名同样查不到了）
  nonisolated static func hasExited(auditToken: Data) -> Bool {
    guard let pid = pid(auditToken: auditToken), pid > 0 else { return false }
    // sysctl 认得出僵尸（proc_pidinfo 对僵尸直接失败、kill(pid, 0) 照样成功，2026-12-09 单测实测）
    var info = kinfo_proc()
    var size = MemoryLayout<kinfo_proc>.stride
    var mib: [Int32] = [CTL_KERN, KERN_PROC, KERN_PROC_PID, pid]
    guard sysctl(&mib, u_int(mib.count), &info, &size, nil, 0) == 0 else { return false }
    // 没有这个进程了（size 是 0），或者只剩僵尸（SZOMB = 5，sys/proc.h，Swift 里没导进来）
    return size == 0 || info.kp_proc.p_stat == 5
  }

  /// 签名里的团队：只有证书链到 Apple、叶子证书的 OU 就是这个团队时才算（同 FinderLink.signed；自签、临时签名里能随便写一个）
  nonisolated static func verifiedTeam(_ code: SecCode, _ staticCode: SecStaticCode) -> String? {
    var info: CFDictionary?
    guard
      SecCodeCopySigningInformation(
        staticCode, SecCSFlags(rawValue: kSecCSSigningInformation), &info) == errSecSuccess,
      let team = (info as? [String: Any])?[kSecCodeInfoTeamIdentifier as String] as? String,
      isTeamID(team)
    else { return nil }
    var requirement: SecRequirement?
    let text = "anchor apple generic and certificate leaf[subject.OU] = \"\(team)\""
    guard SecRequirementCreateWithString(text as CFString, [], &requirement) == errSecSuccess,
      let requirement, SecCodeCheckValidity(code, [], requirement) == errSecSuccess
    else { return nil }
    return team
  }

  /// 团队编号只认大写字母和数字（拼进签名要求的文字里，别让引号混进去；纯函数）
  nonisolated static func isTeamID(_ text: String) -> Bool {
    (1...20).contains(text.count)
      && text.unicodeScalars.allSatisfy { ("A"..."Z").contains($0) || ("0"..."9").contains($0) }
  }

  /// 认来源的 key（纯函数）：有团队的按团队 + bundle id（更新、挪位置都还认得），没有的按 bundle id + 位置
  nonisolated static func key(bundleID: String, team: String?, path: String) -> String {
    if let team, !team.isEmpty { return "team:\(team):\(bundleID)" }
    return "app:\(bundleID)@\(path)"
  }

  /// 路径里最外层的 .app（Chrome 的 Helper.app 算 Chrome）；不在 .app 里是 nil（纯函数）
  nonisolated static func outermostApp(_ path: String) -> String? {
    var parts: [Substring] = []
    for part in path.split(separator: "/") {
      parts.append(part)
      if part.lowercased().hasSuffix(".app") { return "/" + parts.joined(separator: "/") }
    }
    return nil
  }

  /// 系统登记成能打开 https 网址的 App 都算浏览器：按 bundle id 比，比不了再按解开替身的位置比
  static func isBrowser(_ sender: Sender) -> Bool {
    guard let probe = URL(string: "https://example.com"), let app = sender.app else { return false }
    let path = app.resolvingSymlinksInPath().path
    return NSWorkspace.shared.urlsForApplications(toOpen: probe).contains { handler in
      if let id = sender.bundleID, Bundle(url: handler)?.bundleIdentifier == id { return true }
      return handler.resolvingSymlinksInPath().path == path
    }
  }

  /// 同上，只有 bundle id 的时候（正在播放：浏览器里放的不查歌词）
  static func isBrowser(bundleID: String) -> Bool {
    guard let probe = URL(string: "https://example.com") else { return false }
    return NSWorkspace.shared.urlsForApplications(toOpen: probe).contains {
      Bundle(url: $0)?.bundleIdentifier == bundleID
    }
  }
}
