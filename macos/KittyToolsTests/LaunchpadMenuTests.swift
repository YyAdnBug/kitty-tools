// 启动台的右键菜单、拖进程序坞（2026-12-30；规矩在 mac-launchpad §1、§5）：点到哪个图标、菜单里有哪几项、各项做完布局变成什么样、
// 指针到了哪算程序坞。真的弹菜单、真的拖进程序坞、真按 F4 在 HANDTEST。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct LaunchpadMenuTests {
  private func ref(_ name: String) -> LaunchpadAppRef {
    LaunchpadAppRef(bundleID: name, path: "/Applications/\(name).app")
  }

  private func app(_ ref: LaunchpadAppRef, store: Bool = false) -> LaunchpadProjectApp {
    LaunchpadProjectApp(
      id: ref.id, ref: ref,
      item: LauncherItem(
        kind: .app, target: ref.path, title: ref.id, subtitle: "应用程序",
        names: [LauncherMatch.fold(ref.id)], initials: [LauncherMatch.initials(ref.id)]),
      url: URL(filePath: ref.path), isSystem: false, inUtilities: false, isAppStore: store,
      category: nil)
  }

  private let folder = LaunchpadFolder(
    name: "夹",
    pages: [
      [
        LaunchpadAppRef(bundleID: "x", path: "/Applications/x.app"),
        LaunchpadAppRef(bundleID: "y", path: "/Applications/y.app"),
      ]
    ])

  /// 第一页 a 夹(x y) b，第二页 c；目录里另有没排进来的 h（隐藏着的），b 是 App Store 装的
  private func model() -> LaunchpadModel {
    let layout = LaunchpadLayout(pages: [
      [.app(ref("a")), .folder(folder), .app(ref("b"))], [.app(ref("c"))],
    ])
    let model = LaunchpadModel(
      layout: layout,
      catalog: ["a", "b", "c", "x", "y", "h"].map { app(ref($0), store: $0 == "b") },
      icons: LaunchpadIcons(), columns: 3, rows: 2, screenSize: CGSize(width: 900, height: 600))
    model.gridFrames = Dictionary(
      uniqueKeysWithValues: (0..<2).map {
        (
          $0,
          CGRect(
            x: 0, y: model.metrics.gridTop, width: 900, height: model.metrics.gridHeight)
        )
      })
    return model
  }

  private func titles(_ model: LaunchpadModel, _ target: LaunchpadMenuTarget) -> [String] {
    model.menuItems(for: target).map(\.title)
  }

  private func run(_ model: LaunchpadModel, _ target: LaunchpadMenuTarget, _ title: String) throws {
    try #require(model.menuItems(for: target).first { $0.title == title }).run()
  }

  private func pages(_ model: LaunchpadModel) -> [[String]] {
    model.layout.pages.map { page in
      page.map { tile in
        tile.folder.map { "(" + $0.apps.map(\.id).joined() + ")" } ?? tile.app?.id ?? "."
      }
    }
  }

  /// 图标和名字都算点到，格子边上的空处不算；文件夹开着时认里面的，常用那一排认自己的
  @Test func hitsIconsAndNames() throws {
    let model = model()
    let center = try #require(model.cellCenter(page: 0, index: 0))
    let icon = model.metrics.icon
    #expect(model.menuTarget(at: center) == .app(ref("a")))
    let name = CGPoint(x: center.x, y: center.y - LaunchpadMetrics.iconLift + icon * 0.61 + 12)
    #expect(model.menuTarget(at: name) == .app(ref("a")))
    #expect(model.menuTarget(at: CGPoint(x: center.x + icon * 0.7, y: center.y)) == nil)
    let second = try #require(model.cellCenter(page: 0, index: 1))
    #expect(model.menuTarget(at: second) == .folder(folder.id))
    // 第一页只有三个：第二行是空的
    let empty = try #require(model.cellCenter(page: 0, index: 4))
    #expect(model.menuTarget(at: empty) == nil)

    model.openFolder(folder.id)
    #expect(model.menuTarget(at: model.folderCellCenter(1)) == .app(ref("y")))
    #expect(model.menuTarget(at: model.folderCellCenter(4)) == nil)
    model.closeFolder()

    // 正拖着时不弹
    model.beginDrag(tile: .app(ref("a")), appID: "a", folder: nil, at: center)
    #expect(model.menuTarget(at: center) == nil)
    model.endDrag()

    model.frequent = [ref("c")]
    model.gridFrames[0] = CGRect(
      x: 0, y: model.metrics.gridTop, width: 900, height: model.metrics.gridHeight)
    let cell = model.metrics
    let row = CGPoint(
      x: cell.side + cell.cellWidth / 2, y: cell.frequentTop + cell.cellHeight / 2)
    #expect(model.menuTarget(at: row) == .app(ref("c")))
    #expect(model.menuTarget(at: CGPoint(x: row.x + cell.cellWidth, y: row.y)) == nil)
  }

  @Test func itemsFollowWhereTheAppIs() {
    let model = model()
    #expect(
      titles(model, .app(ref("a"))) == ["打开", "在访达中显示", "移到文件夹", "从启动台隐藏"])
    #expect(
      titles(model, .app(ref("b"))) == ["打开", "在访达中显示", "移到文件夹", "从启动台隐藏", "删除…"])
    // 只有它自己那一个文件夹：没有别的可移
    #expect(
      titles(model, .app(ref("x"))) == ["打开", "在访达中显示", "移出文件夹", "从启动台隐藏"])
    #expect(titles(model, .folder(folder.id)) == ["打开", "改名", "解散文件夹"])
    model.query = "x"
    #expect(titles(model, .app(ref("x"))).contains("显示它在哪儿"))
    // 隐藏着的只在搜索里找得到：只给放回来
    #expect(titles(model, .app(ref("h"))) == ["打开", "在访达中显示", "在启动台里显示"])
    // 文件夹没了、App 不在目录里：没有菜单
    #expect(titles(model, .folder(UUID())).isEmpty)
    #expect(titles(model, .app(ref("gone"))).isEmpty)
  }

  @Test func movingInAndOutOfFolders() throws {
    let model = model()
    var saved = 0
    model.onLayoutChange = { _ in saved += 1 }
    model.go(to: 1)
    // 第二页唯一的 c 移进文件夹：那一页没了，看着的夹回第一页
    let move = try #require(
      model.menuItems(for: .app(ref("c"))).first { $0.title == "移到文件夹" }?.submenu)
    #expect(move.map(\.title) == ["夹"])
    move[0].run()
    #expect(pages(model) == [["a", "(xyc)", "b"]])
    #expect(model.page == 0)

    model.openFolder(folder.id)
    try run(model, .app(ref("x")), "移出文件夹")
    #expect(pages(model) == [["a", "(yc)", "x", "b"]])
    #expect(model.openFolderID == folder.id)
    // 只剩一个就地解散：开着的文件夹跟着关上
    try run(model, .app(ref("y")), "移出文件夹")
    #expect(pages(model) == [["a", "c", "y", "x", "b"]])
    #expect(model.openFolderID == nil)
    #expect(saved == 3)
  }

  /// 留空位时移出来的放进文件夹后面那个空格，别的不动
  @Test func movingOutKeepsGaps() throws {
    let model = model()
    model.keepsGaps = true
    model.replace(
      layout: LaunchpadLayout(pages: [[.folder(folder), .gap, .app(ref("a"))]]))
    try run(model, .app(ref("x")), "移出文件夹")
    #expect(pages(model) == [["y", "x", "a"]])
  }

  @Test func folderActions() throws {
    let model = model()
    var dissolved: LaunchpadLayout?
    model.onDissolve = { _, before in dissolved = before }
    let before = model.layout
    try run(model, .folder(folder.id), "改名")
    #expect(model.openFolderID == folder.id && model.renamesOpenedFolder)
    model.closeFolder()
    try run(model, .folder(folder.id), "解散文件夹")
    #expect(pages(model) == [["a", "x", "y", "b"], ["c"]])
    #expect(dissolved == before)
  }

  @Test func showsWhereASearchResultIs() {
    let model = model()
    model.query = "c"
    model.showPlace(ofApp: "c")
    #expect(!model.isSearching && model.page == 1 && model.selected == 0)
    model.query = "y"
    model.showPlace(ofApp: "y")
    #expect(!model.isSearching && model.page == 0)
    #expect(model.openFolderID == folder.id && model.selected == 1)
    // 搜索时先隐藏了前面的一个：清掉搜索它才从布局里拿掉，后面的往前挪一格，照挪好的选
    model.closeFolder()
    model.onSettled = { [unowned model] in
      model.replace(layout: model.layout.removing("a", capacity: 6, keepsGaps: false))
    }
    model.query = "b"
    model.showPlace(ofApp: "b")
    #expect(model.page == 0 && model.selected == 1)
  }

  /// 文件夹开着时换布局（在里面右键隐藏、删除）：文件夹关了，焦点还给搜索框，接着打字就是搜索
  @Test func replacingGivesTheFocusBack() {
    let model = model()
    var focused = true
    model.onSearchFocus = { focused = $0 }
    model.openFolder(folder.id)
    #expect(!focused)
    model.replace(layout: model.layout)
    #expect(focused && model.openFolderID == nil)
  }

  /// 事件的位置 → 格子坐标：从程序坞图标打开时网格给菜单栏（30）和程序坞（80）让了边
  @Test func eventPointsSkipTheInsets() throws {
    let model = model()
    let frame = NSRect(x: -20000, y: -20000, width: 900, height: 710)
    let panel = LaunchpadPanel(
      frame: frame, model: model,
      visibleFrame: NSRect(x: frame.minX, y: frame.minY + 80, width: 900, height: 600))
    let event = try #require(
      NSEvent.mouseEvent(
        with: .rightMouseDown, location: NSPoint(x: 200, y: 710 - 30 - 150), modifierFlags: [],
        timestamp: 0, windowNumber: 0, context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
    #expect(panel.gridPoint(event) == CGPoint(x: 200, y: 150))
    #expect(!panel.coversDock)
  }

  // MARK: 拖进程序坞

  /// 系统接过去拖：布局不变、手里那份没了，这一下剩的「挪」不再当成新的按下
  @Test func handOffLeavesTheLayoutAlone() throws {
    let model = model()
    let before = model.layout
    let start = try #require(model.cellCenter(page: 0, index: 0))
    model.beginDrag(tile: .app(ref("a")), appID: "a", folder: nil, at: start)
    model.updateDrag(location: CGPoint(x: start.x + 40, y: 590), pageWidth: 900)
    #expect(model.drag?.isDragging == true)
    model.handOffDrag()
    #expect(model.drag == nil && model.landing == nil && model.layout == before)
    model.beginDrag(tile: .app(ref("a")), appID: "a", folder: nil, at: start)
    #expect(model.drag == nil)
  }

  @Test func dockZone() {
    let frame = CGRect(x: 100, y: 50, width: 1000, height: 800)
    func zone(
      bottom: CGFloat = 0, left: CGFloat = 0, right: CGFloat = 0, covers: Bool,
      hides: Bool = false
    ) -> CGRect? {
      LaunchpadDockDrop.zone(
        frame: frame,
        visible: CGRect(
          x: frame.minX + left, y: frame.minY + bottom, width: 1000 - left - right,
          height: 800 - bottom - 30),
        covers: covers, hidesAtBottom: hides)
    }
    // 盖着程序坞、自动隐藏：底边一条；程序坞露在上面：它那一整条
    let band = CGRect(x: 100, y: 50, width: 1000, height: LaunchpadDockDrop.band)
    #expect(zone(bottom: 80, covers: true) == band)
    #expect(zone(covers: true, hides: true) == band)
    #expect(zone(bottom: 4, covers: false, hides: true) == band)
    #expect(zone(bottom: 80, covers: false) == CGRect(x: 100, y: 50, width: 1000, height: 80))
    // 左右两边的：露着才算，盖着时那条边留给翻页
    #expect(zone(left: 70, covers: false) == CGRect(x: 100, y: 50, width: 70, height: 800))
    #expect(zone(right: 70, covers: false) == CGRect(x: 1030, y: 50, width: 70, height: 800))
    #expect(zone(left: 70, covers: true) == nil)
    // 程序坞在别的屏上
    #expect(zone(covers: true) == nil)
  }
}
