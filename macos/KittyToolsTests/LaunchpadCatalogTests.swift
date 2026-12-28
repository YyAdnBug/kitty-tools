// 启动台 App 目录的单测（SPEC §5.3）：真实扫一遍本机（约 65ms，和 LauncherTests 一样），确认只留 .app、没有访达、
// 没有系统设置的面板、id 不重复；默认排法能把每一个 App 都放进去、一个不多一个不少；分类名映射和文件夹名字；
// 访达替身、没有 Info.plist 的文件夹（临时目录里造）。

import Foundation
import Testing

@testable import KittyTools

struct LaunchpadCatalogTests {
  @Test func realScanKeepsAppsOnly() {
    let apps = LaunchpadCatalog.load()
    #expect(!apps.isEmpty)
    #expect(apps.allSatisfy { $0.path.hasSuffix(".app") })
    #expect(!apps.contains { $0.path.hasSuffix("/Finder.app") })
    #expect(Set(apps.map(\.id)).count == apps.count)
    // 系统设置的面板（AppCatalog 里 kind 是 .url）一个都不在
    #expect(!apps.contains { $0.path.contains("ExtensionKit/Extensions") })
    // 系统 App 至少认得出 Safari / 活动监视器里的一个
    #expect(apps.contains { $0.isSystem })
    // 排序按显示名（新装的追加顺序稳定）
    let names = apps.map(\.name)
    #expect(names == names.sorted { $0.localizedStandardCompare($1) == .orderedAscending })
  }

  @Test func defaultLayoutCoversEveryAppExactlyOnce() {
    let apps = LaunchpadCatalog.load()
    let layout = LaunchpadLayout.defaultLayout(
      apps.map {
        LaunchpadLayout.DefaultApp(
          ref: $0.ref, name: $0.name, isSystem: $0.isSystem, inUtilities: $0.inUtilities)
      }, capacity: 35)
    #expect(Set(layout.apps.map(\.id)) == Set(apps.map(\.id)))
    #expect(layout.apps.count == apps.count)
    // 每页不超过容量
    #expect(layout.pages.allSatisfy { $0.count <= 35 })
    // 一个页都没有 / 文件夹只剩一个：默认排法不会产生
    #expect(layout.tiles.allSatisfy { $0.folder == nil || ($0.folder?.apps.count ?? 0) >= 2 })
  }

  /// 应用程序文件夹里的访达替身按它指的 App 列（名字带不带 .app 都认）、和本尊只列一份；指的没了、指着别的东西的不列
  @Test func aliasesListTheAppTheyPointTo() throws {
    let files = FileManager.default
    let root = files.temporaryDirectory.resolvingSymlinksInPath().appending(path: UUID().uuidString)
    defer { try? files.removeItem(at: root) }
    let folder = root.appending(path: "Applications")
    let away = root.appending(path: "Away")
    func makeApp(_ url: URL, id: String) throws {
      try files.createDirectory(
        at: url.appending(path: "Contents"), withIntermediateDirectories: true)
      try PropertyListSerialization.data(
        fromPropertyList: ["CFBundleIdentifier": id], format: .xml, options: 0
      ).write(to: url.appending(path: "Contents/Info.plist"))
    }
    func alias(_ name: String, to target: URL) throws {
      let data = try target.bookmarkData(options: .suitableForBookmarkFile)
      try URL.writeBookmarkData(data, to: folder.appending(path: name))
    }
    try files.createDirectory(at: folder, withIntermediateDirectories: true)
    for name in ["One", "Two", "Gone"] {
      try makeApp(away.appending(path: "\(name).app"), id: "com.example.\(name)")
    }
    try makeApp(folder.appending(path: "Here.app"), id: "com.example.Here")
    try alias("One 替身", to: away.appending(path: "One.app"))
    try alias("Two.app", to: away.appending(path: "Two.app"))
    try alias("Here 替身", to: folder.appending(path: "Here.app"))
    try alias("Gone 替身", to: away.appending(path: "Gone.app"))
    try alias("Away 替身", to: away)
    try files.removeItem(at: away.appending(path: "Gone.app"))
    try Data("x".utf8).write(to: folder.appending(path: "readme.txt"))

    let items = AppCatalog.scan(folders: [folder.path], extras: []).filter { $0.kind == .app }
    #expect(
      // 替身解出来的是 /private/var/…，两边都按解开链接后的比
      Set(items.map { URL(filePath: $0.target).resolvingSymlinksInPath().path })
        == Set(
          ["Away/One.app", "Away/Two.app", "Applications/Here.app"].map { "\(root.path)/\($0)" }))
    #expect(items.count == 3)
    #expect(
      Set(items.map(\.appBundleID)) == ["com.example.One", "com.example.Two", "com.example.Here"])
    // 读了会弹授权框的地方不去读
    #expect(AppCatalog.readingAsks("/Volumes/SSD/Foo.app"))
    #expect(AppCatalog.readingAsks(NSHomeDirectory() + "/Downloads/Foo.app"))
    #expect(!AppCatalog.readingAsks("/Applications/Foo.app"))
    #expect(!AppCatalog.readingAsks(NSHomeDirectory() + "/Applications/Foo.app"))
  }

  /// 叫 .app、里面没有 Info.plist 的文件夹不是 App；iPhone App 的在里面那层包里
  @Test func bareFoldersAreNotApps() throws {
    let files = FileManager.default
    let root = files.temporaryDirectory.appending(path: UUID().uuidString)
    defer { try? files.removeItem(at: root) }
    let bare = root.appending(path: "nmap.app")
    try files.createDirectory(
      at: bare.appending(path: "Contents/MacOS"), withIntermediateDirectories: true)
    let phone = root.appending(path: "Phone.app")
    try files.createDirectory(
      at: phone.appending(path: "Wrapper/Inner.app"), withIntermediateDirectories: true)
    #expect(LaunchpadCatalog.isBareFolder(bare.path))
    #expect(!LaunchpadCatalog.isBareFolder(phone.path))
    #expect(!LaunchpadCatalog.isBareFolder("/System/Applications/Calculator.app"))
    let item = LauncherItem(kind: .app, target: bare.path, title: "nmap", subtitle: "")
    #expect(!LaunchpadCatalog.shows(item))
  }

  @Test func categoryNamesAndFolderNaming() {
    #expect(LaunchpadCatalog.categoryName("public.app-category.productivity") == "效率")
    #expect(LaunchpadCatalog.categoryName("public.app-category.utilities") == "工具")
    #expect(LaunchpadCatalog.categoryName("public.app-category.unknown-thing") == nil)
    #expect(LaunchpadCatalog.categoryName("something-else") == nil)
    let a = LaunchpadCatalog.load().first { $0.category != nil }
    if let a {
      // 两个分类相同 → 用分类；不同 / 没有 → 第一个的分类；第一个也没有 → 未命名
      #expect(LaunchpadCatalog.folderName(first: a, second: a) == a.category)
      #expect(LaunchpadCatalog.folderName(first: a, second: nil) == a.category)
      #expect(LaunchpadCatalog.folderName(first: nil, second: nil) == "未命名")
    }
  }
}
