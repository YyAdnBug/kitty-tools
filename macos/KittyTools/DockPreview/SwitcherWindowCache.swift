// 窗口切换器的窗口缓存（PR #119，Pinocchiocc；2026-12-28 合进来时改过）：记着每个 App 上次读到的窗口，每次打开拿窗口服务器的
// 全表核对，没变的不再问辅助功能。
// 慢的不是 App 多，是个别 App 不回话：开着没用的「系统设置」被系统压着打盹，读一次要 32–1324 毫秒，整个切换器跟着等，超过 0.25 秒还会
// 30 秒不列（本机 27.3，量的数在 PLAN §10「窗口切换器」）。
// 不挂常驻监听：开关窗口、改标题、移动、最小化、换桌面，窗口服务器的全表里都看得出来，和听通知一样快；监听挂不上就一直旧着
// （AltTab #6031 同类），还得每换一次桌面把所有 App 重读一遍。看不出来的（关闭钮、App 只改了辅助功能里的标题）靠收起后复核（recheckSoon）。
// 只存靠得住的：读的时候 App 没回话的、和屏上对不上的、有置顶窗口的都不存（isPartial、settled），不然少一扇会一直少（AltTab #6164 同类）。
import AppKit

@MainActor final class SwitcherWindowCache {
  struct Snapshot {
    let windows: [DockWindow]
    let elements: [CGWindowID: AXUIElement]
    let closable: Set<CGWindowID>
  }

  private struct Record {
    let app: NSRunningApplication
    let hidden: Bool
    let server: [DockWindows.ServerEntry]
    let snapshot: Snapshot
    let readAt: TimeInterval
    /// 读这一遍花了多久（秒）
    let cost: TimeInterval
  }

  private var records: [pid_t: Record] = [:]
  private var rechecking: Task<Void, Never>?
  /// 这一次打开当场重读了几个 App（记日志用，reconcile 清零）
  private(set) var reads = 0

  /// 收起过多久再复核：别跟切窗口抢主线程
  static let recheckDelay: Duration = .seconds(1)
  /// 放了这么久（秒）的，全表里没变也再读一遍
  static let maxAge: TimeInterval = 60

  /// 每次打开先叫：正在复核的停下，退出了的、设成不列的 App 忘掉
  func reconcile(_ apps: [NSRunningApplication]) {
    rechecking?.cancel()
    reads = 0
    let allowed = Set(apps.map(\.processIdentifier))
    records = records.filter { allowed.contains($0.key) && !$0.value.app.isTerminated }
  }

  func clear() {
    rechecking?.cancel()
    rechecking = nil
    records.removeAll()
  }

  /// 这个 App 上次读到的记着没有：记着的读得再慢也不用 30 秒不列，没变就不会再问它
  func holds(_ pid: pid_t) -> Bool { records[pid] != nil }

  func snapshot(_ app: NSRunningApplication, server: [DockWindows.ServerEntry]) -> Snapshot {
    // 没有屏幕录制授权时全表里没有标题，改了名看不出来：照旧每次现读
    guard Permissions.isScreenRecordingAllowed else { return read(app, server).0 }
    return resolve(
      app, pid: app.processIdentifier, hidden: app.isHidden, server: server
    ) { read(app, server) }
  }

  private func read(_ app: NSRunningApplication, _ server: [DockWindows.ServerEntry])
    -> (Snapshot, Bool)
  {
    reads += 1
    let reader = DockWindows()
    let snapshot = reader.readSnapshot(app, server: server)
    return (snapshot, reader.isPartial || !Self.settled(snapshot.windows, server: server))
  }

  /// 没变就用上次的，不碰辅助功能。读得不完整（read 的第二个值）的只用这一次，下次接着读
  func resolve(
    _ app: NSRunningApplication, pid: pid_t, hidden: Bool, server: [DockWindows.ServerEntry],
    read: () -> (Snapshot, Bool)
  ) -> Snapshot {
    let normal = Self.normal(server)
    if let previous = records[pid], previous.app.isEqual(app), previous.hidden == hidden,
      previous.server == normal
    {
      return previous.snapshot
    }
    return store(app, pid: pid, hidden: hidden, normal: normal, read: read)
  }

  @discardableResult private func store(
    _ app: NSRunningApplication, pid: pid_t, hidden: Bool, normal: [DockWindows.ServerEntry],
    read: () -> (Snapshot, Bool)
  ) -> Snapshot {
    let start = ProcessInfo.processInfo.systemUptime
    let (snapshot, partial) = read()
    let now = ProcessInfo.processInfo.systemUptime
    records[pid] =
      partial
      ? nil
      : Record(
        app: app, hidden: hidden, server: normal, snapshot: snapshot, readAt: now, cost: now - start
      )
    return snapshot
  }

  /// 切换器收起后复核：全表里变了的（刚切过去的那扇还原了、换了桌面）、放久了的再读一遍，读一个 App 让一次主线程。上次读得慢的不读：
  /// 不值得在背后把主线程拖住一秒，等下次打开、全表里真变了再说
  func recheckSoon() {
    rechecking?.cancel()
    guard !records.isEmpty else { return }
    rechecking = Task { [weak self] in
      try? await Task.sleep(for: Self.recheckDelay)
      guard !Task.isCancelled, let self, Permissions.isAccessibilityTrusted,
        Permissions.isScreenRecordingAllowed
      else { return }
      let groups = Dictionary(grouping: DockWindows.serverEntries(pid: nil), by: \.pid)
      for (pid, record) in records {
        let server = groups[pid] ?? []
        let hidden = record.app.isHidden
        let normal = Self.normal(server)
        let age = ProcessInfo.processInfo.systemUptime - record.readAt
        guard !record.app.isTerminated, record.cost < WindowSwitcher.slowRead,
          age > Self.maxAge || record.hidden != hidden || record.server != normal
        else { continue }
        store(record.app, pid: pid, hidden: hidden, normal: normal) {
          read(record.app, server)
        }
        try? await Task.sleep(for: .milliseconds(12))
        guard !Task.isCancelled else { return }
      }
    }
  }

  // MARK: 纯函数

  /// 全表里拿来核对的：普通窗口，按编号排（前后顺序每次现读，换了不算变；菜单、气泡不在第 0 层）
  static func normal(_ server: [DockWindows.ServerEntry]) -> [DockWindows.ServerEntry] {
    server.filter { $0.layer == 0 }.sorted { $0.id < $1.id }
  }

  /// 列出来露着的几扇，正好就是全表里此刻画在屏上的几扇。窗口刚开、刚关的那一下两边有先后（App 忙时更久），那时读到的存下来，
  /// 全表之后不再变，就会一直少一扇或者多一扇
  static func settled(_ windows: [DockWindow], server: [DockWindows.ServerEntry]) -> Bool {
    let onScreen = server.filter {
      $0.layer == 0 && $0.onScreen && $0.alpha > 0 && DockWindows.isBigEnough($0.frame.size)
    }
    return Set(windows.lazy.filter { $0.state == .shown }.map(\.id)) == Set(onScreen.map(\.id))
  }
}
