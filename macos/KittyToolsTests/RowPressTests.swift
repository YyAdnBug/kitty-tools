// 行的按下手势（Shell/RowPress.swift，issue #114）：点按和拖出去怎么分、启动器的文件行换掉按钮以后单击、⌘ 点按还和
// 原来一样（双击会真的打开文件，只核对松手时读得到连击数）。窗口都在屏幕外、不当 key，事件只投给自己的窗口；
// 拖动只数次数，不起真的拖放会话（真起的话会在用户的鼠标底下放下去）。读屏读成什么在这里测不了：
// 没有辅助功能的客户端在问时 SwiftUI 不建无障碍树，看 HANDTEST「启动器的文件拖出去」。

import AppKit
import SwiftUI
import Testing

@testable import KittyTools

struct RowPressTests {
  /// 屏幕外的一扇窗口，里面是要测的视图
  private func window(_ view: some View, size: NSSize) async throws -> NSWindow {
    let window = NSWindow(
      contentRect: NSRect(origin: CGPoint(x: -20_000, y: -20_000), size: size),
      styleMask: .borderless, backing: .buffered, defer: false)
    window.isReleasedWhenClosed = false
    let host = NSHostingView(rootView: view)
    host.frame = NSRect(origin: .zero, size: size)
    window.contentView = host
    window.orderBack(nil)
    try await Task.sleep(for: .milliseconds(200))
    return window
  }

  /// 按下 → 挪过这几点 → 松手（坐标从左上角量）。先变成 NSApp.currentEvent 再投给窗口：点按里看的是它的连击数和修饰键
  private func press(
    _ window: NSWindow, at start: CGPoint, moves: [CGSize] = [], clicks: Int = 1,
    flags: NSEvent.ModifierFlags = []
  ) async throws {
    let height = window.contentLayoutRect.height
    var steps: [(NSEvent.EventType, CGSize)] = [(.leftMouseDown, .zero)]
    steps += moves.map { (.leftMouseDragged, $0) }
    steps.append((.leftMouseUp, moves.last ?? .zero))
    for (type, offset) in steps {
      let event = try #require(
        NSEvent.mouseEvent(
          with: type,
          location: CGPoint(x: start.x + offset.width, y: height - start.y - offset.height),
          modifierFlags: flags, timestamp: ProcessInfo.processInfo.systemUptime,
          windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: clicks,
          pressure: type == .leftMouseUp ? 0 : 1))
      try makeCurrent(event) { $0.type == type && $0.windowNumber == window.windowNumber }
      window.sendEvent(event)
      try await Task.sleep(for: .milliseconds(30))
    }
  }

  @Test func tellsClicksFromDrags() async throws {
    var clicks = 0
    var drags = 0
    var lastCount = 0
    let window = try await window(
      Color.gray.frame(width: 200, height: 40).contentShape(.rect)
        .modifier(
          RowPress(bounds: CGSize(width: CGFloat.infinity, height: 40)) {
            drags += 1
          } click: {
            clicks += 1
            lastCount = Style.clickCount
          }), size: NSSize(width: 200, height: 40))
    defer { window.close() }
    let middle = CGPoint(x: 100, y: 20)
    try await press(window, at: middle)
    #expect(clicks == 1 && drags == 0 && lastCount == 1)
    // 手抖几点照样是点按
    try await press(window, at: middle, moves: [CGSize(width: 5, height: 0)])
    #expect(clicks == 2 && drags == 0)
    // 拖开 6 pt：只起一次，松手不算点按
    try await press(
      window, at: middle,
      moves: [
        CGSize(width: 4, height: 0), CGSize(width: 9, height: 0), CGSize(width: 40, height: 3),
      ])
    #expect(clicks == 2 && drags == 1)
    // 双击的第二下：松手时读得到连击数（启动器靠它打开、剪贴板靠它粘贴）
    try await press(window, at: middle, clicks: 2)
    #expect(clicks == 3 && lastCount == 2)
    // ⌃ 单击是右键菜单，不算点按；不到 6 pt 但出了这一行也不算
    try await press(window, at: middle, flags: .control)
    try await press(window, at: CGPoint(x: 100, y: 38), moves: [CGSize(width: 0, height: 5)])
    #expect(clicks == 3 && drags == 1)
  }

  /// 启动器的文件行：单击选中、⌘ 点按勾上、再单击取消勾选，和原来的按钮一样；App 行还是按钮，也照旧
  @Test func launcherRowsKeepClicks() async throws {
    let findMy = AppCatalog.item(path: "/System/Applications/FindMy.app")
    let model = LauncherModel(
      usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [findMy])
    model.query = "find my"
    let hits = ["my-a.md", "my-b.md", "my-c.md"].enumerated().map { index, name in
      FileSearch.Hit(
        path: "/tmp/kitty-114/\(name)", name: name, contentType: "public.plain-text",
        date: .now.addingTimeInterval(-Double(index + 1) * 86_400))
    }
    model.showFiles(hits, for: try #require(model.fileRequest))
    let size = NSSize(width: 720, height: LauncherPanelView.height(for: model))
    let window = try await window(LauncherPanelView(model: model), size: size)
    defer { window.close() }
    // 第 n 行的中间
    func row(_ index: Int) -> CGPoint {
      CGPoint(
        x: 300,
        y: LauncherPanelView.searchHeight + LauncherPanelView.inset + LauncherPanelView.rowHeight
          * (CGFloat(index) + 0.5))
    }
    try await press(window, at: row(2))
    #expect(model.selection == 2 && model.checked.isEmpty)
    try await press(window, at: row(0))
    #expect(model.selection == 0)
    try await press(window, at: row(1))
    try await press(window, at: row(3), flags: .command)
    #expect(model.checked == [model.results[1].id, model.results[3].id] && model.selection == 3)
    try await press(window, at: row(2))
    #expect(model.checked.isEmpty && model.selection == 2)
  }

  /// 路径模式的行：点文件夹行尾的箭头进去、点面包屑的一截回去、点眼睛收起隐藏的；点行的别处照旧是选中
  @Test func pathRowsHaveTheirOwnButtons() async throws {
    let root = FileManager.default.temporaryDirectory.appending(path: "kp-\(UUID().uuidString)")
    defer { try? FileManager.default.removeItem(at: root) }
    for folder in ["a/b", ".c"] {
      try FileManager.default.createDirectory(
        at: root.appending(path: folder), withIntermediateDirectories: true)
    }
    let model = LauncherModel(usage: try LauncherUsage(db: Database(path: ":memory:")), apps: [])
    var showsHidden = false
    model.showsPathHidden = (get: { showsHidden }, set: { showsHidden = $0 })
    model.query = root.path
    await model.pathLookup()
    let window = try await window(
      LauncherPanelView(model: model), size: NSSize(width: 720, height: 420))
    defer { window.close() }
    let top = LauncherPanelView.searchHeight + LauncherPanelView.inset
    let header = top + LauncherPanelView.rowHeight / 2
    let first = header + LauncherPanelView.rowHeight + LauncherPanelView.dividerHeight
    let trailing: CGFloat = 720 - 6 - 10 - 8
    #expect(model.results.map(\.title) == [root.lastPathComponent, "a"])

    try await press(window, at: CGPoint(x: 300, y: first))
    #expect(model.selection == 1 && model.query == root.path)
    try await press(window, at: CGPoint(x: trailing, y: header))
    #expect(showsHidden && Set(model.results.dropFirst().map(\.title)) == ["a", ".c"])
    try await press(window, at: CGPoint(x: trailing, y: header))
    #expect(!showsHidden && model.results.count == 2)
    try await press(window, at: CGPoint(x: trailing, y: first))
    await model.pathLookup()
    #expect(model.query == root.path + "/a/")
    #expect(model.results.map(\.title) == ["a", "b"])
    // 双击箭头：第二下（连击数是 2）落在新换上的那一行上，只选中、不打开
    let second = try #require(
      NSEvent.mouseEvent(
        with: .leftMouseUp, location: .zero, modifierFlags: [], timestamp: 0,
        windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 2, pressure: 0)
    )
    try makeCurrent(second) { $0.type == .leftMouseUp && $0.clickCount == 2 }
    #expect(model.selection == 0)
    model.click(model.results[1])
    #expect(model.selection == 1 && model.query == root.path + "/a/")
    // 第一截：放得下时是根目录，放不下时是「…」（省掉的最后一级），都是往上走。刚进来时这一行正换成新的：全量并行跑、机器忙时
    // 按下和松手之间按钮被换掉，这一下就不算，再点一次（最多 5 下）
    var tries = 0
    while model.query == root.path + "/a/", tries < 5 {
      tries += 1
      try await press(window, at: CGPoint(x: 6 + 10 + 24 + 10 + 6, y: header))
    }
    print("path-crumb 点了 \(tries) 下")
    #expect(model.query != root.path + "/a/" && (root.path + "/a/").hasPrefix(model.query))
  }
}
