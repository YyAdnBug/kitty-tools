// 慢启动的 App 抢走热键面板的键盘时拿回来（2026-12-08 拍板「全部按推荐」，拍板页
// https://claude.ai/artifact/Qisjq3QGScsAkyjh3VdeKR，PLAN §10「面板焦点」，mac-overlay-panel §2）。
// 点开一个启动慢的 App、它还没起来就按快捷键呼出面板：面板不激活本 App（mac-overlay-panel §1），系统看不出你已经转去做别的事，
// 那个 App 启动时的那次激活照样批下来、把键盘拿走（Apple：访达启动的 App 只在「用户激活了别的 App」时才安静地留在后面）。
// 本机 27.0.1 探针：它**还没启动完**就被激活（isFinishedLaunching = false），面板 5–10 ms 后 resignKey，didLaunch 再晚约 70 ms；
// 光 makeKey（不激活本 App、没有用户操作）就当场拿回、稳得住；从后台调原 App 的 activate() 前台也回得去。
// 判据（steals，纯函数配单测）：① 抢走键盘的 App 在这次呼出之前就开始启动了（launchDate 早于呼出：面板里打开的不算）；
// ② 这次激活是它启动时那一下（还没启动完，或启动完不到 2 秒）；③ 呼出以后你没在本 App 以外按下过鼠标（含程序坞、菜单栏）、
// 没按过没进本 App 的键（⌘Tab、别的 App 的快捷键；呼出面板那一下算自己的）、没切过桌面；同一次呼出对同一个 App 最多拿 3 次（防互抢）。
// 已经开着的 App 自己跳出来（打开大文件、弹登录框）不算，这次不管（拍板 D5）。
// 拿回：前台先还给它之前的那个 App（慢 App 开在后面，粘贴、对前台 App 的命令落回原 App，D3），等它到前台（最多 0.5 s）再 makeKey；
// 还不回去（原 App 退出了、前台原来是本 App 自己）就只拿键盘。makeKey 之前再核一遍（actedSince 等）：等的这一会儿你点了别处、
// ⌘Tab 走了、切了桌面、叫出了本 App 别的窗口，或者这次呼出已经结束，就不拿，照不是这一下处理（翻译浮窗、启动台收起）。
// 用的：拿键盘呼出的 OverlayPanel（剪贴板、启动器、翻译浮窗、快速记一条、主界面、选状态的面板）和启动台，各自一次呼出一份。

import AppKit

@MainActor
final class LaunchSteal {
  /// 判这一下要不要拿回来用的数，时刻都是开机以来的秒数（ProcessInfo.systemUptime、NSEvent.timestamp 同一个钟）
  struct Signals {
    /// 这次呼出的时刻（再按一次快捷键把它拿回来也算）
    var summonedAt: TimeInterval
    /// 面板丢 key 的时刻
    var lostAt: TimeInterval
    /// 抢走键盘的 App 在这次呼出之前就开始启动了
    var launchedBeforeOpen: Bool
    var finishedLaunching: Bool
    /// 它启动完（didLaunch）的时刻；没看到是 nil
    var finishedAt: TimeInterval?
    /// 丢 key 那一刻：最近一次真的按键 / 鼠标按下（硬件来的），和本 App 自己收到的最近一次
    var hidKey: TimeInterval
    var ownKey: TimeInterval
    var hidClick: TimeInterval
    var ownClick: TimeInterval
    var spaceChanged: TimeInterval
    /// 这次呼出已经从它手里拿回过几次
    var taken: Int
  }

  /// 是不是「呼出前点开的慢 App 启动时那一下」（文件头 ①②③）
  static func steals(_ s: Signals) -> Bool {
    guard s.launchedBeforeOpen, s.taken < 3, !userActed(s) else { return false }
    return !s.finishedLaunching || s.finishedAt.map { s.lostAt - $0 <= 2 } == true
  }

  /// 呼出以后、丢 key 之前你在别处做了事：硬件来的按键 / 点击比本 App 收到的那次还新（差过 50 ms：⌘Tab 的 Tab、
  /// 别的 App 的快捷键、点了程序坞或别处），或者切了桌面。本 App 收到的那次在呼出时记成呼出那一刻，所以呼出之前的不算。
  /// 按键不算丢 key 前 30 ms 以内的：正打着字时键盘被抢走，丢 key 的消息晚到 5–10 ms，这几下是落进慢 App 的字，
  /// 不是你转去别处；点击没有这一说，点了就算
  static func userActed(_ s: Signals) -> Bool {
    let keyElsewhere = s.hidKey > s.ownKey + 0.05 && s.hidKey < s.lostAt - 0.03
    let clickElsewhere = s.hidClick > s.ownClick + 0.05 && s.hidClick <= s.lostAt
    let spaceMoved = s.spaceChanged > s.summonedAt && s.spaceChanged <= s.lostAt
    return keyElsewhere || clickElsewhere || spaceMoved
  }

  /// 丢 key 之后、要拿回来之前（等原 App 回到前台的那一会儿）你点了别处或切了桌面。按键不算：这时打的字本来就是给面板的
  static func actedSince(
    _ lostAt: TimeInterval, hidClick: TimeInterval, ownClick: TimeInterval,
    spaceChanged: TimeInterval
  ) -> Bool {
    (hidClick > lostAt && hidClick > ownClick + 0.05) || spaceChanged > lostAt
  }

  /// 全 App 一份：App 启动完的时刻、前台的先后、切桌面的时刻、本 App 自己最近收到的按键和鼠标按下。
  /// 第一次有面板拿键盘时装上、之后一直听（只记几个数，不轮询）
  private enum Recent {
    static var finished: [pid_t: TimeInterval] = [:]
    /// 最近几个前台 App（含本 App），最后一个是现在的
    static var fronts: [NSRunningApplication] = []
    static var spaceChanged: TimeInterval = -.infinity
    static var ownKey: TimeInterval = -.infinity
    static var ownClick: TimeInterval = -.infinity
    static var tokens: [Any] = []
  }

  private let openedAt = Date.now
  private var summonedAt = ProcessInfo.processInfo.systemUptime
  private var taken: [pid_t: Int] = [:]
  private var reclaiming = false
  /// 持有者放手了（面板收起）：还在等原 App 回前台的那一轮也不再拿
  private var ended = false
  /// 刚把前台还回去的那个 App 和时刻：它的键盘晚到一拍又把面板的拿走时，再拿一次（不算「失焦」）
  private var restored: (pid: pid_t, at: TimeInterval)?
  /// 拿回来之后调，参数是抢走键盘的那个 App（剪贴板面板等：被它清掉的粘贴目标放回去）
  var onReclaim: ((pid_t) -> Void)?

  init() {
    Self.listen()
    summoned()
    if let front = NSWorkspace.shared.frontmostApplication { Self.noteFront(front) }
  }

  /// 呼出那一下（快捷键、点菜单栏图标）算自己的按键和点击；已经开着、再按快捷键把键盘拿回来时也调
  func summoned() {
    let now = ProcessInfo.processInfo.systemUptime
    summonedAt = now
    Recent.ownKey = max(Recent.ownKey, now)
    Recent.ownClick = max(Recent.ownClick, now)
  }

  /// 面板收起（持有者放手前调）
  func end() { ended = true }

  /// 面板丢了 key（resignKey 里调）：这一刻先记下最近的按键、点击、切桌面，等 50 ms（激活的通知、前台的变化都到齐）
  /// 再看。是慢 App 启动那一下就拿回来；不是就调 otherwise（翻译浮窗、启动台照旧收起）。这一次呼出结束了（持有者放掉了它）、
  /// 面板已经收了或又拿回了 key，就什么都不做
  func keyLost(by panel: NSWindow, otherwise: @escaping () -> Void) {
    let lostAt = ProcessInfo.processInfo.systemUptime
    let atLoss = Signals(
      summonedAt: summonedAt, lostAt: lostAt, launchedBeforeOpen: false, finishedLaunching: true,
      finishedAt: nil,
      hidKey: Self.lastHID([.keyDown], now: lostAt), ownKey: Recent.ownKey,
      hidClick: Self.lastHID(Self.clicks, now: lostAt),
      ownClick: Recent.ownClick, spaceChanged: Recent.spaceChanged, taken: 0)
    Task { [weak self, weak panel] in
      try? await Task.sleep(for: .milliseconds(50))
      // 正在拿回的那一轮最后会再核一遍、自己决定拿还是走 otherwise
      guard let self, !self.ended, let panel, panel.isVisible, !panel.isKeyWindow,
        !self.reclaiming
      else { return }
      var signals = atLoss
      if let thief = self.thief(&signals) {
        await self.reclaim(panel, from: thief, lostAt: lostAt, otherwise: otherwise)
      } else if self.restoredTookKey(), !Self.userActed(atLoss) {
        panel.makeKey()
      } else {
        otherwise()
      }
    }
  }

  /// 现在的前台是不是要拿回来的那个慢 App（丢 key 那一刻的按键、点击已经记在 signals 里，这里补上它自己的）
  private func thief(_ signals: inout Signals) -> NSRunningApplication? {
    // 键盘给了本 App 自己的窗口（sheet、⌘Y 大卡、别的面板）不算
    guard NSApp.keyWindow == nil, let app = NSWorkspace.shared.frontmostApplication,
      app.processIdentifier != getpid()
    else { return nil }
    signals.launchedBeforeOpen = app.launchDate.map { $0 < openedAt } == true
    signals.finishedLaunching = app.isFinishedLaunching
    signals.finishedAt = Recent.finished[app.processIdentifier]
    signals.taken = taken[app.processIdentifier, default: 0]
    return Self.steals(signals) ? app : nil
  }

  private func restoredTookKey() -> Bool {
    guard let restored, ProcessInfo.processInfo.systemUptime - restored.at < 1 else { return false }
    return NSApp.keyWindow == nil
      && NSWorkspace.shared.frontmostApplication?.processIdentifier == restored.pid
  }

  private func reclaim(
    _ panel: NSWindow, from thief: NSRunningApplication, lostAt: TimeInterval,
    otherwise: () -> Void
  ) async {
    taken[thief.processIdentifier, default: 0] += 1
    reclaiming = true
    defer { reclaiming = false }
    var allowed = [thief.processIdentifier]
    // 前台还给慢 App 之前的那个（不是本 App 自己：浮层永远不激活本 App）
    if let back = Recent.fronts.last(where: { $0.processIdentifier != thief.processIdentifier }),
      back.processIdentifier != getpid(), !back.isTerminated, back.activate()
    {
      allowed.append(back.processIdentifier)
      for _ in 0..<25
      where NSWorkspace.shared.frontmostApplication?.processIdentifier != back.processIdentifier {
        try? await Task.sleep(for: .milliseconds(20))
      }
      // 等它自己的窗口当上 key 再拿，不然它晚到的那一下又把键盘拿走
      try? await Task.sleep(for: .milliseconds(50))
      if NSWorkspace.shared.frontmostApplication?.processIdentifier == back.processIdentifier {
        restored = (back.processIdentifier, ProcessInfo.processInfo.systemUptime)
      }
    }
    guard !ended, panel.isVisible, !panel.isKeyWindow else { return }
    // 等的这一会儿你点了别处、切了桌面、⌘Tab 去了别的 App（前台不是它俩）、叫出了本 App 别的窗口：那是你要去的地方，
    // 不拿，照不是这一下处理
    let moved = Self.actedSince(
      lostAt, hidClick: Self.lastHID(Self.clicks, now: ProcessInfo.processInfo.systemUptime),
      ownClick: Recent.ownClick, spaceChanged: Recent.spaceChanged)
    guard !moved, NSApp.keyWindow == nil,
      let front = NSWorkspace.shared.frontmostApplication?.processIdentifier,
      allowed.contains(front)
    else { return otherwise() }
    panel.makeKey()
    onReclaim?(thief.processIdentifier)
  }

  private static let clicks: [CGEventType] = [.leftMouseDown, .rightMouseDown, .otherMouseDown]

  /// 最近一次硬件来的这几种事件的时刻（不要授权；合成的事件不算）
  private static func lastHID(_ types: [CGEventType], now: TimeInterval) -> TimeInterval {
    let ages = types.map { CGEventSource.secondsSinceLastEventType(.hidSystemState, eventType: $0) }
    return now - (ages.min() ?? .infinity)
  }

  private static func noteFront(_ app: NSRunningApplication) {
    Recent.fronts.removeAll { $0.processIdentifier == app.processIdentifier }
    Recent.fronts.append(app)
    if Recent.fronts.count > 4 { Recent.fronts.removeFirst() }
  }

  private static func listen() {
    guard Recent.tokens.isEmpty else { return }
    let center = NSWorkspace.shared.notificationCenter
    Recent.tokens = [
      center.addObserver(
        forName: NSWorkspace.didLaunchApplicationNotification, object: nil, queue: .main
      ) { note in
        let pid = (note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)?
          .processIdentifier
        MainActor.assumeIsolated {
          let now = ProcessInfo.processInfo.systemUptime
          Recent.finished = Recent.finished.filter { now - $0.value < 10 }
          if let pid { Recent.finished[pid] = now }
        }
      },
      center.addObserver(
        forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
      ) { note in
        let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
        MainActor.assumeIsolated { if let app { noteFront(app) } }
      },
      center.addObserver(
        forName: NSWorkspace.activeSpaceDidChangeNotification, object: nil, queue: .main
      ) { _ in
        MainActor.assumeIsolated { Recent.spaceChanged = ProcessInfo.processInfo.systemUptime }
      },
    ]
    let mask: NSEvent.EventTypeMask = [.keyDown, .leftMouseDown, .rightMouseDown, .otherMouseDown]
    if let local = NSEvent.addLocalMonitorForEvents(
      matching: mask,
      handler: { event in
        MainActor.assumeIsolated {
          if event.type == .keyDown {
            Recent.ownKey = event.timestamp
          } else {
            Recent.ownClick = event.timestamp
          }
        }
        return event
      })
    {
      Recent.tokens.append(local)
    }
  }
}
