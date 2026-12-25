// 剪贴板的粘贴队列（第七轮体检 N9）：纯状态（前进、粘完、被别人换了、连按两下只算一次）、拦截认 ⌘V 的那一下（KeywordTap.isPaste）、
// ⌘K「排成队列」排了什么、菜单栏角标让谁、右键菜单和启动器里什么时候有「粘贴下一条」「停止粘贴队列」。
// 不建拦截、不写真剪贴板、不发键（面板的 writeClipboard 换掉，AppDelegate 那一半不在这里跑）。

import AppKit
import Carbon.HIToolbox
import Foundation
import Testing

@testable import KittyTools

struct PasteQueueTests {
  let directory = FileManager.default.temporaryDirectory.appending(path: UUID().uuidString)

  private func entries(_ texts: [String]) -> [PasteQueue.Entry] {
    texts.map { text in
      let item = NSPasteboardItem()
      item.setString(text, forType: .string)
      return PasteQueue.Entry(items: [item], title: text)
    }
  }

  /// 剪贴板里一直是下一次 ⌘V 会粘的那一条：粘一次往后挪一条，粘完最后一条结束（剪贴板留着它）
  @Test func advancesAndFinishes() {
    var queue = PasteQueue(entries(["一", "二", "三"]), written: 10)
    #expect(queue.position == "1 / 3" && queue.remaining == 3 && queue.current.title == "一")
    // 改状态的两步放在 #expect 外面：宏把接收者当成不可变的值
    var steps: [(Bool, PasteQueue.Step)] = []
    for written in [10, 11, 12] {
      queue.written = written
      let pasted = queue.paste()
      steps.append((pasted, queue.settle(changeCount: written)))
      if written == 10 {
        #expect(queue.position == "2 / 3" && queue.remaining == 2 && queue.current.title == "二")
      }
    }
    #expect(steps.map(\.0) == [true, true, true])
    #expect(steps.map(\.1) == [.next, .next, .finished])
    #expect(queue.current.title == "三" && queue.remaining == 1)
  }

  /// 等目标 App 读剪贴板的那一会儿里再按的 ⌘V 不算第二次；剪贴板被别人换了就停，不往后挪
  @Test func ignoresRepeatsAndStopsWhenReplaced() {
    var queue = PasteQueue(entries(["一", "二"]), written: 5)
    let first = queue.paste()
    let second = queue.paste()
    let step = queue.settle(changeCount: 6)
    #expect(first && !second && step == .interrupted)
    #expect(queue.current.title == "一")
    // 等完会清掉「正在等」（停不停由 AppDelegate 那边定）
    let again = queue.paste()
    #expect(again)
  }

  /// Kitty 借了剪贴板又原样放回（划词取词、片段展开）：放回的是队列写的那一份才认，接着往后挪；放回的是别的、或者放回之后
  /// 又被换了，照旧当成被换了
  @Test func adoptsOwnRestore() {
    var queue = PasteQueue(entries(["一", "二", "三"]), written: 7)
    queue.adopt(restored: (from: 7, to: 9), changeCount: 9)
    #expect(queue.written == 9)
    _ = queue.paste()
    let step = queue.settle(changeCount: 9)
    #expect(step == .next)
    queue.written = 10
    queue.adopt(restored: (from: 8, to: 12), changeCount: 12)
    queue.adopt(restored: (from: 10, to: 11), changeCount: 12)
    queue.adopt(restored: nil, changeCount: 12)
    #expect(queue.written == 10)
  }

  /// 岛上那一条：「粘贴队列 2 / 5」，说明是这一条的摘要；开始时给的说明盖过它
  @Test func noticeWordsThePosition() {
    var queue = PasteQueue(entries(["第一条\n第二行", "二"]), written: 1)
    let notice = queue.notice()
    #expect(notice.title == "粘贴队列 1 / 2" && notice.detail == "第一条…")
    #expect(notice.tone == .info && notice.symbol == PasteQueue.symbol)
    #expect(queue.notice(hint: "说明").detail == "说明")
    _ = queue.paste()
    _ = queue.settle(changeCount: 1)
    #expect(queue.notice().title == "粘贴队列 2 / 2")
  }

  /// 拦截只认发给别的 App 的 ⌘V 按下：带 ⇧ / ⌥ 的粘贴也算，⌃ 的不算，连发、本 App 自己发的、发给本 App 的都不算
  @Test func recognizesPasteKeys() {
    let own: Int32 = 4242
    func paste(
      _ code: Int = kVK_ANSI_V, flags: CGEventFlags = .maskCommand, repeats: Bool = false,
      source: Int64 = 0, target: Int32 = 99
    ) -> Bool {
      KeywordTap.isPaste(
        code: code, flags: flags, repeats: repeats, source: source, target: target, own: own)
    }
    #expect(paste())
    #expect(paste(flags: [.maskCommand, .maskShift, .maskAlternate]))
    #expect(paste(target: 0))
    #expect(!paste(flags: []))
    #expect(!paste(flags: [.maskCommand, .maskControl]))
    #expect(!paste(kVK_ANSI_C))
    #expect(!paste(repeats: true))
    #expect(!paste(source: Int64(own)))
    #expect(!paste(target: own))
  }

  /// 菜单栏右下角同时只露一个：小锁 > 状态屏 > 演示模式 > 粘贴队列 > 暂停
  @Test func cornerBadgePriority() {
    #expect(StatusItem.corner(lock: false, statusScreen: false, queue: false, paused: false) == nil)
    #expect(
      StatusItem.corner(lock: false, statusScreen: false, queue: true, paused: true) == .queue)
    #expect(
      StatusItem.corner(lock: false, statusScreen: false, queue: false, paused: true) == .paused)
    #expect(
      StatusItem.corner(lock: false, statusScreen: true, queue: true, paused: true) == .statusScreen
    )
    #expect(StatusItem.corner(lock: true, statusScreen: true, queue: true, paused: true) == .lock)
    #expect(
      StatusItem.corner(
        lock: false, statusScreen: false, presenting: true, queue: true, paused: true)
        == .presenting)
  }

  /// 「粘贴下一条」归剪贴板、不设默认键、追加在枚举末尾（注册 id 是下标；2026-12-14 窗口切换器的两项又接在它后面），快捷键页
  /// 紧跟剪贴板；菜单栏、启动器只在排着时列，主界面不摆
  @Test func pasteNextAction() throws {
    // 2026-12-19 窗口布局的十九个、2026-12-24 钉图的两项、长截图和取色又接在最后
    #expect(
      HotKeyAction.allCases.dropLast(HotKeyAction.windowLayoutActions.count + 4).suffix(3).first
        == .pasteNext)
    #expect(
      HotKeyAction.pasteNext.feature == .clipboard && HotKeyAction.pasteNext.defaultHotKey == nil)
    #expect(HotKeyAction.pasteNext.rowNote != nil && HotKeyAction.clipboard.rowNote == nil)
    let section = try #require(
      HotKeyAction.visibleSections(enabled: Set(Feature.allCases)).first)
    #expect(Array(section.actions.prefix(2)) == [.clipboard, .pasteNext])
    #expect(HotKeyAction.primary(of: .clipboard) == .clipboard)
    #expect(Home.unlisted.contains(.pasteNext))
    var state = LauncherItem.ActionState()
    #expect(!state.lists(.pasteNext) && !MenuExtra.stopPasteQueue.isAvailable(state))
    #expect(!LauncherItem.actions(state, caching: false).contains { $0.hotKeyAction == .pasteNext })
    state.pasteQueue = "2 / 5"
    #expect(state.lists(.pasteNext) && MenuExtra.stopPasteQueue.isAvailable(state))
    let launcher = LauncherItem.actions(state, caching: false).map(\.target)
    let next = try #require(launcher.firstIndex(of: LauncherItem.actionID(.pasteNext)))
    #expect(launcher[next - 1] == LauncherItem.actionID(.clipboard))
    #expect(launcher.contains(MenuExtra.stopPasteQueue.rawValue))
    // 主界面不摆「粘贴下一条」；停止那一项跟钉图一样排着时出现
    let tiles = Home.sections(state: state, keys: [:]).flatMap(\.tiles).map(\.id)
    #expect(!tiles.contains(HotKeyAction.pasteNext.rawValue))
    #expect(tiles.contains("extra." + MenuExtra.stopPasteQueue.rawValue))
  }

  /// 右键菜单：排着时最上面一组是「粘贴下一条」「停止粘贴队列」；剪贴板与启动器那一节照旧只单列片段（不为它开子菜单）
  @Test func statusMenuWhileQueued() {
    var state = LauncherItem.ActionState()
    state.features = Set(Feature.allCases)
    let idle = StatusMenuLayout.entries(state)
    #expect(!idle.contains(.action(.pasteNext)) && !idle.contains(.extra(.stopPasteQueue)))
    state.pasteQueue = "1 / 3"
    let list = StatusMenuLayout.entries(state)
    #expect(Array(list.prefix(3)) == [.action(.pasteNext), .extra(.stopPasteQueue), .separator])
    #expect(list.filter { $0 == .action(.pasteNext) }.count == 1)
    #expect(list.contains(.action(.snippets)))
    #expect(
      !list.contains {
        if case .submenu(let title, _, _) = $0 { title == "剪贴板与启动器" } else { false }
      })
  }

  private func makeModel(_ texts: [String]) throws -> (ClipboardPanelModel, ClipboardStore) {
    try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
    let store = try ClipboardStore(
      db: Database(path: ":memory:"), images: ImageStore(directory: directory))
    for (index, text) in texts.enumerated().reversed() {
      var item = ClipItem(kind: .text, copiedAt: Date.now.addingTimeInterval(-Double(index + 1)))
      item.text = text
      store.record(item)
    }
    let model = ClipboardPanelModel(store: store)
    model.writeClipboard = { _ in }
    return (model, store)
  }

  /// ⌘K「排成队列」：多选时才有、只剩片段时没有；选了按复制先后（同依次粘贴）一条一条备好、收起面板交出去，不写剪贴板；
  /// 片段展开占位符、条与条之间不补换行；带 {input} 的先问，填完接着排
  @Test func queueFromActions() throws {
    let (model, store) = try makeModel(["三", "二", "一"])
    var snippet = ClipItem(kind: .text, copiedAt: Date.now.addingTimeInterval(-10))
    snippet.text = "你好 {input:称呼}"
    snippet.isSnippet = true
    store.record(snippet)
    var queued: [[String]] = []
    var hidden = 0
    var written = 0
    model.startQueue = { queued.append($0.map { $0.items.first?.string(forType: .string) ?? "" }) }
    model.hidePanel = { hidden += 1 }
    model.writeClipboard = { _ in written += 1 }
    let one = try #require(model.visibleItems.first { $0.text == "一" })
    #expect(!model.actions(for: one, targets: [one]).contains { $0.title == "排成队列" })
    let texts = store.items.filter { !$0.isSnippet }
    model.multiSelection = Set(texts.map(\.id))
    let action = try #require(model.actions.first { $0.title == "排成队列" })
    #expect(action.section == 0)
    action.run()
    #expect(queued == [["一", "二", "三"]] && hidden == 1 && written == 0)
    // 只剩片段（剪贴板关着）：没有这一项
    model.showsHistory = false
    #expect(
      !model.actions(for: one, targets: texts).contains { $0.title == "排成队列" })
    model.showsHistory = true
    // 带 {input} 的片段：先开填空，填完才交出去
    model.queue([try #require(store.items.first { $0.isSnippet }), one])
    guard case .fill(let fill)? = model.dialog else {
      Issue.record("没开填空对话框")
      return
    }
    #expect(fill.queues && queued.count == 1)
    model.finishFill(fill, values: ["称呼": "张三"])
    #expect(queued.last == ["你好 张三", "一"])
  }
}
