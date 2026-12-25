// 程序坞预览（第九族）的纯函数：两张窗口表怎么并、编号怎么配、坐标换算、缩略图尺寸、全透明判断、缩略图缓存（新鲜的不再截）、
// 「当 key」事件的字节；关掉功能时面板放掉（只建不显示）；停多久再弹出（2026-11-06）的档位和设置页的写法；
// 点图标收起前台 App（issue #75）哪一下收、哪一下还原、哪一下照系统原样；
// 程序坞右边最小化的那一格配哪扇窗口、认不认同一格（2026-12-09）；面板装不下内容时贴哪边（2026-12-10，屏外画一张）。

import AppKit
import ApplicationServices
import SwiftUI
import Testing

@testable import KittyTools

@MainActor
struct DockPreviewTests {
  private typealias AXEntry = DockWindows.AXEntry
  private typealias ServerEntry = DockWindows.ServerEntry

  private func ax(
    _ id: CGWindowID?, _ title: String = "窗口", subrole: String = kAXStandardWindowSubrole,
    minimized: Bool = false, frame: CGRect = CGRect(x: 0, y: 0, width: 800, height: 600)
  ) -> AXEntry {
    AXEntry(id: id, title: title, subrole: subrole, minimized: minimized, frame: frame)
  }

  private func server(
    _ id: CGWindowID, _ title: String = "窗口", layer: Int = 0, alpha: Double = 1,
    frame: CGRect = CGRect(x: 0, y: 0, width: 800, height: 600),
    place: WindowServer.Place? = .other, pid: pid_t = 0, onScreen: Bool = false
  ) -> ServerEntry {
    ServerEntry(
      id: id, title: title, layer: layer, alpha: alpha, frame: frame, place: place, pid: pid,
      onScreen: onScreen)
  }

  @Test func mergeKeepsNormalWindowsInOpeningOrderMinimizedLast() {
    let windows = DockWindows.merge(
      ax: [
        ax(30, "三", minimized: true),
        ax(20, "二"),
        ax(10, "一"),
        ax(40, "面板", subrole: kAXFloatingWindowSubrole),
        ax(50, "太小", frame: CGRect(x: 0, y: 0, width: 300, height: 90)),
        ax(nil, "没编号"),
        ax(60, "对话框", subrole: kAXDialogSubrole),
      ],
      server: [], appHidden: false)
    #expect(windows.map(\.id) == [10, 20, 60, 30])
    #expect(windows.map(\.state) == [.shown, .shown, .shown, .minimized])
    #expect(windows.first?.size == CGSize(width: 800, height: 600))
  }

  @Test func mergeMarksHiddenAppButKeepsMinimized() {
    let windows = DockWindows.merge(
      ax: [ax(1), ax(2, minimized: true)], server: [], appHidden: true)
    #expect(windows.map(\.state) == [.hidden, .minimized])
  }

  /// 微信 ⌘H 之后（2026-12-25 本机 27.3 量的）：辅助功能一扇都不报，主窗口在全表里、算当前桌面、不在屏上，另有一扇同名的小窗口。
  /// 列主窗口那一扇（对标排查 dock-A2）；App 没隐藏、辅助功能报了窗口、关掉留着的（哪个桌面都不在）都不从全表里补
  @Test func mergeFindsWindowsOfHiddenAppsThatReportNone() {
    func left(_ id: CGWindowID, _ width: CGFloat, _ height: CGFloat, title: String = "微信")
      -> DockWindows.ServerEntry
    {
      .init(
        id: id, title: title, layer: 0, alpha: 1,
        frame: CGRect(x: 0, y: 0, width: width, height: height), place: .current)
    }
    var closed = left(9, 700, 500, title: "聊天")
    closed.place = .nowhere
    let server = [
      left(20466, 280, 380), left(20470, 1710, 38, title: ""), left(20488, 876, 640), closed,
    ]
    let windows = DockWindows.merge(ax: [], server: server, appHidden: true)
    #expect(windows.map(\.id) == [20488] && windows.map(\.state) == [.hidden])
    #expect(windows.first?.size == CGSize(width: 876, height: 640))
    #expect(DockWindows.merge(ax: [], server: server, appHidden: false).isEmpty)
    #expect(DockWindows.merge(ax: [ax(1)], server: server, appHidden: true).map(\.id) == [1])
    // 没标题的大窗口（本机好几个 App 常年留着、也算当前桌面）不要；没有屏幕录制授权时标题都是空的，只留最大那扇
    let ghosts = [left(5, 900, 700, title: ""), left(6, 1278, 178, title: "")]
    #expect(DockWindows.merge(ax: [], server: ghosts, appHidden: true).isEmpty)
    #expect(
      DockWindows.merge(ax: [], server: ghosts, appHidden: true, readsTitles: false).map(\.id)
        == [5])
    // 主窗口在别的桌面：只列它
    var away = left(7, 1200, 800, title: "文稿")
    away.place = .other
    #expect(
      DockWindows.merge(ax: [], server: ghosts + [away], appHidden: true).map(\.id) == [7])
  }

  @Test func mergeAddsOnlyWindowsOnOtherDesktops() {
    let windows = DockWindows.merge(
      ax: [ax(5)],
      server: [
        server(5),  // 辅助功能里已经有了
        server(7, "别的桌面"),
        server(8, "关了还留着", place: .nowhere),
        server(9, "当前桌面上的小东西", place: .current),
        server(11, "菜单", layer: 101),
        server(12, "透明", alpha: 0),
        server(13, "太小", frame: CGRect(x: 0, y: 0, width: 50, height: 50)),
        server(14, "不知道在哪", place: nil),
        server(3, "更早打开的"),
      ],
      appHidden: false)
    #expect(windows.map(\.id) == [3, 5, 7])
    #expect(windows.map(\.state) == [.elsewhere, .shown, .elsewhere])
    #expect(windows.last?.title == "别的桌面")
  }

  @Test func resolveIDsMatchesByTitleAndFrameOnlyWhenUnique() {
    let frame = CGRect(x: 10, y: 20, width: 800, height: 600)
    let other = CGRect(x: 300, y: 20, width: 800, height: 600)
    let ids = DockWindows.resolveIDs(
      [
        ax(99, "有编号", frame: frame),
        ax(nil, "文稿", frame: frame),
        ax(nil, "同名同位置", frame: other),
        ax(nil, "配不上", frame: frame),
        ax(nil, "被认走了", frame: frame),
      ],
      server: [
        server(1, "文稿", frame: frame.offsetBy(dx: 0.4, dy: 0)),
        server(2, "同名同位置", frame: other),
        server(3, "同名同位置", frame: other),
        server(4, "配不上", frame: frame.offsetBy(dx: 5, dy: 0)),
        server(99, "被认走了", frame: frame),
        server(6, "文稿", layer: 3, frame: frame),
      ])
    #expect(ids == [99, 1, nil, nil, nil])
  }

  /// 程序坞右边最小化的那一格（2026-12-09）：按全表里的名字配，只认不在屏上、在当前桌面（或不知道在哪）、普通层级、不太小的
  @Test func minimizedCellMatchesByServerName() {
    let candidates = DockWindows.minimizedCandidates(
      "New Tab",
      in: [
        server(1, "New Tab", place: .current, pid: 10),
        server(2, "New Tab", place: .current, pid: 11, onScreen: true),  // 正显示着
        server(3, "New Tab", place: .other, pid: 12),  // 别的桌面上
        server(4, "New Tab", place: .nowhere, pid: 13),  // 关了还留着
        server(5, "New Tab", layer: 3, place: .current, pid: 14),
        server(6, "New Tab", frame: CGRect(x: 0, y: 0, width: 300, height: 60), place: .current),
        server(7, "New Tab - Google Chrome", place: .current, pid: 15),
        server(8, "New Tab", place: nil, pid: 16),  // 查桌面的接口不在
      ])
    #expect(candidates.map(\.id) == [1, 8])
    #expect(candidates.map(\.pid) == [10, 16])
    // 没有屏幕录制授权时全表里的名字都是空的：空标题什么都不配
    #expect(DockWindows.minimizedCandidates("", in: [server(1, "", place: .current)]).isEmpty)
  }

  /// 同名的几扇里挑辅助功能列出来真是最小化的那一扇（微信：同名还有一扇没上屏、辅助功能里没有的小窗口，2026-12-09）
  @Test func minimizedWindowPicksTheOneReallyMinimized() {
    var asked: [pid_t] = []
    func pick(_ candidates: [ServerEntry], _ minimized: [pid_t: Set<CGWindowID>]) -> CGWindowID? {
      DockWindows.minimizedWindow(among: candidates) { pid in
        asked.append(pid)
        return minimized[pid] ?? []
      }?.id
    }
    // 只有一扇：不列（调用方列那个 App 时核对）
    #expect(pick([server(1, pid: 10)], [:]) == 1)
    #expect(asked.isEmpty)
    // 微信：主窗口最小化了，同名的小窗口辅助功能里没有
    #expect(pick([server(77526, pid: 10), server(77512, pid: 10)], [10: [77526]]) == 77526)
    #expect(asked == [10])  // 同一个 App 只列一次
    // 两个 App 各有一扇同名的，只有一扇真最小化
    #expect(pick([server(1, pid: 10), server(2, pid: 11)], [11: [2]]) == 2)
    // 两扇都真最小化（同一个 App 最小化了两扇同名的）：分不清，不弹
    #expect(pick([server(1, pid: 10), server(2, pid: 10)], [10: [1, 2]]) == nil)
    #expect(pick([], [:]) == nil)
  }

  /// 认「是不是同一格」：App 图标按它指向的 App，最小化的那一格按标题，位置不算
  @Test func dockItemIdentity() {
    let url = URL(fileURLWithPath: "/Applications/Safari.app")
    let app = DockWatcher.Item(title: "Safari", bundleURL: url, frame: .zero, element: nil)
    let moved = DockWatcher.Item(
      title: "Safari", bundleURL: url, frame: CGRect(x: 5, y: 0, width: 60, height: 70),
      element: nil)
    let cell = DockWatcher.Item(
      title: "Safari", bundleURL: nil, frame: .zero, element: nil, minimizedWindow: true)
    #expect(app.identity == moved.identity)
    #expect(app.identity != cell.identity)
    #expect(app != cell)
    #expect(DockWatcher.Item(title: "", bundleURL: nil, frame: .zero, element: nil).identity == nil)
  }

  @Test func axFrameFlipsToAppKitCoordinates() {
    let frame = DockWatcher.appKitFrame(
      origin: CGPoint(x: 100, y: 1050), size: CGSize(width: 60, height: 70), primaryHeight: 1117)
    #expect(frame == CGRect(x: 100, y: -3, width: 60, height: 70))
  }

  @Test func fittedNeverUpscalesAndKeepsRatio() {
    let box = CGSize(width: 520, height: 280)
    #expect(
      WindowShots.fitted(CGSize(width: 1710, height: 991), in: box)
        == CGSize(width: 483, height: 280))
    #expect(
      WindowShots.fitted(CGSize(width: 3000, height: 400), in: box)
        == CGSize(width: 520, height: 69))
    #expect(
      WindowShots.fitted(CGSize(width: 200, height: 100), in: box)
        == CGSize(width: 200, height: 100))
    #expect(
      WindowShots.fitted(CGSize(width: 100_000, height: 1), in: box)
        == CGSize(width: 520, height: 1))
    #expect(WindowShots.fitted(.zero, in: box) == .zero)
  }

  @Test func scaledShrinksAndBlankDetectsTransparency() throws {
    func image(width: Int, height: Int, opaque: Bool) throws -> CGImage {
      let context = try #require(
        CGContext(
          data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
          space: CGColorSpaceCreateDeviceRGB(),
          bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
      if opaque {
        context.setFillColor(CGColor(red: 0.2, green: 0.4, blue: 0.6, alpha: 1))
        context.fill(CGRect(x: 0, y: 0, width: width, height: height))
      }
      return try #require(context.makeImage())
    }
    let big = try image(width: 1600, height: 1000, opaque: true)
    let small = try #require(WindowShots.scaled(big, toFit: CGSize(width: 520, height: 280)))
    #expect(small.width == 448 && small.height == 280)
    #expect(!WindowShots.isBlank(small))
    #expect(WindowShots.isBlank(try image(width: 300, height: 200, opaque: false)))
    let gray = try #require(
      CGContext(
        data: nil, width: 1200, height: 800, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceGray(), bitmapInfo: CGImageAlphaInfo.none.rawValue
      )?.makeImage())
    let shrunk = try #require(
      WindowShots.scaled(gray, toFit: CGSize(width: 520, height: 280)), "灰度图也缩得了（换成 sRGB 画）")
    #expect(shrunk.width == 420 && shrunk.height == 280)
    let tiny = try image(width: 100, height: 50, opaque: true)
    #expect(WindowShots.scaled(tiny, toFit: CGSize(width: 520, height: 280)) === tiny)
  }

  @Test func cacheKeepsTheNewestTwenty() throws {
    let context = try #require(
      CGContext(
        data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
    let image = try #require(context.makeImage())
    let shots = WindowShots()
    func window(_ id: CGWindowID) -> DockWindow {
      DockWindow(id: id, title: "文稿", state: .shown, size: CGSize(width: 800, height: 600))
    }
    let box = CGSize(width: 520, height: 280)
    for id in CGWindowID(1)...25 { shots.remember(image, for: window(id), box: box) }
    shots.remember(image, for: window(10), box: box)  // 已经在里面的换图不挪位置、不多占
    #expect((1...5).allSatisfy { shots.cached(CGWindowID($0)) == nil })
    #expect((6...25).allSatisfy { shots.cached(CGWindowID($0)) != nil })
    shots.clear()
    #expect(shots.cached(25) == nil)
  }

  /// 来回划过同一个 App（第三轮体检 P5）：2 秒内截过、标题大小没变、框不比上次大的直接用，不再截
  @Test func freshShotIsReusedForAFewSeconds() throws {
    let context = try #require(
      CGContext(
        data: nil, width: 1, height: 1, bitsPerComponent: 8, bytesPerRow: 0,
        space: CGColorSpaceCreateDeviceRGB(),
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
    let image = try #require(context.makeImage())
    let shots = WindowShots()
    let window = DockWindow(
      id: 7, title: "文稿", state: .shown, size: CGSize(width: 800, height: 600))
    let box = CGSize(width: 520, height: 280)
    shots.remember(image, for: window, box: box, at: 100)
    #expect(shots.fresh(window, maxPixels: box, now: 101.9) === image)
    #expect(shots.fresh(window, maxPixels: CGSize(width: 260, height: 140), now: 101) === image)
    #expect(
      shots.fresh(window, maxPixels: CGSize(width: 1040, height: 280), now: 101) == nil, "框变大了")
    #expect(shots.fresh(window, maxPixels: box, now: 100 + WindowShots.freshness) == nil, "过时了")
    let renamed = DockWindow(id: 7, title: "文稿 2", state: .shown, size: window.size)
    let resized = DockWindow(
      id: 7, title: "文稿", state: .shown, size: CGSize(width: 900, height: 600))
    #expect(shots.fresh(renamed, maxPixels: box, now: 101) == nil)
    #expect(shots.fresh(resized, maxPixels: box, now: 101) == nil)
    #expect(shots.cached(7) === image, "不新鲜的照样先顶上")
  }

  /// 关掉程序坞预览（R10）：弹过的面板跟着放掉，不留到退出
  @Test func showDelayFollowsTheSetting() {
    // 默认 0.4 秒；四档照用；没存过（integer 读出 0）、认不出的值都按 0.4 秒
    #expect(Prefs.defaults[Prefs.dockPreviewDelay] as? Int == 400)
    #expect(DockPreview.showDelay(200) == .milliseconds(200))
    #expect(DockPreview.showDelay(1000) == .milliseconds(1000))
    #expect(DockPreview.showDelay(0) == .milliseconds(400))
    #expect(DockPreview.showDelay(5000) == .milliseconds(400))
    #expect(
      Prefs.dockPreviewDelayChoices.map(DockPreviewTab.title) == ["0.2 秒", "0.4 秒", "0.7 秒", "1 秒"])
  }

  @Test func switcherPanelSitsCenteredAboveTheSwitcher() {
    // ⌘Tab 切换器那一排在屏幕中间（拍板 C5）：面板对着它居中，底边在它上面 12 点；默认开
    let list = CGRect(x: 500, y: 400, width: 600, height: 120)
    let screen = CGRect(x: 0, y: 0, width: 1600, height: 1000)
    let anchor = DockPreviewLayout.switcherAnchor(list)
    let panel = CGSize(width: 300, height: 200)
    let origin = DockPreviewLayout.origin(
      panel: panel, item: anchor, edge: .bottom, screen: screen, visible: screen)
    #expect(origin.y == list.maxY + DockPreviewLayout.switcherGap)
    #expect(origin.x + panel.width / 2 == list.midX)
    // 能用的高是切换器上面到屏幕顶（留边）
    let room = DockPreviewLayout.room(item: anchor, edge: .bottom, screen: screen, visible: screen)
    #expect(
      room.across
        == screen.maxY - DockPreviewLayout.screenInset - list.maxY - DockPreviewLayout.switcherGap)
    #expect(Prefs.defaults[Prefs.dockPreviewCmdTab] as? Bool == true)
  }

  @Test func switcherTitleMatchesBundleNames() {
    // macOS 27 上 ⌘Tab 切换器的项没有 AXURL、只有标题（2026-11-06 探针：「DingTalk」「WeChat」，界面上叫钉钉、微信）：
    // 显示名、CFBundleDisplayName、CFBundleName、.app 文件名都拿来配，空的不算
    let names = DockPreview.names(
      localizedName: "钉钉", info: ["CFBundleName": "DingTalk", "CFBundleDisplayName": ""],
      url: URL(fileURLWithPath: "/Applications/DingTalk.app"))
    #expect(names == ["钉钉", "DingTalk", "DingTalk"])
    #expect(names.contains("DingTalk") && !names.contains(""))
    #expect(
      DockPreview.names(
        localizedName: nil, info: nil, url: URL(fileURLWithPath: "/A/WPS Office.app"))
        == ["WPS Office"])
  }

  @Test func stopReleasesThePanel() {
    let preview = DockPreview()
    weak var panel: NSPanel?
    autoreleasepool { panel = preview.makePanel() }
    #expect(panel != nil)
    autoreleasepool { preview.stop() }
    #expect(panel == nil)
  }

  @Test func keyWindowEventLayout() {
    let event = WindowServer.keyWindowEvent(0x0102_0304, down: true, holding: false)
    #expect(event.count == 0x100, "缓冲区比记录多出一截、全清零：系统编码时会读过记录末尾")
    #expect(event[0x04] == 0xf8)
    #expect(event[0x08] == 0x01)
    for offset in [0x10, 0x18, 0x20, 0x28] {
      let value = event[offset..<offset + 8].withUnsafeBytes { $0.loadUnaligned(as: Double.self) }
      #expect(value == 300_000, "两处坐标都在窗口右下方很远：不填 NaN，不贴着窗口边，也不留 (0, 0)")
    }
    #expect(event[0x3a] == 0x10)
    #expect(Array(event[0x3c..<0x40]) == [0x04, 0x03, 0x02, 0x01])
    let set: Set<Int> = Set([0x04, 0x08, 0x3a]).union(0x10..<0x30).union(0x3c..<0x40)
    #expect(event.indices.filter { !set.contains($0) }.allSatisfy { event[$0] == 0 })
    // 松开那条只差类型；左键正按着时写明还按着
    var up = event
    up[0x08] = 0x02
    #expect(WindowServer.keyWindowEvent(0x0102_0304, down: false, holding: false) == up)
    up[0xc4] = 1
    #expect(WindowServer.keyWindowEvent(0x0102_0304, down: false, holding: true) == up)
  }

  @Test func placeFromSpaceCounts() {
    #expect(WindowServer.place(current: 1, all: 1) == .current)
    #expect(WindowServer.place(current: 0, all: 1) == .other)
    #expect(WindowServer.place(current: 0, all: 0) == .nowhere)
  }

  @Test func mergeDropsDuplicateIDsAndSheetsOnOtherDesktops() {
    let document = CGRect(x: 100, y: 100, width: 900, height: 700)
    let windows = DockWindows.merge(
      ax: [ax(4, "一"), ax(4, "同号的另一扇")],
      server: [
        server(20, "文稿", frame: document),
        server(21, "", frame: CGRect(x: 300, y: 130, width: 500, height: 300)),  // 贴在文稿上的表单
        server(22, "小窗口", frame: CGRect(x: 300, y: 130, width: 500, height: 300)),
        server(23, "", frame: CGRect(x: 2000, y: 100, width: 400, height: 300)),  // 没标题、不套在谁里面
      ],
      appHidden: false)
    #expect(windows.map(\.id) == [4, 20, 22, 23])
    #expect(windows.first?.title == "一")
  }

  /// 对标排查 dock-A5–A7：子角色不认识但真是窗口的列；全透明的、浮在最上层又不是主窗口的不列；没标题的用全表里的名字
  @Test func mergeJudgesOddTransparentAndRaisedWindows() {
    var steam = ax(1, "Steam", subrole: "AXUnknown")
    steam.isOddWindow = true
    var untitled = ax(2, "", subrole: "AXUnknown")
    untitled.isOddWindow = true
    let menu = ax(3, "菜单", subrole: "AXUnknown")  // 角色不是窗口
    var oddRaised = ax(4, "浮着的", subrole: "AXUnknown")
    oddRaised.isOddWindow = true
    var pinnedMain = ax(7, "置顶的主窗口")
    pinnedMain.isMainOrFullScreen = true
    let windows = DockWindows.merge(
      ax: [
        steam, untitled, menu, oddRaised, ax(5, "看不见的"), ax(6, "小条"), pinnedMain, ax(8, ""),
        ax(9, "全表里没有"),
      ],
      server: [
        server(1, place: .current), server(2, "", place: .current), server(3, place: .current),
        server(4, layer: 3, place: .current), server(5, alpha: 0, place: .current),
        server(6, layer: 25, place: .current), server(7, layer: 3, place: .current),
        server(8, "全表里的名字", place: .current),
      ],
      appHidden: false)
    #expect(windows.map(\.id) == [1, 7, 8, 9])
    #expect(windows.map(\.title) == ["Steam", "置顶的主窗口", "全表里的名字", "全表里没有"])
  }

  @Test func mergeDropsFlatStripsAttachedToATallerWindowElsewhere() {
    // 2026-11-06 用户报：别的桌面上全屏的 Chrome，主窗口 1760 × 868，另有两扇没标题的扁条伸出它的上沿、只部分重叠
    let main = CGRect(x: 0, y: 0, width: 1760, height: 868)
    let windows = DockWindows.merge(
      ax: [],
      server: [
        server(30, "LINUX DO - Google Chrome", frame: main),
        server(31, "", frame: CGRect(x: 126, y: 790, width: 1508, height: 178)),
        server(32, "", frame: CGRect(x: 0, y: 800, width: 1760, height: 166)),
        // 贴着主窗口下沿的扁条（贴边也算搭上）
        server(33, "", frame: CGRect(x: 0, y: -150, width: 1760, height: 150)),
        // 有标题的扁窗口、离得远的扁条、不扁的没标题窗口：照列
        server(34, "下载", frame: CGRect(x: 0, y: 800, width: 1600, height: 160)),
        server(35, "", frame: CGRect(x: 3000, y: 0, width: 1600, height: 160)),
        server(36, "", frame: CGRect(x: 1500, y: 600, width: 500, height: 400)),
      ],
      appHidden: false)
    #expect(windows.map(\.id) == [30, 34, 35, 36])
  }

  // MARK: 面板的排法（DockPreviewLayout）

  private let page = CGSize(width: 1600, height: 1000)

  @Test func thumbKeepsRatioWithinWidthBounds() {
    #expect(DockPreviewLayout.thumb(for: page, height: 140) == CGSize(width: 224, height: 140))
    #expect(
      DockPreviewLayout.thumb(for: CGSize(width: 3000, height: 600), height: 140).width == 260,
      "很宽的窗口夹到 260")
    #expect(
      DockPreviewLayout.thumb(for: CGSize(width: 300, height: 1200), height: 140).width == 80,
      "很瘦的夹到 80")
    #expect(
      DockPreviewLayout.thumb(for: CGSize(width: 3000, height: 600), height: 90).width == 167,
      "缩小时上下限跟着等比缩")
  }

  @Test func planFitsInOneRowAtFullSize() {
    let plan = DockPreviewLayout.plan(
      [page, CGSize(width: 800, height: 800)], edge: .bottom, along: 1500, across: 800)
    #expect(plan.thumbs == [CGSize(width: 224, height: 140), CGSize(width: 140, height: 140)])
    #expect(plan.lines == [0..<2])
    // 两张卡：(224 + 12) + (140 + 12) + 间距 4；高 140 + 4 + 15 + 12；再加面板四周 10、顶上一行 26
    #expect(plan.content == CGSize(width: 392, height: 171))
    #expect(plan.panel == CGSize(width: 412, height: 217))
    let compact = DockPreviewLayout.plan(
      [page], edge: .bottom, along: 1500, across: 800, compact: true)
    #expect(compact.thumbs == [DockPreviewLayout.compactThumb], "没有屏幕录制授权：图标位，不按窗口比例")
    #expect(
      compact.panel == CGSize(width: 172, height: 107 + 26 + 20 + DockPreviewLayout.noteHeight))
  }

  @Test func planShrinksBeforeWrapping() {
    // 一排 6 张放进 1200：缩到高 113（宽 181）正好放下（1198），再高一点就放不下
    let plan = DockPreviewLayout.plan(
      Array(repeating: page, count: 6), edge: .bottom, along: 1200, across: 800)
    #expect(plan.thumbs[0] == CGSize(width: 181, height: 113))
    #expect(plan.lines == [0..<6])
    #expect(plan.panel.width == 1198)
  }

  @Test func planWrapsIntoLinesAndDropsWhatDoesNotFit() {
    // 缩到下限 90 还放不下：每排 7 张（156 × 7 + 4 × 6 = 1116 ≤ 1180），20 张排 3 排
    let many = Array(repeating: page, count: 20)
    let plan = DockPreviewLayout.plan(many, edge: .bottom, along: 1200, across: 900)
    #expect(plan.thumbs.count == 20 && plan.thumbs[0] == CGSize(width: 144, height: 90))
    #expect(plan.lines == [0..<7, 7..<14, 14..<20])
    #expect(plan.content == CGSize(width: 1116, height: 121 * 3 + 8))
    #expect(plan.panel == CGSize(width: 1136, height: 371 + 26 + 20))
    // 往屏幕里只放得下两排：第三排那 6 扇不列
    let short = DockPreviewLayout.plan(many, edge: .bottom, along: 1200, across: 300)
    #expect(short.lines == [0..<7, 7..<14])
    #expect(short.thumbs.count == 14)
    #expect(short.panel.height <= 300)
    // 一张都放不下也自己占一排，不会死循环
    let narrow = DockPreviewLayout.plan(
      [page, page], edge: .bottom, along: 50, across: 900)
    #expect(narrow.lines == [0..<1, 1..<2])
  }

  @Test func sideDockStacksVerticallyAndWrapsIntoColumns() {
    let plan = DockPreviewLayout.plan(
      [page, CGSize(width: 800, height: 800)], edge: .left, along: 900, across: 600)
    #expect(plan.lines == [0..<2])
    #expect(plan.content == CGSize(width: 236, height: 171 * 2 + 4))
    #expect(plan.panel == CGSize(width: 256, height: 392), "两张卡 346 + 顶上一行 26 + 上下 20")
    let columns = DockPreviewLayout.plan(
      Array(repeating: page, count: 6), edge: .left, along: 500, across: 1000)
    #expect(columns.lines == [0..<3, 3..<6], "竖着放不下：每列 3 张，往屏幕里排两列")
    #expect(columns.content == CGSize(width: 156 * 2 + 4, height: 121 * 3 + 8))
    #expect(columns.panel == CGSize(width: 336, height: 371 + 26 + 20))
  }

  @Test func panelIsAtLeastAsWideAsTheDockLabel() {
    // 「DeepSeek Harness」14 点字约 123 点宽，提示气泡约 149，面板再各多 4 点
    let label = DockPreviewLayout.labelWidth("DeepSeek Harness")
    #expect(label >= 155 && label <= 162)
    let narrow = DockPreviewLayout.plan(
      [CGSize(width: 300, height: 1200)], edge: .bottom, along: 1500, across: 800,
      minimumWidth: 300)
    #expect(narrow.panel.width == 300, "一张瘦窗口的卡片只有 112 宽：撑到提示那么宽")
    #expect(narrow.content.width == 92, "卡片本身不变，在面板里居中")
    let wide = DockPreviewLayout.plan(
      [page, page], edge: .bottom, along: 1500, across: 800, minimumWidth: 300)
    #expect(wide.panel.width == 496, "比提示宽的不动（236 × 2 + 4 + 20）")
    let cramped = DockPreviewLayout.plan(
      [CGSize(width: 300, height: 1200)], edge: .bottom, along: 200, across: 800,
      minimumWidth: 300)
    #expect(cramped.panel.width == 200, "不超过这一边能用的长度")
  }

  @Test func originHugsTheIconAndStaysOnScreen() {
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let visible = CGRect(x: 0, y: 70, width: 1512, height: 879)
    let panel = CGSize(width: 400, height: 200)
    let item = CGRect(x: 700, y: 4, width: 60, height: 60)
    #expect(
      DockPreviewLayout.origin(
        panel: panel, item: item, edge: .bottom, screen: screen, visible: visible)
        == CGPoint(x: 530, y: 58), "压进图标框 6 点（盖住程序坞的名字提示）")
    let nearLeft = CGRect(x: 10, y: 4, width: 60, height: 60)
    #expect(
      DockPreviewLayout.origin(
        panel: panel, item: nearLeft, edge: .bottom, screen: screen, visible: visible
      ).x == 8)
    let side = CGRect(x: 0, y: 900, width: 60, height: 60)
    #expect(
      DockPreviewLayout.origin(
        panel: panel, item: side, edge: .left, screen: screen, visible: visible)
        == CGPoint(x: 54, y: 741))
    let right = CGRect(x: 1452, y: 400, width: 60, height: 60)
    #expect(
      DockPreviewLayout.origin(
        panel: panel, item: right, edge: .right, screen: screen, visible: visible)
        == CGPoint(x: 1058, y: 330))
  }

  @Test func roomAlongAndAcross() {
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let visible = CGRect(x: 0, y: 70, width: 1512, height: 879)
    let bottom = DockPreviewLayout.room(
      item: CGRect(x: 700, y: 4, width: 60, height: 60), edge: .bottom, screen: screen,
      visible: visible)
    #expect(bottom.along == 1496 && bottom.across == 883)
    let left = DockPreviewLayout.room(
      item: CGRect(x: 0, y: 400, width: 60, height: 60), edge: .left, screen: screen,
      visible: visible)
    #expect(left.along == 863 && left.across == 1450)
    let right = DockPreviewLayout.room(
      item: CGRect(x: 1452, y: 400, width: 60, height: 60), edge: .right, screen: screen,
      visible: visible)
    #expect(right.across == 1450, "图标左沿 1452 + 压进去的 6 − 屏幕边 8")
  }

  @Test func screenIsTheOneHoldingTheIconOrTheNearest() {
    let screens = [
      CGRect(x: 0, y: 0, width: 1512, height: 982),
      CGRect(x: 1512, y: 0, width: 1920, height: 1080),
    ]
    #expect(
      DockPreviewLayout.screenIndex(for: CGRect(x: 2000, y: 4, width: 60, height: 60), in: screens)
        == 1)
    #expect(
      DockPreviewLayout.screenIndex(
        for: CGRect(x: 2000, y: -70, width: 60, height: 60), in: screens)
        == 1, "自动隐藏的程序坞还在屏幕外：挑最近的，不退回主屏")
    #expect(
      DockPreviewLayout.screenIndex(for: CGRect(x: -90, y: 400, width: 60, height: 60), in: screens)
        == 0)
    #expect(DockPreviewLayout.screenIndex(for: .zero, in: []) == nil)
  }

  @Test func keepsOpenOverPanelIconAndTheGapBetween() {
    let panel = CGRect(x: 530, y: 90, width: 400, height: 200)
    let item = CGRect(x: 700, y: 4, width: 60, height: 60)
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    func keeps(_ x: CGFloat, _ y: CGFloat) -> Bool {
      DockPreviewLayout.keepsOpen(
        mouse: CGPoint(x: x, y: y), panel: panel, item: item, edge: .bottom, screen: screen)
    }
    #expect(keeps(600, 150), "面板上")
    #expect(keeps(730, 30), "图标上")
    #expect(keeps(730, 75), "图标和面板之间那道缝")
    #expect(!keeps(600, 75), "缝的两边不算")
    #expect(!keeps(100, 500), "桌面上")
    // 顺着程序坞划到旁边的图标、还在等着换过去：那个图标上也算在附近，面板不收
    let next = CGRect(x: 770, y: 4, width: 60, height: 60)
    #expect(
      DockPreviewLayout.keepsOpen(
        mouse: CGPoint(x: 800, y: 30), panel: panel, item: item, edge: .bottom, screen: screen,
        pending: next))
    #expect(
      !DockPreviewLayout.keepsOpen(
        mouse: CGPoint(x: 800, y: 30), panel: panel, item: item, edge: .bottom, screen: screen))
    let sidePanel = CGRect(x: 90, y: 300, width: 300, height: 400)
    let sideItem = CGRect(x: 0, y: 450, width: 60, height: 60)
    #expect(
      DockPreviewLayout.keepsOpen(
        mouse: CGPoint(x: 75, y: 480), panel: sidePanel, item: sideItem, edge: .left,
        screen: screen))
    #expect(
      !DockPreviewLayout.keepsOpen(
        mouse: CGPoint(x: 75, y: 300), panel: sidePanel, item: sideItem, edge: .left,
        screen: screen))
  }

  /// 换图标的计时到点时：鼠标真在待换的图标上才换；已经挪进面板（程序坞的选中顺路落到了旁边的图标上）、离开了那个图标
  /// 都不换（E22③）。待换的图标在 keepsOpen 里也只在鼠标在它上面时算（上面那条）
  @Test func switchesOnlyWhileTheMouseIsOnTheNextIcon() {
    let panel = CGRect(x: 530, y: 90, width: 400, height: 200)
    let next = CGRect(x: 770, y: 4, width: 60, height: 60)
    let screen = CGRect(x: 0, y: 0, width: 1512, height: 982)
    func switches(_ x: CGFloat, _ y: CGFloat) -> Bool {
      DockPreviewLayout.switches(
        mouse: CGPoint(x: x, y: y), pending: next, panel: panel, edge: .bottom, screen: screen)
    }
    #expect(switches(800, 30), "停在旁边那个图标上")
    #expect(switches(771, 63), "图标边上（外扩 2 点）")
    #expect(!switches(800, 120), "已经挪进面板")
    #expect(!switches(700, 30), "回到了原来的图标上")
    // 图标的框伸进了面板（放大时）：鼠标在两者重叠的地方算在面板里
    let tall = CGRect(x: 770, y: 4, width: 60, height: 100)
    #expect(
      !DockPreviewLayout.switches(
        mouse: CGPoint(x: 800, y: 95), pending: tall, panel: panel, edge: .bottom, screen: screen))
    #expect(switches(800, 0), "顶在屏幕最底边上（图标的框离屏幕边还有几点）")
  }

  // MARK: 程序坞滑出、滑回（自动隐藏；2026-12-25 用户报「唤起和隐藏的过程中会有点问题」）

  /// 本机 27.3 停着时的样子（2026-12-25 量的）：图标框 67 × 83、离屏幕边 5 点；藏着时整个在屏幕外。offset = 离停稳还差多少
  private func dockIcon(_ edge: DockPreviewLayout.Edge, offset: CGFloat, in screen: CGRect)
    -> CGRect
  {
    switch edge {
    case .bottom: CGRect(x: 700, y: screen.minY + 5 - offset, width: 67, height: 83)
    case .left: CGRect(x: screen.minX + 5 - offset, y: 500, width: 83, height: 67)
    case .right: CGRect(x: screen.maxX - 5 - 83 + offset, y: 500, width: 83, height: 67)
    }
  }

  /// 照 60 帧喂一串「离停稳还差多少」，第一帧是收到通知那一刻；返回第几帧算停稳（nil = 一直没停稳）
  private func settles(
    _ offsets: [CGFloat], edge: DockPreviewLayout.Edge = .bottom, grow: CGFloat = 0
  ) -> Int? {
    let screen = CGRect(x: 0, y: 0, width: 1710, height: 1112)
    func icon(_ index: Int) -> CGRect {
      var frame = dockIcon(edge, offset: offsets[index], in: screen)
      // 开着放大：图标往屏幕里长
      let extra = grow * CGFloat(index)
      if edge == .right { frame.origin.x -= extra }
      if edge.isHorizontal { frame.size.height += extra } else { frame.size.width += extra }
      return frame
    }
    var settling = DockPreviewLayout.Settling(
      reveal: DockPreviewLayout.reveal(of: icon(0), edge: edge, screen: screen), now: 0)
    return offsets.indices.dropFirst().first { index in
      settling.update(
        reveal: DockPreviewLayout.reveal(of: icon(index), edge: edge, screen: screen),
        isShown: DockPreviewLayout.isShown(icon(index), edge: edge, screen: screen),
        now: Double(index) / 60)
    }
  }

  @Test(arguments: [DockPreviewLayout.Edge.bottom, .left, .right])
  func dockSettlesOnlyAfterTheSlide(edge: DockPreviewLayout.Edge) {
    // 滑出：约 0.3 秒，先快后慢，第 18 帧到位
    let slide = (0...18).map { (94 * pow(1 - CGFloat($0) / 18, 3)).rounded() }
    let rest = Array(repeating: CGFloat(0), count: 10)
    let done = settles(slide + rest, edge: edge)
    #expect(done != nil && (slide + rest)[done!] == 0, "停稳那一刻的位置就是最后的位置")
    #expect(done! <= 21, "到位后只多等两三帧")
    // 开着放大：滑的同时、停下之后图标还在往屏幕里长，不影响
    #expect(settles(slide + rest, edge: edge, grow: 2) == done)
  }

  @Test func dockAtRestSettlesAtOnce() {
    #expect(settles([0, 0, 0]) == 2, "只差一个 quiet")
    var settling = DockPreviewLayout.Settling(reveal: 5, now: 10)
    let atDue = settling.update(reveal: 5, isShown: true, now: 10.2)
    #expect(atDue, "程序坞本来就停着：到点第一次读就算停稳，不多等")
  }

  @Test func dockHiddenOrTurningBackNeverSettles() {
    // 藏在屏幕外一动不动（还没到系统自己的延迟）不算停稳，滑出来停下才算
    #expect(settles(Array(repeating: 94, count: 30)) == nil)
    let late = Array(repeating: CGFloat(94), count: 12) + [60, 30, 10, 0, 0, 0, 0]
    #expect(settles(late).map { late[$0] } == 0)
    // 滑到一半鼠标走了：折返、缩回屏幕外
    #expect(settles([94, 70, 45, 30, 28, 30, 45, 70, 94, 94, 94, 94, 94]) == nil)
    // 折返到一半又推回来：等最后停下
    let again: [CGFloat] = [94, 60, 30, 40, 55, 40, 20, 5, 0, 0, 0, 0]
    #expect(settles(again).map { again[$0] } == 0)
    // 滑到一半卡了一帧不动：不当成停稳
    let stalled: [CGFloat] = [94, 60, 30, 30, 15, 5, 0, 0, 0, 0]
    #expect(settles(stalled).map { stalled[$0] } == 0)
  }

  /// 滑到一半的框摆出来的面板偏低（用户截图那样）；停稳后底边只压进图标框 6 点。三边一样
  @Test(arguments: [DockPreviewLayout.Edge.bottom, .left, .right])
  func panelFromTheSettledIconClearsIt(edge: DockPreviewLayout.Edge) {
    let screen = CGRect(x: 0, y: 0, width: 1710, height: 1112)
    let panel = CGSize(width: 228, height: 217)
    func overlap(_ offset: CGFloat) -> CGFloat {
      let frame = CGRect(
        origin: DockPreviewLayout.origin(
          panel: panel, item: dockIcon(edge, offset: offset, in: screen), edge: edge,
          screen: screen, visible: screen), size: panel)
      let rest = dockIcon(edge, offset: 0, in: screen).intersection(frame)
      return edge.isHorizontal ? rest.height : rest.width
    }
    #expect(overlap(0) == 6)
    #expect(overlap(58) == 64, "早读 58 点就多压 58 点")
  }

  /// 鼠标顶在屏幕最边上叫出程序坞：图标的框离屏幕边还有 5 点，也算在图标上（原来弹出 0.3 秒就收）
  @Test(arguments: [DockPreviewLayout.Edge.bottom, .left, .right])
  func screenEdgeCountsAsTheIcon(edge: DockPreviewLayout.Edge) {
    let screen = CGRect(x: 0, y: 0, width: 1710, height: 1112)
    let icon = dockIcon(edge, offset: 0, in: screen)
    let panel = CGRect(
      origin: DockPreviewLayout.origin(
        panel: CGSize(width: 300, height: 200), item: icon, edge: edge, screen: screen,
        visible: screen), size: CGSize(width: 300, height: 200))
    let rim =
      switch edge {
      case .bottom: CGPoint(x: 730, y: 0)
      case .left: CGPoint(x: 0, y: 530)
      case .right: CGPoint(x: 1709.9, y: 530)
      }
    #expect(DockPreviewLayout.hovers(rim, over: icon, edge: edge, screen: screen))
    let along = edge.isHorizontal ? CGPoint(x: 900, y: 0) : CGPoint(x: rim.x, y: 300)
    #expect(!DockPreviewLayout.hovers(along, over: icon, edge: edge, screen: screen), "别的图标那儿")
    let hidden = dockIcon(edge, offset: 94, in: screen)
    func keeps(_ mouse: CGPoint, _ item: CGRect) -> Bool {
      DockPreviewLayout.keepsOpen(
        mouse: mouse, panel: panel, item: item, edge: edge, screen: screen)
    }
    #expect(keeps(rim, icon))
    #expect(keeps(rim, hidden), "程序坞缩回去了，又推到边上叫它回来：先不收")
    let middle = CGPoint(x: icon.midX, y: icon.midY)
    #expect(keeps(middle, icon))
    #expect(!keeps(middle, hidden), "程序坞已经滑走，图标原来那块空地不算")
    #expect(keeps(CGPoint(x: panel.midX, y: panel.midY), hidden), "在面板上就留着，不管程序坞在不在")
  }

  @Test func clickFindsTheIconReadBeforeTheDockSlidOut() {
    let screens = [
      CGRect(x: 0, y: 0, width: 1710, height: 1112),
      CGRect(x: 1710, y: 0, width: 1920, height: 1080),
    ]
    let hidden = CGRect(x: 700, y: -110, width: 67, height: 83)
    let top = CGPoint(x: 730, y: 70)
    #expect(!DockClick.onIcon(top, frame: hidden), "照藏着时的框认，点图标上半截会漏掉")
    let pulled = DockPreviewLayout.pulledIn(hidden, screens: screens)
    #expect(pulled == CGRect(x: 700, y: 0, width: 67, height: 83))
    #expect(DockClick.onIcon(top, frame: pulled))
    let resting = CGRect(x: 700, y: 5, width: 67, height: 83)
    #expect(DockPreviewLayout.pulledIn(resting, screens: screens) == resting, "停着的不动")
    #expect(DockPreviewLayout.pulledIn(resting, screens: []) == resting)
  }

  @Test func lingerHidesOnlyAfterStayingAway() {
    var linger = DockPreviewLayout.Linger()
    // 依次喂（在不在附近，此刻），看每一步该不该收
    let steps: [(Bool, TimeInterval)] = [
      (false, 0), (false, 0.2), (false, 0.31), (true, 0.4), (false, 0.5), (false, 0.79),
      (false, 0.81),
    ]
    let hides = steps.map { linger.update(inside: $0.0, now: $0.1) }
    #expect(hides == [false, false, true, false, false, false, true], "回来就重新算")
  }

  @Test func missingInterfacesExplainedInPlainWords() {
    #expect(
      WindowServer.consequences(of: [
        "CGSCopySpacesForWindows", "SLPSPostEventRecordTo", "_SLPSSetFrontProcessWithOptions",
      ]) == ["别的桌面上的窗口不列", "点缩略图可能切不到那一扇"])
    #expect(WindowServer.consequences(of: []).isEmpty)
  }

  @Test func edgeFromDockOrientation() {
    #expect(DockPreviewLayout.Edge(orientation: "left") == .left)
    #expect(DockPreviewLayout.Edge(orientation: "right") == .right)
    #expect(DockPreviewLayout.Edge(orientation: "bottom") == .bottom)
    #expect(DockPreviewLayout.Edge(orientation: nil) == .bottom)
  }

  // MARK: 点图标收起前台 App（issue #75，DockClick）

  @Test func clickCollapsesThenRestoresOnlyWhatItCollapsed() {
    func action(
      front: Bool = true, count: Int = 1, modifiers: NSEvent.ModifierFlags = [],
      excluded: Bool = false, onlySingle: Bool = false, follows: DockClick.Action? = nil,
      restorable: Bool = false, windows: Int = 1, uncovered: Bool = false
    ) -> DockClick.Action? {
      DockClick.action(
        wasFrontmost: front, clickCount: count, modifiers: modifiers, excluded: excluded,
        onlySingle: onlySingle, follows: follows, restorable: restorable,
        look: { (windows, uncovered) })
    }
    #expect(action() == .collapse)
    // 点之前不在前台、窗口又被别的 App 挡着 = 切过去（程序坞照旧）；双击的第二下：第一下刚把它切过来
    #expect(action(front: false) == nil)
    // 不在前台但最前面那扇露在最上面（12-09：Chrome 最小化后还占着前台，露着的 Claude 要点两下）→ 第一下就收
    #expect(action(front: false, uncovered: true) == .collapse)
    #expect(action(front: false, onlySingle: true, windows: 2, uncovered: true) == nil)
    #expect(action(front: false, windows: 0, uncovered: true) == nil)
    #expect(action(count: 2) == nil)
    #expect(action(count: 3) == nil)
    // ⌥ / ⌘⌥ 点是系统自己的隐藏、⌘ 点是在访达中显示：都照系统；大写锁定不算修饰键
    #expect(action(modifiers: .option) == nil)
    #expect(action(modifiers: .command) == nil)
    #expect(action(modifiers: [.control]) == nil)
    #expect(action(modifiers: [.shift]) == nil)
    #expect(action(modifiers: .capsLock) == .collapse)
    // 屏上没有看得见的窗口、没有要还原的（全最小化了、窗口在别的桌面、只剩桌面）：程序坞照旧还原 / 切过去 / 开新窗口
    #expect(action(windows: 0) == nil)
    #expect(action(excluded: true) == nil)
    // 上次最小化收起的还有没还原的：单击就还原，在不在前台、屏上还有没有别的窗口都一样（只收最前面时再点一下是放回那一扇）
    #expect(action(restorable: true, windows: 0) == .restore)
    #expect(action(front: false, restorable: true, windows: 0) == .restore)
    #expect(action(restorable: true) == .restore)
    #expect(action(front: false, restorable: true) == .restore)
    #expect(action(count: 2, restorable: true, windows: 0) == nil)
    #expect(action(modifiers: .option, restorable: true) == nil)
    // 双击的第二下接着第一下做（12-09 真机反馈：收起后双击只回来一扇——第二下把第一下的还原取消了）：
    // 第一下是收起 → 收剩下的（第一下已经收完、程序坞又放回一扇时屏上没窗口也照收）；第一下是还原 → 还原全部（已经还原完了就照系统）；
    // 第一下不归我们管（刚把它切过来）→ 照系统
    #expect(action(count: 2, follows: .collapse) == .collapseRest)
    #expect(action(count: 2, follows: .collapse, windows: 0) == .collapseRest)
    #expect(action(count: 2, follows: .collapse, restorable: true) == .collapseRest)
    #expect(action(count: 2, follows: .collapseRest) == .collapseRest)
    #expect(action(count: 2, follows: .restore, restorable: true, windows: 0) == .restore)
    #expect(action(count: 2, follows: .restore, restorable: false) == nil)
    #expect(action(count: 2, follows: nil, restorable: true) == nil)
    #expect(action(count: 2, modifiers: .option, follows: .collapse) == nil)
    // 有多扇窗口时「全部收起」/「只收最前面的」：几扇都收；「不收」（onlySingle）：只有一扇才收，多扇照系统（双击也一样）；
    // 收起过的照样还原
    #expect(action(windows: 3) == .collapse)
    #expect(action(onlySingle: true, windows: 1) == .collapse)
    #expect(action(onlySingle: true, windows: 2) == nil)
    #expect(action(onlySingle: true, windows: 0) == nil)
    #expect(action(onlySingle: true, restorable: true, windows: 2) == .restore)
    #expect(action(count: 2, onlySingle: true, windows: 2) == nil)
    // 前面的不成就不去查窗口（要问一次窗口服务器）：排除的、带修饰键的、要还原的
    var asked = false
    let look = {
      asked = true
      return (visible: 1, uncovered: true)
    }
    _ = DockClick.action(
      wasFrontmost: true, clickCount: 1, modifiers: [], excluded: true, onlySingle: false,
      follows: nil, restorable: false, look: look)
    _ = DockClick.action(
      wasFrontmost: true, clickCount: 1, modifiers: .option, excluded: false, onlySingle: false,
      follows: nil, restorable: false, look: look)
    _ = DockClick.action(
      wasFrontmost: true, clickCount: 1, modifiers: [], excluded: false, onlySingle: false,
      follows: nil, restorable: true, look: look)
    #expect(!asked)
    #expect(Prefs.defaults[Prefs.dockPreviewClickHide] as? Bool == false)
    #expect(Prefs.defaults[Prefs.dockPreviewClickStyle] as? String == DockClick.Style.hide.rawValue)
    #expect(
      Prefs.defaults[Prefs.dockPreviewClickMultiple] as? String == DockClick.Multiple.all.rawValue)
  }

  @Test func clickCountsOnlyAQuickReleaseOnTheIcon() {
    #expect(DockClick.counts(held: 0.1, moved: 0))
    #expect(DockClick.counts(held: 0.1, moved: DockClick.dragLimit))
    // 按住出菜单、按着挪了（拖图标）都不算
    #expect(!DockClick.counts(held: DockClick.holdLimit, moved: 0))
    #expect(!DockClick.counts(held: 0.1, moved: 20))
    // 图标框四周各放宽一个图标：贴着屏幕底边、点在缝里都算；鼠标早离开程序坞（选中没清）不算
    let icon = CGRect(x: 100, y: 4, width: 60, height: 60)
    #expect(DockClick.onIcon(CGPoint(x: 130, y: 0), frame: icon))
    #expect(DockClick.onIcon(CGPoint(x: 50, y: 30), frame: icon))
    #expect(!DockClick.onIcon(CGPoint(x: 130, y: 200), frame: icon))
    #expect(!DockClick.onIcon(CGPoint(x: 400, y: 30), frame: icon))
  }

  @Test func onScreenListCountsAndSeesWhetherTheTopWindowIsCovered() {
    func window(_ pid: pid_t, _ frame: CGRect, layer: Int = 0, alpha: Double = 1)
      -> DockWindows.ScreenWindow
    {
      DockWindows.ScreenWindow(pid: pid, layer: layer, alpha: alpha, frame: frame)
    }
    let left = CGRect(x: 0, y: 0, width: 800, height: 600)
    let right = CGRect(x: 900, y: 0, width: 800, height: 600)
    let overlapping = CGRect(x: 700, y: 100, width: 800, height: 600)
    let me: pid_t = 7
    // 在屏列表从前到后：只数第 0 层、看得见、不太小的；菜单栏那层、全透明的、小浮条不算
    #expect(DockWindows.look([window(me, left)], pid: me) == (1, true))
    #expect(DockWindows.look([], pid: me) == (0, false))
    #expect(DockWindows.look([window(me, left, layer: 25)], pid: me) == (0, false))
    #expect(DockWindows.look([window(me, left, alpha: 0)], pid: me) == (0, false))
    #expect(
      DockWindows.look([window(me, CGRect(x: 0, y: 0, width: 300, height: 40))], pid: me)
        == (0, false))
    #expect(DockWindows.look([window(me, left), window(me, right)], pid: me) == (2, true))
    // 别的 App 的窗口在它前面：相交 = 挡住，不相交（另一边、另一块屏）= 露着；在它后面的不算；面板那层（第 25 层）不算
    #expect(DockWindows.look([window(3, overlapping), window(me, left)], pid: me) == (1, false))
    #expect(DockWindows.look([window(3, right), window(me, left)], pid: me) == (1, true))
    #expect(DockWindows.look([window(me, left), window(3, overlapping)], pid: me) == (1, true))
    #expect(
      DockWindows.look([window(3, overlapping, layer: 25), window(me, left)], pid: me) == (1, true))
  }

  @Test func handsTheFrontToTheTopWindowOfAnotherApp() {
    // 最小化收完以后交前台给谁：在屏列表（从前到后）里最上面那扇别的 App 的普通窗口；刚最小化的那几扇动画没走完还在列表里，
    // 按进程排除；面板那层、全透明的、小浮条、没编号的不算；一扇都没有就不交
    func window(
      _ id: CGWindowID, _ pid: pid_t, layer: Int = 0, alpha: Double = 1, small: Bool = false
    )
      -> DockWindows.ScreenWindow
    {
      DockWindows.ScreenWindow(
        id: id, pid: pid, layer: layer, alpha: alpha,
        frame: CGRect(x: 0, y: 0, width: small ? 300 : 800, height: small ? 40 : 600))
    }
    let me: pid_t = 7
    let list = [
      window(1, me), window(2, 9, layer: 25), window(3, 9, alpha: 0), window(4, 9, small: true),
      window(0, 9), window(5, 9), window(6, 11),
    ]
    #expect(DockWindows.nextFront(list, excluding: me)?.id == 5)
    #expect(DockWindows.nextFront([window(1, me), window(2, me)], excluding: me) == nil)
    #expect(DockWindows.nextFront([], excluding: me) == nil)
  }

  /// 换图标时内容当场换、面板还在往新尺寸滑：装不下面板时贴着顶上（程序坞在左右两边时再贴着程序坞那一侧），不被宿主
  /// 居中——原来内容先跳一截、再跟着窗口走（2026-12-10，同启动器首字抖动）。屏外画一张，两张缩略图一红一蓝，看几个点
  @Test func overflowingPreviewHugsTheTopAndTheDock() throws {
    func solid(red: CGFloat, blue: CGFloat) throws -> CGImage {
      let context = try #require(
        CGContext(
          data: nil, width: 280, height: 210, bitsPerComponent: 8, bytesPerRow: 0,
          space: CGColorSpaceCreateDeviceRGB(),
          bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue))
      context.setFillColor(CGColor(red: red, green: 0, blue: blue, alpha: 1))
      context.fill(CGRect(x: 0, y: 0, width: 280, height: 210))
      return try #require(context.makeImage())
    }
    let model = DockPreviewModel()
    model.appName = "文稿"
    model.windows = [1, 2].map {
      DockWindow(id: $0, title: "文稿", state: .shown, size: CGSize(width: 800, height: 600))
    }
    model.images = [1: try solid(red: 1, blue: 0), 2: try solid(red: 0, blue: 1)]
    let thumb = CGSize(width: 280, height: 210)
    /// 宿主 size 那么大时 point（原点左上）是红（true）、蓝（false）还是都不是（nil）
    func red(_ edge: DockPreviewLayout.Edge, in size: CGSize, at point: CGPoint) throws -> Bool? {
      model.edge = edge
      model.plan = DockPreviewLayout.Plan(
        thumbs: [thumb, thumb], lines: edge.isHorizontal ? [0..<1] : [0..<1, 1..<2],
        content: .zero, panel: size)
      let host = NSHostingView(rootView: DockPreviewView(model: model))
      host.frame = CGRect(origin: .zero, size: size)
      host.layoutSubtreeIfNeeded()
      let bitmap = try #require(host.bitmapImageRepForCachingDisplay(in: host.bounds))
      host.cacheDisplay(in: host.bounds, to: bitmap)
      let scale = CGFloat(bitmap.pixelsWide) / size.width
      let color = try #require(
        bitmap.colorAt(x: Int(point.x * scale), y: Int(point.y * scale))?.usingColorSpace(.sRGB))
      if color.redComponent > 0.8, color.blueComponent < 0.2 { return true }
      if color.blueComponent > 0.8, color.redComponent < 0.2 { return false }
      return nil
    }
    // 在下面：内容高约 287、面板才 120——贴顶的话最上面 8 点是留白、80 点处是缩略图；居中的话最上面已经是图了
    let short = CGSize(width: 400, height: 120)
    #expect(try red(.bottom, in: short, at: CGPoint(x: 200, y: 8)) == nil)
    #expect(try red(.bottom, in: short, at: CGPoint(x: 200, y: 80)) == true)
    // 在左右两边：两列共宽约 608、面板才 300——贴着程序坞那一侧露出挨着它的那一列；居中的话两边各裁一半
    let narrow = CGSize(width: 300, height: 400)
    #expect(try red(.left, in: narrow, at: CGPoint(x: 200, y: 80)) == true)
    #expect(try red(.right, in: narrow, at: CGPoint(x: 100, y: 80)) == false)
  }
}
