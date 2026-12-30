// 刘海岛的文件暂存（2026-12-19，拍板 S1–S3、E3；架子和画面在 IslandShelf.swift）：拖着文件靠近刘海时长出一格「暂存」、
// 松手放进去，那一张上那一排的点开、拖走、右键、共享、清空。
// 怎么认「拖着文件靠近刘海」（思路参考 NotchDrop（MIT）：全局鼠标拖动 + 拖放剪贴板；它的界面写法和岛不一样，这里自己写，
// 没拷代码）：全局 + 本 App 的鼠标监听只看按下、拖动、松开——按下时记下拖放剪贴板（NSPasteboard(name: .drag)）的
// changeCount；拖动中指针进了刘海附近（IslandShelf.isNear；岛开着时整个形体也算）才去看它：changeCount 变过（这一下按住
// 真起了一次拖放，不是拖窗口、选文字）、里面有文件，就开那一格（那一张只画暂存那一块，shelfOnly）。窗口只在指针落在岛上时
// 接鼠标（hover 那一套，接住拖放），平时照旧点穿；指针离开岛和刘海附近 1.5 秒收（从没进过岛也收），松开没放进来就收。
// 监听只在刘海岛插件添加着、「文件暂存」开着时装（mac-native §1）；拖放剪贴板只在指针靠近刘海时才去问（每次问是一次进程间
// 调用：拖窗口划过刘海下面时最多每 0.1 秒一次），按下时问一次。只认带文件地址的拖放：邮件附件、照片这类给的是「文件承诺」
// （放下才生成文件，要拷进来），不收；临时目录里的（别的程序、本 App 的晾衣绳给的一次性副本）也不收。
// 本 App 自己的窗口（剪贴板面板、晾衣绳）拖出来的大概率认不出：拖放会话在嵌套的跟踪循环里，本地监听收不到拖动（没验）。
// 日志（Log.island）只记个数和拖放的结果，不记文件名、路径。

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
      Log.island.info("暂存：装上拖放的监听")
    } else if !wanted, !shelfMonitors.isEmpty {
      shelfMonitors.forEach(NSEvent.removeMonitor)
      shelfMonitors = []
      disarmShelf()
      Log.island.info("暂存：卸下拖放的监听")
    }
  }

  private func shelfEvent(_ type: NSEvent.EventType) {
    switch type {
    case .leftMouseDown:
      dragBaseline = NSPasteboard(name: .drag).changeCount
      dragHasFiles = false
      // 兜底：往外拖的那一次收不到结束回调（拖着时那一张被音量提示换掉、窗口换了一扇），别让之后拖进来全失效
      shelfDraggingOut = false
    case .leftMouseDragged:
      followFileDrag()
    case .leftMouseUp:
      dragBaseline = nil
      dragHasFiles = false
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
    // 「所有显示器」：拖着时没有鼠标移动的事件，岛在这里跟到指针那块屏
    followHome()
    let point = NSEvent.mouseLocation
    if shelfReceiving, isBoardOpen {
      followReceiving(point)
      return
    }
    // 那一张在拖着的时候收了（指针离开了 1.5 秒）：再靠近就重新开
    if shelfReceiving { disarmShelf() }
    guard isNearShelf(point), takesShelfDrop else { return }
    if !dragHasFiles {
      let now = CACurrentMediaTime()
      guard now - dragCheckedAt >= Self.dragRecheck else { return }
      dragCheckedAt = now
      dragHasFiles = Self.hasFiles(NSPasteboard(name: .drag), since: baseline)
    }
    guard dragHasFiles else { return }
    armShelf()
  }

  /// 按下（changeCount 是 baseline）之后，拖放剪贴板上有没有文件。false 只是「这会儿还没有」，隔 dragRecheck 再问，
  /// 别记成「这次拖的不是文件」：还没起拖放时计数没变；来源 App 先清空、后写入，清空那一下计数就变了，写进去时不再变
  /// （Sapphire #278）。问一次约 12 微秒
  static func hasFiles(_ pasteboard: NSPasteboard, since baseline: Int) -> Bool {
    pasteboard.changeCount != baseline
      && pasteboard.canReadObject(
        forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true])
  }

  /// 接着的时候指针动了：在形体上接鼠标（hover）。开出来的那一格（shelfOnly）：指针离开形体又不在刘海附近 leaveDelay
  /// 就收——从没进过形体也一样（hover(false) 只在进过之后才排收起，不然那一格一直开着挡菜单栏）；回到刘海附近不收
  private func followReceiving(_ point: CGPoint) {
    let inside = shapeContains(point)
    hover(inside)
    guard shelfOnly, !inside else {
      shelfAway?.cancel()
      shelfAway = nil
      return
    }
    if shelfZone().map({ IslandShelf.isNear(point, zone: $0) }) == true {
      // 那一张还开着时 dwell 是离开后的收起计时（不是收起时缩回的那个）
      dwell?.cancel()
      shelfAway?.cancel()
      shelfAway = nil
    } else if shelfAway == nil {
      shelfAway = Task { [weak self] in
        try? await Task.sleep(for: Self.leaveDelay)
        guard !Task.isCancelled, let self else { return }
        self.shelfAway = nil
        if self.shelfReceiving, self.shelfOnly, !self.isHovered { self.disarmShelf() }
      }
    }
  }

  /// 开始接：那一张没开就开出只有暂存那一格的那一张；开着就让它的暂存那一块变成「松手放进暂存」
  private func armShelf() {
    shelfEnd?.cancel()
    if isBoardOpen {
      withAnimation(Self.resize) { shelfReceiving = true }
      Log.island.info("暂存：拖着文件到了开着的那一张上")
    } else {
      openBoard(dropping: true)
      haptic()
      Log.island.info("暂存：拖着文件靠近刘海，开出那一格")
    }
    followReceiving(NSEvent.mouseLocation)
  }

  /// 不接了（松开没放进来、监听卸了）：开出来的那一格收起；那一张原来就开着的照旧开着、暂存那一块换回来
  func disarmShelf() {
    shelfEnd?.cancel()
    shelfEnd = nil
    shelfAway?.cancel()
    shelfAway = nil
    guard shelfReceiving else { return }
    Log.island.info("暂存：没放进来，那一格收了")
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
  func shelfZone() -> CGRect? {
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

  private var takesShelfDrop: Bool {
    Self.takesShelfDrop(
      suppressed: isSuppressed(), holdsKeyboard: holdsKeyboard, pulling: isPulling,
      boardOpen: isBoardOpen, showsShelf: showsShelf,
      showing: content.map { (actions: !actions.isEmpty, pinned: $0.isPinned) },
      card: cardActivity != nil,
      elsewhere: isOpen
        && window?.screen.map { screen in
          shelfZone().map { !screen.frame.intersects($0) } ?? false
        } == true)
  }

  /// 岛这会儿让不让暂存那一格顶上来（纯函数）：框选 / 启动台 / 状态屏 / 全屏藏着时（suppressed）不、键盘在岛上时不、推着时不；
  /// 那一张开着时看它上面有没有暂存那一块；岛上挂着带按钮的提示、挂着的提醒、活动的卡片时不（顶掉了按钮就没了）——等它走了
  /// 再拖过来；一条只是告诉你一声的提示照样顶掉（它记在最近的提示里）；窗口正摆在别的屏上开着东西时也不（那一格会长到那块屏上）
  static func takesShelfDrop(
    suppressed: Bool, holdsKeyboard: Bool, pulling: Bool, boardOpen: Bool, showsShelf: Bool,
    showing: (actions: Bool, pinned: Bool)?, card: Bool, elsewhere: Bool
  ) -> Bool {
    guard !suppressed, !holdsKeyboard, !pulling else { return false }
    if boardOpen { return showsShelf }
    if let showing, showing.actions || showing.pinned || card { return false }
    return !elsewhere
  }

  // MARK: 放进来（IslandHost 是拖放的目标）

  /// 拖着的文件进了岛的窗口 / 在上面动：正在接才收（拖的是架子上自己的格子不收），那一格亮起来
  func shelfDragOperation(_ info: any NSDraggingInfo) -> NSDragOperation {
    guard shelfReceiving, isBoardOpen, !shelfDraggingOut else {
      return []
    }
    if !shelfTargeted { shelfTargeted = true }
    return Self.shelfDropOperation(info.draggingSourceOperationMask)
  }

  /// 接拖进来的文件用哪种操作（纯函数）：只记位置，不说「拷贝」（访达那边什么都不做）；对方不给通用的就退到替身、拷贝，
  /// 都不给就不收
  static func shelfDropOperation(_ mask: NSDragOperation) -> NSDragOperation {
    [NSDragOperation.generic, .link, .copy].first { mask.contains($0) } ?? []
  }

  /// 放下了：文件地址放进架子；那一格原地换成架子那一排（放进去的就在最前），指针离开 1.5 秒收
  func dropOnShelf(_ info: any NSDraggingInfo) -> Bool {
    guard shelfDragOperation(info) != [] else { return false }
    let urls =
      info.draggingPasteboard.readObjects(
        forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true]) as? [URL] ?? []
    // 临时目录里的是一次性副本（别的程序、本 App 的晾衣绳给的），放进来过一会儿就自己没了：不收
    let kept = urls.filter {
      !IslandShelf.isTemporary(IslandShelf.key($0), temporary: NSTemporaryDirectory())
    }
    guard !kept.isEmpty else {
      // 日志可记：只有个数
      Log.island.info("暂存：拖进来的 \(urls.count) 个都在临时目录里，不收")
      return false
    }
    shelfEnd?.cancel()
    shelfEnd = nil
    shelfAway?.cancel()
    shelfAway = nil
    let added = shelf.add(kept)
    // 日志可记：只有个数
    Log.island.info(
      "暂存：放进来 \(kept.count) 个（新加 \(added) 个，临时目录里的 \(urls.count - kept.count) 个不收），架子上共 \(shelf.items.count) 个"
    )
    changedAt = .now
    shelfTargeted = false
    withAnimation(Self.resize) { shelfReceiving = false }
    hover(shapeContains(NSEvent.mouseLocation))
    Self.post(
      added > 0 ? String(localized: "放进暂存了 \(added) 个") : String(localized: "暂存里已经有了"))
    return true
  }

  // MARK: 那一排上的操作

  /// 点一个格子：文件还在就收起那一张、用默认的 App 打开；不在了从架子上拿掉；所在的盘没接上就说一声
  func openShelfItem(_ url: URL) {
    guard usable(url, doing: "打开") else { return }
    performHoldingClicks(Action("打开", opens: true) { NSWorkspace.shared.open(url) })
  }

  func revealShelfItem(_ url: URL) {
    guard usable(url, doing: "在访达中显示") else { return }
    performHoldingClicks(Action.reveal(url))
  }

  /// 系统共享面板（隔空投送、信息、邮件……）：urls 为 nil 是架子上全部（所在的盘没接上的不算）
  func shareShelf(_ urls: [URL]? = nil) {
    let present = shelf.prune().filter(shelf.isAvailable)
    let files = urls.map { $0.filter(present.contains) } ?? present
    guard !files.isEmpty else { return }
    // 日志可记：只有个数
    Log.island.info("暂存：共享 \(files.count) 个")
    performHoldingClicks(Action("共享…") { SharePicker.show(files) })
  }

  /// 压成一个 ZIP（2026-12-30；访达右键那一套：放在第一个文件旁边、重名加「 2」、写不了就换个地方、慢的带「停止」）：
  /// urls 为 nil 是架子上全部（所在的盘没接上的不算）。做好的包也放进架子，再拖出去、共享的多半就是它
  func compressShelf(_ urls: [URL]? = nil) {
    let present = shelf.prune().filter(shelf.isAvailable)
    let files = urls.map { $0.filter(present.contains) } ?? present
    guard !files.isEmpty else { return }
    // 日志可记：只有个数
    Log.island.info("暂存：压缩 \(files.count) 个")
    performHoldingClicks(
      Action("压缩") { [weak self] in
        Archives.compress(files, format: .zip, island: self) { [weak self] in self?.compressed($0) }
      })
  }

  func compressed(_ archive: URL) {
    shelf.add([archive])
    Log.island.info("暂存：压缩好了，包放进架子")
    show(
      "已压缩", detail: "\(archive.lastPathComponent) · 也放进了暂存",
      actions: [.reveal(archive), Action("共享…") { SharePicker.show([archive]) }])
  }

  func removeFromShelf(_ url: URL) {
    shelf.remove(url)
    changedAt = .now
    // 日志可记：只有个数
    Log.island.info("暂存：移除 1 个，还有 \(shelf.items.count) 个")
  }

  /// 清空：只是从架子上拿掉、文件原地不动，不问；收起那一张，岛上说一声、带「撤销」（放回去）。按钮刚挪到指针下面的 0.3 秒内
  /// 不算（放进来之后 × 正好在指针下，perform 里的 clickGuard）
  func clearShelf() {
    let previous = shelf.items
    guard !previous.isEmpty else { return }
    performHoldingClicks(
      Action("清空暂存") { [weak self] in
        guard let self else { return }
        self.shelf.clear()
        // 日志可记：只有个数
        Log.island.info("暂存：清空 \(previous.count) 个")
        self.show(
          "暂存清空了", detail: "\(previous.count) 个文件还在原处", tone: .success,
          symbol: "tray.circle.fill",
          actions: [
            Action("撤销") { [weak self] in
              self?.shelf.restore(previous)
              Log.island.info("暂存：撤销清空")
            }
          ])
      })
  }

  /// 点开、在访达中显示前核一下：不在了（拿掉）返回 false；所在的盘没接上收起那一张、说一声
  private func usable(_ url: URL, doing action: String) -> Bool {
    guard shelf.prune().contains(url) else {
      Log.island.info("暂存：\(action)时文件已经不在了")
      return false
    }
    guard shelf.isAvailable(url) else {
      Log.island.info("暂存：\(action)时所在的盘没接上")
      performHoldingClicks(
        Action("打开") { [weak self] in
          self?.show(
            "这个文件所在的盘没接上", detail: "接上之后再点", tone: .warning, symbol: "externaldrive.fill")
        })
      return false
    }
    Log.island.info("暂存：\(action) 1 个")
    return true
  }

  /// 从那一排上点了东西、要收起那一张时：收起之后再接住一个双击间隔的点击——双击格子的第二下不会落到岛下面的窗口
  /// （最大化窗口的标题栏一双击就缩放 / 最小化）、别的 App 的工具栏上。窗口这时是透明的，接住就是吞掉
  private func performHoldingClicks(_ action: Action) {
    perform(action)
    guard !isStaged, !isBoardOpen, let window else { return }
    window.ignoresMouseEvents = false
    clickHold?.cancel()
    clickHold = Task { [weak self] in
      try? await Task.sleep(for: .seconds(NSEvent.doubleClickInterval))
      guard !Task.isCancelled, let self else { return }
      self.clickHold = nil
      if !self.isHovered, !self.isPeeking { self.window?.ignoresMouseEvents = true }
    }
  }

  /// 一个格子的右键菜单（移除只是从架子上拿掉、文件不动，不算危险：中性，mac-whisker §3）
  func shelfMenu(for url: URL) -> NSMenu {
    NSMenu.of([
      ActionMenu.Item(title: "打开") { [weak self] in self?.openShelfItem(url) },
      ActionMenu.Item(title: "在访达中显示") { [weak self] in self?.revealShelfItem(url) },
      ActionMenu.Item(title: "共享…") { [weak self] in self?.shareShelf([url]) },
      ActionMenu.Item(title: "压缩") { [weak self] in self?.compressShelf([url]) },
      ActionMenu.Item(title: "移除", section: 1) { [weak self] in self?.removeFromShelf(url) },
    ])
  }

  /// 空着时那一句说往哪拖
  enum ShelfSpot { case notch, menuBar, here }

  /// 往哪拖（同 shelfZone：家是刘海——硬件的、画出来的；没有家时主显示器菜单栏正中；那里也接不了时只能拖到开着的这一张上）。
  /// 摆出来的岛照它的样子
  var shelfSpot: ShelfSpot {
    if isStaged { return geometry.notchWidth != nil ? .notch : .menuBar }
    if home != nil { return .notch }
    return shelfZone() != nil ? .menuBar : .here
  }

  /// 开始从架子上拖一个出去：文件不在了就不拖（拿掉它）；拖着的时候岛不按指针算进出（拖出岛外不收，松手再算）
  func shelfDragBegan(_ url: URL) -> Bool {
    guard shelf.prune().contains(url), shelf.isAvailable(url) else { return false }
    shelfDraggingOut = true
    holdPointer(true)
    return true
  }

  /// 拖完了：放成了就从架子上拿掉（按住 ⌥ 放下是拷贝，留着）；文件被挪走了也一并拿掉
  func shelfDragEnded(_ url: URL, operation: NSDragOperation, option: Bool) {
    shelfDraggingOut = false
    let keeps = IslandShelf.keeps(after: operation, option: option)
    if !keeps { shelf.remove(url) }
    Log.island.info("暂存：拖出去 1 个，操作 \(operation.rawValue)，\(keeps ? "留着" : "拿掉")")
    shelf.prune()
    holdPointer(false)
  }
}
