// AppDelegate 里剪贴板粘贴队列的那一半（第七轮体检 N9；纯状态在 Clipboard/PasteQueue.swift）：开始、听到 ⌘V 后换下一条、
// 「粘贴下一条」、停，跟着更新刘海岛和菜单栏角标。
// - 听 ⌘V 不新建事件拦截：借片段展开那一处（KeywordTap，mac-overlay-panel §11 第五处，只听不吞），排着时 snippetExpander.watchesPaste
// - 写剪贴板一律 Paster.write（不记新历史、不带 transient，同面板里的粘贴：从历史取出的已有条目，mac-native §5）
// - 停：粘完最后一条（剪贴板留着它）、剪贴板换成了不是队列写的那一份（用户自己复制了别的、从面板粘了别的：ClipboardWatcher.onChange，
//   或换之前看 changeCount 对不上；Kitty 自己借了又原样放回的不算，PasteQueue.adopt）、岛上 / 菜单栏 / 启动器「停止粘贴队列」、剪贴板这个功能关掉。不为它注册全局 Esc（会吞掉所有
//   App 的 Esc）。暂停记录不影响它
// - 退路：没辅助功能（或拦截建不起来）时 ⌘V 不会自动换，全局动作「粘贴下一条」（HotKeyAction.pasteNext，不设默认键）：
//   听得到 ⌘V 时 = 粘出剪贴板里这一条再换下一条（和按 ⌘V 一样）；听不到时只换下一条（用户自己 ⌘V；这时自己发 ⌘V 的话，
//   照岛上说的先 ⌘V 再按它的人每条粘两遍），换到最后一条就结束（再没有可换的，不挂着角标）。拦截中途失效时岛上重说一遍
// ponytail: 安全输入开着时（密码框）拦截一个键都收不到，那时按的 ⌘V 粘的是剪贴板里这一条、不会自动换；在 Kitty 自己的窗口里
// （便签正文）按的 ⌘V 拦截不算（启动器、面板的搜索框里粘的是在搜，分不开）。都不另做：按「粘贴下一条」换。
// 不做：在队列里编辑、跨重启保留、复制时自动入队

import AppKit

extension AppDelegate {
  /// ⌘K「排成队列」备好的条目：第一条写进剪贴板，开始听 ⌘V，岛上说一声、菜单栏挂角标。已经排着的那个换掉
  func startPasteQueue(_ entries: [PasteQueue.Entry]) {
    guard entries.count > 1 else { return }
    var queue = PasteQueue(entries)
    Paster.write(queue.current.items)
    queue.written = NSPasteboard.general.changeCount
    pasteQueue = queue
    snippetExpander.watchesPaste = true
    showPasteQueue(starting: true)
  }

  /// 拦截认出了一次发给别的 App 的 ⌘V（或「粘贴下一条」刚发了 ⌘V）：等目标 App 读完剪贴板再换下一条
  func pasteQueuePasted() {
    // 片段展开刚借走剪贴板、还没放回：这一下粘的是片段，不算队列的
    guard !Paster.isBorrowing, var queue = pasteQueue, queue.paste() else { return }
    pasteQueue = queue
    let id = queue.id
    Task {
      try? await Task.sleep(for: PasteQueue.readDelay)
      settlePasteQueue(id)
    }
  }

  /// 等完了：剪贴板还是队列写的那一份就换下一条；粘完最后一条、被别人换了就停
  private func settlePasteQueue(_ id: UUID) {
    guard var queue = pasteQueue, queue.id == id else { return }
    Paster.returnBorrowed()
    let changeCount = NSPasteboard.general.changeCount
    queue.adopt(restored: Paster.restored, changeCount: changeCount)
    switch queue.settle(changeCount: changeCount) {
    case .next:
      Paster.write(queue.current.items)
      queue.written = NSPasteboard.general.changeCount
      pasteQueue = queue
      showPasteQueue(starting: false)
    case .finished:
      stopPasteQueue(.finished)
    case .interrupted:
      stopPasteQueue(.replaced)
    }
  }

  /// 全局动作「粘贴下一条」（菜单栏、启动器、快捷键）：听得到 ⌘V 时粘出剪贴板里这一条、再换下一条（同按 ⌘V；自己发的 ⌘V 拦截
  /// 不算，这里自己记一次）；听不到时只换下一条，换到最后一条就结束。没在排队时岛上说怎么排
  func pasteNextInQueue() {
    guard var queue = pasteQueue else {
      island.show(
        "没有排着的粘贴队列", detail: "在剪贴板历史里多选几条，⌘K「排成队列」", tone: .info, symbol: PasteQueue.symbol)
      return
    }
    // 上一下还在等目标 App 读：这一下不发 ⌘V（发了粘的还是这一条）
    guard !queue.isSettling else { return }
    // 用户这期间自己复制了别的：不粘、不换，停。片段展开借着的先放回来
    Paster.returnBorrowed()
    queue.adopt(restored: Paster.restored, changeCount: NSPasteboard.general.changeCount)
    guard NSPasteboard.general.changeCount == queue.written else {
      return stopPasteQueue(.replaced)
    }
    pasteQueue = queue
    if snippetExpander.listensForPaste {
      if Paster.pasteToFrontmost() { pasteQueuePasted() }
      return
    }
    // 听不到 ⌘V：用户自己按 ⌘V 粘了这一条，这一下只是换下一条
    _ = queue.paste()
    pasteQueue = queue
    settlePasteQueue(queue.id)
    if let queue = pasteQueue, queue.remaining == 1 { stopPasteQueue(.lastReady) }
  }

  /// 剪贴板轮询看到 changeCount 变了：不是队列自己写的那一份就停（队列写完当场记下 written，轮询在它之后）
  func pasteQueueClipboardChanged(_ changeCount: Int) {
    guard let queue = pasteQueue, changeCount != queue.written else { return }
    // Kitty 自己借剪贴板（片段展开）和放回：带 transient，先不算；放回的是不是这一条，下一次 ⌘V 时 adopt 认
    if changeCount == Paster.ownChangeCount, Paster.ownTransient { return }
    stopPasteQueue(.replaced)
  }

  /// 为什么停
  enum PasteQueueEnd {
    /// lastReady：听不到 ⌘V 时换到了最后一条（再没有可换的，剪贴板里是它）
    case finished, lastReady, replaced, stopped, quiet
  }

  /// 停：清掉队列、不再为它听 ⌘V、收角标，岛上说一声（剪贴板功能关掉时不说）。剪贴板里留着现在那一条
  func stopPasteQueue(_ end: PasteQueueEnd) {
    guard let queue = pasteQueue else { return }
    pasteQueue = nil
    snippetExpander.watchesPaste = false
    statusItem?.pasteQueue = nil
    let symbol = PasteQueue.symbol
    switch end {
    case .finished:
      island.show("粘贴队列已粘完", detail: "\(queue.entries.count) 条", tone: .success, symbol: symbol)
    case .lastReady:
      island.show(
        "粘贴队列到最后一条了", detail: "\(Island.excerpt(queue.current.title))", tone: .success,
        symbol: symbol)
    case .replaced:
      island.show("粘贴队列已停止", detail: "剪贴板换成了别的内容", tone: .info, symbol: symbol)
    case .stopped:
      island.show("粘贴队列已停止", tone: .info, symbol: symbol)
    case .quiet: break
    }
  }

  /// 岛上「粘贴队列 2 / 5」带「停止」、菜单栏角标跟上。开始那一次（和拦截中途失效时）说怎么用：听得到 ⌘V 就说按 ⌘V；
  /// 听不到说用「粘贴下一条」（没给辅助功能时说给，带去授权）
  func showPasteQueue(starting: Bool) {
    guard let queue = pasteQueue else { return }
    statusItem?.pasteQueue = (queue.position, queue.remaining)
    var actions = [Island.Action("停止") { [weak self] in self?.stopPasteQueue(.stopped) }]
    var hint: LocalizedStringResource?
    if starting {
      if snippetExpander.listensForPaste {
        hint = "每按一次 ⌘V 粘一条，粘完自动换下一条"
      } else if Permissions.isAccessibilityTrusted {
        hint = "现在听不到 ⌘V，用「粘贴下一条」换下一条"
      } else {
        if Permissions.isLimitedToChosenApps {
          hint = "用「粘贴下一条」换；要按 ⌘V 自动换，在系统设置里打开「控制整台Mac和所有App」"
        } else {
          hint = "授权辅助功能后每次 ⌘V 自动换下一条；现在用「粘贴下一条」换"
        }
        actions.append(.settings(for: .accessibility))
      }
    }
    island.show(queue.notice(hint: hint), actions: actions)
  }
}
