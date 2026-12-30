// 录屏时在画面上画（2026-12-30）：录制 HUD 上点一下画笔，在被录的区域里拖就画出来（画笔 / 箭头 / 矩形，⇧ 画正、画直），
// 松手 2.5 秒后自己淡掉，画的都录进视频。画法和颜色、粗细同截图标注（Annotation，用那个工具上次的样式）。
// - 窗口：盖住被录区域的一块透明面板，画的时候接鼠标（下面的 App 这时点不到），不画时放过去；永不当 key，打字照旧给下面的 App。
//   状态栏层级，同录制边框（recordedOwnWindows 按规矩不列），窗口号由 ScreenRecorder.exceptedOwnWindows 并进过滤器的例外；
//   画的时候录制 HUD 抬高一层（RecordingHUD.setDrawing），盖在它上面、一直点得到。
// - 再点一下亮着的工具、按 Esc（临时热键）、暂停、停止都是不画了；已经画上的照样到点淡掉。
// ponytail: 光标没换成十字（本 App 不在前台，换光标要用私有接口）；滚轮这时也滚不到下面的 App

import AppKit

final class RecordPen {
  static let tools: [Annotation.Tool] = [.pen, .arrow, .rectangle]
  /// 松手后留多久才开始淡
  static let hold: CFTimeInterval = 2.5

  var tool = Annotation.Tool.pen
  /// 正在画（接着鼠标）
  var isOn = false {
    didSet {
      panel.ignoresMouseEvents = !isOn
      if !isOn { end() }
    }
  }

  private let panel: NSPanel
  private let canvas = CALayer()
  private let defaults: UserDefaults
  /// 手里这一笔：图层（底下一圈淡黑、上面颜色）、样式、经过的点
  private var stroke: (layers: [CAShapeLayer], style: Annotation.Style, points: [CGPoint])?

  /// frame：被录的区域（全局坐标）
  init(frame: CGRect, defaults: UserDefaults = .standard) {
    self.defaults = defaults
    panel = NSPanel(
      contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
      defer: false)
    panel.level = .statusBar
    panel.collectionBehavior = [
      .canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle,
    ]
    panel.isOpaque = false
    panel.backgroundColor = .clear
    panel.hasShadow = false
    panel.ignoresMouseEvents = true
    panel.hidesOnDeactivate = false
    panel.isReleasedWhenClosed = false
    panel.animationBehavior = .none
    panel.setAccessibilityElement(false)
    let view = PenView(frame: CGRect(origin: .zero, size: frame.size))
    view.layer = canvas
    view.wantsLayer = true
    view.pen = self
    panel.contentView = view
  }

  var windowID: CGWindowID? { ScreenCapture.windowID(panel.windowNumber) }
  /// 还在画面上的笔画（单测看）
  var strokeCount: Int { canvas.sublayers?.count ?? 0 }

  func present() { panel.orderFrontRegardless() }

  func close() {
    isOn = false
    panel.orderOut(nil)
    for layer in canvas.sublayers ?? [] { layer.removeFromSuperlayer() }
  }

  // MARK: 一笔（坐标是窗口里的点）

  func begin(at point: CGPoint) {
    end()
    let style = Annotation.Style.remembered(for: tool, in: defaults)
    let (mark, layers) = Self.mark(tool, style: style, scale: panel.backingScaleFactor)
    stroke = (layers, style, [])
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    canvas.addSublayer(mark)
    CATransaction.commit()
    extend(to: point, constrained: false)
  }

  /// 一笔的图层：底下一圈淡黑（浅底深底上都看得清），上面是颜色
  static func mark(_ tool: Annotation.Tool, style: Annotation.Style, scale: CGFloat) -> (
    layer: CALayer, layers: [CAShapeLayer]
  ) {
    let mark = CALayer()
    let layers = [CAShapeLayer(), CAShapeLayer()]
    for (layer, color) in zip(layers, [NSColor.black.withAlphaComponent(0.22), style.paint]) {
      layer.contentsScale = scale
      layer.lineCap = .round
      layer.lineJoin = .round
      layer.strokeColor = color.cgColor
      // 箭头是填出来的轮廓，画笔、矩形是描出来的线
      layer.fillColor = tool == .arrow ? color.cgColor : nil
      mark.addSublayer(layer)
    }
    layers[0].lineWidth = tool == .arrow ? 2 : style.lineWidth + 2
    layers[1].lineWidth = tool == .arrow ? 0 : style.lineWidth
    return (mark, layers)
  }

  func extend(to point: CGPoint, constrained: Bool) {
    guard stroke != nil else { return }
    stroke?.points.append(point)
    guard let stroke else { return }
    let path = Self.path(
      tool, through: stroke.points, style: stroke.style, constrained: constrained)
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    for layer in stroke.layers { layer.path = path }
    CATransaction.commit()
  }

  /// 松手：留 hold 秒再淡掉
  func end(hold: CFTimeInterval = RecordPen.hold) {
    guard let mark = stroke?.layers.first?.superlayer else { return }
    stroke = nil
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    CATransaction.setCompletionBlock {
      MainActor.assumeIsolated { mark.removeFromSuperlayer() }
    }
    InputOverlay.fadeOut(
      mark, from: canvas.convertTime(CACurrentMediaTime(), from: nil) + hold,
      reduced: Style.reduceMotion, shownUntilThen: true)
    CATransaction.commit()
  }

  /// 画出来的线。画笔照手走；箭头、矩形从第一个点拖到最后一个点，没拖开的不画
  static func path(
    _ tool: Annotation.Tool, through points: [CGPoint], style: Annotation.Style, constrained: Bool
  ) -> CGPath? {
    guard let first = points.first, let last = points.last else { return nil }
    switch Annotation.shape(for: tool, from: first, to: last, constrained: constrained) {
    case .pen: return Annotation.penPath(points)
    case .arrow(let from, let to, let bend):
      return Annotation.arrowInk(
        from: from, to: to, width: style.lineWidth, bend: bend, double: style.option == 1)
    case .rectangle(let rect):
      guard rect.width > 1 || rect.height > 1 else { return nil }
      return CGPath(
        roundedRect: rect, cornerWidth: min(3, rect.width / 2),
        cornerHeight: min(3, rect.height / 2), transform: nil)
    default: return nil
    }
  }
}

private final class PenView: NSView {
  weak var pen: RecordPen?

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

  override func mouseDown(with event: NSEvent) {
    pen?.begin(at: convert(event.locationInWindow, from: nil))
  }

  override func mouseDragged(with event: NSEvent) {
    pen?.extend(
      to: convert(event.locationInWindow, from: nil),
      constrained: event.modifierFlags.contains(.shift))
  }

  override func mouseUp(with event: NSEvent) { pen?.end() }
}
