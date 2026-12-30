// 自家写剪贴板与模拟粘贴的唯一出口（mac-native §5）。写入后记下 changeCount 让 watcher 跳过；
// 划词取词后还原剪贴板时加 nspasteboard.org 的 TransientType（transient），别的剪贴板工具不会把还原记成新条目。
// 片段展开借用剪贴板（2026-11-22）也加：写进去的片段内容、过后还原的原内容都带它。
// 借剪贴板的三处（划词 ⌘C 兜底、片段展开、按住说话）都走 borrow → 写 → restoreLater / restore，原内容只在这里存一份：
// 上一次借的还没放回时又借，拿到的是用户原来那份，不是我们自己写进去的（对标排查 recording-B2）。
// 用户主动的复制不加，照常进别的剪贴板工具。
// 本 App 生成的新文字（译文、原文、计算结果、路径 / 网址、替换原文、识字、取色…）用 write(string:record: true)
// 写并同时记进剪贴板历史（recordText）；从历史取出的已有条目、划词还原、剪贴板面板里的色值块不记。
// 文件（录屏卡的「拷贝」）用 write(files:)，调用方自己记进历史（同截图的图片）；截图拷贝成 PNG 文件用 write(promising:)：
// 按下拷贝时只承诺一个文件 URL、谁来读才给（跨电脑的剪贴板工具按 ⌘C 那一刻就读，只能写一次、而且要马上写）。

import AppKit
import Carbon.HIToolbox
import Synchronization

/// 本 App 自己发出去的按下最后一次是什么时候（开机以来的秒数）：粘贴的 ⌘V、片段展开的 ⌫、划词的 ⌘C、访达的 ⌘C / ⌘V、
/// 触控板手势发的键、快进快退的 ← / →。系统的「上一次按下」（CGEventSource.secondsSinceLastEventType）把它们也算进去，
/// 触控板手势认「正在打字」时要分出来（第七轮体检 E9 评审：快进快退连着划、角落连点第二下被当成打字吞掉）。哪个线程都能记、能读
nonisolated enum OwnKeys {
  private static let last = Mutex(-Double.infinity)

  /// 发键之前调（发键是同步的，系统给事件打的时刻和这一刻差不了几毫秒）
  static func sent(at time: Double = ProcessInfo.processInfo.systemUptime) {
    last.withLock { $0 = time }
  }

  static var lastSent: Double { last.withLock { $0 } }
}

enum Paster {
  static let transientType = NSPasteboard.PasteboardType("org.nspasteboard.TransientType")
  /// 自家最近一次写入后的 changeCount
  private(set) static var ownChangeCount = -1
  /// 自家最近一次写入带不带 transient（片段展开借剪贴板、snapshot 之后的 restore）：粘贴队列不把它当成「用户换了」（第七轮体检 N9）
  private(set) static var ownTransient = false
  /// 最近一次 restore 是把 snapshot 那一刻的 changeCount（from）放回成了哪一个（to）：借了又原样放回的，粘贴队列认放回后的那个
  private(set) static var restored: (from: Int, to: Int)?
  private static var snapshotChangeCount = -1
  /// 用户在自家浮层里 ⌘C / ⌘X 之后的 changeCount（走 NSText.copy，不经 write）：照常记进历史，但没有来源、
  /// 不触发复制即译（体检 B20）。在复制那一刻记，不在轮询时看 key 窗口猜（轮询前浮层可能已收起、或别处已打开浮层）
  static var panelCopyChangeCount = -1

  /// 一次写完全部 item（每个 item 的多种表示也要一次写完，分两次 declare 会互相清空）
  static func write(_ items: [NSPasteboardItem], transient: Bool = false) {
    guard let first = items.first else { return }
    if transient { first.setData(Data(), forType: transientType) }
    let pasteboard = NSPasteboard.general
    pasteboard.clearContents()
    pasteboard.writeObjects(items)
    ownChangeCount = pasteboard.changeCount
    ownTransient = transient
  }

  /// 单个 item 的多种表示
  static func write(_ representations: [NSPasteboard.PasteboardType: Data]) {
    let item = NSPasteboardItem()
    for (type, data) in representations { item.setData(data, forType: type) }
    write([item])
  }

  /// 文件（录屏卡的「拷贝」）：每个文件一个 item、写文件 URL，粘贴进访达、邮件、聊天窗口得到文件本身。
  /// 本 App 新录的文件由调用方另记进历史（ClipboardStore.recordFiles；watcher 跳过自家写入）
  static func write(files: [URL]) {
    write(items(files: files))
  }

  /// 一个文件，先承诺、谁来读才给（截图拷贝成 PNG 文件：ScreenshotOutput.FileOffer）。provider 留在这里，直到下一次承诺
  /// （pasteboard item 不保证留着它；写好之后它只剩一个 URL）
  static func write(promising provider: some NSPasteboardItemDataProvider) {
    let item = NSPasteboardItem()
    item.setDataProvider(provider, forTypes: [.fileURL])
    write([item])
    promised = provider
  }
  private static var promised: (any NSPasteboardItemDataProvider)?

  /// 粘贴之后多久把原来的内容放回去。慢的 App 300 ms 里还没读剪贴板，会粘出放回来的旧内容；同类几家都是 0.5–1.5 秒
  static let restoreDelay = Duration.seconds(1)
  /// 借出去还没放回的那一次：原内容、借用时写进去后的 changeCount、等着放回的那一下
  private static var borrowed: (items: [NSPasteboardItem], written: Int, task: Task<Void, Never>)?
  /// 此刻剪贴板里是我们借着写的那份：这时按的 ⌘V 粘的是它，不是用户原来的
  static var isBorrowing: Bool {
    borrowed.map { NSPasteboard.general.changeCount == $0.written } ?? false
  }

  /// 借用剪贴板之前存下原内容，粘完交给 restoreLater / restore。上一次借的还没放回、剪贴板里还是我们写的那份时，给头一次存下的
  static func borrow() -> [NSPasteboardItem] {
    if let borrowed, isBorrowing { return borrowed.items }
    return snapshot()
  }

  /// 借来的写进去、⌘V 也发了：过 restoreDelay 放回去。这期间有人（用户、别的 App）写过剪贴板就留着他们的，不放回
  static func restoreLater(_ items: [NSPasteboardItem]) {
    let written = NSPasteboard.general.changeCount
    borrowed?.task.cancel()
    borrowed = (
      items, written,
      Task {
        try? await Task.sleep(for: restoreDelay)
        guard !Task.isCancelled else { return }
        if NSPasteboard.general.changeCount == written { restore(items) } else { borrowed = nil }
      }
    )
  }

  /// 借着的（还是我们写的那份）现在就放回，不等 restoreDelay：退出 App 前，和粘贴队列要看剪贴板是不是还是它那一条时
  static func returnBorrowed() {
    if let borrowed, isBorrowing { restore(borrowed.items) }
  }

  /// 存原内容时不去要的类型：Word 的两种链接有人来要才现场建一个书签，用户那份文档就成了「已修改」、标题的交叉引用会坏
  /// （对标排查 clipboard-A1）；两种都在时才是它。「dyn.」开头的照拷：没登记过的私有类型全是这个样子，不拷就放不回去
  nonisolated static func borrowable(
    _ types: [NSPasteboard.PasteboardType]
  ) -> [NSPasteboard.PasteboardType] {
    let links: Set = ["com.microsoft.Link-Source", "com.microsoft.ObjectLink"]
    let linked = links.isSubset(of: types.map(\.rawValue))
    return types.filter {
      !$0.rawValue.hasPrefix("com.microsoft.ole.source.")
        && !(linked && links.contains($0.rawValue))
    }
  }

  /// 「拷贝图像」：剪贴板里有图，带的那段字只是这张图的网址（Safari 26.2 前后和更早的这么放）——是图，不是文字
  /// （对标排查 notes-A6）
  static func isImageWithAddress(_ pasteboard: NSPasteboard) -> Bool {
    let types = pasteboard.types ?? []
    guard types.contains(.tiff) || types.contains(.png),
      let address = pasteboard.string(forType: .URL), !address.isEmpty,
      let text = pasteboard.string(forType: .string)?.trimmingCharacters(
        in: .whitespacesAndNewlines)
    else { return false }
    return text == address || text.removingPercentEncoding == address.removingPercentEncoding
  }

  /// 剪贴板此刻的内容（每个 item 的每种表示拷一份）。
  /// ponytail: 别的 App 承诺了、还没给的数据（文件承诺这类）这一下会去要；读得慢的 App 会让展开慢一点，真碰到再只存常见的几种
  private static func snapshot() -> [NSPasteboardItem] {
    snapshotChangeCount = NSPasteboard.general.changeCount
    return (NSPasteboard.general.pasteboardItems ?? []).map { item in
      let copy = NSPasteboardItem()
      for type in borrowable(item.types) {
        if let data = item.data(forType: type) { copy.setData(data, forType: type) }
      }
      return copy
    }
  }

  /// 把 borrow 存下的马上放回去（带 transient：别的剪贴板工具不把还原记成新的一条）；存下时是空的就清空
  static func restore(_ items: [NSPasteboardItem]) {
    borrowed?.task.cancel()
    borrowed = nil
    if items.isEmpty {
      NSPasteboard.general.clearContents()
      ownChangeCount = NSPasteboard.general.changeCount
      ownTransient = true
    } else {
      write(items, transient: true)
    }
    restored = (snapshotChangeCount, ownChangeCount)
  }

  /// 文件写进剪贴板的样子（剪贴板历史里的文件条目还原时也用它）
  static func items(files: [URL]) -> [NSPasteboardItem] {
    files.map { url in
      let item = NSPasteboardItem()
      item.setString(url.absoluteString, forType: .fileURL)
      return item
    }
  }

  /// 把本 App 生成的一段文字记进剪贴板历史：AppDelegate 启动时接到 `ClipboardStore.recordOwnText`（过敏感文本过滤、
  /// 已有同文只挪到最前）；单测里没接，是 nil，不记
  static var recordText: ((String) -> Void)?

  /// record：这段文字是本 App 生成的新内容（watcher 会跳过自家写入，所以自己记）。
  /// 从历史里取出的条目、划词还原、剪贴板面板开着时的色值块传 false（面板开着时记新条目会把选中跳走）
  static func write(string: String, record: Bool = false) {
    write([.string: Data(string.utf8)])
    if record { recordText?(string) }
  }

  /// 片段 {cursor} 最多往回挪这么多个字，再多就不挪（逐个发 ← 太久，用户也看得到光标在跑）
  static let maxCaretMoves = 500

  /// 呼出面板前 / 面板开着时记着的那个自家窗口里，现在能不能直接粘：窗口还在屏上、第一响应者是能编辑的 NSTextView
  /// （便签正文、标题框的字段编辑器都是）。给 nil = 不能，照旧走 Paster.pasteToFrontmost
  static func pasteTarget(in window: NSWindow?) -> NSTextView? {
    guard let window else { return nil }
    return pasteTarget(
      isOnScreen: window.isVisible && window.screen != nil, firstResponder: window.firstResponder)
  }

  /// 判断「粘到哪」的纯函数（单测用）：窗口在不在屏上 + 第一响应者是什么
  static func pasteTarget(isOnScreen: Bool, firstResponder: Any?) -> NSTextView? {
    guard isOnScreen, let view = firstResponder as? NSTextView, view.isEditable else { return nil }
    return view
  }

  /// 不激活本 App、不发合成按键：把 key 还给那个窗口，写剪贴板，直接调那个文本视图的 paste(_:)。
  /// movingLeft：片段的 {cursor}，粘完按这么多次 ←（同 ← 的语义）
  static func paste(into view: NSTextView, write: () -> Void, movingLeft moves: Int = 0) {
    view.window?.makeKey()
    write()
    view.paste(nil)
    guard (1...maxCaretMoves).contains(moves) else { return }
    for _ in 0..<moves { view.moveLeft(nil) }
  }

  /// 向前台 App 按一下某个键，修饰键只带 flags（热键里还按着的 ⌥ / ⇧ 不混进来）。未授权返回 false。
  /// 访达右键新建文件后按回车进入改名（NewFile.revealForRename）、「切换隐藏文件」按 ⇧⌘.（FileFlags）用
  @discardableResult static func press(_ key: Int, flags: CGEventFlags = []) -> Bool {
    guard Permissions.canControlFrontmost else { return false }
    let source = CGEventSource(stateID: .combinedSessionState)
    OwnKeys.sent()
    for keyDown in [true, false] {
      let event = CGEvent(keyboardEventSource: source, virtualKey: CGKeyCode(key), keyDown: keyDown)
      event?.flags = flags
      event?.post(tap: .cgSessionEventTap)
    }
    return true
  }

  /// 合成 ⌘C / ⌘V 用的修饰键：带上「左边那个 ⌘」的设备位（IOLLEvent.h 的 NX_DEVICELCMDKEYMASK），同真键盘。微软的远程桌面这类 App
  /// 看的是设备位，没有它对面只打出一个 v（对标排查 clipboard-B2）
  static let leftCommand = CGEventFlags(rawValue: CGEventFlags.maskCommand.rawValue | 0x8)

  /// 向前台 App 发 ⌘V。浮层不激活本 App，前台一直是原 App，所以不用等待、不用切前台。
  /// movingLeft：片段 {cursor}，⌘V 之后等 50 ms 按这么多次 ←，把光标挪回占位符处（超过 maxCaretMoves 不挪）。
  /// 未授权返回 false，内容仍留在剪贴板里
  static func pasteToFrontmost(movingLeft moves: Int = 0) -> Bool {
    guard Permissions.canControlFrontmost else {
      Log.app.warning("粘贴：没有辅助功能授权（或者只给了几个别的 App），没发 ⌘V（内容留在剪贴板里）")
      return false
    }
    Log.app.info(
      "粘贴：向 \(NSWorkspace.shared.frontmostApplication?.bundleIdentifier ?? "-") 发 ⌘V\(moves > 0 ? "，光标左移 \(moves)" : "")"
    )
    // 按当前布局找打出 v 的键（2026-12-30）：Dvorak 上美式 V 的位置是 k，发过去成了 ⌘K
    let key = CGKeyCode(HotKey.keyCode(typing: "v", command: true))
    let source = CGEventSource(stateID: .combinedSessionState)
    OwnKeys.sent()
    for keyDown in [true, false] {
      let event = CGEvent(keyboardEventSource: source, virtualKey: key, keyDown: keyDown)
      // 显式设 flags：热键里还按着的 ⌥ / ⇧ 不会混进来变成 ⌥⌘V / ⌘⇧V
      event?.flags = leftCommand
      event?.post(tap: .cgSessionEventTap)
    }
    // 同一个事件源、flags 清空（不然成了 ⌘← 跳到行首）。等粘贴落地再按：网页引擎（WKWebView，Safari、邮件这类；推断
    // Chromium 系同样）的粘贴是异步的，紧跟着按的 ← 会抢在粘贴前面（2026-11-22 片段展开探针：⌘V 后马上按，网页输入框里
    // 4 个 ← 有 1–2 个抢先；等 30 ms 以上全对），等 50 ms（mac-overlay-panel §5）
    // ponytail: 这 50 ms 里接着打的字会排在 ← 前面，光标差那么几个字；真有人碰到再改成看着粘贴落地（辅助功能读插入点）
    guard (1...maxCaretMoves).contains(moves) else { return true }
    Task {
      try? await Task.sleep(for: .milliseconds(50))
      OwnKeys.sent()
      for _ in 0..<moves {
        for keyDown in [true, false] {
          let event = CGEvent(
            keyboardEventSource: source, virtualKey: CGKeyCode(kVK_LeftArrow), keyDown: keyDown)
          event?.flags = []
          event?.post(tap: .cgSessionEventTap)
        }
      }
    }
    return true
  }
}
