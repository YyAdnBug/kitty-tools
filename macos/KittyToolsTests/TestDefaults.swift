// 单测的临时偏好域：建名字、测完连域带磁盘上的文件一起清掉。所有单测和自检的临时域都走这里。
//
// 域名是临时目录里的一条绝对路径（cfprefsd 把绝对路径的域存成那条路径加 .plist），每个域一个自己的文件夹，
// 不进 ~/Library/Preferences。原因（2026-12-14 macOS 27.0 实测）：清空一个域之后，cfprefsd 过约 2 秒在原处
// 写回一个 42 字节的空字典——removePersistentDomain、逐个 removeObject、synchronize、`defaults delete`、
// 清空后马上删文件都一样，那里攒了 25 万个空的 kitty-*.plist。文件夹整个删掉的话，那次延迟的写不会把它建回来。
import Foundation

nonisolated enum TestDefaults {
  static let root = FileManager.default.temporaryDirectory.appending(
    path: "kitty-test-defaults", directoryHint: .isDirectory)

  /// 一个新的临时域名；前缀只为出了问题时看得出是哪个测试的。
  static func name(_ prefix: String) -> String {
    root.appending(path: "\(prefix)-\(UUID().uuidString)/prefs").path
  }

  /// 清掉这个域，是 `name(_:)` 给的就连它的文件夹一起删。
  static func remove(_ name: String) {
    UserDefaults(suiteName: name)?.removePersistentDomain(forName: name)
    let folder = URL(filePath: name).deletingLastPathComponent()
    guard folder.path.hasPrefix(root.path + "/") else { return }
    try? FileManager.default.removeItem(at: folder)
  }
}
