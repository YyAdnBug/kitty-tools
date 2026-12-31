// 菜单栏收纳（插件，2026-12-09）的纯函数：三段名单的存取（导入的文件是不可信输入）、新出现的 App 归哪段、这一刻放行哪些、
// 小箭头点一下到哪一步、别的收纳工具和「应用程序」文件夹的判断。执行层（白名单、小箭头、辅助功能）不测：会真的改菜单栏。

import AppKit
import CoreGraphics
import Foundation
import Testing

@testable import KittyTools

struct MenuBarSectionsTests {
  private let own = "com.yy.kitty-tools.native"

  @Test func runningSnapshotsOnlyReportNewProcesses() {
    var processes = MenuBarItems.Processes()
    func candidate(_ pid: pid_t, _ bundle: String = "example.app") -> MenuBarItems.Candidate {
      .init(bundleID: bundle, name: "App", pid: pid, path: "")
    }
    func app(_ pid: pid_t) -> MenuBarItems.App {
      .init(bundleID: "example.app", name: "App", pid: pid, count: 1, outsideApplications: false)
    }
    _ = processes.update([candidate(1)])
    let order = MenuBarItems.scanOrder(
      [
        candidate(2), candidate(3, "com.apple.controlcenter"), candidate(1),
        candidate(4, "slow.app"),
      ],
      known: [app(1)])
    #expect(order.map(\.pid) == [3, 1, 2, 4])
    #expect(processes.update([candidate(1)]).isEmpty)
    #expect(processes.update([candidate(1), candidate(2)]).map(\.pid) == [2])
    #expect(processes.current([app(1), app(2)]) == [app(1)])
    #expect(processes.update([candidate(2)]).isEmpty)
    #expect(processes.current([app(1), app(2)]) == [app(2)])
    #expect(processes.update([candidate(2, "other.app")]).count == 1)
    #expect(processes.current([app(2)]).isEmpty)
    #expect(processes.update([candidate(3)]).map(\.pid) == [3])
    _ = processes.update([])
    #expect(!processes.contains(app(3)))
  }

  @Test func watchesOnlyEnabledMenuBarGestures() {
    let drag = MenuBarReveal.eventMask(
      hover: false, click: false, scroll: false, systemZone: false, commandDrag: true)
    #expect(drag == [.leftMouseDown, .leftMouseUp])
    let release = MenuBarReveal.eventMask(
      hover: false, click: false, scroll: false, systemZone: true, commandDrag: false)
    #expect(release == .mouseMoved)
    let gestures = MenuBarReveal.eventMask(
      hover: true, click: true, scroll: true, systemZone: false, commandDrag: false)
    #expect(gestures == [.leftMouseDown, .mouseMoved, .scrollWheel])
  }

  @Test func systemZoneSkipsInterleavedIcons() {
    let strip = CGRect(x: 0, y: 0, width: 800, height: 24)
    let system = [
      CGRect(x: 610, y: 0, width: 24, height: 24), CGRect(x: 730, y: 0, width: 70, height: 24),
    ]
    let others = [
      CGRect(x: 650, y: 2, width: 24, height: 20), CGRect(x: 748, y: 900, width: 24, height: 24),
    ]
    func releases(_ x: CGFloat) -> Bool {
      MenuBarSections.shouldRelease(
        at: CGPoint(x: x, y: 1), strip: strip, system: system, others: others)
    }
    #expect(!releases(600))
    #expect(releases(620))
    #expect(!releases(660))
    #expect(releases(750))
  }

  @Test func menuPrivacyAppliesToOldEntriesAndPaths() {
    let menus = [
      "example.app#0": [["Show"]], "example.secret#1": [["Private"]],
      "com.apple.controlcenter#0": [["Network"]], "bad": [["Item"]],
    ]
    #expect(
      MenuBarSections.permittedMenus(menus, enabled: true, excluded: ["example.secret"]) == [
        "example.app#0": [["Show"]]
      ])
    #expect(MenuBarSections.permittedMenus(menus, enabled: false, excluded: []).isEmpty)
    #expect(MenuBarSections.cleanMenu([["Show\u{1F}Private"]]).isEmpty)
  }

  @Test @MainActor func panelNeedsAccessBeforeSearch() {
    let model = MenuBarPanelModel()
    model.emptyState = .needsAccess
    model.startSearch()
    #expect(model.query == nil)
    model.emptyState = .loading
    model.startSearch()
    #expect(model.query == "")
  }

  /// #97 借位前后要能按编号读到屏外窗口。只用自己的无边框面板，不碰系统菜单栏。
  @Test @MainActor func readsOffscreenWindowByID() async throws {
    let panel = NSPanel(
      contentRect: NSRect(x: -40_000, y: -40_000, width: 100, height: 100),
      styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
    panel.animationBehavior = .none
    panel.ignoresMouseEvents = true
    panel.alphaValue = 0.01
    panel.orderFrontRegardless()
    defer { panel.orderOut(nil) }
    let id = try #require(CGWindowID(exactly: panel.windowNumber))
    for _ in 0..<20 {
      if MenuBarMover.frame(of: id)?.size == panel.frame.size { break }
      try await Task.sleep(for: .milliseconds(20))
    }
    let frame = try #require(MenuBarMover.frame(of: id))
    #expect(frame.minX == panel.frame.minX)
    #expect(frame.size == panel.frame.size)
    #expect(MenuBarMover.frame(of: kCGNullWindowID) == nil)
  }

  @Test @MainActor func controlCenterIconsUseTheirOwnLabelsAndSymbols() throws {
    let battery = try #require(
      MenuBarItems.Extra.resolve(identifier: "com.apple.menuextra.battery", label: nil))
    let wifi = try #require(
      MenuBarItems.Extra.resolve(identifier: "com.apple.menuextra.wifi", label: nil))
    let icon = MenuBarTidy.Icon(
      id: "com.apple.controlcenter#2", bundle: "com.apple.controlcenter", index: 2, pid: -1,
      name: "控制中心", section: .hidden, notched: false, count: 4, extra: battery)
    #expect(icon.label == "电池")
    #expect(wifi.name == "Wi-Fi")
    #expect(battery.symbol != wifi.symbol)
    let rows = MenuBarSearch.iconRows(
      [(icon.id, icon.label), ("com.apple.controlcenter#1", wifi.name)], paths: [:],
      resources: [icon.id: try #require(battery.resource)])
    #expect(MenuBarSearch.matched(rows, query: "battery").first?.target == icon.id)
    #expect(MenuBarSearch.matched(rows, query: "wifi").first?.target == "com.apple.controlcenter#1")
    #expect(MenuBarItems.Extra.resolve(identifier: nil, label: "电池，80%") == battery)
    #expect(MenuBarItems.Extra.resolve(identifier: nil, label: "Wi‑Fi, Connected") == wifi)
    #expect(MenuBarItems.Extra.resolve(identifier: nil, label: "  ") == nil)
    #expect(MenuBarItems.Extra.resolve(identifier: "unknown", label: "  听觉 ")?.name == "听觉")
    var other = icon
    other.extra = nil
    #expect(other.label == "控制中心 3")
    // 旧的写法 + 27.3 控制中心可执行文件里的全部 com.apple.menuextra.*（带连字符的，2026-12-21 读的）+ 天气
    for key in [
      "battery", "wifi", "bluetooth", "volume", "clock", "display", "focusmode",
      "nowplaying", "screenmirroring", "airdrop", "controlcenter", "spotlight", "siri", "vpn",
      "eject", "TimeMachine", "accessibility-shortcuts", "audiovideo", "energy-mode", "faceTime",
      "hearing", "keyboard-brightness", "musicrecognition", "now-playing", "screen-mirroring",
      "sound", "timer", "user", "voice-control",
    ] {
      let symbol = try #require(
        MenuBarItems.Extra.resolve(identifier: "com.apple.menuextra." + key, label: nil)?.symbol,
        "认不出 \(key)")
      #expect(
        NSImage(
          systemSymbolName: MenuBarItems.publicSymbol(symbol), accessibilityDescription: nil)
          != nil, "缺少符号 \(symbol)")
    }
    // 蓝牙这几个系统私有的符号本机（27.3）都取得到；哪天取不到了 = 系统改了名字，查一下控制中心现在用什么
    for name in MenuBarItems.privateGlyphs.keys {
      #expect(MenuBarItems.systemGlyph(name, pointSize: 15) != nil, "系统符号包里没有 \(name)")
    }
    #expect(
      MenuBarItems.Extra.resolve(identifier: "com.apple.weather.menu", label: nil)?.symbol != nil)
  }

  /// 窗口服务器会把推出屏幕的窗口标成「在屏上」。这时仍能找回借位源，不能直接点它。
  @Test func pushedOutWindowIsBorrowableEvenWhenServerReportsOnScreen() throws {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let main = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let source = window(1, 10, x: -2350)
    let hidden = try #require(
      source.inMenuBar(strip, displays: [main], divider: false, includingOffscreen: true))
    #expect(!hidden.onScreen)
    #expect(
      source.inMenuBar(strip, displays: [main], divider: false, includingOffscreen: false) == nil)
    let external = CGRect(x: -2560, y: 0, width: 2560, height: 1440)
    #expect(
      source.inMenuBar(strip, displays: [main, external], divider: false, includingOffscreen: true)
        == nil)
    let line = window(2, 20, x: -2326, width: 3300)
    let target = window(3, 30, x: 974)
    let all = [hidden, line, target]
    #expect(MenuBarSections.statusWindow(of: 10, near: source.frame, in: all) == hidden)
    #expect(MenuBarSections.returnSpot(for: source.id, in: all)?.neighbor == line.id)
    #expect(
      MenuBarSections.dropTarget(
        width: 24, in: all, rightOf: line.frame.maxX, clearOf: 830, excluding: source.id) == target)
    #expect(!MenuBarSections.clickable(hidden, in: all, strip: strip, blocked: []))
  }

  @Test func roundTripsAndDropsJunk() {
    let map: [String: MenuBarSections.Section] = [
      "com.tencent.xinWeChat": .hidden, "io.clash": .alwaysHidden,
      "com.apple.TextInputMenuAgent": .shown,
    ]
    let text = MenuBarSections.encode(map)
    #expect(MenuBarSections.decode(text) == map)
    // 同一份名单编出来字节一样（键排好序）
    #expect(text == MenuBarSections.encode(Dictionary(uniqueKeysWithValues: map.reversed())))
    // 认不得的段、不像 bundle id 的键、不是 JSON 的都丢掉
    #expect(
      MenuBarSections.decode(
        #"{"a.b": "hidden", "c.d": "sideways", "bad key!": "hidden", "": "shown"}"#)
        == ["a.b": .hidden])
    #expect(MenuBarSections.decode("not json") == [:])
    #expect(MenuBarSections.decode(#"["a.b"]"#) == [:])
    #expect(!MenuBarSections.isBundleID(String(repeating: "a", count: 256)))
  }

  @Test func placement() {
    // 第一次读到的一律常显：不替用户藏
    for rule in MenuBarSections.NewApps.allCases {
      #expect(MenuBarSections.placement(rule: rule, firstScan: true) == .shown)
    }
    #expect(MenuBarSections.placement(rule: .shown, firstScan: false) == .shown)
    #expect(MenuBarSections.placement(rule: .hidden, firstScan: false) == .hidden)
    #expect(MenuBarSections.placement(rule: .ask, firstScan: false) == nil)
    // 没写进名单的算常显
    #expect(MenuBarSections.section(of: "x.y", in: [:]) == .shown)
  }

  @Test func planHidesBySectionAndState() {
    let running = ["a.shown", "b.hidden", "c.always", "d.unknown", own]
    let map: [String: MenuBarSections.Section] = [
      "a.shown": .shown, "b.hidden": .hidden, "c.always": .alwaysHidden, "e.notRunning": .hidden,
    ]
    let collapsed = MenuBarSections.plan(
      running: running, sections: map, state: .collapsed, own: own)
    #expect(collapsed == .init(holds: true, allowed: ["a.shown", own, "d.unknown"].sorted()))
    let expanded = MenuBarSections.plan(running: running, sections: map, state: .expanded, own: own)
    #expect(
      expanded == .init(holds: true, allowed: ["a.shown", "b.hidden", own, "d.unknown"].sorted()))
    // 全部展开 = 不开白名单（开着会连带藏掉正在播放、麦克风提示）
    #expect(
      MenuBarSections.plan(running: running, sections: map, state: .expandedAll, own: own) == .none)
  }

  @Test func planHoldsNothingWhenNothingToHide() {
    // 收着、但要藏的都没在跑：不开白名单
    let map: [String: MenuBarSections.Section] = ["gone.app": .hidden]
    #expect(
      MenuBarSections.plan(running: ["a.b", own], sections: map, state: .collapsed, own: own)
        == .none)
    // 展开时只剩「收起」的：不开
    #expect(
      MenuBarSections.plan(running: ["a.b"], sections: ["a.b": .hidden], state: .expanded, own: own)
        == .none)
    // Kitty 自己被写成收起也照样放行（小箭头得一直在）
    let plan = MenuBarSections.plan(
      running: ["a.b", own], sections: ["a.b": .hidden, own: .hidden], state: .collapsed, own: own)
    #expect(plan == .init(holds: true, allowed: [own]))
  }

  /// 27：一直显示的没在跑也先放行（演示模式要藏的除外）；只是有 App 退了，手上那份照样管用，不换
  @Test func planAllowsShownAppsAhead() {
    typealias S = MenuBarSections
    let map: [String: S.Section] = ["a.hidden": .hidden, "b.shown": .shown, "c.shown": .shown]
    func plan(_ running: [String], hiding: Set<String> = []) -> S.Plan {
      S.plan(
        running: running, sections: map, state: .collapsed, own: own, hiding: hiding,
        ahead: ["b.shown", "c.shown"])
    }
    let first = plan(["a.hidden", "d.new", own])
    #expect(first.allowed == ["b.shown", "c.shown", own, "d.new"].sorted())
    #expect(plan(["a.hidden", own], hiding: ["c.shown"]).allowed == ["b.shown", own].sorted())
    #expect(plan(["d.new", own]) == .none)
    // d.new 退了、b.shown 打开：不用换；又来一个没见过的、d.new 该收了：换
    #expect(S.covers(first, plan(["a.hidden", "b.shown", own]), running: ["a.hidden", "b.shown"]))
    let more = ["a.hidden", "d.new", "e.new", own]
    #expect(!S.covers(first, plan(more), running: more))
    #expect(!S.covers(first, plan(["a.hidden", own]), running: ["a.hidden", "d.new", own]))
    #expect(!S.covers(.none, first, running: more) && !S.covers(first, .none, running: more))
  }

  @Test func toggling() {
    #expect(MenuBarSections.toggled(.collapsed, all: false) == .expanded)
    #expect(MenuBarSections.toggled(.collapsed, all: true) == .expandedAll)
    #expect(MenuBarSections.toggled(.expanded, all: false) == .collapsed)
    #expect(MenuBarSections.toggled(.expanded, all: true) == .expandedAll)
    #expect(MenuBarSections.toggled(.expandedAll, all: false) == .collapsed)
    #expect(MenuBarSections.toggled(.expandedAll, all: true) == .collapsed)
  }

  /// 照 Ice（2026-12-12）：点空白处露着再点，开着「始终隐藏」时连它一起露、关着时收起；全露着再点收起
  @Test func emptyClicksLikeIce() {
    #expect(MenuBarSections.emptyClicked(.collapsed, always: false) == .expanded)
    #expect(MenuBarSections.emptyClicked(.expanded, always: false) == .collapsed)
    #expect(MenuBarSections.emptyClicked(.collapsed, always: true) == .expanded)
    #expect(MenuBarSections.emptyClicked(.expanded, always: true) == .expandedAll)
    #expect(MenuBarSections.emptyClicked(.expandedAll, always: true) == .collapsed)
  }

  /// 连着点空白处：每一下从收着开始走（用户 2026-12-18 报「点一下不出来、点第二下才展开」：刘海屏上原地展开挤到刘海后面）。
  /// 面板那一边，开着时那一下只是关它（面板点外面自己收），再点又开
  private func clicks(_ count: Int, always: Bool, panel: Bool) -> [MenuBarSections.EmptyClick] {
    var state = MenuBarSections.State.collapsed
    var panelOpen = false
    return (0..<count).map { _ in
      let action = MenuBarSections.emptyClick(
        state, always: always, panel: panel, panelOpen: panelOpen)
      switch action {
      case .none: panelOpen = false
      case .panel: panelOpen = true
      case .move(let next): state = next
      }
      return action
    }
  }

  @Test func firstEmptyClickShows() {
    #expect(
      clicks(3, always: false, panel: false) == [
        .move(.expanded), .move(.collapsed), .move(.expanded),
      ])
    #expect(
      clicks(3, always: true, panel: false) == [
        .move(.expanded), .move(.expandedAll), .move(.collapsed),
      ])
    // 刘海屏上（「点小箭头」自动）、选了「打开面板」：同点小箭头，第一下就开面板
    #expect(clicks(3, always: false, panel: true) == [.panel, .none, .panel])
    #expect(clicks(1, always: true, panel: true) == [.panel])
  }

  /// 面板开在哪：点小箭头 / 菜单栏上（点空白处、悬停、往下拉）/ 别处（快捷键、菜单、启动器）× 三个选项 ×
  /// 小箭头在指针那块屏上、关着、在另一块屏上（主屏左边那块，x 是负的）
  @Test func panelSpots() {
    let main = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let left = CGRect(x: -1920, y: 0, width: 1920, height: 1080)
    let arrow = CGRect(x: 1200, y: 950, width: 20, height: 32)
    let onMain = CGPoint(x: 500, y: 970)
    let onLeft = CGPoint(x: -900, y: 1070)
    func spots(
      _ place: MenuBarSections.PanelPlace, arrow: CGRect?, pointer: CGPoint, screen: CGRect?
    ) -> [MenuBarSections.PanelSpot] {
      [.arrow, .menuBar, .elsewhere].map {
        MenuBarSections.panelSpot(place, by: $0, icon: arrow, pointer: pointer, screen: screen)
      }
    }
    // 小箭头下面（默认）
    #expect(
      spots(.chevron, arrow: arrow, pointer: onMain, screen: main) == [
        .below(arrow), .below(arrow), .below(arrow),
      ])
    #expect(
      spots(.chevron, arrow: nil, pointer: onMain, screen: main) == [.top, .near(onMain), .top])
    #expect(
      spots(.chevron, arrow: arrow, pointer: onLeft, screen: left) == [
        // 点的是另一块屏上画的那份小箭头：开在手边
        .near(onLeft), .near(onLeft), .below(arrow),
      ])
    // 屏幕上方（2026-12-24 用户：小箭头关着、点空白处，选了屏幕上方还是开在指针那里）
    #expect(
      spots(.top, arrow: arrow, pointer: onMain, screen: main) == [.below(arrow), .top, .top])
    #expect(spots(.top, arrow: nil, pointer: onMain, screen: main) == [.top, .top, .top])
    #expect(
      spots(.top, arrow: arrow, pointer: onLeft, screen: left) == [.near(onLeft), .top, .top])
    // 指针旁边
    #expect(
      spots(.pointer, arrow: arrow, pointer: onMain, screen: main) == [
        .below(arrow), .near(onMain), .near(onMain),
      ])
    #expect(
      spots(.pointer, arrow: nil, pointer: onMain, screen: main) == [
        .top, .near(onMain), .near(onMain),
      ])
    #expect(
      spots(.pointer, arrow: arrow, pointer: onLeft, screen: left) == [
        .near(onLeft), .near(onLeft), .near(onLeft),
      ])
    // 拔屏的那一瞬指针哪块屏都不在
    #expect(spots(.chevron, arrow: arrow, pointer: onMain, screen: nil)[1] == .near(onMain))
  }

  /// 「小箭头下面」挂在谁下面：小箭头，关着就 Kitty 图标；Kitty 图标藏着、还没摆上、被拖进收起那段（推出屏幕，落在左边那块
  /// 屏的范围里）时谁都没有
  @Test func panelHangsUnderKittyWithoutTheArrow() {
    let arrow = CGRect(x: 1200, y: 950, width: 20, height: 32)
    let kitty = CGRect(x: 1220, y: 950, width: 30, height: 32)
    let line = CGRect(x: 1190, y: 950, width: 10, height: 32)
    func anchor(_ chevron: CGRect?, _ kitty: CGRect?, _ lines: [CGRect] = []) -> CGRect? {
      MenuBarSections.panelAnchor(chevron: chevron, kitty: kitty, lines: lines)
    }
    #expect(anchor(arrow, kitty, [line]) == arrow)
    #expect(anchor(nil, kitty) == kitty)
    #expect(anchor(nil, kitty, [line]) == kitty)
    #expect(anchor(nil, nil) == nil)
    #expect(anchor(nil, .zero) == nil)
    let pushed = CGRect(x: -1900, y: 950, width: 30, height: 32)
    let wide = CGRect(x: -1870, y: 950, width: 3080, height: 32)
    #expect(anchor(nil, pushed, [wide]) == nil)
  }

  /// 悬停、往下拉开的面板在屏幕上方正中：指针从菜单栏右边移过去，一路都算在靠近（不会半路收掉）；停住、横着走开、越过去
  /// 往下走就算离开
  @Test func headingToThePanelIsNotLeaving() {
    let visible = CGRect(x: 0, y: 0, width: 2560, height: 1410)
    let panel = OverlayPanel.frame(atTopOf: visible, size: CGSize(width: 200, height: 36))
    let start = CGPoint(x: 2300, y: 1408)
    let path = (0...8).map { step in
      CGPoint(
        x: start.x + (panel.maxX - start.x) * CGFloat(step) / 8,
        y: start.y + (panel.midY - start.y) * CGFloat(step) / 8)
    }
    for (from, to) in zip(path, path.dropFirst()) {
      #expect(MenuBarSections.approaches(panel, from: from, to: to))
    }
    #expect(!MenuBarSections.approaches(panel, from: path[3], to: path[3]))
    #expect(!MenuBarSections.approaches(panel, from: path[3], to: path[2]))
    #expect(
      !MenuBarSections.approaches(
        panel, from: CGPoint(x: 2300, y: panel.minY), to: CGPoint(x: 2300, y: panel.minY - 200)))
  }

  /// 15–26：点的是撑开的那条线才算点空白处。展开着、开着始终隐藏时撑开的是 ‖（原来点它会整个收起）
  @Test func wideDividerIsEmptySpace() {
    #expect(MenuBarSections.dividerIsWide(.collapsed, always: false))
    #expect(!MenuBarSections.dividerIsWide(.collapsed, always: true))
    #expect(!MenuBarSections.dividerIsWide(.expanded, always: false))
    #expect(MenuBarSections.dividerIsWide(.expanded, always: true))
    #expect(!MenuBarSections.dividerIsWide(.expandedAll, always: false))
    #expect(!MenuBarSections.dividerIsWide(.expandedAll, always: true))
  }

  /// 用面板时，已经在菜单栏上露着（悬停、滚动、快捷键展开的）再点空白处：照常往下走、不开面板
  @Test func emptyClickWhileShownGoesOn() {
    #expect(
      MenuBarSections.emptyClick(.expanded, always: false, panel: true, panelOpen: false)
        == .move(.collapsed))
    #expect(
      MenuBarSections.emptyClick(.expanded, always: true, panel: true, panelOpen: false)
        == .move(.expandedAll))
    #expect(
      MenuBarSections.emptyClick(.expanded, always: false, panel: false, panelOpen: true) == .none)
  }

  /// 「始终隐藏」关着（默认）时名单里的始终隐藏算收起：点小箭头就露出来
  @Test func alwaysHiddenOffCountsAsHidden() {
    let map: [String: MenuBarSections.Section] = [
      "a.b": .alwaysHidden, "c.d": .shown, "e.f": .hidden,
    ]
    #expect(MenuBarSections.effective(map, always: true) == map)
    #expect(
      MenuBarSections.effective(map, always: false) == [
        "a.b": .hidden, "c.d": .shown, "e.f": .hidden,
      ])
    let plan = MenuBarSections.plan(
      running: ["a.b", "c.d"], sections: MenuBarSections.effective(map, always: false),
      state: .expanded, own: own)
    #expect(plan == .none)
  }

  /// 第一次添加（27）：Kitty 图标（界线 x = 1000）左边的收起、右边的常显；一个 App 有图标在右边就常显；
  /// 已经收起 / 始终隐藏的不动；输入法不收；读不到位置的不写
  @Test func firstLayoutHidesLeftOfKitty() {
    let left = CGRect(x: 900, y: 0, width: 30, height: 24)
    let touching = CGRect(x: 970, y: 0, width: 30, height: 24)
    let right = CGRect(x: 1100, y: 0, width: 30, height: 24)
    let next = MenuBarSections.firstLayout(
      [
        ("com.tencent.xinWeChat", [left]), ("io.clash", [right]), ("two.icons", [left, right]),
        ("next.to", [touching]), ("com.apple.TextInputMenuAgent", [left]), ("kept.always", [right]),
        ("no.frames", []), ("folded.away", [.zero]), ("half.folded", [.zero, left]),
      ],
      boundary: 1000, existing: ["kept.always": .alwaysHidden])
    #expect(
      next == [
        "com.tencent.xinWeChat": .hidden, "io.clash": .shown, "two.icons": .shown,
        "next.to": .hidden, "kept.always": .alwaysHidden, "half.folded": .hidden,
      ])
  }

  /// 按住 ⌘ 拖完（27）：从右边越过 Kitty 拖到左边 = 收起（始终隐藏的不变），从左边拖到右边 = 常显；没越过（只点了一下、
  /// 同一边换个位置）不变
  @Test func droppedAcrossKitty() {
    func drop(_ wasLeft: Bool, _ isLeft: Bool, _ current: MenuBarSections.Section)
      -> MenuBarSections.Section?
    { MenuBarSections.dropped(wasLeft: wasLeft, isLeft: isLeft, current: current) }
    #expect(drop(false, true, .shown) == .hidden)
    #expect(drop(false, true, .hidden) == nil)
    #expect(drop(false, true, .alwaysHidden) == nil)
    #expect(drop(true, false, .hidden) == .shown)
    #expect(drop(true, false, .alwaysHidden) == .shown)
    #expect(drop(true, false, .shown) == nil)
    for current in [MenuBarSections.Section.shown, .hidden, .alwaysHidden] {
      #expect(drop(true, true, current) == nil && drop(false, false, current) == nil)
    }
  }

  /// 15–26：图标在哪段按两条线的右沿比。收着时 | 往左撑几千点（‖ 和左边的图标一起出屏），展开时换 ‖ 撑开，都认得对；没开
  /// 「始终隐藏」时线左边都是收起
  @Test func sectionByRightEdges() {
    func line(maxX: CGFloat, width: CGFloat = 24) -> CGRect {
      CGRect(x: maxX - width, y: 0, width: width, height: 24)
    }
    func at(_ x: CGFloat, _ hidden: CGRect, _ always: CGRect?) -> MenuBarSections.Section {
      MenuBarSections.section(
        of: CGRect(x: x, y: 0, width: 30, height: 24), hidden: hidden, always: always)
    }
    // 全露着
    #expect(at(1300, line(maxX: 1300), line(maxX: 1200)) == .shown)
    #expect(at(1230, line(maxX: 1300), line(maxX: 1200)) == .hidden)
    #expect(at(1140, line(maxX: 1300), line(maxX: 1200)) == .alwaysHidden)
    // 收着；系统给撑开的线另设了上限时同样
    for width in [3024.0, 1700] {
      let hidden = line(maxX: 1300, width: width)
      let always = line(maxX: hidden.minX - 60)
      #expect(at(1300, hidden, always) == .shown)
      #expect(at(hidden.minX - 35, hidden, always) == .hidden)
      #expect(at(always.minX - 35, hidden, always) == .alwaysHidden)
    }
    // 线已经撑开了，图标还在滑、或者只推出去一截（比线报的宽短）：照样是收起
    #expect(at(1230, line(maxX: 1300, width: 3024), nil) == .hidden)
    #expect(at(-435, line(maxX: 1300, width: 3024), nil) == .hidden)
    // 展开着，‖ 撑开
    #expect(at(1230, line(maxX: 1300), line(maxX: 1200, width: 3024)) == .hidden)
    #expect(at(-1900, line(maxX: 1300), line(maxX: 1200, width: 3024)) == .alwaysHidden)
    #expect(at(1140, line(maxX: 1300), nil) == .hidden)
  }

  /// 没读到的、刚建好还在原点的图标没有位置，不能当成在线左边（收起）；推出屏幕的（x 是负的）照样有
  @Test func unplacedIconsHaveNoSection() {
    #expect(!MenuBarSections.isPlaced(.zero))
    #expect(!MenuBarSections.isPlaced(CGRect(x: 0, y: 958, width: 30, height: 24)))
    #expect(!MenuBarSections.isPlaced(CGRect(x: 900, y: 0, width: 0, height: 24)))
    #expect(MenuBarSections.isPlaced(CGRect(x: 900, y: 0, width: 30, height: 24)))
    #expect(MenuBarSections.isPlaced(CGRect(x: -1800, y: 0, width: 30, height: 24)))
  }

  /// 15–26：自家图标的位置按此刻的左沿离屏幕右边多远算（存的旧值会过时，26 上竖线因此落到 Kitty 右边），量不到才用存的；
  /// 都没有 nil。悬停的默认档在可选的档里
  @Test func anchorPositionAndHoverDefault() {
    #expect(MenuBarSections.anchorPosition(stored: 312, frame: nil, screenMaxX: 1710) == 312)
    let frame = CGRect(x: 1200, y: 0, width: 38, height: 24)
    #expect(MenuBarSections.anchorPosition(stored: nil, frame: frame, screenMaxX: 1710) == 510)
    #expect(MenuBarSections.anchorPosition(stored: 312, frame: frame, screenMaxX: 1710) == 510)
    #expect(MenuBarSections.anchorPosition(stored: nil, frame: .zero, screenMaxX: 1710) == nil)
    #expect(MenuBarSections.anchorPosition(stored: nil, frame: nil, screenMaxX: 1710) == nil)
    Prefs.registerDefaults()
    let registered = UserDefaults.standard.volatileDomain(forName: UserDefaults.registrationDomain)
    #expect(
      MenuBarSections.hoverChoices.contains(
        registered[Prefs.menuBarTidyHoverDelay] as? Double ?? -1))
    #expect(registered[Prefs.menuBarTidyAlwaysHidden] as? Bool == false)
    #expect(registered[Prefs.menuBarTidyLaidOut] == nil)
    #expect(registered[Prefs.menuBarTidyIntroduced] == nil)
    #expect(registered[Prefs.menuBarTidyAutoProfile] == nil)
  }

  /// 15–26：自家图标落在任一条线左边就算「会被一起推走」，撑开的线（几千点宽、往左伸出屏幕）也一样；挨着、在右边、
  /// 不在同一条菜单栏上、量不到都不算（2026-12-17 用户在 26 上：一收起 Kitty 自己的图标也没了）
  @Test func controlBehindDividers() {
    let kitty = CGRect(x: 1300, y: 0, width: 40, height: 24)
    let thin = CGRect(x: 1290, y: 0, width: 7, height: 24)
    #expect(!MenuBarSections.controlBehind(lines: [thin], control: kitty))
    #expect(
      !MenuBarSections.controlBehind(
        lines: [CGRect(x: 1294, y: 0, width: 7, height: 24)], control: kitty))
    #expect(
      MenuBarSections.controlBehind(
        lines: [CGRect(x: 1350, y: 0, width: 7, height: 24)], control: kitty))
    let pushed = CGRect(x: -2000, y: 0, width: 3420, height: 24)
    #expect(MenuBarSections.controlBehind(lines: [thin, pushed], control: kitty))
    #expect(
      !MenuBarSections.controlBehind(
        lines: [CGRect(x: 1350, y: 900, width: 7, height: 24)], control: kitty))
    #expect(!MenuBarSections.controlBehind(lines: [thin], control: nil))
    #expect(!MenuBarSections.controlBehind(lines: [], control: kitty))
  }

  /// 三块屏并排：同一排的两样报着不同屏上的位置时比不出先后，不当成跑到了线左边；线撑开着、图标真的被推进左边那块屏的坐标里照样算
  @Test func sideBySideScreens() {
    typealias S = MenuBarSections
    let screens = [-1920.0, 0, 1710].map { CGRect(x: $0, y: 0, width: 1710, height: 1000) }
    func item(_ x: CGFloat, _ width: CGFloat = 24) -> CGRect {
      CGRect(x: x, y: 976, width: width, height: 24)
    }
    let line = item(1300, 7)
    #expect(!S.controlBehind(lines: [line], control: item(-600), screens: screens))
    #expect(S.controlBehind(lines: [line], control: item(1200), screens: screens))
    // 收起：竖线往左撑开三千多点，Kitty 图标跟着被推走
    let wide = item(-2000, 3307)
    #expect(S.controlBehind(lines: [wide], control: item(-2030), screens: screens))
    #expect(S.controlBehind(lines: [wide], control: item(-600), screens: screens))
    #expect(S.isElsewhere(item(2500), from: [wide], screens: screens))
    #expect(!S.isElsewhere(item(1400), from: [wide], screens: screens))
    // 上面 −600 那种，线一缩回就看出是报错了屏：先一直露着，等它报对了再收，不来回闪；没连着看到两秒的不算
    #expect(S.behindTicks(1, behind: true, elsewhere: false) == 2)
    #expect(S.behindTicks(2, behind: false, elsewhere: true) == 2)
    #expect(S.behindTicks(2, behind: false, elsewhere: false) == 0)
    #expect(S.behindTicks(1, behind: false, elsewhere: true) == 0)
    // 展开：双线撑开，始终隐藏的被推进左边那块屏，不算在别处
    #expect(!S.isElsewhere(item(-600), from: [line, item(-1800, 3000)], screens: screens))
    #expect(S.isElsewhere(item(-600), from: [line, item(1200, 9)], screens: screens))
    // 两条线各报各的屏：不当成左右反了；真反了的照旧
    #expect(!S.linesCrossed(hidden: line, always: item(2500, 9), screens: screens))
    #expect(S.linesCrossed(hidden: line, always: item(1400, 9), screens: screens))
    #expect(S.linesCrossed(hidden: item(-1700, 7), always: item(-1693, 3000), screens: screens))
  }

  /// 退出时照两条线实际在哪写回：双线扣掉竖线撑开时把它推走的那一截；没摆好、先后不对、不在屏上的不写
  @Test func linePositionsFromTheScreen() throws {
    typealias S = MenuBarSections
    let screens = [CGRect(x: 0, y: 0, width: 1710, height: 1000)]
    func item(_ maxX: CGFloat, _ width: CGFloat) -> CGRect {
      CGRect(x: maxX - width, y: 976, width: width, height: 24)
    }
    let open = try #require(
      S.linePositions(hidden: item(1110, 7), always: item(1000, 9), thin: 7, screens: screens))
    #expect(open.hidden == 601 && open.always == 711)
    // 收着：竖线撑到 3007 宽，双线被多推走 3000
    let shut = try #require(
      S.linePositions(hidden: item(1110, 3007), always: item(-2000, 9), thin: 7, screens: screens))
    #expect(shut.hidden == 601 && shut.always == 711)
    let single = S.linePositions(hidden: item(1110, 7), always: nil, thin: 7, screens: screens)
    #expect(single?.hidden == 601 && single?.always == nil)
    for hidden in [item(1710, 7), item(-50, 7), item(1110, 0)] {
      #expect(
        S.linePositions(hidden: hidden, always: item(1000, 9), thin: 7, screens: screens) == nil)
    }
    // 双线在竖线右边、报着左边那块屏上的：只记竖线
    let two = screens + [CGRect(x: -1920, y: 0, width: 1920, height: 1000)]
    for always in [item(1200, 9), item(-600, 9)] {
      let only = S.linePositions(hidden: item(1110, 7), always: always, thin: 7, screens: two)
      #expect(only?.hidden == 601 && only?.always == nil)
    }
  }

  /// 设置页三排（A2）：27 一个 App 一格、按名单分，名单里没在跑的接在后面；15–26 一个图标一格、按扫到的位置分，
  /// 没读到位置的不列；「始终隐藏」关着时那一段并进收起
  @Test func layoutTiles() {
    let apps: [(bundle: String, count: Int)] = [("a.clash", 1), ("b.stats", 2), ("c.wechat", 1)]
    let list: [String: MenuBarSections.Section] = [
      "a.clash": .hidden, "c.wechat": .alwaysHidden, "z.gone": .hidden, "y.gone": .alwaysHidden,
    ]
    let listed = MenuBarSections.tiles(apps: apps, scanned: nil, list: list, always: true)
    #expect(listed.map(\.id) == ["a.clash#0", "b.stats#0", "c.wechat#0", "y.gone#0", "z.gone#0"])
    #expect(listed.map(\.section) == [.hidden, .shown, .alwaysHidden, .alwaysHidden, .hidden])
    #expect(listed.map(\.absent) == [false, false, false, true, true])
    let folded = MenuBarSections.tiles(apps: apps, scanned: nil, list: list, always: false)
    #expect(!folded.contains { $0.section == .alwaysHidden })
    #expect(folded.first { $0.bundle == "c.wechat" }?.section == .hidden)
    // 卸载了的不列（2026-12-30 用户：删掉的 App 剩一个空图标）；在跑的不问装没装
    let kept = MenuBarSections.tiles(
      apps: apps, scanned: nil, list: list, always: true, installed: { $0 == "y.gone" })
    #expect(kept.map(\.id) == ["a.clash#0", "b.stats#0", "c.wechat#0", "y.gone#0"])
    let scanned: [String: MenuBarSections.Section] = [
      "a.clash#0": .shown, "b.stats#0": .hidden, "b.stats#1": .alwaysHidden,
    ]
    let icons = MenuBarSections.tiles(apps: apps, scanned: scanned, list: list, always: true)
    #expect(icons.map(\.id) == ["a.clash#0", "b.stats#0", "b.stats#1"])
    #expect(icons.map(\.index) == [0, 0, 1])
    #expect(icons.map(\.section) == [.shown, .hidden, .alwaysHidden])
    #expect(icons.allSatisfy { !$0.absent })
    #expect(
      MenuBarSections.tiles(apps: apps, scanned: scanned, list: list, always: false).map(\.section)
        == [.shown, .hidden, .hidden])
  }

  @Test @MainActor func uninstalledAppsAreNotInstalled() {
    #expect(MenuBarItems.isInstalled("com.apple.calculator"))  // 装着、没在跑也算
    #expect(!MenuBarItems.isInstalled("com.example.kitty.never-installed"))
  }

  /// 菜单栏上会变的那几格（2026-12-31 用户：菜单栏上是耳机、设置里是喇叭）：电池照电量和充没充电；别的符号原样。
  /// 换出来的名字系统里都得有，不然那一格是空的
  @Test @MainActor func liveSystemIcons() {
    typealias Live = MenuBarLiveIcons
    #expect(Live.batterySymbol((plugged: true, percent: 30)) == "battery.100percent.bolt")
    #expect(Live.batterySymbol((plugged: false, percent: 30)) == "battery.25percent")
    #expect(Live.batterySymbol((plugged: false, percent: 100)) == Live.battery)
    #expect(Live.batterySymbol(nil) == Live.battery)
    #expect(Live.shared.symbol("wifi") == "wifi")
    for name in [Live.sound, Live.battery, Live.focus] {
      #expect(
        NSImage(systemSymbolName: Live.shared.symbol(name), accessibilityDescription: nil) != nil)
    }
    #expect(MenuBarItems.Extra.resolve(identifier: "sound", label: nil)?.symbol == Live.sound)
  }

  /// 27 上系统菜单栏进程托管的系统图标（2026-12-20 用户「27 上不展示系统的图标」）：一个图标一格、固定在「一直显示」，名单里
  /// 记过它在别的段也不算；它没在跑时也不当成「没在运行」接在后面。别的 App 照旧一个 App 一格、能拖
  @Test func systemIconsListedOneByOneOn27() {
    let host = "com.apple.MenuBarAgent"
    let apps: [(bundle: String, count: Int)] = [("a.clash", 1), (host, 3)]
    let list: [String: MenuBarSections.Section] = [host: .hidden, "a.clash": .hidden]
    let tiles = MenuBarSections.tiles(apps: apps, scanned: nil, list: list, always: true)
    #expect(tiles.map(\.id) == ["a.clash#0", "\(host)#0", "\(host)#1", "\(host)#2"])
    #expect(tiles.map(\.index) == [0, 0, 1, 2])
    #expect(tiles.map(\.section) == [.hidden, .shown, .shown, .shown])
    #expect(tiles.map(\.fixed) == [false, true, true, true])
    let gone = MenuBarSections.tiles(apps: [("a.clash", 1)], scanned: nil, list: list, always: true)
    #expect(gone.map(\.id) == ["a.clash#0"])
    // 15–26 照扫到的位置分，系统图标能拖（系统不让挪的那几个除外，见 pinnedSystemIcons）
    let scanned: [String: MenuBarSections.Section] = ["\(host)#0": .hidden]
    let old = MenuBarSections.tiles(apps: apps, scanned: scanned, list: list, always: true)
    #expect(old.map(\.fixed) == [false])
    #expect(old.map(\.section) == [.hidden])
  }

  /// 15–26 上系统不让挪的锁住（2026-12-24 用户 26 上拖时钟的录屏）：时钟、最右边那个控制中心、屏幕共享；Wi‑Fi、电池、别的 App 照旧能拖
  @Test func pinnedSystemIcons() {
    func app(_ bundle: String, _ keys: [String?]) -> MenuBarItems.App {
      MenuBarItems.App(
        bundleID: bundle, name: bundle, pid: 1, count: keys.count, outsideApplications: false,
        identifiers: Dictionary(
          uniqueKeysWithValues: keys.enumerated().compactMap { index, key in
            key.map { (index, "com.apple.menuextra.\($0)") }
          }))
    }
    let host = app(
      "com.apple.controlcenter", ["wifi", "controlcenter", nil, "controlcenter", "clock"])
    #expect(MenuBarSections.pinned(host) == [3, 4])
    #expect(MenuBarSections.pinned(app("com.apple.controlcenter", ["battery", nil])).isEmpty)
    #expect(MenuBarSections.pinned(app("com.apple.SSMenuAgent", [nil])) == [0])
    #expect(MenuBarSections.pinned(app("com.example.clock", ["clock"])).isEmpty)
    let tiles = MenuBarSections.tiles(
      apps: [(host.bundleID, 2)],
      scanned: ["\(host.bundleID)#0": .hidden, "\(host.bundleID)#1": .shown],
      pinned: ["\(host.bundleID)#1"], list: [:], always: true)
    #expect(tiles.map(\.fixed) == [false, true])
    #expect(tiles.map(\.section) == [.hidden, .shown])
  }

  /// 27 上答「没有图标」的：画着一格的（收进「«」）、菜单栏没露着、正被收着的照上一次的留着；菜单栏露着却没画它的才是真没了；
  /// 没见过、却画着一格的补一条；收着时才打开、从没露过面的照名单补一条，还不知道它在哪
  @Test func recoversIconsThatOnlyLookGone() {
    func candidate(_ bundle: String, _ pid: pid_t) -> MenuBarItems.Candidate {
      .init(bundleID: bundle, name: bundle, pid: pid, path: "/Applications/\(bundle).app")
    }
    let empty = [
      candidate("folded", 1), candidate("gone", 2), candidate("hidden", 3), candidate("new", 4),
      candidate("none", 5), candidate("com.apple.MenuBarAgent", 6), candidate("parked", 7),
    ]
    let frame = CGRect(x: 900, y: 0, width: 40, height: 30)
    let drawn = [1, 4, 6].map { MenuBarItems.Drawn(pid: $0, frame: frame, system: false) }
    func recover(barShown: Bool) -> (found: [MenuBarItems.App], silent: Set<pid_t>) {
      MenuBarItems.recover(
        empty, known: [1, 2, 3], drawn: barShown ? drawn : [], barShown: barShown,
        concealed: { $0 == "hidden" }, parked: { $0.bundleID == "parked" })
    }
    let shown = recover(barShown: true)
    #expect(shown.silent == [1, 3])
    #expect(shown.found.map(\.bundleID) == ["new", "parked"])
    #expect(shown.found.map(\.frames) == [[frame], []])
    #expect(shown.found.map(\.count) == [1, 1])
    let away = recover(barShown: false)
    #expect(away.silent == [1, 2, 3])
    #expect(away.found.map(\.bundleID) == ["parked"])
    // 忙着没答上来的：见过的不动（照上一次的留着），没见过的画着它、或名单里收着它也补
    let busy = MenuBarItems.recover(
      [], silent: [candidate("gone", 2), candidate("new", 4), candidate("parked", 7)], known: [2],
      drawn: drawn, barShown: true, concealed: { _ in false }, parked: { $0.bundleID == "parked" })
    #expect(busy.found.map(\.bundleID) == ["new", "parked"])
    #expect(busy.silent.isEmpty)
  }

  /// 26 起两种按法都试过还停在原处就不再试；挪动过的、读不到框的、头两趟照旧重来
  @Test func stopsWhenTheIconNeverMoves() {
    let start = CGRect(x: 1400, y: 0, width: 60, height: 24)
    #expect(!MenuBarSections.refuses(attempt: 1, start: start, now: start))
    #expect(MenuBarSections.refuses(attempt: 2, start: start, now: start.offsetBy(dx: 0.5, dy: 0)))
    #expect(!MenuBarSections.refuses(attempt: 2, start: start, now: start.offsetBy(dx: -30, dy: 0)))
    #expect(!MenuBarSections.refuses(attempt: 4, start: start, now: nil))
  }

  /// 通知横幅不算菜单开着（2026-12-20，本机 27.3 量的树：窗口 › 组 › 组 › 滚动区 › 横幅，旁边一个空的组）；通知中心真打开时
  /// 有小组件、按钮这些别的东西；什么都读不到、只有空容器的不算「只有横幅」
  @Test func notificationBannersAreNotAMenu() {
    typealias Node = MenuBarItems.AXNode
    func banner() -> Node { Node(role: "AXGroup", subrole: "AXNotificationCenterBanner") }
    func window(_ content: [Node]) -> Node {
      Node(
        role: "AXWindow", subrole: "AXSystemDialog",
        children: [
          Node(
            role: "AXGroup", subrole: "AXHostingView",
            children: [
              Node(
                role: "AXGroup",
                children: [
                  Node(role: "AXScrollArea", children: content), Node(role: "AXGroup"),
                ])
            ])
        ])
    }
    #expect(MenuBarItems.onlyBanners([window([banner()])]))
    #expect(MenuBarItems.onlyBanners([window([banner(), banner()])]))
    // 「提醒」样式按同一个前缀算
    #expect(
      MenuBarItems.onlyBanners([
        window([Node(role: "AXGroup", subrole: "AXNotificationCenterAlert")])
      ]))
    // 通知中心打开着：横幅旁边有按钮、小组件
    #expect(!MenuBarItems.onlyBanners([window([banner(), Node(role: "AXButton")])]))
    #expect(
      !MenuBarItems.onlyBanners([
        window([Node(role: "AXGroup", children: [Node(role: "AXUnknown")])])
      ]))
    #expect(!MenuBarItems.onlyBanners([window([])]))
    #expect(!MenuBarItems.onlyBanners([]))
  }

  /// 15–26 重摆（2026-12-17 审查）：只动挡着的那条，另一条照原来记的；双线始终在竖线左边。原来开着「始终隐藏」时
  /// 两条一起重写会让双线紧贴竖线，整段「收起」并进始终隐藏
  @Test func reseatOnlyMovesTheBlockingLine() {
    // 竖线挡着、双线没挡：竖线贴到 Kitty 左边（510 + 1），双线留在原来的 900
    #expect(
      MenuBarSections.reseated(
        hidden: 300, always: 900, anchor: 510, hiddenBehind: true, alwaysBehind: false)
        == (511, 900))
    // 两条都挡着：竖线 511，双线紧贴它左边
    #expect(
      MenuBarSections.reseated(
        hidden: 300, always: 400, anchor: 510, hiddenBehind: true, alwaysBehind: true)
        == (511, 512))
    // 竖线挪了以后原来的双线落到竖线右边了：挪到竖线紧左边
    #expect(
      MenuBarSections.reseated(
        hidden: 300, always: 505, anchor: 510, hiddenBehind: true, alwaysBehind: false)
        == (511, 512))
    // 没开始终隐藏、也没记过：双线还是 nil
    #expect(
      MenuBarSections.reseated(
        hidden: 300, always: nil, anchor: 510, hiddenBehind: true, alwaysBehind: false)
        == (511, nil))
  }

  /// 15–26 两条线左右反了（2026-12-22 用户 26.7.4 的录屏：展开是 | magpie ‖ UU，收着时 ‖ 露在外面，往「收起」拖一律报挪不动）
  @Test func crossedLines() {
    func line(_ x: CGFloat, _ width: CGFloat = 24, y: CGFloat = 1000) -> CGRect {
      CGRect(x: x, y: y, width: width, height: 24)
    }
    // 全部露着：| 在左、‖ 在右是反的；挨着也认得出；正着的不算
    #expect(MenuBarSections.linesCrossed(hidden: line(900), always: line(960)))
    #expect(MenuBarSections.linesCrossed(hidden: line(900), always: line(924)))
    #expect(!MenuBarSections.linesCrossed(hidden: line(924), always: line(900)))
    #expect(!MenuBarSections.linesCrossed(hidden: line(960), always: line(900)))
    // 收着（| 撑开）：反的时 ‖ 露在它右边，正的时 ‖ 被推到屏幕外
    #expect(MenuBarSections.linesCrossed(hidden: line(-2100, 3024), always: line(924)))
    #expect(!MenuBarSections.linesCrossed(hidden: line(-2100, 3024), always: line(-2124)))
    // 展开（‖ 撑开）：反的时 | 被推出去；正的时 | 在它右边
    #expect(MenuBarSections.linesCrossed(hidden: line(-2124), always: line(-2100, 3024)))
    #expect(!MenuBarSections.linesCrossed(hidden: line(924), always: line(-2100, 3024)))
    // 没建、还没大小、不在同一条菜单栏上
    #expect(!MenuBarSections.linesCrossed(hidden: line(900), always: nil))
    #expect(!MenuBarSections.linesCrossed(hidden: line(900), always: line(960, 0)))
    #expect(!MenuBarSections.linesCrossed(hidden: line(900), always: line(960, y: 0)))
    // 位置写回时双线的一定更大（更靠左）；缺一个的照旧
    #expect(MenuBarSections.orderedPositions(hidden: 500, always: 450) == (450, 500))
    #expect(MenuBarSections.orderedPositions(hidden: 450, always: 500) == (450, 500))
    #expect(MenuBarSections.orderedPositions(hidden: 450, always: nil) == (450, nil))
    #expect(MenuBarSections.orderedPositions(hidden: nil, always: 500) == (nil, 500))
  }

  @Test func rivalsAndApplicationsFolder() {
    #expect(MenuBarSections.isRival("com.surteesstudios.Bartender-setapp"))
    #expect(MenuBarSections.isRival("com.stonerl.Thaw.beta"))
    #expect(MenuBarSections.isRival("com.jordanbaird.Ice"))
    #expect(MenuBarSections.isRival("app.fif7y.Pelmet"))
    #expect(!MenuBarSections.isRival("com.tencent.xinWeChat"))
    #expect(MenuBarSections.isRival("com.overflowbar.mac26.v6"))
    // 只藏 27.3 那一个系统图标的，不和 Kitty 互相顶
    #expect(!MenuBarSections.isRival("com.stuible.Disbar"))
    #expect(MenuBarSections.isInApplications("/Applications/Kitty Tools.app"))
    #expect(MenuBarSections.isInApplications("/System/Library/CoreServices/TextInputMenuAgent.app"))
    #expect(
      !MenuBarSections.isInApplications(
        "/Users/me/Library/Developer/Xcode/DerivedData/x/Kitty Tools Dev.app"))
    #expect(!MenuBarSections.isInApplications("/Users/me/Downloads/Kitty Tools.app"))
  }

  /// 15–26 的两条分隔线：收着时收起那条撑开，展开时始终隐藏那条撑开，全部展开都不撑；宽度是屏宽两倍、500–10,000 点
  @Test func dividerLengths() {
    #expect(MenuBarSections.dividerLengths(.collapsed, widestScreen: 1512) == (3024, nil))
    #expect(MenuBarSections.dividerLengths(.expanded, widestScreen: 1512) == (nil, 3024))
    #expect(MenuBarSections.dividerLengths(.expandedAll, widestScreen: 1512) == (nil, nil))
    #expect(MenuBarSections.dividerLengths(.collapsed, widestScreen: 6016).hidden == 10_000)
    #expect(MenuBarSections.dividerLengths(.collapsed, widestScreen: 100).hidden == 500)
  }

  /// 被刘海挡住：图标和刘海那一块横着、竖着都有重叠；推出屏幕的、没大小的、别的屏上的不算
  @Test func coveredByNotch() {
    let notch = CGRect(x: 756, y: 0, width: 200, height: 37)
    #expect(
      MenuBarSections.coveredByNotch(
        [CGRect(x: 900, y: 7, width: 24, height: 24)], notches: [notch]))
    #expect(
      MenuBarSections.coveredByNotch(
        [CGRect(x: 740, y: 7, width: 24, height: 24)], notches: [notch]))
    // 刘海右边、看得见的
    #expect(
      !MenuBarSections.coveredByNotch(
        [CGRect(x: 1000, y: 7, width: 24, height: 24)], notches: [notch]))
    // 被分隔线推出屏幕的、读不到位置的
    #expect(
      !MenuBarSections.coveredByNotch(
        [CGRect(x: -9000, y: 7, width: 24, height: 24)], notches: [notch]))
    #expect(
      !MenuBarSections.coveredByNotch([CGRect(x: 800, y: 7, width: 0, height: 0)], notches: [notch])
    )
    // 另一块屏（竖着对不上）
    #expect(
      !MenuBarSections.coveredByNotch(
        [CGRect(x: 800, y: -1080, width: 24, height: 24)], notches: [notch]))
    #expect(
      !MenuBarSections.coveredByNotch([CGRect(x: 800, y: 7, width: 24, height: 24)], notches: []))
  }

  /// 字母直达：先给每个名字的第一个字母（中文转拼音），撞了取名字里下一个，再按 A–Z 补；后面的名字的首字母不被前面的抢
  @Test func hints() {
    #expect(
      MenuBarSections.hints(for: ["Clash", "Chrome", "微信", "Docker"]) == ["C", "H", "W", "D"])
    // 「Clash」已经占了 C，Chrome 取名字里下一个 H；第二个 Clash 没有空着的字母，按 A–Z 补
    #expect(MenuBarSections.hints(for: ["Clash", "Clash"]) == ["C", "L"])
    #expect(MenuBarSections.hints(for: ["123", ""]) == ["A", "B"])
    let many = (0..<30).map { "App \($0)" }
    #expect(MenuBarSections.hints(for: many).compactMap(\.self).count == 26)
    #expect(MenuBarSections.hints(for: many).last == .some(nil))
  }

  /// 面板分组：自己起的在前（按名字），然后收起、始终隐藏；空的组不出
  @Test func panelGroups() {
    let items: [(id: String, bundle: String, section: MenuBarSections.Section)] = [
      ("a#0", "a", .hidden), ("b#0", "b", .alwaysHidden), ("c#0", "c", .hidden),
      ("c#1", "c", .hidden),
      ("d#0", "d", .alwaysHidden),
    ]
    let groups = MenuBarSections.panelGroups(items, groups: ["c": "Work", "d": "Dev"])
    #expect(groups.map(\.name) == ["Work", nil])
    #expect(groups.map(\.items) == [["c#0", "c#1"], ["a#0"]])
    let separate = MenuBarSections.panelGroups(
      items, groups: ["c": "Work", "d": "Dev"], scope: .alwaysHidden)
    #expect(separate.map(\.name) == ["Dev", nil])
    #expect(separate.map(\.items) == [["d#0"], ["b#0"]])
    #expect(separate.allSatisfy { $0.section == .alwaysHidden })
    #expect(!MenuBarSections.Scope.normal.includes(.alwaysHidden, notched: true))
    #expect(MenuBarSections.Scope.normal.includes(.shown, notched: true))
    #expect(!MenuBarSections.Scope.launcher.includes(.alwaysHidden))
    let off = MenuBarSections.effective(["b": .alwaysHidden], always: false)
    #expect(MenuBarSections.Scope.normal.includes(off["b"]))
    #expect(
      MenuBarSections.automatic(["a", "b"], in: ["a": .hidden, "b": .alwaysHidden]) == ["a"])
    #expect(MenuBarSections.panelGroups([], groups: [:]).isEmpty)
    #expect(
      MenuBarSections.panelGroups([("a#0", "a", .hidden)], groups: [:]).map(\.section) == [.hidden])
  }

  @Test func groupsRoundTrip() {
    let map = ["a.b": "工作", "c.d": "  Dev  \n"]
    let text = MenuBarSections.encodeGroups(map)
    #expect(MenuBarSections.decodeGroups(text) == ["a.b": "工作", "c.d": "Dev"])
    #expect(MenuBarSections.decodeGroups(#"{"a.b": "   ", "bad key": "x"}"#) == [:])
    #expect(MenuBarSections.groupName(String(repeating: "长", count: 60))?.count == 40)
  }

  /// 从面板里点开的那个 App：收着时也放行
  @Test func planRevealsOne() {
    let plan = MenuBarSections.plan(
      running: ["a.b", "c.d", own], sections: ["a.b": .hidden, "c.d": .hidden], state: .collapsed,
      own: own,
      revealing: ["a.b"])
    #expect(plan == .init(holds: true, allowed: ["a.b", own].sorted()))
  }

  /// 搜索里打字、删字时结果条数变了，面板高度直接到位（isTyping，同启动器；2026-12-11）；按 / 进搜索不算打字，照常动画
  @MainActor @Test func panelSearchTypingSnapsHeight() {
    let model = MenuBarPanelModel()
    model.startSearch()
    #expect(!model.isTyping)
    model.type("w")
    #expect(model.isTyping)
  }

  /// 面板里的方向键：每组从新的一行开始，↓ 走到下一组的同一列（没那么多就最后一个），← → 跨组接着走
  @MainActor @Test func panelArrowsFollowRows() {
    let model = MenuBarPanelModel()
    model.compact = false
    func items(_ prefix: String, _ count: Int) -> [MenuBarPanelModel.Item] {
      (0..<count).map {
        .init(id: "\(prefix)\($0)", bundleID: prefix, index: $0, name: prefix, hint: nil)
      }
    }
    model.groups = [
      .init(id: "a", title: "A", items: items("a", 2)),
      .init(id: "b", title: "B", items: items("b", 7)),
    ]
    model.move(.down)
    #expect(model.selection == "a0")
    model.selection = "a1"
    model.move(.down)
    #expect(model.selection == "b1")
    model.move(.down)
    #expect(model.selection == "b6")
    model.move(.up)
    #expect(model.selection == "b1")
    model.selection = "a1"
    model.move(.right)
    #expect(model.selection == "b0")
  }

  @MainActor @Test func compactRowsDriveNavigationAndScrolling() {
    let model = MenuBarPanelModel()
    // 一格 30（28 + 间距 2），四周 4、切换钮一格：140 放得下 3 列
    model.availableWidth = 140
    model.canSwitch = true
    let items = (0..<8).map {
      MenuBarPanelModel.Item(id: "\($0)", bundleID: "a", index: $0, name: "A", hint: nil)
    }
    model.groups = [
      .init(id: "first", title: "", items: Array(items.prefix(2))),
      .init(id: "second", title: "", items: Array(items.dropFirst(2))),
    ]
    #expect(model.strip.rows == [[0, 1, 2], [3, 4, 5], [6, 7]])
    #expect(model.size == CGSize(width: 126, height: 66))
    model.selection = "2"
    model.move(.down)
    #expect(model.selection == "5")
    model.move(.down)
    #expect(model.selection == "7")
    model.availableWidth = 640
    #expect(model.size == CGSize(width: 276, height: 36))
    model.startSearch()
    #expect(model.size.width == 420)
    model.cancelSearch()
    #expect(model.size.width == 276)
    // 没有收起的图标：横条模式下也是一行、同样高（2026-12-21 用户嫌原来那块空状态太高）
    model.groups = []
    #expect(model.size == CGSize(width: 340, height: 36))
    model.compact = false
    #expect(model.size.height > 36)
  }

  @MainActor @Test func cachedSearchRespectsScopeAndReclassification() throws {
    let name = "kitty-tidy-search-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { prefs.removePersistentDomain(forName: name) }
    let tidy = MenuBarTidy(defaults: prefs)
    func rows(_ scope: MenuBarSections.Scope, _ section: MenuBarSections.Section) -> [LauncherItem]
    {
      tidy.matches(
        "kettu", limit: 5, scope: scope,
        available: [
          .init(
            id: "sh.kettu.app#0", bundle: "sh.kettu.app", index: 0, pid: -1, name: "Kettu",
            section: section, notched: false, count: 1)
        ])
    }
    #expect(rows(.normal, .hidden).count == 1)
    #expect(rows(.normal, .alwaysHidden).isEmpty)
    #expect(rows(.alwaysHidden, .alwaysHidden).count == 1)
    #expect(rows(.launcher, .alwaysHidden).isEmpty)
    #expect(rows(.launcher, .shown).count == 1)
    #expect(rows(.normal, .shown).isEmpty)
    #expect(MenuBarSections.loanAction(borrowed: "a#0", moving: "a#0") == .reclassify)
    #expect(MenuBarSections.loanAction(borrowed: "a#0", moving: "a#1") == .restore)
  }

  /// 记下来的图标菜单（D9）：标题收拾过；空的、太长的、太深的、重复的不要；最多 150 条
  @Test func cleanMenu() {
    let read = [
      ["  代理模式 ", "全局"], ["设置…"], ["设置..."], [""], [String(repeating: "长", count: 61)],
      ["a", "b", "c", "d"], ["代理模式", "全局"], ["退出"],
    ]
    #expect(MenuBarSections.cleanMenu(read) == [["代理模式", "全局"], ["设置"], ["退出"]])
    let many = (0..<200).map { ["项 \($0)"] }
    #expect(MenuBarSections.cleanMenu(many).count == MenuBarSections.menuLimit)
    #expect(MenuBarSections.menuTitle("导出 PDF…") == "导出 PDF")
  }

  @Test func menusRoundTrip() {
    let menus = ["io.clash.verge#0": [["代理模式", "全局"], ["退出"]]]
    #expect(MenuBarSections.decodeMenus(MenuBarSections.encodeMenus(menus)) == menus)
    // 键不对、空的、收拾完什么都不剩的丢掉
    #expect(
      MenuBarSections.decodeMenus(#"{"bad key": [["a"]], "a.b#x": [["a"]], "a.b#1": [[""]]}"#)
        .isEmpty)
    #expect(MenuBarSections.iconKey("com.a.b#2")! == ("com.a.b", 2))
    #expect(MenuBarSections.iconKey("com.a.b") == nil)
  }

  /// 条件（D10）：存成的字认得回来、认不出的丢掉；满足任意一条就露；电量只在没充电时算
  @Test func conditions() {
    let all: [MenuBarSections.Condition] = [
      .frontmost, .batteryBelow(20), .charging, .offline, .focus(nil), .focus("work"), .meeting,
      .externalDisplay,
    ]
    for condition in all { #expect(MenuBarSections.Condition(code: condition.code) == condition) }
    #expect(MenuBarSections.Condition(code: "battery<0") == nil)
    #expect(MenuBarSections.Condition(code: "nonsense") == nil)
    let map: [String: [MenuBarSections.Condition]] = [
      "a.b": [.frontmost], "c.d": [.batteryBelow(20)], "e.f": [.offline, .externalDisplay],
    ]
    #expect(MenuBarSections.decodeConditions(MenuBarSections.encodeConditions(map)) == map)
    #expect(
      MenuBarSections.decodeConditions(#"{"a.b": ["x", "frontmost", "frontmost"]}"#) == [
        "a.b": [.frontmost]
      ])
    var signals = MenuBarSections.Signals(frontmost: "a.b", battery: 15, charging: false)
    #expect(MenuBarSections.conditionsMet(map, signals: signals) == ["a.b", "c.d"])
    signals.charging = true
    signals.online = false
    #expect(MenuBarSections.conditionsMet(map, signals: signals) == ["a.b", "e.f"])
  }

  /// 演示模式（D11）：要藏的 App 什么状态都藏，从面板放出来、条件满足也不放
  @Test func planHidesSensitive() {
    let plan = MenuBarSections.plan(
      running: ["a.b", "c.d", own], sections: ["a.b": .shown, "c.d": .hidden], state: .expandedAll,
      own: own, revealing: ["c.d"], hiding: ["a.b"])
    #expect(plan == .init(holds: true, allowed: ["c.d", own].sorted()))
  }

  /// 配置档：存得回来；默认那套在第一个；自动换到第一套条件满足的，都不满足回默认
  @Test func profiles() {
    let profiles: [MenuBarSections.Profile] = [
      .init(name: "外接屏", sections: ["a.b": .hidden], trigger: .externalDisplay),
      .init(name: "", sections: ["a.b": .shown], trigger: nil),
      .init(name: "会议", sections: [:], trigger: .meeting),
    ]
    let decoded = MenuBarSections.decodeProfiles(MenuBarSections.encodeProfiles(profiles))
    #expect(decoded.map(\.name) == ["", "外接屏", "会议"])
    #expect(decoded[1].sections == ["a.b": .hidden] && decoded[1].trigger == .externalDisplay)
    #expect(MenuBarSections.autoProfile(decoded, signals: .init()) == "")
    #expect(MenuBarSections.autoProfile(decoded, signals: .init(meeting: true)) == "会议")
    #expect(
      MenuBarSections.autoProfile(decoded, signals: .init(meeting: true, externalDisplay: true))
        == "外接屏")
    // 按 App 的条件（在前台）不能当配置档的条件；默认那套不带条件
    let odd = MenuBarSections.decodeProfiles(
      #"[{"name": "x", "sections": {}, "trigger": "frontmost"}, {"name": "", "sections": {}, "trigger": "external"}]"#
    )
    #expect(odd.allSatisfy { $0.trigger == nil })
  }

  /// 开会：此刻在进行的、不是全天的、没拒绝的
  @Test func ongoingMeeting() {
    let now = Date(timeIntervalSince1970: 1_000_000)
    func entry(
      _ start: TimeInterval, _ end: TimeInterval, allDay: Bool = false, declined: Bool = false
    )
      -> NextEvent.Entry
    {
      NextEvent.Entry(
        id: "x", title: "", start: now.addingTimeInterval(start), end: now.addingTimeInterval(end),
        isAllDay: allDay, declined: declined)
    }
    #expect(NextEvent.isOngoing([entry(-60, 60)], now: now))
    #expect(!NextEvent.isOngoing([entry(60, 120), entry(-120, -60)], now: now))
    #expect(
      !NextEvent.isOngoing(
        [entry(-60, 60, allDay: true), entry(-60, 60, declined: true)], now: now))
  }

  /// 图标间距（D14）：标准不写；读到的两个数认得回是哪一档，认不出的是 nil
  @Test func spacingLevels() {
    for level in MenuBarSpacing.Level.allCases {
      #expect(
        MenuBarSpacing.Level(spacing: level.values?.spacing, padding: level.values?.padding)
          == level)
    }
    #expect(MenuBarSpacing.Level(spacing: 13, padding: 16) == nil)
    #expect(MenuBarSpacing.Level.standard.values == nil)
  }

  /// 系统开关方式（D2）：照本机探针读到的格式造一份（键值交替：键 {bundle: {_0: id}}，值 {isAllowed, location, menuItemLocations}）
  private func tracked(_ apps: [(String, Bool)]) throws -> Data {
    let items: [Any] = apps.flatMap { bundle, allowed -> [Any] in
      let key: [String: Any] = ["bundle": ["_0": bundle]]
      return [
        key, ["isAllowed": allowed, "location": key, "menuItemLocations": [key]] as [String: Any],
      ]
    }
    return try PropertyListSerialization.data(fromPropertyList: items, format: .binary, options: 0)
  }

  /// 系统开关只在 27 上用（2026-12-21 换成公开接口 + 路径 domain，27.3 实测能用；#101 是私有接口那条在 27.2.1 上没生效）。
  /// 15–26 用分隔线，28 没验过
  /// 收起那排的顺序（2026-12-21 用户「做收起排序」）：拖到第几格就排在第几格（那排去掉拖的那格之后数）
  @Test func reorderingTheHiddenRow() {
    let row = ["a#0", "b#0", "c#0", "d#0"]
    // a 往后拖到 c 后面那格
    #expect(
      MenuBarSections.reordered(row, moving: "a#0", at: 2, previous: [])
        == ["b#0", "c#0", "a#0", "d#0"])
    // d 往前拖到第 1 格
    #expect(
      MenuBarSections.reordered(row, moving: "d#0", at: 1, previous: [])
        == ["a#0", "d#0", "b#0", "c#0"])
    // 从别的排拖来的插进去；原来记着的别的（别的排、没在运行的）照旧接在后面、不重复
    #expect(
      MenuBarSections.reordered(row, moving: "x#0", at: 0, previous: ["z#0", "b#0"])
        == ["x#0", "a#0", "b#0", "c#0", "d#0", "z#0"])
    // 放回原处不变；越界的夹到两头
    #expect(MenuBarSections.reordered(row, moving: "b#0", at: 1, previous: []) == row)
    #expect(
      MenuBarSections.reordered(row, moving: "a#0", at: 99, previous: [])
        == ["b#0", "c#0", "d#0", "a#0"])
    #expect(
      MenuBarSections.reordered(row, moving: "c#0", at: -3, previous: [])
        == ["c#0", "a#0", "b#0", "d#0"])
  }

  /// 设置页布局的格子：拖着那格的中心离哪条格缝近就落在哪；只看位置，空格挪过去以后不来回跳（2026-12-21 自己画的拖动）
  @Test func layoutGridSlots() {
    let step = MenuBarLayoutGrid.step
    // 30 pt 一格、4 pt 间隔：128 宽放 3 格（3 × 34 − 4 = 98），132 宽放 3 格、133 宽也是，166 宽 5 格
    #expect(MenuBarLayoutGrid.columns(width: 98) == 3)
    #expect(MenuBarLayoutGrid.columns(width: 97) == 2)
    #expect(MenuBarLayoutGrid.columns(width: 166) == 5)
    #expect(MenuBarLayoutGrid.columns(width: 0) == 1)
    #expect(MenuBarLayoutGrid.origin(4, columns: 3) == CGPoint(x: step, y: step))
    #expect(MenuBarLayoutGrid.height(0, columns: 3) == 30)
    #expect(MenuBarLayoutGrid.height(4, columns: 3) == 64)
    // 中心在第 2 格中间：落在第 2 格；过了它的右半边：第 3 格
    #expect(MenuBarLayoutGrid.slot(at: CGPoint(x: 2 * step + 15, y: 10), columns: 5, count: 6) == 2)
    #expect(MenuBarLayoutGrid.slot(at: CGPoint(x: 2 * step + 20, y: 10), columns: 5, count: 6) == 3)
    // 第二行开头；拖到最右、最下面夹到末尾；拖到左边外面是第 0 格
    #expect(MenuBarLayoutGrid.slot(at: CGPoint(x: 5, y: step + 10), columns: 5, count: 9) == 5)
    #expect(MenuBarLayoutGrid.slot(at: CGPoint(x: 900, y: 900), columns: 5, count: 6) == 6)
    #expect(MenuBarLayoutGrid.slot(at: CGPoint(x: -40, y: -40), columns: 5, count: 6) == 0)
  }

  /// 15–26 换排挪到哪条线旁边：往收起挪两条边界都试，从哪边来先试哪边的线（2026-12-21 用户 26 上「始终隐藏拖不到收起」）
  @Test func movingAcrossLines() {
    func pairs(_ to: MenuBarSections.Section, _ from: MenuBarSections.Section?) -> [String] {
      MenuBarSections.boundaries(to: to, from: from).map { "\($0.line)-\($0.side)" }
    }
    #expect(pairs(.hidden, .alwaysHidden) == ["always-rightOf", "hidden-leftOf"])
    #expect(pairs(.hidden, .shown) == ["hidden-leftOf", "always-rightOf"])
    #expect(pairs(.hidden, nil) == ["hidden-leftOf", "always-rightOf"])
    #expect(pairs(.shown, .alwaysHidden) == ["hidden-rightOf"])
    #expect(pairs(.alwaysHidden, .shown) == ["always-leftOf"])
  }

  /// 27 上 Wi‑Fi、电池这些系统图标能单独收（2026-12-21 用户「把 Wi‑Fi、电池做成能拖进收起吧」）：按辅助功能标识认、
  /// 名单里记成 com.apple.menuextra.<名字>，白名单少放行它的编号
  @Test func systemItemsHideOnTheirOwn() {
    #expect(MenuBarSections.extraKey("com.apple.menuextra.now-playing") == "nowplaying")
    #expect(MenuBarSections.extraKey("COM.APPLE.MENUEXTRA.WiFi") == "wifi")
    #expect(MenuBarSections.extraKey("com.apple.weather.menu") == nil)
    #expect(MenuBarSections.systemNumber(bundle: "com.apple.menuextra.wifi") == 6)
    #expect(MenuBarSections.systemNumber(bundle: "com.apple.menuextra.battery") == 0)
    #expect(MenuBarSections.systemNumber(bundle: "com.apple.menuextra.nowplaying") == nil)
    #expect(MenuBarSections.systemNumber(bundle: "com.apple.Safari") == nil)
    #expect(MenuBarSections.isBundleID(MenuBarSections.systemBundle("controlcenter")))
    // 收起的 Wi‑Fi 不放行 6，露着的电池照放行；App 不影响编号
    let running = ["com.apple.menuextra.wifi", "com.apple.menuextra.battery", "com.example.app"]
    let plan = MenuBarSections.plan(
      running: running, sections: ["com.apple.menuextra.wifi": .hidden], state: .collapsed,
      own: "kitty")
    #expect(plan.holds && !plan.allowed.contains("com.apple.menuextra.wifi"))
    #expect(
      MenuBarSections.allowedSystemItems(running: running, allowed: plan.allowed)
        == (0..<64).filter { $0 != 6 })
    #expect(
      MenuBarSections.allowedSystemItems(running: ["com.example.app"], allowed: [])
        == Array(0..<64))
  }

  @Test func systemItemsAreSplitOut() {
    let keys = ["wifi", "battery", "now-playing", "controlcenter", "clock"]
    let host = MenuBarItems.App(
      bundleID: "com.apple.MenuBarAgent", name: "MenuBarAgent", pid: 42, count: 5,
      outsideApplications: false,
      frames: (0..<5).map { CGRect(x: 100 + $0 * 30, y: 0, width: 30, height: 24) },
      extras: Dictionary(
        uniqueKeysWithValues: keys.enumerated().compactMap { index, key in
          MenuBarItems.Extra.resolve(identifier: key, label: nil).map { (index, $0) }
        }),
      identifiers: Dictionary(
        uniqueKeysWithValues: keys.enumerated().map { ($0, "com.apple.menuextra.\($1)") }))
    let other = MenuBarItems.App(
      bundleID: "com.example.app", name: "Example", pid: 7, count: 1, outsideApplications: false)
    let listed = MenuBarSections.separatingSystemItems(
      [other, host], hidden: ["com.apple.menuextra.wifi", "com.apple.menuextra.bluetooth"],
      host: 99)
    #expect(
      listed.map(\.bundleID) == [
        "com.example.app", "com.apple.MenuBarAgent", "com.apple.menuextra.wifi",
        "com.apple.menuextra.battery", "com.apple.menuextra.controlcenter",
        "com.apple.menuextra.clock",
        // 收着、此刻没读到的蓝牙照样补一格，进程号用读到的那个系统菜单栏进程
        "com.apple.menuextra.bluetooth",
      ])
    // 进程名下剩下正在播放一格，序号重新从 0 数；拆出来的一格带着它的位置、名字、标识
    let rest = listed[1]
    #expect(rest.count == 1 && rest.frames == [host.frames[2]])
    #expect(rest.identifiers == [0: "com.apple.menuextra.now-playing"])
    let wifi = listed[2]
    #expect(wifi.count == 1 && wifi.pid == 42 && wifi.frames == [host.frames[0]])
    #expect(wifi.extras[0]?.symbol == "wifi")
    #expect(listed.last?.pid == 42 && listed.last?.extras[0] != nil)
    // 没读到系统菜单栏进程时用传进来的；都没有就不补
    #expect(
      MenuBarSections.separatingSystemItems(
        [other], hidden: ["com.apple.menuextra.wifi"], host: 99
      ).last?.pid == 99)
    #expect(
      MenuBarSections.separatingSystemItems(
        [other], hidden: ["com.apple.menuextra.wifi"], host: nil
      ).count == 1)
    // 设置页：拆出来的能拖（不固定），剩下的固定；露着却没读到的系统图标不列成「没在运行」
    let tiles = MenuBarSections.tiles(
      apps: listed.map { ($0.bundleID, $0.count) }, scanned: nil,
      list: ["com.apple.menuextra.wifi": .hidden, "com.apple.menuextra.display": .shown],
      always: false)
    #expect(tiles.first { $0.bundle == "com.apple.menuextra.wifi" }?.section == .hidden)
    #expect(tiles.first { $0.bundle == "com.apple.menuextra.wifi" }?.fixed == false)
    #expect(tiles.first { $0.bundle == "com.apple.MenuBarAgent" }?.fixed == true)
    #expect(!tiles.contains { $0.bundle == "com.apple.menuextra.display" })
  }

  /// 27 上按辅助功能标识在画着的格子里找系统图标：这块屏上恰好一格、没被盖住
  @Test func systemSlotByIdentifier() {
    let strip = CGRect(x: 0, y: 0, width: 1000, height: 24)
    let wifi = CGRect(x: 800, y: 0, width: 30, height: 24)
    let drawn: [(identifier: String?, frame: CGRect)] = [
      ("com.apple.menuextra.wifi", wifi),
      ("com.apple.menuextra.battery", CGRect(x: 830, y: 0, width: 40, height: 24)),
      (nil, CGRect(x: 600, y: 0, width: 30, height: 24)),
      // 另一块屏上的那份
      ("com.apple.menuextra.wifi", CGRect(x: 1800, y: 0, width: 30, height: 24)),
    ]
    #expect(MenuBarSections.systemSlot("wifi", in: drawn, strip: strip, notches: []) == wifi)
    #expect(MenuBarSections.systemSlot("clock", in: drawn, strip: strip, notches: []) == nil)
    // 在刘海后面不算
    #expect(
      MenuBarSections.systemSlot(
        "wifi", in: drawn, strip: strip, notches: [CGRect(x: 790, y: 0, width: 60, height: 24)])
        == nil)
  }

  @Test func orderIsReadStrictly() {
    #expect(MenuBarSections.decodeOrder("") == [])
    #expect(MenuBarSections.decodeOrder("{\"a\": 1}") == [])
    // 不是「bundle id#序号」的、bundle id 不合规的、重复的都丢
    #expect(
      MenuBarSections.decodeOrder(#"["com.a#0","com.a#0","bad","x y#1","com.b#-1","com.b#2"]"#)
        == ["com.a#0", "com.b#2"])
    let many = (0..<500).map { "com.app\($0)#0" }
    #expect(
      MenuBarSections.decodeOrder(MenuBarSections.encodeOrder(many)).count
        == MenuBarSections.maxOrder)
    #expect(MenuBarSections.encodeOrder([]) == "")
    #expect(
      MenuBarSections.decodeOrder(MenuBarSections.encodeOrder(["com.a#1", "com.b#0"])) == [
        "com.a#1", "com.b#0",
      ])
  }

  @Test func iconsFollowTheOrder() {
    let icons = [("com.a", 0), ("com.b", 0), ("com.b", 1), ("com.c", 0), ("com.d", 0)]
    // 27 上一个 App 一格（bundle#0）：它的几个图标跟着 App 走、App 里照原来的先后；没排过的接在后面、照原来的先后
    let sorted = MenuBarSections.ordered(icons, by: ["com.c#0", "com.b#0"]) { ($0.0, $0.1) }
    #expect(
      sorted.map { "\($0.0)#\($0.1)" } == ["com.c#0", "com.b#0", "com.b#1", "com.a#0", "com.d#0"])
    // 15–26 一个图标一格：各排各的
    let split = MenuBarSections.ordered(icons, by: ["com.b#1", "com.a#0", "com.b#0"]) {
      ($0.0, $0.1)
    }
    #expect(
      split.map { "\($0.0)#\($0.1)" } == ["com.b#1", "com.a#0", "com.b#0", "com.c#0", "com.d#0"])
    #expect(MenuBarSections.ordered(icons, by: []) { ($0.0, $0.1) }.map(\.0) == icons.map(\.0))
  }

  @Test func systemSwitchVersions() {
    func supported(_ major: Int, _ minor: Int, _ patch: Int = 0) -> Bool {
      MenuBarSystemSwitch.supports(
        OperatingSystemVersion(majorVersion: major, minorVersion: minor, patchVersion: patch))
    }
    #expect(!supported(26, 9))
    #expect(supported(27, 0, 1))
    #expect(supported(27, 0))
    #expect(supported(27, 1))
    #expect(supported(27, 2, 1))
    #expect(supported(27, 3))
    #expect(supported(27, 4))
    #expect(!supported(28, 0))
  }

  @Test func corruptSwitchesCannotBeUsedForRestoration() throws {
    let key = ["bundle": ["_0": "a.b"]]
    let duplicate = try tracked([("a.b", true), ("a.b", false)])
    for items: [Any] in [
      [key, ["location": key]], [key, ["isAllowed": 1]], [key, ["isAllowed": "yes"]],
      [["unknown": "key"], ["isAllowed": true]],
    ] {
      let data = try PropertyListSerialization.data(
        fromPropertyList: items, format: .binary, options: 0)
      #expect(MenuBarSystemSwitch.allowed(in: data) == nil)
      #expect(MenuBarSystemSwitch.setting(["a.b": false], in: data) == nil)
    }
    // 同一个 App 记了两条：都开着才算开着，拨的时候两条一起拨
    #expect(MenuBarSystemSwitch.allowed(in: duplicate) == ["a.b": false])
    let opened = try #require(MenuBarSystemSwitch.setting(["a.b": true], in: duplicate))
    #expect(MenuBarSystemSwitch.allowed(in: opened) == ["a.b": true])
  }

  /// 装在别的 App 里的小助手没有自己的一条开关：拨外层 App 的；外层自己的图标要露着、不止一个 App 列着它的不动
  @Test func helperUsesItsOwnersSwitch() throws {
    func key(_ id: String) -> [String: Any] { ["bundle": ["_0": id]] }
    func entry(_ id: String, _ places: [String]) -> [Any] {
      [key(id), ["isAllowed": true, "menuItemLocations": places.map(key)] as [String: Any]]
    }
    let data = try PropertyListSerialization.data(
      fromPropertyList: entry("outer", ["outer", "helper", "shared"]) + entry("other", ["shared"])
        + entry("own", ["own"]) + entry("pair", ["one", "two"]), format: .binary, options: 0)
    func switches(_ hide: Set<String>, shown: Set<String> = []) -> Set<String> {
      MenuBarSystemSwitch.switches(for: hide, shown: shown, in: data)
    }
    #expect(switches(["own", "helper"]) == ["own", "outer"])
    #expect(switches(["helper"], shown: ["outer"]) == ["helper"])
    #expect(switches(["shared", "gone"]) == ["shared", "gone"])
    // 一条开关管着两个小助手：另一个要露着就不动它
    #expect(switches(["one"], shown: ["two"]) == ["one"])
    #expect(switches(["one", "two"]) == ["pair"])
    // 要藏的是外层自己、里面的小助手要露着：一关两个都没了，不动
    #expect(switches(["outer"]) == ["outer"])
    #expect(switches(["outer"], shown: ["helper"]).isEmpty)
    // 复查菜单栏认没认时也按那条开关算，不然小助手的图标谁也不看
    let shut = try #require(
      MenuBarSystemSwitch.setting(["outer": false, "own": false, "pair": false], in: data))
    let closed = MenuBarSystemSwitch.closed(
      [("helper", 1), ("own", 2), ("one", 3), ("shared", 4)], ledger: ["outer", "own"], in: shut)
    #expect(closed.map(\.bundle) == ["outer", "own"] && closed.map(\.pid) == [1, 2])
    #expect(MenuBarSystemSwitch.isIgnored(closed, fresh: ["outer"], drawn: [1, 2]) == true)
    #expect(MenuBarSystemSwitch.isIgnored(closed, fresh: ["outer"], drawn: [2]) == false)
  }

  /// 菜单栏自动隐藏时图标的窗口可能停在屏幕上沿外面：照样认得出是哪块屏
  @Test func parkedIconsBelongToTheScreenBelow() {
    let main = CGRect(x: 0, y: 0, width: 1512, height: 982)
    let above = CGRect(x: 0, y: 982, width: 1920, height: 1080)
    func at(_ y: CGFloat) -> CGPoint {
      MenuBarSections.inScreen(CGPoint(x: 900, y: y), screens: [above, main])
    }
    #expect(at(970) == CGPoint(x: 900, y: 970))
    #expect(at(994) == CGPoint(x: 900, y: 981))
    #expect(at(2050) == CGPoint(x: 900, y: 2050))
    #expect(MenuBarSections.inScreen(CGPoint(x: -50, y: 5), screens: [main]).x == -50)
  }

  /// 系统没认开关 = Kitty 关掉的一个都没下去；只剩一两个赖着的不算，不能为了它把整排都放出来。刚关的还没读到图标、菜单栏一格都
  /// 没读到时看不出来（nil），不能当成认了，也不能当成没认
  @Test func oneStubbornIconIsNotARefusal() {
    let off: [(bundle: String, pid: pid_t)] = [("a", 1), ("b", 2)]
    func ignored(_ fresh: Set<String>, _ drawn: Set<pid_t>) -> Bool? {
      MenuBarSystemSwitch.isIgnored(off, fresh: fresh, drawn: drawn)
    }
    #expect(ignored(["a", "b"], [1, 2, 3]) == true)
    #expect(ignored(["a", "b"], [2, 3]) == false)
    // 只刚关了赖着的那个，别的早就下去了
    #expect(ignored(["b"], [2, 3]) == false)
    #expect(ignored(["c"], [1, 2, 3]) == nil)
    #expect(ignored(["a"], []) == nil)
    #expect(MenuBarSystemSwitch.isIgnored([], fresh: ["a"], drawn: [3]) == nil)
  }

  @Test @MainActor func systemSwitchFallbackPreservesLedger() throws {
    let name = "kitty-system-switch-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { prefs.removePersistentDomain(forName: name) }
    prefs.set("systemSwitch", forKey: Prefs.menuBarTidyEngine)
    prefs.set(["a.b"], forKey: Prefs.menuBarTidySwitchedOff)
    prefs.set("unchanged", forKey: Prefs.menuBarTidySections)
    #expect(!MenuBarSystemSwitch.fallBackIfUnavailable(prefs, available: true))
    #expect(prefs.string(forKey: Prefs.menuBarTidyEngine) == "systemSwitch")
    #expect(MenuBarSystemSwitch.fallBackIfUnavailable(prefs, available: false))
    #expect(prefs.object(forKey: Prefs.menuBarTidyEngine) == nil)
    #expect(!MenuBarSystemSwitch.fallBackIfUnavailable(prefs, available: false))
    #expect(MenuBarSystemSwitch.ledger(prefs) == ["a.b"])
    #expect(prefs.string(forKey: Prefs.menuBarTidySections) == "unchanged")

    // 只在实现不可用时走真实入口，不弹文件面板，不访问系统偏好。
    guard !MenuBarSystemSwitch.isAvailable else { return }
    let tidy = MenuBarTidy(defaults: prefs)
    tidy.useSystemSwitch()
    #expect(!tidy.usesSystemSwitch)
    #expect(prefs.object(forKey: Prefs.menuBarTidyEngine) == nil)
    #expect(MenuBarSystemSwitch.restore(prefs) == ["a.b"])
    #expect(MenuBarSystemSwitch.ledger(prefs) == ["a.b"])
    tidy.pendingSwitchReview = ["a.b"]
    tidy.confirmSwitchReview()
    #expect(tidy.pendingSwitchReview.isEmpty)
    #expect(MenuBarSystemSwitch.ledger(prefs).isEmpty)
  }

  /// 实机只读自检（按需，TEST_RUNNER_KITTY_LIVE_SYSTEM_SWITCH=1，27 上）：Kitty 自己（测试宿主 = Dev 版的授权身份）读不读得到系统开关
  /// ——2026-12-21 本机 27.3：没在打开面板里选过那份文件时公开、私有两种读法都读不到（用户的终端读得到，是它自己的授权），
  /// 所以第一次要 requestAccess；扫描时系统菜单栏进程的几格认不认得出名字（27.3 每格外面包一层组）。只读，不拨开关、不碰偏好
  @Test(.enabled(if: ProcessInfo.processInfo.environment["KITTY_LIVE_SYSTEM_SWITCH"] != nil))
  @MainActor func liveSystemSwitchRead() async throws {
    let allowed = MenuBarSystemSwitch.read().flatMap(MenuBarSystemSwitch.allowed(in:))
    print("system-switch-probe: 读得到 \(allowed != nil)，\(allowed?.count ?? 0) 个 App")
    let hosts = MenuBarItems.candidates().filter {
      MenuBarSections.systemHosts.contains($0.bundleID)
    }
    let apps = await MenuBarItems.scan(hosts)
    for app in apps {
      let names = app.extras.sorted { $0.key < $1.key }.map(\.value.name)
      print("system-switch-probe: \(app.bundleID) \(app.count) 格：\(names)")
    }
    #expect(apps.contains { $0.count > 0 && $0.extras.count == $0.count })
  }

  /// 没收成时说哪一种（2026-12-28 用户截图：原来四种都说「系统拒绝了」）
  @Test @MainActor func failureKinds() {
    func kind(
      usesSwitch: Bool = false, refusals: Int = 0, answered: Int = 0, refused: Bool = false,
      misses: Int = 0, ignored: Bool = false
    ) -> MenuBarTidy.Block? {
      MenuBarTidy.failure(
        usesSwitch: usesSwitch, refusals: refusals, answered: answered, allowListRefused: refused,
        misses: misses, ignored: ignored)
    }
    #expect(kind(refusals: 2, answered: 2) == nil)
    #expect(kind(refusals: 3, answered: 3) == .refused)
    // 中间有一次没回话：不能说成被拒
    #expect(kind(refusals: 3, answered: 2) == .unanswered)
    #expect(kind(refusals: 3, answered: 0) == .unanswered)
    // 系统开关不行、白名单没被拒过：换回白名单（fallBackToAllowList），不算收不了
    #expect(kind(usesSwitch: true, refusals: 3, answered: 3, misses: 3, ignored: true) == nil)
    #expect(kind(usesSwitch: true, refused: true, misses: 2) == nil)
    #expect(kind(usesSwitch: true, refused: true, misses: 3) == .switchFailed)
    #expect(kind(usesSwitch: true, refused: true, misses: 3, ignored: true) == .ignored)
    // 每一种都有自己的话；有办法的才给按钮
    let kinds: [MenuBarTidy.Block] = [.refused, .unanswered, .switchFailed, .ignored]
    #expect(Set(kinds.map { String(localized: MenuBarTidyTab.blockWording($0)) }).count == 4)
    #expect((MenuBarTidyTab.blockButton(.refused) != nil) == MenuBarSystemSwitch.isAvailable)
    #expect(MenuBarTidyTab.blockButton(.switchFailed) != nil)
    #expect(MenuBarTidyTab.blockButton(.ignored) == nil)
  }

  @Test func systemSwitchData() throws {
    let data = try tracked([("a.b", true), ("c.d", false), ("e.f", true)])
    #expect(MenuBarSystemSwitch.allowed(in: data) == ["a.b": true, "c.d": false, "e.f": true])
    let changed = try #require(MenuBarSystemSwitch.setting(["a.b": false, "x.y": false], in: data))
    #expect(MenuBarSystemSwitch.allowed(in: changed) == ["a.b": false, "c.d": false, "e.f": true])
    // 只动 isAllowed：别的字段原样
    let items = try #require(
      try PropertyListSerialization.propertyList(from: changed, format: nil) as? [[String: Any]])
    #expect(items.count == 6 && (items[1]["menuItemLocations"] as? [Any])?.count == 1)
    // 一个都没变：nil（不写）
    #expect(MenuBarSystemSwitch.setting(["a.b": true], in: data) == nil)
    #expect(MenuBarSystemSwitch.allowed(in: Data("x".utf8)) == nil)
  }

  /// 只关开着的、只开账上的：用户自己关掉的不记账、不打开
  @Test func systemSwitchPlan() {
    let allowed = ["a.b": true, "c.d": false, "e.f": false, "g.h": true]
    // 收起 a.b 和 c.d（c.d 是用户自己关的）；e.f 是上次 Kitty 关的、这次不藏了
    let plan = MenuBarSystemSwitch.plan(
      hide: ["a.b", "c.d"], switchedOff: ["e.f"], allowed: allowed)
    #expect(plan.changes == ["a.b": false, "e.f": true])
    #expect(plan.switchedOff == ["a.b"])
    // 全部露出来：账上的打开、清账；用户关的照旧关着
    let open = MenuBarSystemSwitch.plan(
      hide: [], switchedOff: ["a.b"], allowed: ["a.b": false, "c.d": false])
    #expect(open.changes == ["a.b": true] && open.switchedOff.isEmpty)
    // 系统没记过的 App 拨不了
    #expect(
      MenuBarSystemSwitch.plan(hide: ["z.z"], switchedOff: [], allowed: allowed).changes.isEmpty)
  }

  /// 同一个 App 记了一条开、一条关：图标还露着，照样要关；两条都关着的是用户自己关的，不碰
  @Test func systemSwitchWithTwoEntries() throws {
    let data = try tracked([("a.b", true), ("a.b", false), ("c.d", false), ("c.d", false)])
    let allowed = try #require(MenuBarSystemSwitch.allowed(in: data))
    let open = MenuBarSystemSwitch.open(in: data)
    #expect(allowed["a.b"] == false && open == ["a.b"])
    let plan = MenuBarSystemSwitch.plan(
      hide: ["a.b", "c.d"], switchedOff: [], allowed: allowed, open: open)
    #expect(plan.changes == ["a.b": false] && plan.switchedOff == ["a.b"])
    let shut = try #require(MenuBarSystemSwitch.setting(plan.changes, in: data))
    #expect(MenuBarSystemSwitch.open(in: shut).isEmpty)
  }

  /// 名单几段 JSON 按长字走导出（4096 字的上限装不下几套配置档）
  @Test func listsExportAsText() {
    for key in [
      Prefs.menuBarTidySections, Prefs.menuBarTidyGroups, Prefs.menuBarTidyConditions,
      Prefs.menuBarTidyProfiles,
    ] {
      #expect(SettingsArchive.kinds[key] == .text)
    }
  }

  /// 记菜单只新记两次都一样的项；读空的不动；读完的拿掉菜单里没了的，没读完的一条不丢
  @Test func rememberedMenu() {
    let first = [["代理", "全局"], ["复制: 密码123"], ["退出"]]
    let second = [["代理", "全局"], ["复制: 别的"], ["退出"]]
    // 第一次：没有上一次可比，什么都不记
    #expect(
      MenuBarSections.rememberedMenu(existing: nil, previous: nil, read: first, finished: true)
        == nil)
    // 第二次：两次一样的记下，变了的（剪贴板内容）不记
    let kept = MenuBarSections.rememberedMenu(
      existing: nil, previous: first, read: second, finished: true)
    #expect(kept == [["代理", "全局"], ["退出"]])
    // 读空的：不动
    #expect(
      MenuBarSections.rememberedMenu(existing: kept, previous: second, read: [], finished: true)
        == kept)
    // 读完、菜单里没了「全局」：拿掉；没读完：一条不丢
    #expect(
      MenuBarSections.rememberedMenu(
        existing: kept, previous: second, read: [["退出"]], finished: true)
        == [["退出"]])
    #expect(
      MenuBarSections.rememberedMenu(
        existing: kept, previous: second, read: [["退出"]], finished: false)
        == kept)
    #expect(!MenuBarSections.remembersMenu(of: "org.p0deje.Maccy", excluded: []))
    #expect(!MenuBarSections.remembersMenu(of: "io.clash.verge", excluded: ["io.clash.verge"]))
    #expect(MenuBarSections.remembersMenu(of: "io.clash.verge", excluded: []))
  }

  /// 前台 App 的菜单标题照着平移到每块屏的菜单栏上
  @Test func replicatedMenus() {
    let strips = [
      CGRect(x: 0, y: 0, width: 1512, height: 37), CGRect(x: 1512, y: 0, width: 1920, height: 25),
    ]
    let menus = [CGRect(x: 40, y: 0, width: 50, height: 37)]
    #expect(
      MenuBarSections.replicated(menus, across: strips)
        == [
          CGRect(x: 40, y: 0, width: 50, height: 37), CGRect(x: 1552, y: 0, width: 50, height: 37),
        ])
    #expect(MenuBarSections.replicated(menus, across: []) == menus)
  }

  /// 空白处：在菜单栏那一条上、不在任何占着的东西上（四周留 4 点）
  @Test func emptySpace() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let occupied = [
      CGRect(x: 0, y: 0, width: 300, height: 37), CGRect(x: 1100, y: 0, width: 400, height: 37),
    ]
    #expect(MenuBarSections.isEmpty(CGPoint(x: 700, y: 10), strip: strip, occupied: occupied))
    #expect(!MenuBarSections.isEmpty(CGPoint(x: 302, y: 10), strip: strip, occupied: occupied))
    #expect(!MenuBarSections.isEmpty(CGPoint(x: 700, y: 40), strip: strip, occupied: occupied))
  }

  /// 没读到的都算占着：菜单没读到、或读到的不在菜单栏上 → 左半条；图标一个都没读到 → 整条
  @Test func unreadBarIsNotEmptySpace() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let menus = [CGRect(x: 40, y: 0, width: 50, height: 37)]
    let items = [CGRect(x: 1300, y: 0, width: 30, height: 37)]
    func empty(_ x: CGFloat, _ menus: [CGRect], _ items: [CGRect]) -> Bool {
      MenuBarSections.isEmpty(
        CGPoint(x: x, y: 10), strip: strip,
        occupied: MenuBarSections.taken(menus: menus, items: items, strips: [strip]))
    }
    #expect(empty(500, menus, items) && empty(1000, menus, items))
    #expect(!empty(60, menus, items) && !empty(1310, menus, items))
    #expect(!empty(500, [], items) && empty(1000, [], items))
    #expect(!empty(500, [CGRect(x: 40, y: 900, width: 50, height: 22)], items))
    #expect(!empty(500, menus, []) && !empty(1000, menus, []))
    // 位置没量到的记成 .zero：不能当成读到了
    #expect(!empty(60, [.zero, .zero], items) && !empty(1000, menus, [.zero]))
  }

  /// 系统图标那一段：最左边那个系统图标到菜单栏右端；别的屏上的不算
  @Test func systemZone() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let zone = MenuBarSections.systemZone(
      [
        CGRect(x: 1400, y: 0, width: 30, height: 37), CGRect(x: 1300, y: 0, width: 30, height: 37),
        CGRect(x: 2000, y: 0, width: 30, height: 24),
      ], strip: strip)
    #expect(zone == CGRect(x: 1296, y: 0, width: 216, height: 37))
    #expect(MenuBarSections.systemZone([], strip: strip) == nil)
  }

  /// 滚动：手指往下拉够 8 点展开、往上推收起；自然滚动开关两种方向；一次手势只算一下，停 0.3 s 算下一次
  @Test func scrollGesture() {
    var state = MenuBarSections.Scroll()
    #expect(MenuBarSections.scroll(&state, deltaY: 5, natural: true, at: 0) == nil)
    #expect(MenuBarSections.scroll(&state, deltaY: 5, natural: true, at: 0.05) == .expand)
    #expect(MenuBarSections.scroll(&state, deltaY: 20, natural: true, at: 0.1) == nil)
    #expect(MenuBarSections.scroll(&state, deltaY: 10, natural: true, at: 0.5) == .expand)
    var other = MenuBarSections.Scroll()
    #expect(MenuBarSections.scroll(&other, deltaY: 10, natural: false, at: 0) == .collapse)
    var up = MenuBarSections.Scroll()
    #expect(MenuBarSections.scroll(&up, deltaY: -10, natural: true, at: 0) == .collapse)
  }

  /// 搜索（D9）：图标按 App 名字配（拼音也认）；菜单项至少一个词对上标题、别的词对上 App 或上级菜单；只打 App 名字不列菜单项
  @MainActor @Test func searchMatches() {
    let rows =
      MenuBarSearch.iconRows(
        [("io.clash.verge#0", "Clash Verge"), ("com.tencent.xinWeChat#0", "微信")], paths: [:])
      + MenuBarSearch.menuRows(
        ["io.clash.verge#0": [["代理模式", "全局"], ["退出"]]], names: ["io.clash.verge#0": "Clash Verge"],
        paths: [:])
    #expect(MenuBarSearch.matched(rows, query: "clash").map(\.title) == ["Clash Verge"])
    #expect(MenuBarSearch.matched(rows, query: "weixin").map(\.title) == ["微信"])
    #expect(MenuBarSearch.matched(rows, query: "全局").map(\.title) == ["全局"])
    #expect(MenuBarSearch.matched(rows, query: "clash 全局").map(\.title) == ["全局"])
    #expect(MenuBarSearch.matched(rows, query: "dailimoshi 全局").map(\.title) == ["全局"])
    #expect(MenuBarSearch.matched(rows, query: "微信 全局").isEmpty)
    let global = MenuBarSearch.matched(rows, query: "全局")[0]
    #expect(global.subtitle == "Clash Verge › 代理模式")
    #expect(MenuBarSearch.target(global.target)! == ("io.clash.verge#0", ["代理模式", "全局"]))
    #expect(MenuBarSearch.target("io.clash.verge#0")! == ("io.clash.verge#0", nil))
    #expect(MenuBarSearch.target("garbage") == nil)
  }

  /// 面板里的搜索：/ 进来、打字出结果、Esc 先清空再退出
  @MainActor @Test func panelSearch() {
    let model = MenuBarPanelModel()
    var resized = 0
    model.onResize = { resized += 1 }
    model.search = { query in
      query == "c"
        ? [LauncherItem(kind: .menuBarItem, target: "a.b#0", title: "Clash", subtitle: "")] : []
    }
    model.startSearch()
    #expect(model.query == "" && resized == 1)
    model.type("c")
    #expect(
      model.results.count == 1 && model.resultSelection == model.results[0].id && resized == 2)
    var ran: String?
    model.onRun = { ran = $0 }
    model.runResult()
    #expect(ran == "a.b#0")
    model.cancelSearch()
    #expect(model.query == "" && model.results.isEmpty)
    model.cancelSearch()
    #expect(model.query == nil)
  }

  /// 面板的高：每组一个标题 + 几行格子 + 底下一行；没有图标时一块空状态
  @Test func panelHeight() {
    let one = MenuBarPanelLayout.height(itemsPerGroup: [3])
    let six = MenuBarPanelLayout.height(itemsPerGroup: [6])
    #expect(six - one == MenuBarPanelLayout.tile.height + MenuBarPanelLayout.gap)
    let two = MenuBarPanelLayout.height(itemsPerGroup: [3, 1])
    #expect(two - one == MenuBarPanelLayout.title + MenuBarPanelLayout.tile.height + 8)
    #expect(
      MenuBarPanelLayout.height(itemsPerGroup: []) == MenuBarPanelLayout.height(itemsPerGroup: [0]))
  }

  /// 「展开后自动收回」的档：0 是不自动，默认的 10 秒在里面
  @Test func rehideChoices() {
    #expect(MenuBarSections.rehideChoices.contains(0))
    #expect(MenuBarSections.rehideChoices.contains(10))
    // 每一档有自己的名字（「点别处时」存成 -1，不能写成「-1 秒」）
    let titles = MenuBarSections.rehideChoices.map(MenuBarTidyTab.rehideTitle)
    #expect(Set(titles).count == titles.count)
    #expect(!titles.contains { $0.contains("-") })
  }

  /// 15–26：重开后只有跑到左边去的才挪回原来那段；没记过、没量到、往右的都不动
  @Test func strayedOnlyMovesBackRight() {
    typealias S = MenuBarSections
    #expect(S.strayed(was: .shown, now: .hidden) == .shown)
    #expect(S.strayed(was: .shown, now: .alwaysHidden) == .shown)
    #expect(S.strayed(was: .hidden, now: .alwaysHidden) == .hidden)
    #expect(S.strayed(was: .hidden, now: .shown) == nil)
    #expect(S.strayed(was: .hidden, now: .hidden) == nil)
    #expect(S.strayed(was: nil, now: .alwaysHidden) == nil)
    #expect(S.strayed(was: .shown, now: nil) == nil)
    // 新出现的：往哪边都挪到定好的那段
    #expect(S.strayed(was: .shown, now: .alwaysHidden, isNew: true) == .shown)
    #expect(S.strayed(was: .hidden, now: .shown, isNew: true) == .hidden)
    #expect(S.strayed(was: .hidden, now: .hidden, isNew: true) == nil)
    #expect(S.strayed(was: .shown, now: nil, isNew: true) == nil)
    #expect(S.strayed(was: nil, now: .hidden, isNew: true) == nil)
  }

  /// 15–26「新出现的图标」：常显、收起照选的；问我没答之前收着，系统摆在右边的不动
  @Test func onlyLeftmostUnknownIconsAreNew() {
    func icon(_ id: CGWindowID, _ x: CGFloat) -> MenuBarSections.StatusWindow {
      .init(id: id, pid: 1, frame: CGRect(x: x, y: 0, width: 30, height: 24))
    }
    let item = icon(9, -500)
    // 排在最左：新的
    #expect(MenuBarSections.isNew(item, in: [item, icon(1, -470), icon(2, 900)], old: [1, 2, 9]))
    // 左边还有早就在的：系统记得它的位置，用户以前摆过
    #expect(!MenuBarSections.isNew(item, in: [icon(1, -530), item, icon(2, 900)], old: [1, 2]))
    // 左边那个也是刚出现的：两个一起新装，都算新的
    #expect(MenuBarSections.isNew(item, in: [icon(3, -530), item, icon(2, 900)], old: [2]))
  }

  @Test func newIconsHome() {
    typealias S = MenuBarSections
    for now in S.Section.allCases {
      #expect(S.home(rule: .shown, now: now) == .shown)
      #expect(S.home(rule: .hidden, now: now) == .hidden)
    }
    #expect(S.home(rule: .ask, now: .shown) == .shown)
    #expect(S.home(rule: .ask, now: .hidden) == .hidden)
    #expect(S.home(rule: .ask, now: .alwaysHidden) == .hidden)
  }

  /// 15–26 记着的段：没记过的记下来，用户拖过才改；跑了位、还落在那儿的不算用户放的，他自己又挪到别处的照新的
  @Test func placesOnlyChangeWhenTheUserMovedThem() {
    typealias S = MenuBarSections
    #expect(S.remembered(nil, now: .hidden, learning: false, strayedTo: nil) == .hidden)
    #expect(S.remembered(.shown, now: .hidden, learning: false, strayedTo: nil) == .shown)
    #expect(S.remembered(.shown, now: .hidden, learning: true, strayedTo: nil) == .hidden)
    #expect(S.remembered(.shown, now: .hidden, learning: true, strayedTo: .hidden) == .shown)
    #expect(
      S.remembered(.shown, now: .hidden, learning: true, strayedTo: .alwaysHidden) == .hidden)
  }

  /// 从 15–26 升到 27：照那边记的位置写名单，几个图标取露得最多的那一段；认不出是谁的系统图标不管
  @Test func placesBecomeTheListAfterUpgrading() {
    let list = MenuBarSections.list(from: [
      "com.tencent.xinWeChat#0": .hidden, "io.clash#0": .alwaysHidden,
      "eu.exelban.Stats#0": .hidden, "eu.exelban.Stats#1": .shown,
      "com.apple.menuextra.wifi": .hidden, "com.apple.menuextra.nowplaying": .hidden,
      "com.apple.controlcenter#3": .hidden, "bad id/": .hidden,
    ])
    #expect(
      list == [
        "com.tencent.xinWeChat": .hidden, "io.clash": .alwaysHidden, "eu.exelban.Stats": .shown,
        "com.apple.menuextra.wifi": .hidden,
      ])
  }

  /// 27.2 刘海屏：图标顶到刘海边上就是满了，放不下的整个不见；别的屏上的、没有刘海的不算
  @Test func fullWhenIconsReachTheNotch() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 38)
    let notch = CGRect(x: 656, y: 0, width: 200, height: 38)
    func icon(_ x: CGFloat, y: CGFloat = 7) -> CGRect {
      CGRect(x: x, y: y, width: 30, height: 24)
    }
    #expect(MenuBarSections.isFull([icon(870), icon(900)], strip: strip, notches: [notch]))
    #expect(!MenuBarSections.isFull([icon(960), icon(990)], strip: strip, notches: [notch]))
    #expect(!MenuBarSections.isFull([icon(870, y: 907)], strip: strip, notches: [notch]))
    #expect(!MenuBarSections.isFull([icon(870)], strip: strip, notches: []))
    #expect(!MenuBarSections.isFull([], strip: strip, notches: [notch]))
  }

  /// 27：被系统收进「«」的都报「«」的框，叠在一起的才算；挨着的、别的屏上的不算
  @Test func overflowedIconsShareTheIndicatorFrame() {
    let strip = CGRect(x: 0, y: 0, width: 1000, height: 24)
    let more = CGRect(x: 600, y: 0, width: 20, height: 24)
    let drawn: [(pid: Int32, frame: CGRect)] = [
      (1, more), (2, more), (3, more),
      (4, CGRect(x: 620, y: 0, width: 30, height: 24)),
      (5, CGRect(x: 649, y: 0, width: 30, height: 24)),
      (6, more.offsetBy(dx: 1000, dy: 0)), (7, more.offsetBy(dx: 1000, dy: 0)),
    ]
    #expect(MenuBarSections.overflowed(in: drawn, strip: strip) == [1, 2, 3])
    #expect(MenuBarSections.overflowed(in: Array(drawn[3...]), strip: strip).isEmpty)
  }

  // MARK: - 面板点开一个图标（2026-12-12）

  @MainActor @Test func activationIsSingleAndIgnoresLearnedPress() throws {
    let name = "kitty-tidy-click-\(UUID().uuidString)"
    let prefs = try #require(UserDefaults(suiteName: name))
    defer { prefs.removePersistentDomain(forName: name) }
    let app = "sh.kettu.app"
    prefs.set([app: "press"], forKey: "menuBarTidyPressMethods")
    let tidy = MenuBarTidy(defaults: prefs)
    #expect(tidy.activation(for: app) == .click)
    tidy.useAccessibility(true, for: app)
    #expect(tidy.activation(for: app) == .accessibility)
    #expect(tidy.activation(for: "other.app") == .click)
    tidy.useAccessibility(false, for: app)
    #expect(tidy.activation(for: app) == .click)
  }

  @Test func shownOnlyOnTheBarAndClearOfTheNotch() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let notch = CGRect(x: 656, y: 0, width: 200, height: 37)
    #expect(
      MenuBarSections.isShown(
        CGRect(x: 1200, y: 6, width: 24, height: 24), strips: [strip], notches: [notch]))
    // 刘海后面（展开了也放不下的）、屏幕外（还推在左边）、读不到位置：都不算露着
    #expect(
      !MenuBarSections.isShown(
        CGRect(x: 700, y: 6, width: 24, height: 24), strips: [strip], notches: [notch]))
    #expect(
      !MenuBarSections.isShown(
        CGRect(x: -400, y: 6, width: 24, height: 24), strips: [strip], notches: [notch]))
    #expect(!MenuBarSections.isShown(.zero, strips: [strip], notches: []))
  }

  // MARK: - 15–26 临时挪一个图标（2026-12-13）

  private func window(_ id: UInt32, _ pid: Int32, x: CGFloat, width: CGFloat = 24)
    -> MenuBarSections.StatusWindow
  {
    .init(id: id, pid: pid, frame: CGRect(x: x, y: 0, width: width, height: 37))
  }

  @Test func findsTheIconsWindowNearestItsFrame() {
    let windows = [window(1, 10, x: 100), window(2, 10, x: 140), window(3, 20, x: 141)]
    #expect(
      MenuBarSections.statusWindow(
        of: 10, near: CGRect(x: 138, y: 0, width: 24, height: 37), in: windows)?.id == 2)
    #expect(MenuBarSections.statusWindow(of: 30, near: .zero, in: windows) == nil)
    // 26 上窗口两边留白不一样宽，中心差到 8 点：只有一扇对得上时认；两扇都在附近的不猜
    let icon = CGRect(x: 100, y: 0, width: 24, height: 37)
    let wide = window(4, 10, x: 96, width: 48)
    #expect(MenuBarSections.statusWindow(of: 10, near: icon, in: [wide]) == wide)
    #expect(
      MenuBarSections.statusWindow(of: 10, near: icon, in: [wide, window(5, 10, x: 80, width: 48)])
        == nil)
  }

  @Test func dropsLeftOfTheLeftmostSpotThatClearsTheNotch() {
    // 竖线右沿 900；刘海到 856；在 860 的那扇左边放不下 24 宽的，往右找到 950
    let windows = [
      window(1, 10, x: 500), window(2, 10, x: 860), window(3, 10, x: 950), window(4, 10, x: 990),
    ]
    #expect(
      MenuBarSections.dropTarget(
        width: 24, in: windows, rightOf: 800, clearOf: 856, excluding: 1)?.id == 3)
    // 要挪的那个自己不算；都放不下 nil
    #expect(
      MenuBarSections.dropTarget(
        width: 24, in: windows, rightOf: 800, clearOf: 856, excluding: 3)?.id == 4)
    #expect(
      MenuBarSections.dropTarget(width: 400, in: windows, rightOf: 800, clearOf: 856, excluding: 1)
        == nil)
  }

  /// 15.7 上实测的坐标（PR #116）：压着它的那扇不能当邻居
  @Test func returnSkipsOverlappingOffscreenWindows() {
    let source = window(1, 10, x: -4121, width: 44)
    let overlap = window(2, 20, x: -4096, width: 23)
    let right = window(3, 30, x: -4077, width: 34)
    let left = window(4, 40, x: -4155, width: 34)
    #expect(MenuBarSections.returnSpot(for: 1, in: [source, overlap, right])! == (3, .leftOf))
    #expect(MenuBarSections.returnSpot(for: 1, in: [left, source, overlap])! == (4, .rightOf))
    #expect(MenuBarSections.returnSpot(for: 1, in: [source, overlap]) == nil)
  }

  @Test func returnsNextToTheOriginalNeighbor() {
    let windows = [window(1, 10, x: 100), window(2, 20, x: 130), window(3, 30, x: 160)]
    #expect(MenuBarSections.returnSpot(for: 2, in: windows)! == (3, .leftOf))
    // 最右边的落回左边那扇的右边；只有它一扇、不认识的 nil
    #expect(MenuBarSections.returnSpot(for: 3, in: windows)! == (2, .rightOf))
    #expect(MenuBarSections.returnSpot(for: 1, in: [window(1, 10, x: 100)]) == nil)
    #expect(MenuBarSections.returnSpot(for: 9, in: windows) == nil)
  }

  @Test func landedNextToTheNeighbor() {
    let neighbor = CGRect(x: 200, y: 0, width: 24, height: 37)
    #expect(
      MenuBarSections.landed(CGRect(x: 176, y: 0, width: 24, height: 37), .leftOf, of: neighbor))
    #expect(
      MenuBarSections.landed(CGRect(x: 224, y: 0, width: 24, height: 37), .rightOf, of: neighbor))
    #expect(
      !MenuBarSections.landed(CGRect(x: 120, y: 0, width: 24, height: 37), .leftOf, of: neighbor))
  }

  /// 26 上松手后邻居滑着让位约半秒（2026-12-22 用户录屏）：滑的时候不下结论，贴上当场算成，停在别处才算没成
  @Test func landingWaitsForTheNeighborToSlide() {
    let icon = CGRect(x: 100, y: 0, width: 38, height: 24)
    func line(_ x: CGFloat) -> CGRect { CGRect(x: x, y: 0, width: 24, height: 24) }
    // 录屏里 | 从图标原来的位置一路滑到图标右边：中间每一次都是「再等」，不能在 200 ms 时当成没成
    var sliding = MenuBarSections.Landing()
    // 只取到差 2 点以外：再近就算挨上了
    let steps = stride(from: CGFloat(100), to: 136, by: 1.5).map {
      sliding.read(icon, .leftOf, of: line($0))
    }
    #expect(steps.count > 20)
    #expect(steps.allSatisfy { $0 == nil })
    #expect(sliding.read(icon, .leftOf, of: line(138)) == true)
    // 停在图标左边 = 落到另一边去了：停够了才说没成
    var wrong = MenuBarSections.Landing()
    let reads = (0...MenuBarSections.Landing.stillReads).map { _ in
      wrong.read(icon, .leftOf, of: line(76))
    }
    #expect(reads.dropLast().allSatisfy { $0 == nil })
    #expect(reads.last == false)
    // 停住了还差几点（塞不下别的图标）算挨着；窗口没了算没成
    var near = MenuBarSections.Landing()
    #expect((0...10).map { _ in near.read(icon, .leftOf, of: line(144)) }.last == true)
    var gone = MenuBarSections.Landing()
    #expect((0...10).map { _ in gone.read(nil, .leftOf, of: line(138)) }.last == false)
  }

  /// 借不成按 App 记：一个拖不动不连累别的；两个都不成、一个都没成过的才当这台上借不了
  @Test func borrowingIsRememberedPerApp() {
    var borrowing = MenuBarSections.Borrowing()
    borrowing.note("a", worked: false)
    #expect(borrowing.skips("a") && !borrowing.skips("b"))
    borrowing.note("b", worked: false)
    #expect(borrowing.skips("c"))
    borrowing.note("c", worked: true)
    #expect(borrowing.skips("a") && !borrowing.skips("c") && !borrowing.skips("d"))
    borrowing.note("a", worked: true)
    #expect(!borrowing.skips("a"))
  }

  /// 图标出得晚、放开两次都没等到的：重开那个 App 还要再试；没见过的只放一次，不能每开一个 App 都闪
  @Test func everyLaunchGetsItsOwnBuildAttempts() {
    func attempt(_ pid: Int32, _ wait: Int, known: Bool = true) -> String? {
      MenuBarSections.buildAttempt("a", pid: pid, wait: wait, known: known)
    }
    #expect(attempt(1, 4) != nil && attempt(1, 8) != nil && attempt(1, 4) != attempt(1, 8))
    #expect(attempt(1, 4) != attempt(2, 4))
    #expect(attempt(1, 2) == nil && attempt(1, 30) == nil && attempt(1, 120) == nil)
    #expect(attempt(1, 4, known: false) == attempt(2, 4, known: false))
    #expect(attempt(1, 8, known: false) == nil)
  }

  /// 点之前重读一遍：个数、名字没变还是它；多了少了的按名字找，认不准就不点（点错一个比没点着糟）
  @Test func iconIndexFollowsTheName() {
    func index(_ index: Int, of count: Int, _ extra: String?, _ now: [String?]) -> Int? {
      let extras = now.enumerated().reduce(into: [Int: String]()) { $0[$1.offset] = $1.element }
      return MenuBarSections.iconIndex(
        index, of: count, extra: extra, now: now.count, extras: extras)
    }
    #expect(index(1, of: 2, nil, [nil, nil]) == 1)
    #expect(index(1, of: 2, "电池", ["蓝牙", "Wi‑Fi", "电池"]) == 2)
    #expect(index(0, of: 2, "电池", ["Wi‑Fi", "电池"]) == 1)
    #expect(index(0, of: 1, nil, [nil, nil]) == nil)
    #expect(index(0, of: 2, "电池", ["蓝牙", "电池", "电池"]) == nil)
  }

  /// 拖完图标，指针在菜单栏上、夹在屏幕边上的是自己发的事件留下的，要放回去；在别处的是手挪的（2026-12-25 用户 27：真的鼠标从
  /// 自己原来的位置接着走，放回去就是把它拽回来，像动不了）
  @Test func pointerInTheHandIsLeftAlone() {
    let screens = [
      CGRect(x: 0, y: 0, width: 1512, height: 982),
      CGRect(x: 1512, y: 0, width: 1920, height: 1080),
    ]
    func hand(_ x: CGFloat, _ y: CGFloat) -> Bool {
      MenuBarSections.isHand(at: CGPoint(x: x, y: y), screens: screens)
    }
    #expect(hand(956, 489) && hand(1246, 66) && hand(2000, 600))
    #expect(!hand(1246, 19) && !hand(0, 16) && !hand(1511, 491) && !hand(3431, 540))
    #expect(!hand(-50, 400) && !MenuBarSections.isHand(at: nil, screens: screens))
  }

  /// 点图标不藏光标、不等：藏着等 80 ms 看着是闪一下，还把正在动的手拽回去（2026-12-25 用户 27）
  @Test func clickingAnIconNeverHidesTheCursor() throws {
    let file = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
      .appending(path: "KittyTools/MenuBarTidy/MenuBarItems.swift")
    let source = try String(contentsOf: file, encoding: .utf8)
    let click = try #require(
      source.components(separatedBy: "static func click(at").last?
        .components(separatedBy: "\n  }\n").first)
    #expect(click.contains("movePointer(to: pointer)") && !click.contains("borrowingPointer"))
  }

  /// 藏光标只走 MenuBarItems.borrowingPointer：Kitty 不在最前面时要先让它算数，直接调系统照样回成功、光标却还在
  /// （2026-12-25 本机 27.3 截图核对），从面板点开时指针飞上去、飞回来全看得见
  @Test func pointerIsHiddenInOnePlace() throws {
    let root = URL(filePath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
      .appending(path: "KittyTools")
    let files = try #require(
      FileManager.default.enumerator(at: root, includingPropertiesForKeys: nil))
    var callers: [String] = []
    for case let file as URL in files where file.pathExtension == "swift" {
      let source = try String(contentsOf: file, encoding: .utf8)
      let calls = source.components(separatedBy: "CGDisplayHideCursor(").count - 1
      callers += Array(repeating: file.lastPathComponent, count: calls)
    }
    #expect(callers == ["MenuBarItems.swift"])
  }

  /// 自己发的鼠标事件：认得出是自己的、不带用户正按着的修饰键、发完不压住用户真的鼠标。只建不发
  @Test func syntheticMouseEventsAreMarkedAndDoNotBlockTheHand() throws {
    let point = CGPoint(x: 700, y: 12)
    for type: CGEventType in [.mouseMoved, .leftMouseDown] {
      let event = try #require(MenuBarItems.mouseEvent(type, at: point))
      #expect(event.type == type && event.location == point && event.flags.isEmpty)
      #expect(event.getIntegerValueField(.eventSourceUserData) == MenuBarItems.eventMark)
      let source = try #require(CGEventSource(event: event))
      #expect(source.localEventsSuppressionInterval == 0)
    }
  }

  /// 往屏幕外拖、刚松手时窗口报的是指针被夹住的那一点（屏幕左沿，2026-12-25 用户 15 上的录屏）：一直等，等到真的位置才下结论。
  /// 原来停够 200 ms 就当没成，再去点它一下，点中的是苹果菜单
  @Test func landingWaitsWhileTheIconIsStuckAtTheLeftEdge() {
    let screens = [
      CGRect(x: 0, y: 0, width: 1512, height: 982),
      CGRect(x: -1920, y: 0, width: 1920, height: 1080),
    ]
    func icon(_ x: CGFloat) -> CGRect { CGRect(x: x, y: 0, width: 32, height: 37) }
    let neighbor = icon(-3000)
    var landing = MenuBarSections.Landing(screens: screens)
    let held = (0..<40).map { _ in landing.read(icon(0), .leftOf, of: neighbor) }
    #expect(held.allSatisfy { $0 == nil })
    #expect(landing.read(icon(-3032), .leftOf, of: neighbor) == true)
    // 26 上报过 (3, 22)；抓着图标中间拖的会有一半在外面；左边那块屏的左沿一样。屏幕外的、菜单栏右边的真图标不算
    for x: CGFloat in [0, 3, -16, -1920] {
      #expect(MenuBarSections.isAtLeftEdge(icon(x), screens: screens))
    }
    for x: CGFloat in [-3032, -32, 40, 1170] {
      #expect(!MenuBarSections.isAtLeftEdge(icon(x), screens: screens))
    }
    // 外接屏叠在上面、左沿错开 1000：主屏菜单栏上正好在 1000 的是真图标
    let stacked = [screens[0], CGRect(x: 1000, y: -1080, width: 1920, height: 1080)]
    #expect(!MenuBarSections.isAtLeftEdge(icon(1000), screens: stacked))
  }

  /// 落在自家的线旁边时往那一侧让 1 点，别的邻居正好按边
  @Test func dropPointClearsOurLines() {
    let line = CGRect(x: 200, y: 0, width: 24, height: 24)
    #expect(MenuBarSections.dropX(.leftOf, of: line, inset: 1) == 199)
    #expect(MenuBarSections.dropX(.rightOf, of: line, inset: 1) == 225)
    #expect(MenuBarSections.dropX(.leftOf, of: line, inset: 0) == 200)
  }

  @Test func visibleSlotIsOnTheUsersScreenOnly() {
    // 主屏 0…1512（刘海 656…856）、外接屏 1512…3432，每块屏各画一份；App 10 有两个图标
    let main = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let other = CGRect(x: 1512, y: 0, width: 1920, height: 24)
    let notch = CGRect(x: 656, y: 0, width: 200, height: 37)
    let drawn: [(pid: Int32, frame: CGRect)] = [
      (10, CGRect(x: 1100, y: 6, width: 24, height: 24)),
      (10, CGRect(x: 1130, y: 6, width: 24, height: 24)),
      (10, CGRect(x: 3000, y: 0, width: 24, height: 24)),
      (10, CGRect(x: 3030, y: 0, width: 24, height: 24)),
    ]
    #expect(
      MenuBarSections.visibleSlot(
        index: 0, of: 10, in: drawn, strip: main, notches: [notch], expectedCount: 3) == nil)
    #expect(
      MenuBarSections.visibleSlot(index: 1, of: 10, in: drawn, strip: main, notches: [notch])
        == CGRect(x: 1130, y: 6, width: 24, height: 24))
    #expect(
      MenuBarSections.visibleSlot(index: 0, of: 10, in: drawn, strip: other, notches: [notch])
        == CGRect(x: 3000, y: 0, width: 24, height: 24))
    #expect(
      MenuBarSections.visibleSlot(index: 2, of: 10, in: drawn, strip: main, notches: [notch])
        == nil)
    // 刘海后面、收进 « 的（报的框和 « 那一格叠在一起）不算看得见
    let hidden: [(pid: Int32, frame: CGRect)] = [
      (10, CGRect(x: 700, y: 6, width: 24, height: 24)),
      (20, CGRect(x: 1200, y: 6, width: 24, height: 24)),
      (30, CGRect(x: 1202, y: 6, width: 24, height: 24)),
    ]
    #expect(
      MenuBarSections.visibleSlot(index: 0, of: 10, in: hidden, strip: main, notches: [notch])
        == nil)
    #expect(
      MenuBarSections.visibleSlot(index: 0, of: 30, in: hidden, strip: main, notches: [notch])
        == nil)
  }

  @Test func positionSettlesAfterTwoEqualReads() {
    let here = CGRect(x: 100, y: 0, width: 24, height: 24)
    #expect(!MenuBarSections.settled(nil, nil))
    #expect(!MenuBarSections.settled(nil, here))
    #expect(!MenuBarSections.settled(here.offsetBy(dx: 24, dy: 0), here))
    #expect(MenuBarSections.settled(here, here))
  }

  /// 借出去的图标只等挂在它下面的弹窗：点了打开的主窗口、别处的窗口不算，不然图标一直借着、面板点别的都等着
  @Test func onlyPopupsUnderTheIconHoldALoan() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let icon = CGRect(x: 1100, y: 0, width: 34, height: 37)
    func popup(_ frame: CGRect) -> Bool { MenuBarSections.isPopup(frame, icon: icon, strip: strip) }
    // 托盘面板挂在图标下面（顶边贴菜单栏下沿，中心对着图标）、挨着图标往右开的
    #expect(popup(CGRect(x: 937, y: 40, width: 360, height: 480)))
    #expect(popup(CGRect(x: 1140, y: 37, width: 360, height: 480)))
    // 主窗口：在屏幕中间、贴着菜单栏但铺满半屏以上、在屏幕另一边
    #expect(!popup(CGRect(x: 300, y: 200, width: 900, height: 600)))
    #expect(!popup(CGRect(x: 0, y: 37, width: 1512, height: 900)))
    #expect(!popup(CGRect(x: 0, y: 37, width: 400, height: 500)))
    // 图标自己（点一下换了一扇新的）
    #expect(!popup(icon))
    // 顶边高出屏幕一截的弹窗；贴着屏幕边的感应条（一两点宽）
    #expect(popup(CGRect(x: 937, y: -20, width: 360, height: 520)))
    #expect(!popup(CGRect(x: 1110, y: 0, width: 1, height: 982)))
  }

  /// 一直挂在菜单那一层的窗口（有的 App 总有一扇）过十分钟就不算菜单开着；新开的照算，关掉再开的重新数
  @Test func standingMenuWindowsStopCounting() {
    var seen: [UInt32: Date] = [:]
    func open(_ ids: [UInt32], at seconds: TimeInterval) -> Bool {
      MenuBarSections.freshPopUps(ids, seen: &seen, now: Date(timeIntervalSince1970: seconds))
    }
    #expect(!open([], at: 0))
    #expect(open([7], at: 0) && open([7], at: 599))
    #expect(!open([7], at: 600))
    #expect(open([7, 8], at: 700))
    #expect(!open([7], at: 710))
    #expect(!open([], at: 720))
    #expect(open([7], at: 730))
  }

  /// 27：系统菜单栏进程给一块屏报了几扇一样大的窗口（每个桌面一扇，Thaw #1948）时只算一条；自动隐藏滑上去的还是它，
  /// 上面那块同宽的屏不是
  @Test func oneBarPerDisplay() {
    let bar = CGRect(x: 0, y: 0, width: 1512, height: 37)
    #expect(MenuBarSections.isSameBar(bar, bar))
    #expect(MenuBarSections.isSameBar(bar, bar.offsetBy(dx: 0, dy: -37)))
    #expect(!MenuBarSections.isSameBar(bar, CGRect(x: 1512, y: 0, width: 1920, height: 25)))
    #expect(!MenuBarSections.isSameBar(bar, bar.offsetBy(dx: 0, dy: -982)))
    #expect(!MenuBarSections.isSameBar(.zero, .zero))
  }

  @Test func offscreenSourceIsNeverAClickOrDropTarget() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 38)
    var source = window(1, 10, x: -2370, width: 34)
    source.onScreen = false
    var neighbor = window(2, 20, x: -2336)
    neighbor.onScreen = false
    let target = window(3, 30, x: 1100)
    let all = [source, neighbor, target]
    #expect(source.belongs(to: strip, divider: false))
    #expect(MenuBarSections.statusWindow(of: 10, near: source.frame, in: all) == source)
    #expect(MenuBarSections.returnSpot(for: source.id, in: all)?.neighbor == neighbor.id)
    #expect(
      MenuBarSections.dropTarget(width: 34, in: all, rightOf: -3000, clearOf: -3000, excluding: 1)
        == target)
    #expect(!MenuBarSections.clickable(source, in: all, strip: strip, blocked: []))
    #expect(MenuBarSections.clickable(target, in: all, strip: strip, blocked: []))
    #expect(
      !MenuBarSections.clickable(target, in: [window(3, 20, x: 1100)], strip: strip, blocked: []))
    #expect(
      !MenuBarSections.clickable(
        target, in: all + [window(4, 30, x: 1102)], strip: strip, blocked: []))
    #expect(!window(3, 30, x: -1200).belongs(to: strip, divider: false))
    #expect(!window(3, 30, x: 1200).belongs(to: strip.offsetBy(dx: 0, dy: 50), divider: false))
    #expect(!window(3, 99, x: 1100).matches(target))
  }

  /// 26 起菜单栏图标的窗口都记在控制中心名下（2026-12-21 用户 26.7.4 诊断包：挪图标全是「没找到窗口或分隔线」）：
  /// 进程对不上时按位置认，还是恰好一扇才算；进程对得上的优先
  @Test func windowsOwnedByControlCenter() {
    let icon = window(1, 77, x: 100)
    let neighbor = window(2, 77, x: 140)
    #expect(MenuBarSections.statusWindow(of: 10, near: icon.frame, in: [icon, neighbor]) == icon)
    #expect(MenuBarSections.statusWindow(of: 10, near: icon.frame, in: [neighbor]) == nil)
    // 位置上两扇都对得上：不猜
    #expect(
      MenuBarSections.statusWindow(of: 10, near: icon.frame, in: [icon, window(3, 77, x: 102)])
        == nil)
    // 有进程对得上的就只看它
    let own = window(4, 10, x: 101)
    #expect(MenuBarSections.statusWindow(of: 10, near: icon.frame, in: [icon, own]) == own)
    // 屏幕坐标换成左上角原点：主屏顶边 1050，菜单栏那一条 y 是 0
    #expect(
      MenuBarSections.topLeft(CGRect(x: 300, y: 1020, width: 20, height: 30), top: 1050)
        == CGRect(x: 300, y: 0, width: 20, height: 30))
  }

  /// 26 上自家线的窗口号对不上时按位置认：认漏了，撑开的线因为太宽被筛掉，挪回去的邻居会错成线右边的 Kitty 图标
  @Test func wideLineIsRecognizedByPlace() {
    let strip = CGRect(x: 0, y: 0, width: 1512, height: 37)
    let line = window(5, 77, x: -1800, width: 3024)
    let lines = [line.frame.insetBy(dx: 2, dy: 0)]
    #expect(MenuBarSections.isLine(line.frame, lines: lines))
    #expect(!MenuBarSections.isLine(window(6, 77, x: 1224).frame, lines: lines))
    #expect(!MenuBarSections.isLine(line.frame, lines: []))
    // 系统给撑开的线另设了上限：两边报的宽不一样，右沿对得上就是它；别家铺满菜单栏的窗口不是
    let clamped = CGRect(
      x: line.frame.maxX - 1700, y: line.frame.minY, width: 1700, height: line.frame.height)
    #expect(MenuBarSections.isLine(clamped, lines: lines))
    #expect(
      !MenuBarSections.isLine(
        CGRect(x: 0, y: line.frame.minY, width: 1512, height: line.frame.height), lines: lines))
    #expect(!line.belongs(to: strip, divider: false))
    #expect(line.belongs(to: strip, divider: true))
    let icon = window(1, 77, x: -1824)
    let kitty = window(6, 77, x: 1224)
    #expect(MenuBarSections.returnSpot(for: 1, in: [icon, line, kitty])! == (5, .leftOf))
  }

  /// 借不出来时要先露出哪一段：只露它在的那一段，已经露着的不动
  @Test func revealsOnlyTheIconsSection() {
    #expect(MenuBarSections.revealing(.hidden, from: .collapsed) == .expanded)
    #expect(MenuBarSections.revealing(.hidden, from: .expandedAll) == .expandedAll)
    #expect(MenuBarSections.revealing(.alwaysHidden, from: .expanded) == .expandedAll)
    #expect(MenuBarSections.revealing(.shown, from: .collapsed) == .collapsed)
  }

  @Test func rejectsAmbiguousOrStaleWindows() {
    let first = window(1, 10, x: 100)
    let second = window(2, 10, x: 102)
    #expect(MenuBarSections.statusWindow(of: 10, near: first.frame, in: [first, second]) == nil)
    #expect(
      MenuBarSections.statusWindow(of: 10, near: first.frame.offsetBy(dx: 12, dy: 0), in: [first])
        == nil)
    #expect(
      MenuBarSections.visibleSlot(
        index: 0, of: 10, in: [(10, first.frame), (10, second.frame)],
        strip: CGRect(x: 0, y: 0, width: 1000, height: 37), notches: []) == nil)
  }
}
