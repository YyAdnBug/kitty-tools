// 菜单栏收纳换排时盖在菜单栏上的一张静止图（2026-12-22 用户 26.7.4 录屏「拖动图标上面会抖几下」）。15–26 上把图标挪到另一排，
// 平时在屏幕外直接挪、不用它（2026-12-24，MenuBarTidy.moveIcon）；那样没挪成才整段露出来再挪：两条线缩回（收着的一段整个露出来、
// 左边的全往左跳）、⌘-拖过去（旁边的让位）、再撑开收回（又跳回来），约 0.7 秒里菜单栏变三回。所以先截下这一条原样盖住，全在
// 底下做完，再一下换成挪好的样子（同点小箭头那一下）。
// - 只盖、不碰：不接鼠标，合成的 ⌘-拖照旧落到底下的图标上（事件带着窗口编号，见 MenuBarMover）。
// - 层级在「正在拖的东西」（500）上面一层：盖得住图标，也不会被当成一个菜单栏图标（窗口列表按 25 层认）。原来只比图标高一层（26），
//   26 上被 ⌘-拖着的那一个会离开 25 层，浮到帘子上面一帧（2026-12-24 用户录屏「拖 Wi‑Fi、电池的时候会闪几下」，逐帧看只有它一个
//   露出来；具体浮到哪一层没量到，MenuBarMover 记进日志）。刘海、刘海岛占着的那块让开。
// - 要「屏幕录制」授权：没有就不盖、不为它去要，照旧看得见那几下。截不到、截得慢（半秒）同样不盖。
// - 窗口提前建好、一直留着用：录屏每秒才对一次「哪些自家窗口录进去」（ScreenRecorder.refreshFilterIfNeeded），临时建的录不进画面，
//   录屏里看着还是抖的。平时不在屏上、不留图。
// - 最多盖 3 秒：挪不动时要来回试好几秒，菜单栏不能一直是一张死图。

import AppKit
import ScreenCaptureKit

@MainActor final class MenuBarCurtain {
  private(set) var panels = NSScreen.screens.map { _ in makePanel() }
  private var limit: Task<Void, Never>?

  /// 每块看得见菜单栏的屏各盖一张；island：那块屏上刘海、刘海岛占着哪儿（Island.occupiedZone）
  func cover(island: (NSScreen) -> CGRect?) async {
    guard Permissions.isScreenRecordingAllowed else { return }
    let areas = NSScreen.screens.compactMap { screen -> (NSScreen, CGRect)? in
      guard
        let area = MenuBarSections.curtain(
          screen: screen.frame, visible: screen.visibleFrame, island: island(screen)),
        !IslandFullScreen.isFullScreen(on: screen)
      else { return nil }
      return (screen, area)
    }
    guard !areas.isEmpty,
      let shots = try? await ScreenCapture.within(
        .milliseconds(500), { try await Self.shoot(areas) }), !shots.isEmpty
    else { return }
    while panels.count < shots.count { panels.append(Self.makePanel()) }
    for (panel, shot) in zip(panels, shots) {
      panel.setFrame(shot.area, display: false)
      panel.contentView?.layer?.contents = shot.image
      panel.orderFrontRegardless()
    }
    // 图先交给窗口服务器，再去动底下的
    CATransaction.flush()
    limit?.cancel()
    limit = Task { [weak self] in
      try? await Task.sleep(for: .seconds(3))
      if !Task.isCancelled { await self?.uncover() }
    }
  }

  /// 换成底下此刻的样子，不淡：旁边的图标整排挪了位，淡的时候新旧两排叠在一起，看着就是闪（2026-12-24 用户录屏）。没盖着什么都不做
  func uncover() async {
    limit?.cancel()
    limit = nil
    let covering = panels.filter(\.isVisible)
    guard !covering.isEmpty else { return }
    // ponytail: 固定等 250 ms，让刚撑开的线、收回去的图标画好（26 上隔着控制中心；用户录屏里收回只用了一帧）；
    // 撤掉以后还看得见跳就放长
    try? await Task.sleep(for: .milliseconds(250))
    for panel in covering {
      panel.orderOut(nil)
      panel.contentView?.layer?.contents = nil
    }
  }

  /// 截下这几块，按屏幕的真实像素。一块截不到就都不盖。按区域截（captureImage(in:)）才带窗口投在菜单栏上的阴影，按屏幕截的那种
  /// 没有（27.3 实测，菜单栏最下面一行亮度 66 截成 194）：设置窗开在菜单栏下面时，盖上一亮、撤掉一暗（2026-12-24 用户录屏）。
  /// 它 15.2 才有，更早的不盖
  static func shoot(_ areas: [(screen: NSScreen, area: CGRect)]) async throws
    -> [(area: CGRect, image: CGImage)]
  {
    guard #available(macOS 15.2, *) else { return [] }
    let top = NSScreen.screens.first?.frame.maxY ?? 0
    var shots: [(area: CGRect, image: CGImage)] = []
    for (_, area) in areas {
      let rect = MenuBarSections.topLeft(area, top: top)
      shots.append((area, try await SCScreenshotManager.captureImage(in: rect)))
    }
    return shots
  }

  private static func makePanel() -> NSPanel {
    // defer: false：当场就有窗口编号，录屏一开始就认得它
    let panel = NSPanel(
      contentRect: CGRect(x: 0, y: 0, width: 1, height: 1),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    panel.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.draggingWindow)) + 1)
    panel.identifier = ScreenCapture.captureMark
    panel.collectionBehavior = [
      .canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle,
    ]
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = false
    panel.ignoresMouseEvents = true
    panel.hidesOnDeactivate = false
    panel.isReleasedWhenClosed = false
    panel.animationBehavior = .none
    panel.setAccessibilityElement(false)
    panel.contentView?.wantsLayer = true
    return panel
  }
}
