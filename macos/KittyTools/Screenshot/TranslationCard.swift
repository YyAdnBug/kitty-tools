// 截图翻译盖回截图上之后挂在选区外、工具栏另一侧的一张 HUD 卡片（2026-11-08 拍板 B1–B4、第二轮 E1）。
// 翻完总挂着：全部排得下时只是一条窄栏——「译文 · 哪家翻的」｜语言和服务｜看原文（点一下图上换回原文、再点换回译文）｜
// 在浮窗里看｜拷贝全部译文｜✕；
// 有到字号下限也放不下的段时，标题换成「放不下的 N 段译文」，下面每段一行原文（次要色、一行、末尾省略）+ 译文全文
// （13 pt，能选中），最高到屏幕高度的四成，再多在卡片里滚动。点了图上的一段时（isBlock，2026-12-30）只放这一段，
// 原文也是全文、能选中。只在截图页上，不进出图（出的是当时看到的那张图）。
// 什么时候出、放哪（SelectionView.cardPlacement；按住边距、标题能拖开，双击回去）、什么时候收（选区一变、✕、Esc）、
// 看原文怎么换图都归 SelectionView 管。
// HUD 皮肤同工具栏、HUD 菜单（HUDBar：15 是深色材质 + 描边 + 阴影，26 起是深色玻璃）

import AppKit

final class TranslationCard: HUDBar {
  let leftovers: [ScreenshotOverlay.Leftover]
  /// 全部段的译文（段间空一行；isBlock 时只是那一段）：「拷贝译文」拷它
  let translation: String
  var onCopy: () -> Void = {}
  var onClose: () -> Void = {}
  /// 「在浮窗里看」：这一次改走翻译浮窗（能对比几个服务、收藏、朗读；2026-12-16 拍板 1）
  var onPanel: () -> Void = {}
  /// 「语言和服务」：菜单锚在这颗钮上
  var onOptions: (NSView) -> Void = { _ in }
  /// 「看原文」开关：nil = 图上一段都没画（没有可换的）
  var onToggle: (() -> Void)?
  /// 卡片里的字拿着焦点时按下的键（方向键除外）：交还给截图页（Esc 收卡片、↩ 拷贝截图、工具键照常）
  var onKey: (NSEvent) -> Void = { _ in }
  /// 点进卡片的字之前：截图页先收下输入中的文字标注、尺寸（不然接着打的字会被当成截图的快捷键）
  var onFocus: () -> Void = {}
  private var texts: [CardText] = []
  private var toggle: BarButton?

  /// 宽同选区、夹在这两个数之间
  static let minWidth: CGFloat = 280
  static let maxWidth: CGFloat = 420
  private static let padding: CGFloat = 12
  private static let headerHeight: CGFloat = 24
  private static let sourceFont = NSFont.systemFont(ofSize: 11)
  private static let textFont = NSFont.systemFont(ofSize: 13)

  /// 标题（也是旁白名）：没有放不下的段时就是「译文」
  static func title(count: Int) -> String {
    count > 1
      ? String(localized: "放不下的 \(count) 段译文")
      : count == 1 ? String(localized: "放不下的译文") : String(localized: "译文")
  }

  /// toggles：图上画了译文、可以换回原文看
  init(
    _ leftovers: [ScreenshotOverlay.Leftover], translation: String, toggles: Bool,
    service: String?, isBlock: Bool, width: CGFloat, maxHeight: CGFloat
  ) {
    self.leftovers = leftovers
    self.translation = translation
    super.init(radius: Style.Radius.card, height: 0)
    // 只有窄栏时四边留得少一点
    let pad = leftovers.isEmpty ? 8 : Self.padding
    let inner = width - 2 * pad
    // 正文：每段一行原文 + 译文，排在一个从上往下的文档视图里
    let document = FlippedView()
    var y: CGFloat = 0
    for (index, item) in leftovers.enumerated() {
      if index > 0 { y += 10 }
      let source: NSView
      if isBlock {
        source = addText(
          item.source, font: Self.textFont, color: Style.HUD.secondaryText,
          label: String(
            localized: "translate.card.source", defaultValue: "原文", comment: "译文卡片里原文那一段的旁白名"),
          width: inner, to: document)
      } else {
        let line = NSTextField(labelWithString: Self.oneLine(item.source))
        line.font = Self.sourceFont
        line.textColor = Style.HUD.secondaryText
        line.lineBreakMode = .byTruncatingTail
        line.maximumNumberOfLines = 1
        line.cell?.truncatesLastVisibleLine = true
        line.frame.size = CGSize(width: inner, height: ceil(line.fittingSize.height))
        line.setAccessibilityLabel(String(localized: "原文：\(item.source)"))
        document.addSubview(line)
        source = line
      }
      source.frame.origin.y = y
      let text = addText(
        item.translation, font: Self.textFont, color: Style.HUD.text,
        label: String(localized: "译文"), width: inner, to: document)
      text.frame.origin.y = source.frame.maxY + (isBlock ? 8 : 2)
      y = text.frame.maxY
    }
    document.frame = CGRect(x: 0, y: 0, width: inner, height: ceil(y))
    let bodyHeight =
      leftovers.isEmpty
      ? 0 : min(document.frame.height, max(40, maxHeight - Self.headerHeight - 3 * pad))
    let height = ceil(pad + Self.headerHeight + (leftovers.isEmpty ? 0 : 6 + bodyHeight) + pad)
    frame.size = CGSize(width: width, height: height)
    applyGeometry()

    // 按材质的大小排（26 的 effect 是玻璃的 contentView，要等 Auto Layout 跑过才有尺寸；材质就是卡片内缩 materialInset），
    // 四边离卡片边 pad：15 的材质已内缩 0.5（同 HUDMenu）
    let edge = pad - Self.materialInset
    let area = bounds.insetBy(dx: Self.materialInset, dy: Self.materialInset).size
    let top = area.height - edge
    let title = Self.title(count: isBlock ? 0 : leftovers.count)
    let caption = NSTextField(
      labelWithString: isBlock || leftovers.isEmpty
        ? [title, service].compactMap(\.self).joined(separator: " · ") : title)
    caption.font = .systemFont(ofSize: 11, weight: .semibold)
    caption.textColor = Style.HUD.secondaryText
    caption.lineBreakMode = .byTruncatingTail
    caption.sizeToFit()
    caption.frame.origin = CGPoint(
      x: edge, y: top - Self.headerHeight / 2 - caption.frame.height / 2)
    effect.addSubview(caption)
    let button = CGSize(width: 24, height: 24)
    let close = barButton(
      NSImage(systemSymbolName: "xmark", accessibilityDescription: nil) ?? NSImage(),
      tip: String(localized: "关闭"), action: #selector(closeTapped), size: button)
    let copy = barButton(
      NSImage(systemSymbolName: "doc.on.doc", accessibilityDescription: nil) ?? NSImage(),
      tip: String(localized: "拷贝译文"), action: #selector(copyTapped), size: button)
    let panel = barButton(
      NSImage(systemSymbolName: "macwindow", accessibilityDescription: nil) ?? NSImage(),
      tip: String(localized: "在浮窗里看"), action: #selector(panelTapped), size: button)
    let options = barButton(
      NSImage(systemSymbolName: "globe", accessibilityDescription: nil) ?? NSImage(),
      tip: String(localized: "语言和服务"), action: #selector(optionsTapped), size: button)
    var controls = [close, copy, panel]
    if toggles {
      let original = barButton(
        NSImage(systemSymbolName: "eye", accessibilityDescription: nil) ?? NSImage(),
        tip: String(localized: "看原文"), action: #selector(toggleTapped), size: button)
      original.setAccessibilityValue(String(localized: "图上是译文"))
      toggle = original
      controls.append(original)
    }
    controls.append(options)
    // 右上角从右往左：关闭、拷贝、在浮窗里看、看原文、语言和服务，间隔 2；标题让着它们
    let taken = CGFloat(controls.count) * (button.width + 2)
    caption.frame.size.width = min(caption.frame.width, area.width - 2 * edge - taken - 4)
    let buttonY = top - Self.headerHeight / 2 - button.height / 2
    for (index, control) in controls.enumerated() {
      let x = area.width - edge - CGFloat(index + 1) * button.width - CGFloat(index) * 2
      control.translatesAutoresizingMaskIntoConstraints = true
      control.frame = CGRect(origin: CGPoint(x: x, y: buttonY), size: button)
      control.symbolConfiguration = NSImage.SymbolConfiguration(pointSize: 12, weight: .medium)
      effect.addSubview(control)
    }
    if !leftovers.isEmpty {
      let scroll = NSScrollView(
        frame: CGRect(x: edge, y: edge, width: inner, height: bodyHeight))
      scroll.drawsBackground = false
      scroll.hasVerticalScroller = document.frame.height > bodyHeight
      scroll.autohidesScrollers = true
      scroll.scrollerStyle = .overlay
      scroll.documentView = document
      effect.addSubview(scroll)
    }

    setAccessibilityElement(true)
    setAccessibilityRole(.group)
    setAccessibilityLabel(title)
  }

  private func addText(
    _ string: String, font: NSFont, color: NSColor, label: String, width: CGFloat, to view: NSView
  ) -> CardText {
    let text = CardText.make(string, width: width, font: font, color: color)
    text.setAccessibilityLabel(label)
    text.onKey = { [weak self] in self?.onKey($0) }
    text.onFocus = { [weak self] in self?.onFocus() }
    view.addSubview(text)
    texts.append(text)
    return text
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  // 边距、标题上的按下顺着响应链交给遮罩：按住拖是挪开卡片、双击回去（SelectionView.mouseDown，同工具栏的空白处）
  override func rightMouseDown(with event: NSEvent) {}

  /// 标题、原文那行（只读的标签）不接按下：按在上面同按在边距上，能拖卡片
  override func hitTest(_ point: NSPoint) -> NSView? {
    let hit = super.hitTest(point)
    guard let label = hit as? NSTextField, !label.isEditable, !label.isSelectable else {
      return hit
    }
    return self
  }

  /// 焦点在不在卡片的字上（截图页据此把 ⌘C ⌘A、方向键交给它，收卡片时把焦点要回去）
  func owns(_ responder: NSResponder?) -> Bool {
    texts.contains { $0 === responder }
  }

  /// 这一点（view 的坐标）在不在看得见的字上：截图页在这里给文字光标
  func hasText(at point: CGPoint, in view: NSView) -> Bool {
    texts.contains { $0.visibleRect.contains($0.convert(point, from: view)) }
  }

  /// 看原文开关的样子跟着图走：看着原文时眼睛是实心的强调色，提示和旁白换成「看译文」
  func showOriginal(_ on: Bool) {
    guard let toggle else { return }
    toggle.image = NSImage(systemSymbolName: on ? "eye.fill" : "eye", accessibilityDescription: nil)
    toggle.contentTintColor = on ? Style.Shot.accent : Style.HUD.text
    toggle.toolTip = on ? String(localized: "看译文") : String(localized: "看原文")
    toggle.setAccessibilityLabel(toggle.toolTip)
    toggle.setAccessibilityValue(on ? String(localized: "图上是原文") : String(localized: "图上是译文"))
  }

  @objc private func copyTapped() { onCopy() }
  @objc private func closeTapped() { onClose() }
  @objc private func panelTapped() { onPanel() }
  @objc private func optionsTapped(_ sender: NSButton) { onOptions(sender) }
  @objc private func toggleTapped() { onToggle?() }

  /// 原文那行：换行、连续空白并成一个空格（一行显示）
  private static func oneLine(_ text: String) -> String {
    text.split(whereSeparator: \.isWhitespace).joined(separator: " ")
  }
}

/// 卡片里的一段字（译文；点开一段时原文也是）：能选中、不能改；方向键自己挪选中的字，别的键交还给截图页（Esc、↩、工具键）；
/// 只写纯文本（拷出去不带 HUD 的白字和字体）；右键不出菜单（系统菜单的层级比遮罩低，会被压在下面）
private final class CardText: NSTextView {
  var onKey: (NSEvent) -> Void = { _ in }
  var onFocus: () -> Void = {}

  /// 宽度定死、高度按排出来的字：TextKit 1（量高度用布局管理器；TextKit 2 的文本视图一碰 layoutManager 就退回 1 还打日志）
  static func make(_ string: String, width: CGFloat, font: NSFont, color: NSColor) -> CardText {
    let text = CardText(usingTextLayoutManager: false)
    text.isEditable = false
    text.isSelectable = true
    text.isRichText = false
    text.drawsBackground = false
    text.textContainerInset = .zero
    text.isVerticallyResizable = false
    text.isHorizontallyResizable = false
    text.textContainer?.lineFragmentPadding = 0
    text.textContainer?.widthTracksTextView = false
    text.textContainer?.size = CGSize(width: width, height: .greatestFiniteMagnitude)
    text.textStorage?.setAttributedString(
      NSAttributedString(
        string: string, attributes: [.font: font, .foregroundColor: color]))
    var height = ceil(font.ascender - font.descender)
    if let layout = text.layoutManager, let container = text.textContainer {
      layout.ensureLayout(for: container)
      height = max(height, ceil(layout.usedRect(for: container).height))
    }
    text.frame = CGRect(x: 0, y: 0, width: width, height: height)
    return text
  }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  override func keyDown(with event: NSEvent) {
    if Self.movesSelection(event) { super.keyDown(with: event) } else { onKey(event) }
  }

  override func mouseDown(with event: NSEvent) {
    // 先让截图页收下输入中的标注、尺寸（收尺寸时它会把焦点要回遮罩），再把焦点拿回来
    onFocus()
    window?.makeFirstResponder(self)
    super.mouseDown(with: event)
  }

  /// 方向键、Home / End、翻页（带不带修饰键）：在字里挪选中范围，不交给截图页（那边会挪选区、卡片跟着收掉）
  static func movesSelection(_ event: NSEvent) -> Bool {
    switch event.specialKey {
    case .leftArrow?, .rightArrow?, .upArrow?, .downArrow?, .home?, .end?, .pageUp?, .pageDown?:
      true
    default: false
    }
  }
  override func menu(for event: NSEvent) -> NSMenu? { nil }
  override func rightMouseDown(with event: NSEvent) {}
}

/// 从上往下排的文档视图（滚动视图默认从下往上）
private final class FlippedView: NSView {
  override var isFlipped: Bool { true }
}
