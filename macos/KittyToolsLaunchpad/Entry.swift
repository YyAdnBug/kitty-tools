// 启动台在程序坞应用区的独立入口（#93）。只向包住自己的 Kitty Tools 发一个固定网址，
// 不激活它、不读偏好。主程序按苹果事件的审计令牌核对签名，核对完才退出，冷启动也一样。

import AppKit

@main
final class Entry: NSObject, NSApplicationDelegate {
  static func main() {
    let app = NSApplication.shared
    let entry = Entry()
    app.delegate = entry
    withExtendedLifetime(entry) { app.run() }
  }

  func applicationDidFinishLaunching(_ notification: Notification) {
    guard #available(macOS 26, *), let id = Bundle.main.bundleIdentifier else {
      NSApp.terminate(nil)
      return
    }
    NSApp.setActivationPolicy(.prohibited)
    DistributedNotificationCenter.default().addObserver(
      self, selector: #selector(finish), name: Notification.Name(id + ".received"),
      object: nil, suspensionBehavior: .deliverImmediately)
    // 主程序打不开、或启动中途退出，入口也不常驻。
    Task {
      try? await Task.sleep(for: .seconds(15))
      NSApp.terminate(nil)
    }
    toggle()
  }

  func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
    toggle()
    return false
  }

  private func toggle() {
    let parent = Bundle.main.bundleURL.deletingLastPathComponent()
      .deletingLastPathComponent().deletingLastPathComponent()
    guard let id = Bundle(url: parent)?.bundleIdentifier,
      Bundle.main.bundleIdentifier == id + ".launchpad",
      let url = URL(string: "\(id)://launchpad")
    else {
      NSApp.terminate(nil)
      return
    }
    let configuration = NSWorkspace.OpenConfiguration()
    configuration.activates = false
    configuration.addsToRecentItems = false
    NSWorkspace.shared.open([url], withApplicationAt: parent, configuration: configuration) {
      _, error in
      if error != nil { Task { @MainActor in NSApp.terminate(nil) } }
    }
  }

  @objc private func finish(_ notification: Notification) {
    NSApp.terminate(nil)
  }
}
