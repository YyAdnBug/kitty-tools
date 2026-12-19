// 刘海岛的文件暂存（2026-12-19，Shell/IslandShelf.swift）：放进来的先后、去重、上限，认文件的路径，存进偏好再读回来，
// 文件不在了拿掉，拖着文件算不算靠近刘海、没刘海的屏上那一块在哪，拖出去之后留不留。偏好用临时偏好域，不碰 Dev 版的。

import AppKit
import Foundation
import Testing

@testable import KittyTools

@MainActor struct IslandShelfTests {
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
}
