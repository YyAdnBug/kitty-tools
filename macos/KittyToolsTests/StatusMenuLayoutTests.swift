// 右键菜单的排法（Shell/StatusMenuLayout.swift，issue #60 第 2 批）：正在进行的在最上面、四个常用、每一族一行、两个开关、设置组。

import Testing

@testable import KittyTools

struct StatusMenuLayoutTests {
  private let all = Set(Feature.allCases)

  private func entries(
    _ features: Set<Feature>, recording: HotKeyAction? = nil, pins: Bool? = nil,
    updates: Bool = false
  ) -> [StatusMenuLayout.Entry] {
    var state = LauncherItem.ActionState(
      pinsHidden: pins, checksUpdates: updates, recording: recording)
    state.features = features
    return StatusMenuLayout.entries(state)
  }

  private func submenu(_ entries: [StatusMenuLayout.Entry], _ title: String)
    -> (actions: [HotKeyAction], extras: [MenuExtra])?
  {
    for entry in entries {
      if case .submenu(title, let actions, let extras) = entry { return (actions, extras) }
    }
    return nil
  }

  /// 全开：四个常用、每一族一行（只有一项的直接一行、三个插件自己的子菜单），剪贴板与启动器那一节不另列；
  /// 复制即译在「翻译 ›」里，暂停记录剪贴板和停用快捷键一组，最后设置那一组（速查表不在菜单里）
  @Test func everythingOn() {
    let list = entries(all, updates: true)
    #expect(Array(list.prefix(5)) == StatusMenuLayout.top.map { .action($0) } + [.separator])
    let translate = submenu(list, "翻译")
    #expect(translate?.actions.count == 4 && translate?.extras == [.copyToTranslate])
    let shots = submenu(list, "截图与录制")
    #expect(shots?.actions.first == .screenshot && shots?.extras == [])
    // 暂停 / 继续录制只在录着时列
    #expect(shots?.actions.contains(.recordPause) == false)
    // 没有钉图：两项钉图哪里都不列
    #expect(shots?.actions.contains(.pinsClose) == false && !list.contains(.action(.pinsClose)))
    // 快速记一条、新建、全部便签、屏幕边缘那叠，和产品体检第 6 批的「记下选中的字」
    #expect(submenu(list, "便签")?.actions.count == 5)
    #expect(submenu(list, "剪贴板与启动器") == nil)
    // 片段（2026-12-05）：剪贴板与启动器那一节只有它不在最上面，单列一项
    #expect(list.contains(.action(.snippets)))
    for entry in [StatusMenuLayout.Entry.reminders, .statusScreen, .keepAwake] {
      #expect(list.contains(entry))
    }
    for single in [HotKeyAction.launchpad, .appShortcuts, .island] {
      #expect(list.contains(.action(single)))
    }
    #expect(!list.contains(.action(.home)))
    // 窗口布局（2026-12-19）：十九项收在一个子菜单里
    #expect(submenu(list, "窗口布局")?.actions == HotKeyAction.windowLayoutActions)
    let tail: [StatusMenuLayout.Entry] = [
      .separator, .extra(.pauseClipboard), .hotKeyBlock, .separator, .extra(.settings),
      .extra(.about), .extra(.updates), .extra(.quit),
    ]
    #expect(Array(list.suffix(tail.count)) == tail)
    // 原来全开 32 项左右；现在外面 20 行出头（含分隔线）：每多一个插件多一行（2026-12-09 菜单栏收纳那一行 24 → 25，
    // 2026-12-19 窗口布局那一行 25 → 26）
    #expect(list.count <= 26)
  }

  /// 录着屏、有钉图：停止和暂停、两项钉图放最上面（截图那一节里也有）
  @Test func liveThingsFirst() {
    let list = entries(all, recording: .screenRecord, pins: false)
    #expect(
      Array(list.prefix(5)) == [
        .action(.screenRecord), .action(.recordPause), .action(.pinsToggle), .action(.pinsClose),
        .separator,
      ])
    #expect(submenu(list, "截图与录制")?.actions.contains(.recordPause) == true)
  }

  /// 新装默认五个（2026-11-27 产品体检 A5 起录制也开着）：没有剪贴板与启动器那一节、没有插件；截图和录制同在一节。
  /// 关了录制的那一节叫「截图」、只剩截图的
  @Test func newInstall() {
    let list = entries(Feature.core)
    #expect(Array(list.prefix(4)) == StatusMenuLayout.top.map { .action($0) })
    #expect(submenu(list, "截图与录制")?.actions.contains(.screenRecord) == true)
    #expect(!list.contains(.reminders) && !list.contains(.action(.island)))
    let noRecord = entries(Feature.core.subtracting([.record]))
    #expect(submenu(noRecord, "截图")?.actions.contains(.screenRecord) == false)
  }

  /// 功能全关：不以分隔线开头；没有暂停记录剪贴板；四个常用里关着的不列
  @Test func featuresOff() {
    let none = entries([])
    #expect(none.first == .hotKeyBlock)
    #expect(!none.contains(.extra(.pauseClipboard)))
    let some = entries([.launcher, .translate])
    #expect(Array(some.prefix(2)) == [.action(.launcher), .action(.selectionTranslate)])
    #expect(!some.contains(.action(.clipboard)))
  }

  /// 在不遮屏的状态里（鼠标没拦着）：菜单里只有「退出「X」」
  @Test func statusScreenExitOnly() {
    var state = LauncherItem.ActionState(statusExitTitle: "清洁键盘")
    state.features = all
    #expect(StatusMenuLayout.entries(state) == [.statusScreenExit("清洁键盘")])
  }
}
