// 窗口切换器专用。记录每个进程最近一次成功的辅助功能读取，按事件失效。
// 每次呼出仍与窗口服务器核对，应用不发通知时也能认出增删、跨桌面和最小化。
import AppKit
import ApplicationServices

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
  }

  private struct Watch {
    let app: NSRunningApplication
    let observer: AXObserver?
  }

  private var records: [pid_t: Record] = [:]
  private var watches: [pid_t: Watch] = [:]
  private var workspace: [NSObjectProtocol] = []
  private var pending: Set<pid_t> = []
  private var warming: Task<Void, Never>?
  private var readsTitles = false
  var isRunning: Bool { !workspace.isEmpty }

  isolated deinit { stop() }

  func start() {
    guard !isRunning else { return }
    let center = NSWorkspace.shared.notificationCenter
    for name in [
      NSWorkspace.didLaunchApplicationNotification, NSWorkspace.didTerminateApplicationNotification,
      NSWorkspace.didHideApplicationNotification, NSWorkspace.didUnhideApplicationNotification,
      NSWorkspace.activeSpaceDidChangeNotification, NSWorkspace.didWakeNotification,
    ] {
      workspace.append(
        center.addObserver(forName: name, object: nil, queue: .main) { [weak self] note in
          let pid = (note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)?
            .processIdentifier
          let event = note.name
          MainActor.assumeIsolated {
            guard let self, self.isRunning else { return }
            if let pid {
              if event == NSWorkspace.didTerminateApplicationNotification {
                self.remove(pid)
              } else {
                self.invalidate(pid, warm: true)
              }
            } else {
              self.reload()
            }
          }
        })
    }
    reload()
  }

  func stop() {
    for token in workspace { NSWorkspace.shared.notificationCenter.removeObserver(token) }
    workspace.removeAll()
    reset()
  }

  private func reset() {
    warming?.cancel()
    warming = nil
    pending.removeAll()
    for pid in Array(watches.keys) { remove(pid) }
    records.removeAll()
  }

  private func remove(_ pid: pid_t) {
    if let observer = watches.removeValue(forKey: pid)?.observer {
      CFRunLoopRemoveSource(CFRunLoopGetMain(), AXObserverGetRunLoopSource(observer), .commonModes)
    }
    records[pid] = nil
    pending.remove(pid)
  }

  private func reload() {
    guard Permissions.isAccessibilityTrusted else {
      reset()
      return
    }
    let apps = eligible()
    reconcile(apps)
    records.removeAll()
    pending = Set(apps.map(\.processIdentifier))
    schedule()
  }

  private func eligible() -> [NSRunningApplication] {
    let excluded = SwitcherOptions.current.excluded
    return NSWorkspace.shared.runningApplications.filter {
      $0.activationPolicy == .regular && !$0.isTerminated && $0.processIdentifier != getpid()
        && !excluded.contains($0.bundleIdentifier ?? "")
    }
  }

  // 前台 App 范围的切换也保留其他 App 的缓存。
  func reconcile(_ apps: [NSRunningApplication]) {
    guard isRunning else { return }
    let allowed = Set(apps.map(\.processIdentifier))
    records = records.filter { allowed.contains($0.key) && !$0.value.app.isTerminated }
    let titles = Permissions.isScreenRecordingAllowed
    if readsTitles != titles {
      records.removeAll()
      readsTitles = titles
    }
    for (pid, watch) in watches where watch.app.isTerminated || !allowed.contains(pid) {
      remove(pid)
    }
    for app in apps where app.processIdentifier != getpid() && watches[app.processIdentifier] == nil
    {
      pending.insert(app.processIdentifier)
    }
    schedule()
  }

  func invalidate(_ pid: pid_t, warm: Bool) {
    records[pid] = nil
    if warm {
      pending.insert(pid)
      schedule()
    }
  }

  // 启动、增删、最小化等合并成一批，逐个 App 让出主线程。移动和改标题只记失效，
  // 拖动窗口或播放视频不会不断在后台扫窗口。没有定时轮询。
  private func schedule() {
    guard isRunning, !pending.isEmpty, warming == nil else { return }
    warming = Task { [weak self] in
      try? await Task.sleep(for: .milliseconds(120))
      guard !Task.isCancelled, let self else { return }
      await self.warmBatch()
    }
  }

  private func warmBatch() async {
    guard Permissions.isAccessibilityTrusted else {
      reset()
      return
    }
    let batch = pending
    pending.removeAll()
    let apps = eligible().filter { batch.contains($0.processIdentifier) }
    let groups = Dictionary(grouping: DockWindows.serverEntries(pid: nil), by: \.pid)
    for app in apps {
      try? await Task.sleep(for: .milliseconds(12))
      guard !Task.isCancelled, isRunning else { return }
      let pid = app.processIdentifier
      guard !app.isTerminated, !pending.contains(pid) else { continue }
      if watches[pid] == nil { watch(app) }
      if let existing = records[pid],
        ProcessInfo.processInfo.systemUptime - existing.readAt
          > (watches[pid]?.observer == nil ? 5 : 60)
      {
        records[pid] = nil
      }
      if records[pid] == nil {
        _ = snapshot(app, server: groups[pid] ?? [])
      }
    }
    guard !Task.isCancelled else { return }
    warming = nil
    schedule()
  }

  func snapshot(_ app: NSRunningApplication, server: [DockWindows.ServerEntry]) -> Snapshot {
    let pid = app.processIdentifier
    if records[pid]?.app.isTerminated == true { records[pid] = nil }
    return resolve(app, pid: pid, hidden: app.isHidden, server: server) {
      let reader = DockWindows()
      let snapshot = reader.readSnapshot(app, server: server)
      return (snapshot, reader.readFailed)
    }
  }

  /// 命中时不访问辅助功能。读取失败时只用本次结果，下一次继续尝试。
  func resolve(
    _ app: NSRunningApplication, pid: pid_t, hidden: Bool, server: [DockWindows.ServerEntry],
    read: () -> (Snapshot, Bool)
  ) -> Snapshot {
    // 排序变化交给实时的 zOrder。忽略菜单、气泡等临时窗口，保留已识别的非普通层窗口。
    let previous = records[pid]
    let normal = server.filter { $0.layer == 0 || previous?.snapshot.elements[$0.id] != nil }
      .sorted { $0.id < $1.id }
    let now = ProcessInfo.processInfo.systemUptime
    if let previous, previous.app.isEqual(app),
      previous.hidden == hidden, normal == previous.server
    {
      // 无通知支持的 App 更早复核。到期时先用刚核对过的列表，稍后分批校准。
      if now - previous.readAt > (watches[pid]?.observer == nil ? 5 : 60) {
        pending.insert(pid)
        schedule()
      }
      return previous.snapshot
    }
    let (snapshot, failed) = read()
    if failed {
      records[pid] = nil
    } else {
      let ids = snapshot.elements
      records[pid] = Record(
        app: app, hidden: hidden,
        server: server.filter { $0.layer == 0 || ids[$0.id] != nil }.sorted { $0.id < $1.id },
        snapshot: snapshot, readAt: now)
    }
    return snapshot
  }

  private func watch(_ app: NSRunningApplication) {
    let pid = app.processIdentifier
    watches[pid] = Watch(app: app, observer: nil)
    var observer: AXObserver?
    guard AXObserverCreate(pid, switcherWindowChanged, &observer) == .success, let observer else {
      return
    }
    let root = AXUIElementCreateApplication(pid)
    AXUIElementSetMessagingTimeout(root, 0.1)
    var listening = false
    for name in [
      kAXWindowCreatedNotification, kAXUIElementDestroyedNotification,
      kAXWindowMiniaturizedNotification, kAXWindowDeminiaturizedNotification,
      kAXMovedNotification, kAXResizedNotification, kAXTitleChangedNotification,
    ] {
      let result = AXObserverAddNotification(
        observer, root, name as CFString,
        Unmanaged.passUnretained(self).toOpaque())
      if result == .cannotComplete { break }
      if result == .success { listening = true }
    }
    guard listening else { return }
    watches[pid] = Watch(app: app, observer: observer)
    CFRunLoopAddSource(CFRunLoopGetMain(), AXObserverGetRunLoopSource(observer), .commonModes)
  }

  fileprivate func received(_ observer: ObjectIdentifier, name: String) {
    guard
      let pid = watches.first(where: { $0.value.observer.map(ObjectIdentifier.init) == observer })?
        .key
    else { return }
    let warm =
      name == kAXWindowCreatedNotification || name == kAXWindowMiniaturizedNotification
      || name == kAXWindowDeminiaturizedNotification
    invalidate(pid, warm: warm)
  }
}

nonisolated private func switcherWindowChanged(
  _ observer: AXObserver, _ element: AXUIElement, _ notification: CFString,
  _ context: UnsafeMutableRawPointer?
) {
  guard let context else { return }
  let cache = Unmanaged<SwitcherWindowCache>.fromOpaque(context).takeUnretainedValue()
  let identifier = ObjectIdentifier(observer)
  let name = notification as String
  MainActor.assumeIsolated { cache.received(identifier, name: name) }
}
