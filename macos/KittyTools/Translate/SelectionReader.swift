// 划词取词：先用辅助功能（AX）直接读前台 App 的选中文本；读不到再「备份剪贴板 → 清空 → 发 ⌘C →
// 等剪贴板变化（最多约 500ms）→ 读文本 → 还原剪贴板」。和 C API 打交道的代码只在这里。
// AX 明确说「焦点在输入框里、选中的是空的」时就是没选中，不发 ⌘C 白等（issue #81：剪贴板一直不变时要等 0.5–0.7 s）；
// 发了 ⌘C 约 0.1 s 剪贴板还没动、菜单里「拷贝」又是灰的，也不再等（2026-12-30）。拷来的是整行（编辑器没选中时 ⌘C 拷整行）、
// 是访达里的文件时算没选中（isNotSelection）。
// 键盘在本 App 自己的窗口里（设置窗、便签的搜索框和标题）时不走 AX，在主线程直接读第一响应者的选区：同一个进程的 AX 请求不走
// 进程间，在调用的那条线程上当场由 AppKit 答，主线程外问就碰了视图（同 MenuBarItems 文件头；2026-12-28 诊断包 + 探针证实）。
// 调用方保证：取词完成前不显示翻译浮窗（先显示会取消原 App 的选区，⌘C 拿到空内容）。

import AppKit
import ApplicationServices
import Carbon.HIToolbox

enum SelectionReader {
  /// AX 读选区的结果
  enum Outcome: Equatable {
    /// 读到了选中的字
    case text(String)
    /// 网页里选中的字（焦点是网页区域、不止一个词、里面没有换行）：先 ⌘C，拿不到再用它
    case web(String)
    /// 焦点在原生输入框里、AX 说选中的是空的：确定没选中，不用 ⌘C 兜底
    case empty
    /// AX 读不到（Chromium / Electron 系常见）、或者不是输入框：交给 ⌘C 兜底
    case unknown
  }

  /// 「选中的是空的」信得过的焦点元素：系统的文本框、文本区、组合框（搜索框也是文本框）。网页区域（AXWebArea）、
  /// 自绘的视图不算——它们报空也可能只是没实现，照旧 ⌘C
  nonisolated static let trustedEmptyRoles: Set<String> = [
    kAXTextFieldRole, kAXTextAreaRole, kAXComboBoxRole,
  ]

  /// 纯函数配单测：role 是焦点元素的 AXRole，selected 是 AXSelectedText 读成功时的值（读失败 nil）。
  /// 辅助功能树开着的 Chromium 系浏览器给的字把跨着的几段接在一起（「dawn.At sunrise」），⌘C 拿到的才有空行（对标排查 translate-A2）。
  /// 网页里的编辑框角色是 AXTextArea，和原生的分不开，那里跨段选还是会接在一起
  nonisolated static func outcome(role: String?, selected: String?) -> Outcome {
    guard let selected else { return .unknown }
    let trimmed = selected.trimmingCharacters(in: .whitespacesAndNewlines)
    if !trimmed.isEmpty {
      let single = !trimmed.contains(where: \.isWhitespace) && trimmed.count <= 12
      return role == "AXWebArea" && !single && !trimmed.contains(where: \.isNewline)
        ? .web(selected) : .text(selected)
    }
    return role.map(trustedEmptyRoles.contains) == true ? .empty : .unknown
  }

  /// 键盘在不在本 App 自己的窗口里：有 key 窗口（不激活的面板当 key 时前台还是别的 App），或者前台就是本 App
  private static var isKeyboardOurs: Bool {
    NSApp.keyWindow != nil || NSWorkspace.shared.frontmostApplication?.processIdentifier == getpid()
  }

  /// 本 App 自己窗口里的选区：第一响应者是文本视图（输入框打着字时是它的字段编辑器）就直接读；密码框的字段编辑器读得到明文，
  /// 当没选中；别的（能选的说明文字……）交给 ⌘C 兜底
  static func ownSelection(in responder: NSResponder?) -> Outcome {
    guard let view = responder as? NSTextView else { return .unknown }
    if view.delegate is NSSecureTextField { return .empty }
    return outcome(
      role: kAXTextAreaRole,
      selected: (view.string as NSString).substring(with: view.selectedRange()))
  }

  static func read(pausing watcher: ClipboardWatcher) async -> String? {
    let outcome =
      isKeyboardOurs
      ? ownSelection(in: NSApp.keyWindow?.firstResponder) : await accessibilitySelection()
    return switch outcome {
    case .text(let text): text
    case .web(let text):
      // 苹果自己的（Safari、邮件）照旧直接用
      if NSWorkspace.shared.frontmostApplication?.bundleIdentifier?.hasPrefix("com.apple.") == true
      {
        text
      } else {
        await copySelection(pausing: watcher) ?? text
      }
    case .empty: nil
    case .unknown: await copySelection(pausing: watcher)
    }
  }

  /// AX 直接读别的 App 的（键盘在本 App 里时别调，见文件头）：不碰剪贴板。Chromium / Electron 系的 App 常常读不到，才需要 ⌘C 兜底
  @concurrent nonisolated static func accessibilitySelection() async -> Outcome {
    let system = AXUIElementCreateSystemWide()
    // 目标 App 卡住时 AX 调用会一直等：限 0.5 秒（设在全系统元素上 = 这个进程里所有元素的超时）
    AXUIElementSetMessagingTimeout(system, 0.5)
    var focused: CFTypeRef?
    guard
      AXUIElementCopyAttributeValue(system, "AXFocusedUIElement" as CFString, &focused) == .success,
      let focused, CFGetTypeID(focused) == AXUIElementGetTypeID()
    else { return .unknown }
    let element = unsafeDowncast(focused, to: AXUIElement.self)
    var selected: CFTypeRef?
    guard
      AXUIElementCopyAttributeValue(element, "AXSelectedText" as CFString, &selected) == .success,
      let text = selected as? String
    else { return .unknown }
    var role: CFTypeRef?
    _ = AXUIElementCopyAttributeValue(element, kAXRoleAttribute as CFString, &role)
    return outcome(role: role as? String, selected: text)
  }

  /// 译文粘回去之前：那个 App 里选中的还是不是原来那段（纯函数配单测）。读不到、网页里的（和 ⌘C 拿到的分段不一样）比不了，
  /// 照旧粘；空白不比
  /// ponytail: 只比字，不比位置：等译文时又去选了别处一模一样的字，会替换掉后选的那处
  nonisolated static func stillSelects(_ source: String, _ now: Outcome) -> Bool {
    switch now {
    case .text(let text): text.filter { !$0.isWhitespace } == source.filter { !$0.isWhitespace }
    case .empty: false
    case .web, .unknown: true
    }
  }

  /// 编辑器说明「这次拷的是整行，因为没选中字」的地方：VS Code 一家的 vscode-editor-data（一段 JSON），在 Chromium / WebKit 里
  /// 整个包进自定义数据（UTF-16 或 UTF-8，不解包，直接找那几个字节；拷的字里碰巧有这一句时引号是转义过的，对不上）
  private nonisolated static let editorDataTypes = [
    "vscode-editor-data", "org.chromium.web-custom-data",
    "com.apple.WebKit.custom-pasteboard-data",
  ]

  /// ⌘C 拷来的其实不是选中的字（纯函数配单测）：访达里选中的是文件（拷来的是文件名），或者编辑器里什么都没选、拷了整行。
  /// ponytail: JetBrains 系没选中时也拷整行，剪贴板里没有说明，认不出来
  nonisolated static func isNotSelection(
    types: [NSPasteboard.PasteboardType], data: (NSPasteboard.PasteboardType) -> Data?
  ) -> Bool {
    if types.contains(.fileURL) { return true }
    let mark = "\"isFromEmptySelection\":true"
    let marks = [Data(mark.utf8), mark.data(using: .utf16LittleEndian) ?? Data(mark.utf8)]
    return editorDataTypes.map { NSPasteboard.PasteboardType($0) }.contains { type in
      guard types.contains(type), let data = data(type) else { return false }
      return marks.contains { data.range(of: $0) != nil }
    }
  }

  /// ⌘C 兜底。期间暂停剪贴板采集（这次复制和还原都不是用户的复制）；原剪贴板内容按 item 逐项还原。
  /// ponytail: 只能还原当时已提供的数据，「延迟提供」的类型（promised data）还原不全
  private static func copySelection(pausing watcher: ClipboardWatcher) async -> String? {
    guard Permissions.canControlFrontmost else { return nil }
    let pasteboard = NSPasteboard.general
    watcher.pause()
    defer { watcher.resume() }
    // 键盘在本 App 自己窗口里时不去问菜单（同一个进程的 AX，见文件头）
    let front =
      isKeyboardOurs ? nil : NSWorkspace.shared.frontmostApplication?.processIdentifier
    let backup = Paster.borrow()
    pasteboard.clearContents()
    let cleared = pasteboard.changeCount
    let source = CGEventSource(stateID: .combinedSessionState)
    let key = CGKeyCode(HotKey.keyCode(typing: "c", command: true))  // 同 Paster：Dvorak 不在美式的位置
    OwnKeys.sent()
    for keyDown in [true, false] {
      let event = CGEvent(keyboardEventSource: source, virtualKey: key, keyDown: keyDown)
      event?.flags = Paster.leftCommand  // 热键里还按着的 ⌥ / ⇧ 不能混进来
      event?.post(tap: .cgSessionEventTap)
    }
    // 有的 App 先清空、再写入：变了却还没有字的，再看两回（拷的真是图片时多等 24 ms；对标排查 translate-A5）
    var text: String?
    var looks = 0
    var disabled = false
    for round in 0..<40 {
      if pasteboard.changeCount != cleared {
        text = pasteboard.string(forType: .string)
        looks += 1
        if text != nil || looks == 3 { break }
      } else if disabled, round >= 12 {
        // 自己处理 ⌘C、菜单却没跟上的 App 多等了这几回也没写：就是没选中
        Log.translate.info("划词：「拷贝」灰着，不等了")
        break
      }
      // 约 0.1 s 还没动静：刚发过 ⌘C，这时菜单里「拷贝」灰没灰是准的
      if round == 8, looks == 0, let front {
        disabled = await MenuShortcuts.copyIsDisabled(pid: front)
      }
      try? await Task.sleep(for: .milliseconds(12))
    }
    if text != nil,
      isNotSelection(types: pasteboard.types ?? [], data: { pasteboard.data(forType: $0) })
    {
      Log.translate.info("划词：拷来的是文件或者整行，算没选中")
      text = nil
    }
    Paster.restore(backup)
    return text.flatMap { $0.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? nil : $0 }
  }
}
