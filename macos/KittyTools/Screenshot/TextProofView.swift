// 识字核对窗口的界面：左边原图（双指捏合放大，光标所在的那一行标出来，点图上一行跳到对着的字），右边能改的字；顶上换排版，
// 底下一行是字数和拷贝、翻译。Whisker：系统皮肤的窗口（同截图历史窗口），强调色只在标出来的那一行和「拷贝」上。

import SwiftUI

struct TextProofView: View {
  let model: TextProofModel
  let translate: ((String) -> Void)?
  let copied: () -> Void

  var body: some View {
    VStack(spacing: 0) {
      HSplitView {
        ProofImage(image: model.image, highlighted: model.highlighted, onPick: model.pick)
          .frame(minWidth: 260, maxWidth: .infinity, maxHeight: .infinity)
        ProofText(model: model, text: model.text, layout: model.layout, jump: model.jump)
          .frame(minWidth: 260, maxWidth: .infinity, maxHeight: .infinity)
      }
      Divider()
      HStack(spacing: 10) {
        status
          .font(.system(size: 11))
          .foregroundStyle(.secondary)
          .lineLimit(1)
        Spacer(minLength: 8)
        if model.layout == .table {
          Button("拷贝成 Markdown") {
            model.copyMarkdown()
            copied()
          }
        }
        if let translate {
          Button("翻译") { translate(model.text) }
        }
        Button("拷贝全部") {
          model.copy()
          copied()
        }
        .buttonStyle(.borderedProminent)
        .keyboardShortcut(.return, modifiers: .command)
        .help("⌘↩")
      }
      .disabled(model.text.isEmpty)
      .padding(.horizontal, 16)
      .frame(height: 44)
    }
    .toolbar {
      ToolbarItem(placement: .principal) {
        Picker(
          "排版",
          selection: Binding(
            get: { model.layout }, set: { next in Task { await model.choose(next) } })
        ) {
          ForEach(TextProofModel.Layout.allCases) { Text(plain: $0.title).tag($0) }
        }
        .accentSegmented()
        .frame(minWidth: 280)
        .fixedSize(horizontal: true, vertical: false)
        .disabled(model.isReadingTable)
      }
    }
    .appAccent()
  }

  @ViewBuilder private var status: some View {
    if model.isReadingTable {
      HStack(spacing: 6) {
        ProgressView().controlSize(.mini)
        Text("正在认表格…")
      }
    } else if model.hasNoTable {
      Text("这张图里没认出表格")
    } else {
      Text("\(model.text.count { !$0.isWhitespace }) 个字")
    }
  }
}

/// 原图：进来时按宽放好，双指捏合放大；标出光标所在的那一行
private struct ProofImage: NSViewRepresentable {
  let image: CGImage
  let highlighted: [CGRect]
  let onPick: (CGPoint) -> Void

  func makeNSView(context: Context) -> FittingScrollView {
    let scroll = FittingScrollView()
    let clip = CenteringClipView()
    clip.drawsBackground = false
    scroll.contentView = clip
    scroll.drawsBackground = false
    scroll.hasVerticalScroller = true
    scroll.hasHorizontalScroller = true
    scroll.autohidesScrollers = true
    scroll.allowsMagnification = true
    scroll.maxMagnification = 4
    scroll.documentView = ProofPicture(image: image, onPick: onPick)
    return scroll
  }

  func updateNSView(_ scroll: FittingScrollView, context: Context) {
    (scroll.documentView as? ProofPicture)?.highlighted = highlighted
  }
}

/// 图按宽放进来（小图不放大），拉窗口时跟着；双指捏合、按住 ⌘ 滚动放大，放大以后就不再跟着窗口变
private final class FittingScrollView: NSScrollView {
  private var fit: CGFloat = 0

  override func layout() {
    super.layout()
    guard let documentView, documentView.frame.width > 0 else { return }
    // 按留出竖滚动条算：照现在有没有滚动条算的话，滚动条一出一没会来回改
    let room = Self.contentSize(
      forFrameSize: frame.size, horizontalScrollerClass: nil,
      verticalScrollerClass: NSScroller.self,
      borderType: .noBorder, controlSize: .regular, scrollerStyle: scrollerStyle)
    let next = min(1, room.width / documentView.frame.width)
    guard next > 0, next != fit else { return }
    let isFirst = fit == 0
    let follows = isFirst || magnification <= fit * 1.001
    fit = next
    minMagnification = next
    if follows { magnification = next }
    if isFirst { documentView.scroll(NSPoint(x: 0, y: documentView.frame.maxY)) }
  }

  override func scrollWheel(with event: NSEvent) {
    guard event.modifierFlags.contains(.command), let documentView else {
      return super.scrollWheel(with: event)
    }
    let step = event.scrollingDeltaY * (event.hasPreciseScrollingDeltas ? 0.005 : 0.1)
    setMagnification(
      magnification * exp(step),
      centeredAt: documentView.convert(event.locationInWindow, from: nil))
  }
}

private final class ProofPicture: NSView {
  private let image: CGImage
  private let onPick: (CGPoint) -> Void
  var highlighted: [CGRect] = [] {
    didSet {
      guard highlighted != oldValue else { return }
      needsDisplay = true
      if let first = highlighted.first {
        scrollToVisible(place(highlighted.dropFirst().reduce(first) { $0.union($1) }))
      }
    }
  }

  init(image: CGImage, onPick: @escaping (CGPoint) -> Void) {
    self.image = image
    self.onPick = onPick
    let scale = NSScreen.main?.backingScaleFactor ?? 2
    super.init(
      frame: CGRect(
        x: 0, y: 0, width: CGFloat(image.width) / scale, height: CGFloat(image.height) / scale))
    setAccessibilityElement(true)
    setAccessibilityRole(.image)
    setAccessibilityLabel(String(localized: "原图"))
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  private func place(_ box: CGRect) -> CGRect {
    CGRect(
      x: box.minX * bounds.width, y: box.minY * bounds.height, width: box.width * bounds.width,
      height: box.height * bounds.height
    ).insetBy(dx: -4, dy: -2)
  }

  override func draw(_ dirtyRect: NSRect) {
    guard let context = NSGraphicsContext.current?.cgContext else { return }
    let pixels = CGSize(width: image.width, height: image.height)
    let part = ScrollCanvas.pixelRect(of: dirtyRect, in: bounds.size, pixels: pixels)
    if part.width >= 1, part.height >= 1, let crop = image.cropping(to: part) {
      context.interpolationQuality = .high
      context.draw(crop, in: ScrollCanvas.pointRect(of: part, in: bounds.size, pixels: pixels))
    }
    let brand = NSColor(Style.brand)
    for box in highlighted {
      let path = NSBezierPath(roundedRect: place(box), xRadius: 4, yRadius: 4)
      brand.withAlphaComponent(0.18).setFill()
      path.fill()
      brand.setStroke()
      path.lineWidth = 1.5
      path.stroke()
    }
  }

  override func mouseDown(with event: NSEvent) {
    let point = convert(event.locationInWindow, from: nil)
    onPick(CGPoint(x: point.x / bounds.width, y: point.y / bounds.height))
  }
}

/// 能改的字：系统的文本视图（撤销、查找、拼写都是现成的）
private struct ProofText: NSViewRepresentable {
  let model: TextProofModel
  // 界面照着这三样更新：从外面交进来，改了才会重画
  let text: String
  let layout: TextProofModel.Layout
  let jump: (line: Int, id: Int)?

  func makeCoordinator() -> Coordinator { Coordinator(model: model) }

  func makeNSView(context: Context) -> NSScrollView {
    let scroll = NSTextView.scrollableTextView()
    guard let view = scroll.documentView as? NSTextView else { return scroll }
    view.isRichText = false
    view.allowsUndo = true
    view.usesFindBar = true
    view.isAutomaticQuoteSubstitutionEnabled = false
    view.isAutomaticDashSubstitutionEnabled = false
    view.isAutomaticTextReplacementEnabled = false
    view.isAutomaticSpellingCorrectionEnabled = false
    view.font = .systemFont(ofSize: 14)
    view.textContainerInset = NSSize(width: 12, height: 14)
    view.setAccessibilityLabel(String(localized: "识别出的文字"))
    view.delegate = context.coordinator
    return scroll
  }

  func updateNSView(_ scroll: NSScrollView, context: Context) {
    guard let view = scroll.documentView as? NSTextView else { return }
    let coordinator = context.coordinator
    if view.string != text, !view.hasMarkedText() {
      let style = NSMutableParagraphStyle()
      style.lineSpacing = 4
      let font = view.font ?? .systemFont(ofSize: 14)
      if layout == .table { style.tabStops = Self.tabStops(OCRTable.parse(text), font: font) }
      // 表格不折行（折了就看不出列），横着滚
      let wraps = layout != .table
      scroll.hasHorizontalScroller = !wraps
      view.isHorizontallyResizable = !wraps
      view.maxSize = NSSize(
        width: CGFloat.greatestFiniteMagnitude, height: .greatestFiniteMagnitude)
      view.textContainer?.widthTracksTextView = wraps
      if wraps {
        view.setFrameSize(NSSize(width: scroll.contentSize.width, height: view.frame.height))
      } else {
        view.textContainer?.size.width = .greatestFiniteMagnitude
      }
      coordinator.isLoading = true
      view.textStorage?.setAttributedString(
        NSAttributedString(
          string: text,
          attributes: [.font: font, .foregroundColor: NSColor.textColor, .paragraphStyle: style]))
      view.defaultParagraphStyle = style
      view.typingAttributes[.paragraphStyle] = style
      view.setSelectedRange(NSRange(location: 0, length: 0))
      coordinator.isLoading = false
      view.undoManager?.removeAllActions()
    }
    if let jump, jump.id != coordinator.jumped {
      coordinator.jumped = jump.id
      let rows = view.string.split(separator: "\n", omittingEmptySubsequences: false)
      guard rows.indices.contains(jump.line) else { return }
      let range = NSRange(rows[jump.line].startIndex..<rows[jump.line].endIndex, in: view.string)
      view.setSelectedRange(range)
      view.scrollRangeToVisible(range)
      view.window?.makeFirstResponder(view)
    }
  }

  /// 每一列按最宽的那一格排开
  private static func tabStops(_ rows: [[String]], font: NSFont) -> [NSTextTab] {
    var edge: CGFloat = 0
    return (0..<(rows.map(\.count).max() ?? 0)).map { column in
      let widest = rows.map { row in
        row.indices.contains(column)
          ? (row[column] as NSString).size(withAttributes: [.font: font]).width : 0
      }.max()
      edge += max(24, widest ?? 0) + 24
      return NSTextTab(textAlignment: .left, location: edge)
    }
  }

  final class Coordinator: NSObject, NSTextViewDelegate {
    let model: TextProofModel
    var isLoading = false
    var jumped = 0

    init(model: TextProofModel) { self.model = model }

    func textDidChange(_ notification: Notification) {
      guard !isLoading, let view = notification.object as? NSTextView, !view.hasMarkedText() else {
        return
      }
      model.edit(view.string)
    }

    func textViewDidChangeSelection(_ notification: Notification) {
      guard !isLoading, let view = notification.object as? NSTextView else { return }
      let head = (view.string as NSString).substring(to: view.selectedRange().location)
      let line = head.utf8.count { $0 == 10 }
      if model.caretLine != line { model.caretLine = line }
    }
  }
}
