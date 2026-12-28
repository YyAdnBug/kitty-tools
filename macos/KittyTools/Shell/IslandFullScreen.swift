// 某块屏上前台 App 是不是全屏（2026-11-18，照 Alcove「全屏时藏起」；设置 › 通用「提示」里的「全屏时藏起来」，默认关；
// 原来只看刘海屏，2026-11-27 产品体检 D4 起每块屏都看，岛的窗口在哪块屏就看哪块，没刘海的 Mac 也起作用）。
// 公开接口 CGWindowListCopyWindowInfo（不要授权，不读窗口名；mac-native §3 的 C 接口名单里登记了这个文件）。
// 怎么认（本机 macOS 27 实测，探针 build/research/focus-2026-11-17/probe/fullscreen，用户在场把 Safari 全屏 26 秒）：
// 全屏时前台 App 的普通窗口（第 0 层）从刘海下沿一直到屏幕底、和屏一样宽（1710 × 1074），程序坞那扇窗口（第 20 层、
// 整屏大）不在列表里；平时放大的窗口同样宽，但到程序坞上沿为止、程序坞在。菜单栏那一层的窗口全屏时照样在，认不了；
// 系统的展示选项（currentSystemPresentationOptions）只管本 App，也认不了。
// 两个 App 分屏全屏（Split View）时没有哪扇窗口和屏一样宽：几扇顶天立地的横着拼起来铺满就算（2026-12-25 对标排查；
// ponytail: 分屏的窗口位置按常理推的，没在真机上量过，中间那条黑缝放宽到 splitGap）。
// 程序坞那扇窗口按 com.apple.dock 此刻的进程号认，不看名字（issue #120）：窗口列表里的名字跟系统语言走，简体中文是「程序坞」、
// 阿拉伯语、希伯来语也不是「Dock」，原来按名字认就漏了，放大到底的窗口被当成全屏、点刘海没反应。
// 程序坞那扇窗口在别的屏上时认不了——这块屏上铺满的窗口和全屏一个样子——一律不算全屏（评审）；只有一块屏、或者全屏的
// 正是程序坞所在的那块时认得出。
// ponytail: 程序坞设成「自动隐藏」、这会儿藏着时，它那扇窗口不在屏上的列表里（issue #120 报告人的采样），放大到屏幕底的窗口（和左右
// 各半、拼满整屏的两扇）和全屏分不出来，照旧算全屏；程序坞在别的屏上时这一项等于不起作用。Apple 没有公开接口认别的 App 全屏没有；
// 要准得问窗口服务器这块屏此刻的桌面是哪一种（私有的 CGSCopyManagedDisplaySpaces，只读、不要授权，加之前要用户点头），
// 或者用辅助功能读前台窗口的 AXFullScreen（要授权）。
// 另一件也读同一份窗口列表：岛的窗口这会儿到底在不在当前桌面上（isOnScreen，issue #55，用法见 Island+Notch 的 verifyOnScreen）、
// 窗口服务器把它摆在哪（serverFrame，issue #84，用法见 Island+Notch 的 settleAfterScreenChange）。

import AppKit

enum IslandFullScreen {
  /// 程序坞那扇窗口的层（kCGDockWindowLevel）
  static let dockLayer = 20

  /// 分屏时两扇窗口中间那条缝最多多宽
  static let splitGap: CGFloat = 24

  /// 一扇窗口：属于哪个进程、第几层、在哪（CG 坐标：原点在主屏左上）、是不是程序坞的
  struct Window: Equatable {
    var pid: pid_t
    var layer: Int
    var frame: CGRect
    var isDock: Bool
  }

  /// 认（纯函数）：screen 是要看的那块屏（CG 坐标），top 是菜单栏 / 刘海那一条多高；第 0 层、顶在那一条下沿以内、底到
  /// 屏幕底的窗口里，前台进程有一扇和屏一样宽；或者一扇那么宽的都没有、几扇横着拼起来铺满（分屏），其中有前台进程的。
  /// 而且程序坞那扇窗口哪块屏上都没有
  static func isFullScreen(_ windows: [Window], screen: CGRect, top: CGFloat, front: pid_t) -> Bool
  {
    let dock = windows.contains { $0.isDock && $0.layer == dockLayer }
    guard !dock else { return false }
    let columns = windows.filter { window in
      window.layer == 0
        && window.frame.minX >= screen.minX - 1 && window.frame.maxX <= screen.maxX + 1
        && window.frame.minY <= screen.minY + top + 1 && abs(window.frame.maxY - screen.maxY) <= 1
    }.sorted { $0.frame.minX < $1.frame.minX }
    let whole = columns.filter { $0.frame.width >= screen.width - 1 }
    guard whole.isEmpty else { return whole.contains { $0.pid == front } }
    guard let first = columns.first, first.frame.minX <= screen.minX + 1,
      columns.contains(where: { $0.pid == front })
    else { return false }
    var right = first.frame.maxX
    for column in columns.dropFirst() {
      guard column.frame.minX <= right + splitGap else { return false }
      right = max(right, column.frame.maxX)
    }
    return right >= screen.maxX - 1
  }

  /// 同上，从窗口列表原样（CGWindowListCopyWindowInfo 的结果）开始（纯函数，issue #120）。dock：程序坞此刻的进程号；一个都没有
  /// （正在重新打开）时没法认，不算全屏
  static func isFullScreen(
    info: [[String: Any]], dock: Set<pid_t>, screen: CGRect, top: CGFloat, front: pid_t
  ) -> Bool {
    guard !dock.isEmpty else { return false }
    let windows = info.compactMap { window -> Window? in
      guard let bounds = window[kCGWindowBounds as String] as? NSDictionary,
        let rect = CGRect(dictionaryRepresentation: bounds),
        let pid = window[kCGWindowOwnerPID as String] as? pid_t
      else { return nil }
      return Window(
        pid: pid, layer: window[kCGWindowLayer as String] as? Int ?? 0, frame: rect,
        isDock: dock.contains(pid))
    }
    return isFullScreen(windows, screen: screen, top: top, front: front)
  }

  /// 现在这块屏上前台是不是全屏（读一次窗口列表，主线程，约 1 ms）。程序坞的进程号每次现查：它重新打开就换了
  static func isFullScreen(on screen: NSScreen) -> Bool {
    guard let front = NSWorkspace.shared.frontmostApplication?.processIdentifier,
      let main = NSScreen.screens.first,
      let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID)
        as? [[String: Any]]
    else { return false }
    let frame = CGRect(
      x: screen.frame.minX, y: main.frame.maxY - screen.frame.maxY, width: screen.frame.width,
      height: screen.frame.height)
    let dock = NSRunningApplication.runningApplications(withBundleIdentifier: DockWatcher.bundleID)
    return isFullScreen(
      info: list, dock: Set(dock.map(\.processIdentifier)), screen: frame,
      top: max(screen.safeAreaInsets.top, 24), front: front)
  }

  /// 窗口服务器说这扇窗口在不在当前桌面的在屏列表里（主线程，一次约 0.7 ms）；问不到是 nil。窗口自己的
  /// isOnActiveSpace 认不出「掉出了所有桌面」：没排上去、排下去了也说 true（2026-11-26 本机 27.0.1 探针）。
  /// 透明度 0 的窗口照样在列表里（全屏时藏着的岛不算不在）；排上去的那一拍事件循环走完就在，排下去要过 0.1–0.3 s 才不在。
  /// 列表整个是空的（屏都睡着、切到别的用户）算问不到
  static func isOnScreen(_ number: Int) -> Bool? {
    guard number > 0,
      let list = CGWindowListCopyWindowInfo(
        [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]],
      !list.isEmpty
    else { return nil }
    return list.contains { $0[kCGWindowNumber as String] as? Int == number }
  }

  /// 窗口服务器那边这扇窗口在哪（CG 坐标：原点在主屏左上；issue #84）；问不到是 nil
  static func serverFrame(_ number: Int) -> CGRect? {
    guard number > 0,
      let info =
        (CGWindowListCopyWindowInfo([.optionIncludingWindow], CGWindowID(number))
        as? [[String: Any]])?.first,
      let bounds = info[kCGWindowBounds as String] as? NSDictionary
    else { return nil }
    return CGRect(dictionaryRepresentation: bounds)
  }

  /// 窗口服务器摆的位置和 AppKit 记的 frame 对不上（纯函数，issue #84）：frame 翻成 CG 坐标（主屏顶边 = mainTop）比左上角，
  /// 差 1 pt 以上算。高度不比：AppKit 改了高、窗口服务器跟上之前那一拍两边本来就不一样，按左上角比不受它影响
  static func displaced(frame: CGRect, server: CGRect, mainTop: CGFloat) -> Bool {
    abs(frame.minX - server.minX) >= 1 || abs(mainTop - frame.maxY - server.minY) >= 1
  }

  /// 算不算掉出了当前桌面（纯函数，issue #55）：窗口自己以为排在屏上、有屏幕（屏都睡着时列表是空的）、窗口服务器却说不在
  static func lostSpace(visible: Bool, onScreen: Bool?, hasScreens: Bool) -> Bool {
    visible && hasScreens && onScreen == false
  }
}
