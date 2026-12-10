// 便签正文里点任务方框时那一下（2026-12-09 手感第二轮 G3，长相在 mac-whisker/notes.md「任务」）：新状态的方框从 0.85 倍
// 弹回原大（pop），变成「完成」时对勾从左往右画出来（0.2 s）。只动方框——删除线、变淡照旧当场换。
// 做法：在方框的位置盖一小块视图、只播一次；这期间布局管理器不画底下那个真方框（NoteLayoutManager.poppingBox），
// 播完拆掉、真方框画回来。正文一改动（打字、撤销：NoteTextView.didChangeText；换了一条、同步或外面换了正文：replaceAll）
// 当场拆掉。
// 减弱动态效果时不弹不画。方框按当时的外观画成一张小位图（动态色在这一刻取），换深浅色时它早播完了

import AppKit
import Synchronization

final class NoteTaskPop: NSView {
  /// 方框和对勾（这一小块视图自己的坐标，y 朝下）
  private let box = CALayer()
  private let check = CAShapeLayer()

  override var isFlipped: Bool { true }

  /// geometry：方框在正文视图里的位置（NoteLayoutManager.taskBox）；color / mark 同 NoteTaskBox.draw
  init(
    state: NoteTasks.State, geometry: NoteTaskBox.Geometry, color: NSColor, mark: NSColor?,
    appearance: NSAppearance, scale: CGFloat
  ) {
    let pad = ceil(geometry.rect.width * 0.25)
    let frame = geometry.rect.insetBy(dx: -pad, dy: -pad)
    super.init(frame: frame)
    wantsLayer = true
    var local = geometry
    local.rect = geometry.rect.offsetBy(dx: -frame.minX, dy: -frame.minY)
    let done = state == .done
    box.frame = bounds
    box.contentsScale = scale
    box.contents = Self.render(size: bounds.size, scale: scale, appearance: appearance) {
      if done {
        // 完成：先只画底，对勾另由 check 画出来
        color.setFill()
        NSBezierPath(roundedRect: local.rect, xRadius: local.corner, yRadius: local.corner).fill()
      } else {
        NoteTaskBox.draw(state, in: local, color: color, mark: mark)
      }
    }
    layer?.addSublayer(box)
    guard done else { return }
    // 对勾同 NoteTaskBox.draw 里那三个点（方框里的比例，y 朝下）：这块视图是翻转的、layer-backed，AppKit 给它的图层
    // 设了 geometryFlipped，子图层的坐标也是 y 朝下（评审时用独立小程序实测过；当成 y 朝上会把对勾画倒）
    let rect = local.rect
    func point(_ x: CGFloat, _ y: CGFloat) -> CGPoint {
      CGPoint(x: rect.minX + rect.width * x, y: rect.minY + rect.height * y)
    }
    let path = CGMutablePath()
    path.move(to: point(0.27, 0.52))
    path.addLine(to: point(0.43, 0.68))
    path.addLine(to: point(0.74, 0.35))
    check.frame = bounds
    check.path = path
    check.fillColor = nil
    check.lineWidth = local.mark
    check.lineCap = .round
    check.lineJoin = .round
    appearance.performAsCurrentDrawingAppearance {
      check.strokeColor = (mark ?? .white).cgColor
    }
    check.contentsScale = scale
    box.addSublayer(check)
  }

  @available(*, unavailable)
  required init?(coder: NSCoder) { fatalError("init(coder:) is not used") }

  /// 播一次：方框 pop（0.85 → 1），完成的对勾晚 0.05 s 用 0.2 s 画出来；播完调 done
  func play(done: @escaping @MainActor @Sendable () -> Void) {
    CATransaction.begin()
    CATransaction.setCompletionBlock { MainActor.assumeIsolated(done) }
    if let pop = Style.Motion.pop.caAnimation(keyPath: "transform.scale", reduced: false)
      as? CASpringAnimation
    {
      pop.fromValue = 0.85
      pop.toValue = 1
      box.add(pop, forKey: "pop")
    }
    if check.path != nil {
      let draw = CABasicAnimation(keyPath: "strokeEnd")
      draw.fromValue = 0
      draw.toValue = 1
      draw.beginTime = CACurrentMediaTime() + 0.05
      draw.duration = Style.Beat.checkDraw
      draw.fillMode = .backwards
      draw.timingFunction = CAMediaTimingFunction(name: .easeOut)
      check.add(draw, forKey: "draw")
    }
    CATransaction.commit()
  }

  /// 按 appearance 画成一张小位图（y 朝下，同 PinPanel 的文字卡片）
  private static func render(
    size: CGSize, scale: CGFloat, appearance: NSAppearance, _ draw: () -> Void
  ) -> CGImage? {
    let (width, height) = (Int(ceil(size.width * scale)), Int(ceil(size.height * scale)))
    guard width > 0, height > 0, let space = CGColorSpace(name: CGColorSpace.sRGB),
      let context = CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
        space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue
          | CGBitmapInfo.byteOrder32Little.rawValue)
    else { return nil }
    context.translateBy(x: 0, y: CGFloat(height))
    context.scaleBy(x: scale, y: -scale)
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(cgContext: context, flipped: true)
    appearance.performAsCurrentDrawingAppearance(draw)
    NSGraphicsContext.restoreGraphicsState()
    return context.makeImage()
  }
}

extension NoteTextView {
  /// 点了方框（flipBox）之后：在它上面弹一下（减弱动态效果时什么都不做）
  func popTaskBox(at index: Int) {
    endTaskPop()
    guard !Style.reduceMotion, let manager = layoutManager as? NoteLayoutManager,
      let container = textContainer, let storage = textStorage, index < storage.length,
      let raw = storage.attribute(NoteStyles.taskBoxKey, at: index, effectiveRange: nil) as? Int,
      let state = NoteTasks.State(rawValue: raw),
      let color = storage.attribute(.foregroundColor, at: index, effectiveRange: nil) as? NSColor,
      let geometry = manager.taskBox(
        atGlyph: manager.glyphIndexForCharacter(at: index), in: container,
        origin: textContainerOrigin, scale: window?.backingScaleFactor ?? 2)
    else { return }
    let pop = NoteTaskPop(
      state: state, geometry: geometry, color: color,
      mark: storage.attribute(NoteStyles.taskMarkKey, at: index, effectiveRange: nil) as? NSColor,
      appearance: effectiveAppearance, scale: window?.backingScaleFactor ?? 2)
    addSubview(pop)
    manager.poppingBox.withLock { $0 = index }
    setNeedsDisplay(pop.frame)
    taskPop = pop
    pop.play { [weak self, weak pop] in
      if let self, let pop, taskPop === pop { endTaskPop() }
    }
  }

  /// 拆掉正在弹的那一下，真方框画回来（播完、正文改动时）
  func endTaskPop() {
    guard let pop = taskPop else { return }
    taskPop = nil
    (layoutManager as? NoteLayoutManager)?.poppingBox.withLock { $0 = nil }
    setNeedsDisplay(pop.frame)
    pop.removeFromSuperview()
  }
}
