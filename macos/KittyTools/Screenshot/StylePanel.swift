// 样式托盘上「更多样式」打开的那块（2026-12-30）：任意颜色（色相、饱和度、亮度）、不透明度、不分档的粗细，五条滑杆。
// 它是一个 HUD 菜单（同时最多开一个、Esc 和点别处先收它，调用方照旧管），所以两处画布不用另记它开没开。
// 拖着的时候只改样子（live），松手那一下才记一步撤销、记成这个工具的样式。

import AppKit

final class StylePanel: HUDMenu {
  /// live：还拖着；改完（松手、键盘和旁白调一格）是 false
  typealias Change = (_ live: Bool, _ change: (inout Annotation.Style) -> Void) -> Void

  static var menuLabel: String { String(localized: "更多样式") }

  private var hue: CGFloat
  private var saturation: CGFloat
  private var brightness: CGFloat
  private let onChange: Change
  private var sliders: [HUDSlider] = []

  private static let rowHeight: CGFloat = 28
  private static let width: CGFloat = 252

  init(tool: Annotation.Tool, style: Annotation.Style, onChange: @escaping Change) {
    let color = style.paint.usingColorSpace(.sRGB) ?? .red
    hue = color.hueComponent
    saturation = color.saturationComponent
    brightness = color.brightnessComponent
    self.onChange = onChange
    let range = tool.widthRange
    let rows = range == nil ? 4 : 5
    super.init(
      size: CGSize(width: Self.width, height: CGFloat(rows) * Self.rowHeight + 12),
      label: Self.menuLabel)

    let hues = stride(from: 0.0, through: 1, by: 1.0 / 6).map {
      NSColor(calibratedHue: $0, saturation: 1, brightness: 1, alpha: 1)
    }
    func degrees(_ value: CGFloat) -> String { "\(Int((value * 360).rounded()))°" }
    add(String(localized: "色相"), hue, text: degrees) {
      [weak self] value, live in
      self?.hue = value
      self?.recolor(live)
    }.colors = hues
    add(String(localized: "饱和度"), saturation, text: Self.percentText) { [weak self] value, live in
      self?.saturation = value
      self?.recolor(live)
    }
    add(String(localized: "亮度"), brightness, text: Self.percentText) { [weak self] value, live in
      self?.brightness = value
      self?.recolor(live)
    }
    // 荧光笔本来就是半透的（不调是 45%）
    let alpha = style.alpha(for: tool)
    func opacityText(_ value: CGFloat) -> String { Self.percentText(0.1 + value * 0.9) }
    add(String(localized: "不透明度"), (alpha - 0.1) / 0.9, text: opacityText) { value, live in
      onChange(live) { $0.opacity = ((0.1 + value * 0.9) * 100).rounded() / 100 }
    }
    if let range {
      let span = range.upperBound - range.lowerBound
      let width = tool == .highlighter ? style.highlighterHeight : style.lineWidth
      func points(_ value: CGFloat) -> CGFloat {
        ((range.lowerBound + value * span) * 2).rounded() / 2
      }
      func widthText(_ value: CGFloat) -> String { StyleBar.sizeText(points(value)) }
      add(String(localized: "粗细"), (width - range.lowerBound) / span, text: widthText) {
        value, live in onChange(live) { $0.width = points(value) }
      }
    }
    repaint()
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  /// 拖到一半收起来（Esc）：当成松手，这一次改动照样能撤销
  override func dismiss() {
    for slider in sliders where slider.isLive { slider.set(slider.value, live: false) }
    super.dismiss()
  }

  private static func percentText(_ value: CGFloat) -> String {
    Double(value).formatted(.percent.precision(.fractionLength(0)))
  }

  private var color: NSColor {
    NSColor(colorSpace: .sRGB, hue: hue, saturation: saturation, brightness: brightness, alpha: 1)
  }

  /// 颜色变了：存成 0xRRGGBB（同吸管取的），三条颜色滑杆的底跟着换
  private func recolor(_ live: Bool) {
    let rgb = [color.redComponent, color.greenComponent, color.blueComponent].reduce(0) {
      $0 << 8 | Int(($1 * 255).rounded())
    }
    onChange(live) { $0.custom = rgb }
    repaint()
  }

  private func repaint() {
    func shade(_ saturation: CGFloat, _ brightness: CGFloat) -> NSColor {
      NSColor(colorSpace: .sRGB, hue: hue, saturation: saturation, brightness: brightness, alpha: 1)
    }
    sliders[1].colors = [shade(0, brightness), shade(1, brightness)]
    sliders[2].colors = [.black, shade(saturation, 1)]
    sliders[3].colors = [color.withAlphaComponent(0.1), color]
  }

  @discardableResult
  private func add(
    _ title: String, _ value: CGFloat, text: @escaping (CGFloat) -> String,
    change: @escaping (CGFloat, Bool) -> Void
  ) -> HUDSlider {
    let y = frame.height - 6 - CGFloat(sliders.count + 1) * Self.rowHeight
    let name = NSTextField(labelWithString: title)
    name.font = .systemFont(ofSize: 12)
    name.textColor = Style.HUD.secondaryText
    name.lineBreakMode = .byTruncatingTail
    name.frame = CGRect(x: 12, y: y + 6, width: 62, height: 16)
    let number = NSTextField(labelWithString: text(value))
    number.font = .monospacedDigitSystemFont(ofSize: 12, weight: .medium)
    number.textColor = Style.HUD.text
    number.alignment = .right
    number.frame = CGRect(x: Self.width - 54, y: y + 6, width: 42, height: 16)
    let slider = HUDSlider(value: value)
    slider.frame = CGRect(x: 76, y: y, width: Self.width - 134, height: Self.rowHeight)
    slider.setAccessibilityLabel(title)
    slider.text = text
    slider.onChange = { value, live in
      number.stringValue = text(value)
      change(value, live)
    }
    for view in [name, number, slider] {
      view.setAccessibilityElement(view === slider)
      effect.addSubview(view)
    }
    sliders.append(slider)
    return slider
  }
}

/// HUD 上的一条滑杆（0–1）：轨道能铺渐变（色相、饱和度这几条）。点哪儿跳到哪儿，接着拖
final class HUDSlider: NSView {
  private(set) var value: CGFloat
  /// 正拖着
  private(set) var isLive = false
  var onChange: (_ value: CGFloat, _ live: Bool) -> Void = { _, _ in }
  var text: (CGFloat) -> String = { _ in "" }
  /// 轨道从左到右的颜色；空 = 普通轨道（左边一截亮）
  var colors: [NSColor] = [] { didSet { needsDisplay = true } }

  private static let knob: CGFloat = 14

  init(value: CGFloat) {
    self.value = min(max(value, 0), 1)
    super.init(frame: .zero)
    setAccessibilityElement(true)
    setAccessibilityRole(.slider)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  override func mouseDown(with event: NSEvent) { follow(event, live: true) }
  override func mouseDragged(with event: NSEvent) { follow(event, live: true) }
  override func mouseUp(with event: NSEvent) { follow(event, live: false) }

  private func follow(_ event: NSEvent, live: Bool) {
    guard window != nil else { return }  // 拖到一半菜单收起了
    set(fraction(at: convert(event.locationInWindow, from: nil).x), live: live)
  }

  func fraction(at x: CGFloat) -> CGFloat {
    let span = bounds.width - Self.knob
    return span > 0 ? min(max((x - Self.knob / 2) / span, 0), 1) : 0
  }

  func set(_ next: CGFloat, live: Bool) {
    value = min(max(next, 0), 1)
    isLive = live
    needsDisplay = true
    onChange(value, live)
  }

  override func draw(_ dirtyRect: NSRect) {
    let track = CGRect(x: 0, y: bounds.midY - 4, width: bounds.width, height: 8)
    let shape = NSBezierPath(roundedRect: track, xRadius: 4, yRadius: 4)
    let x = Self.knob / 2 + value * (bounds.width - Self.knob)
    if let gradient = colors.count > 1 ? NSGradient(colors: colors) : nil {
      gradient.draw(in: shape, angle: 0)
    } else {
      Style.HUD.chipFill.setFill()
      shape.fill()
      Style.HUD.selectedFill.setFill()
      NSBezierPath(
        roundedRect: CGRect(x: 0, y: track.minY, width: x, height: 8), xRadius: 4, yRadius: 4
      ).fill()
    }
    Style.HUD.swatchStroke.setStroke()
    shape.lineWidth = 0.5
    shape.stroke()
    let knob = NSBezierPath(
      ovalIn: CGRect(x: x - 7, y: bounds.midY - 7, width: 14, height: 14).insetBy(dx: 1, dy: 1))
    NSColor.white.setFill()
    knob.fill()
    NSColor.black.withAlphaComponent(0.35).setStroke()
    knob.lineWidth = 0.5
    knob.stroke()
  }

  override func accessibilityValue() -> Any? { text(value) }

  override func accessibilityPerformIncrement() -> Bool {
    set(value + 0.05, live: false)
    return true
  }

  override func accessibilityPerformDecrement() -> Bool {
    set(value - 0.05, live: false)
    return true
  }
}
