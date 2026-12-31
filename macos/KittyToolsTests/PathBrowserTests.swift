// 启动器路径模式（PathBrowser，2026-11-18）：拆输入、⇧Tab 回上一级、筛选和隐藏规则、哪些位置不读、真读一个临时目录，
// 以及启动器里整条路：列出里面的东西、第一行是文件夹本身、按开头筛、Tab 进 ⇧Tab 退、⌘K 的几样、废纸篓只在主文件夹里给

import AppKit
import Testing
import UniformTypeIdentifiers

@testable import KittyTools

struct PathBrowserTests {
  @Test func parsesInput() throws {
    let home = NSHomeDirectory()
    let tilde = try #require(PathBrowser.request(for: "~"))
    #expect(tilde.directory == home && tilde.name.isEmpty && tilde.typedDirectory == "~/")
    let partial = try #require(PathBrowser.request(for: "~/.loc"))
    #expect(partial.directory == home && partial.name == ".loc" && partial.typedDirectory == "~/")
    let root = try #require(PathBrowser.request(for: "/"))
    #expect(root.directory == "/" && root.name.isEmpty)
    let lib = try #require(PathBrowser.request(for: "/usr/lib"))
    #expect(lib.directory == "/usr" && lib.name == "lib" && lib.typedDirectory == "/usr/")
    let inside = try #require(PathBrowser.request(for: "~/.local/"))
    #expect(inside.directory == home + "/.local" && inside.name.isEmpty)
    // 别的用户的主目录、相对路径、空格开头（文件搜索）都不算
    for query in ["~foo", "./x", " /tmp", "tmp/", ""] {
      #expect(PathBrowser.request(for: query) == nil, "\(query)")
    }
  }

  @Test func goesUpOneLevel() {
    #expect(PathBrowser.parentQuery(of: "~/.local/share/") == "~/.local/")
    #expect(PathBrowser.parentQuery(of: "~/.local/sh") == "~/.local/")
    #expect(PathBrowser.parentQuery(of: "/usr/") == "/")
    #expect(PathBrowser.parentQuery(of: "/usr") == "/")
    let up = (NSHomeDirectory() as NSString).deletingLastPathComponent
    #expect(PathBrowser.parentQuery(of: "~/") == (up == "/" ? "/" : up + "/"))
    #expect(PathBrowser.parentQuery(of: "/") == nil)
    #expect(PathBrowser.parentQuery(of: "open x") == nil)
    // 回到上一级时选中来的那一支：隔几级也是上一级里的那一项；往下走、同一级、名字只是开头一样的都不算
    #expect(PathBrowser.branch(to: "/usr/local/bin", in: "/usr/local") == "/usr/local/bin")
    #expect(PathBrowser.branch(to: "/usr/local/bin", in: "/") == "/usr")
    #expect(PathBrowser.branch(to: "/usr", in: "/usr/local") == nil)
    #expect(PathBrowser.branch(to: "/usr", in: "/usr") == nil)
    #expect(PathBrowser.branch(to: "/usr/local2", in: "/usr/local") == nil)
  }

  private func entry(_ name: String, folder: Bool = false, hidden: Bool? = nil) -> PathBrowser.Entry
  {
    PathBrowser.Entry(
      name: name, key: LauncherMatch.fold(name), isFolder: folder, isPackage: false,
      isHidden: hidden ?? name.hasPrefix("."))
  }

  @Test func crumbsWalkUp() {
    #expect(PathBrowser.crumbs(of: "/") == [.init(name: "/", query: "/")])
    #expect(
      PathBrowser.crumbs(of: "/usr/local/bin") == [
        .init(name: "/", query: "/"), .init(name: "usr", query: "/usr/"),
        .init(name: "local", query: "/usr/local/"), .init(name: "bin", query: "/usr/local/bin/"),
      ])
    // 主文件夹里的写成 ~，和自己输的一样
    #expect(
      PathBrowser.crumbs(of: NSHomeDirectory() + "/.local").suffix(2).map(\.query) == [
        "~/", "~/.local/",
      ])
  }

  @Test func picksVisibleAndMatching() {
    let unsorted = [
      entry("usr", folder: true, hidden: true), entry("Users", folder: true),
      entry(".zshrc"), entry("bin", folder: true, hidden: true),
      entry("Applications", folder: true),
      entry("my-users.txt"),
    ]
    // 同访达按名称排：点开头的在最前，文件夹在不在前看访达的设置
    let entries = PathBrowser.sorted(unsorted, foldersFirst: false)
    let names = [".zshrc", "Applications", "bin", "my-users.txt", "Users", "usr"]
    #expect(entries.map(\.name) == names)
    #expect(
      PathBrowser.sorted(unsorted, foldersFirst: true).map(\.name) == [
        "Applications", "bin", "Users", "usr", ".zshrc", "my-users.txt",
      ])
    // 没打字：隐藏的排在原位；关了眼睛就不列
    let all = PathBrowser.pick(entries, filter: "", in: "/")
    #expect(all.entries.map(\.name) == names && all.total == 6)
    let visible = PathBrowser.pick(entries, filter: "", in: "/", showsHidden: false)
    #expect(visible.entries.map(\.name) == ["Applications", "my-users.txt", "Users"])
    #expect(visible.total == 3 && PathBrowser.hasHidden(entries))
    // 系统自己放的那几个没打字时不列、不算数，打了字找得到
    let clutter = [entry("a.txt"), entry(".DS_Store"), entry(".vol", folder: true)]
    let plain = PathBrowser.pick(clutter, filter: "", in: "/tmp")
    #expect(plain.entries.map(\.name) == ["a.txt"] && plain.total == 1)
    #expect(!PathBrowser.hasHidden(clutter))
    #expect(
      PathBrowser.pick(clutter, filter: ".d", in: "/tmp").entries.map(\.name) == [".DS_Store"])
    // 打了字在全部里找：开头对上的在前（不分大小写），名字中间对上的在后（至少两个字、不带隐藏项）
    #expect(
      PathBrowser.pick(entries, filter: "u", in: "/").entries.map(\.name) == ["Users", "usr"])
    #expect(
      PathBrowser.pick(entries, filter: "us", in: "/").entries.map(\.name) == [
        "Users", "usr", "my-users.txt",
      ])
    #expect(PathBrowser.pick(entries, filter: "sr", in: "/").entries.isEmpty)
    #expect(PathBrowser.pick(entries, filter: ".", in: "/").entries.map(\.name) == [".zshrc"])
    // 最多 limit 行，total 是一共多少
    let many = (0..<PathBrowser.limit + 20).map { entry("f\($0)") } + [entry(".x")]
    let picked = PathBrowser.pick(many, filter: "", in: "/tmp")
    #expect(picked.entries.count == PathBrowser.limit && picked.total == many.count)
    // 正好是一个文件夹的名字：先比大小写一样的，再不分大小写；文件、空名字不算
    #expect(PathBrowser.folder(named: "users", in: entries)?.name == "Users")
    #expect(PathBrowser.folder(named: ".zshrc", in: entries) == nil)
    #expect(PathBrowser.folder(named: "", in: entries) == nil)
  }

  @Test func skipsProtectedPlaces() {
    let home = "/Users/t"
    let check = { (path: String, access: Bool, volumes: Bool) in
      PathBrowser.problem(at: path, home: home, folderAccess: access, volumes: volumes)
    }
    #expect(check("/Users/t/Documents", false, false) == .needsFolderAccess("文稿"))
    #expect(check("/Users/t/Desktop/a/b", false, false) == .needsFolderAccess("桌面"))
    #expect(check("/Users/t/Documents", true, false) == nil)
    #expect(check("/Users/t/DocumentsX", false, false) == nil)
    #expect(check("/Users/t", false, false) == nil)
    // 容器文件夹本身只是名字；进到某个 App 的容器里不读
    #expect(check("/Users/t/Library/Containers", true, false) == nil)
    #expect(check("/Users/t/Library/Containers/com.x", true, false) == .otherAppsData)
    #expect(check("/Users/t/Library/Group Containers/g.y/z", true, false) == .otherAppsData)
    #expect(check("/Users/t/Library/CloudStorage/Dropbox", true, false) == .otherAppsData)
    // 外接盘、网络盘：点过「允许读取」才读；/Volumes 本身照读
    #expect(check("/Volumes/USB/a", true, false) == .needsVolumeConsent("USB"))
    #expect(check("/Volumes/USB", true, true) == nil)
    #expect(check("/Volumes", true, false) == nil)
    // 盘不分大小写；数据卷的另一个入口；会弹日历、通讯录、照片框的
    #expect(check("/Users/t/documents/x", false, false) == .needsFolderAccess("文稿"))
    #expect(check("/volumes/USB", true, false) == .needsVolumeConsent("USB"))
    #expect(
      check("/System/Volumes/Data/Users/t/Downloads", false, false) == .needsFolderAccess("下载"))
    #expect(check("/Users/t/Library/Calendars", true, true) == .otherAppsData)
    #expect(check("/Users/t/Pictures/Photos Library.photoslibrary/x", true, true) == .otherAppsData)
    #expect(check("/Users/t/Pictures", true, true) == nil)
  }

  /// 真读一个临时目录：顺序同访达（数字按大小）、跟着符号链接认文件夹、包当文件、隐藏标记
  @Test func readsRealDirectory() async throws {
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-path-\(UUID())")
    defer { try? FileManager.default.removeItem(at: root) }
    let manager = FileManager.default
    for folder in ["b", "a10", "a2", "Tool.app"] {
      try manager.createDirectory(
        at: root.appending(path: folder), withIntermediateDirectories: true)
    }
    for file in ["z.txt", ".hidden"] { try Data().write(to: root.appending(path: file)) }
    try manager.createSymbolicLink(
      at: root.appending(path: "link"), withDestinationURL: root.appending(path: "b"))
    let listing = await PathBrowser.read(root.path, folderAccess: true, volumes: true)
    #expect(listing.problem == nil)
    #expect(
      listing.entries.map(\.name)
        == (PathBrowser.foldersFirst
          ? ["a2", "a10", "b", "link", ".hidden", "Tool.app", "z.txt"]
          : [".hidden", "a2", "a10", "b", "link", "Tool.app", "z.txt"]))
    #expect(
      PathBrowser.pick(listing.entries, filter: ".", in: root.path).entries.map(\.name) == [
        ".hidden"
      ])
    let tool = try #require(listing.entries.first { $0.name == "Tool.app" })
    #expect(tool.isPackage && !tool.isFolder)
    #expect(listing.entries.first { $0.name == ".hidden" }?.isHidden == true)
    #expect(PathBrowser.contentType(of: tool).conforms(to: .application))
    let missing = await PathBrowser.read(root.path + "/nope", folderAccess: true, volumes: true)
    #expect(missing.problem == .missing)
    #expect(await PathBrowser.missing([root.path, root.path + "/nope"]) == [root.path + "/nope"])
  }

  @Test func trashOnlyInsideHome() {
    let home = "/Users/t"
    #expect(LauncherModel.canTrash("/Users/t/Downloads/a.zip", home: home))
    #expect(LauncherModel.canTrash("/Users/t/.codex", home: home))
    #expect(LauncherModel.canTrash("/Users/t/Library/Caches/x", home: home))
    for path in [
      "/Users/t", "/Users/t/Documents", "/Users/t/Library", "/Users/t/Library/Preferences",
      "/Users/t/library/preferences", "/Users/t/DOCUMENTS",
      "/Applications/X.app", "/Users/other/a", "/Users/t/../other/a",
    ] {
      #expect(!LauncherModel.canTrash(path, home: home), "\(path)")
    }
  }

  /// 拍板 1A：路径模式里打开过一项，90 秒内再呼出回到原来的目录；目录是重读的，读完选回那一行；读完之前挪过选中的，
  /// 留在挪到的那一行
  @MainActor @Test func resumesPathModeAfterRunning() async throws {
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-path-\(UUID())")
      .resolvingSymlinksInPath()
    defer { try? FileManager.default.removeItem(at: root) }
    for folder in ["alpha", "beta"] {
      try FileManager.default.createDirectory(
        at: root.appending(path: folder), withIntermediateDirectories: true)
    }
    try Data().write(to: root.appending(path: "alpine.txt"))
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    let start = Date(timeIntervalSinceReferenceDate: 1000)
    model.query = root.path + "/"
    await model.pathLookup()
    model.selection = try #require(model.results.firstIndex { $0.title == "beta" })
    let picked = try #require(model.selectedItem)
    model.lastRun = picked
    model.executed = true
    model.didHide(now: start)
    model.prepareForShow(now: start.addingTimeInterval(30))
    await model.pathLookup()
    #expect(model.query == root.path + "/" && model.resumesQuery && model.selectedItem == picked)
    // 回来后目录还没读完就按 ↓：读完留在挪到的那一行，不打回原来那行、也不回第 0 行
    model.lastRun = picked
    model.executed = true
    model.didHide(now: start)
    model.prepareForShow(now: start.addingTimeInterval(30))
    #expect(model.handleCommand(#selector(NSResponder.moveDown(_:))))
    let moved = try #require(model.selectedItem)
    await model.pathLookup()
    #expect(moved != picked && model.selectedItem == moved)
    // 执行的是「还有 N 项」这种提示行、或者不在路径模式：照旧清空
    model.lastRun = LauncherItem(kind: .prompt, target: "x", title: "x", subtitle: "")
    model.executed = true
    model.didHide(now: start)
    model.prepareForShow(now: start.addingTimeInterval(1))
    #expect(model.query.isEmpty)
  }

  /// 启动器里的整条路
  @MainActor @Test func launcherPathMode() async throws {
    let root = FileManager.default.temporaryDirectory.appending(path: "kitty-path-\(UUID())")
      .resolvingSymlinksInPath()
    defer { try? FileManager.default.removeItem(at: root) }
    for folder in ["alpha", "beta/inner/seen", "beta/inner/.config"] {
      try FileManager.default.createDirectory(
        at: root.appending(path: folder), withIntermediateDirectories: true)
    }
    for file in ["alpine.txt", "beta/inner/.env", "beta/inner/seen/.only"] {
      try Data().write(to: root.appending(path: file))
    }
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    let base = root.path
    // 默认列出隐藏的
    var showsHidden = try #require(Prefs.defaults[Prefs.launcherPathHidden] as? Bool)
    #expect(showsHidden)
    model.showsPathHidden = (get: { showsHidden }, set: { showsHidden = $0 })

    // 文件夹在不在前跟着这台访达的设置
    let listed =
      PathBrowser.foldersFirst
      ? ["alpha", "beta", "alpine.txt"] : ["alpha", "alpine.txt", "beta"]
    // 正好是一个文件夹（末尾没有 /）：第一行是它本身，下面是里面的东西
    model.query = base
    await model.pathLookup()
    #expect(model.pathRequest != nil)
    #expect(model.results.map(\.title) == [root.lastPathComponent] + listed)
    #expect(model.results[0].completion == base + "/")
    #expect(model.results[1].completion == base + "/alpha/")
    #expect(model.results.contains { $0.completion == base + "/alpine.txt" })
    #expect(model.results.allSatisfy { $0.kind == .path && $0.contentType != nil })
    // 第一行是当前文件夹，固定在列表上面；没有隐藏项时没有眼睛
    #expect(model.results[0].pathRole == .current(showsHidden: nil))
    #expect(model.pinnedRows == 1 && model.groups.isEmpty)
    // 按住 ⌥ / ⌃ 不提示拿这条路径去搜索，⌘K 里也没有；⌘↩ 的照旧
    model.alternate = .option
    #expect(model.alternateSubtitle(for: model.results[0]) == nil)
    model.alternate = .control
    #expect(model.alternateSubtitle(for: model.results[0]) == nil)
    model.alternate = .command
    #expect(model.alternateSubtitle(for: model.results[0]) == "⌘↩ 在访达中显示")
    model.alternate = .none
    #expect(!model.actions(for: model.results[0]).contains { ["⌥↩", "⌃↩"].contains($0.shortcut) })

    // 最后一段没打完：在上一级里按开头筛，没有「这个文件夹」那一行
    model.query = base + "/al"
    await model.pathLookup()
    #expect(model.results.map(\.title) == ["alpha", "alpine.txt"] && model.pinnedRows == 0)
    model.query = base + "/zz"
    await model.pathLookup()
    #expect(model.results.isEmpty)
    model.query = base + "/nope/"
    await model.pathLookup()
    #expect(model.results.isEmpty && model.emptyText.contains("找不到"))

    // Tab 进文件夹（补成「…/beta/」，列出 inner），⇧Tab 回上一级
    model.query = base + "/be"
    await model.pathLookup()
    model.complete()
    await model.pathLookup()
    #expect(model.query == base + "/beta/")
    #expect(model.results.map(\.title) == ["beta", "inner"])
    #expect(model.handleCommand(#selector(NSResponder.insertBacktab(_:))))
    #expect(model.query == base + "/")
    // 选中的是来的那个文件夹：Tab 又进去了；手打的大小写不一样也认，隔着几级点面包屑同样
    #expect(model.selectedItem?.title == "beta")
    model.query = base + "/BETA/inner/"
    await model.pathLookup()
    model.goToPath(base + "/")
    #expect(model.selectedItem?.title == "beta")
    // 上一级还没读过：读到了再选中
    model.didHide(now: .now)
    model.query = base + "/beta/inner/"
    await model.pathLookup()
    model.goUpPath()
    await model.pathLookup()
    #expect(model.query == base + "/beta/" && model.selectedItem?.title == "inner")

    // 隐藏的照访达排在原位；拨那只眼睛（⇧⌘.）就不列，选中的留着；空文件夹只有它自己
    model.query = base + "/beta/inner"
    await model.pathLookup()
    #expect(Set(model.results.map(\.title)) == ["inner", "seen", ".config", ".env"])
    #expect(model.results[0].pathRole == .current(showsHidden: true))
    #expect(model.results.first { $0.title == ".env" }?.pathRole == .entry(hidden: true))
    #expect(model.results.first { $0.title == "seen" }?.pathRole == .entry(hidden: false))
    model.selection = try #require(model.results.firstIndex { $0.title == "seen" })
    model.togglePathHidden()
    #expect(!showsHidden && model.results.map(\.title) == ["inner", "seen"])
    #expect(model.selectedItem?.title == "seen")
    #expect(model.results[0].pathRole == .current(showsHidden: false))
    model.togglePathHidden()
    #expect(showsHidden && model.results.count == 4)
    model.query = base + "/alpha"
    await model.pathLookup()
    #expect(model.results.count == 1 && model.pinnedRows == 1)

    // ⌘K：在终端中打开、拷贝文件、复制终端写法的路径；临时目录不在主文件夹里，没有移到废纸篓
    model.query = base + "/alpine"
    await model.pathLookup()
    let titles = model.actions(for: try #require(model.selectedItem)).map(\.title)
    for title in ["快速查看", "在终端中打开", "拷贝文件", "复制终端写法的路径"] {
      #expect(titles.contains(title), "\(title)")
    }
    #expect(!titles.contains("移到废纸篓"))

    // ⌫ 退一级只在列着一个文件夹、路径以 / 结尾时；~/ 和 / 照常删字（按住不放能清空），不存在的文件夹里照常改错字
    for (query, goesUp) in [
      (base + "/alpha/", true), (base + "/alpha", false), (base + "/nope/", false), ("/", false),
      ("~/", false), ("//", false), ("alpine", false),
    ] {
      model.query = query
      await model.pathLookup()
      #expect(model.goesUpOnDelete == goesUp, "\(query)")
    }
    #expect(model.pathRequest == nil && model.pinnedRows == 0)
  }

  /// 真机实测（按需：TEST_RUNNER_KITTY_LIVE_PATH=<报告目录>）：用本机真实的文件夹走一遍启动器的路径模式，记下每个输入列出了什么、
  /// 读了多久，写进 <目录>/report.md。只读：不改偏好（读 Dev 版的「问过授权没有」），桌面 / 文稿这类按开关挡住、不会去读
  @MainActor
  @Test(
    .enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_PATH"] != nil))
  func liveRealFolders() async throws {
    let out = try #require(ProcessInfo.processInfo.environment["KITTY_LIVE_PATH"])
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    // 单测宿主不注册默认值：按 App 里的默认来
    let shows = Prefs.defaults[Prefs.launcherPathHidden] as? Bool == true
    model.showsPathHidden = (get: { shows }, set: { _ in })
    let containers =
      (try? FileManager.default.contentsOfDirectory(
        atPath: NSHomeDirectory() + "/Library/Containers"))?.sorted().first
    var queries = [
      "~", "~/", "~/.", "~/.loc", "~/.local", "~/L", "/", "/u", "/Applications/", "/usr/bin/",
      "/usr/bin/sw", "~/Documents/", "~/Desktop/", "~/Downloads/", "~/Library/Containers/",
      "~/Library/Calendars/", "/Volumes/", "/tmp", "/nope/",
    ]
    if let containers { queries.append("~/Library/Containers/\(containers)/") }
    var report = "# 路径模式真机实测\n\n本机 \(ProcessInfo.processInfo.operatingSystemVersionString)；"
    report += "问过文件夹授权：\(UserDefaults.standard.bool(forKey: Prefs.folderAccessRequested))\n\n"
    for query in queries {
      let start = ContinuousClock.now
      model.query = query
      await model.pathLookup()
      let elapsed = ContinuousClock.now - start
      let rows = model.results.prefix(8).map { row in
        row.kind == .prompt ? "〔\(row.title)〕" : row.title
      }
      report +=
        "- `\(query)`（\(elapsed.formatted(.units(allowed: [.milliseconds], fractionalPart: .show(length: 1))))，"
      report += "\(model.results.count) 行）：\(rows.joined(separator: " · "))"
      report += model.results.isEmpty ? "〔空：\(model.emptyText)〕" : ""
      report += "\n"
    }
    try report.write(toFile: out + "/report.md", atomically: true, encoding: .utf8)
  }
}
