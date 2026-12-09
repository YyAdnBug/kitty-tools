// 划词取词：先用辅助功能（AX）直接读前台 App 的选中文本；读不到再「备份剪贴板 → 清空 → 发 ⌘C →
// 等剪贴板变化（最多约 500ms）→ 读文本 → 还原剪贴板」。和 C API 打交道的代码只在这里。
// AX 明确说「焦点在输入框里、选中的是空的」时就是没选中，不发 ⌘C 白等（issue #81：剪贴板一直不变时要等 0.5–0.7 s）。
// 调用方保证：取词完成前不显示翻译浮窗（先显示会取消原 App 的选区，⌘C 拿到空内容）。

import AppKit
import ApplicationServices
import Carbon.HIToolbox

enum SelectionReader {
  /// AX 读选区的结果
  enum Outcome: Equatable {
    /// 读到了选中的字
    case text(String)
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

  /// 纯函数配单测：role 是焦点元素的 AXRole，selected 是 AXSelectedText 读成功时的值（读失败 nil）
  nonisolated static func outcome(role: String?, selected: String?) -> Outcome {
    guard let selected else { return .unknown }
    if !selected.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { return .text(selected) }
    return role.map(trustedEmptyRoles.contains) == true ? .empty : .unknown
  }

  static func read(pausing watcher: ClipboardWatcher) async -> String? {
    switch await accessibilitySelection() {
    case .text(let text): text
    case .empty: nil
    case .unknown: await copySelection(pausing: watcher)
    }
  }

  /// AX 直接读：不碰剪贴板。Chromium / Electron 系的 App 常常读不到，才需要 ⌘C 兜底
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
    if !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty { return .text(text) }
    var role: CFTypeRef?
    _ = AXUIElementCopyAttributeValue(element, kAXRoleAttribute as CFString, &role)
    return outcome(role: role as? String, selected: text)
  }

  /// ⌘C 兜底。期间暂停剪贴板采集（这次复制和还原都不是用户的复制）；原剪贴板内容按 item 逐项还原。
  /// ponytail: 只能还原当时已提供的数据，「延迟提供」的类型（promised data）还原不全
  private static func copySelection(pausing watcher: ClipboardWatcher) async -> String? {
    guard Permissions.isAccessibilityTrusted else { return nil }
    let pasteboard = NSPasteboard.general
    watcher.pause()
    defer { watcher.resume() }
    let backup = Paster.snapshot()
    pasteboard.clearContents()
    let cleared = pasteboard.changeCount
    let source = CGEventSource(stateID: .combinedSessionState)
    OwnKeys.sent()
    for keyDown in [true, false] {
      let event = CGEvent(
        keyboardEventSource: source, virtualKey: CGKeyCode(kVK_ANSI_C), keyDown: keyDown)
      event?.flags = .maskCommand  // 热键里还按着的 ⌥ / ⇧ 不能混进来
      event?.post(tap: .cgSessionEventTap)
    }
    for _ in 0..<40 where pasteboard.changeCount == cleared {
      try? await Task.sleep(for: .milliseconds(12))
    }
    let text = pasteboard.changeCount == cleared ? nil : pasteboard.string(forType: .string)
    Paster.restore(backup)
    return text.flatMap { $0.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? nil : $0 }
  }
}
