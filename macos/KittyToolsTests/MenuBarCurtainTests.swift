// 菜单栏收纳换排时盖住菜单栏的那张静止图（MenuBarCurtain）：盖哪儿、窗口的几项设置（不接鼠标、不当成菜单栏图标、录屏录得进）。
// 屏上自检（TEST_RUNNER_KITTY_LIVE_MENUBAR_CURTAIN=<目录> 才跑，要「屏幕录制」授权；菜单栏有不到一秒是静止的，不抢键盘鼠标）：
// 真盖一次，底下放一块红的，截出来要和盖之前一样；再看盖住要多久、撤掉以后还在不在。图和数写进那个目录。

import AppKit
import ScreenCaptureKit
import Testing

@testable import KittyTools

nonisolated private let liveDirectory =
  ProcessInfo.processInfo.environment["KITTY_LIVE_MENUBAR_CURTAIN"]

@MainActor struct MenuBarCurtainTests {
  @Test func coversMenuBarOnly() {
    let screen = CGRect(x: 100, y: 0, width: 1512, height: 982)
    let visible = CGRect(x: 100, y: 60, width: 1512, height: 885)
    // 没有岛：整条
    #expect(
      MenuBarSections.curtain(screen: screen, visible: visible, island: nil)
        == CGRect(x: 100, y: 945, width: 1512, height: 37))
    // 刘海（连同岛画出来的耳朵）让开，只盖它右边
    let island = CGRect(x: 756, y: 945, width: 200.5, height: 37)
    #expect(
      MenuBarSections.curtain(screen: screen, visible: visible, island: island)
        == CGRect(x: 957, y: 945, width: 655, height: 37))
    // 菜单栏自动隐藏：没有这一条
    let hidden = CGRect(x: 100, y: 60, width: 1512, height: 922)
    #expect(MenuBarSections.curtain(screen: screen, visible: hidden, island: nil) == nil)
  }

  @Test func panelStaysOutOfTheWay() throws {
    let panel = try #require(MenuBarCurtain().panels.first)
    #expect(panel.ignoresMouseEvents)
    #expect(!panel.isVisible)
    // 盖得住菜单栏图标和正被 ⌘-拖着的那一个，又不在图标那一层（窗口列表按那一层认图标）
    #expect(panel.level.rawValue > Int(CGWindowLevelForKey(.draggingWindow)))
    // 没显示过也有窗口编号：录屏一开始就能列进画面
    let id = try #require(ScreenCapture.windowID(panel.windowNumber))
    #expect(ScreenCapture.recordedOwnWindows(ScreenCapture.ownWindows()).contains(id))
  }

  @Test(.enabled(if: liveDirectory != nil)) func liveCoverHidesWhatHappensBelow() async throws {
    let directory = URL(filePath: try #require(liveDirectory))
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    try #require(Permissions.isScreenRecordingAllowed)
    let screen = try #require(NSScreen.screens.first)
    let area = try #require(
      MenuBarSections.curtain(
        screen: screen.frame, visible: screen.visibleFrame, island: Island.notchRect(of: screen)))
    func shoot(_ name: String) async throws -> [UInt8] {
      let image = try #require(try await MenuBarCurtain.shoot([(screen, area)]).first?.image)
      let png = NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:])
      try png?.write(to: directory.appending(path: "\(name).png"))
      return try pixels(image)
    }
    func pixels(_ image: CGImage) throws -> [UInt8] {
      var bytes = [UInt8](repeating: 0, count: image.width * image.height * 4)
      let context = try #require(
        CGContext(
          data: &bytes, width: image.width, height: image.height, bitsPerComponent: 8,
          bytesPerRow: image.width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
          bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue))
      context.draw(image, in: CGRect(x: 0, y: 0, width: image.width, height: image.height))
      return bytes
    }
    /// 差得明显（任一通道超过 12）的像素占多少
    func difference(_ a: [UInt8], _ b: [UInt8]) -> Double {
      guard a.count == b.count else { return 1 }
      let pixels = a.count / 4
      let changed = (0..<pixels).count { pixel in
        (0..<3).contains { abs(Int(a[pixel * 4 + $0]) - Int(b[pixel * 4 + $0])) > 12 }
      }
      return Double(changed) / Double(pixels)
    }

    let curtain = MenuBarCurtain()
    let ids = Set(curtain.panels.compactMap { ScreenCapture.windowID($0.windowNumber) })
    let listed = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: false
    ).windows.map(\.windowID)
    let known = ids.isSubset(of: listed)

    // 菜单栏下面开着一扇带阴影的窗：阴影投在菜单栏上，盖着的那张图也得有（没有的话一盖就亮一下，2026-12-24 用户录屏）
    let shot = directory.appending(path: "0-system.png")
    let window = NSPanel(
      contentRect: CGRect(x: 0, y: 0, width: 360, height: 130),
      styleMask: [.titled, .nonactivatingPanel, .fullSizeContentView], backing: .buffered,
      defer: false)
    window.level = .floating
    window.isReleasedWhenClosed = false
    window.setFrameTopLeftPoint(NSPoint(x: area.minX + 60, y: area.minY))
    window.orderFrontRegardless()
    defer { window.orderOut(nil) }
    try await Task.sleep(for: .milliseconds(400))
    let system = Process()
    system.executableURL = URL(filePath: "/usr/sbin/screencapture")
    let rect = MenuBarSections.topLeft(area, top: NSScreen.screens[0].frame.maxY)
    system.arguments = [
      "-x", "-R\(rect.minX),\(rect.minY),\(rect.width),\(rect.height)", shot.path,
    ]
    try system.run()
    system.waitUntilExit()

    let before = try await shoot("1-before")
    let clock = ContinuousClock()
    let covering = await clock.measure { await curtain.cover { Island.notchRect(of: $0) } }
    let isUp = curtain.panels.contains(where: \.isVisible)
    // 底下放一块红的，当成正被拖着的图标（拖着的会浮到比图标高的一层）
    let red = NSPanel(
      contentRect: CGRect(
        x: area.maxX - 300, y: area.minY + 4, width: 200, height: area.height - 8),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    red.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.draggingWindow)))
    red.backgroundColor = .red
    red.ignoresMouseEvents = true
    red.isReleasedWhenClosed = false
    red.orderFrontRegardless()
    try await Task.sleep(for: .milliseconds(200))
    let covered = try await shoot("2-covered")
    red.orderOut(nil)
    let uncovering = await clock.measure { await curtain.uncover() }
    try await Task.sleep(for: .milliseconds(300))
    let after = try await shoot("3-after")
    try await Task.sleep(for: .seconds(2))
    let later = try await shoot("4-later")

    let report = """
      盖 \(area)，截图加盖上 \(covering)，撤掉 \(uncovering)
      没显示过就在录屏的窗口表里：\(known)
      盖着时差 \(difference(before, covered))，撤掉后差 \(difference(before, after))，再过 2 秒差 \(difference(before, later))
      """
    try report.write(to: directory.appending(path: "report.txt"), atomically: true, encoding: .utf8)
    let isGone = !curtain.panels.contains(where: \.isVisible)
    let reference = try #require(
      NSBitmapImageRep(data: Data(contentsOf: shot))?.cgImage(
        forProposedRect: nil, context: nil, hints: nil))
    #expect(difference(try pixels(reference), before) < 0.01)
    #expect(isUp)
    #expect(difference(before, covered) < 0.01)
    #expect(isGone)
  }
}
