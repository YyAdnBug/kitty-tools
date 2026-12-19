// #93：只读包内入口和临时程序坞数据，不打开 App、不改真的程序坞。
import AppKit
import Testing

@testable import KittyTools

@MainActor
struct LaunchpadDockTests {
  @Test func embeddedEntry() throws {
    let entry = try #require(Bundle(url: LaunchpadDock.entry))
    let id = try #require(Bundle.main.bundleIdentifier)
    #expect(entry.bundleIdentifier == id + ".launchpad")
    #expect(entry.object(forInfoDictionaryKey: "LSUIElement") as? Bool == true)
    #expect(entry.object(forInfoDictionaryKey: "CFBundleIconName") as? String == "Launchpad")
    #expect(entry.executableURL != nil)
    // 只知道网址、没有签名的发送方不能打开启动台。
    let url = try #require(URL(string: "\(id)://launchpad"))
    #expect(!LaunchpadDock.receive([url], event: nil))
    #expect(!LaunchpadDock.receive([url, url], event: nil))
  }

  @Test func appendAndRecognizeTile() async throws {
    let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: directory) }
    let domain = directory.appending(path: "test").path
    let entry = directory.appending(
      path: "A & B #1/Kitty Launchpad.app", directoryHint: .isDirectory)
    let id = "com.example.host.launchpad"
    for url in [directory.appending(path: "Other.app"), entry] {
      let write = try await Subprocess.run(
        "/usr/bin/defaults",
        ["write", domain, LaunchpadDock.key, "-array-add", try LaunchpadDock.tile(url)])
      #expect(write.status == 0)
    }
    let data = try Data(contentsOf: URL(filePath: domain + ".plist"))
    let dictionary = try #require(
      PropertyListSerialization.propertyList(from: data, format: nil) as? [String: [[String: Any]]])
    let tiles = try #require(dictionary[LaunchpadDock.key])
    #expect(tiles.count == 2)
    #expect(!LaunchpadDock.contains(Array(tiles.prefix(1)), entry: entry, id: id))
    #expect(LaunchpadDock.contains(tiles, entry: entry, id: id))
    let moved = [["tile-data": ["bundle-identifier": id]]]
    #expect(LaunchpadDock.contains(moved, entry: entry, id: id))
    #expect(!LaunchpadDock.contains(moved, entry: entry, id: "com.example.host.dev.launchpad"))
  }
}
