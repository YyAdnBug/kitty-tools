// 刘海岛的文件暂存（2026-12-19，Shell/IslandShelf.swift）：放进来的先后、去重、上限，认文件的路径，存进偏好再读回来，
// 文件不在了拿掉，拖着文件算不算靠近刘海、没刘海的屏上那一块在哪，拖出去之后留不留。偏好用临时偏好域，不碰 Dev 版的。

import AppKit
import Foundation
import Testing

@testable import KittyTools

@MainActor struct IslandShelfTests {
  /// 来源 App 先清空拖放剪贴板、后写文件：清空那一下问到的是「还没有」，写进去了（计数不再变）再问就有；网页链接、文字不算。
  /// 用自己起名的剪贴板，不碰拖放和系统剪贴板
  @Test func fileDragIsSeenAfterLateWrite() {
    let pasteboard = NSPasteboard(name: .init("kitty-shelf-test-\(UUID().uuidString)"))
    defer { pasteboard.releaseGlobally() }
    let baseline = pasteboard.changeCount
    #expect(!Island.hasFiles(pasteboard, since: baseline))
    pasteboard.clearContents()
    let cleared = pasteboard.changeCount
    #expect(cleared != baseline && !Island.hasFiles(pasteboard, since: baseline))
    pasteboard.setString("a.txt", forType: .string)
    #expect(!Island.hasFiles(pasteboard, since: baseline))
    pasteboard.addTypes([.fileURL], owner: nil)
    pasteboard.setString("file:///tmp/a.txt", forType: .fileURL)
    #expect(pasteboard.changeCount == cleared && Island.hasFiles(pasteboard, since: baseline))
    // 这一下按住之前就有的文件不算
    #expect(!Island.hasFiles(pasteboard, since: cleared))
    pasteboard.clearContents()
    pasteboard.writeObjects([URL(string: "https://example.com")! as NSURL])
    #expect(!Island.hasFiles(pasteboard, since: baseline))
  }

  /// 新的一批排最前、照拖进来的先后；已经在架子上的挪到最前、只留一份；超过上限挤掉最旧的
  @Test func addingKeepsNewestFirstWithoutDuplicates() {
    #expect(IslandShelf.adding(["c", "d"], to: ["a", "b"], limit: 30) == ["c", "d", "a", "b"])
    #expect(
      IslandShelf.adding(["b", "e"], to: ["a", "b", "c"], limit: 30) == ["b", "e", "a", "c"])
    #expect(IslandShelf.adding(["x", "x"], to: [], limit: 30) == ["x"])
    #expect(IslandShelf.adding(["n"], to: ["a", "b", "c"], limit: 3) == ["n", "a", "b"])
    #expect(IslandShelf.adding([], to: ["a"], limit: 30) == ["a"])
  }

  /// 认文件用的路径：去掉 . 和 ..、不带末尾的斜杠（文件夹带不带斜杠都是同一个），根目录照旧是 /
  @Test func keyNormalizesPaths() {
    #expect(IslandShelf.key(URL(filePath: "/Users/me/Desktop/a.pdf")) == "/Users/me/Desktop/a.pdf")
    #expect(IslandShelf.key(URL(filePath: "/Users/me/Folder/")) == "/Users/me/Folder")
    #expect(IslandShelf.key(URL(filePath: "/Users/me/x/../a b.txt")) == "/Users/me/a b.txt")
    #expect(IslandShelf.key(URL(filePath: "/")) == "/")
  }

  /// add 返回真正新加了几个；拖同一个文件夹（带 / 不带斜杠）不算两个；存进偏好，换一份架子读回来还在；移除、清空跟着存
  @Test func persistsAndCountsAdditions() throws {
    let name = "kitty-shelf-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { defaults.removePersistentDomain(forName: name) }
    let shelf = IslandShelf(defaults: defaults)
    #expect(shelf.items.isEmpty)
    let a = URL(filePath: "/tmp/kitty-shelf/a.pdf")
    let folder = URL(filePath: "/tmp/kitty-shelf/Folder/")
    #expect(shelf.add([a, folder]) == 2)
    #expect(shelf.add([URL(filePath: "/tmp/kitty-shelf/Folder"), a]) == 0)
    #expect(
      shelf.items.map(IslandShelf.key) == ["/tmp/kitty-shelf/Folder", "/tmp/kitty-shelf/a.pdf"])
    #expect(
      defaults.stringArray(forKey: Prefs.islandShelfItems) == [
        "/tmp/kitty-shelf/Folder", "/tmp/kitty-shelf/a.pdf",
      ])
    let reread = IslandShelf(defaults: defaults)
    #expect(reread.items.map(IslandShelf.key) == shelf.items.map(IslandShelf.key))
    reread.remove(URL(filePath: "/tmp/kitty-shelf/Folder/"))
    #expect(defaults.stringArray(forKey: Prefs.islandShelfItems) == ["/tmp/kitty-shelf/a.pdf"])
    reread.clear()
    #expect(defaults.object(forKey: Prefs.islandShelfItems) == nil)
  }

  /// 上限：一次拖进来超过 limit 个，只留最前面的 limit 个
  @Test func capsAtLimit() {
    let shelf = IslandShelf()
    let many = (0..<(IslandShelf.limit + 5)).map { URL(filePath: "/tmp/kitty-shelf/\($0).txt") }
    #expect(shelf.add(many) == IslandShelf.limit)
    #expect(shelf.items.count == IslandShelf.limit)
    #expect(shelf.items.first == many.first)
  }

  /// 原文件被删、被挪走：核一下就从架子上消失，返回还在的；都在时不动
  @Test func pruneDropsMissingFiles() {
    let kept = URL(filePath: "/tmp/kitty-shelf/kept.png")
    let gone = URL(filePath: "/tmp/kitty-shelf/gone.png")
    let shelf = IslandShelf(items: [gone, kept])
    #expect(shelf.prune(exists: { $0 == kept }) == [kept])
    #expect(shelf.items == [kept])
    #expect(shelf.prune(exists: { _ in true }) == [kept])
    // 真的文件系统：临时目录里建一个、删掉它
    let file = FileManager.default.temporaryDirectory.appending(
      path: "kitty-shelf-\(UUID().uuidString).txt")
    FileManager.default.createFile(atPath: file.path(percentEncoded: false), contents: Data())
    let real = IslandShelf(items: [file])
    #expect(real.prune() == [file])
    try? FileManager.default.removeItem(at: file)
    #expect(real.prune().isEmpty)
  }

  /// 只有「没有这个文件」才算不在：看不了的（文件夹没给权限，同桌面 / 文稿没给授权）照旧算在，不从架子上拿掉
  @Test func unreadableCountsAsPresent() throws {
    let folder = FileManager.default.temporaryDirectory.appending(
      path: "kitty-shelf-locked-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer {
      try? FileManager.default.setAttributes(
        [.posixPermissions: 0o755], ofItemAtPath: folder.path(percentEncoded: false))
      try? FileManager.default.removeItem(at: folder)
    }
    let file = folder.appending(path: "a.txt")
    FileManager.default.createFile(atPath: file.path(percentEncoded: false), contents: Data())
    try FileManager.default.setAttributes(
      [.posixPermissions: 0o000], ofItemAtPath: folder.path(percentEncoded: false))
    #expect(IslandShelf.exists(file))
    // 看不了的连「有没有」都说不准：当在
    #expect(IslandShelf.exists(folder.appending(path: "missing.txt")))
    try FileManager.default.setAttributes(
      [.posixPermissions: 0o755], ofItemAtPath: folder.path(percentEncoded: false))
    #expect(!IslandShelf.exists(folder.appending(path: "missing.txt")))
  }

  /// 靠近刘海：刘海本身、两边各 32 以内、下面 24 以内算；再远、或者别的屏上不算
  @Test func nearTheNotch() {
    let notch = CGRect(x: 650, y: 945, width: 212, height: 37)
    #expect(IslandShelf.isNear(CGPoint(x: 756, y: 960), zone: notch))
    #expect(IslandShelf.isNear(CGPoint(x: 620, y: 960), zone: notch))
    #expect(IslandShelf.isNear(CGPoint(x: 890, y: 925), zone: notch))
    #expect(!IslandShelf.isNear(CGPoint(x: 610, y: 960), zone: notch))
    #expect(!IslandShelf.isNear(CGPoint(x: 756, y: 915), zone: notch))
    #expect(!IslandShelf.isNear(CGPoint(x: 756, y: 2000), zone: notch))
  }

  /// 没刘海的屏：菜单栏正中一块 200 宽、菜单栏那么高；菜单栏藏着（不到 20）、系统自己的灵动岛上没有
  @Test func capsuleZoneSitsInTheMenuBar() {
    let screen = CGRect(x: 0, y: 0, width: 1920, height: 1080)
    #expect(
      IslandShelf.capsuleZone(screen: screen, menuBar: 25, systemIsland: false)
        == CGRect(x: 860, y: 1055, width: 200, height: 25))
    #expect(IslandShelf.capsuleZone(screen: screen, menuBar: 0, systemIsland: false) == nil)
    #expect(IslandShelf.capsuleZone(screen: screen, menuBar: 25, systemIsland: true) == nil)
  }

  /// 拖出去之后：没放成、按住 ⌥ 放下（拷贝）留着；挪走、拷进别的 App 拿掉
  @Test func keepsAfterDragOnlyWhenCopiedWithOption() {
    #expect(IslandShelf.keeps(after: [], option: false))
    #expect(IslandShelf.keeps(after: .copy, option: true))
    #expect(!IslandShelf.keeps(after: .copy, option: false))
    #expect(!IslandShelf.keeps(after: .move, option: false))
    #expect(!IslandShelf.keeps(after: .generic, option: false))
  }

  /// 摆出来的岛：给了架子才有那一块；只给 shelfReceiving 又没开那一张 = 拖着文件刚靠近、只有那一格的那一张（开着、
  /// 当作那一张）；开着那一张时拖进来不是只有那一格
  @Test func stagedIslandShowsTheShelf() {
    let files = [URL(filePath: "/tmp/kitty-shelf/a.pdf")]
    let plain = Island(showing: nil)
    #expect(!plain.showsShelf && !plain.isBoardOpen)
    let dropping = Island(showing: nil, shelf: files, shelfReceiving: true)
    #expect(dropping.showsShelf && dropping.shelfOnly && dropping.isBoardOpen && dropping.isOpen)
    #expect(dropping.shelf.items == files)
    let board = Island(showing: nil, board: [], shelf: files, shelfReceiving: true)
    #expect(board.isBoardOpen && !board.shelfOnly && board.shelfReceiving)
  }

  /// 外接盘、网络盘：/Volumes/<名>/… 认出是哪块盘；盘推出了（挂载点不在）的照旧留着、算暂时用不了，不当成被删了
  @Test func unmountedVolumesStay() {
    #expect(IslandShelf.volume(of: "/Volumes/Backup/项目/a.pdf") == "/Volumes/Backup")
    #expect(IslandShelf.volume(of: "/Volumes/Backup") == nil)
    #expect(IslandShelf.volume(of: "/Users/me/Volumes/x/a.pdf") == nil)
    #expect(IslandShelf.volume(of: "/Users/me/a.pdf") == nil)
    let away = URL(filePath: "/Volumes/Backup/a.pdf")
    let gone = URL(filePath: "/Users/me/gone.pdf")
    let shelf = IslandShelf(items: [away, gone])
    let kept = shelf.prune(exists: { _ in false }, mounted: { _, _ in false })
    #expect(kept == [away] && shelf.items == [away])
    // 盘接上了、文件确实没了：拿掉
    #expect(shelf.prune(exists: { _ in false }, mounted: { _, _ in true }).isEmpty)
    #expect(!IslandShelf(items: [away]).isAvailable(URL(filePath: "/Volumes/kitty-no-such-disk/a")))
    #expect(IslandShelf().isAvailable(URL(filePath: "/Users/me/a.pdf")))
  }

  /// 插着的是另一块同名的盘：当成没接上、留着；放进来时那块盘的 UUID 重启后还在，清空再撤销也还在；没有盘挂着的空文件夹
  /// 不算接上（对标排查 plugins-A5）
  @Test func anotherDiskWithTheSameNameIsNotTheOne() throws {
    let name = "kitty-shelf-test-\(UUID().uuidString)"
    let defaults = try #require(UserDefaults(suiteName: name))
    defer { defaults.removePersistentDomain(forName: name) }
    let file = URL(filePath: "/Volumes/NO NAME/a.pdf")
    let other = { (_: String, uuid: String?) in uuid == "B" }
    let shelf = IslandShelf(defaults: defaults)
    shelf.add([file], uuid: { _ in "A" })
    #expect(shelf.prune(exists: { _ in false }, mounted: other) == [file])
    shelf.clear()
    #expect(defaults.object(forKey: Prefs.islandShelfVolumes) == nil)
    shelf.restore([file])
    let reread = IslandShelf(defaults: defaults)
    #expect(reread.prune(exists: { _ in false }, mounted: other) == [file])
    #expect(reread.prune(exists: { _ in false }, mounted: { $1 == "A" }).isEmpty)
    #expect(IslandShelf.isMounted("/", nil) && !IslandShelf.isMounted("/", "另一块"))
    #expect(!IslandShelf.isMounted(NSTemporaryDirectory(), nil))
  }

  /// 还没问过文件夹授权时：桌面、文稿、下载、iCloud 云盘里的不碰（一碰就弹授权框），照旧留着；别处照常核
  @Test func protectedFoldersSkippedBeforeAsking() {
    let home = "/Users/me"
    #expect(IslandShelf.isProtected("/Users/me/Desktop/a.png", home: home))
    #expect(IslandShelf.isProtected("/Users/me/Documents/x/b.pdf", home: home))
    #expect(IslandShelf.isProtected("/Users/me/Downloads/c.zip", home: home))
    #expect(
      IslandShelf.isProtected(
        "/Users/me/Library/Mobile Documents/com~apple~CloudDocs/d.key", home: home))
    #expect(!IslandShelf.isProtected("/Users/me/Desktop", home: home))
    #expect(!IslandShelf.isProtected("/Users/me/Movies/e.mov", home: home))
    #expect(!IslandShelf.isProtected("/Users/other/Desktop/a.png", home: home))
    let desk = URL(filePath: "/Users/me/Desktop/a.png")
    let movie = URL(filePath: "/Users/me/Movies/e.mov")
    var touched: [URL] = []
    let shelf = IslandShelf(items: [desk, movie])
    let kept = shelf.prune(
      checksProtected: false,
      exists: {
        touched.append($0)
        return false
      }, home: home)
    #expect(kept == [desk] && touched == [movie])
    // 点开 / 拖出 / 共享时照常核
    #expect(shelf.prune(exists: { _ in false }, home: home).isEmpty)
  }

  /// 临时目录里的（一次性副本）不收：/var 和 /private/var 两种写法都认，别处不算
  @Test func temporaryCopiesAreRefused() {
    let temporary = "/var/folders/ab/xyz/T/"
    #expect(
      IslandShelf.isTemporary("/var/folders/ab/xyz/T/Kitty Tools 截图/a.png", temporary: temporary))
    #expect(IslandShelf.isTemporary("/private/var/folders/ab/xyz/T/a.png", temporary: temporary))
    #expect(
      IslandShelf.isTemporary(
        "/var/folders/ab/xyz/T/a.png", temporary: "/private/var/folders/ab/xyz/T"))
    #expect(!IslandShelf.isTemporary("/var/folders/ab/xyz/Tother/a.png", temporary: temporary))
    #expect(!IslandShelf.isTemporary("/Users/me/Desktop/a.png", temporary: temporary))
    // 本 App 晾衣绳 / 截图缩略图拖出来的那一份就在临时目录里
    #expect(
      IslandShelf.isTemporary(
        IslandShelf.key(ShotShelf.dragDirectory.appending(path: "x/a.png")),
        temporary: NSTemporaryDirectory()))
  }

  /// 压缩：包放在第一个文件旁边，也放进架子、排最前；原来的还在架子上
  @Test func compressesOntoTheShelf() async throws {
    let folder = FileManager.default.temporaryDirectory.appending(
      path: "kitty-shelf-zip-\(UUID().uuidString)")
    try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
    defer { try? FileManager.default.removeItem(at: folder) }
    let files = ["甲.txt", "乙.txt"].map { folder.appending(path: $0) }
    for file in files { try Data("喵".utf8).write(to: file) }
    let island = Island(
      showing: nil, geometry: .notch(width: 212, height: 37.5), board: [], shelf: files)
    island.compressShelf()
    for _ in 0..<600 where island.shelf.items.count < 3 {
      try await Task.sleep(for: .milliseconds(50))
    }
    #expect(island.shelf.items.count == 3 && !island.isBoardOpen)
    let archive = try #require(island.shelf.items.first)
    #expect(archive.pathExtension == "zip")
    #expect(IslandShelf.key(archive.deletingLastPathComponent()) == IslandShelf.key(folder))
    #expect(island.content?.title == "已压缩" && island.actions.count == 2)
    let list = try await Subprocess.run("/usr/bin/tar", ["-tf", archive.path], captures: true)
    #expect(list.output.split(separator: "\n").count == 2)
  }

  /// 撤销清空：清掉的放回去，清空之后新放进来的照旧排在前面、不重复
  @Test func restoreAfterClear() {
    let a = URL(filePath: "/tmp/kitty-shelf/a")
    let b = URL(filePath: "/tmp/kitty-shelf/b")
    let c = URL(filePath: "/tmp/kitty-shelf/c")
    let shelf = IslandShelf(items: [a, b])
    let previous = shelf.items
    shelf.clear()
    shelf.add([c, a])
    shelf.restore(previous)
    #expect(shelf.items == [c, a, b])
  }

  /// 岛让不让那一格顶上来：框选 / 键盘 / 推着时都不；那一张开着看有没有暂存那一块；带按钮的提示、挂着的提醒、活动的卡片不顶；
  /// 只是说一声的提示照样顶；窗口在别的屏上开着时不
  @Test func whenTheShelfMayTakeOver() {
    func takes(
      suppressed: Bool = false, keyboard: Bool = false, pulling: Bool = false,
      board: Bool = false, shelf: Bool = true, showing: (actions: Bool, pinned: Bool)? = nil,
      card: Bool = false, elsewhere: Bool = false
    ) -> Bool {
      Island.takesShelfDrop(
        suppressed: suppressed, holdsKeyboard: keyboard, pulling: pulling, boardOpen: board,
        showsShelf: shelf, showing: showing, card: card, elsewhere: elsewhere)
    }
    #expect(takes())
    #expect(!takes(suppressed: true) && !takes(keyboard: true) && !takes(pulling: true))
    #expect(takes(board: true) && !takes(board: true, shelf: false))
    #expect(!takes(keyboard: true, board: true))
    #expect(takes(showing: (actions: false, pinned: false)))
    #expect(!takes(showing: (actions: true, pinned: false)))
    #expect(!takes(showing: (actions: false, pinned: true)))
    #expect(!takes(showing: (actions: false, pinned: false), card: true))
    #expect(!takes(elsewhere: true))
  }

  /// 接拖进来的文件：只记位置，先要通用的，再退到替身、拷贝；什么都不给就不收
  @Test func dropOperationPrefersGeneric() {
    #expect(Island.shelfDropOperation(.every) == .generic)
    #expect(Island.shelfDropOperation([.copy, .link]) == .link)
    #expect(Island.shelfDropOperation(.copy) == .copy)
    #expect(Island.shelfDropOperation(.move) == [])
    #expect(Island.shelfDropOperation([]) == [])
  }

  /// 开那一张时把暂存的几样复位：拖着文件开的是只有那一格的那一张（在接），之后点刘海 / 快捷键开的是整张、不在接
  @Test func openBoardResetsShelfState() {
    let island = Island(showing: nil, geometry: .notch(width: 200, height: 32), shelf: [])
    island.openBoard(dropping: true)
    #expect(
      island.isBoardOpen && island.shelfOnly && island.shelfReceiving && !island.shelfTargeted)
    island.shelfTargeted = true
    island.dismiss()
    island.openBoard()
    #expect(
      island.isBoardOpen && !island.shelfOnly && !island.shelfReceiving && !island.shelfTargeted)
  }

  /// 空着那一句说往哪拖：摆出来的岛照它的样子（刘海 / 菜单栏正中）
  @Test func emptyHintFollowsTheSpot() {
    #expect(Island(showing: nil, geometry: .notch(width: 200, height: 32)).shelfSpot == .notch)
    #expect(Island(showing: nil, geometry: .capsule(menuBar: 24)).shelfSpot == .menuBar)
  }
}
