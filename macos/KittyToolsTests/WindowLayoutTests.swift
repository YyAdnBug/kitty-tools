// 窗口布局插件（WindowLayout/）的单测：按动作算目标框（半屏、四分之一、三分之一、居中、几乎最大化）、换屏换算、两种坐标互换、
// 几块屏的先后和窗口算在哪块屏、设不进去的大小怎么对齐；十九个动作的默认键、归属，和启动器里打字找得到。

import AppKit
import Carbon.HIToolbox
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

  /// 跨着上下两块屏：看标题栏在哪块，不看哪块盖得多（Rectangle #2005）；标题栏哪块都不在才看面积
  @Test func screenFollowsTitleBar() {
    let frames = [
      CGRect(x: 0, y: 0, width: 1440, height: 900),
      CGRect(x: 0, y: 900, width: 1440, height: 900),
    ]
    // 标题栏在上面那块里露出 100 点，身子 500 点在下面那块
    let straddling = CGRect(x: 100, y: 400, width: 800, height: 600)
    #expect(WindowPlacement.screen(containing: straddling, in: frames) == 1)
    // 标题栏在最上面那块的上边外面：按面积
    let above = CGRect(x: 100, y: 1300, width: 800, height: 600)
    #expect(WindowPlacement.screen(containing: above, in: frames) == 1)
    #expect(WindowPlacement.screen(containing: above, in: [frames[0]]) == nil)
  }

  /// 还原：原来的地方还够得着就原样回去，那块屏拔掉了就在现在这块屏里居中（不然窗口只剩一条边露在屏上）
  @Test func restoreWhenTheDisplayIsGone() {
    let laptop = CGRect(x: 0, y: 0, width: 1440, height: 900)
    let monitor = CGRect(x: 1440, y: 0, width: 1920, height: 1080)
    let restored = { (before: CGRect, frames: [CGRect]) in
      WindowPlacement.restored(before, in: frames, visible: self.visible)
    }
    let onMonitor = CGRect(x: 1800, y: 300, width: 600, height: 400)
    #expect(restored(onMonitor, [laptop, monitor]) == onMonitor)
    let centered = CGRect(x: 420, y: 275, width: 600, height: 400)
    #expect(restored(onMonitor, [laptop]) == centered)
    // 比剩下这块屏还大的：收进可用区域
    #expect(restored(monitor, [laptop]) == visible)
    // 原来在左边、上边（标题栏刚好压着这块屏的上沿也不算露着）、下边那块屏
    #expect(restored(CGRect(x: -1500, y: 300, width: 600, height: 400), [laptop]) == centered)
    #expect(restored(CGRect(x: 100, y: 528, width: 600, height: 400), [laptop]) == centered)
    #expect(restored(CGRect(x: 100, y: -600, width: 600, height: 400), [laptop]) == centered)
    // 跨着两块屏、这边只露 10 点的也够不着；自己拖到屏幕边、还露着 100 点标题栏的原样回去
    #expect(restored(CGRect(x: 1430, y: 300, width: 600, height: 400), [laptop]) == centered)
    let halfOut = CGRect(x: 1340, y: 300, width: 600, height: 400)
    #expect(restored(halfOut, [laptop]) == halfOut)
    // 本来就比 40 点窄的小窗口，整个露着就行
    let tiny = CGRect(x: 10, y: 300, width: 30, height: 30)
    #expect(restored(tiny, [laptop]) == tiny)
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

/// 2026-12-19 审查的几条：输密码时替身优先、没添加时不占查重、默认键让给别处设了的、旁白开着时让路、别的摆窗口工具、还原的记账
@MainActor
struct WindowLayoutReviewTests {
  private let controlOptionC = HotKey(
    keyCode: UInt32(kVK_ANSI_C), modifiers: UInt32(controlKey | optionKey))

  /// 注册着、但这段时间让出来的组合（yielding）可以挂替身；按 App 停用让给前台的（reserved）照旧不占
  @Test func fallbackTakesYieldedKey() {
    let optionC = HotKey(keyCode: UInt32(kVK_ANSI_C), modifiers: UInt32(optionKey))
    let keys = [(id: 1, hotKey: optionC), (id: 2, hotKey: controlOptionC)]
    #expect(HotKeyCenter.secureInputFallbacks(for: keys).isEmpty)
    let yielded = HotKeyCenter.secureInputFallbacks(for: keys, yielding: [controlOptionC])
    #expect(yielded.map(\.id) == [1] && yielded.map(\.hotKey) == [controlOptionC])
    #expect(
      HotKeyCenter.secureInputFallbacks(
        for: keys, reserved: [controlOptionC], yielding: [controlOptionC]
      ).isEmpty)
  }

  /// 回归：窗口布局添加着、全部默认键时，每个只带 ⌥ 的出字的默认键输密码时都有替身（快捷键页演示、录制提示教的就是它）
  @Test func everyOptionDefaultKeepsItsFallback() {
    let keys = HotKeyAction.allCases.enumerated().compactMap { index, action in
      action.defaultHotKey.map { (id: index, hotKey: $0) }
    }
    let yielding = Set(HotKeyAction.windowLayoutActions.compactMap(\.defaultHotKey))
    let plan = HotKeyCenter.secureInputFallbacks(for: keys, yielding: yielding)
    let covered = Set(plan.map(\.id))
    for (index, key) in keys where key.yieldsToSecureInput {
      #expect(covered.contains(index), "\(HotKeyAction.allCases[index]) 没有替身")
    }
    #expect(plan.contains { $0.hotKey == controlOptionC })
  }

  /// 没添加的插件、没存过键的动作不算查重；存过的、添加着的、关着的功能照旧算
  @Test func absentPluginDefaultsDoNotBlockRecording() {
    let stored = HotKeyAction.stored(controlOptionC)
    #expect(!HotKeyAction.layoutCenter.checkedForDuplicates(added: false, stored: nil))
    #expect(HotKeyAction.layoutCenter.checkedForDuplicates(added: false, stored: stored))
    #expect(HotKeyAction.layoutCenter.checkedForDuplicates(added: true, stored: nil))
    // 关着的功能（不是插件）照旧算：它重新打开时别抢同一个组合
    #expect(HotKeyAction.clipboard.checkedForDuplicates(added: false, stored: nil))
  }

  /// 添加插件时默认键让给别的动作存下的键、启动器命令设了的键；别的照常取默认
  @Test func layoutDefaultsYieldToKeysSetElsewhere() throws {
    let data = try JSONEncoder().encode(controlOptionC)
    #expect(HotKeyAction.layoutCenter.resolve { $0 == .clipboard ? data : nil } == nil)
    #expect(HotKeyAction.clipboard.resolve { $0 == .clipboard ? data : nil } == controlOptionC)
    #expect(HotKeyAction.layoutCenter.resolve(taken: [controlOptionC]) { _ in nil } == nil)
    #expect(
      HotKeyAction.layoutLeftHalf.resolve(taken: [controlOptionC]) { _ in nil }
        == HotKeyAction.layoutLeftHalf.defaultHotKey)
    #expect(HotKeyAction.layoutCenter.resolve { _ in nil } == controlOptionC)
  }

  /// 旁白开着时让路的：窗口布局里修饰键恰好是 ⌃⌥ 的；带 ⌘ 的换屏、别的动作、加了 ⇧ 的不让
  @Test func voiceOverKeepsItsKeys() throws {
    let left = try #require(HotKeyAction.layoutLeftHalf.defaultHotKey)
    let next = try #require(HotKeyAction.layoutNextDisplay.defaultHotKey)
    #expect(HotKeyAction.layoutLeftHalf.yieldsToVoiceOver(left))
    #expect(!HotKeyAction.layoutNextDisplay.yieldsToVoiceOver(next))
    #expect(!HotKeyAction.clipboard.yieldsToVoiceOver(controlOptionC))
    let shifted = HotKey(
      keyCode: UInt32(kVK_ANSI_C), modifiers: UInt32(controlKey | optionKey | shiftKey))
    #expect(!HotKeyAction.layoutCenter.yieldsToVoiceOver(shifted))
    let yielding = HotKeyAction.windowLayoutActions.filter { action in
      action.defaultHotKey.map(action.yieldsToVoiceOver) == true
    }
    #expect(yielding.count == 16)
  }

  @Test func otherWindowManagers() {
    #expect(WindowLayout.otherManagerRunning(in: ["com.apple.finder", "com.knollsoft.Rectangle"]))
    #expect(WindowLayout.otherManagerRunning(in: [nil, "com.crowdcafe.windowmagnet"]))
    #expect(!WindowLayout.otherManagerRunning(in: ["com.apple.finder", nil]))
  }

  /// 还原的记账：没动过接着用最早那一次之前的框、手动挪过重记、还原成了才忘掉、App 退了扔掉、最多 64 扇
  @Test func restoreBookkeeping() {
    var restores = WindowRestores<Int>()
    let original = CGRect(x: 100, y: 100, width: 600, height: 400)
    let left = CGRect(x: 0, y: 25, width: 720, height: 800)
    let right = CGRect(x: 720, y: 25, width: 720, height: 800)
    // 第一次摆：之前的框就是现在的
    #expect(restores.before(1, current: original) == original)
    restores.record(1, owner: 10, before: original, placed: left, asked: left.size)
    // 没动过再摆：接着用最早那一次之前的
    #expect(restores.before(1, current: left) == original)
    restores.record(1, owner: 10, before: original, placed: right, asked: right.size)
    #expect(restores.entries.count == 1)
    // 手动挪过：从现在重记
    let dragged = CGRect(x: 300, y: 300, width: 720, height: 800)
    #expect(restores.before(1, current: dragged) == dragged)
    // 大小写不写：一样大不写；上次要的也是这么大、系统只少给 1 点的不写；要的换了（哪怕只差 1 点）、差得多的照写
    let short = CGRect(x: 0, y: 25, width: 720, height: 799)
    restores.record(1, owner: 10, before: original, placed: short, asked: left.size)
    #expect(!restores.needsResize(1, current: left, wanted: right))
    #expect(!restores.needsResize(1, current: short, wanted: right))
    #expect(
      restores.needsResize(
        1, current: short, wanted: CGRect(x: 720, y: 25, width: 721, height: 800)))
    #expect(restores.needsResize(2, current: short, wanted: right))
    let refused = CGRect(x: 0, y: 25, width: 900, height: 800)
    restores.record(1, owner: 10, before: original, placed: refused, asked: left.size)
    #expect(restores.needsResize(1, current: refused, wanted: right))
    // 只问不忘（没写成时能再按一次），成了才忘
    #expect(restores.saved(1) == original)
    #expect(restores.saved(1) == original)
    restores.forget(1)
    #expect(restores.saved(1) == nil)
    // App 退了的扔掉，别的留着
    restores.record(1, owner: 10, before: original, placed: left, asked: left.size)
    restores.record(2, owner: 20, before: original, placed: right, asked: right.size)
    restores.forget { $0 == 10 }
    #expect(restores.entries.map(\.window) == [2])
    // 上限：扔最早摆的；又摆一次的挪到最后
    restores.forgetAll()
    for window in 0..<WindowRestores<Int>.limit {
      restores.record(window, owner: 1, before: original, placed: left, asked: left.size)
    }
    restores.record(0, owner: 1, before: original, placed: right, asked: right.size)
    restores.record(1000, owner: 1, before: original, placed: right, asked: right.size)
    #expect(restores.entries.count == WindowRestores<Int>.limit)
    #expect(restores.entries.first?.window == 2 && restores.entries.last?.window == 1000)
    #expect(
      restores.entries.contains { $0.window == 0 } && !restores.entries.contains { $0.window == 1 })
  }
}
