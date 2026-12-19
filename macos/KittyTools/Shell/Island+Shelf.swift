// 刘海岛的文件暂存（2026-12-19，拍板 S1–S3、E3；架子和画面在 IslandShelf.swift）：拖着文件靠近刘海时长出一格「暂存」、
// 松手放进去，那一张上那一排的点开、拖走、右键、共享、清空。
// 怎么认「拖着文件靠近刘海」（思路参考 NotchDrop（MIT）：全局鼠标拖动 + 拖放剪贴板；它的界面写法和岛不一样，这里自己写，
// 没拷代码）：全局 + 本 App 的鼠标监听只看按下、拖动、松开——按下时记下拖放剪贴板（NSPasteboard(name: .drag)）的
// changeCount；拖动中指针进了刘海附近（IslandShelf.isNear；岛开着时整个形体也算）才去看它：changeCount 变过（这一下按住
// 真起了一次拖放，不是拖窗口、选文字）、里面有文件，就开那一格（那一张只画暂存那一块，shelfOnly）。窗口只在指针落在岛上时
// 接鼠标（hover 那一套，接住拖放），平时照旧点穿；指针离开 1.5 秒收（同那一张），松开没放进来就收。
// 监听只在刘海岛插件添加着、「文件暂存」开着时装（mac-native §1）；拖放剪贴板只在指针靠近刘海时才去问（每次问是一次进程间
// 调用：拖窗口划过刘海下面时最多每 0.1 秒一次），按下时问一次。只认带文件地址的拖放：邮件附件、照片这类给的是「文件承诺」
// （放下才生成文件，要拷进来），不收。

import AppKit
import SwiftUI

extension Island {
  /// 装 / 卸拖放的监听（start、插件添加 / 移除、「文件暂存」开关变了时调）
  func rewatchShelf() {
    let wanted = hasExtras && shelfEnabled && !isStaged
    if wanted, shelfMonitors.isEmpty {
      let events: NSEvent.EventTypeMask = [.leftMouseDown, .leftMouseDragged, .leftMouseUp]
      let local = NSEvent.addLocalMonitorForEvents(matching: events) { [weak self] event in
        let type = event.type
        MainActor.assumeIsolated { self?.shelfEvent(type) }
        return event
      }
      let global = NSEvent.addGlobalMonitorForEvents(matching: events) { [weak self] event in
        let type = event.type
        MainActor.assumeIsolated { self?.shelfEvent(type) }
      }
      shelfMonitors = [local, global].compactMap { $0 }
    } else if !wanted, !shelfMonitors.isEmpty {
      shelfMonitors.forEach(NSEvent.removeMonitor)
      shelfMonitors = []
      disarmShelf()
    }
  }

  private func shelfEvent(_ type: NSEvent.EventType) {
    switch type {
    case .leftMouseDown:
      dragBaseline = NSPasteboard(name: .drag).changeCount
      dragHasFiles = nil
    case .leftMouseDragged:
      followFileDrag()
    case .leftMouseUp:
      dragBaseline = nil
      dragHasFiles = nil
      guard shelfReceiving else { return }
      // 放进来的那一下（performDragOperation）和这一下松开谁先到说不准：等一拍，还没放进来才收
      shelfEnd?.cancel()
      shelfEnd = Task { [weak self] in
        try? await Task.sleep(for: Self.shelfEndDelay)
        guard !Task.isCancelled else { return }
        self?.disarmShelf()
      }
    default:
      break
    }
  }

  /// 松开之后等多久还没放进来就收
  static let shelfEndDelay = Duration.milliseconds(300)
  /// 拖着别的东西（窗口、选中的文字）划过刘海下面时，隔多久再问一次拖放剪贴板
  static let dragRecheck: CFTimeInterval = 0.1

  /// 拖动中：正在接就按指针在不在岛上开关接鼠标（hover）；还没接、指针进了刘海附近、拖的是文件就开那一格
  private func followFileDrag() {
    // 从架子上往外拖的那一次不算（拖的是自己的格子）
    guard !shelfDraggingOut, let baseline = dragBaseline else { return }
    let point = NSEvent.mouseLocation
    if shelfReceiving, isBoardOpen {
      hover(shapeContains(point))
      return
    }
    // 那一张在拖着的时候收了（指针离开了 1.5 秒）：再靠近就重新开
    if shelfReceiving { disarmShelf() }
    guard dragHasFiles != false, isNearShelf(point), takesShelfDrop else { return }
    if dragHasFiles == nil {
      let now = CACurrentMediaTime()
      guard now - dragCheckedAt >= Self.dragRecheck else { return }
      dragCheckedAt = now
      let pasteboard = NSPasteboard(name: .drag)
      // changeCount 没变：这一下按住还没起拖放（或者根本不是拖放，比如拖窗口），下次再问
      guard pasteboard.changeCount != baseline else { return }
      dragHasFiles = pasteboard.canReadObject(
        forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true])
    }
    guard dragHasFiles == true else { return }
    armShelf()
  }

  /// 开始接：那一张没开就开出只有暂存那一格的那一张；开着就让它的暂存那一块变成「松手放进暂存」
  private func armShelf() {
    shelfEnd?.cancel()
    if isBoardOpen {
      withAnimation(Self.resize) { shelfReceiving = true }
    } else {
      openBoard(dropping: true)
      haptic()
    }
    hover(shapeContains(NSEvent.mouseLocation))
  }

  /// 不接了（松开没放进来、监听卸了）：开出来的那一格收起；那一张原来就开着的照旧开着、暂存那一块换回来
  func disarmShelf() {
    shelfEnd?.cancel()
    shelfEnd = nil
    guard shelfReceiving else { return }
    shelfTargeted = false
    if isBoardOpen, shelfOnly {
      shelfReceiving = false
      dismiss()
      return
    }
    withAnimation(Self.resize) { shelfReceiving = false }
    if !isHovered { window?.ignoresMouseEvents = true }
  }

  /// 指针在刘海附近（家那块刘海；没有家时主显示器菜单栏正中），或者岛开着、指针在形体上
  private func isNearShelf(_ point: CGPoint) -> Bool {
    if isOpen, shapeContains(point) { return true }
    return shelfZone().map { IslandShelf.isNear(point, zone: $0) } ?? false
  }

  /// 拖文件去哪里：家那块屏的刘海（硬件的、画出来的）；没有家时是主显示器菜单栏正中（岛在菜单栏下方照无刘海的样子长）
  private func shelfZone() -> CGRect? {
    if let home { return Self.zone(home.geometry, on: home.screen.frame) }
    guard let main = NSScreen.screens.first else { return nil }
    return IslandShelf.capsuleZone(
      screen: main.frame, menuBar: main.frame.maxY - main.visibleFrame.maxY,
      systemIsland: Self.hasSystemIsland(main))
  }

  private func shapeContains(_ point: CGPoint) -> Bool {
    guard let window, window.isVisible, !shapeFrame.isEmpty else { return false }
    return NSMouseInRect(point, shapeOnScreen(window), false)
  }

  /// 岛这会儿让不让暂存那一格顶上来：框选 / 启动台 / 状态屏 / 全屏藏着时不、键盘在岛上时不、推着时不；那一张开着照收；
  /// 岛上挂着带按钮的提示、挂着的提醒、活动的卡片时不（顶掉了按钮就没了）——等它走了再拖过来；一条只是告诉你一声的提示
  /// 照样顶掉（它记在最近的提示里）。窗口正摆在别的屏上开着东西时也不（那一格会长到那块屏上）
  private var takesShelfDrop: Bool {
    guard !isSuppressed(), !holdsKeyboard, !isPulling else { return false }
    // 那一张开着：上面得有暂存那一块（开的时候「文件暂存」关着就没有）
    if isBoardOpen { return showsShelf }
    if let content, !actions.isEmpty || content.isPinned || cardActivity != nil { return false }
    if isOpen, let screen = window?.screen, let zone = shelfZone(),
      !screen.frame.intersects(zone)
    {
      return false
    }
    return true
  }

  // MARK: 放进来（IslandHost 是拖放的目标）

  /// 拖着的文件进了岛的窗口 / 在上面动：正在接才收（拖的是架子上自己的格子不收），那一格亮起来
  func shelfDragOperation(_ info: any NSDraggingInfo) -> NSDragOperation {
    guard shelfReceiving, isBoardOpen, !shelfDraggingOut else {
      return []
    }
    if !shelfTargeted { shelfTargeted = true }
    // 只记位置：不说「拷贝」（访达那边什么都不做）。对方不给通用的就退到替身、拷贝
    let mask = info.draggingSourceOperationMask
    return [NSDragOperation.generic, .link, .copy].first { mask.contains($0) } ?? []
  }

  /// 放下了：文件地址放进架子；那一格原地换成架子那一排（放进去的就在最前），指针离开 1.5 秒收
  func dropOnShelf(_ info: any NSDraggingInfo) -> Bool {
    guard shelfDragOperation(info) != [] else { return false }
    let urls =
      info.draggingPasteboard.readObjects(
        forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true]) as? [URL] ?? []
    guard !urls.isEmpty else { return false }
    shelfEnd?.cancel()
    shelfEnd = nil
    let added = shelf.add(urls)
    changedAt = .now
    shelfTargeted = false
    withAnimation(Self.resize) { shelfReceiving = false }
    hover(shapeContains(NSEvent.mouseLocation))
    Self.post(
      added > 0 ? String(localized: "放进暂存了 \(added) 个") : String(localized: "暂存里已经有了"))
    return true
  }

  // MARK: 那一排上的操作

  /// 点一个格子：文件还在就收起那一张、用默认的 App 打开；不在了从架子上拿掉
  func openShelfItem(_ url: URL) {
    guard shelf.prune().contains(url) else { return }
    perform(Action("打开", opens: true) { NSWorkspace.shared.open(url) })
  }

  func revealShelfItem(_ url: URL) {
    guard shelf.prune().contains(url) else { return }
    perform(Action.reveal(url))
  }

  /// 系统共享面板（隔空投送、信息、邮件……）：urls 为 nil 是架子上全部
  func shareShelf(_ urls: [URL]? = nil) {
    let present = shelf.prune()
    let files = urls.map { $0.filter(present.contains) } ?? present
    guard !files.isEmpty else { return }
    perform(Action("共享…") { SharePicker.show(files) })
  }

  func removeFromShelf(_ url: URL) {
    shelf.remove(url)
    changedAt = .now
  }

  /// 清空：只是从架子上拿掉，文件原地不动（不问）
  func clearShelf() {
    shelf.clear()
    changedAt = .now
    Self.announce("暂存清空了")
  }

  /// 一个格子的右键菜单
  func shelfMenu(for url: URL) -> NSMenu {
    NSMenu.of([
      ActionMenu.Item(title: "打开") { [weak self] in self?.openShelfItem(url) },
      ActionMenu.Item(title: "在访达中显示") { [weak self] in self?.revealShelfItem(url) },
      ActionMenu.Item(title: "共享…") { [weak self] in self?.shareShelf([url]) },
      ActionMenu.Item(title: "移除", section: 1, isDestructive: true) { [weak self] in
        self?.removeFromShelf(url)
      },
    ])
  }

  /// 开始从架子上拖一个出去：文件不在了就不拖（拿掉它）；拖着的时候岛不按指针算进出（拖出岛外不收，松手再算）
  func shelfDragBegan(_ url: URL) -> Bool {
    guard shelf.prune().contains(url) else { return false }
    shelfDraggingOut = true
    holdPointer(true)
    return true
  }

  /// 拖完了：放成了就从架子上拿掉（按住 ⌥ 放下是拷贝，留着）；文件被挪走了也一并拿掉
  func shelfDragEnded(_ url: URL, operation: NSDragOperation, option: Bool) {
    shelfDraggingOut = false
    if !IslandShelf.keeps(after: operation, option: option) { shelf.remove(url) }
    shelf.prune()
    holdPointer(false)
  }
}
