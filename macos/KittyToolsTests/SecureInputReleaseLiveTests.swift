// 安全输入「帮我关掉」的实机自检（按需，2026-12-14）：默认跳过，命令行 `TEST_RUNNER_KITTY_LIVE_SECURE_INPUT=1` 才跑（值换成
// safari 这样的只测 bundle id 里带它的），要测试宿主
// （= Dev 版）有「辅助功能」授权，每个浏览器约 10 秒；**跑之前先问用户、手离开键鼠**。本机装了的浏览器逐个：用它打开一张临时的
// 本地测试页（只有一个自动拿焦点的密码框，提交被页面拦住、焦点留在框里，不输任何字），等安全输入开了、给它发一下回车（照用户
// 「光标还在密码框里就提交」），切到访达，看卡没卡住（还开着、IORegistry 记的是它）；卡住了就走产品里的 `SecureInputRelease.run`，
// 看关没关掉、前台回没回到访达。最后切回浏览器、核对前面那扇窗口的标题是测试页才发 ⌘W 关掉那一页，切回开始时的 App，删测试页。
// grep「secure-input-live」。1Password 8 / Bitwarden 本机没装，测不了（HANDTEST 37、38）。
// 2026-12-14 本机（27.0.1）：Chrome 卡住了，「帮我关掉」186 ms 关掉、前台回到访达；Safari 切到访达就关了、不会卡住。

import AppKit
import ApplicationServices
import Carbon
import Foundation
import Testing

@testable import KittyTools

@MainActor
struct SecureInputReleaseLiveTests {
  static let browsers = [
    "com.google.Chrome", "com.microsoft.edgemac", "com.brave.Browser", "company.thebrowser.Browser",
    "com.vivaldi.Vivaldi", "com.apple.Safari", "org.mozilla.firefox",
  ]
  static let title = "Kitty secure input probe"

  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_SECURE_INPUT"] != nil))
  func releasesStuckBrowsers() async throws {
    try #require(Permissions.isAccessibilityTrusted, "测试宿主没有「辅助功能」授权")
    try #require(!IsSecureEventInputEnabled(), "开始前安全输入就开着，先关掉再跑")
    let finder = try #require(
      NSWorkspace.shared.urlForApplication(withBundleIdentifier: "com.apple.finder"))
    let start = NSWorkspace.shared.frontmostApplication
    let page = FileManager.default.temporaryDirectory.appending(
      path: "kitty-secure-input-\(UUID()).html")
    try """
    <!doctype html><meta charset="utf-8"><title>\(Self.title)</title>
    <form onsubmit="event.preventDefault()"><input type="password" id="p" autofocus></form>
    <script>document.getElementById('p').focus()</script>
    """.write(to: page, atomically: true, encoding: .utf8)
    defer { try? FileManager.default.removeItem(at: page) }

    // 值是 1 = 装了的都测；别的值 = 只测 bundle id 里带它的（如 safari）
    let only = ProcessInfo.processInfo.environment["KITTY_LIVE_SECURE_INPUT"]?.lowercased() ?? "1"
    for id in Self.browsers where only == "1" || id.lowercased().contains(only) {
      guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: id) else {
        continue
      }
      let name = url.deletingPathExtension().lastPathComponent
      let config = NSWorkspace.OpenConfiguration()
      config.addsToRecentItems = false
      guard
        let browser = try? await NSWorkspace.shared.open(
          [page], withApplicationAt: url, configuration: config)
      else {
        print("secure-input-live \(name)：打不开测试页")
        continue
      }
      await Self.probe(name, browser, finder: finder)
      await Self.close(browser, back: start)
    }
  }

  static func probe(_ name: String, _ browser: NSRunningApplication, finder: URL) async {
    // 本地文件页有的浏览器不给自动聚焦（Safari）：3 秒没开就用辅助功能把焦点放进密码框，当作用户点了一下
    if !(await wait(seconds: 3, until: IsSecureEventInputEnabled)) {
      let focused = focusPasswordField(of: browser.processIdentifier)
      print("secure-input-live \(name)：没自动聚焦，辅助功能把焦点放进密码框：\(focused)")
      // 还不行就按一下 Tab（测试页上第一个能拿焦点的就是那个密码框）
      if !(await wait(seconds: 1.5, until: IsSecureEventInputEnabled)) {
        post(CGKeyCode(kVK_Tab), to: browser.processIdentifier)
        print("secure-input-live \(name)：再按了一下 Tab")
      }
    }
    guard await wait(seconds: 5, until: IsSecureEventInputEnabled) else {
      print("secure-input-live \(name)：测试页的密码框没开安全输入，跳过")
      return
    }
    post(CGKeyCode(kVK_Return), to: browser.processIdentifier)
    try? await Task.sleep(for: .milliseconds(300))
    let config = NSWorkspace.OpenConfiguration()
    config.addsToRecentItems = false
    _ = try? await NSWorkspace.shared.openApplication(at: finder, configuration: config)
    _ = await wait(seconds: 2) {
      NSWorkspace.shared.frontmostApplication?.bundleIdentifier == "com.apple.finder"
    }
    try? await Task.sleep(for: .seconds(1))
    guard IsSecureEventInputEnabled(), let block = HotKeyCenter.SecureInputBlock.current(),
      block.pid == browser.processIdentifier
    else {
      let state = IsSecureEventInputEnabled() ? "还开着、记的不是它" : "关了"
      print("secure-input-live \(name)：切到访达后没卡住（安全输入\(state)）")
      return
    }
    let available = SecureInputRelease.available(block)
    print("secure-input-live \(name)：卡住了，likely \(block.likely)，有「帮我关掉」\(available)")
    #expect(available)
    let clock = ContinuousClock()
    let began = clock.now
    let result = await SecureInputRelease.run(block)
    let took = clock.now - began
    try? await Task.sleep(for: .milliseconds(500))
    let front = NSWorkspace.shared.frontmostApplication?.bundleIdentifier ?? "-"
    print(
      "secure-input-live \(name)：关掉 \(result?.released == true)，替「\(result?.app ?? "-")」，"
        + "用了 \(took.formatted(.units(allowed: [.milliseconds])))，之后前台 \(front)")
    #expect(result?.released == true)
    #expect(!IsSecureEventInputEnabled())
    #expect(front == "com.apple.finder")
  }

  /// 前面那扇窗口里第一个密码框设成焦点（广度优先，最多看 3000 个元素；只读角色，不读值）；交回做到哪一步
  static func focusPasswordField(of pid: pid_t) -> String {
    func copy(_ element: AXUIElement, _ name: String) -> AnyObject? {
      AXUIElementSetMessagingTimeout(element, 0.5)
      var value: AnyObject?
      return AXUIElementCopyAttributeValue(element, name as CFString, &value) == .success
        ? value : nil
    }
    let app = AXUIElementCreateApplication(pid)
    guard let window = copy(app, kAXFocusedWindowAttribute),
      CFGetTypeID(window) == AXUIElementGetTypeID()
    else { return "读不到前面那扇窗口" }
    var queue = [window as! AXUIElement]
    var seen = 0
    while !queue.isEmpty, seen < 3000 {
      let element = queue.removeFirst()
      seen += 1
      if copy(element, kAXSubroleAttribute) as? String == kAXSecureTextFieldSubrole {
        let result = AXUIElementSetAttributeValue(
          element, kAXFocusedAttribute as CFString, kCFBooleanTrue)
        return "找到了，设焦点 \(result.rawValue)"
      }
      queue += (copy(element, kAXChildrenAttribute) as? [AXUIElement]) ?? []
    }
    return "看了 \(seen) 个元素没找到密码框"
  }

  static func wait(seconds: Double, until done: () -> Bool) async -> Bool {
    let deadline = ContinuousClock.now + .seconds(seconds)
    while !done(), ContinuousClock.now < deadline { try? await Task.sleep(for: .milliseconds(50)) }
    return done()
  }

  static func post(_ key: CGKeyCode, flags: CGEventFlags = [], to pid: pid_t) {
    for down in [true, false] {
      let event = CGEvent(keyboardEventSource: nil, virtualKey: key, keyDown: down)
      event?.flags = flags
      event?.postToPid(pid)
    }
  }

  /// 切回浏览器，前面那扇窗口的标题是测试页才发 ⌘W（只关这一页），再切回开始时的 App
  static func close(_ browser: NSRunningApplication, back: NSRunningApplication?) async {
    let config = NSWorkspace.OpenConfiguration()
    config.addsToRecentItems = false
    if let url = browser.bundleURL {
      _ = try? await NSWorkspace.shared.openApplication(at: url, configuration: config)
    }
    _ = await wait(seconds: 2) {
      NSWorkspace.shared.frontmostApplication?.processIdentifier == browser.processIdentifier
    }
    let app = AXUIElementCreateApplication(browser.processIdentifier)
    AXUIElementSetMessagingTimeout(app, 0.5)
    var window: AnyObject?
    var title: AnyObject?
    if AXUIElementCopyAttributeValue(app, kAXFocusedWindowAttribute as CFString, &window)
      == .success,
      let window, CFGetTypeID(window) == AXUIElementGetTypeID(),
      AXUIElementCopyAttributeValue(window as! AXUIElement, kAXTitleAttribute as CFString, &title)
        == .success, (title as? String)?.contains(Self.title) == true
    {
      post(CGKeyCode(kVK_ANSI_W), flags: .maskCommand, to: browser.processIdentifier)
      try? await Task.sleep(for: .milliseconds(400))
    } else {
      print("secure-input-live 前面那扇窗口不是测试页（\(title as? String ?? "-")），没关，请手动关掉「\(Self.title)」")
    }
    if let url = back?.bundleURL {
      _ = try? await NSWorkspace.shared.openApplication(at: url, configuration: config)
    }
  }
}
