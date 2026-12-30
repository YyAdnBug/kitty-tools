// 把 App 从启动台拖进程序坞（2026-12-30，用户「先做这三样」）。网格里的拖动是界面自己画的、系统不知道，所以指针进了程序坞
// 那一块就换成系统的拖曳（NSDraggingSession，剪贴板上是这个 App 的文件网址，程序坞本来就收从访达拖来的 App）：启动台收起、
// 露出程序坞，松在哪就加在哪；布局还是拖之前的。文件夹拖不进去（程序坞没有对应的东西），搜索结果不能拖。
// 几条是同类项目实测过的（mac-oss-check/pitfalls.md「launchpad」）：只给 .link（给 .copy 的话松在程序坞右边的文件夹上会把整个 App
// 拷过去，给 .move 会搬走）；网址写成字符串、不拿 NSURL 当 writer（系统会当成要改别家的 App、弹「已阻止修改」）；
// 拖曳没结束之前起手的那块面板不能先没（总控 finishClose 等 onDragEnd）。

import AppKit

enum LaunchpadDockDrop {
  /// 启动台盖着程序坞、或者程序坞自动隐藏时，底边上这么宽算到了程序坞：要在碰到屏幕边之前就交出去，
  /// 自动隐藏的程序坞只在拖着的指针**进入**屏幕边时才出来
  nonisolated static let band: CGFloat = 32

  static func zone(on screen: NSScreen, covers: Bool) -> CGRect? {
    // 「显示器具有单独的空间」关着时程序坞只在主屏
    let hidesHere =
      preference("autohide") as? Bool == true
      && (NSScreen.screensHaveSeparateSpaces || screen == NSScreen.screens.first)
    return zone(
      frame: screen.frame, visible: screen.visibleFrame, covers: covers,
      hidesAtBottom: hidesHere
        && DockPreviewLayout.Edge(orientation: preference("orientation") as? String) == .bottom)
  }

  /// 指针进了这一块就交给系统（屏幕坐标，左下角为原点；纯函数）；程序坞不在这块屏上是 nil。
  /// ponytail: 程序坞在左右两边时只有它露在启动台上面（从程序坞里的启动台图标打开）才算——盖着的时候那条边是拖着翻页用的，
  /// 抢过来的话往边上一甩就收起了启动台；别的 App 全屏时打开的也不算（那时程序坞藏着、偏好又没写自动隐藏）
  nonisolated static func zone(
    frame: CGRect, visible: CGRect, covers: Bool, hidesAtBottom: Bool
  ) -> CGRect? {
    // visibleFrame 让出来的就是常驻的程序坞；自动隐藏时也可能让出几个点
    let (bottom, left, right) = (
      visible.minY - frame.minY, visible.minX - frame.minX, frame.maxX - visible.maxX
    )
    let bar: CGFloat = 8
    if bottom > bar || hidesAtBottom {
      return CGRect(
        x: frame.minX, y: frame.minY, width: frame.width,
        height: covers || bottom <= bar ? band : bottom)
    }
    guard !covers else { return nil }
    if left > bar {
      return CGRect(x: frame.minX, y: frame.minY, width: left, height: frame.height)
    }
    if right > bar {
      return CGRect(x: visible.maxX, y: frame.minY, width: right, height: frame.height)
    }
    return nil
  }

  private static func preference(_ key: String) -> Any? {
    CFPreferencesCopyAppValue(key as CFString, LaunchpadDock.domain as CFString)
  }
}

extension LaunchpadPanel: NSDraggingSource {
  /// 正拖着的 App 到了程序坞：换成系统的拖曳，返回接过来了没有。`event` 是这一下 leftMouseDragged（系统拖曳要拿它起头）
  func handOffToDock(_ event: NSEvent) -> Bool {
    guard let model, let drag = model.drag, drag.isDragging,
      let app = drag.appID.flatMap({ model.app(id: $0) }), let screen,
      LaunchpadDockDrop.zone(on: screen, covers: coversDock)?
        .contains(convertPoint(toScreen: event.locationInWindow)) == true
    else { return false }
    Log.launchpad.info("把 App 拖到程序坞：交给系统拖")
    // 图从跟手的那一份现在的位置接着：同样大（1.1 倍），图标中心比那一份的中心高 iconLift
    let side = model.metrics.icon * 1.1
    let point = host.convert(event.locationInWindow, from: nil)
    let frame = CGRect(
      x: point.x + drag.grabOffset.width - side / 2,
      y: point.y + drag.grabOffset.height - LaunchpadMetrics.iconLift - side / 2,
      width: side, height: side)
    let image = model.icons.icon(for: app, size: side)
    model.handOffDrag()
    // 盖着程序坞的话先降到它下面：不然它看不见、也收不到松手
    level = Self.belowDock
    let pasteboard = NSPasteboardItem()
    pasteboard.setString(app.url.absoluteString, forType: .fileURL)
    let item = NSDraggingItem(pasteboardWriter: pasteboard)
    item.setDraggingFrame(frame, contents: image)
    isDraggingToDock = true
    // 启动台收起了，没松在程序坞上也没有原位可飞回
    host.beginDraggingSession(with: [item], event: event, source: self)
      .animatesToStartingPositionsOnCancelOrFail = false
    onDragToDock?()
    return true
  }

  func draggingSession(
    _ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext
  ) -> NSDragOperation {
    context == .outsideApplication ? .link : []
  }

  /// 拖着时按 ⌘ / ⌥ 不换成搬走、拷贝
  func ignoreModifierKeys(for session: NSDraggingSession) -> Bool { true }

  func draggingSession(
    _ session: NSDraggingSession, endedAt screenPoint: NSPoint, operation: NSDragOperation
  ) {
    Log.launchpad.info("拖到程序坞：\(operation.isEmpty ? "没放下" : "放下了")")
    isDraggingToDock = false
    let done = onDragEnd
    onDragEnd = nil
    done?()
  }
}
