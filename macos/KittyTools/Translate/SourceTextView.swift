// 多行输入框（包一层 NSTextView）：翻译原文、剪贴板的编辑正文 / 新建片段用它（备注是单行的 CommandTextField）。回车走 doCommandBy，
// 输入法组字期间由输入法消费、不会误提交。主输入框挂进窗口时设为 initialFirstResponder；
// 对话框里的输入框出现时抢焦点（给了 focusRequest 的不抢，等它变了才拿：新建片段先填名称、Tab 过来）、
// 消失时把焦点还给主输入框（焦点已在别的输入框里就不抢）。插入点和选中文字底色是
// 品牌粉（mac-overlay-panel §3）；onFocusChange：焦点进出时回调（外面的输入框底据此画 Whisker 焦点环）。
// onComposingChange：输入法开始 / 结束组字时回调——组着的字确认前不进 text（textDidChange 要确认了才来），外面自己画的
// 占位要据此藏起来，不然和拼音叠在一起（issue #16）。onUserEdit：用户在框里按下鼠标、或者改了字（程序写进去的不算）——
// 翻译原文框据此才亮焦点环（美化 V7）。
// fit(…) + showsScroller：翻译原文框跟着字数长（一行起步、最多四行，界面做减法 A5），多高、要不要滚动条由外面按同样的字号和
// 宽度量好给它。
// 外面的输入框底不给它左右内边距、改由 horizontalInset 缩进文字：滚动区铺满框宽，滚动条贴框的右边（同翻译结果卡）。
// 便签的快速记一条（Notes/NoteCaptureView）也用它（提交模式；记成新便签时 Tab 去标题框，onTab）。便签的正文不用它：
// 全部便签窗口和屏幕边缘那叠的正文是便签专用的编辑器（Notes/NoteTextView.swift，2026-10-13 第 5 批起）。

import AppKit
import Carbon.HIToolbox
import SwiftUI

struct SourceTextView: NSViewRepresentable {
  @Binding var text: String
  /// true：Enter 提交、Shift+Enter / ⌘Enter 换行；false：Enter 换行（编辑正文）
  var submitsOnEnter = true
  var fontSize: CGFloat = Style.FontSize.body
  /// 文字离滚动区左右边的距离（NSTextView 的 textContainerInset.width，另有 lineFragmentPadding 5）：
  /// 外面框的左右内边距挪到这里，滚动条才贴框边
  var horizontalInset: CGFloat = 2
  /// 框高由外面跟着字数给的（fit）：放得下就给 false。「总是显示滚动条」时它占宽度、折行和量的不一样；也不能交给系统的自动
  /// 隐藏——字从很多删到「没有滚动条正好放下、有就多折一行」时，那条留着不走，最后一行就看不见了
  var showsScroller = true
  var isDialogField = false
  /// 对话框里第二个输入框：出现时不抢焦点，这个数变大一次就拿一次焦点（nil = 照常出现就抢）。
  /// 建出来时带着的那个数不算一次（只认之后的变化）
  var focusRequest: Int?
  var onCancel: (() -> Void)?
  var onSubmit: () -> Void = {}
  /// 焦点进出（画焦点环用）
  var onFocusChange: ((Bool) -> Void)?
  /// Tab / ⇧Tab：给了就交给它（快速记一条：去标题框），不给照常是输入一个制表符。
  /// 放在最后：排在 onSubmit 前面的话，别处写在末尾的那个提交闭包会被编译器配给它
  var onTab: (() -> Void)?
  /// 输入法开始 / 结束组字（外面画的占位：text 空着、又没在组字才显示）。同样放在最后
  var onComposingChange: ((Bool) -> Void)?
  /// 用户在框里按下鼠标（滚动区把文本视图撑满整个框，点在字下面的空白处也落在它上面）、或者改了字（textDidChange：打字、粘贴、删字、撤销；updateNSView 写 string 不报）。
  /// 翻译原文框「点进去改字才亮焦点环」用（美化 V7）。同样放在最后
  var onUserEdit: (() -> Void)?
  /// 组字中框里现在的整段字（含还没确认的拼音，text 里没有）：量高度用。同样放在最后
  var onDraft: ((String) -> Void)?

  /// 文本容器上下各留多少；左右除了 horizontalInset 还有 NSTextView 自己的 lineFragmentPadding
  private static let verticalInset: CGFloat = 6
  private static let linePadding: CGFloat = 5

  /// 放下这段字要多高、是不是超了：一行起步，最多 maxLines 行（再多在框里滚）。width 是滚动区的宽。
  /// 一行按中文字的行高算（系统字体 15 是 18，苹方是 21）：空框的占位、第一个字打中文还是英文，都不跳
  static func fit(
    _ text: String, fontSize: CGFloat, width: CGFloat, horizontalInset: CGFloat, maxLines: Int
  ) -> (height: CGFloat, overflows: Bool) {
    let room = CGSize(
      width: max(width - 2 * (horizontalInset + linePadding), 1), height: .greatestFiniteMagnitude)
    func measured(_ text: String) -> CGFloat {
      (text as NSString).boundingRect(
        with: room, options: [.usesLineFragmentOrigin, .usesFontLeading],
        attributes: [.font: NSFont.systemFont(ofSize: fontSize)]
      ).height.rounded(.up)
    }
    // 只量开头这些：再宽的浮窗四行也放不下 2000 个字。末尾的换行后面补一个空格，不然那一空行不算
    let start = String(text.prefix(2000))
    let line = measured("字")
    let content = measured(start.hasSuffix("\n") ? start + " " : start)
    let limit = line * CGFloat(maxLines)
    return (min(max(content, line), limit) + 2 * verticalInset, content > limit)
  }

  func makeNSView(context: Context) -> FocusScrollView {
    let textView = FocusTextView(frame: .zero)
    textView.onFocusChange = onFocusChange
    textView.onComposingChange = onComposingChange
    textView.onUserEdit = onUserEdit
    textView.onDraft = onDraft
    textView.isRichText = false
    textView.allowsUndo = true
    textView.font = .systemFont(ofSize: fontSize)
    textView.drawsBackground = false
    textView.textContainerInset = NSSize(width: horizontalInset, height: Self.verticalInset)
    textView.isAutomaticQuoteSubstitutionEnabled = false
    textView.isAutomaticDashSubstitutionEnabled = false
    textView.isVerticallyResizable = true
    textView.autoresizingMask = [.width]
    textView.textContainer?.widthTracksTextView = true
    textView.delegate = context.coordinator
    context.coordinator.focusRequest = focusRequest ?? 0
    let scroll = FocusScrollView()
    scroll.isDialogField = isDialogField
    scroll.grabsFocusOnAppear = focusRequest == nil
    scroll.drawsBackground = false
    scroll.hasVerticalScroller = showsScroller
    scroll.documentView = textView
    return scroll
  }

  func updateNSView(_ scroll: FocusScrollView, context: Context) {
    context.coordinator.parent = self
    guard let textView = scroll.documentView as? FocusTextView else { return }
    textView.onFocusChange = onFocusChange
    textView.onComposingChange = onComposingChange
    textView.onUserEdit = onUserEdit
    textView.onDraft = onDraft
    if scroll.hasVerticalScroller != showsScroller { scroll.hasVerticalScroller = showsScroller }
    if let request = focusRequest, request != context.coordinator.focusRequest {
      context.coordinator.focusRequest = request
      textView.window?.makeFirstResponder(textView)
    }
    // 组字时框里多着拼音（组着的字确认前不进 text），和 text 不一样是正常的：这时只认外面真改了的（和上次给进来的不一样）。
    // 不然组字一开始外面藏占位的那次重画就把拼音冲掉，打 zhe 只剩 he（issue #30，同 NoteTextView.setText 认 reported）
    let coordinator = context.coordinator
    if textView.string != text, !textView.hasMarkedText() || text != coordinator.text {
      textView.replaceAll(with: text)
    }
    coordinator.text = text
    if textView.font?.pointSize != fontSize { textView.font = .systemFont(ofSize: fontSize) }
    // 不露系统蓝：插入点强调色，选中文字底色强调色 0.28（普通 NSTextView 不是共用的字段编辑器；在这里设，
    // 设置里换了强调色也跟着变）
    textView.insertionPointColor = NSColor(Style.brand)
    textView.selectedTextAttributes = [
      .backgroundColor: NSColor(Style.brand).withAlphaComponent(0.28)
    ]
  }

  func makeCoordinator() -> Coordinator { Coordinator(parent: self) }

  final class Coordinator: NSObject, NSTextViewDelegate {
    var parent: SourceTextView
    /// 上次处理过的 focusRequest（建出来时带着的那个数，没给就是 0）
    var focusRequest = 0
    /// 上次 updateNSView 给进来的 text：组字中只有它变了（外面真改了）才换框里的字
    var text = ""
    init(parent: SourceTextView) { self.parent = parent }

    func textDidChange(_ notification: Notification) {
      guard let textView = notification.object as? NSTextView else { return }
      parent.text = textView.string
      parent.onUserEdit?()
    }

    func textView(_ textView: NSTextView, doCommandBy selector: Selector) -> Bool {
      switch selector {
      case #selector(NSResponder.insertNewline(_:)):
        let flags = NSApp.currentEvent?.modifierFlags ?? []
        guard parent.submitsOnEnter, !flags.contains(.shift), !flags.contains(.command) else {
          return false
        }
        parent.onSubmit()
        return true
      // ⌘↩ 系统发的是 noop:（不是 insertNewline:）：提交模式下当换行用
      case Selector(("noop:")):
        guard parent.submitsOnEnter, let event = NSApp.currentEvent,
          [kVK_Return, kVK_ANSI_KeypadEnter].contains(Int(event.keyCode)),
          event.modifierFlags.contains(.command)
        else { return false }
        textView.insertNewlineIgnoringFieldEditor(nil)
        return true
      case #selector(NSResponder.insertTab(_:)), #selector(NSResponder.insertBacktab(_:)):
        guard let onTab = parent.onTab else { return false }
        onTab()
        return true
      case #selector(NSResponder.cancelOperation(_:)):
        if let onCancel = parent.onCancel {
          onCancel()
        } else {
          textView.window?.cancelOperation(nil)
        }
        return true
      default:
        return false
      }
    }
  }

  final class FocusTextView: NSTextView {
    var onFocusChange: ((Bool) -> Void)?
    var onComposingChange: ((Bool) -> Void)?
    var onUserEdit: (() -> Void)?
    var onDraft: ((String) -> Void)?
    private var composing = false

    override func mouseDown(with event: NSEvent) {
      onUserEdit?()
      super.mouseDown(with: event)
    }

    // 组字开始 / 组着的字变了、确认（insertText）、撤掉（setMarkedText 给空的，返回后才不算组字）、焦点走了替它确认
    // （unmarkText）：每次之后看一眼，变了才报
    override func setMarkedText(_ string: Any, selectedRange: NSRange, replacementRange: NSRange) {
      super.setMarkedText(string, selectedRange: selectedRange, replacementRange: replacementRange)
      onDraft?(self.string)
      reportComposing()
    }

    override func insertText(_ string: Any, replacementRange: NSRange) {
      super.insertText(string, replacementRange: replacementRange)
      reportComposing()
    }

    override func unmarkText() {
      super.unmarkText()
      reportComposing()
    }

    private func reportComposing() {
      guard hasMarkedText() != composing else { return }
      composing.toggle()
      onComposingChange?(composing)
    }

    /// 外面换掉整段字（清空、从历史填回）。组着的字因此当场作废，但这时在 SwiftUI 更新中途，当场报的话外面改的状态会被
    /// 扔掉、一直当还在组字（占位不回来、原文框按旧的字量高度）：晚一拍再报，同 reportFocus
    func replaceAll(with text: String) {
      let (report, was) = (onComposingChange, composing)
      onComposingChange = nil
      string = text
      reportComposing()
      onComposingChange = report
      if composing != was { perform(#selector(reportComposingNow), with: nil, afterDelay: 0) }
    }

    @objc private func reportComposingNow() { onComposingChange?(composing) }

    /// 鼠标底下不是这个输入框（被浮在上面的菜单、卡片盖住了）：别把光标设成 I 形。文本视图不知道自己被盖住，
    /// 鼠标在它的范围里一动它就设 I 形——盖在便签正文上的「⋯」菜单上因此是输入框的光标（2026-10-13 用户报）
    override func mouseMoved(with event: NSEvent) {
      if isCovered(at: event.locationInWindow) {
        NSCursor.arrow.set()
      } else {
        super.mouseMoved(with: event)
      }
    }

    override func cursorUpdate(with event: NSEvent) {
      if isCovered(at: event.locationInWindow) {
        NSCursor.arrow.set()
      } else {
        super.cursorUpdate(with: event)
      }
    }

    /// 窗口里这一点上最上面的视图是不是别人的（SwiftUI 画在它上面的内容点到的是宿主视图，不是它）
    private func isCovered(at point: NSPoint) -> Bool {
      guard let content = window?.contentView else { return false }
      let local = content.superview?.convert(point, from: nil) ?? point
      guard let hit = content.hitTest(local) else { return false }
      return hit !== self && !hit.isDescendant(of: self)
    }

    override func becomeFirstResponder() -> Bool {
      defer { reportFocus() }
      return super.becomeFirstResponder()
    }

    override func resignFirstResponder() -> Bool {
      defer { reportFocus() }
      return super.resignFirstResponder()
    }

    /// 晚一拍（下一轮 run loop）、按那时的第一响应者报（焦点常在 SwiftUI 更新中途变，当场改状态会出警告）
    private func reportFocus() {
      if onFocusChange != nil { perform(#selector(reportFocusNow), with: nil, afterDelay: 0) }
    }

    @objc private func reportFocusNow() {
      onFocusChange?(window?.firstResponder === self)
    }
  }

  final class FocusScrollView: NSScrollView {
    var isDialogField = false
    var grabsFocusOnAppear = true

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      if isDialogField {
        if grabsFocusOnAppear { window?.makeFirstResponder(documentView) }
      } else {
        window?.initialFirstResponder = documentView
      }
    }

    /// 消失时还焦点，但焦点已经在别的输入框里（新弹出的对话框、已经还给主输入框）就不抢回来
    override func viewWillMove(toWindow newWindow: NSWindow?) {
      if isDialogField, newWindow == nil, let window,
        !(window.firstResponder is NSText) || window.firstResponder === documentView
      {
        window.makeFirstResponder(window.initialFirstResponder)
      }
      super.viewWillMove(toWindow: newWindow)
    }
  }
}
