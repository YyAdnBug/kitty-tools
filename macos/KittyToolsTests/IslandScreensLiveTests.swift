// issue #84 的屏上探针（按需；外接主屏重连后，挂着耳朵的岛留在外接屏顶上、往下偏一截）：建一座真的岛（start 过，耳朵上挂一个
// 计时活动），用户这段时间里拔掉、再接上外接屏，探针只看不动——不合成按键、不动鼠标——记下每一次屏幕参数通知（各块屏的 frame、
// 菜单栏、安全区）、岛窗口的每一次挪动（AppKit 的 frame 和窗口服务器那边的位置），最后一刻岛在不在家（有刘海那块屏的顶边正中）。
// **要用户在场插拔显示器，跑之前先问**；跑的时候别把指针移到岛上（悬停会让岛重摆，看不出是谁摆回去的）。默认 90 秒，
// TEST_RUNNER_KITTY_LIVE_ISLAND_SCREENS_SECONDS 改。结果 grep「island-screens」，另写 <目录>/report.md：
//   TEST_RUNNER_KITTY_LIVE_ISLAND_SCREENS=/tmp/kitty-island-screens xcodebuild … test \
//     -only-testing:'KittyToolsTests/IslandScreensLiveTests/recordReconnect()'
// 2026-12-10 本机（27.0.1，Mi Monitor 在上、是主显示器）插拔三回：拔掉的那一拍 AppKit 记着岛在内建屏刘海上、窗口服务器把它
// 摆在外接屏顶上，0.1–0.5 s 后自己跟上，最后都在家，没复现。
// 想在不插拔的情况下造出这个样子没成：用窗口服务器的私有接口 CGSMoveWindow 挪自己的窗口，AppKit 会收到、frame 跟着改。

import AppKit
import Testing

@testable import KittyTools

/// 记下的几行（通知的闭包里也要写，放在主线程隔离的类里）
@MainActor private final class ScreensLog {
  let start = ContinuousClock.now
  var lines: [String] = []

  func callAsFunction(_ text: String) {
    let elapsed = (ContinuousClock.now - start).components
    let time = String(
      format: "%6.2f", Double(elapsed.seconds) + Double(elapsed.attoseconds) / 1e18)
    let line = "island-screens \(time)s \(text)"
    print(line)
    lines.append(line)
  }
}

struct IslandScreensLiveTests {
  /// 同一张卡在接着的屏幕间往返。只摆窗口，不上屏，不需要人挪指针或插拔。
  @MainActor
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_ISLAND_PLACEMENT"] != nil))
  func reminderPlacement() throws {
    let screens = NSScreen.screens
    let builtIn = try #require(screens.first { Island.notchRect(of: $0) != nil })
    let external = try #require(screens.first { Island.notchRect(of: $0) == nil })
    let island = Island(showing: nil)
    island.pin(
      "喝水", detail: nil, symbol: "alarm.fill",
      actions: [Island.Action("知道了") {}, Island.Action("稍后 5 分钟") {}],
      owner: ReminderCenter.pinOwner
    ) {}
    let panel = island.makeWindow()
    defer { panel.close() }
    let container = try #require(panel.contentView)
    for screen in [builtIn, external, builtIn, external, builtIn] {
      island.place(panel, on: screen)
      container.layoutSubtreeIfNeeded()
      let shape = try #require(island.shapeTarget)
      let notch = Island.notchRect(of: screen)
      let top = notch?.maxY ?? (screen.visibleFrame.maxY - 8)
      print(
        "island-placement 屏 \(screen.frame) 窗口 \(panel.frame) 胶囊 \(shape.capsule) 内容顶 \(shape.contentTop)"
      )
      #expect(!panel.isVisible)
      #expect(abs(panel.frame.midX - screen.frame.midX) < 1)
      #expect(abs(panel.frame.maxY - top) < 1)
      #expect(shape.capsule == (notch == nil))
      #expect(shape.contentTop == (notch?.height ?? 2))
      #expect(shape.frame.maxY >= shape.contentTop + Island.chin)
    }
  }

  @MainActor
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_ISLAND_SCREENS"] != nil))
  func recordReconnect() async throws {
    let environment = ProcessInfo.processInfo.environment
    let directory = environment["KITTY_LIVE_ISLAND_SCREENS"].map(URL.init(fileURLWithPath:))
    let seconds = environment["KITTY_LIVE_ISLAND_SCREENS_SECONDS"].flatMap(Double.init) ?? 90
    let island = Island()
    island.start()
    island.setActivity(
      Island.Activity(
        id: "probe", kind: .record, title: "探针", symbol: "record.circle.fill", tone: .error,
        trailing: .elapsed(since: .now)))
    let log = ScreensLog()
    let start = log.start
    func describe(_ rect: CGRect) -> String {
      "(\(Int(rect.minX)),\(Int(rect.minY)),\(Int(rect.width)),\(Int(rect.height)))"
    }
    func screens() -> String {
      NSScreen.screens.map {
        "\($0.localizedName) \(describe($0.frame)) 菜单栏 \(Int($0.frame.maxY - $0.visibleFrame.maxY)) 安全区顶 \(Int($0.safeAreaInsets.top))"
      }.joined(separator: " | ")
    }
    /// 窗口服务器那边岛窗口的位置（左上角原点、主屏左上）
    func serverBounds() -> String {
      guard let number = island.window?.windowNumber,
        let rect = IslandFullScreen.serverFrame(number)
      else { return "不在" }
      return "\(describe(rect))\(IslandFullScreen.isOnScreen(number) == true ? "" : " 不在屏上")"
    }
    func state() -> String {
      guard let window = island.window else { return "没有窗口" }
      let home = island.home.map { "家 \($0.screen.localizedName)" } ?? "没有家"
      return
        "frame \(describe(window.frame)) 窗口服务器 \(serverBounds()) 在 \(window.screen?.localizedName ?? "（不在任何屏上）") 显示着 \(window.isVisible) 耳朵 \(island.isShowingWings) 在家 \(island.placedAtHome) \(home)"
    }
    /// 岛该在的位置：家那块屏顶边正中
    func expected() -> CGRect? {
      guard let home = island.home else { return nil }
      return Island.frame(
        home.geometry, on: home.screen.frame, visible: home.screen.visibleFrame)
    }

    var observers: [NSObjectProtocol] = []
    let center = NotificationCenter.default
    observers.append(
      center.addObserver(
        forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
      ) { _ in
        MainActor.assumeIsolated {
          log("屏幕参数通知：\(screens())")
          log("  通知那一刻：\(state())")
        }
      })
    var lastWindow: IslandPanel?
    func watchWindow() {
      guard let window = island.window, window !== lastWindow else { return }
      lastWindow = window
      log("岛窗口 \(window.windowNumber)：\(state())")
      for name in [
        NSWindow.didMoveNotification, NSWindow.didResizeNotification,
        NSWindow.didChangeScreenNotification,
      ] {
        observers.append(
          center.addObserver(forName: name, object: window, queue: .main) { _ in
            MainActor.assumeIsolated {
              log("\(name.rawValue)：\(state())")
            }
          })
      }
    }
    defer {
      for observer in observers { center.removeObserver(observer) }
      island.endActivity("probe")
      island.window?.orderOut(nil)
      island.unwatchMouse()
      if let observer = island.screenObserver { center.removeObserver(observer) }
    }

    log("开始：\(screens())")
    log("请在接下来 \(Int(seconds)) 秒里：拔掉外接屏 → 等岛在内建屏上稳住（约 10 秒）→ 接回外接屏 → 等它变回主屏、稳住；指针别碰岛")
    var lastState = ""
    while ContinuousClock.now - start < .seconds(seconds) {
      watchWindow()
      // 窗口服务器那边的位置不一定伴着 didMove（AppKit 不知道的挪动）：每 0.1 s 比一次
      let now = state()
      if now != lastState { log("轮询：\(now)") }
      lastState = now
      try? await Task.sleep(for: .milliseconds(100))
    }
    let target = expected()
    let actual = island.window?.frame
    // 窗口服务器把高度对齐到像素（549.5 摆出来是 550）：差不到 1 pt 算在家
    let atHome =
      if let target, let actual {
        abs(target.minX - actual.minX) < 1 && abs(target.maxY - actual.maxY) < 1
      } else { false }
    log(
      "结束：\(state())；该在 \(target.map(describe) ?? "（没有家）")；\(atHome ? "在家" : "不在家")")
    log("结束时的屏幕：\(screens())")
    if let directory {
      try? FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
      try? (["# island-screens", ""] + log.lines.map { "- \($0)" }).joined(separator: "\n")
        .write(to: directory.appending(path: "report.md"), atomically: true, encoding: .utf8)
    }
  }
}
