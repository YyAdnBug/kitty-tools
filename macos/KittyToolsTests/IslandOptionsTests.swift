// 刘海岛照 Alcove 能调的几样（2026-11-17 第 4 批）：提示停多久的三档、正在用放歌的 App 时不上耳朵、电量低时写还能用多久；
// 第 5 批日历：月历上有日程的日子、拒绝的也算、日历的颜色

import AppKit
import CoreGraphics
import Foundation
import SwiftUI
import Testing

@testable import KittyTools

@MainActor struct IslandOptionsTests {
  /// 双指往上推（手感 G2）：推到一半前 1:1、之后减半，最多 1；推过一半、或者推得够快松手就收（轻轻一碰不算）；
  /// 往上走了 6 点以上、明显比横着多才开始跟；手速按最近 80 ms 算，停住再松手是 0
  @Test func pullFollowsFingers() {
    #expect(Island.pulled(0, travel: 40) == 0)
    #expect(Island.pulled(-5, travel: 40) == 0)
    #expect(Island.pulled(10, travel: 40) == 0.25)
    #expect(Island.pulled(20, travel: 40) == 0.5)
    #expect(Island.pulled(40, travel: 40) == 0.75)
    #expect(Island.pulled(500, travel: 40) == 1)
    #expect(Island.pullCommits(0.5, speed: 0))
    #expect(!Island.pullCommits(0.4, speed: 0))
    #expect(Island.pullCommits(0.2, speed: 700))
    #expect(!Island.pullCommits(0.05, speed: 2000))
    #expect(Island.startsPull(slide: 0, swipe: 6))
    #expect(!Island.startsPull(slide: 0, swipe: 5))
    #expect(!Island.startsPull(slide: 5, swipe: 6))
    #expect(!Island.startsPull(slide: 0, swipe: -10))
    let moving: [(time: CFTimeInterval, distance: CGFloat)] = [(1.0, 10), (1.04, 30)]
    #expect(abs(Island.pullSpeed(of: moving, at: 1.04) - 500) < 0.01)
    #expect(Island.pullSpeed(of: moving + [(1.14, 30)], at: 1.14) == 0)
  }

  /// 推着时形体往缩进刘海的样子靠：0 不变，1 就是收起的样子（左右居中、顶边不动、两侧的弧 0、底角 8）
  @Test func pulledShapeHeadsIntoTheNotch() {
    let open = IslandGeometry(
      frame: CGRect(x: 100, y: 0, width: 420, height: 150), ear: 24, bottom: 44, floor: .zero,
      contentTop: 37.5, capsule: false)
    let tucked = IslandGeometry.tucked(notchWidth: 212, notchHeight: 37.5)
    #expect(open.pulled(0, toward: tucked, canvas: 620) == open)
    let gone = open.pulled(1, toward: tucked, canvas: 620)
    #expect(gone.frame.size == tucked && gone.frame.midX == 310 && gone.frame.minY == 0)
    #expect(gone.ear == 0 && gone.bottom == 8)
    #expect(open.pulled(0.5, toward: tucked, canvas: 620).frame.height == (150 + tucked.height) / 2)
  }

  /// 只在刘海屏、岛开着时跟；推着时跟着变、过门槛那一下记下（触感），松手没推够回到 0（弹回）；推够了收起，
  /// 挂着的提醒算处理了；下一条出来前清掉推了几成
  @Test func pullOnlyWhenOpenOnNotch() {
    let notch = Island.Geometry.notch(width: 212, height: 37.5)
    let toast = Island.Content(title: "已复制截图", tone: .success, symbol: "circle", leading: .tone)
    #expect(!Island(showing: nil, geometry: notch).beginPull())
    #expect(!Island(showing: toast, geometry: .capsule(menuBar: 24)).beginPull())
    let island = Island(showing: toast, geometry: notch)
    island.shapeFrame = CGRect(x: 0, y: 0, width: 360, height: 76)
    #expect(island.beginPull() && island.isPulling)
    island.pull(to: 10)
    #expect(island.pull > 0 && island.pull < Island.pullCommit && !island.pullArmed)
    island.pull(to: 40)
    #expect(island.pull >= Island.pullCommit && island.pullArmed)
    island.pull(to: 10)
    #expect(!island.pullArmed)
    island.releasePull(speed: 0)
    #expect(!island.isPulling && island.pull == 0 && island.isOpen)

    var closed = false
    island.pin(
      "站起来活动一下", detail: nil, symbol: "alarm.fill", actions: [],
      owner: ReminderCenter.pinOwner
    ) { closed = true }
    #expect(island.beginPull())
    island.pull(to: 200)
    island.releasePull(speed: 0)
    #expect(closed && !island.isPulling)
    island.show("已复制截图", tone: .success)
    #expect(island.pull == 0)

    // 挂着一条提醒、上面盖着别的提示时推够松手：dismiss 换回挂着的那条（岛还开着），推了几成清回 0，它不是缩着的；
    // 真收的那次推了几成留着（内容带着它退场），下一次打开前才清
    island.pin(
      "站起来活动一下", detail: nil, symbol: "alarm.fill", actions: [],
      owner: ReminderCenter.pinOwner
    ) {}
    island.show("又一条", tone: .success)
    island.shapeFrame = CGRect(x: 0, y: 0, width: 360, height: 76)
    #expect(island.beginPull())
    island.pull(to: 200)
    island.releasePull(speed: 0)
    #expect(island.isOpen && island.content?.isPinned == true && island.pull == 0)
    #expect(island.beginPull())
    island.pull(to: 200)
    island.releasePull(speed: 0)
    #expect(island.content == nil && island.pull > 0)
    // 推上去收了以后点刘海打开那一张：从没推过开始，不是缩着、看不见的
    island.openBoard()
    #expect(island.isBoardOpen && island.pull == 0)
    // 推着的时候不要渐进模糊（形体每一帧都在变），松手弹回来再要
    island.isExpanded = true
    #expect(island.wantsBackdrop)
    #expect(island.beginPull())
    #expect(!island.wantsBackdrop)
    island.releasePull(speed: 0)
    #expect(island.wantsBackdrop)
  }

  /// 往下推着开（2026-12-10）：形体从开之前的样子（rest）长开——1 就是它（一点不跳）、0 是开好的样子，中间各样一起线性插
  @Test func pulledShapeGrowsFromRest() {
    let open = IslandGeometry(
      frame: CGRect(x: 100, y: 0, width: 420, height: 300), ear: 24, bottom: 44, floor: .zero,
      contentTop: 37.5, capsule: false)
    var rest = open
    rest.frame = CGRect(x: 194, y: 0, width: 232, height: 42.5)
    rest.ear = 10
    rest.bottom = 13
    #expect(open.pulled(0, toward: rest) == open)
    #expect(open.pulled(1, toward: rest) == rest)
    let half = open.pulled(0.5, toward: rest)
    #expect(half.frame.midX == 310 && half.frame.height == (300 + 42.5) / 2)
    #expect(half.ear == 17 && half.bottom == 28.5)
  }

  /// 往下推着开：刘海屏上没开着东西才跟（开着那一张 / 卡片时照旧是轮到下一个）；当场开出来、还是开之前的样子，跟着手指
  /// 往开好走（1:1 到一半），推过一半给触感；松手没推够收回去，推够了带一点弹地落到开着的样子。点刘海开同样是落到开着的
  /// 样子（不先缩一下），下一次打开前清掉「从哪长出来」。打开走 island、往上推没推够弹回来走 pop（2026-12-24 用户挑的）
  @Test func openPullFollowsFingersDown() {
    let notch = Island.Geometry.notch(width: 212, height: 37.5)
    #expect(!Island(showing: nil, geometry: .capsule(menuBar: 24)).beginOpen())
    let toast = Island.Content(title: "已复制截图", tone: .success, symbol: "circle", leading: .tone)
    #expect(!Island(showing: toast, geometry: notch).beginOpen())

    let island = Island(showing: nil, geometry: notch)
    let peek = IslandGeometry(
      frame: CGRect(x: 186, y: 0, width: 228, height: 42.5), ear: 10, bottom: 13,
      floor: CGSize(width: 196, height: 31.5), contentTop: 37.5, capsule: false)
    island.shapeTarget = peek
    island.openHeight = 242.5
    #expect(island.beginOpen())
    #expect(island.isBoardOpen && island.isPulling && island.pull == 1 && island.pullRest == peek)
    // 开着那一张时往下推不再是跟手开（swipeDown 轮到下一个）
    #expect(!island.beginOpen())
    island.pull(to: 50)
    #expect(island.pull == 0.75 && !island.pullArmed)
    island.pull(to: 120)
    #expect(island.pull < 1 - Island.pullCommit && island.pullArmed)
    island.pull(to: 20)
    island.releasePull(speed: 0)
    #expect(!island.isBoardOpen && island.content == nil && !island.isPulling)

    #expect(island.beginOpen())
    island.pull(to: 150)
    island.releasePull(speed: 0)
    #expect(island.isBoardOpen && !island.isPulling && island.pull == 0)
    #expect(island.settling == .island)
    // 往上推一小半松手：弹回来，还是 pop
    island.shapeFrame = CGRect(x: 0, y: 0, width: 420, height: 242.5)
    #expect(island.beginPull())
    island.pull(to: 30)
    island.releasePull(speed: 0)
    #expect(island.isBoardOpen && island.pull == 0 && island.settling == .pop)
    // 往上推收起时朝缩进刘海的样子缩，不是朝开之前的样子
    #expect(island.beginPull() && island.pullRest == nil)
    island.pull(to: 200)
    island.releasePull(speed: 0)
    #expect(!island.isBoardOpen)

    // 点刘海开（openTop）：直接是落到开着的样子，不跟手
    island.openTop()
    #expect(island.isBoardOpen && !island.isPulling && island.pull == 0)
    #expect(island.settling == .island && island.pullRest == nil)
  }

  /// 打开时内容不许横着滑进来（2026-12-24 用户：「感觉最开始那个比现在右侧滑入丝滑点」；0.11.0 起 PullFade 那一层
  /// 空着时宽 0、停在正中，打开时带着里面的内容从右边滑到位）：真的 IslandView 放在屏幕外的窗口里，打开的头 0.3 秒里六个
  /// 快捷动作的圆底一直以画布正中左右对称（缩放、淡入不影响）。同步转事件循环、不 await：全量并跑时主线程会被别的测试占着，
  /// await 一次可能等几分钟，动画早放完了
  @Test func openingNeverSlidesSideways() throws {
    for open in [{ (island: Island) in island.openTop() }, { $0.toggleBoard() }] {
      let island = Island(
        showing: nil, geometry: .notch(width: 189, height: 32), peeking: true, showsHistory: false)
      island.boardActions = {
        HotKeyAction.islandShortcuts.map { Island.Action($0.titleResource, symbol: $0.symbol) {} }
      }
      let window = NSWindow(
        contentRect: NSRect(
          origin: NSPoint(x: -20000, y: -20000), size: island.geometry.windowSize),
        styleMask: [.borderless], backing: .buffered, defer: false)
      window.isReleasedWhenClosed = false
      let host = NSHostingView(rootView: IslandView(island: island))
      host.sizingOptions = []
      window.contentView = host
      window.orderFront(nil)
      defer { window.orderOut(nil) }
      RunLoop.main.run(until: .now + 0.2)
      let root = try #require(host.layer)
      open(island)
      var sampled = 0
      for _ in 0..<20 {
        RunLoop.main.run(until: .now + 0.015)
        let dots = Self.squares(in: root, of: root)
        if dots.count == island.quickActions.count {
          sampled += 1
          let middle = dots.reduce(0, +) / CGFloat(dots.count)
          #expect(abs(middle - Island.canvasWidth / 2) < 1)
        }
      }
      #expect(sampled > 5, "没量到打开的过程")
    }
  }

  /// 图层树里快捷动作那几个 36 pt 圆底（出场时缩到 0.9）的中心 x
  private static func squares(in layer: CALayer, of root: CALayer) -> [CGFloat] {
    guard let inner = layer.sublayers, !inner.isEmpty else {
      let frame = layer.convert(layer.bounds, to: root)
      return abs(frame.width - frame.height) < 0.5 && (31...38).contains(frame.width)
        ? [frame.midX] : []
    }
    return inner.flatMap { squares(in: $0, of: root) }
  }

  @Test func dwellLengthScales() {
    #expect(Island.DwellLength.standard.scale == 1)
    #expect(Island.DwellLength.short.scale < 1 && Island.DwellLength.long.scale > 1)
    // 偏好里存的是 rawValue
    #expect(Island.DwellLength(rawValue: "long") == .long)
  }

  /// 一条提示停多久（产品体检 D4）：出错 6 秒（原来不带按钮 3）、带说明的警告 4（原来 2）；别的照旧
  @Test func errorsAndExplainedWarningsStayLonger() {
    #expect(Island.dwell(tone: .error, hasDetail: false, hasActions: false) == 6)
    #expect(Island.dwell(tone: .error, hasDetail: true, hasActions: true) == 6)
    #expect(Island.dwell(tone: .warning, hasDetail: true, hasActions: false) == 4)
    #expect(Island.dwell(tone: .warning, hasDetail: false, hasActions: false) == 1.4)
    #expect(Island.dwell(tone: .warning, hasDetail: true, hasActions: true) == 6)
    #expect(Island.dwell(tone: .success, hasDetail: true, hasActions: false) == 2)
    #expect(Island.dwell(tone: .info, hasDetail: false, hasActions: false) == 1.4)
    #expect(Island.dwell(tone: .progress, hasDetail: false, hasActions: false) == 60)
  }

  @Test func sourceAppIsRecognizedByParent() {
    let music = NowPlayingSnapshot(
      bundleID: "com.apple.Music", parentBundleID: nil, appName: "音乐", title: "t", artist: nil,
      album: nil, duration: nil, elapsed: nil, timestamp: nil, rate: 1, isPlaying: true,
      canPrevious: true, canNext: true, canSeek: true, shuffle: nil, repeatMode: nil,
      artworkID: nil, artwork: nil)
    #expect(NowPlaying.isSource("com.apple.Music", of: music))
    #expect(!NowPlaying.isSource("com.apple.Safari", of: music))
    #expect(!NowPlaying.isSource(nil, of: music))
    // 浏览器里的视频：报的是 WebKit 的进程，按上级 App 认
    var video = music
    video.bundleID = "com.apple.WebKit.GPU"
    video.parentBundleID = "com.apple.Safari"
    #expect(NowPlaying.isSource("com.apple.Safari", of: video))
  }

  @Test func lowBatteryShowsMinutesLeft() {
    let known = SystemNotices.powerLevel(plugged: false, percent: 9, low: true, minutes: 25)
    #expect(known.title == "还能用约 25 分钟")
    #expect(known.wing > Island.levelWing)
    #expect(SystemNotices.powerLevel(plugged: false, percent: 9, low: true).title == "电量低")
    // 别的电源提示宽度照旧
    #expect(
      SystemNotices.powerLevel(plugged: true, percent: 50, low: false).wing == Island.levelWing)
  }

  /// 刘海左边放得下名字（issue #64 排查时：英文的「Brightness」「Connected」原来定死 90，伸进刘海底下）。中文的音量、静音、
  /// 亮度、耳机照旧 90；名字长的照名字加宽：前边距 11 + 符号框 22 + 6 + 名字，离刘海还留 8
  @Test func levelWingsFitTheirNames() {
    let short: [Island.Level] = [
      .init(kind: .volume, fraction: 0.5), .init(kind: .volume, fraction: 0.5, muted: true),
      .init(kind: .brightness, fraction: 0.5),
      .init(kind: .device, fraction: -1, glyph: "airpodspro"),
    ]
    for level in short { #expect(level.wing == Island.levelWing, "\(level.kind)") }
    let font = NSFont.systemFont(ofSize: 13, weight: .semibold)
    for name in ["Connected", "Brightness"] {
      let level = Island.Level(kind: .device, fraction: -1, glyph: "headphones", caption: name)
      let width = (name as NSString).size(withAttributes: [.font: font]).width
      #expect(level.wing >= 11 + 22 + 6 + width + 8, "\(name)")
    }
  }

  static let tokyo: Calendar = {
    var calendar = Calendar(identifier: .gregorian)
    calendar.timeZone = TimeZone(identifier: "Asia/Tokyo")!
    return calendar
  }()

  static func date(_ text: String) -> Date { try! Date(text, strategy: .iso8601) }

  @Test func busyDaysCoverMultiDayEventsWithinMonth() throws {
    let month = try #require(
      Self.tokyo.dateInterval(of: .month, for: Self.date("2026-11-17T12:00:00+09:00")))
    let entries = [
      // 普通的一条
      NextEvent.Entry(
        id: "a", title: "周会", start: Self.date("2026-11-03T10:00:00+09:00"),
        end: Self.date("2026-11-03T11:00:00+09:00")),
      // 全天两天（结束在零点整：不算到第三天）
      NextEvent.Entry(
        id: "b", title: "出差", start: Self.date("2026-11-20T00:00:00+09:00"),
        end: Self.date("2026-11-22T00:00:00+09:00"), isAllDay: true),
      // 从上个月跨进来
      NextEvent.Entry(
        id: "c", title: "假期", start: Self.date("2026-10-30T09:00:00+09:00"),
        end: Self.date("2026-11-01T18:00:00+09:00")),
      // 拒绝了的
      NextEvent.Entry(
        id: "d", title: "拒了", start: Self.date("2026-11-25T10:00:00+09:00"),
        end: Self.date("2026-11-25T11:00:00+09:00"), declined: true),
    ]
    #expect(NextEvent.busyDays(entries, month: month, calendar: Self.tokyo) == [1, 3, 20, 21])
    #expect(
      NextEvent.busyDays(entries, month: month, declined: true, calendar: Self.tokyo)
        == [1, 3, 20, 21, 25])
  }

  @Test func declinedAndColorsFollowSettings() {
    let now = Self.date("2026-11-17T09:00:00+09:00")
    let declined = NextEvent.Entry(
      id: "d", title: "拒了", start: now.addingTimeInterval(600), end: now.addingTimeInterval(1200),
      declined: true, color: CGColor(red: 1, green: 0, blue: 0, alpha: 1))
    #expect(NextEvent.pick([declined], now: now) == nil)
    #expect(NextEvent.pick([declined], now: now, declined: true) == declined)
    #expect(NextEvent.today([declined], now: now).items.isEmpty)
    let shown = NextEvent.today([declined], now: now, declined: true, colored: true)
    #expect(shown.items.first?.color == declined.color)
    #expect(NextEvent.today([declined], now: now, declined: true).items.first?.color == nil)
    // 耳朵上的日历符号用日历的颜色
    let activity = NextEvent.activity(declined, join: { _ in }, openCalendar: {}, colored: true)
    #expect(activity.color != nil)
    #expect(NextEvent.activity(declined, join: { _ in }, openCalendar: {}).color == nil)
  }

  /// 同一条提醒跟着指针往返：窗口挪了，内容、按钮和命中范围也要当场换成目标屏的排法，不靠悬停刷新。
  @Test func pinnedReminderChangesShapeAcrossScreens() throws {
    let notch = Island.Geometry.notch(width: 188, height: 32)
    let capsule = Island.Geometry.capsule(menuBar: 21)
    let island = Island(showing: nil, geometry: notch)
    island.pin(
      "喝水", detail: nil, symbol: "alarm.fill",
      actions: [Island.Action("知道了") {}, Island.Action("稍后 5 分钟") {}],
      owner: ReminderCenter.pinOwner
    ) {}
    let panel = island.makeWindow()
    defer { panel.close() }
    let container = try #require(panel.contentView)
    for geometry in [notch, capsule, notch, capsule, notch] {
      island.geometry = geometry
      panel.setFrame(CGRect(origin: .zero, size: geometry.windowSize), display: false)
      container.layoutSubtreeIfNeeded()
      let shape = try #require(island.shapeTarget)
      #expect(shape.capsule == (geometry == capsule))
      #expect(shape.contentTop == (geometry == capsule ? 2 : 32))
      #expect(island.shapeFrame == shape.frame)
      #expect(shape.frame.maxY >= shape.contentTop + Island.chin)
    }
  }

  /// issue #64：音量 / 亮度旁边的百分比那一格放得下最宽的「100%」，0–99% 都和它一样宽（换数不挪位置）。三处用的字体各量一遍：
  /// 刘海两边 11 semibold（原来定死 30，「100%」要 32.9，被截成「10…」）、没刘海的那一行 12 semibold、播放卡片的音量 11 regular
  @Test func percentColumnHoldsHundred() {
    let fonts: [(CGFloat, Font.Weight, NSFont.Weight)] = [
      (11, .semibold, .semibold), (12, .semibold, .semibold), (11, .regular, .regular),
    ]
    for (size, weight, appKit) in fonts {
      let font = Font.system(size: size, weight: weight).monospacedDigit()
      let measure = { (fraction: Double) in
        NSHostingView(rootView: IslandPercent(fraction: fraction, font: font)).fittingSize.width
      }
      let hundred = ("100%" as NSString).size(withAttributes: [
        .font: NSFont.monospacedDigitSystemFont(ofSize: size, weight: appKit)
      ]).width
      #expect(measure(1) >= hundred, "\(size) \(appKit.rawValue)")
      for fraction in [0, 0.08, 0.99] { #expect(measure(fraction) == measure(1), "\(fraction)") }
    }
  }
}

/// 最后一批（2026-11-18）：全屏时藏起的认法（数是用户在场把 Safari 全屏时探针记的）、正在播放的颜色样式
@MainActor struct IslandFullScreenTests {
  // 1710 × 1112 的刘海屏，刘海那一条 38
  static let screen = CGRect(x: 0, y: 0, width: 1710, height: 1112)
  static let dock = IslandFullScreen.Window(pid: 1, layer: 20, frame: screen, isDock: true)
  static let menu = IslandFullScreen.Window(
    pid: 2, layer: 24, frame: CGRect(x: 0, y: 0, width: 1710, height: 38), isDock: false)

  static func window(_ frame: CGRect, pid: pid_t = 99) -> IslandFullScreen.Window {
    IslandFullScreen.Window(pid: pid, layer: 0, frame: frame, isDock: false)
  }

  @Test func fullScreenWindowWithoutDock() {
    // 全屏：从刘海下沿到底、和屏一样宽，程序坞不在（菜单栏那一层照样在）
    let full = Self.window(CGRect(x: 0, y: 38, width: 1710, height: 1074))
    #expect(
      IslandFullScreen.isFullScreen([Self.menu, full], screen: Self.screen, top: 38, front: 99))
    // 别的 App 全屏、前台不是它：不算
    #expect(
      !IslandFullScreen.isFullScreen([Self.menu, full], screen: Self.screen, top: 38, front: 7))
  }

  /// 两个 App 分屏全屏（对标排查，2026-12-25）：没有一扇和屏一样宽，横着拼起来铺满就算；窗口位置按常理推的，真机没量过
  @Test func splitViewIsFullScreen() {
    func isFull(_ windows: [IslandFullScreen.Window], front: pid_t = 99) -> Bool {
      IslandFullScreen.isFullScreen(
        [Self.menu] + windows, screen: Self.screen, top: 38, front: front)
    }
    let left = Self.window(CGRect(x: 0, y: 38, width: 850, height: 1074))
    let right = Self.window(CGRect(x: 860, y: 38, width: 850, height: 1074), pid: 7)
    // 前台是哪一边都算；列表的先后不管；同一个 App 的两扇也算
    #expect(isFull([left, right]) && isFull([right, left], front: 7))
    #expect(isFull([left, Self.window(right.frame)]))
    // 前台两边都不是、程序坞在、只有半边、中间空一大块、够不到屏幕底：不算
    #expect(!isFull([left, right], front: 5))
    #expect(!isFull([Self.dock, left, right]))
    #expect(!isFull([left]) && !isFull([right], front: 7))
    #expect(!isFull([left, Self.window(CGRect(x: 1000, y: 38, width: 710, height: 1074))]))
    #expect(!isFull([left, Self.window(CGRect(x: 860, y: 38, width: 850, height: 900))]))
    // 别的 App 铺满整屏、前台只有一扇细长的：照旧不算
    let full = Self.window(CGRect(x: 0, y: 38, width: 1710, height: 1074), pid: 7)
    #expect(!isFull([left, full]))
  }

  @Test func maximizedOrNormalWindowIsNotFullScreen() {
    // 放大：一样宽、到程序坞上沿为止，程序坞在
    let zoomed = Self.window(CGRect(x: 0, y: 38, width: 1710, height: 991))
    #expect(
      !IslandFullScreen.isFullScreen(
        [Self.menu, Self.dock, zoomed], screen: Self.screen, top: 38, front: 99))
    // 普通窗口
    let normal = Self.window(CGRect(x: 150, y: 102, width: 1468, height: 815))
    #expect(
      !IslandFullScreen.isFullScreen([Self.menu, normal], screen: Self.screen, top: 38, front: 99))
    // 程序坞在、窗口却到底（退出全屏那一帧）：不算
    let exiting = Self.window(Self.screen)
    #expect(
      !IslandFullScreen.isFullScreen(
        [Self.menu, Self.dock, exiting], screen: Self.screen, top: 38, front: 99))
  }

  @Test func dockOnAnotherScreenMeansUnknown() {
    // 外接屏是主屏、程序坞在它上面：刘海屏上铺满的窗口和全屏一个样子，一律不算（评审）
    let elsewhere = IslandFullScreen.Window(
      pid: 1, layer: 20, frame: CGRect(x: 1710, y: 0, width: 2560, height: 1440), isDock: true)
    let filled = Self.window(CGRect(x: 0, y: 38, width: 1710, height: 1074))
    #expect(
      !IslandFullScreen.isFullScreen(
        [Self.menu, elsewhere, filled], screen: Self.screen, top: 38, front: 99))
  }

  /// issue #120 报告人的机器：1512 × 982 的刘海屏，安全区 32
  static let reported = CGRect(x: 0, y: 0, width: 1512, height: 982)

  /// 窗口列表里原样的一扇
  static func raw(_ frame: CGRect, layer: Int = 0, pid: pid_t = 99, name: String? = "Kettu")
    -> [String: Any]
  {
    var info: [String: Any] = [
      kCGWindowBounds as String: frame.dictionaryRepresentation,
      kCGWindowLayer as String: layer, kCGWindowOwnerPID as String: pid,
    ]
    info[kCGWindowOwnerName as String] = name
    return info
  }

  /// 从系统给的原样到结论，前台是 99，程序坞的进程是 500
  static func isFull(
    _ windows: [[String: Any]], desktop: Bool? = nil, dock: Set<pid_t> = [500], front: pid_t? = 99
  ) -> Bool {
    let menu = raw(
      CGRect(x: 0, y: 0, width: 1512, height: 33), layer: 24, pid: 400, name: "Window Server")
    return IslandFullScreen.isFullScreen(
      desktop: desktop, info: [menu] + windows, dock: dock, screen: reported, top: 32, front: front)
  }

  /// issue #120：问不到桌面、只看窗口时，程序坞按进程号认。放大的窗口从 33 到屏幕底，简体中文系统上程序坞那扇窗口的
  /// 名字是「程序坞」
  @Test func dockIsKnownByProcessNotName() {
    let screen = Self.reported
    func isFull(_ windows: [[String: Any]], dock: Set<pid_t> = [500]) -> Bool {
      Self.isFull(windows, dock: dock)
    }
    let filled = Self.raw(CGRect(x: 0, y: 33, width: 1512, height: 949))
    // 程序坞在屏上：叫什么名字、有没有名字都认得，放大到底的不算全屏；它在别的屏上也一样
    for name in ["程序坞", "Dock", nil] {
      #expect(
        !isFull([Self.raw(screen, layer: 20, pid: 500, name: name), filled]), "\(name ?? "nil")")
    }
    let elsewhere = CGRect(x: 1512, y: 0, width: 2560, height: 1440)
    #expect(!isFull([Self.raw(elsewhere, layer: 20, pid: 500, name: "程序坞"), filled]))
    // 真全屏：程序坞不在屏上
    #expect(isFull([filled]))
    // 名字一样、不是它的进程；是它的进程、不是程序坞那一层（墙纸这类）：都不当成程序坞在
    #expect(isFull([Self.raw(screen, layer: 20, pid: 7, name: "Dock"), filled]))
    #expect(isFull([Self.raw(screen, layer: -2_147_483_624, pid: 500, name: "程序坞"), filled]))
    // 程序坞重新打开、换了进程号：按新的认
    let reopened = Self.raw(screen, layer: 20, pid: 501, name: "程序坞")
    #expect(!isFull([reopened, filled], dock: [501]))
    // 问不到程序坞的进程（正在重新打开）：不算全屏
    #expect(!isFull([filled], dock: []))
    // 左右分屏全屏照样算；程序坞在的时候（两扇各半铺在桌面上）不算
    let halves = [
      Self.raw(CGRect(x: 0, y: 33, width: 750, height: 949)),
      Self.raw(CGRect(x: 762, y: 33, width: 750, height: 949), pid: 7),
    ]
    #expect(isFull(halves))
    #expect(!isFull([Self.raw(screen, layer: 20, pid: 500, name: "程序坞")] + halves))
    // 离屏幕底还有一截的普通窗口：不算
    #expect(!isFull([Self.raw(CGRect(x: 0, y: 33, width: 1512, height: 900))]))
  }

  /// issue #120 的另一半：先信桌面是哪一种，窗口只在普通桌面上认「自己铺满整块屏」的
  @Test func desktopKindDecidesFirst() {
    let dock = Self.raw(Self.reported, layer: 20, pid: 500, name: "程序坞")
    // 程序坞自动隐藏（不在屏上），窗口放大到底：普通桌面上不算全屏；左右各半铺到底的也不算
    let filled = Self.raw(CGRect(x: 0, y: 33, width: 1512, height: 949))
    let halves = [
      Self.raw(CGRect(x: 0, y: 33, width: 756, height: 949)),
      Self.raw(CGRect(x: 756, y: 33, width: 756, height: 949), pid: 7),
    ]
    #expect(!Self.isFull([filled], desktop: false))
    #expect(!Self.isFull(halves, desktop: false))
    // 全屏的桌面：窗口长什么样、程序坞在不在（推到屏幕边叫出来、在别的屏上）、前台是谁都不管
    #expect(Self.isFull([filled], desktop: true))
    #expect(Self.isFull([dock], desktop: true, front: 7))
    #expect(Self.isFull([], desktop: true, dock: [], front: nil))
    // 普通桌面上自己铺满整块屏的（游戏、播放器），刘海那一条也盖住了：算；程序坞还在、前台不是它：不算
    let game = Self.raw(Self.reported)
    #expect(Self.isFull([game], desktop: false))
    #expect(!Self.isFull([dock, game], desktop: false))
    #expect(!Self.isFull([game], desktop: false, front: 7))
    // 认不出桌面：退回只看窗口，和原来一样
    #expect(Self.isFull([filled], desktop: nil) && !Self.isFull([dock, filled], desktop: nil))
    #expect(!Self.isFull([filled], desktop: nil, front: nil))
  }

  /// 进出一次全屏的五帧（2026-12-28 本机 27.3 量的，1710 × 1112）：进去时系统先报普通桌面、窗口已经盖满整屏，出来时全屏的桌面多留
  /// 约半秒、程序坞已经在了。中间只翻一次，不来回闪
  @Test func enteringAndLeavingFullScreenFlipsOnce() {
    let dock = Self.raw(Self.screen, layer: 20, pid: 500, name: "Dock")
    let below = Self.raw(CGRect(x: 0, y: 38, width: 1710, height: 1074))
    let whole = Self.raw(Self.screen)
    let plain: [String: Any] = ["ManagedSpaceID": 1, "id64": 1, "type": 0, "uuid": ""]
    // 全屏的桌面比普通的多几个键
    let full: [String: Any] = [
      "ManagedSpaceID": 9, "id64": 9, "type": 4, "uuid": "A", "pid": 99, "fs_wid": 7,
      "TileLayoutManager": ["TileSpaces": [["type": 6]]], "WallSpace": ["type": 6],
    ]
    let frames: [([String: Any], [[String: Any]])] = [
      (plain, [dock]), (plain, [below, whole]), (full, [below]), (full, [dock, whole]),
      (plain, [dock]),
    ]
    let result = frames.map { current, windows in
      IslandFullScreen.isFullScreen(
        desktop: WindowServer.isFullScreenDesktop(
          [["Display Identifier": "37D8", "Current Space": current]], display: "37D8", screens: 1),
        info: windows, dock: [500], screen: Self.screen, top: 37.5, front: 99)
    }
    #expect(result == [false, true, true, true, false])
  }

  /// 接口给的东西 → 这块屏是不是全屏的桌面（issue #120）
  @Test func managedDesktopsAreReadDefensively() {
    let own = "37D8832A-2D66-02CA-B9F7-8F30A301B230"
    let other = "0F0E0D0C-0000-0000-0000-000000000001"
    func entry(_ name: String, _ type: Any?) -> [String: Any] {
      var current: [String: Any] = ["ManagedSpaceID": 3]
      current["type"] = type
      return ["Display Identifier": name, "Current Space": current, "Spaces": [current]]
    }
    func read(_ list: Any?, screens: Int = 1) -> Bool? {
      WindowServer.isFullScreenDesktop(list, display: own, screens: screens)
    }
    // 普通桌面、全屏的桌面（NSNumber 和 Int 都认），编号大小写不管
    #expect(read([entry(own, 0)]) == false)
    #expect(read([entry(own, NSNumber(value: 4))]) == true)
    #expect(read([entry(own.lowercased(), 4)]) == true)
    // 多屏：只看这一块的
    #expect(read([entry(other, 4), entry(own, 0)], screens: 2) == false)
    #expect(read([entry(other, 0), entry(own, 4)], screens: 2) == true)
    #expect(read([entry(other, 4)], screens: 2) == nil)
    // 「显示器具有单独的空间」关着：几块屏共用「Main」。全屏的说不出是哪一块，退回看窗口
    #expect(read([entry("Main", 0)], screens: 2) == false)
    #expect(read([entry("Main", 4)], screens: 1) == true)
    #expect(read([entry("Main", 4)], screens: 2) == nil)
    // 不认得的种类、缺字段、类型不对、什么都没给：认不出，不崩
    #expect(read([entry(own, 2)]) == nil && read([entry(own, "4")]) == nil)
    #expect(read([entry(own, nil)]) == nil && read([["Display Identifier": own]]) == nil)
    #expect(read([["Display Identifier": own, "Current Space": "x"]]) == nil)
    #expect(read([["Display Identifier": 7, "Current Space": ["type": 4]]]) == nil)
    #expect(read(nil) == nil && read([Any]()) == nil && read("x") == nil && read([1, "x"]) == nil)
    // 坏的一项不连累好的
    #expect(read([1, entry(own, 4)]) == true)
    // 自己那一项坏了，不拿「Main」凑数
    #expect(read([entry(own, nil), entry("Main", 4)]) == nil)
  }

  @Test func pinnedReminderNeverHidesInFullScreen() {
    let notch = CGRect(x: 0, y: 0, width: 1710, height: 1112)
    let external = CGRect(x: 1710, y: 0, width: 2560, height: 1440)
    func hides(
      on screen: CGRect?, _ full: [CGRect], board: Bool = false, level: Bool = false,
      pinned: Bool = false
    ) -> Bool {
      Island.hides(screen: screen, fullScreens: full, board: board, level: level, pinned: pinned)
    }
    // 岛所在的那块屏全屏：平时藏——刘海屏、没有刘海的屏都一样（产品体检 D4：原来只认刘海屏）
    #expect(hides(on: notch, [notch]))
    #expect(hides(on: external, [external]))
    // 挂着提醒（边框亮着时能关它的只有岛上那张卡，issue #51）、那一张、音量 / 亮度提示：照常
    #expect(!hides(on: notch, [notch], pinned: true))
    #expect(!hides(on: notch, [notch], board: true))
    #expect(!hides(on: notch, [notch], level: true))
    // 摆在没全屏的屏上、哪块都没全屏、窗口还没上屏：照常
    #expect(!hides(on: external, [notch]))
    #expect(!hides(on: notch, []))
    #expect(!hides(on: nil, [notch]))
  }

  @Test func lostSpaceNeedsWindowServerToSayOff() {
    // 窗口以为排在屏上、窗口服务器的在屏列表里没有它：掉出了当前桌面（issue #55）
    #expect(IslandFullScreen.lostSpace(visible: true, onScreen: false, hasScreens: true))
    // 在列表里、没排上去、问不到、屏都没了：都不算
    #expect(!IslandFullScreen.lostSpace(visible: true, onScreen: true, hasScreens: true))
    #expect(!IslandFullScreen.lostSpace(visible: false, onScreen: false, hasScreens: true))
    #expect(!IslandFullScreen.lostSpace(visible: true, onScreen: nil, hasScreens: true))
    #expect(!IslandFullScreen.lostSpace(visible: true, onScreen: false, hasScreens: false))
  }

  @Test func onScreenListSeesTransparentPanel() async throws {
    // 读窗口列表的那一下认得出本进程的窗口：透明度 0、摆在所有屏外面的面板（看不见、不当 key），排上去就在、没排上去不在。
    // 排上去要等这一拍事件循环走完才交给窗口服务器（正式代码 0.3 s 后才查）：让出一会儿再看
    let panel = NSPanel(
      contentRect: CGRect(x: -20000, y: -20000, width: 40, height: 40),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    panel.collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
    panel.alphaValue = 0
    panel.ignoresMouseEvents = true
    #expect(IslandFullScreen.isOnScreen(panel.windowNumber) == false)
    panel.orderFrontRegardless()
    try await Task.sleep(for: .milliseconds(100))
    #expect(IslandFullScreen.isOnScreen(panel.windowNumber) == true)
    panel.orderOut(nil)
    #expect(IslandFullScreen.isOnScreen(0) == nil)
  }

  @Test func lightPlatesGetDarkInk() {
    #expect(IslandLeading.ink(on: NSColor(srgbRed: 1, green: 0.85, blue: 0.1, alpha: 1)) != .white)
    #expect(
      IslandLeading.ink(on: NSColor(srgbRed: 0.35, green: 0.34, blue: 0.84, alpha: 1)) == .white)
  }

  @Test func mediaColorStyles() {
    let art = NSColor.systemTeal
    #expect(NowPlaying.tint(artwork: art, style: .artwork) == art)
    #expect(NowPlaying.tint(artwork: art, style: .accent) == nil)
    #expect(NowPlaying.tint(artwork: art, style: .white) == .white)
  }
}
