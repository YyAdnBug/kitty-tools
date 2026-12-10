// 菜单栏收纳（插件，2026-12-09）的纯函数：三段名单的存取（导入的文件是不可信输入）、新出现的 App 归哪段、这一刻放行哪些、
// 小箭头点一下到哪一步、别的收纳工具和「应用程序」文件夹的判断。执行层（白名单、小箭头、辅助功能）不测：会真的改菜单栏。

import CoreGraphics
import Foundation
import Testing

@testable import KittyTools

struct MenuBarSectionsTests {
  private let own = "com.yy.kitty-tools.native"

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

  @Test func toggling() {
    #expect(MenuBarSections.toggled(.collapsed, all: false) == .expanded)
    #expect(MenuBarSections.toggled(.collapsed, all: true) == .expandedAll)
    #expect(MenuBarSections.toggled(.expanded, all: false) == .collapsed)
    #expect(MenuBarSections.toggled(.expanded, all: true) == .expandedAll)
    #expect(MenuBarSections.toggled(.expandedAll, all: false) == .collapsed)
    #expect(MenuBarSections.toggled(.expandedAll, all: true) == .collapsed)
  }

  @Test func rivalsAndApplicationsFolder() {
    #expect(MenuBarSections.isRival("com.surteesstudios.Bartender-setapp"))
    #expect(MenuBarSections.isRival("com.stonerl.Thaw.beta"))
    #expect(MenuBarSections.isRival("com.jordanbaird.Ice"))
    #expect(!MenuBarSections.isRival("com.tencent.xinWeChat"))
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
    // 自己起的按名字排（跟着界面语言：中文界面里汉字排在字母前，这里只拿字母比）
    #expect(groups.map(\.name) == ["Dev", "Work", nil, nil])
    #expect(groups.map(\.items) == [["d#0"], ["c#0", "c#1"], ["a#0"], ["b#0"]])
    #expect(groups.map(\.section) == [.hidden, .hidden, .hidden, .alwaysHidden])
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

  /// 面板里的方向键：每组从新的一行开始，↓ 走到下一组的同一列（没那么多就最后一个），← → 跨组接着走
  @MainActor @Test func panelArrowsFollowRows() {
    let model = MenuBarPanelModel()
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
  }
}
