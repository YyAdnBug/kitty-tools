// 菜单栏收纳的「此刻的情况」（PLAN §10「菜单栏收纳」第 5 批 D10 D11）：按条件露出、配置档自动切换、演示模式自动打开要看的
// 几样，都是 Kitty 已经在用的信号，不要新授权——前台 App、内建电池（SystemNotices.readPower，IOKit）、网络（NWPathMonitor，
// 只在有条件用到断网时开）、专注模式（SystemFocus，它要跑起来由 SystemFocus.wanted 管）、日历里此刻有没有日程在进行
// （NextEvent，只在已经有「日历」授权时读，从不弹框；一分钟最多读一次）、接没接外接显示器、有没有屏在镜像（投屏）。
// MenuBarTidy 每秒读一次（同它看麦克风那一下），都是本机的便宜调用。

import AppKit
import Network

@MainActor final class MenuBarSignals {
  /// 日历里此刻有没有日程在进行（AppDelegate 接 NextEvent.inMeeting；没授权 false）
  var inMeeting: () -> Bool = { false }

  private var network: NWPathMonitor?
  private var online = true
  /// 网络变了先等 3 秒稳住再算（醒来、换 Wi‑Fi 时会断一下，同 SystemNotices）
  private var settle: Task<Void, Never>?
  private var meeting = false
  private var meetingAt = Date.distantPast

  /// 读一遍。needsNetwork / needsMeeting：有条件用到时才开网络监听、读日历
  func read(needsNetwork: Bool, needsMeeting: Bool) -> MenuBarSections.Signals {
    watchNetwork(needsNetwork)
    if needsMeeting, Date.now.timeIntervalSince(meetingAt) > 60 {
      meeting = inMeeting()
      meetingAt = .now
    }
    let power = SystemNotices.readPower()
    return MenuBarSections.Signals(
      frontmost: NSWorkspace.shared.frontmostApplication?.bundleIdentifier,
      battery: power?.percent, charging: power?.plugged ?? false, online: online,
      focus: SystemFocus.shared.current?.id, meeting: needsMeeting && meeting,
      externalDisplay: Self.hasExternalDisplay())
  }

  func stop() {
    watchNetwork(false)
    meetingAt = .distantPast
  }

  /// 接着内建屏以外的显示器（没有内建屏的 Mac：两块以上算）
  static func hasExternalDisplay() -> Bool {
    let ids = NSScreen.screens.compactMap(\.displayID)
    let builtIn = ids.filter { CGDisplayIsBuiltin($0) != 0 }
    return builtIn.isEmpty ? ids.count > 1 : ids.count > builtIn.count
  }

  /// 有屏在镜像（投屏到电视、会议室的屏常是镜像）
  static func isMirroring() -> Bool {
    NSScreen.screens.compactMap(\.displayID).contains { CGDisplayIsInMirrorSet($0) != 0 }
  }

  private func watchNetwork(_ on: Bool) {
    if !on {
      network?.cancel()
      network = nil
      settle?.cancel()
      settle = nil
      online = true
      return
    }
    guard network == nil else { return }
    let monitor = NWPathMonitor()
    monitor.pathUpdateHandler = { [weak self] path in
      // 投在主队列上：回调就在主线程
      let satisfied = path.status == .satisfied
      MainActor.assumeIsolated { self?.pathChanged(satisfied) }
    }
    monitor.start(queue: .main)
    network = monitor
  }

  private func pathChanged(_ satisfied: Bool) {
    settle?.cancel()
    settle = Task { [weak self] in
      try? await Task.sleep(for: .seconds(3))
      guard !Task.isCancelled else { return }
      self?.online = satisfied
    }
  }
}
