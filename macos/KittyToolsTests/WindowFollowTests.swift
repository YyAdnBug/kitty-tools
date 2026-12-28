// 切到别的桌面上的窗口时跟过去（DockPreview/WindowFollow.swift，2026-12-28）：每一下该做什么、切不过去怪哪一项设置（纯函数），
// 和屏上自检 liveReachesOtherDesktops()（按需，见它的注释）。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct WindowFollowTests {
  private func step(
    _ tick: Int, onScreen: Bool = false, inFront: Bool = false, isKey: Bool = false,
    wasInFront: Bool = false, raisedAt: Int? = nil
  ) -> WindowFollow.Step {
    WindowFollow.step(
      tick: tick, look: .init(onScreen: onScreen, inFront: inFront, isKey: isKey),
      wasInFront: wasInFront, raisedAt: raisedAt)
  }

  @Test func raisesOnlyOnceTheTargetIsKeyAndItsAppIsInFront() {
    #expect(step(0) == .wait, "App 还没到前台")
    #expect(step(0, isKey: true) == .wait, "不在前台时排到最前不会切桌面")
    #expect(step(1, inFront: true) == .wait, "当 key 的还是它在当前桌面上的那扇：别把那扇抬上来")
    #expect(step(1, inFront: true, isKey: true) == .raise)
    #expect(step(2, inFront: true, isKey: true, wasInFront: true, raisedAt: 1) == .wait, "等切换动画")
    #expect(step(6, inFront: true, isKey: true, wasInFront: true, raisedAt: 1) == .raise, "没动静再排一次")
  }

  @Test func triesAgainWhenTheTargetNeverBecameKey() {
    #expect(step(5, inFront: true, wasInFront: true) == .wait)
    #expect(step(6, inFront: true, wasInFront: true) == .again)
    #expect(step(6) == .again, "App 一直没到前台的也再来一次")
    #expect(step(7, inFront: true, wasInFront: true) == .wait, "只再来一次")
    #expect(step(6, inFront: true, wasInFront: true, raisedAt: 3) == .wait, "排过了就不用")
  }

  @Test func stopsWhenArrivedOrWhenTheUserMovedOn() {
    #expect(step(3, onScreen: true, inFront: true, isKey: true, wasInFront: true) == .arrived)
    #expect(step(15, onScreen: true) == .arrived, "最后一下到的也算到了")
    #expect(step(4, wasInFront: true) == .left, "到过前台又换成别的 App：不再拉回来")
    #expect(step(15, inFront: true, isKey: true, wasInFront: true, raisedAt: 10) == .stuck)
    #expect(step(15) == .stuck)
  }

  @Test func blamesTheTerminalCommandBeforeTheSetting() {
    #expect(WindowFollow.cause(autoSwoosh: nil, switchesOnActivate: nil) == .unknown)
    #expect(WindowFollow.cause(autoSwoosh: true, switchesOnActivate: true) == .unknown)
    #expect(WindowFollow.cause(autoSwoosh: nil, switchesOnActivate: false) == .setting)
    #expect(WindowFollow.cause(autoSwoosh: false, switchesOnActivate: false) == .dockCommand)
    #expect(WindowFollow.cause(autoSwoosh: false, switchesOnActivate: nil) == .dockCommand)
  }

  // MARK: 屏上自检

  /// 真的切桌面（按需，约 30 秒，要测试宿主有「辅助功能」授权；**跑之前先问用户**、手离开键鼠）：现编一个小程序，在屏幕左下开两扇
  /// 小窗口，其中一扇进全屏（它自己占一个桌面），然后在两个桌面之间来回切约 8 次，画面会左右滑；跑完小程序退出、回到原来的窗口。
  /// 每种情况先只做「到前台 + 当 key」（原来的做法）看到没到，再用产品里的 focus 切：同一个 App 从全屏切回来、切过去，
  /// 别的 App 在前台时切过去（这边也有它的窗口）、从全屏切到别的 App。不改系统设置。grep「window-follow」。
  /// 改了 WindowFollow、WindowServer.bringToFront 后、每个 macOS 大版本跑一遍
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_OTHER_DESKTOP"] == "1"))
  func liveReachesOtherDesktops() async throws {
    func say(_ line: String) { print("window-follow \(line)") }
    try #require(Permissions.isAccessibilityTrusted, "测试宿主（Dev 版）没有辅助功能授权")
    let folder = FileManager.default.temporaryDirectory.appending(
      path: "kitty-window-follow-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let source = folder.appending(path: "main.swift")
    let binary = folder.appending(path: "KittyWindowFollowProbe")
    try Self.helper.write(to: source, atomically: true, encoding: .utf8)
    let compiler = Process()
    compiler.executableURL = URL(filePath: "/usr/bin/xcrun")
    compiler.arguments = ["swiftc", source.path, "-o", binary.path]
    compiler.environment = ["HOME": NSHomeDirectory(), "PATH": "/usr/bin:/bin"]
    try compiler.run()
    while compiler.isRunning { try await Task.sleep(for: .milliseconds(100)) }
    try #require(compiler.terminationStatus == 0)

    let origin = try #require(
      DockWindows.normalScreenWindows().first { $0.pid != getpid() }, "屏上一扇别的窗口都没有")
    let originApp = try #require(NSRunningApplication(processIdentifier: origin.pid))
    let probe = Process()
    let output = Pipe()
    probe.executableURL = binary
    probe.environment = ["HOME": NSHomeDirectory()]
    probe.standardOutput = output
    try probe.run()
    defer { probe.terminate() }
    let ids = String(decoding: output.fileHandleForReading.availableData, as: UTF8.self)
      .split(whereSeparator: \.isWhitespace).compactMap { CGWindowID($0) }
    try #require(ids.count == 2)
    let (small, full) = (ids[0], ids[1])
    try await Task.sleep(for: .seconds(3))
    let app = try #require(NSRunningApplication(processIdentifier: probe.processIdentifier))
    say("小窗口 #\(small)，全屏那扇 #\(full)：在屏上 \(DockWindows.isOnScreen(full))")
    try #require(DockWindows.isOnScreen(full) && !DockWindows.isOnScreen(small), "没进全屏")

    func arrives(_ id: CGWindowID) async throws -> Bool {
      for tick in 0..<20 {
        if DockWindows.isOnScreen(id) {
          say("    \(tick * 100) ms 到了")
          try await Task.sleep(for: .seconds(1))
          return true
        }
        try await Task.sleep(for: .milliseconds(100))
      }
      return false
    }
    let lister = DockWindows()
    func focus(_ id: CGWindowID, of app: NSRunningApplication) async throws -> Bool {
      _ = lister.list(app)
      lister.focus(DockWindow(id: id, title: "", state: .elsewhere, size: .zero), of: app)
      return try await arrives(id)
    }
    func old(_ name: String, _ id: CGWindowID) async throws {
      _ = WindowServer.bringToFront(pid: app.processIdentifier, window: id)
      say("\(name)，原来的做法：\(try await arrives(id) ? "切过去了" : "没切过去")")
    }

    try await old("① 同一个 App，全屏 → 小窗口", small)
    if !DockWindows.isOnScreen(small) { #expect(try await focus(small, of: app), "①") }
    try await old("② 同一个 App，小窗口 → 全屏", full)
    if !DockWindows.isOnScreen(full) { #expect(try await focus(full, of: app), "②") }
    #expect(try await focus(origin.id, of: originApp), "③ 全屏 → 别的 App 的窗口")
    try await old("④ 别的 App 在前台（这边有它的小窗口）→ 全屏", full)
    #expect(try await focus(origin.id, of: originApp) || DockWindows.isOnScreen(origin.id))
    #expect(try await focus(full, of: app), "④")
    say("④ 新做法：前台 \(app.isActive)，在屏上 \(DockWindows.isOnScreen(full))")
    #expect(try await focus(origin.id, of: originApp), "回到原来的窗口")
  }

  /// 自检用的小程序：两扇小窗口，第二扇进全屏；开头打印两扇的窗口编号，60 秒后自己退出
  private static let helper = """
    import AppKit
    let app = NSApplication.shared
    app.setActivationPolicy(.regular)
    let windows = [60, 440].map { x in
      let window = NSWindow(
        contentRect: NSRect(x: x, y: 120, width: 360, height: 220),
        styleMask: [.titled, .closable, .resizable], backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      window.title = "Kitty probe"
      window.collectionBehavior = .fullScreenPrimary
      window.makeKeyAndOrderFront(nil)
      return window
    }
    print(windows[0].windowNumber, windows[1].windowNumber)
    fflush(stdout)
    app.activate(ignoringOtherApps: true)
    DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { windows[1].toggleFullScreen(nil) }
    DispatchQueue.main.asyncAfter(deadline: .now() + 60) { app.terminate(nil) }
    app.run()
    """
}
