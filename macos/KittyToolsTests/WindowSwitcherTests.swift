// 窗口切换器（2026-12-14）的纯函数：排序、一开始选哪张、要按着的修饰键、↑↓ 换排、一次列几个 App 的快捷键归属
import AppKit
import Carbon.HIToolbox
import Testing

@testable import KittyTools

@MainActor
struct WindowSwitcherTests {
  private func entry(
    _ id: CGWindowID, pid: pid_t, state: DockWindow.State = .shown
  ) -> WindowSwitcherModel.Entry {
    .init(
      window: DockWindow(
        id: id, title: "\(id)", state: state, size: CGSize(width: 800, height: 600)),
      pid: pid, appName: "App \(pid)")
  }

  /// 在屏上的按窗口服务器的前后；别的按 App 最近被激活的先后，同一个 App 的保持原顺序；没激活过的 App 最后
  @Test func orderedByScreenThenRecentApps() {
    let entries = [
      entry(1, pid: 10, state: .minimized), entry(2, pid: 20), entry(3, pid: 10),
      entry(4, pid: 30, state: .elsewhere), entry(5, pid: 20, state: .hidden),
      entry(6, pid: 40, state: .elsewhere), entry(7, pid: 30, state: .elsewhere),
    ]
    let ordered = WindowSwitcher.ordered(entries, zOrder: [3: 5, 2: 9], recent: [30, 10, 20])
    #expect(ordered.map(\.id) == [3, 2, 4, 7, 1, 5, 6])
  }

  /// 排第一的是前台 App 露着的那扇（现在用着的）→ 选第二张；前台是别的（本 App、桌面）或者第一张不在屏上 → 第一张
  @Test func initialSelectionSkipsTheCurrentWindow() {
    let entries = [entry(1, pid: 10), entry(2, pid: 20)]
    #expect(WindowSwitcher.initialSelection(entries, front: 10) == 1)
    #expect(WindowSwitcher.initialSelection(entries, front: 99) == 0)
    #expect(WindowSwitcher.initialSelection([entry(1, pid: 10)], front: 10) == 0)
    #expect(
      WindowSwitcher.initialSelection(
        [entry(1, pid: 10, state: .minimized), entry(2, pid: 20)], front: 10) == 0)
    #expect(WindowSwitcher.initialSelection([], front: 10) == 0)
  }

  /// 要一直按着的：快捷键里的 ⌘ ⌥ ⌃（⇧ 是往回挑，不算）；连按两下修饰键、菜单栏打开的（nil）一直开着
  @Test func holdingModifiers() {
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: optionKey)) == [.option])
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: cmdKey | shiftKey)) == [.command])
    #expect(
      WindowSwitcher.holding(HotKey(keyCode: kVK_Tab, modifiers: controlKey | optionKey))
        == [.control, .option])
    #expect(WindowSwitcher.holding(HotKey(doubleTap: .option)).isEmpty)
    #expect(WindowSwitcher.holding(nil).isEmpty)
    #expect(WindowSwitcher.isHolding([.option], [.option, .shift]))
    #expect(!WindowSwitcher.isHolding([.option], [.shift]))
    #expect(!WindowSwitcher.isHolding([.control, .option], [.option]))
    #expect(WindowSwitcher.isHolding([], []))
  }

  /// ↑↓：上一排 / 下一排同一个位置，那一排短就停在它最后一张，到头不动
  @Test func verticalMovesBetweenLines() {
    let lines = [0..<4, 4..<8, 8..<10]
    #expect(WindowSwitcher.vertical(1, by: 1, lines: lines) == 5)
    #expect(WindowSwitcher.vertical(7, by: 1, lines: lines) == 9)
    #expect(WindowSwitcher.vertical(9, by: -1, lines: lines) == 5)
    #expect(WindowSwitcher.vertical(2, by: -1, lines: lines) == 2)
    #expect(WindowSwitcher.vertical(9, by: 1, lines: lines) == 9)
    #expect(WindowSwitcher.vertical(0, by: 1, lines: []) == 0)
  }

  /// 换掉系统的 ⌘Tab（第 3 批）：要换、还没换 → 关掉（设成 false）；不要了、本 App 关着它 → 还回去（true）；一致时不动——
  /// 本 App 从没关过的（别的工具关的）不去开。系统切换 App 的键录不进录制框
  @Test func commandTabChange() {
    #expect(WindowSwitcher.commandTabChange(wanted: true, taken: false) == false)
    #expect(WindowSwitcher.commandTabChange(wanted: false, taken: true) == true)
    #expect(WindowSwitcher.commandTabChange(wanted: true, taken: true) == nil)
    #expect(WindowSwitcher.commandTabChange(wanted: false, taken: false) == nil)
    #expect(WindowSwitcher.holding(WindowSwitcher.commandTab) == [.command])
    #expect(WindowSwitcher.commandTab.isSystemSwitcherKey)
    #expect(HotKey(keyCode: kVK_Tab, modifiers: cmdKey | shiftKey).isSystemSwitcherKey)
    #expect(!HotKey(keyCode: kVK_Tab, modifiers: optionKey).isSystemSwitcherKey)
    #expect(!HotKey(keyCode: kVK_Tab, modifiers: cmdKey | optionKey).isSystemSwitcherKey)
  }

  /// 两个快捷键归程序坞预览（关着不注册）、默认 ⌥Tab 和 ⌥`，在快捷键页「程序坞预览」那一节
  @Test func hotKeysBelongToDockPreview() {
    #expect(HotKeyAction.windowSwitcher.feature == .dockPreview)
    #expect(HotKeyAction.windowSwitcherApp.feature == .dockPreview)
    #expect(
      HotKeyAction.windowSwitcher.defaultHotKey == HotKey(keyCode: kVK_Tab, modifiers: optionKey))
    #expect(
      HotKeyAction.windowSwitcherApp.defaultHotKey
        == HotKey(keyCode: kVK_ANSI_Grave, modifiers: optionKey))
    #expect(
      HotKeyAction.visibleSections(enabled: [.dockPreview]).contains {
        $0.actions == [.windowSwitcher, .windowSwitcherApp]
      })
    #expect(
      !HotKeyAction.visibleSections(enabled: []).contains { $0.actions.contains(.windowSwitcher) })
  }
}
