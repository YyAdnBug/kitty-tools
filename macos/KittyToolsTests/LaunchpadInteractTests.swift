// 交互对齐 macOS 15 的那一轮（2026-10-18，方案 build/research/launchpad/INTERACT.md）：让位停一下才动、松手执行屏上的排法、
// 一拖就抖、停在文件夹上打开它并放进任意一格、拖出文件夹接着在主网格里拖、边上连续翻页、松手滑进落点、空白处拖着翻页、
// 翻页门槛 20%。最后两条在屏外窗口里进程内送真鼠标事件（不发系统事件、不动用户的鼠标），所以整套串行跑。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

@Suite(.serialized)
@MainActor
struct LaunchpadInteractTests {
  private func ref(_ name: String) -> LaunchpadAppRef {
    LaunchpadAppRef(bundleID: "com.example.\(name)", path: "/Applications/\(name).app")
  }

  private func app(_ ref: LaunchpadAppRef) -> LaunchpadProjectApp {
    let name = ref.bundleID ?? ref.path
    return LaunchpadProjectApp(
      id: ref.id, ref: ref,
      item: LauncherItem(
        kind: .app, target: ref.path, title: name, subtitle: "应用程序",
        names: [LauncherMatch.fold(name)], initials: [LauncherMatch.initials(name)]),
      url: URL(filePath: ref.path), isSystem: false, inUtilities: false, isAppStore: false,
      category: nil)
  }

  private func model(
    _ layout: LaunchpadLayout, timing: LaunchpadDragTiming = .macOS15
  ) -> LaunchpadModel {
    let model = LaunchpadModel(
      layout: layout, catalog: layout.apps.map { app($0) }, icons: LaunchpadIcons(), columns: 3,
      rows: 2, screenSize: CGSize(width: 900, height: 600), dragTiming: timing)
    model.gridFrames = Dictionary(
      uniqueKeysWithValues: (0..<max(layout.pageCount, 1)).map {
        ($0, CGRect(x: 0, y: 0, width: 900, height: model.metrics.gridHeight))
      })
    return model
  }

  private func center(_ index: Int, of model: LaunchpadModel) -> CGPoint {
    model.cellCenter(page: model.page, index: index)!
  }

  /// 某一格左半边（插到它前面）
  private func before(_ index: Int, of model: LaunchpadModel) -> CGPoint {
    let rect = LaunchpadModel.cellRect(
      index, in: model.gridFrames[model.page]!, metrics: model.metrics)
    return CGPoint(x: rect.minX + 6, y: rect.midY)
  }

  /// 按轮数等（不按墙钟猜），最多约 2 秒
  private func waitUntil(_ condition: () -> Bool) async {
    for _ in 0..<200 where !condition() {
      try? await Task.sleep(for: .milliseconds(10))
    }
  }

  private func apps(_ names: [String]) -> [LaunchpadTile] { names.map { .app(ref($0)) } }

  // MARK: 让位

  /// 指针到了别的图标边上，要停 0.15 s 别的图标才让位；没停够又挪回空位上就不动
  @Test func reflowWaitsForThePointerToRest() async {
    let model = model(LaunchpadLayout(pages: [apps(["a", "b", "c", "d"])]))
    model.beginDrag(tile: .app(ref("a")), appID: ref("a").id, folder: nil, at: center(0, of: model))
    model.updateDrag(location: before(2, of: model), pageWidth: 900)
    #expect(model.drag?.targetIndex == 0)
    await waitUntil { model.drag?.targetIndex == 1 }
    #expect(model.drag?.targetIndex == 1)
    // 又挪到 d 的左边、马上回到空位上：不让位
    model.updateDrag(location: before(3, of: model), pageWidth: 900)
    model.updateDrag(location: center(1, of: model), pageWidth: 900)
    try? await Task.sleep(for: .milliseconds(300))
    #expect(model.drag?.targetIndex == 1)
    model.cancelDrag()
  }

  /// 松手执行屏上正显示的排法：落点还没换上去（没停够）就松手 = 放回原处
  @Test func releaseCommitsWhatIsShown() {
    let layout = LaunchpadLayout(pages: [apps(["a", "b", "c", "d"])])
    let model = model(layout)
    model.beginDrag(tile: .app(ref("a")), appID: ref("a").id, folder: nil, at: center(0, of: model))
    model.updateDrag(location: before(3, of: model), pageWidth: 900)
    model.endDrag()
    #expect(model.layout == layout)
  }

  // MARK: 抖动、跟手、落位

  /// 一拖起来就进抖动，松手后接着抖；跟手那一份按下时指针在图标哪儿就一直在哪儿；松手后它滑进落点再消失
  @Test func dragJigglesKeepsGrabOffsetAndLands() async {
    let model = model(LaunchpadLayout(pages: [apps(["a", "b", "c"])]), timing: .immediate)
    let origin = center(0, of: model)
    let press = CGPoint(x: origin.x + 12, y: origin.y - 8)
    model.beginDrag(
      tile: .app(ref("a")), appID: ref("a").id, folder: nil, at: press, origin: origin)
    #expect(!model.jiggling)
    let point = CGPoint(x: press.x + 100, y: press.y + 40)
    model.updateDrag(location: point, pageWidth: 900)
    #expect(model.jiggling)
    let drag = try! #require(model.drag)
    #expect(model.ghostCenter(drag) == CGPoint(x: origin.x + 100, y: origin.y + 40))
    model.updateDrag(location: before(2, of: model), pageWidth: 900)
    model.endDrag()
    #expect(model.jiggling)
    #expect(model.layout.tiles.map(\.id) == apps(["b", "a", "c"]).map(\.id))
    #expect(model.landing?.tile.id == LaunchpadTile.app(ref("a")).id)
    await waitUntil { model.landing == nil }
    #expect(model.landing == nil)
  }

  // MARK: 边上翻页

  /// 停在右边 60 pt 里：停够翻一页，一直停着接着翻（不用挪一下）
  @Test func holdingAtTheEdgeKeepsTurning() async {
    var timing = LaunchpadDragTiming.immediate
    timing.edgeDwell = .milliseconds(20)
    timing.edgeRepeat = .milliseconds(40)
    let pages = (0..<4).map { page in apps(["p\(page)a", "p\(page)b"]) }
    let model = model(LaunchpadLayout(pages: pages), timing: timing)
    model.beginDrag(
      tile: .app(ref("p0a")), appID: ref("p0a").id, folder: nil, at: center(0, of: model))
    model.updateDrag(location: CGPoint(x: 900 - 40, y: 200), pageWidth: 900)
    await waitUntil { model.page >= 2 }
    #expect(model.page >= 2)
    model.cancelDrag()
  }

  // MARK: 文件夹

  /// 停在文件夹上：先出合成底板，再停一会儿文件夹打开；放进里面第一格前面
  @Test func hoveringAFolderOpensItAndDropsInside() async throws {
    var timing = LaunchpadDragTiming.immediate
    timing.combine = .milliseconds(20)
    timing.folderOpen = .milliseconds(30)
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y")]])
    let model = model(
      LaunchpadLayout(pages: [[.app(ref("a")), .folder(folder), .app(ref("b"))]]), timing: timing)
    model.beginDrag(tile: .app(ref("b")), appID: ref("b").id, folder: nil, at: center(2, of: model))
    model.updateDrag(location: center(1, of: model), pageWidth: 900)
    await waitUntil { model.openFolderID == folder.id }
    #expect(model.openFolderID == folder.id)
    #expect(model.drag?.isDragging == true)
    // 面板从这个文件夹方块长出来：方块在当前页上、和图标同一个中心、是图标的 0.8 倍
    let glyph = try #require(model.folderGlyphRect(folder.id))
    let tile = try #require(model.folderTileCenter(folder.id))
    #expect(abs(glyph.midX - tile.x) < 0.5 && abs(glyph.midY - tile.y) < 0.5)
    #expect(abs(glyph.width - model.metrics.icon * 0.8) < 0.5)
    // 进面板、到 x 的左半边
    let x = model.folderCellCenter(0)
    model.updateDrag(location: CGPoint(x: x.x - 10, y: x.y), pageWidth: 900)
    #expect(model.drag?.folderTarget == 0)
    #expect(model.folderPreview(page: 0).first == .some(nil))
    model.endDrag()
    #expect(model.openFolderID == folder.id)
    #expect(model.layout.tiles.count == 2)
    #expect(
      model.layout.tiles[1].folder?.apps.map(\.id) == [ref("b").id, ref("x").id, ref("y").id])
  }

  /// 从外面拖进一个满了一行（7 个）的文件夹：面板多画一行放空位，最后一个不会被挤得看不见
  @Test func draggingIntoAFullRowMakesRoom() {
    let inside = (0..<LaunchpadLayout.folderColumns).map { ref("f\($0)") }
    let folder = LaunchpadFolder(name: "X", pages: [inside])
    let model = model(
      LaunchpadLayout(pages: [[.folder(folder), .app(ref("b"))]]), timing: .immediate)
    #expect(model.layout.tiles[0].folder?.apps.count == 7)
    model.beginDrag(tile: .app(ref("b")), appID: ref("b").id, folder: nil, at: center(1, of: model))
    model.updateDrag(location: CGPoint(x: 10, y: 590), pageWidth: 900)
    model.openFolder(folder.id)
    #expect(model.folderRows == 2)
    model.cancelDrag()
    #expect(model.folderRows == 1)
  }

  /// 文件夹里拖到面板右边上停一下：翻到文件夹的下一页，松手放在那一页（同一个文件夹，跨页挪）
  @Test func draggingToTheFolderEdgeTurnsItsPage() async {
    var timing = LaunchpadDragTiming.immediate
    timing.edgeDwell = .milliseconds(20)
    timing.edgeRepeat = .milliseconds(40)
    let inside = (0...LaunchpadLayout.folderCapacity).map { ref("f\($0)") }
    let folder = LaunchpadFolder(name: "X", pages: LaunchpadLayout.paginateFolder(inside))
    let model = model(LaunchpadLayout(pages: [[.folder(folder)]]), timing: timing)
    model.openFolder(folder.id)
    #expect(model.folderPageCount == 2)
    let start = model.folderCellCenter(0)
    model.beginDrag(
      tile: .app(inside[0]), appID: inside[0].id, folder: folder.id, at: start, origin: start)
    let panel = model.folderPanelRect
    model.updateDrag(location: CGPoint(x: panel.maxX - 10, y: panel.midY), pageWidth: 900)
    await waitUntil { model.folderPage == 1 }
    #expect(model.folderPage == 1)
    // 最后一页了：一直停着也不会再往后翻
    try? await Task.sleep(for: .milliseconds(120))
    #expect(model.folderPage == 1)
    model.endDrag()
    let pages = model.layout.tiles[0].folder?.pages ?? []
    #expect(pages.count == 2)
    #expect(pages.last?.contains { $0.id == inside[0].id } == true)
    #expect(!(pages.first?.contains { $0.id == inside[0].id } ?? true))
  }

  /// 文件夹里挪：拖到别的图标右半边就插到它后面（同一个文件夹，不解散）
  @Test func reorderInsideAFolder() {
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y"), ref("z")]])
    let model = model(LaunchpadLayout(pages: [[.folder(folder)]]), timing: .immediate)
    model.openFolder(folder.id)
    let start = model.folderCellCenter(0)
    model.beginDrag(
      tile: .app(ref("x")), appID: ref("x").id, folder: folder.id, at: start, origin: start)
    let z = model.folderCellCenter(2)
    model.updateDrag(location: CGPoint(x: z.x + 10, y: z.y), pageWidth: 900)
    // 拿掉 x 之后 z 在第 1 格（画在第 2 格），右半边 = 插到它后面
    model.endDrag()
    #expect(
      model.layout.tiles[0].folder?.apps.map(\.id) == [ref("y").id, ref("z").id, ref("x").id])
  }

  /// 拖出文件夹面板 14 pt：文件夹马上关上，手里的接着在主网格里拖、松手放在指针那儿（这里放在 c 前面）
  @Test func draggingOutOfAFolderHandsOffToTheGrid() {
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y"), ref("z")]])
    let model = model(
      LaunchpadLayout(pages: [[.folder(folder), .app(ref("b")), .app(ref("c"))]]),
      timing: .immediate)
    model.openFolder(folder.id)
    let start = model.folderCellCenter(1)
    model.beginDrag(
      tile: .app(ref("y")), appID: ref("y").id, folder: folder.id, at: start, origin: start)
    let panel = model.folderPanelRect
    model.updateDrag(location: CGPoint(x: panel.midX, y: panel.minY - 30), pageWidth: 900)
    #expect(model.openFolderID == nil)
    #expect(model.drag?.isDragging == true)
    model.updateDrag(location: before(2, of: model), pageWidth: 900)
    model.endDrag()
    #expect(model.layout.tiles.count == 4)
    #expect(
      model.layout.tiles.compactMap { $0.app?.id } == [ref("b").id, ref("y").id, ref("c").id])
    #expect(model.layout.tiles[0].folder?.apps.map(\.id) == [ref("x").id, ref("z").id])
  }

  /// 从文件夹里拖出来、不松手停在别的图标上：直接合进那个文件夹 / 和那个 App 建新文件夹（对标 2026-12-28）；
  /// 停在自己原来的文件夹上松手 = 没动。「允许留空位」开着时走另一条路（不先拿出来放在文件夹后面），结果一样、不多出空格
  @Test(arguments: [false, true]) func draggingOutOfAFolderCanCombine(keepsGaps: Bool) throws {
    let source = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y")]])
    let other = LaunchpadFolder(name: "Y", pages: [[ref("p"), ref("q")]])
    let layout = LaunchpadLayout(pages: [[.folder(source), .folder(other), .app(ref("c"))]])
    /// 把 y 拖出来、停在原来第 index 个图标（别的让位之后画着的地方）上松手
    func drop(on index: Int) throws -> LaunchpadLayout {
      let target = layout.pages[0][index].id
      let model = model(layout)
      model.keepsGaps = keepsGaps
      model.openFolder(source.id)
      let start = model.folderCellCenter(1)
      model.beginDrag(
        tile: .app(ref("y")), appID: ref("y").id, folder: source.id, at: start, origin: start)
      let panel = model.folderPanelRect
      model.updateDrag(location: CGPoint(x: panel.midX, y: panel.minY - 30), pageWidth: 900)
      #expect(model.openFolderID == nil)
      let drawn = try #require(model.previewTiles(page: 0).firstIndex { $0?.id == target })
      model.updateDrag(location: center(drawn, of: model), pageWidth: 900)
      model.armCombineForTesting()
      #expect(model.drag?.combineTileID == target)
      model.endDrag()
      return model.layout
    }
    // 进别的文件夹：原来的只剩 x，解散
    let into = try drop(on: 1)
    #expect(into.tiles.map { $0.app?.id } == [ref("x").id, nil, ref("c").id])
    #expect(into.tiles[1].folder?.apps.map(\.id) == [ref("p").id, ref("q").id, ref("y").id])
    // 和顶层的 App 建新文件夹
    let made = try drop(on: 2)
    #expect(made.tiles.map { $0.app?.id } == [ref("x").id, nil, nil])
    #expect(made.tiles[2].folder?.apps.map(\.id) == [ref("c").id, ref("y").id])
    #expect(try drop(on: 0) == layout)
  }

  /// 放进文件夹的任意一格（纯函数）：顶层的、别的文件夹的（只剩一个就解散）、同一个文件夹里挪；满了顺到下一页
  @Test func placingIntoAFolder() {
    let one = LaunchpadFolder(name: "一", pages: [[ref("x"), ref("y")]])
    let two = LaunchpadFolder(name: "二", pages: [[ref("p"), ref("q")]])
    let layout = LaunchpadLayout(pages: [[.folder(one), .folder(two), .app(ref("a"))]])
    let top = layout.placing(ref("a").id, inFolder: one.id, page: 0, index: 1, capacity: 6)
    #expect(top.tiles.count == 2)
    #expect(top.tiles[0].folder?.apps.map(\.id) == [ref("x").id, ref("a").id, ref("y").id])
    // 从「二」拿走 p：二只剩 q，解散成顶层的 q
    let other = layout.placing(ref("p").id, inFolder: one.id, page: 0, index: 0, capacity: 6)
    #expect(other.tiles[0].folder?.apps.map(\.id) == [ref("p").id, ref("x").id, ref("y").id])
    #expect(other.tiles[1].app?.id == ref("q").id)
    let same = layout.placing(ref("x").id, inFolder: one.id, page: 0, index: 5, capacity: 6)
    #expect(same.tiles[0].folder?.apps.map(\.id) == [ref("y").id, ref("x").id])
    // 一页满了：挤出来的顺到下一页开头
    let full = (0..<LaunchpadLayout.folderCapacity).map { ref("f\($0)") }
    let pages = LaunchpadLayout.inserting(ref("new"), into: [full], page: 0, index: 0)
    #expect(pages.count == 2)
    #expect(pages[0].first?.id == ref("new").id)
    #expect(pages[1] == [full.last!])
  }

  // MARK: 翻页

  /// 空白处按住左右拖 = 跟手翻页；挪不到 5 pt 就松手 = 点了空白（收起）
  @Test func backgroundDragTurnsPagesAndTapCloses() {
    let model = model(LaunchpadLayout(pages: [apps(["a"]), apps(["b"]), apps(["c"])]))
    var closed = 0
    model.onClose = { closed += 1 }
    model.backgroundDragChanged(translation: CGSize(width: -100, height: 0), time: 1)
    model.backgroundDragChanged(translation: CGSize(width: -260, height: 0), time: 1.5)
    model.backgroundDragEnded(time: 2)
    #expect(model.page == 1)
    #expect(closed == 0)
    model.backgroundDragChanged(translation: CGSize(width: 3, height: 0), time: 3)
    model.backgroundDragEnded(time: 3.1)
    #expect(closed == 1)
  }

  /// 翻页门槛 20% 页宽（原来 1/3）：慢慢拖 22% 翻、16% 不翻
  @Test func pagerFlipsAtAFifthOfThePage() {
    var flip = LaunchpadPager()
    _ = flip.feed(delta: -100, time: 1, pageWidth: 900, canBack: true, canForward: true)
    _ = flip.feed(delta: -100, time: 2, pageWidth: 900, canBack: true, canForward: true)
    #expect(flip.finish(canBack: true, canForward: true, pageWidth: 900) == 1)
    var stay = LaunchpadPager()
    _ = stay.feed(delta: -70, time: 1, pageWidth: 900, canBack: true, canForward: true)
    _ = stay.feed(delta: -75, time: 2, pageWidth: 900, canBack: true, canForward: true)
    #expect(stay.finish(canBack: true, canForward: true, pageWidth: 900) == 0)
  }

  // MARK: 三指拖移（2026-12-11 用户反馈：三指滑会卡住、松手才按距离翻；起手在图标上会拿起图标）

  /// 三指拖移在图标上起手 = 翻页：不拿起图标、不进抖动，页跟手，松手按距离翻
  @Test func threeFingerDragOnAnIconTurnsThePage() {
    let model = model(LaunchpadLayout(pages: [apps(["a", "b"]), apps(["c"])]))
    model.fingersOnTrackpad = { 3 }
    var opened: [String] = []
    model.onOpenApp = { opened.append($0.id) }
    let start = center(0, of: model)
    let tile = model.layout.pages[0][0]
    model.beginDrag(tile: tile, appID: tile.app?.id, folder: nil, at: start)
    for step in 1...10 {
      model.updateDrag(
        location: CGPoint(x: start.x - CGFloat(step) * 25, y: start.y), pageWidth: 900)
    }
    #expect(model.drag == nil)
    #expect(!model.jiggling)
    #expect(model.pageOffset < -200)
    model.endDrag()
    #expect(model.page == 1)
    #expect(opened.isEmpty)
  }

  /// 抬手那一刻就翻（接着手指的速度），不等系统约半秒后才到的松开；那个松开只收尾，不当成点了空白（收起）。
  /// 三指拖移、单指轻点两下拖移都是
  @Test func liftingTheFingersTurnsWithTheFlick() {
    for fingers in [3, 1] {
      let model = model(LaunchpadLayout(pages: [apps(["a"]), apps(["b"])]))
      model.fingersOnTrackpad = { fingers }
      var closed = 0
      model.onClose = { closed += 1 }
      model.backgroundDragChanged(translation: CGSize(width: -10, height: 0), time: 1)
      model.backgroundDragChanged(translation: CGSize(width: -40, height: 0), time: 1.016)
      model.fingersLifted(time: 1.03)
      #expect(model.page == 1)
      model.backgroundDragEnded(time: 1.6)
      #expect(model.page == 1)
      #expect(closed == 0)
    }
    // 对照：鼠标拖（触控板上没手指），等松开才判，这么短的一甩速度早没了、距离又不够，弹回原页（三指拖移改之前就是这样）
    let late = self.model(LaunchpadLayout(pages: [apps(["a"]), apps(["b"])]))
    late.backgroundDragChanged(translation: CGSize(width: -10, height: 0), time: 1)
    late.backgroundDragChanged(translation: CGSize(width: -40, height: 0), time: 1.016)
    late.fingersLifted(time: 1.03)
    late.backgroundDragEnded(time: 1.6)
    #expect(late.page == 0)
  }

  /// 文件夹开着时三指拖移在图标上起手 = 翻文件夹的页（主网格不动），不拿起图标
  @Test func threeFingerDragInAFolderTurnsItsPage() {
    let refs = (0..<37).map { ref("f\($0)") }
    let folder = LaunchpadFolder(name: "多", pages: [Array(refs[0..<35]), Array(refs[35...])])
    let model = model(LaunchpadLayout(pages: [[.folder(folder)] + apps(["x"])]))
    model.fingersOnTrackpad = { 3 }
    model.openFolder(folder.id)
    let start = CGPoint(x: 450, y: 300)
    model.beginDrag(tile: .app(refs[0]), appID: refs[0].id, folder: folder.id, at: start)
    for step in 1...10 {
      model.updateDrag(
        location: CGPoint(x: start.x - CGFloat(step) * 30, y: start.y), pageWidth: 900)
    }
    #expect(model.drag == nil)
    #expect(model.folderPageOffset < -200)
    #expect(model.pageOffset == 0)
    model.endDrag()
    #expect(model.folderPage == 1)
    #expect(model.page == 0)
    #expect(model.openFolderID == folder.id)
  }

  /// 自由滚轮、别的平滑滚动工具在文件夹里滚（精确、没有阶段）：同主网格一格一页，不跟手、不卡在半页（对标排查 misc-A1）
  @Test func phaselessScrollInAFolderTurnsItsPage() {
    let refs = (0..<37).map { ref("f\($0)") }
    let folder = LaunchpadFolder(name: "多", pages: [Array(refs[0..<35]), Array(refs[35...])])
    let model = model(LaunchpadLayout(pages: [[.folder(folder)] + apps(["x"])]))
    model.openFolder(folder.id)
    for step in 0..<4 {
      model.scroll(
        deltaX: 0, deltaY: -20, precise: true, phase: [], momentum: [],
        time: 1 + Double(step) * 0.016)
      #expect(model.folderPageOffset == 0)
    }
    #expect(model.folderPage == 1 && model.page == 0)
    // 反着拨一格：翻回来
    model.scroll(deltaX: 0, deltaY: 20, precise: true, phase: [], momentum: [], time: 2)
    #expect(model.folderPage == 0 && model.openFolderID == folder.id)
  }

  /// 三根手指搭着、另一根按下去点图标（没挪）：照样打开；抖动时三指拖图标照旧是挪图标
  @Test func threeFingerClickOpensAndJiggleStillDragsIcons() {
    let model = model(LaunchpadLayout(pages: [apps(["a", "b"]), apps(["c"])]))
    model.fingersOnTrackpad = { 3 }
    var opened: [String] = []
    model.onOpenApp = { opened.append($0.id) }
    let start = center(0, of: model)
    let tile = model.layout.pages[0][0]
    model.beginDrag(tile: tile, appID: tile.app?.id, folder: nil, at: start)
    model.endDrag()
    #expect(opened == tile.app.map { [$0.id] })
    model.enterJiggle()
    model.beginDrag(tile: tile, appID: tile.app?.id, folder: nil, at: start)
    model.updateDrag(location: CGPoint(x: start.x + 30, y: start.y), pageWidth: 900)
    #expect(model.drag?.active == true)
    model.cancelDrag()
  }

  // MARK: 真界面（屏外窗口、进程内送事件）

  /// 拖动判定用的位置是按算式给的（主网格 `cellCenter` − `iconLift`、文件夹 `folderPanelRect` / `folderCellCenter`）：
  /// 和真画出来的图标对得上（主网格的图标是 NSImageView，按它量、不差 1 pt；文件夹里是 SwiftUI 画的，按像素看）
  @Test func computedGeometryMatchesTheDrawnIcons() async throws {
    let grid = model(LaunchpadLayout(pages: [apps(["a", "b", "c", "d"])]))
    let gridLive = InteractLive(grid)
    await gridLive.waitForGrid()
    try? await Task.sleep(for: .milliseconds(600))
    await gridLive.settle()
    let drawn = gridLive.iconCenters()
    #expect(drawn.count == 4)
    for (index, icon) in drawn.enumerated() {
      let expected = grid.cellCenter(page: 0, index: index)!
      #expect(abs(icon.x - expected.x) < 1, "\(index): \(icon) vs \(expected)")
      #expect(abs(icon.y - (expected.y - LaunchpadMetrics.iconLift)) < 1, "\(index)")
    }
    gridLive.close()
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y"), ref("z")]])
    let model = model(LaunchpadLayout(pages: [[.folder(folder)]]))
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    model.openFolder(folder.id)
    // 等文件夹长出来、启动台打开的那一下缩放都走完
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    // 文件夹里的图标是 SwiftUI 画的（面板压成一张图）：按像素看——算出来的图标中心上有图标，第 4 格（空的）中心是面板底色
    let bitmap = try #require(live.host.bitmapImageRepForCachingDisplay(in: live.host.bounds))
    live.host.cacheDisplay(in: live.host.bounds, to: bitmap)
    let scale = CGFloat(bitmap.pixelsWide) / live.size.width
    func pixel(_ point: CGPoint) -> NSColor {
      bitmap.colorAt(x: Int(point.x * scale), y: Int(point.y * scale))?.usingColorSpace(.sRGB)
        ?? .clear
    }
    func difference(_ a: NSColor, _ b: NSColor) -> CGFloat {
      abs(a.redComponent - b.redComponent) + abs(a.greenComponent - b.greenComponent)
        + abs(a.blueComponent - b.blueComponent)
    }
    let panel = model.folderPanelRect
    let floor = pixel(CGPoint(x: panel.minX + 8, y: panel.midY))
    for index in 0..<3 {
      let center = model.folderCellCenter(index)
      let icon = pixel(CGPoint(x: center.x, y: center.y - LaunchpadMetrics.iconLift))
      #expect(difference(icon, floor) > 0.15, "\(index): \(icon) vs \(floor)")
    }
    let empty = model.folderCellCenter(3)
    #expect(
      difference(pixel(CGPoint(x: empty.x, y: empty.y - LaunchpadMetrics.iconLift)), floor) < 0.06)
  }

  /// 让位时图标是**滑**过去的：中途有图标停在两格之间（原来格子按位置建，只是换了格子里画的图标，一步就到）
  @Test func reflowSlidesIconsBetweenCells() async throws {
    let model = model(
      LaunchpadLayout(pages: [apps(["a", "b", "c", "d", "e", "f"])]), timing: .immediate)
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    try? await Task.sleep(for: .milliseconds(600))
    let start = center(0, of: model)
    model.beginDrag(tile: .app(ref("a")), appID: ref("a").id, folder: nil, at: start, origin: start)
    // 主网格的图标是 NSImageView（图层抖动），好量位置
    model.updateDrag(location: before(4, of: model), pageWidth: 900)
    let cells = (0..<6).map { model.cellCenter(page: 0, index: $0)! }
    var between = false
    for _ in 0..<20 where !between {
      try? await Task.sleep(for: .milliseconds(15))
      live.host.layoutSubtreeIfNeeded()
      live.host.displayIfNeeded()
      // 跟手的那一份不算（它本来就在指针那儿）
      let ghost = model.drag.map { model.ghostCenter($0) } ?? .zero
      between = live.iconCenters().contains { icon in
        let isGhost =
          abs(icon.x - ghost.x) < 12 && abs(icon.y - (ghost.y - LaunchpadMetrics.iconLift)) < 12
        let atCell = cells.contains {
          abs($0.x - icon.x) < 2 && abs($0.y - LaunchpadMetrics.iconLift - icon.y) < 2
        }
        return !isGhost && !atCell
      }
    }
    #expect(between)
    model.cancelDrag()
  }

  /// 文件夹开着时后面那块缩到 0.97 只是画的时候缩：量到的网格框不变（拖动、落点、纸的起止都按它算）
  @Test func shrinkingTheGridBehindAFolderKeepsItsGeometry() async throws {
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y")]])
    let model = model(LaunchpadLayout(pages: [[.folder(folder), .app(ref("b"))]]))
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    let before = try #require(model.gridFrames[0])
    model.openFolder(folder.id)
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    let after = try #require(model.gridFrames[0])
    #expect(abs(after.minX - before.minX) < 0.5 && abs(after.minY - before.minY) < 0.5)
    #expect(abs(after.width - before.width) < 0.5 && abs(after.height - before.height) < 0.5)
  }

  /// 真鼠标：从文件夹里按住一个图标拖出面板 → 文件夹关上（挂在它上面的手势跟着被拆掉）→ 接着拖到主网格、松手照样收得到
  @Test func realDragOutOfAFolderStillDrops() async throws {
    let folder = LaunchpadFolder(name: "X", pages: [[ref("x"), ref("y"), ref("z")]])
    let model = model(
      LaunchpadLayout(pages: [[.folder(folder), .app(ref("b")), .app(ref("c"))]]),
      timing: .immediate)
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    model.openFolder(folder.id)
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    let start = model.folderCellCenter(1)
    let panel = model.folderPanelRect
    let outside = CGPoint(x: panel.midX, y: panel.maxY + 60)
    await live.send(.leftMouseDown, start)
    for step in 1...8 {
      let t = CGFloat(step) / 8
      await live.send(
        .leftMouseDragged,
        CGPoint(x: start.x + (outside.x - start.x) * t, y: start.y + (outside.y - start.y) * t))
    }
    #expect(model.openFolderID == nil)
    // 在外面停一会儿：文件夹那块界面收完、被拆掉（挂在它上面的手势跟着被取消），之后的挪动和松手只有最外层那份收得到
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    let target = before(2, of: model)
    await live.send(.leftMouseDragged, target)
    await live.send(.leftMouseUp, target)
    #expect(model.drag == nil)
    #expect(
      model.layout.tiles.compactMap { $0.app?.id } == [ref("b").id, ref("y").id, ref("c").id])
    #expect(model.layout.tiles[0].folder?.apps.map(\.id) == [ref("x").id, ref("z").id])
  }

  /// 真界面里三指拖移从图标上起手（进程内送事件，不发系统事件）：页面一路跟着走（图标真的画在挪过去的地方），松手翻到下一页
  @Test func threeFingerSwipeFromAnIconFollowsInTheRealView() async throws {
    let model = model(
      LaunchpadLayout(pages: [apps(["a", "b", "c", "d", "e", "f"]), apps(["g", "h"])]),
      timing: .patient)
    model.fingersOnTrackpad = { 3 }
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    // 等打开那一下缩放走完，量到的是摆好后的位置
    try? await Task.sleep(for: .milliseconds(700))
    await live.settle()
    let before = try #require(live.iconCenters().map(\.x).min())
    let cell = center(0, of: model)
    let start = CGPoint(x: cell.x, y: cell.y - LaunchpadMetrics.iconLift)
    await live.send(.leftMouseDown, start)
    for step in 1...8 {
      await live.send(.leftMouseDragged, CGPoint(x: start.x - CGFloat(step) * 25, y: start.y))
    }
    #expect(model.drag == nil)
    #expect(model.pageOffset == -200)
    let moved = try #require(live.iconCenters().map(\.x).min())
    #expect(abs(moved - (before - 200)) < 1)
    await live.send(.leftMouseUp, CGPoint(x: start.x - 200, y: start.y))
    #expect(model.page == 1)
  }

  /// 文件夹里三指翻页、抬手后（系统的松开还没到）按 Esc 关了文件夹：格子被拆掉、它自己的松开收不到，最外层那份收；
  /// 之后在主网格里点一个 App 照常打开（2026-12-11 评审：原来这一下会被吃掉）
  @Test func closingTheFolderMidSwipeDoesNotEatTheNextClick() async throws {
    let refs = (0..<37).map { ref("s\($0)") }
    let folder = LaunchpadFolder(name: "多", pages: [Array(refs[0..<35]), Array(refs[35...])])
    let extra = ref("x")
    let model = model(LaunchpadLayout(pages: [[.folder(folder), .app(extra)]]), timing: .patient)
    var opened: [String] = []
    model.onOpenApp = { opened.append($0.id) }
    let live = InteractLive(model)
    defer { live.close() }
    await live.waitForGrid()
    model.openFolder(folder.id)
    // 等文件夹从图标那儿长出来
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    model.fingersOnTrackpad = { 3 }
    let start = model.folderCellCenter(0)
    await live.send(.leftMouseDown, start)
    for step in 1...6 {
      await live.send(.leftMouseDragged, CGPoint(x: start.x - CGFloat(step) * 30, y: start.y))
    }
    #expect(model.isSwiping)
    model.fingersLifted()
    model.closeFolder()
    // 文件夹那块界面收完、被拆掉（格子上的手势跟着被取消），系统晚到的松开只有最外层那份收得到
    try? await Task.sleep(for: .milliseconds(600))
    await live.settle()
    await live.send(.leftMouseUp, CGPoint(x: start.x - 180, y: start.y))
    #expect(!model.isSwiping)
    // 主网格里点 x：照常打开
    model.fingersOnTrackpad = { 0 }
    for _ in 0..<20 { await live.settle() }
    let cell = center(1, of: model)
    let icon = CGPoint(x: cell.x, y: cell.y - LaunchpadMetrics.iconLift)
    await live.send(.leftMouseDown, icon)
    await live.send(.leftMouseUp, icon)
    for _ in 0..<100 where opened.isEmpty { await live.settle() }
    #expect(opened == [extra.id])
  }
}

/// 屏外窗口里的真启动台界面（同 LaunchpadRecheckTests 的 LiveLaunchpad：进程内 `window.sendEvent`，不当 key）
@MainActor
private struct InteractLive {
  let window: NSWindow
  let host: InteractHost
  let model: LaunchpadModel
  let size = NSSize(width: 900, height: 600)

  init(_ model: LaunchpadModel) {
    self.model = model
    host = InteractHost(
      rootView: AnyView(
        LaunchpadView(model: model).frame(width: size.width, height: size.height)))
    host.frame = NSRect(origin: .zero, size: size)
    window = NSWindow(
      contentRect: NSRect(origin: NSPoint(x: -20000, y: -20000), size: size),
      styleMask: [.borderless], backing: .buffered, defer: false)
    window.contentView = host
    window.orderFront(nil)
  }

  func close() { window.orderOut(nil) }

  /// 等界面画出来、自己喂的网格框被界面量到的换掉
  func waitForGrid() async {
    for _ in 0..<20 { await settle() }
  }

  func settle() async {
    for _ in 0..<3 {
      try? await Task.sleep(for: .milliseconds(15))
      host.layoutSubtreeIfNeeded()
      host.displayIfNeeded()
    }
  }

  /// 界面里每个 App 图标（NSImageView）中心在窗口里的位置（左上角为原点），按先行后列排
  func iconCenters() -> [CGPoint] {
    func images(in view: NSView) -> [NSImageView] {
      view.subviews.flatMap { ($0 as? NSImageView).map { [$0] } ?? images(in: $0) }
    }
    return images(in: host).map { image in
      let rect = image.convert(image.bounds, to: nil)
      return CGPoint(x: rect.midX, y: size.height - rect.midY)
    }
    .sorted { ($0.y, $0.x) < ($1.y, $1.x) }
  }

  func send(_ type: NSEvent.EventType, _ point: CGPoint) async {
    if let event = NSEvent.mouseEvent(
      with: type, location: NSPoint(x: point.x, y: size.height - point.y), modifierFlags: [],
      timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: window.windowNumber,
      context: nil, eventNumber: 0, clickCount: 1, pressure: type == .leftMouseUp ? 0 : 1)
    {
      window.sendEvent(event)
    }
    await settle()
  }
}

private final class InteractHost: NSHostingView<AnyView> {
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
