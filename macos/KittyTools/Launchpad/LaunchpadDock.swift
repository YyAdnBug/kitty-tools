// 启动台的独立程序坞图标（#93）。图标指向包内签名的 Kitty Launchpad.app，不切换主程序的激活策略。
// 只在用户确认后追加一个应用项，不整份重写程序坞偏好。移除、挪位置都交给系统。

import AppKit

enum LaunchpadDock {
  static let entry = Bundle.main.bundleURL.appending(path: "Contents/Helpers/Kitty Launchpad.app")
  static let domain = "com.apple.dock"
  static let key = "persistent-apps"

  /// 只认自家签名的独立入口发来的固定网址。和访达扩展分开核对，不能互相借用动作。
  static func receive(_ urls: [URL], event: NSAppleEventDescriptor?) -> Bool {
    guard let id = Bundle.main.bundleIdentifier, urls.count == 1,
      urls.first?.absoluteString == id + "://launchpad",
      let token = event?.attributeDescriptor(forKeyword: AEKeyword(keySenderAuditTokenAttr))?.data,
      FinderLink.signed(auditToken: token, as: id + ".launchpad")
    else { return false }
    DistributedNotificationCenter.default().postNotificationName(
      Notification.Name(id + ".launchpad.received"), object: nil, userInfo: nil,
      deliverImmediately: true)
    return true
  }

  /// 刚加进去可能还没有 bundle-identifier，先按文件地址认。系统补齐后也按 id 认，主程序挪过位置也不会再加。
  static func contains(_ tiles: [[String: Any]], entry: URL, id: String) -> Bool {
    tiles.contains { tile in
      guard let data = tile["tile-data"] as? [String: Any] else { return false }
      if let identifier = data["bundle-identifier"] as? String { return identifier == id }
      guard let file = data["file-data"] as? [String: Any],
        let path = file["_CFURLString"] as? String,
        let url = URL(string: path), url.isFileURL
      else { return false }
      return url.standardizedFileURL.path == entry.standardizedFileURL.path
    }
  }

  static func installed() -> Bool {
    guard let id = Bundle.main.bundleIdentifier,
      let tiles = UserDefaults.standard.persistentDomain(forName: domain)?[key] as? [[String: Any]]
    else { return false }
    return contains(tiles, entry: entry, id: id + ".launchpad")
  }

  /// 用 XML 传一个字典，路径里的空格、引号、& 等不用自己转义。参数不经过 shell。
  static func tile(_ url: URL) throws -> String {
    let file: [String: Any] = ["_CFURLString": url.absoluteString, "_CFURLStringType": 15]
    let item: [String: Any] = ["tile-type": "file-tile", "tile-data": ["file-data": file]]
    let data = try PropertyListSerialization.data(fromPropertyList: item, format: .xml, options: 0)
    return String(decoding: data, as: UTF8.self)
  }

  enum Result {
    case added, needsLogin, failed
  }

  static func add() async -> Result {
    guard Launchpad.isOn, LaunchAtLogin.isInstalled,
      let id = Bundle.main.bundleIdentifier,
      Bundle(url: entry)?.bundleIdentifier == id + ".launchpad",
      let preferences = UserDefaults.standard.persistentDomain(forName: domain),
      preferences["contents-immutable"] as? Bool != true,
      preferences["static-only"] as? Bool != true,
      let tiles = preferences[key] as? [[String: Any]]
    else { return .failed }
    if contains(tiles, entry: entry, id: id + ".launchpad") { return .added }
    guard
      let write = try? await Subprocess.run(
        "/usr/bin/defaults", ["write", domain, key, "-array-add", try tile(entry)],
        timeout: .seconds(5)),
      write.status == 0, installed()
    else { return .failed }
    // 只让当前会话里的系统程序坞重新读一次，不影响其他登录用户。
    guard
      let dock = NSRunningApplication.runningApplications(withBundleIdentifier: domain)
        .first(where: { $0.bundleURL?.path == "/System/Library/CoreServices/Dock.app" }),
      dock.processIdentifier > 0, !dock.isTerminated,
      let restart = try? await Subprocess.run(
        "/bin/kill", ["-TERM", String(dock.processIdentifier)], timeout: .seconds(3)),
      restart.status == 0
    else { return .needsLogin }
    return .added
  }
}
