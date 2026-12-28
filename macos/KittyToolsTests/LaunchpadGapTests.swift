// 启动台「允许留空位」的单测（issue #76，2026-12-28；规则 PLAN §10「启动台」留空位、mac-launchpad §1）：放到空格 / 图标上、
// 拿走以后留空、改行列数、关掉时挤紧、存法和旧版本读得了；方向键跳过空格；真的走一遍拖动状态机。
// 布局用一行字写：一个字母一格、「.」是空格、「|」分页、「(xy)」是里面有 x y 的文件夹。随机操作的那一份在 LaunchpadFuzzTests。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct LaunchpadGapTests {
  private func ref(_ name: Character) -> LaunchpadAppRef {
    LaunchpadAppRef(bundleID: "\(name)", path: "/Applications/\(name).app")
  }

  private func id(_ name: Character) -> String { LaunchpadTile.app(ref(name)).id }

  private func layout(_ text: String) -> LaunchpadLayout {
    LaunchpadLayout(
      pages: text.split(separator: "|", omittingEmptySubsequences: false).map { page in
        var tiles: [LaunchpadTile] = []
        var folder: [LaunchpadAppRef]?
        for character in page {
          switch character {
          case "(": folder = []
          case ")":
            tiles.append(.folder(LaunchpadFolder(name: "夹", pages: [folder ?? []])))
            folder = nil
          case ".": tiles.append(.gap)
          default:
            if folder != nil {
              folder?.append(ref(character))
            } else {
              tiles.append(.app(ref(character)))
            }
          }
        }
        return tiles
      })
  }

  private func text(_ layout: LaunchpadLayout) -> String {
    layout.pages.map(text).joined(separator: "|")
  }

  private func text(_ page: [LaunchpadTile]) -> String {
    page.map { tile in
      switch tile {
      case .app(let app): app.id
      case .folder(let folder): "(" + folder.apps.map(\.id).joined() + ")"
      case .gap: "."
      }
    }.joined()
  }

  private func put(_ name: Character, in from: String, page: Int = 0, slot: Int?, capacity: Int = 6)
    -> String
  {
    text(layout(from).putting(id(name), toPage: page, slot: slot, capacity: capacity))
  }

  // MARK: 放下去

  @Test func droppingOnAnEmptyCellMovesNothingElse() {
    #expect(put("b", in: "abc", slot: 5) == "a.c..b")
    #expect(put("b", in: "a.c..b", slot: 1) == "abc")
    #expect(put("c", in: "a.c", slot: 1) == "ac")
    // 落回原处 = 没挪
    #expect(put("b", in: "a.b.c", slot: 2) == "a.b.c")
    // 放到别的页的空格上，两页的别的图标都不动
    #expect(put("a", in: "abc|d.e", page: 1, slot: 1) == ".bc|dae")
    // 没给格子 = 末尾
    #expect(put("a", in: "abc|d.e", page: 1, slot: nil) == ".bc|d.ea")
    // 末尾那一格占着：放进最后一个空格，后面的不往前挪
    #expect(put("a", in: "abc|d.e.fg", page: 1, slot: nil) == ".bc|d.eafg")
  }

  @Test func droppingOnAnIconPushesUpToTheNextGap() {
    // 插到 b 前面：b c 往后挤，挤到第一个空格为止，e 不动
    #expect(put("a", in: "x|bc.e", page: 1, slot: 0) == "x|bc.e")
    #expect(put("x", in: "x|bc.e", page: 1, slot: 0) == "xbc" + "e")
    // 同一页里：手里那个原来的格子也是空格
    #expect(put("e", in: "bc.de", slot: 0) == "ebcd")
    // 后面没有空格、又放不下：往前挤，补掉前面最近的那个空格（满页里换个位置，别的页不受影响）
    #expect(put("a", in: "abcdef|g", slot: 3) == "bcadef|g")
    #expect(put("a", in: "abcdef|g", slot: 6) == "bcdefa|g")
    #expect(put("x", in: "x|.b.def", page: 1, slot: 4) == ".bdxef")
  }

  @Test func aFullPagePushesTheLastOneToTheNextPage() {
    #expect(put("x", in: "abcdef|gh|x", page: 0, slot: 1) == "axbcde|fgh")
    // 下一页有空格：只挤到第一个空格，后面的不动
    #expect(put("x", in: "abcdef|g.hi|x", page: 0, slot: 1) == "axbcde|fghi")
  }

  @Test func emptyPagesGoAndEdgesAddAPage() {
    // 拿走一页里的最后一个图标：只剩空格的页去掉
    #expect(put("x", in: "ab|..x|cd", page: 2, slot: 5) == "ab|cd...x")
    // 新开一页
    #expect(put("b", in: "abc", page: 1, slot: 0) == "a.c|b")
    #expect(put("z", in: "abc", slot: 0) == "abc")
  }

  // MARK: 文件夹

  @Test func foldersLeaveGapsWhereAppsCameFrom() {
    let made = layout("abcd").folding(
      id("a"), onto: id("c"), name: "夹", capacity: 6, keepsGaps: true)
    #expect(text(made) == ".b(ca)d")
    let folder = made.pages[0][2].folder!.id
    #expect(text(made.adding("b", to: folder, capacity: 6, keepsGaps: true)) == "..(cab)d")
    #expect(
      text(made.placing("d", inFolder: folder, page: 0, index: 0, capacity: 6, keepsGaps: true))
        == ".b(dca)")
    // 从文件夹里拖到第 5 格：文件夹只剩一个，就地换成它，别的不动
    #expect(put("c", in: "a(cd)b", slot: 5) == "adb..c")
    #expect(put("c", in: "a(cde)b", slot: 1) == "ac(de)b")
  }

  // MARK: 装卸、改行列数、关掉

  @Test func removedAppsLeaveGapsAndNewOnesGoLast() {
    let before = layout("abc|(de)f")
    #expect(text(before.removing("b", capacity: 6, keepsGaps: true)) == "a.c|(de)f")
    #expect(text(before.removing("b", capacity: 6)) == "ac|(de)f")
    // 卸了 b f 和整个文件夹，装了 n：n 接在最后一页末尾，不填中间的空格
    let kept = ["a", "c", "g", "n"].map { ref($0) }
    #expect(
      text(layout("abc|(de)fg").merged(apps: kept, capacity: 6, keepsGaps: true)) == "a.c|..gn")
    #expect(text(layout("abc|(de)fg").merged(apps: kept, capacity: 6)) == "ac|gn")
  }

  /// 一时不在的 App 7 天内回来：放回原处（Recall），空格和别的图标都跟原来一样
  @Test func appsThatComeBackReturnToTheirCell() {
    let before = layout("ab.c")
    let all = "abc".map(ref)
    let gone = before.merged(
      apps: "ac".map(ref), capacity: 6, recall: nil, keepsGaps: true)
    #expect(text(gone.layout) == "a..c")
    let back = gone.layout.merged(apps: all, capacity: 6, recall: gone.recall, keepsGaps: true)
    #expect(back.layout == before)
  }

  /// 开关关着时卸掉的，打开开关不会冒出空格；那个 App 回来照样放回原处
  @Test func turningItOnDoesNotInventGaps() {
    let gone = layout("abc").merged(apps: "ac".map(ref), capacity: 6, recall: nil)
    #expect(text(gone.layout) == "ac")
    let on = gone.layout.merged(
      apps: "ac".map(ref), capacity: 6, recall: gone.recall, keepsGaps: true)
    #expect(text(on.layout) == "ac")
    let back = on.layout.merged(
      apps: "abc".map(ref), capacity: 6, recall: on.recall, keepsGaps: true)
    #expect(text(back.layout) == "abc")
  }

  /// 更新后换了 bundle id（同一个路径）：留着空格也是原地换身份；它不算「回来了」，不会翻出以前拿掉的
  @Test func renamedAppsKeepTheirCell() {
    let renamed = LaunchpadAppRef(bundleID: "n", path: ref("c").path)
    let before = layout("a.c..(de)")
    let apps = [ref("a"), renamed, ref("d"), ref("e")]
    #expect(text(before.merged(apps: apps, capacity: 6, keepsGaps: true)) == "a.n..(de)")
    // 开关关着时卸了 b；打开开关以后 c 更新换了 id：b 那一格不冒出空格
    let gone = layout("abc").merged(apps: "ac".map(ref), capacity: 6, recall: nil)
    let on = gone.layout.merged(
      apps: [ref("a"), renamed], capacity: 6, recall: gone.recall, keepsGaps: true)
    #expect(text(on.layout) == "an")
    // b 再装回来：回到原处，c 还是新的身份
    let back = on.layout.merged(
      apps: [ref("a"), ref("b"), renamed], capacity: 6, recall: on.recall, keepsGaps: true)
    #expect(text(back.layout) == "abn")
  }

  /// 留空位时隐藏了一个、再关掉开关挤紧：7 天内再显示它，还回原处
  @Test func turningItOffKeepsTheWayBack() throws {
    let gone = layout("abc").merged(
      apps: "ac".map(ref), capacity: 6, recall: nil, keepsGaps: true)
    #expect(text(gone.layout) == "a.c")
    let closed = gone.layout.compacted()
    let recall = try #require(gone.recall).following(from: gone.layout, to: closed)
    let back = closed.merged(apps: "abc".map(ref), capacity: 6, recall: recall)
    #expect(text(back.layout) == "abc")
    // 用户动过布局的（记着的对不上）不改
    #expect(recall.following(from: layout("ca"), to: layout("c")) == recall)
  }

  @Test func changingTheGridUsesUpGapsFirst() {
    // 变大：不动。变小：先补掉这一页的空格，补完还放不下才顺到下一页
    #expect(text(layout("a.b..c|d").tidied(capacity: 9)) == "a.b..c|d")
    #expect(text(layout("a.b..c|d").tidied(capacity: 4)) == "a.bc|d")
    #expect(text(layout("a.bcde|f.g").tidied(capacity: 4)) == "abcd|efg")
  }

  @Test func turningItOffClosesGapsPageByPage() {
    #expect(text(layout("a.b..c|.d|e").compacted()) == "abc|d|e")
    let stored = layout("a.b|.c")
    let apps = "abc".map(ref)
    let kept = LaunchpadLayout.openingPlan(
      stored: .loaded(stored), apps: apps, defaults: [], capacity: 6, keepsGaps: true)
    #expect(kept.layout == stored && !kept.shouldSave)
    // 开关跟着别的路关上的（导入设置）：打开时也挤紧
    let closed = LaunchpadLayout.openingPlan(
      stored: .loaded(stored), apps: apps, defaults: [], capacity: 6)
    #expect(text(closed.layout) == "ab|c" && closed.shouldSave)
  }

  // MARK: 存法

  @Test func gapsSurviveSavingAndOldVersionsDropThem() throws {
    let saved = try #require(layout("a.b|..c").jsonString())
    let decoder = JSONDecoder()
    #expect(try decoder.decode(LaunchpadLayout.self, from: Data(saved.utf8)) == layout("a.b|..c"))
    #expect(saved.contains("\"format\":1"))
    // 旧版本不认识「gap」：它按「不认识的格子」跳过，等于挤紧（这里换一个谁都不认识的名字来试同一条路）
    let unknown = saved.replacingOccurrences(of: "\"gap\"", with: "\"later\"")
    let old = try decoder.decode(LaunchpadLayout.self, from: Data(unknown.utf8))
    #expect(text(old) == "ab|c")
    // 导出、导入走的那一份也带着空格；页尾的、只剩空格的页收拾掉
    #expect(SettingsArchive.layoutText(.string(saved)) == saved)
    let messy = try #require(layout("a.b..|...|c").jsonString())
    #expect(text(try decoder.decode(LaunchpadLayout.self, from: Data(messy.utf8))) == "a.b|c")
    #expect(!layout("a.b").isArranged(like: layout("ab")))
  }

  // MARK: 方向键

  @Test func arrowKeysSkipGaps() {
    // 4 列：a . . b / . . . . / . c . d
    let tiles = layout("a..b.....c.d").pages[0]
    func next(_ index: Int, _ direction: LaunchpadDirection) -> Int? {
      LaunchpadModel.neighbor(of: index, direction, in: tiles, columns: 4)
    }
    #expect(next(0, .right) == 3 && next(3, .left) == 0)
    #expect(next(3, .right) == nil && next(0, .left) == nil && next(9, .left) == nil)
    // 全空的那一行跳过去；列对不上取最近的
    #expect(next(0, .down) == 9 && next(3, .down) == 11 && next(9, .up) == 0 && next(11, .up) == 3)
    #expect(next(0, .up) == nil && next(9, .down) == nil)
    #expect(LaunchpadModel.entry(column: 3, in: layout(".....b.c").pages[0], columns: 4) == 7)
  }

  private func model(_ text: String, timing: LaunchpadDragTiming = .immediate) -> LaunchpadModel {
    let layout = layout(text)
    let catalog = layout.apps.map { ref in
      LaunchpadProjectApp(
        id: ref.id, ref: ref,
        item: LauncherItem(kind: .app, target: ref.path, title: ref.id, subtitle: ""),
        url: URL(filePath: ref.path), isSystem: false, inUtilities: false, isAppStore: false,
        category: nil)
    }
    let model = LaunchpadModel(
      layout: layout, catalog: catalog, icons: LaunchpadIcons(), columns: 3, rows: 2,
      screenSize: CGSize(width: 900, height: 600), dragTiming: timing)
    model.keepsGaps = true
    for page in 0..<model.pageCount {
      model.gridFrames[page] = CGRect(x: 0, y: 0, width: 900, height: model.metrics.gridHeight)
    }
    return model
  }

  @Test func arrowKeysOnTheBoardStartAtTheFirstIcon() {
    let board = model(".a..b|..c")
    board.navigate(.down)
    #expect(board.selected == 1)
    board.navigate(.down)
    #expect(board.selected == 4)
    board.navigate(.right)
    #expect(board.page == 1 && board.selected == 2)
    board.navigate(.left)
    #expect(board.page == 0 && board.selected == 4)
  }

  // MARK: 拖

  private func point(_ cell: Int, _ dx: CGFloat = 0.5, of model: LaunchpadModel) -> CGPoint {
    let rect = LaunchpadModel.cellRect(cell, in: model.gridFrames[0]!, metrics: model.metrics)
    return CGPoint(x: rect.minX + rect.width * dx, y: rect.midY)
  }

  private func shown(_ model: LaunchpadModel) -> String {
    model.previewTiles(page: model.page).map { $0.map { text([$0]) } ?? "." }.joined()
  }

  private func pick(_ name: Character, at cell: Int, in model: LaunchpadModel) {
    model.beginDrag(
      tile: .app(ref(name)), appID: ref(name).id, folder: nil, at: point(cell, of: model))
  }

  /// 快快地拖到空格上就松手（没停够让位要等的 0.15 秒）：也放在那一格，不落回原处
  @Test func aQuickDropOnAnEmptyCellStaysThere() {
    let board = model("abc", timing: .macOS15)
    var saved: LaunchpadLayout?
    board.onLayoutChange = { saved = $0 }
    pick("a", at: 0, in: board)
    board.updateDrag(location: point(5, of: board), pageWidth: 900)
    #expect(board.gapIndex(page: 0) == 5)
    #expect(shown(board) == ".bc...")
    board.endDrag()
    #expect(text(board.layout) == ".bc..a")
    #expect(saved == board.layout)
  }

  @Test func draggingOverIconsShowsWhatWillBeSaved() {
    let board = model("ab.cd")
    pick("d", at: 4, in: board)
    // b 的左边：b 往后挤到空格，c 不动；指针下面空出来，再动一点落点不变
    board.updateDrag(location: point(1, 0.05, of: board), pageWidth: 900)
    #expect(shown(board) == "a.bc")
    board.updateDrag(location: point(1, 0.1, of: board), pageWidth: 900)
    #expect(shown(board) == "a.bc")
    // 挪到最后一格：b 回到原处
    board.updateDrag(location: point(5, of: board), pageWidth: 900)
    #expect(shown(board) == "ab.c..")
    board.updateDrag(location: point(1, 0.05, of: board), pageWidth: 900)
    board.endDrag()
    #expect(text(board.layout) == "adbc")
  }

  /// 把一页的最后一个图标拖到后面的页：那一页没了，屏上还是放下去的那一页（开关开着、关着都一样）
  @Test(arguments: [true, false]) func thePageStaysWhenTheSourcePageGoes(keepsGaps: Bool) {
    let board = model("x|bc|d")
    board.keepsGaps = keepsGaps
    pick("x", at: 0, in: board)
    board.updateDrag(location: point(4, of: board), pageWidth: 900)
    // 停在边上翻过去（计时器不等，直接翻）
    board.go(to: 1)
    board.updateDrag(location: point(5, of: board), pageWidth: 900)
    board.endDrag()
    #expect(text(board.layout) == (keepsGaps ? "bc...x|d" : "bcx|d"))
    #expect(board.page == 0)
  }

  @Test func combiningAndCancellingStillWork() {
    let board = model("a.b")
    pick("a", at: 0, in: board)
    board.updateDrag(location: point(2, of: board), pageWidth: 900)
    board.armCombineForTesting()
    board.endDrag()
    #expect(text(board.layout) == "..(ba)")
    let other = model("a.b")
    pick("a", at: 0, in: other)
    other.updateDrag(location: point(4, of: other), pageWidth: 900)
    other.cancelDrag()
    #expect(text(other.layout) == "a.b")
  }

  /// 从文件夹里拖出来、直接叠到别的图标或别的文件夹上：开着、关着都行，别的格子不动
  @Test(arguments: [true, false]) func draggingOutOfAFolderCombines(keepsGaps: Bool) {
    func drop(on cell: Int, in text: String) -> String {
      let board = model(text)
      board.keepsGaps = keepsGaps
      let folder = board.layout.pages[0][0].folder!.id
      let target = board.layout.pages[0][cell].id
      board.openFolder(folder)
      let start = board.folderCellCenter(0)
      board.beginDrag(
        tile: .app(ref("x")), appID: "x", folder: folder, at: start, origin: start)
      let panel = board.folderPanelRect
      board.updateDrag(location: CGPoint(x: panel.midX, y: panel.minY - 30), pageWidth: 900)
      let drawn = board.previewTiles(page: 0).firstIndex { $0?.id == target }!
      board.updateDrag(location: point(drawn, of: board), pageWidth: 900)
      board.armCombineForTesting()
      #expect(board.drag?.combineTileID == target)
      board.endDrag()
      return self.text(board.layout)
    }
    #expect(drop(on: 2, in: "(xy)ab") == "ya(bx)")
    #expect(drop(on: 2, in: "(xyz)a(pq)") == "(yz)a(pqx)")
    // 满页也只动这两格：不会先拿出来、把最后的 e 挤到下一页（拖着时 e 被让位挤到屏外，停不上去，所以停在 d 上）
    #expect(drop(on: 4, in: "(xyz)abcde|f") == "(yz)abc(dx)e|f")
    if keepsGaps { #expect(drop(on: 3, in: "(xy)a.b.c") == "ya.(bx).c") }
  }

  /// 从文件夹里拖出来放到空格上：只多一个图标，别的不动（不会先插在文件夹后面再挪走、多留一个空格）
  @Test func draggingOutOfAFolderOntoAnEmptyCell() {
    let board = model("a(xyz)b")
    let folder = board.layout.pages[0][1].folder!.id
    board.openFolder(folder)
    let start = board.folderCellCenter(1)
    board.beginDrag(
      tile: .app(ref("y")), appID: "y", folder: folder, at: start, origin: start)
    let panel = board.folderPanelRect
    board.updateDrag(location: CGPoint(x: panel.midX, y: panel.minY - 30), pageWidth: 900)
    #expect(board.openFolderID == nil)
    board.updateDrag(location: point(5, of: board), pageWidth: 900)
    board.endDrag()
    #expect(text(board.layout) == "a(xz)b..y")
  }
}
