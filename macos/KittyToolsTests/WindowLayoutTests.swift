// 窗口布局插件（WindowLayout/）的单测：按动作算目标框（半屏、四分之一、三分之一、居中、几乎最大化）、换屏换算、两种坐标互换、
// 几块屏的先后和窗口算在哪块屏、设不进去的大小怎么对齐；十九个动作的默认键、归属，和启动器里打字找得到。

import AppKit
import Testing

@testable import KittyTools

@MainActor
struct WindowLayoutTests {
  /// 一块 1440 × 900 的屏去掉 25 高的菜单栏、底下 75 高的程序坞（Cocoa 坐标，y 往上）
  private let visible = CGRect(x: 0, y: 75, width: 1440, height: 800)
  private let window = CGRect(x: 100, y: 200, width: 600, height: 400)

  private func frame(_ action: HotKeyAction, in visible: CGRect? = nil) -> CGRect? {
    WindowPlacement.frame(for: action, in: visible ?? self.visible, window: window)
  }

  @Test func halvesAndQuarters() {
    #expect(frame(.layoutLeftHalf) == CGRect(x: 0, y: 75, width: 720, height: 800))
    #expect(frame(.layoutRightHalf) == CGRect(x: 720, y: 75, width: 720, height: 800))
    #expect(frame(.layoutTopHalf) == CGRect(x: 0, y: 475, width: 1440, height: 400))
    #expect(frame(.layoutBottomHalf) == CGRect(x: 0, y: 75, width: 1440, height: 400))
    #expect(frame(.layoutTopLeft) == CGRect(x: 0, y: 475, width: 720, height: 400))
    #expect(frame(.layoutTopRight) == CGRect(x: 720, y: 475, width: 720, height: 400))
    #expect(frame(.layoutBottomLeft) == CGRect(x: 0, y: 75, width: 720, height: 400))
    #expect(frame(.layoutBottomRight) == CGRect(x: 720, y: 75, width: 720, height: 400))
    // 宽是奇数：往下取整，右半屏贴着右边（中间空出的一点在左右两半之间）
    let odd = CGRect(x: -1001, y: 10, width: 1001, height: 601)
    #expect(frame(.layoutLeftHalf, in: odd) == CGRect(x: -1001, y: 10, width: 500, height: 601))
    #expect(frame(.layoutRightHalf, in: odd) == CGRect(x: -500, y: 10, width: 500, height: 601))
    #expect(frame(.layoutTopHalf, in: odd) == CGRect(x: -1001, y: 311, width: 1001, height: 300))
  }

  @Test func thirdsFollowOrientation() {
    #expect(frame(.layoutFirstThird) == CGRect(x: 0, y: 75, width: 480, height: 800))
    #expect(frame(.layoutCenterThird) == CGRect(x: 480, y: 75, width: 480, height: 800))
    #expect(frame(.layoutLastThird) == CGRect(x: 960, y: 75, width: 480, height: 800))
    #expect(frame(.layoutFirstTwoThirds) == CGRect(x: 0, y: 75, width: 960, height: 800))
    #expect(frame(.layoutLastTwoThirds) == CGRect(x: 480, y: 75, width: 960, height: 800))
    // 宽不是 3 的倍数：两边各取整，余下的给中间
    let wide = CGRect(x: 0, y: 0, width: 1000, height: 500)
    #expect(frame(.layoutCenterThird, in: wide) == CGRect(x: 333, y: 0, width: 334, height: 500))
    // 竖着的屏：上中下
    let tall = CGRect(x: 1440, y: 0, width: 1080, height: 1800)
    #expect(
      frame(.layoutFirstThird, in: tall) == CGRect(x: 1440, y: 1200, width: 1080, height: 600))
    #expect(
      frame(.layoutCenterThird, in: tall) == CGRect(x: 1440, y: 600, width: 1080, height: 600))
    #expect(frame(.layoutLastThird, in: tall) == CGRect(x: 1440, y: 0, width: 1080, height: 600))
    #expect(
      frame(.layoutFirstTwoThirds, in: tall) == CGRect(x: 1440, y: 600, width: 1080, height: 1200))
    #expect(
      frame(.layoutLastTwoThirds, in: tall) == CGRect(x: 1440, y: 0, width: 1080, height: 1200))
  }

  @Test func maximizeAndCenter() {
    #expect(frame(.layoutMaximize) == visible)
    #expect(frame(.layoutAlmostMaximize) == CGRect(x: 72, y: 115, width: 1296, height: 720))
    #expect(frame(.layoutCenter) == CGRect(x: 420, y: 275, width: 600, height: 400))
    // 比屏高：高度铺满、宽照旧居中；两边都大：最大化
    let tall = CGRect(x: 0, y: 0, width: 600, height: 1000)
    #expect(
      WindowPlacement.centered(tall, in: visible) == CGRect(x: 420, y: 75, width: 600, height: 800))
    let huge = CGRect(x: 0, y: 0, width: 2000, height: 1000)
    #expect(WindowPlacement.centered(huge, in: visible) == visible)
    // 还原、换屏、别的动作不在这里算
    #expect(frame(.layoutRestore) == nil)
    #expect(frame(.layoutNextDisplay) == nil)
    #expect(frame(.clipboard) == nil)
  }

  /// 换屏：贴边的照贴、没贴的按比例、铺满的到那边也铺满、太大的截到屏那么大
  @Test func transferBetweenDisplays() {
    let laptop = CGRect(x: 0, y: 75, width: 1440, height: 800)
    let monitor = CGRect(x: 1440, y: 0, width: 1920, height: 1055)
    // 左半屏（贴左、上、下）：到大屏还是贴左、上下拉满，宽照旧
    let left = CGRect(x: 0, y: 75, width: 720, height: 800)
    #expect(
      WindowPlacement.transferred(left, from: laptop, to: monitor)
        == CGRect(x: 1440, y: 0, width: 720, height: 1055))
    // 铺满的：到那边也铺满
    #expect(WindowPlacement.transferred(laptop, from: laptop, to: monitor) == monitor)
    // 离边 3 点也算贴着：左右到那边照留 3 点，上边照贴（离上边 3 点）
    let nearly = CGRect(x: 3, y: 478, width: 1434, height: 394)
    #expect(
      WindowPlacement.transferred(nearly, from: laptop, to: monitor)
        == CGRect(x: 1443, y: 658, width: 1914, height: 394))
    // 哪边都不贴：中心点按比例，大小不变
    let middle = CGRect(x: 420, y: 275, width: 600, height: 400)
    #expect(
      WindowPlacement.transferred(middle, from: laptop, to: monitor)
        == CGRect(x: 1440 + 960 - 300, y: 527.5 - 200, width: 600, height: 400))
    // 竖屏换横屏：贴着左、右、上三条边（上半屏）的那扇，宽改成原来的长度居中，不拉成一条
    let tall = CGRect(x: 0, y: 0, width: 1000, height: 1600)
    let topHalf = CGRect(x: 0, y: 800, width: 1000, height: 800)
    #expect(
      WindowPlacement.transferred(topHalf, from: tall, to: monitor)
        == CGRect(x: 1440 + 460, y: 255, width: 1000, height: 800))
    // 比目标屏大：截到屏那么大
    let big = CGRect(x: 100, y: 100, width: 1200, height: 700)
    let small = CGRect(x: -800, y: 0, width: 800, height: 600)
    let moved = WindowPlacement.transferred(big, from: laptop, to: small)
    #expect(moved.width == 800 && moved.height == 600 && small.contains(moved))
  }

  /// 辅助功能坐标（左上原点）和 Cocoa（左下原点）互换：主屏 900 高，菜单栏下面那一条
  @Test func coordinatesFlip() {
    let cocoa = CGRect(x: 10, y: 800, width: 300, height: 75)
    let ax = WindowPlacement.flipped(cocoa, primaryHeight: 900)
    #expect(ax == CGRect(x: 10, y: 25, width: 300, height: 75))
    #expect(WindowPlacement.flipped(ax, primaryHeight: 900) == cocoa)
    // 主屏上面摆着的副屏：辅助功能里 y 是负的
    let above = CGRect(x: 0, y: 900, width: 1920, height: 1080)
    #expect(
      WindowPlacement.flipped(above, primaryHeight: 900)
        == CGRect(x: 0, y: -1080, width: 1920, height: 1080))
  }

  /// 窗口在哪块屏：装得下的那块、跨着的按面积、都不沾是 nil
  @Test func screenContainingWindow() {
    let frames = [
      CGRect(x: 0, y: 0, width: 1440, height: 900),
      CGRect(x: 1440, y: -200, width: 1920, height: 1080),
    ]
    #expect(
      WindowPlacement.screen(containing: CGRect(x: 100, y: 100, width: 50, height: 50), in: frames)
        == 0)
    #expect(
      WindowPlacement.screen(
        containing: CGRect(x: 1300, y: 100, width: 400, height: 300), in: frames)
        == 1)
    #expect(
      WindowPlacement.screen(
        containing: CGRect(x: 1340, y: 100, width: 150, height: 300), in: frames)
        == 0)
    #expect(
      WindowPlacement.screen(containing: CGRect(x: 9000, y: 0, width: 10, height: 10), in: frames)
        == nil)
  }

  /// 屏的先后：上面一排在前、每排从左到右；错落着摆的也排得出；只有一块屏没有上一块 / 下一块
  @Test func displayOrder() {
    let main = CGRect(x: 0, y: 0, width: 1440, height: 900)
    let right = CGRect(x: 1440, y: -100, width: 1920, height: 1080)
    let left = CGRect(x: -1280, y: 100, width: 1280, height: 800)
    #expect(WindowPlacement.ordered([main, right, left]) == [2, 0, 1])
    #expect(WindowPlacement.neighbor(of: 0, in: [main, right, left], next: true) == 1)
    #expect(WindowPlacement.neighbor(of: 0, in: [main, right, left], next: false) == 2)
    #expect(WindowPlacement.neighbor(of: 1, in: [main, right, left], next: true) == 2)
    // 摞在主屏上面的那块：在上面一排，排第一
    let above = CGRect(x: 200, y: 900, width: 1920, height: 1080)
    #expect(WindowPlacement.ordered([main, above]) == [1, 0])
    #expect(WindowPlacement.neighbor(of: 0, in: [main, above], next: true) == 1)
    #expect(WindowPlacement.neighbor(of: 0, in: [main], next: true) == nil)
  }

  /// 设不进去的大小（最小宽度比半屏大、固定大小）：照目标贴着的边对齐，再挪回屏里
  @Test func settleWindowsThatRefuseTheSize() {
    let tooWide = { (x: CGFloat) in CGRect(x: x, y: 75, width: 900, height: 800) }
    let left = frame(.layoutLeftHalf)!
    let right = frame(.layoutRightHalf)!
    #expect(WindowPlacement.settled(tooWide(0), target: left, visible: visible).minX == 0)
    #expect(WindowPlacement.settled(tooWide(720), target: right, visible: visible).maxX == 1440)
    // 中间三分之一放不下：在那一块里居中
    let center = frame(.layoutCenterThird)!
    #expect(WindowPlacement.settled(tooWide(480), target: center, visible: visible).midX == 720)
    // 比屏还大：左边、上边留在屏上
    let huge = CGRect(x: 300, y: 0, width: 2000, height: 1000)
    let settled = WindowPlacement.settled(huge, target: visible, visible: visible)
    #expect(settled.minX == 0 && settled.maxY == visible.maxY)
    // 大小对得上的不动
    #expect(WindowPlacement.settled(left, target: left, visible: visible) == left)
  }

  /// 十九个动作：都归窗口布局、在快捷键页同一节；默认键互不相撞、也不撞别的动作的默认键；只有几乎最大化不设
  @Test func actionsAndDefaultKeys() {
    let actions = HotKeyAction.windowLayoutActions
    #expect(actions.count == 19)
    #expect(Set(actions) == Set(HotKeyAction.allCases.filter { $0.feature == .windowLayout }))
    #expect(Home.unlisted.isSuperset(of: actions))
    let section = HotKeyAction.visibleSections(enabled: [.windowLayout])
    #expect(section.map(\.actions) == [actions, [.home]])
    #expect(HotKeyAction.visibleSections(enabled: []).allSatisfy { $0.actions == [.home] })
    #expect(actions.filter { $0.defaultHotKey == nil } == [.layoutAlmostMaximize])
    let keys = HotKeyAction.allCases.compactMap(\.defaultHotKey)
    #expect(Set(keys).count == keys.count, "默认键有重复")
    #expect(HotKeyAction.layoutLeftHalf.defaultHotKey?.display == "⌃⌥←")
    #expect(HotKeyAction.layoutNextDisplay.defaultHotKey?.display == "⌃⌥⌘→")
    for key in actions.compactMap(\.defaultHotKey) {
      #expect(key.isUsable && !key.isReservedEditKey && !key.yieldsToSecureInput)
    }
    // 符号都画得出来（SF 的，macOS 12 起都有），两两不同
    for symbol in actions.map(\.symbol) + [SettingsPage.windowLayout.symbol] {
      #expect(NSImage.symbol(symbol) != nil, "\(symbol)")
    }
    #expect(Set(actions.map(\.symbol)).count == actions.count)
    #expect(Feature.windowLayout.isPlugin && !Feature.windowLayout.defaultOn)
    #expect(!Feature.windowLayout.syncsAddition)
  }

  /// 启动器：插件添加着才列，打「左半」「最大化」「居中」、英文的 maximize 都找得到
  @Test func launcherFindsLayoutActions() throws {
    var state = LauncherItem.ActionState()
    state.features = [.launcher, .windowLayout]
    let items = LauncherItem.actions(state, caching: false)
    let item = { (action: HotKeyAction) in
      items.first { $0.target == LauncherItem.actionID(action) }
    }
    let left = try #require(item(.layoutLeftHalf))
    #expect(LauncherMatch.score("左半", item: left) > 0)
    #expect(LauncherMatch.score("left half", item: left) > 0)
    #expect(LauncherMatch.score("最大化", item: try #require(item(.layoutMaximize))) > 0)
    #expect(LauncherMatch.score("maximize", item: try #require(item(.layoutMaximize))) > 0)
    #expect(LauncherMatch.score("居中", item: try #require(item(.layoutCenter))) > 0)
    state.features = [.launcher]
    let off = LauncherItem.actions(state, caching: false)
    #expect(!off.contains { $0.target == LauncherItem.actionID(.layoutLeftHalf) })
  }
}
