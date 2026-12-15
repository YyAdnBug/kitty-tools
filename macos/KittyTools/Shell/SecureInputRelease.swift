// 「帮我关掉」：替用户关掉被浏览器、网页内核的密码管理器（1Password 8、Bitwarden）留着没关的安全输入（2026-12-11，
// issue #27 后续）。入口是按 ⌥ 时刘海岛说一次的那条提醒，和菜单最上面小锁那一行下面的一项；只在有辅助功能授权、有能试的
// App 时出现，只在用户点了才做，从不自动做。
//
// 在密码框里直接提交（光标还在框里）后，浏览器网页里的焦点一直停在那个密码框上，切到后台也不关安全输入；它在前台时
// 焦点挪出密码框（在网页上点一下）才放。2026-12-11 本机探针（macOS 27.0.1 + Chrome，会话共享笔记 secure-input-2026-12-11.md
// 的 blur1–4）：光切到前台、切到前台再按 ⌘L（焦点进地址栏）、只在后台挪网页里的焦点都不放；**后台用辅助功能把那张网页
// （AXWebArea）设成焦点、再把浏览器切到前台**，切过去 0.7 s 内放掉。所以这里照做：挪焦点（不碰任何输入框、不读值）→
// 切过去 → 等放掉（最多 1.5 s）→ 切回原来的 App。合成点击会点到链接，不用。
// Bitwarden、1Password 8 是网页内核做的，密码框同上；它们在后台自动锁定时主密码框拿到焦点、打开安全输入（Bitwarden
// clients#13241、AeroSpace#732），系统记成当时在前台的 App 甚至 loginwindow，名字对不上——所以它们开着就试：挪得到焦点
// （它此刻的焦点就是密码框）才切过去，挪不到什么都不动。
// 实机自检 SecureInputReleaseLiveTests（2026-12-14，27.0.1）：Chrome 卡住后 186 ms 关掉、前台回到原来的 App；Safari 切走就关、
// 不会卡住。ponytail: Edge / Firefox、两个密码管理器、密码框不在前面那扇窗口里时都没实测，挪不到
// 就照旧说怎么关（HANDTEST「帮我关掉」）。菜单里那一项只看它们开没开着，不先问它们的焦点：开着、却不是它们留着的时候点了
// 只会说「没能关掉」
import AppKit
import ApplicationServices
import Carbon

enum SecureInputRelease {
  /// 网页内核做的密码管理器：1Password 8、Bitwarden（1Password 7 是原生的，不算）
  static let managers: Set<String> = ["com.1password.1password", "com.bitwarden.desktop"]

  /// 按先后试哪几个进程（纯函数，单测）：后台被留着的浏览器（likely）在前，开着的密码管理器在后；终端、iTerm2 的
  /// 「安全键盘输入」是它们自己的设置，不试
  static func candidates(
    _ block: HotKeyCenter.SecureInputBlock, running: [(pid: pid_t, bundleID: String?)]
  ) -> [pid_t] {
    typealias Holder = HotKeyCenter.SecureInputBlock.Holder
    let holder = Holder(bundleID: block.bundleID)
    guard holder != .terminal, holder != .iTerm else { return [] }
    var pids: [pid_t] = []
    if block.likely, holder == .browser, let pid = block.pid { pids.append(pid) }
    for app in running where managers.contains(app.bundleID?.lowercased() ?? "") {
      if !pids.contains(app.pid) { pids.append(app.pid) }
    }
    return pids
  }

  static func available(_ block: HotKeyCenter.SecureInputBlock) -> Bool {
    Permissions.isAccessibilityTrusted && !candidates(block, running: runningApps()).isEmpty
  }

  private static func runningApps() -> [(pid: pid_t, bundleID: String?)] {
    NSWorkspace.shared.runningApplications.map { ($0.processIdentifier, $0.bundleIdentifier) }
  }

  private static var running = false

  /// 做一遍：放掉了没有、替哪个 App 关的（认不出 nil）；上一次还没做完 nil（连点两下不叠着切）
  static func run(_ block: HotKeyCenter.SecureInputBlock) async -> (
    released: Bool, app: String?
  )? {
    guard !running else { return nil }
    // 点的时候已经关了（岛上那条挂得久、这期间回去点过网页）：不用再切
    guard IsSecureEventInputEnabled() else { return (true, nil) }
    running = true
    defer { running = false }
    let original = NSWorkspace.shared.frontmostApplication
    var target: NSRunningApplication?
    for pid in candidates(block, running: runningApps()) {
      guard let app = NSRunningApplication(processIdentifier: pid), app.bundleURL != nil else {
        continue
      }
      if await focusPage(of: pid) {
        target = app
        break
      }
    }
    guard let target, let url = target.bundleURL else { return (false, nil) }
    let config = NSWorkspace.OpenConfiguration()
    config.addsToRecentItems = false
    _ = try? await NSWorkspace.shared.openApplication(at: url, configuration: config)
    let deadline = ContinuousClock.now + .seconds(1.5)
    while IsSecureEventInputEnabled(), ContinuousClock.now < deadline {
      try? await Task.sleep(for: .milliseconds(50))
    }
    let released = !IsSecureEventInputEnabled()
    // 切回原来的 App（探针里程序切回去是成的；NSRunningApplication.activate 从不在前台的本 App 调会被系统驳回）
    if let original, original.processIdentifier != target.processIdentifier, !original.isTerminated,
      let back = original.bundleURL
    {
      _ = try? await NSWorkspace.shared.openApplication(at: back, configuration: config)
    }
    return (released, target.localizedName)
  }

  /// 后台把开着安全输入的那个密码框所在的网页设成焦点；挪成了 true。主线程外：几十次跨进程调用，每个元素 0.25 s 超时
  /// （超时只管设过的那个元素），整次 1.5 s 封顶
  @concurrent nonisolated static func focusPage(of pid: pid_t) async -> Bool {
    let deadline = ContinuousClock.now + .seconds(1.5)
    func copy(_ element: AXUIElement, _ name: String) -> AnyObject? {
      guard ContinuousClock.now < deadline else { return nil }
      AXUIElementSetMessagingTimeout(element, 0.25)
      var result: AnyObject?
      return AXUIElementCopyAttributeValue(element, name as CFString, &result) == .success
        ? result : nil
    }
    func value(_ element: AXUIElement, _ name: String) -> AXUIElement? {
      guard let result = copy(element, name), CFGetTypeID(result) == AXUIElementGetTypeID()
      else { return nil }
      return (result as! AXUIElement)
    }
    func text(_ element: AXUIElement, _ name: String) -> String? { copy(element, name) as? String }
    let app = AXUIElementCreateApplication(pid)
    var field = value(app, kAXFocusedUIElementAttribute)
    if field.map({ text($0, kAXSubroleAttribute) }) != kAXSecureTextFieldSubrole {
      // 网页的辅助功能没开时读不到网页里的元素（Chromium 系没有读屏的 App 问过它时不建）：开一下再读一次
      // ponytail: 本机 Chrome 的网页辅助功能本来就开着，没实测过这条路（HANDTEST「帮我关掉」第 35 条）
      AXUIElementSetAttributeValue(app, "AXManualAccessibility" as CFString, kCFBooleanTrue)
      try? await Task.sleep(for: .milliseconds(300))
      field = value(app, kAXFocusedUIElementAttribute)
    }
    guard var element = field, text(element, kAXSubroleAttribute) == kAXSecureTextFieldSubrole
    else { return false }
    for _ in 0..<40 {
      if text(element, kAXRoleAttribute) == "AXWebArea" {
        return AXUIElementSetAttributeValue(
          element, kAXFocusedAttribute as CFString, kCFBooleanTrue)
          == .success
      }
      guard let parent = value(element, kAXParentAttribute) else { return false }
      element = parent
    }
    return false
  }
}
