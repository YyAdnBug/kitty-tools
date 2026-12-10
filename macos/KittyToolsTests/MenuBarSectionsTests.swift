// 菜单栏收纳（插件，2026-12-09）的纯函数：三段名单的存取（导入的文件是不可信输入）、新出现的 App 归哪段、这一刻放行哪些、
// 小箭头点一下到哪一步、别的收纳工具和「应用程序」文件夹的判断。执行层（白名单、小箭头、辅助功能）不测：会真的改菜单栏。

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

  /// 「展开后自动收回」的档：0 是不自动，默认的 10 秒在里面
  @Test func rehideChoices() {
    #expect(MenuBarSections.rehideChoices.contains(0))
    #expect(MenuBarSections.rehideChoices.contains(10))
  }
}
