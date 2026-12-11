// 截图 / 录屏 / 长截图拍不拍得到本 App 自己的窗口（按需实录探针，2026-11-20）：屏幕左下角摆一扇红色、带标题栏、普通层级的
// NSWindow（设置窗的样子，不当 key）和旁边一块绿色的 NSPanel（不在白名单里的自家窗口）约 2 秒，分别用截图的冻结帧
// （ScreenCapture.freeze）、录屏的过滤器写法（排除本 App、把红窗口列进例外）、长截图的过滤器（ScrollCapture.filter）、不排除
// 任何东西的 ScreenCaptureKit 和系统的 screencapture 命令各截一次，看红块在不在。另把正在跑的正式版 Kitty Tools 在屏上的窗口
// 逐个用系统的 screencapture -l 单独截一张，看别家截图工具拍不拍得到。要「屏幕录制」授权；图存进输出目录（绝对路径），看完自己删：
//   TEST_RUNNER_KITTY_LIVE_SELF_CAPTURE=/tmp/kitty-self xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
//     test '-only-testing:KittyToolsTests/SelfCaptureLiveTests/ownWindowInEveryPath()'
// menusInEveryPath()（2026-12-11，用户：截图、录屏拍不到弹出菜单）：同一个开关，另要「辅助功能」授权（发合成按键）。屏幕左下角
// 先弹一个本 App 的菜单（一项洋红色块）约 2 秒，菜单开着时冻结、按录屏的过滤器截、发一次合成 ⌃⌥⇧⌘F19（只注册这一个，当成截图
// 快捷键，被自己吞掉），看热键是不是不收菜单就到、冻结帧和录屏过滤器里有没有色块；再起一个 osascript 小进程在旁边弹一个同样的
// 菜单（别的 App 的菜单）约 2 秒，看热键到不到、冻结帧和录屏过滤器里有没有。图不存，只写 report.md：
//   TEST_RUNNER_KITTY_LIVE_SELF_CAPTURE=/tmp/kitty-self xcodebuild -project macos/KittyTools.xcodeproj -scheme KittyTools \
//     test '-only-testing:KittyToolsTests/SelfCaptureLiveTests/menusInEveryPath()'
import AppKit
import Carbon.HIToolbox
import ScreenCaptureKit
import Testing

@testable import KittyTools

nonisolated private let selfCaptureDirectory = ProcessInfo.processInfo.environment[
  "KITTY_LIVE_SELF_CAPTURE"
].map { URL(filePath: $0, directoryHint: .isDirectory) }

@Suite(.enabled(if: selfCaptureDirectory != nil, "按需：TEST_RUNNER_KITTY_LIVE_SELF_CAPTURE=<目录>"))
struct SelfCaptureLiveTests {
  @Test func ownWindowInEveryPath() async throws {
    let folder = try #require(selfCaptureDirectory)
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    let screen = try #require(NSScreen.screens.first)
    let visible = screen.visibleFrame
    let frame = CGRect(x: visible.minX + 40, y: visible.minY + 40, width: 160, height: 120)
    let window = NSWindow(
      contentRect: frame, styleMask: [.titled, .closable], backing: .buffered, defer: false)
    window.backgroundColor = NSColor(srgbRed: 0.9, green: 0.1, blue: 0.1, alpha: 1)
    window.isReleasedWhenClosed = false
    window.orderFrontRegardless()
    let side = frame.offsetBy(dx: frame.width + 40, dy: 0)
    let panel = NSPanel(
      contentRect: side, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    panel.backgroundColor = NSColor(srgbRed: 0.1, green: 0.8, blue: 0.2, alpha: 1)
    panel.level = .floating
    panel.isReleasedWhenClosed = false
    panel.orderFrontRegardless()
    defer {
      window.orderOut(nil)
      panel.orderOut(nil)
    }
    try await Task.sleep(for: .milliseconds(400))
    var lines: [String] = []
    let id = try #require(ScreenCapture.windowID(window.windowNumber))

    // 1. 截图的冻结帧
    let shots = try await ScreenCapture.freeze()
    let shot = try #require(shots.first { $0.screen == screen })
    lines.append("截图冻结帧 ScreenCapture.freeze：\(sample(shot.image, at: frame, on: screen))")
    #expect(isRed(shot.image, at: frame, on: screen), "截图冻结帧里没有设置窗样子的自家窗口")

    // 2. 不排除任何东西的 ScreenCaptureKit
    let content = try await SCShareableContent.excludingDesktopWindows(
      false, onScreenWindowsOnly: false)
    let display = try #require(content.displays.first { $0.displayID == screen.displayID })
    let plain = try await capture(SCContentFilter(display: display, excludingWindows: []))
    lines.append("SCK 不排除：\(sample(plain, at: frame, on: screen))")

    // 3. 录屏的过滤器：排除本 App，把这扇窗口列进例外（ScreenRecorder.makeFilter 的写法）
    let me = content.applications.first { $0.processID == getpid() }
    let listed = content.windows.filter { $0.windowID == id }
    lines.append("本 App 在 SCK 的 App 列表里：\(me != nil)；这扇窗口在窗口表里：\(!listed.isEmpty)")
    if let me {
      let recorded = try await capture(
        SCContentFilter(display: display, excludingApplications: [me], exceptingWindows: listed))
      lines.append("录屏过滤器（排除本 App + 例外）：\(sample(recorded, at: frame, on: screen))")
    }

    // 3b. 长截图的过滤器（产品代码）：红窗口照拍、绿面板不拍
    let scrolled = try await capture(ScrollCapture.filter(display: display, content: content))
    lines.append(
      "长截图过滤器 ScrollCapture.filter：红窗口 \(sample(scrolled, at: frame, on: screen))；绿面板处读回 \(sample(scrolled, at: side, on: screen))"
    )
    #expect(isRed(scrolled, at: frame, on: screen), "长截图拍不到设置窗样子的自家窗口")
    #expect(!isGreen(scrolled, at: side, on: screen), "长截图拍进了不在白名单里的自家面板")

    // 4. 系统的 screencapture（同 ⌘⇧4 / ⌘⇧5 的截屏进程）
    let file = folder.appending(path: "system-region.png")
    let top = (NSScreen.screens.first?.frame.height ?? 0) - frame.maxY
    run([
      "-x", "-R\(Int(frame.minX)),\(Int(top)),\(Int(frame.width)),\(Int(frame.height))", file.path,
    ])
    if let image = load(file) {
      lines.append(
        "系统 screencapture -R：\(sample(image, at: CGRect(origin: .zero, size: frame.size), on: nil))"
      )
    } else {
      lines.append("系统 screencapture -R：没出文件")
    }
    window.orderOut(nil)
    panel.orderOut(nil)

    // 5. 正式版 Kitty Tools 在屏上的窗口：系统 screencapture -l 单独截
    let release = content.windows.filter {
      $0.owningApplication?.bundleIdentifier == "com.yy.kitty-tools.native" && $0.isOnScreen
    }
    lines.append("正式版在屏上的窗口 \(release.count) 扇")
    for item in release {
      let out = folder.appending(path: "release-\(item.windowID).png")
      run(["-x", "-o", "-l\(item.windowID)", out.path])
      let verdict =
        load(out).map { "出了 \($0.width)×\($0.height)，不透明像素 \(opaqueRatio($0))%" } ?? "没出文件"
      lines.append(
        "  \(item.windowID) 层 \(item.windowLayer) 「\(item.title ?? "")」 \(Int(item.frame.width))×\(Int(item.frame.height))：\(verdict)"
      )
    }
    let report = lines.joined(separator: "\n")
    try report.write(to: folder.appending(path: "report.md"), atomically: true, encoding: .utf8)
    print("self-capture\n" + report)
  }

  @Test func menusInEveryPath() async throws {
    let folder = try #require(selfCaptureDirectory)
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    try #require(CGPreflightPostEventAccess(), "要「辅助功能」授权才能发合成按键")
    let screen = try #require(NSScreen.screens.first)
    let visible = screen.visibleFrame
    // 只注册 ⌃⌥⇧⌘F19、当成截图快捷键：参数域覆盖，不写真实偏好
    let saved = UserDefaults.standard.volatileDomain(forName: UserDefaults.argumentDomain)
    var domain = saved
    let f19 = HotKey(
      keyCode: UInt32(kVK_F19), modifiers: UInt32(cmdKey | optionKey | shiftKey | controlKey))
    for action in HotKeyAction.allCases {
      domain["hotkey." + action.rawValue] =
        action == .screenshot ? try JSONEncoder().encode(f19) : Data()
    }
    UserDefaults.standard.setVolatileDomain(domain, forName: UserDefaults.argumentDomain)
    defer { UserDefaults.standard.setVolatileDomain(saved, forName: UserDefaults.argumentDomain) }
    let center = HotKeyCenter()
    let fired = Fired()
    center.setHandler(for: .screenshot) {
      fired.at = .now
      fired.menuOpen = center.openMenu != nil
    }
    center.reload()
    defer { center.suspend() }
    try #require(center.bindings.count == 1)
    var lines: [String] = []

    // 1. 本 App 的菜单：跟踪期间（popUp 里转着的 run loop 照样跑主 actor 的任务）冻结、截、按快捷键、收
    let menu = NSMenu()
    let item = NSMenuItem()
    item.view = Swatch(frame: CGRect(x: 0, y: 0, width: 220, height: 60))
    menu.addItem(item)
    fired.menu = menu
    let ownAt = CGPoint(x: visible.minX + 40, y: visible.minY + 260)
    let rescue = Timer(timeInterval: 8, repeats: false) { _ in
      MainActor.assumeIsolated { fired.menu?.cancelTrackingWithoutAnimation() }
    }
    RunLoop.main.add(rescue, forMode: .common)
    defer { rescue.invalidate() }
    let probe = Task { () throws -> [String] in
      var out: [String] = []
      try await Task.sleep(for: .milliseconds(500))
      out.append("菜单开着：HotKeyCenter.openMenu \(center.openMenu != nil)")
      let own = ScreenCapture.ownWindows()
      for window in own where window.isVisible {
        out.append(
          "  NSApp.windows：\(window.id) \(window.className) 层 \(window.level) isMenu \(window.isMenu)"
        )
      }
      let content = try await SCShareableContent.excludingDesktopWindows(
        false, onScreenWindowsOnly: true)
      for window in content.windows where window.owningApplication?.processID == getpid() {
        out.append(
          "  SCK：\(window.windowID) 层 \(window.windowLayer) \(Int(window.frame.width))×\(Int(window.frame.height))"
        )
      }
      let kept = try await ScreenCapture.freeze(menus: true)
      let dropped = try await ScreenCapture.freeze(menus: false)
      let keptCount = kept.first { $0.screen == screen }.map { magenta($0.image) } ?? -1
      let droppedCount = dropped.first { $0.screen == screen }.map { magenta($0.image) } ?? -1
      out.append("冻结帧 menus: true 洋红像素 \(keptCount)；menus: false \(droppedCount)")
      let display = try #require(content.displays.first { $0.displayID == screen.displayID })
      let recorded = ScreenCapture.recordedOwnWindows(own)
      let excepted = content.windows.filter { recorded.contains($0.windowID) }
      if let me = content.applications.first(where: { $0.processID == getpid() }) {
        let image = try await self.capture(
          SCContentFilter(display: display, excludingApplications: [me], exceptingWindows: excepted)
        )
        out.append("录屏过滤器（排除本 App + recordedOwnWindows）洋红像素 \(magenta(image))")
      } else {
        out.append("录屏过滤器：SCK 的 App 列表里没有本 App")
      }
      Self.pressF19()
      let pressed = Date.now
      while fired.at == nil, Date.now.timeIntervalSince(pressed) < 1 {
        try await Task.sleep(for: .milliseconds(10))
      }
      out.append(
        "菜单开着时按快捷键：\(fired.at.map { "\(Int($0.timeIntervalSince(pressed) * 1000)) ms 到" } ?? "1 s 没到")，"
          + "到的时候菜单还开着 \(fired.menuOpen)")
      let closing = Date.now
      await center.closeOpenMenu()
      out.append(
        "closeOpenMenu \(Int(Date.now.timeIntervalSince(closing) * 1000)) ms，之后 openMenu \(center.openMenu != nil)"
      )
      return out
    }
    // 从定时器里弹（同真的点击：从事件循环里弹）：在测试的 async 任务里直接弹的话，跟踪循环是在主队列的回调里转的，
    // 主队列不会重入，上面的任务要等菜单收了才跑
    let opener = Timer(timeInterval: 0.05, repeats: false) { _ in
      MainActor.assumeIsolated {
        _ = fired.menu?.popUp(positioning: fired.menu?.items.first, at: ownAt, in: nil)
      }
    }
    RunLoop.main.add(opener, forMode: .common)
    lines.append("## 本 App 的菜单")
    lines += try await probe.value
    #expect(fired.menuOpen, "本 App 的菜单开着时截图快捷键先把菜单收了")

    // 2. 别的 App 的菜单：osascript 小进程弹一个同样的菜单
    fired.at = nil
    let helper = Process()
    helper.executableURL = URL(filePath: "/usr/bin/osascript")
    let x = Int(visible.minX + 320)
    let y = Int(visible.minY + 260)
    helper.arguments = [
      "-l", "JavaScript", "-e",
      """
      ObjC.import('AppKit');
      $.NSApplication.sharedApplication.setActivationPolicy(1);
      var menu = $.NSMenu.alloc.initWithTitle('probe');
      var item = $.NSMenuItem.alloc.initWithTitleActionKeyEquivalent('probe', null, '');
      var image = $.NSImage.alloc.initWithSize($.NSMakeSize(220, 60));
      image.lockFocus;
      $.NSColor.colorWithSRGBRedGreenBlueAlpha(1, 0, 1, 1).set;
      $.NSBezierPath.fillRect($.NSMakeRect(0, 0, 220, 60));
      image.unlockFocus;
      item.image = image;
      menu.addItem(item);
      menu.popUpMenuPositioningItemAtLocationInView(item, $.NSMakePoint(\(x), \(y)), $());
      """,
    ]
    try helper.run()
    defer { if helper.isRunning { helper.terminate() } }
    lines.append("## 别的 App（osascript \(helper.processIdentifier)）的菜单")
    var shown = false
    for _ in 0..<60 where !shown {
      try await Task.sleep(for: .milliseconds(50))
      let list =
        CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
      shown = list.contains {
        $0[kCGWindowOwnerPID as String] as? pid_t == helper.processIdentifier
          && $0[kCGWindowLayer as String] as? Int == Int(CGWindowLevelForKey(.popUpMenuWindow))
      }
    }
    lines.append("菜单出来了：\(shown)")
    if shown {
      try await Task.sleep(for: .milliseconds(300))
      Self.pressF19()
      let pressed = Date.now
      while fired.at == nil, Date.now.timeIntervalSince(pressed) < 1 {
        try await Task.sleep(for: .milliseconds(10))
      }
      lines.append(
        "别的 App 的菜单开着时按快捷键：\(fired.at.map { "\(Int($0.timeIntervalSince(pressed) * 1000)) ms 到" } ?? "1 s 没到")"
      )
      let frozen = try await ScreenCapture.freeze()
      let count = frozen.first { $0.screen == screen }.map { magenta($0.image) } ?? -1
      lines.append("冻结帧洋红像素 \(count)；按完快捷键后菜单还开着 \(helper.isRunning)")
      let content = try await SCShareableContent.excludingDesktopWindows(
        false, onScreenWindowsOnly: true)
      let display = try #require(content.displays.first { $0.displayID == screen.displayID })
      // 本 App 一扇窗口都没有时 SCK 的 App 列表里没有它（27 上菜单栏图标不算），同 ScreenRecorder.makeFilter 退回按窗口排除
      let filter =
        content.applications.first(where: { $0.processID == getpid() }).map {
          SCContentFilter(display: display, excludingApplications: [$0], exceptingWindows: [])
        }
        ?? SCContentFilter(
          display: display,
          excludingWindows: content.windows.filter { $0.owningApplication?.processID == getpid() })
      lines.append("录屏过滤器（排除本 App）洋红像素 \(magenta(try await capture(filter)))")
      #expect(count > 2000, "冻结帧里没有别的 App 的菜单")
    }
    let report = lines.joined(separator: "\n")
    try report.write(to: folder.appending(path: "menus.md"), atomically: true, encoding: .utf8)
    print("capture-menus\n" + report)
  }

  private final class Fired {
    /// 定时器的闭包是 @Sendable，不能直接捕获 NSMenu：经这个主线程隔离的对象拿
    var menu: NSMenu?
    var at: Date?
    var menuOpen = false
  }

  /// 菜单里那一项：一块洋红色（冻结帧、录屏帧里数它）
  private final class Swatch: NSView {
    override func draw(_ dirtyRect: NSRect) {
      NSColor(srgbRed: 1, green: 0, blue: 1, alpha: 1).setFill()
      bounds.fill()
    }
  }

  /// 同 HotKeyMenuTests.pressF19：发 ⌃⌥⇧⌘F19，再补一个不带修饰键的「松开 ⌘」清掉系统记着的修饰键
  private static func pressF19() {
    let source = CGEventSource(stateID: .hidSystemState)
    for down in [true, false] {
      let event = CGEvent(
        keyboardEventSource: source, virtualKey: CGKeyCode(kVK_F19), keyDown: down)
      event?.flags = [.maskCommand, .maskAlternate, .maskShift, .maskControl, .maskSecondaryFn]
      event?.post(tap: .cghidEventTap)
    }
    let release = CGEvent(
      keyboardEventSource: source, virtualKey: CGKeyCode(kVK_Command), keyDown: false)
    release?.flags = []
    release?.post(tap: .cghidEventTap)
  }

  /// 整张图里洋红色的像素数
  private func magenta(_ image: CGImage) -> Int {
    let w = image.width
    let h = image.height
    var bytes = [UInt8](repeating: 0, count: w * h * 4)
    guard
      let context = CGContext(
        data: &bytes, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return -1 }
    context.draw(image, in: CGRect(x: 0, y: 0, width: w, height: h))
    return stride(from: 0, to: bytes.count, by: 4).filter {
      bytes[$0] > 200 && bytes[$0 + 1] < 80 && bytes[$0 + 2] > 200
    }.count
  }

  private func capture(_ filter: SCContentFilter) async throws -> CGImage {
    let configuration = SCStreamConfiguration()
    let scale = CGFloat(filter.pointPixelScale)
    configuration.width = Int(filter.contentRect.width * scale)
    configuration.height = Int(filter.contentRect.height * scale)
    configuration.showsCursor = false
    return try await SCScreenshotManager.captureImage(
      contentFilter: filter, configuration: configuration)
  }

  /// 色块中心读回的颜色和「是不是红的」；screen 为 nil 时 rect 就是图里的点坐标
  private func sample(_ image: CGImage, at rect: CGRect, on screen: NSScreen?) -> String {
    guard let (r, g, b) = center(image, at: rect, on: screen) else { return "读不到像素" }
    return "\(isRed(image, at: rect, on: screen) ? "拍到了" : "没拍到")（\(r),\(g),\(b)）"
  }

  private func isRed(_ image: CGImage, at rect: CGRect, on screen: NSScreen?) -> Bool {
    center(image, at: rect, on: screen).map { $0.0 > 180 && $0.1 < 80 && $0.2 < 80 } ?? false
  }

  private func isGreen(_ image: CGImage, at rect: CGRect, on screen: NSScreen?) -> Bool {
    center(image, at: rect, on: screen).map { $0.0 < 80 && $0.1 > 160 && $0.2 < 100 } ?? false
  }

  private func center(_ image: CGImage, at rect: CGRect, on screen: NSScreen?) -> (Int, Int, Int)? {
    let k = CGFloat(image.width) / (screen?.frame.width ?? rect.width)
    let x = Int(((screen.map { rect.midX - $0.frame.minX } ?? rect.midX)) * k)
    let y = Int(((screen.map { $0.frame.maxY - rect.midY } ?? rect.midY)) * k)
    return rgb(image, x: x, y: y)
  }

  private func rgb(_ image: CGImage, x: Int, y: Int) -> (Int, Int, Int)? {
    guard (0..<image.width).contains(x), (0..<image.height).contains(y) else { return nil }
    var pixel = [UInt8](repeating: 0, count: 4)
    guard
      let context = CGContext(
        data: &pixel, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 4,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return nil }
    context.draw(
      image,
      in: CGRect(x: -x, y: y - image.height + 1, width: image.width, height: image.height))
    return (Int(pixel[0]), Int(pixel[1]), Int(pixel[2]))
  }

  private func opaqueRatio(_ image: CGImage) -> Int {
    let w = image.width
    let h = image.height
    var bytes = [UInt8](repeating: 0, count: w * h * 4)
    guard
      let context = CGContext(
        data: &bytes, width: w, height: h, bitsPerComponent: 8, bytesPerRow: w * 4,
        space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return -1 }
    context.draw(image, in: CGRect(x: 0, y: 0, width: w, height: h))
    let opaque = stride(from: 3, to: bytes.count, by: 4).filter { bytes[$0] > 200 }.count
    return opaque * 100 / max(w * h, 1)
  }

  private func run(_ arguments: [String]) {
    let process = Process()
    process.executableURL = URL(filePath: "/usr/sbin/screencapture")
    process.arguments = arguments
    try? process.run()
    process.waitUntilExit()
  }

  private func load(_ url: URL) -> CGImage? {
    guard let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
    return CGImageSourceCreateImageAtIndex(source, 0, nil)
  }
}
