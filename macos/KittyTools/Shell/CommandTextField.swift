// 单行输入框（包一层 NSTextField）：方向键 / 回车 / Tab / ⇧Tab / ← → / ⌫ / Esc 走 doCommandBy（全部转给 onCommand，
// 返回 false 就交还字段编辑器照常处理）。输入法组字期间这些键由输入法消费、不会回调过来，所以不需要吞键 hack。
// 挂进窗口时把自己设为 initialFirstResponder，浮层显示时自动聚焦；拿到焦点时插入点和选中底色设成品牌粉
// （给了 textColor 的——便签纸上的标题框——插入点用那个颜色）。
// onFocusChange：焦点进出时回调（外面的输入框底据此画 Whisker 焦点环）。
// romanOnly：聚焦时只允许英文类输入法（系统自动切过去，离开后恢复）。
// maxLength：字数上限，超出的那次输入整段退回（提示音，不截断；输入法组字中不打断，确认后再判断）。
// onComposingChange：输入法开始 / 结束组字时回调——组着的字确认前不进 text（controlTextDidChange 要确认了才来）。
// placeholder 是系统画的，组字时自己会藏；外面另画占位的（便签标题、启动台搜索）要据此藏起来（issue #16）。
// focusRequest：面板里主输入框之外的第二个框（快速记一条的标题）——不登记成 initialFirstResponder（面板呼出时焦点不进它），
// 这个数每变一次拿一次焦点（同 SourceTextView.focusRequest，mac-overlay-panel §3）。
// onSpace：往空着的框里打了一个空格（剪贴板面板拿它开关放大预览）。字进了框才判断（同 maxLength），输入法总是先拿到空格：
// 组字时选字的空格、不在框里显示拼音的输入法都吞不到；接了就把框退回空的。

import AppKit
import SwiftUI

struct CommandTextField: NSViewRepresentable {
  @Binding var text: String
  var placeholder: String
  /// 面板里的对话框输入框：出现时抢焦点，消失时把焦点还给它之前的输入框（还在窗口里的话；否则是面板的主输入框）
  var isDialogField = false
  var fontSize: CGFloat = Style.FontSize.body
  var weight: NSFont.Weight = .regular
  /// 字的颜色；nil = 系统的文字色（便签的标题框给纸上的墨色）
  var textColor: NSColor?
  /// 插入点的颜色；nil = 跟着 textColor（再没有就是强调色）。启动台的搜索框没打字时给 .clear（占位居中，插入点藏起来）
  var caretColor: NSColor?
  /// 只用英文类输入法（启动器的「呼出时切英文输入法」）
  var romanOnly = false
  /// 字数上限（收藏夹名 24 字）；nil = 不限
  var maxLength: Int?
  /// 给了它：出现时不抢焦点、也不登记成面板呼出时聚焦的那个框，这个数变一次才拿一次焦点（建出来时带着的那个数不算）
  var focusRequest: Int?
  /// 返回 true 表示已处理（moveUp: / moveDown: / insertNewline: / cancelOperation: …）。
  /// 没处理的 cancelOperation: 交给窗口（浮层据此关闭）
  var onCommand: (Selector) -> Bool = { _ in false }
  /// 空着的框里打了一个空格（isLoneSpace）：返回 true = 外面接了这一下，框里退回空的；false 照常留下这个空格
  var onSpace: (() -> Bool)?
  /// 焦点进出（画焦点环用）
  var onFocusChange: ((Bool) -> Void)?
  /// 输入法开始 / 结束组字（外面画的占位：text 空着、又没在组字才显示）
  var onComposingChange: ((Bool) -> Void)?

  func makeNSView(context: Context) -> FocusField {
    context.coordinator.focusRequest = focusRequest ?? 0
    let field = FocusField()
    field.isDialogField = isDialogField
    field.claimsInitialFocus = focusRequest == nil
    field.placeholderString = placeholder
    field.isBordered = false
    field.drawsBackground = false
    field.focusRingType = .none
    field.font = .systemFont(ofSize: fontSize, weight: weight)
    field.cell?.usesSingleLineMode = true
    field.cell?.lineBreakMode = .byTruncatingTail
    field.delegate = context.coordinator
    field.onFocusChange = onFocusChange
    field.onComposingChange = onComposingChange
    return field
  }

  func updateNSView(_ field: FocusField, context: Context) {
    context.coordinator.parent = self
    field.onFocusChange = onFocusChange
    field.onComposingChange = onComposingChange
    if let request = focusRequest, request != context.coordinator.focusRequest {
      context.coordinator.focusRequest = request
      field.window?.makeFirstResponder(field)
    }
    // 纸上的输入框（给了墨色）：插入点用墨色——强调色选黄时在柠檬色的纸上看不见。别的调用方不给，照旧是强调色
    field.caretColor = caretColor ?? textColor
    // 读了 Style.brand：设置里换了强调色时这里会重跑，正在编辑的插入点和选中底色跟着换
    field.applyBrandColors(NSColor(Style.brand))
    if field.placeholderString != placeholder { field.placeholderString = placeholder }
    if let textColor, field.textColor != textColor { field.textColor = textColor }
    if field.romanOnly != romanOnly {
      field.romanOnly = romanOnly
      field.applyInputSources()
    }
    // 组字时 stringValue 带着拼音（组着的字确认前不进 text），和 text 不一样是正常的：这时只认外面真改了的（和上次给进来的
    // 不一样）。组字中写 stringValue 会先把拼音当字母确认掉——组字一开始外面藏占位的那次重画就把 zhe 打成「z和」（issue #30）
    let changed = text != context.coordinator.text
    context.coordinator.text = text
    let composing = (field.currentEditor() as? NSTextView)?.hasMarkedText() == true
    guard !composing || changed, field.stringValue != text else { return }
    field.stringValue = text
    // 程序改的文字（Tab 补全、清空）：光标放到末尾，接着打字
    if let editor = field.currentEditor() {
      editor.selectedRange = NSRange(location: (text as NSString).length, length: 0)
    }
  }

  /// 原来空着的框里现在的字是不是「打了一个空格」（纯函数，单测）：只有一个半角或全角空格（中文、日文输入法没在组字时
  /// 按空格上屏的是后者）、不在组字；当前事件是按键时不能带 ⌘⌃⌥⇧（⌘V 粘进来的、⇧空格都照常进框）。
  /// modifiers 是 nil（当前事件不是按键：输入法晚一拍上屏）也算
  nonisolated static func isLoneSpace(
    _ text: String, composing: Bool, modifiers: NSEvent.ModifierFlags?
  ) -> Bool {
    guard !composing, text == " " || text == "\u{3000}" else { return false }
    return modifiers.map { $0.isDisjoint(with: [.command, .control, .option, .shift]) } ?? true
  }

  func makeCoordinator() -> Coordinator { Coordinator(parent: self) }

  final class Coordinator: NSObject, NSTextFieldDelegate {
    var parent: CommandTextField
    /// 上次处理过的 focusRequest（建出来时带着的那个数，没给就是 0）
    var focusRequest = 0
    /// 上次 updateNSView 给进来的 text：组字中只有它变了（外面真改了）才换框里的字
    var text = ""
    init(parent: CommandTextField) { self.parent = parent }

    func controlTextDidChange(_ notification: Notification) {
      guard let field = notification.object as? NSTextField else { return }
      textChanged(in: field)
    }

    /// 框里的字变了。event：改字时正在派发的那一下（默认 NSApp.currentEvent）；单测传进来，不读别的测试留下的全局状态——
    /// currentEvent 是最后一个从事件队列取出来的事件、取完一直留着（实测），留下的是带 ⌘ 的按键时空格就不算了
    func textChanged(in field: NSTextField, event: NSEvent? = NSApp.currentEvent) {
      if let onSpace = parent.onSpace, parent.text.isEmpty,
        CommandTextField.isLoneSpace(
          field.stringValue,
          composing: (field.currentEditor() as? NSTextView)?.hasMarkedText() == true,
          modifiers: event.flatMap { $0.type == .keyDown ? $0.modifierFlags : nil }),
        onSpace()
      {
        field.stringValue = ""
        return
      }
      if let maxLength = parent.maxLength, field.stringValue.count > maxLength {
        // 输入法还在组字：先不动（改字会打断组字）；确认后仍超出就整段退回
        guard (field.currentEditor() as? NSTextView)?.hasMarkedText() != true else { return }
        field.stringValue = parent.text
        NSSound.beep()
        return
      }
      parent.text = field.stringValue
    }

    func control(_ control: NSControl, textView: NSTextView, doCommandBy selector: Selector) -> Bool
    {
      if parent.onCommand(selector) { return true }
      if selector == #selector(NSResponder.cancelOperation(_:)) {
        control.window?.cancelOperation(nil)
        return true
      }
      return false
    }
  }

  final class FocusField: NSTextField {
    var isDialogField = false
    /// 不是对话框的输入框：挂进窗口时把自己登记成面板呼出时聚焦的那个（给了 focusRequest 的第二个框不登记）
    var claimsInitialFocus = true
    var romanOnly = false
    var onFocusChange: ((Bool) -> Void)?
    var onComposingChange: ((Bool) -> Void)?
    private var composing = false
    /// 插入点的颜色；nil = 强调色
    var caretColor: NSColor?
    /// 对话框输入框抢焦点前拿着焦点的输入框：消失时还给它（管理收藏夹里行内改名完回到下面的新建框）
    private weak var previousField: NSView?

    override func becomeFirstResponder() -> Bool {
      guard super.becomeFirstResponder() else { return false }
      applyInputSources()
      applyBrandColors()
      reportFocus()
      // 组字改的是窗口共用的字段编辑器、不经过这里：听它的选区变化（组着的字每变一次都会动选区）
      if onComposingChange != nil, let editor = currentEditor() {
        // 编辑中再拿一次焦点也会走到这里：先摘掉旧的，不叠着听
        NotificationCenter.default.removeObserver(
          self, name: NSTextView.didChangeSelectionNotification, object: nil)
        NotificationCenter.default.addObserver(
          self, selector: #selector(editorSelectionChanged),
          name: NSTextView.didChangeSelectionNotification, object: editor)
      }
      return true
    }

    /// 字段编辑器交出焦点（焦点去了别处）
    override func textDidEndEditing(_ notification: Notification) {
      super.textDidEndEditing(notification)
      reportFocus()
      NotificationCenter.default.removeObserver(
        self, name: NSTextView.didChangeSelectionNotification, object: nil)
      reportComposing()
    }

    /// 当场看一眼（开始组字），再晚一拍看一眼：撤掉组字时选区变的那一刻还算在组字，setMarkedText 返回了才不算
    @objc private func editorSelectionChanged() {
      reportComposing()
      NSObject.cancelPreviousPerformRequests(
        withTarget: self, selector: #selector(reportComposing), object: nil)
      perform(#selector(reportComposing), with: nil, afterDelay: 0)
    }

    @objc private func reportComposing() {
      let now = (currentEditor() as? NSTextView)?.hasMarkedText() ?? false
      guard now != composing else { return }
      composing = now
      onComposingChange?(now)
    }

    /// 晚一拍（下一轮 run loop）、按那时的第一响应者报：焦点常在 SwiftUI 插入 / 移除视图的更新中途变，当场改状态
    /// 会出警告；字段编辑器接手时 NSTextField 自己会先 resign，所以只认字段编辑器
    private func reportFocus() {
      if onFocusChange != nil { perform(#selector(reportFocusNow), with: nil, afterDelay: 0) }
    }

    @objc private func reportFocusNow() {
      let editor = currentEditor()
      onFocusChange?(editor != nil && window?.firstResponder === editor)
    }

    /// 插入点和选中文字底色用强调色（mac-overlay-panel §3）。字段编辑器是窗口共用的，别处可能改过，
    /// 所以每次拿到焦点都设一遍，不露系统蓝
    func applyBrandColors(_ brand: NSColor = NSColor(Style.brand)) {
      guard let editor = currentEditor() as? NSTextView else { return }
      editor.insertionPointColor = caretColor ?? brand
      editor.selectedTextAttributes = [.backgroundColor: brand.withAlphaComponent(0.28)]
    }

    /// 输入法限制挂在正在编辑的字段编辑器上（它是这个窗口共用的，所以关掉时要显式还原成不限制）
    func applyInputSources() {
      currentEditor()?.inputContext?.allowedInputSourceLocales =
        romanOnly ? [NSAllRomanInputSourcesLocaleIdentifier] : nil
    }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      if isDialogField {
        // 对话框里第二个起的框（给了 focusRequest：新建片段的关键词框）出现时不抢，等 focusRequest 变了再拿
        guard claimsInitialFocus else { return }
        // 正在编辑的是字段编辑器，它的代理才是那个输入框
        let current = window?.firstResponder
        previousField = ((current as? NSTextView)?.delegate as? NSView) ?? (current as? NSView)
        window?.makeFirstResponder(self)
      } else if claimsInitialFocus {
        window?.initialFirstResponder = self
      }
    }

    /// 消失时还焦点，但焦点已经在别的输入框里（刚打开的新框、已经还给主输入框）就不抢回来
    override func viewWillMove(toWindow newWindow: NSWindow?) {
      if isDialogField, newWindow == nil, let window,
        !(window.firstResponder is NSText) || window.firstResponder === currentEditor()
      {
        let previous = previousField.flatMap { $0.window === window && $0 !== self ? $0 : nil }
        window.makeFirstResponder(previous ?? window.initialFirstResponder)
      }
      super.viewWillMove(toWindow: newWindow)
    }
  }
}
