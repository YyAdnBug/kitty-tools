// 截图调整选区时贴在选区旁的 HUD 控件（Whisker HUD 皮肤，mac-whisker §6 截图；AppKit，SelectionView 推状态、收回调）：
// - 主栏 EditorToolbar：两段 HUD 胶囊并排（间距 6，高 40、圆角 16，按钮 32）：左段 10 个工具 ｜ 撤销、重做；右段识字、翻译、
//   长截图、录屏（录屏第 2 批：原地换成录制条）、钉图 ｜ 存储（本体快速保存，右侧 ▾ 弹菜单）｜ 取消、拷贝（28 pt 品牌粉圆钮）。
//   识字、翻译右侧各一颗 ▾（2026-12-16，只在截图框选里）：识字是只管这一次的「拷贝全部文字」和「对照原图改字…」，按钮的图标 / 提示跟着
//   现在的那种走（setPicksText）；翻译是语言、服务和「在浮窗里看」，在图上选字时识字钮染强调色（同裁剪钮开着）。当前工具的粉色底块在工具间滑动（glide）；
//   松手 40 ms 后从靠选区的那条边长出来（pop，bounce 0.18），拖动 / 缩放 / 平移选区时淡出让位；
// - 样式托盘 StyleBar：高 34、圆角 10，按工具出 8 色点 ｜ 三档 ｜ 选项分段，锚在当前工具按钮下方 6 pt，换工具时位置和宽度 settle；
// - HUDMenu：遮罩里的 HUD 弹出菜单（保存 ▾，之后尺寸胶囊的比例菜单也用它），不用 NSMenu（菜单层级低于遮罩，会被压在下面）；
// - 录制条 RecordBar（录屏框选的调整阶段，放在主栏的位置）：一段 HUD 胶囊 [系统声音][麦克风][显示点按][显示按键][摄像头] ｜
//   [取消][● 开始录制]，长出 / 淡出同主栏；开关记在偏好里（录屏第 4 批；显示按键是手测反馈第 2 批加的，摄像头 2026-12-19）。
// 永远深色（和系统 ⌘⇧5 一致）：模糊的是窗口里的冻结帧（withinWindow）；macOS 26 起材质是深色液态玻璃（HUDBar，
// 主栏两段放进一个 NSGlassEffectContainerView，mac-whisker §2）。按钮都 acceptsFirstMouse（遮罩不是 key 的
// 那块屏上也一点就响应）、不抢第一响应者（输入文字时点按钮不打断输入）。

import AVFoundation
import AppKit

/// 遮罩里会「长出来 / 淡出」的控件：显示只走 setShown，不要直接改 isHidden。
/// 图层支持的 NSView 的图层 anchorPoint 是 (0, 0)，缩放围绕的点要自己拼进变换
class PopView: NSView {
  enum Edge { case top, bottom }

  private(set) var isShown = false

  /// 截图主栏、录制条：从靠选区的那条边长出来（栏在选区下方从顶边 .top，在上方或选区里时从底边），两条栏同一套参数；
  /// anchorX 是那条边上的哪一点（自身坐标，SelectionView.toolbarPlacement 算：居中是中点，靠右对着选区右边的角），不给是中点
  func grow(_ show: Bool, from edge: Edge = .top, anchorX: CGFloat? = nil) {
    setShown(
      show, anchor: CGPoint(x: anchorX ?? bounds.midX, y: edge == .top ? bounds.height : 0),
      rise: edge == .top ? 8 : -8, scale: 0.94, delay: 0.04, bounce: 0.18)
  }

  /// 出现：delay 后从 anchor（自身坐标）处 scale → 1、竖直偏 rise → 0（curve 弹簧）+ 淡入；收起：0.10 s 淡出后隐藏。
  /// 减弱动态效果时按 §7 只改透明度：pop / settle 退成 0.2 s easeInOut 淡入，snap / glide 直接出现
  func setShown(
    _ show: Bool, anchor: CGPoint, rise: CGFloat, scale: CGFloat, delay: Double = 0,
    curve: Style.Motion = .pop, bounce: Double? = nil
  ) {
    // 只看目标状态：淡出途中重复调 setShown(false) 不能把淡出截断
    guard show != isShown else { return }
    isShown = show
    guard let layer else {
      isHidden = !show
      return
    }
    layer.removeAnimation(forKey: "appear")
    if show {
      isHidden = false
      layer.opacity = 1
      let reduced = Style.reduceMotion
      let fade: CABasicAnimation
      if reduced {
        guard let basic = curve.caAnimation(keyPath: "opacity", reduced: true) as? CABasicAnimation
        else { return }
        fade = basic
      } else {
        fade = CABasicAnimation(keyPath: "opacity")
        fade.duration = Style.fadeIn
        fade.timingFunction = CAMediaTimingFunction(name: .easeOut)
      }
      fade.fromValue = 0
      fade.toValue = 1
      var animations: [CAAnimation] = [fade]
      if !reduced,
        let grow = curve.caAnimation(keyPath: "transform", reduced: false, bounce: bounce)
          as? CABasicAnimation
      {
        // 先把 anchor 挪到原点、缩放、再挪回去并偏 rise
        var from = CATransform3DMakeTranslation(-anchor.x, -anchor.y, 0)
        from = CATransform3DConcat(from, CATransform3DMakeScale(scale, scale, 1))
        from = CATransform3DConcat(from, CATransform3DMakeTranslation(anchor.x, anchor.y + rise, 0))
        grow.fromValue = NSValue(caTransform3D: from)
        grow.toValue = NSValue(caTransform3D: CATransform3DIdentity)
        animations.append(grow)
      }
      let group = CAAnimationGroup()
      group.animations = animations
      group.duration = animations.map(\.duration).max() ?? Style.fadeIn
      group.beginTime = CACurrentMediaTime() + delay
      group.fillMode = .backwards
      layer.add(group, forKey: "appear")
    } else {
      let fade = CABasicAnimation(keyPath: "opacity")
      fade.fromValue = layer.presentation()?.opacity ?? 1
      fade.toValue = 0
      fade.duration = Style.fadeOut
      fade.timingFunction = CAMediaTimingFunction(name: .easeIn)
      layer.opacity = 0
      CATransaction.begin()
      CATransaction.setCompletionBlock { [weak self] in
        MainActor.assumeIsolated {
          guard let self, !self.isShown else { return }
          self.isHidden = true
          self.layer?.opacity = 1
        }
      }
      layer.add(fade, forKey: "appear")
      CATransaction.commit()
    }
  }
}

/// HUD 皮肤的栏（Style.HUD）：深色材质 + 内圈 / 外圈描边 + 阴影（设 shadowPath，材质视图自己会裁掉阴影）。
/// macOS 26 起材质换成液态玻璃（mac-whisker §2）：铺满、圆角交给玻璃，不画描边和阴影
class HUDBar: PopView {
  /// 材质：15 是 NSVisualEffectView（内缩 0.5，外圈描边在外面），26 是 NSGlassEffectView（铺满）
  fileprivate let material: NSView
  /// 内容的父视图（按钮栈、当前工具底块、菜单行）：15 就是材质本身，26 是玻璃的 contentView
  let effect: NSView
  let stack = NSStackView()
  private let radius: CGFloat
  private let height: CGFloat

  /// blending：遮罩里的栏模糊窗口里的冻结帧（withinWindow）；自己一个窗口的（录制 HUD）模糊背后的桌面（behindWindow）。
  /// fill：26 起玻璃里垫的底，工具栏、样式托盘、录制条传浅一档的 Style.HUD.barFill
  init(
    radius: CGFloat, height: CGFloat,
    blending: NSVisualEffectView.BlendingMode = .withinWindow, fill: NSColor = Style.HUD.fill
  ) {
    self.radius = radius
    self.height = height
    if #available(macOS 26, *) {
      // HUD 永远深色（玻璃里垫底色，见 Style.HUD.glass）；两个无障碍开关交给玻璃
      // 截图遮罩当 key：圆角外的黑边见 NSGlassEffectView.clipped
      effect = NSView()  // Style.HUD.glass 会给它图层：当前工具的底块是加在它图层上的子图层
      effect.autoresizingMask = [.width, .height]  // 玻璃按 Auto Layout 撑满它，掩码和那组约束一致
      material = Style.HUD.glass(cornerRadius: radius, content: effect, fill: fill)
    } else {
      let effect = NSVisualEffectView()
      effect.material = .hudWindow
      effect.blendingMode = blending
      effect.state = .active
      effect.appearance = NSAppearance(named: .vibrantDark)
      effect.wantsLayer = true
      effect.layer?.cornerRadius = radius - 0.5
      effect.layer?.cornerCurve = .continuous
      effect.layer?.masksToBounds = true
      effect.layer?.borderWidth = Style.HUD.strokeWidth
      effect.layer?.borderColor = Style.HUD.innerStroke.cgColor
      self.effect = effect
      material = effect
    }
    super.init(frame: .zero)
    wantsLayer = true
    if #unavailable(macOS 26) {
      layer?.cornerRadius = radius
      layer?.cornerCurve = .continuous
      layer?.borderWidth = 0.5
      layer?.borderColor = Style.HUD.outerStroke.cgColor
    }
    material.autoresizingMask = [.width, .height]
    addSubview(material)
    stack.spacing = 2
    stack.edgeInsets = NSEdgeInsets(top: 0, left: 4, bottom: 0, right: 4)
    stack.translatesAutoresizingMaskIntoConstraints = false
    stack.wantsLayer = true
    effect.addSubview(stack)
    // 右边不设成必需：换内容后、栏还没改宽的那一下（样式托盘换工具）内容比栏宽，溢出被材质裁掉，不报约束冲突
    let trailing = stack.trailingAnchor.constraint(equalTo: effect.trailingAnchor)
    trailing.priority = .init(999)
    NSLayoutConstraint.activate([
      stack.leadingAnchor.constraint(equalTo: effect.leadingAnchor), trailing,
      stack.centerYAnchor.constraint(equalTo: effect.centerYAnchor),
    ])
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  func install(_ views: [NSView]) {
    views.forEach(stack.addArrangedSubview)
    fit()
  }

  func fit() {
    stack.layoutSubtreeIfNeeded()
    frame.size = CGSize(
      width: ceil(stack.fittingSize.width + 2 * Self.materialInset), height: height)
    applyGeometry()
  }

  /// 材质内缩 0.5（外圈描边在外面）；阴影按圆角矩形设 shadowPath。26 的玻璃铺满、阴影系统画。
  /// 改了栏的尺寸就调它；之后尺寸再变，材质靠掩码跟着走
  func applyGeometry() {
    guard bounds.width > 1, bounds.height > 1 else { return }  // 零尺寸内缩出来是 null 矩形（原点无穷大）
    let inner = bounds.insetBy(dx: Self.materialInset, dy: Self.materialInset)
    if material.frame != inner {
      material.frame = inner
      material.needsLayout = true  // 直接改 frame 不会让里面按约束居中的 stack 重排
    }
    applyShadow()
  }

  private func applyShadow() {
    guard #unavailable(macOS 26), let layer, bounds.width > 1, bounds.height > 1 else { return }
    Style.HUD.applyShadow(
      to: layer,
      path: CGPath(roundedRect: bounds, cornerWidth: radius, cornerHeight: radius, transform: nil))
  }

  /// 这一点（自身坐标）不在按钮、滚动条上：录制条、译文卡片按住能拖动的地方（issue #65，同工具栏的 isBlank；卡片里的
  /// 字归光标那一条先判）
  func isBlank(at point: CGPoint) -> Bool {
    func hits(_ view: NSView) -> Bool {
      view.subviews.contains {
        guard !$0.isHidden else { return false }
        let control = $0 is NSButton || $0 is NSScroller
        return (control && $0.convert($0.bounds, to: self).contains(point)) || hits($0)
      }
    }
    return !hits(self)
  }

  /// 材质离栏边的距离：15 给外圈 0.5 pt 描边让位，26 的玻璃没有这圈描边。栏宽、菜单行、钉图圆钮的按钮都从它算
  static var materialInset: CGFloat {
    if #available(macOS 26, *) { return 0 }
    return 0.5
  }

  /// 布局时只跟上阴影（图层属性）。不在这里改材质的 frame：布局阶段改带 autoresizing 约束的子视图 frame 会让约束失效，
  /// 1x 屏上能让显示周期转不出来、闪退（同 PinView，issue #6）
  override func layout() {
    super.layout()
    applyShadow()
  }
}

// MARK: - 主栏

final class EditorToolbar: PopView {
  /// 用在哪儿：截图框选的调整阶段（完整），或长截图的标注窗口（右段只有识字和出图，拍板 C1）
  enum Mode { case capture, longShot }

  enum Item: Equatable {
    case tool(Annotation.Tool)
    case undo
    case redo
    /// .output(.save) 是保存本体（单击快速保存）
    case output(RegionSelector.Action)
    case scroll
    /// 录屏：会话切到录屏、工具栏原地换成录制条（有标注时不切）
    case record
    /// 保存右侧的 ▾：弹出「存储到 / 另存为」菜单
    case saveMenu
    /// 识字右侧的 ▾（2026-12-16，只在截图框选里、这台 Mac 支持实况文本时）：这一次拷贝全部文字、对照原图改字
    case recognizeMenu
    /// 翻译右侧的 ▾（同上，翻译功能开着时）：译成什么语言、用哪家服务、这一次在浮窗里看
    case translateMenu
    /// 拷贝并贴进 App（ShotPaste）：贴过以后是那个 App 的图标；右侧的 ▾ 换一个
    case paste
    case pasteMenu
    case cancel
    /// 裁剪（X17，只在标注遮罩里）：进 / 出裁剪框
    case crop
    /// 完成（第五轮体检 U7，只在从截图历史改标注时）：标注存回历史那一条、不出图
    case done
  }

  var onClick: (Item) -> Void = { _ in }
  /// 在有快捷键的按钮上右键（2026-11-06 用户：截图时改快捷键更友好）：截图遮罩弹「改快捷键…」。没接的（标注遮罩）照旧往上交
  var onRightClick: ((Item) -> Void)?
  private let tools = HUDBar(
    radius: Style.Radius.panel, height: 40, fill: Style.HUD.barFill)
  private let outputs = HUDBar(
    radius: Style.Radius.panel, height: 40, fill: Style.HUD.barFill)
  private var buttons: [(item: Item, button: BarButton)] = []
  /// 最左头的把手（issue #65，只在截图框选里：栏能拖）
  private var grip: BarGrip?
  /// 当前工具的粉色底块（全 App 唯一一处强调色填满的块），在工具间滑动
  private let toolHighlight = CALayer()
  private var state:
    (tool: Annotation.Tool?, canUndo: Bool, canRedo: Bool, cropping: Bool, picking: Bool)?

  /// done：右段末尾多一颗「完成」（从截图历史改标注时，U7；给钉图标注时 onPin，2026-12-30）
  init(mode: Mode = .capture, done: Bool = false, onPin: Bool = false) {
    super.init(frame: .zero)
    wantsLayer = true
    // (item, 符号, 旁白名字, 悬停提示)
    typealias Spec = (Item, String, String, String)
    let left: [[Spec]] = [
      // 有快捷键的按钮悬停提示由 tip(for:name:) 现写（截图时的快捷键能改），这里的提示位先填名字
      Annotation.Tool.allCases.map { (.tool($0), $0.symbol, $0.title, $0.title) },
      [
        (.undo, "arrow.uturn.backward", String(localized: "撤销"), String(localized: "撤销")),
        (.redo, "arrow.uturn.forward", String(localized: "重做"), String(localized: "重做")),
      ],
    ]
    let finish: [Spec] =
      done
      ? [
        (
          .done, "tray.and.arrow.down", String(localized: "完成"),
          onPin
            ? String(localized: "完成：标到钉图上，不出图") : String(localized: "完成：标注存回截图历史，不出图")
        )
      ]
      : []
    let right: [[Spec]] = [
      ([
        // 裁剪（X17）：截图框选时调选区就是裁剪，只有标注遮罩（长截图、截图历史的改标注）才有这颗
        (.crop, "crop", String(localized: "裁剪"), String(localized: "裁剪")),
        (
          .output(.recognize), "text.viewfinder", String(localized: "识字并拷贝"),
          String(localized: "识字并拷贝")
        ),
        (.recognizeMenu, "chevron.down", String(localized: "识字的方式"), String(localized: "识字的方式")),
        (.output(.translate), "translate", String(localized: "翻译"), String(localized: "翻译")),
        (.translateMenu, "chevron.down", String(localized: "翻译的方式"), String(localized: "翻译的方式")),
        (.scroll, "rectangle.expand.vertical", String(localized: "长截图"), String(localized: "长截图")),
        (.record, "record.circle", String(localized: "录屏"), String(localized: "录屏")),
        (.output(.pin), "pin", String(localized: "钉到屏幕"), String(localized: "钉到屏幕")),
        (
          .paste, ShotKey.paste.symbol, String(localized: "拷贝并贴进 App"),
          String(localized: "拷贝并贴进 App")
        ),
        (.pasteMenu, "chevron.down", String(localized: "贴进哪个 App"), String(localized: "贴进哪个 App")),
      ] as [Spec]).filter { spec in
        // 长图的标注窗口：这一组只留裁剪和识字（翻译、长截图、录屏、钉图对一张长图没意义，拍板 C1）；截图框选时没有裁剪
        guard mode == .capture ? spec.0 != .crop : [.crop, .output(.recognize)].contains(spec.0)
        else { return false }
        // 翻译、录制这两个功能关着（Feature）时没有它们的钮；认不了实况文本的 Mac 上没有「在图上选字」，识字不带 ▾
        return
          ([.output(.translate), .translateMenu].contains(spec.0) ? Feature.translate.isOn : true)
          && (spec.0 != .record || Feature.record.isOn)
          && (spec.0 != .recognizeMenu || LiveText.isSupported)
      },
      [
        (.output(.save), "square.and.arrow.down", String(localized: "存储"), String(localized: "存储")),
        (.saveMenu, "chevron.down", String(localized: "更多存储选项"), String(localized: "更多存储选项")),
      ],
      finish + [
        (.cancel, "xmark", String(localized: "取消"), String(localized: "取消（Esc）")),
        (.output(.copy), "checkmark", String(localized: "拷贝"), String(localized: "拷贝（↩）")),
      ],
    ]
    if mode == .capture {
      let grip = BarGrip()
      grip.toolTip = Self.gripTip
      self.grip = grip
    }
    tools.install([grip].compactMap { $0 } + makeButtons(left))
    outputs.install(makeButtons(right))
    if let cancel = button(for: .cancel) { outputs.stack.setCustomSpacing(4, after: cancel) }
    outputs.stack.edgeInsets.right = 6
    outputs.fit()
    if #available(macOS 26, *) {
      // 两段相邻的玻璃放进同一个容器：共用取样、一次渲染；spacing 0 = 不融合成一块
      let group = NSView()
      group.autoresizingMask = [.width, .height]  // 同 HUDBar 的 effect：容器按 Auto Layout 撑满它
      group.addSubview(tools)
      group.addSubview(outputs)
      let container = NSGlassEffectContainerView()
      container.contentView = group
      container.autoresizingMask = [.width, .height]
      addSubview(container)
    } else {
      addSubview(tools)
      addSubview(outputs)
    }
    outputs.frame.origin.x = tools.frame.maxX + 6
    frame.size = CGSize(width: outputs.frame.maxX, height: 40)
    layoutSubtreeIfNeeded()
    toolHighlight.backgroundColor = Style.Shot.accent.cgColor
    toolHighlight.cornerRadius = Style.Shot.toolRadius
    toolHighlight.cornerCurve = .continuous
    toolHighlight.bounds = CGRect(x: 0, y: 0, width: 32, height: 32)
    toolHighlight.opacity = 0
    tools.effect.layer?.insertSublayer(toolHighlight, below: tools.stack.layer)
    update(tool: nil, canUndo: false, canRedo: false)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  private func makeButtons(_ groups: [[(Item, String, String, String)]]) -> [NSView] {
    var views: [NSView] = []
    for (index, group) in groups.enumerated() {
      if index > 0 { views.append(barSeparator()) }
      for (item, symbol, label, tip) in group {
        // 带 ▾ 的本体 30 宽、▾ 14 宽（两半合起来 44，比一颗钮多 12）
        let carets = groups.flatMap { $0 }.map(\.0)
        let size: CGSize =
          switch item {
          case .output(.copy): CGSize(width: 28, height: 28)
          case .output(.save), .paste: CGSize(width: 30, height: 32)
          case .output(.recognize) where carets.contains(.recognizeMenu):
            CGSize(width: 30, height: 32)
          case .output(.translate) where carets.contains(.translateMenu):
            CGSize(width: 30, height: 32)
          case .saveMenu, .recognizeMenu, .translateMenu, .pasteMenu:
            CGSize(width: 14, height: 32)
          default: CGSize(width: 32, height: 32)
          }
        let button = barButton(
          NSImage(systemSymbolName: symbol, accessibilityDescription: label)!,
          tip: Self.shotKey(for: item) == nil ? tip : Self.tip(for: item, name: label),
          label: label, action: #selector(clicked(_:)), size: size)
        button.tag = buttons.count
        switch item {
        case .output(.copy):
          // 拷贝：28 pt 强调色实心圆 + 对勾（主按钮），不出悬停底
          button.showsHover = false
          button.layer?.backgroundColor = Style.Shot.accent.cgColor
          button.layer?.cornerRadius = 14
          button.contentTintColor = Style.Shot.onAccent
          button.symbolConfiguration = .init(pointSize: 13, weight: .bold)
        case .saveMenu, .recognizeMenu, .translateMenu, .pasteMenu:
          button.contentTintColor = Style.HUD.secondaryText
          button.symbolConfiguration = .init(pointSize: 9, weight: .semibold)
          // ▾ 排在它的本体后面：两半拼成一颗
          if let body = buttons.last?.button { views[views.count - 1] = body.join(button) }
          buttons.append((item, button))
          continue
        default:
          break
        }
        buttons.append((item, button))
        views.append(button)
      }
    }
    return views
  }

  func button(for item: Item) -> NSButton? { buttons.first { $0.item == item }?.button }

  /// 这颗按钮对应截图时的哪个快捷键（ShotKeys）；翻译、取消没有。纯函数，配单测
  static func shotKey(for item: Item) -> ShotKey? {
    switch item {
    case .tool(let tool): ShotKey(tool)
    case .undo: .undo
    case .redo: .redo
    case .output(.recognize): .recognize
    case .output(.pin): .pin
    case .output(.save): .save
    case .output(.copy): .copy
    case .saveMenu: .saveAs
    case .scroll: .scroll
    case .record: .record
    case .crop: .crop
    case .paste: .paste
    default: nil
    }
  }

  /// 有快捷键的按钮的悬停提示：名字 + 现在设的键（清除了只写名字）。拷贝写固定的 ↩；▾ 写存储和另存为两样、不带键
  /// （键在它弹出的菜单里）
  static func tip(for item: Item, name: String) -> String {
    switch item {
    case .scroll:
      ShotKey.scroll.label.map { String(localized: "长截图（\($0)，不带标注）") }
        ?? String(localized: "长截图（不带标注）")
    case .output(.save): ShotKey.save.tip(ScreenshotOutput.saveTitle)
    case .output(.copy): String(localized: "拷贝（↩）")
    case .saveMenu: String(localized: "\(ScreenshotOutput.saveTitle) / 另存为…")
    default: shotKey(for: item)?.tip(name) ?? name
    }
  }

  /// 等新快捷键的那颗钮里的粉底（setWaiting）
  private let waitingFill = CALayer()

  /// 等新快捷键的那颗钮（2026-11-06 用户：只在屏幕顶上提示不够明显）：钮里一块强调色的底，和悬停底、当前工具的底块同一个
  /// 形状（圆角 12，和栏的圆角同心），透明度 0.55 ↔ 0.22 呼吸（0.7 s 一来回；减弱动态效果时停在 0.4），图标照常在上面。
  /// 原来是钮外面一圈描边：和悬停的底叠成框里套框，呼吸到淡的那头粉色发灰（用户 2026-11-06 第二次截图）。nil 收掉，同一时刻只有一颗
  func setWaiting(_ item: Item?) {
    waitingFill.removeAllAnimations()
    waitingFill.removeFromSuperlayer()
    // 放在那颗钮所在那段栏的内容层里、按钮栈下面（同当前工具的底块 toolHighlight：那一层真机上看得到；挂在工具栏自己的
    // 图层上屏外截图画得出来、真机 macOS 27 上看不见，挂在按钮自己的图层里会被裁掉）
    guard let item, let button = button(for: item), let buttonLayer = button.layer else { return }
    let bar = button.isDescendant(of: tools) ? tools : outputs
    guard let layer = bar.effect.layer else { return }
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    waitingFill.frame = button.convert(button.bounds, to: bar.effect)
    // 拼成一颗的两半自己没有圆角（容器裁）；▾ 只有 14 宽，圆角不超过半宽
    waitingFill.cornerRadius = min(
      max(buttonLayer.cornerRadius, Style.Shot.toolRadius),
      min(button.bounds.width, button.bounds.height) / 2)
    waitingFill.cornerCurve = .continuous
    waitingFill.backgroundColor = Style.Shot.accent.cgColor
    waitingFill.opacity = Style.reduceMotion ? 0.4 : 0.55
    layer.insertSublayer(waitingFill, below: bar.stack.layer)
    CATransaction.commit()
    guard !Style.reduceMotion else { return }
    let pulse = CABasicAnimation(keyPath: "opacity")
    pulse.fromValue = 0.55
    pulse.toValue = 0.22
    pulse.duration = Style.Beat.pulse
    pulse.autoreverses = true
    pulse.repeatCount = .infinity
    pulse.timingFunction = CAMediaTimingFunction(name: .easeInEaseOut)
    waitingFill.add(pulse, forKey: "pulse")
  }

  /// 识字现在是哪种（Prefs.screenshotPicksText）：换图标和名字（「识字并拷贝」text.viewfinder / 「在图上选字」
  /// character.cursor.ibeam），悬停提示跟着重写。只有带 ▾ 的那颗换（长图标注里的识字照旧拷全部）
  func setPicksText(_ picksText: Bool) {
    if button(for: .recognizeMenu) != nil, let recognize = button(for: .output(.recognize)) {
      let name = picksText ? String(localized: "在图上选字") : String(localized: "识字并拷贝")
      recognize.image = NSImage(
        systemSymbolName: picksText ? "character.cursor.ibeam" : "text.viewfinder",
        accessibilityDescription: name)
      recognize.setAccessibilityLabel(name)
    }
    refreshTips()
  }

  /// 「贴进 App」现在贴进谁：换成它的图标和名字；nil = 还没贴过（或者都没开着），点了先选
  func setPasteTarget(name: String?, icon: NSImage?) {
    guard let paste = button(for: .paste) else { return }
    let label = name.map { String(localized: "拷贝并贴进 \($0)") } ?? ShotKey.paste.title
    if name != nil, let icon = icon?.copy() as? NSImage {
      icon.size = CGSize(width: 20, height: 20)
      paste.image = icon
    } else {
      paste.image = NSImage(
        systemSymbolName: ShotKey.paste.symbol, accessibilityDescription: label)
    }
    paste.setAccessibilityLabel(label)
    refreshTips()
  }

  /// 改了快捷键之后重写悬停提示（名字是按钮的旁白名）
  func refreshTips() {
    for (item, button) in buttons where Self.shotKey(for: item) != nil {
      button.toolTip = Self.tip(for: item, name: button.accessibilityLabel() ?? "")
    }
    grip?.toolTip = Self.gripTip
  }

  /// 把手的悬停提示：怎么拖、怎么回去，带上藏起工具栏的键（清除了就不写）
  static var gripTip: String {
    ShotKey.hideBars.label.map { String(localized: "拖动挪开，双击回到原位（\($0) 隐藏）") }
      ?? String(localized: "拖动挪开，双击回到原位")
  }

  /// 这一点（自身坐标）不在哪颗按钮上：把手、按钮之间、两头、分隔线——按住能拖动整条栏的地方（issue #65）
  func isBlank(at point: CGPoint) -> Bool {
    !buttons.contains {
      !$0.button.isHidden && $0.button.convert($0.button.bounds, to: self).contains(point)
    }
  }

  /// 右键落在有快捷键的按钮上交给 onRightClick；别处（间隙、翻译、取消）、没接的照旧往上交（遮罩：回到待选）
  override func rightMouseDown(with event: NSEvent) {
    let point = convert(event.locationInWindow, from: nil)
    guard let onRightClick,
      let hit = buttons.first(where: {
        !$0.button.isHidden && $0.button.convert($0.button.bounds, to: self).contains(point)
      }),
      Self.shotKey(for: hit.item) != nil
    else { return super.rightMouseDown(with: event) }
    onRightClick(hit.item)
  }

  /// 工具按钮在本视图里的位置（样式托盘锚在它下面）
  func toolButtonFrame(_ tool: Annotation.Tool) -> CGRect {
    guard let button = button(for: .tool(tool)) else { return .zero }
    return button.convert(button.bounds, to: self)
  }

  /// 当前工具的底块滑过去、图标换成强调色上的符号色（白，黄色这类亮色上是深色）；撤销 / 重做没得做时变灰。跟着鼠标移动一直在调，状态没变就不动
  /// picking：正在图上选字（识字钮染强调色，同裁剪钮开着）
  func update(
    tool: Annotation.Tool?, canUndo: Bool, canRedo: Bool, cropping: Bool = false,
    picking: Bool = false
  ) {
    if let state, state.tool == tool, state.canUndo == canUndo, state.canRedo == canRedo,
      state.cropping == cropping, state.picking == picking
    {
      return
    }
    let previous = state?.tool
    state = (tool, canUndo, canRedo, cropping, picking)
    for (item, button) in buttons {
      switch item {
      case .tool(let each):
        button.contentTintColor = each == tool ? Style.Shot.onAccent : Style.HUD.text
        button.showsHover = each != tool  // 强调色底块上不叠悬停底
      case .undo: button.isEnabled = canUndo
      case .redo: button.isEnabled = canRedo
      case .output(.copy), .saveMenu, .recognizeMenu, .translateMenu, .pasteMenu: break
      // 裁剪框开着：裁剪钮是强调色（同当前工具，只是不挪粉色底块）
      case .crop: button.contentTintColor = cropping ? Style.Shot.accent : Style.HUD.text
      case .output(.recognize):
        button.contentTintColor = picking ? Style.Shot.accent : Style.HUD.text
      default: button.contentTintColor = Style.HUD.text
      }
    }
    if tool != previous { moveHighlight(from: previous) }
  }

  /// 有 → 有：glide 滑过去；无 → 有：原地 pop；有 → 无：缩小淡出（0.12 s）
  private func moveHighlight(from previous: Annotation.Tool?) {
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    defer { CATransaction.commit() }
    let reduced = Style.reduceMotion
    let fromOpacity = toolHighlight.presentation()?.opacity ?? toolHighlight.opacity
    let fromScale = toolHighlight.presentation()?.value(forKeyPath: "transform.scale") ?? 1
    guard let tool = state?.tool, let button = button(for: .tool(tool)) else {
      guard previous != nil else { return }
      toolHighlight.opacity = 0
      toolHighlight.transform = CATransform3DMakeScale(0.6, 0.6, 1)
      let fade = CABasicAnimation(keyPath: "opacity")
      fade.fromValue = fromOpacity
      let shrink = CABasicAnimation(keyPath: "transform.scale")
      shrink.fromValue = reduced ? 0.6 : fromScale
      for animation in [fade, shrink] {
        animation.duration = Style.Beat.quick
        animation.timingFunction = CAMediaTimingFunction(name: .easeIn)
      }
      toolHighlight.add(fade, forKey: "fade")
      toolHighlight.add(shrink, forKey: "scale")
      return
    }
    let frame = button.convert(button.bounds, to: tools.effect)
    let from = toolHighlight.presentation()?.position ?? toolHighlight.position
    toolHighlight.position = CGPoint(x: frame.midX, y: frame.midY)
    toolHighlight.opacity = 1
    toolHighlight.transform = CATransform3DIdentity
    if previous == nil {
      toolHighlight.removeAnimation(forKey: "slide")
      // 减弱动态效果时 pop 退成 0.2 s easeInOut 淡入（§7）
      let fade =
        (reduced
          ? Style.Motion.pop.caAnimation(keyPath: "opacity", reduced: true) as? CABasicAnimation
          : nil) ?? CABasicAnimation(keyPath: "opacity")
      if !reduced {
        fade.duration = Style.fadeIn
        fade.timingFunction = CAMediaTimingFunction(name: .easeOut)
      }
      fade.fromValue = fromOpacity
      toolHighlight.add(fade, forKey: "fade")
      if !reduced,
        let pop = Style.Motion.pop.caAnimation(keyPath: "transform.scale", reduced: false)
          as? CABasicAnimation
      {
        pop.fromValue = 0.6
        toolHighlight.add(pop, forKey: "scale")
      } else {
        toolHighlight.removeAnimation(forKey: "scale")
      }
    } else if let slide = Style.Motion.glide.caAnimation(keyPath: "position") as? CABasicAnimation {
      // 连着点几个工具：接上还在滑的那一段的速度（设置焕新 B4）
      toolHighlight.addSpring(
        slide, forKey: "slide", from: NSValue(point: from),
        to: NSValue(point: toolHighlight.position))
    }
  }

  @objc private func clicked(_ sender: NSButton) { onClick(buttons[sender.tag].item) }
}

// MARK: - 录制条

/// 录屏框选调整时贴在选区旁的栏（截图主栏的位置，mac-whisker §6 截图「录屏」）：[GIF] ｜ [系统声音][麦克风][显示点按][显示按键] ｜
/// [取消][● 开始录制]（GIF 是 issue #73 加的：开着时声音那几颗变灰，见 applyToggles），按钮同主栏（32 × 32、悬停底、按下 0.90），开始是 28 pt 强调色实心圆 + 实心圆点（画法同主栏的
/// 拷贝钮；强调色选红时靠 ● / ■ 形状和停止分开）。四个开关（录屏第 4 批；显示按键是手测反馈第 2 批）开 = 图标染强调色
/// （同长截图自动滚动钮的开启态），关 = 换一个形状（斜杠 / 不带点击波纹 / 空心的键盘），不只靠颜色（石墨强调色比主文字色
/// 还暗）；换图走 .replace；点了就写偏好（记住上次，设置页不重复）并播报新状态，开录时 ScreenRecorder 读；每次长出来都按
/// 偏好重画（多屏时每块屏各一根，别的屏上点过的这根要跟上）。
/// 麦克风没问过授权时打开只记偏好：遮罩开着时系统授权框会被压在下面，按开始、遮罩收起后才问；显示按键要辅助功能授权，
/// 同样只记偏好，开录时没授权就这次不显示、开关弹回。摄像头（2026-12-19，录屏叠加摄像头）：点了出圆形小窗（RecordCamera，
/// SelectionView.syncCamera 摆），授权同麦克风
final class RecordBar: HUDBar {
  enum Item: CaseIterable {
    case gif, systemAudio, microphone, clicks, keys, camera, captions, cancel, start

    /// 前面那几个开关：边录边出字（转文字第 5 批，拍板 L1）只在添加了转文字插件、这台 Mac 支持时有
    static var toggles: [Item] {
      [.gif, .systemAudio, .microphone, .clicks, .keys, .camera]
        + (showsCaptions ? [.captions] : [])
    }

    /// GIF 开着时用不了的（GIF 没有声音）：变灰，自己记的值不动
    var needsSound: Bool { [.systemAudio, .microphone, .captions].contains(self) }

    static var showsCaptions: Bool { Feature.transcribe.isOn && Transcriber.isAvailable }
  }

  var onClick: (Item) -> Void = { _ in }
  /// 开关记在哪（SelectionView.styleDefaults：交互测试换成临时偏好域）；换了就按它重画开关
  var defaults: UserDefaults {
    didSet { applyToggles(animated: false) }
  }
  /// 栏上按顺序的钮（按钮的 tag 是这里的下标）
  private let items = Item.toggles + [.cancel, .start]
  /// 这次会用的麦克风（名字、是不是蓝牙）：第一次查要几十毫秒（实测约 70 ms），不在建栏、悬停、点击时查，提示要弹出 / 读屏时
  /// 才查，这一次框选里记住
  private lazy var input = Self.currentInput(defaults)

  /// 栏宽：按钮都是定宽的——左边 4 + GIF 32 + 分隔线 9（两边各 2）+ 五个开关 32（间距 2；有边录边出字时六个，多 34）
  /// + 分隔线 9（两边各 2）+ ✕ 32 + 4 + ● 28 + 右边 6，再加材质的内缩。录制 HUD 接在录制条的位置、右边线对着它的右边线时用
  /// （RecordingHUD.origin：那时录制条已经随遮罩收了）；单测锁住它和真的栏一样宽——往栏里加减钮要跟着改
  static var width: CGFloat { 300 + (Item.showsCaptions ? 34 : 0) + 2 * materialInset }

  /// 这次会用的麦克风（录制条、录音控制条待录时的麦克风开关共用；慢，见上）：设置 › 录制「麦克风」选的那个，没选、选的
  /// 不在了是系统默认的输入（第七轮体检 N8，原来一直写系统默认的）
  static func currentInput(_ defaults: UserDefaults) -> (name: String, bluetooth: Bool)? {
    ScreenRecorder.microphoneInUse(defaults).device.map {
      ($0.localizedName, isBluetooth($0.transportType))
    }
  }

  init(defaults: UserDefaults) {
    self.defaults = defaults
    super.init(radius: Style.Radius.panel, height: 40, fill: Style.HUD.barFill)
    let toggles = Item.toggles.map { item in
      let button = ToggleButton()
      button.target = self
      button.action = #selector(clicked(_:))
      button.describe = { [unowned self] in tip(for: item, device: true) }
      return button as BarButton
    }
    let cancel = barButton(
      NSImage(systemSymbolName: "xmark", accessibilityDescription: String(localized: "取消"))!,
      tip: String(localized: "取消（Esc）"), label: String(localized: "取消"),
      action: #selector(clicked(_:)), size: CGSize(width: 32, height: 32))
    let start = barButton(
      NSImage(
        systemSymbolName: "circle.fill", accessibilityDescription: String(localized: "开始录制"))!,
      tip: String(localized: "开始录制（↩）"), label: String(localized: "开始录制"),
      action: #selector(clicked(_:)),
      size: CGSize(width: 28, height: 28))
    start.showsHover = false
    start.layer?.backgroundColor = Style.Shot.accent.cgColor
    start.layer?.cornerRadius = 14
    start.contentTintColor = Style.Shot.onAccent
    start.symbolConfiguration = .init(pointSize: 10, weight: .bold)
    let buttons = toggles + [cancel, start]
    for (index, button) in buttons.enumerated() { button.tag = index }
    stack.edgeInsets.right = 6
    let views: [NSView] =
      [toggles[0], barSeparator()] + Array(toggles.dropFirst()) + [barSeparator(), cancel, start]
    install(views)
    stack.setCustomSpacing(4, after: cancel)
    applyToggles(animated: false)
    fit()
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  func button(for item: Item) -> NSButton? {
    items.firstIndex(of: item).flatMap { index in
      stack.arrangedSubviews.compactMap { $0 as? NSButton }.first { $0.tag == index }
    }
  }

  /// 长出来时按偏好重画开关：多屏时每块屏的遮罩各有一根录制条，在别的屏上点过的开关这根还不知道
  override func grow(_ show: Bool, from edge: Edge = .top, anchorX: CGFloat? = nil) {
    if show, !isShown { applyToggles(animated: false) }
    super.grow(show, from: edge, anchorX: anchorX)
  }

  /// 摄像头的偏好在别处改了（点了小窗的 ✕）：那颗开关跟上，带 .replace 过渡（只换它：没变的也放过渡会缩一下再弹回来）
  func refreshCamera() { applyToggles(animated: true, only: .camera) }

  /// 开关：写偏好、换图、播报新状态（不带设备名，不在点击路径上查设备）；也交给 onClick（点栏上的钮算点在 HUD 菜单外面、
  /// 先提交尺寸输入，同截图主栏）
  @objc private func clicked(_ sender: NSButton) {
    let item = items[sender.tag]
    if let key = Self.key(for: item) {
      defaults.set(!isOn(item), forKey: key)
      // GIF 换了：声音那几颗跟着变灰 / 变回来（它们的图没变，不走 .replace）
      applyToggles(animated: item != .gif, only: item == .gif ? nil : item)
      Island.announce("\(tip(for: item, device: false))")
    }
    onClick(item)
  }

  /// 开关自己记的值（GIF 开着时声音那几颗照这个画、只是变灰）；系统声音没存过 = 开（临时偏好域里没有注册域）
  private func isOn(_ item: Item) -> Bool {
    if item == .systemAudio {
      return defaults.object(forKey: Prefs.screenRecordSystemAudio) as? Bool ?? true
    }
    return Self.key(for: item).map(defaults.bool(forKey:)) ?? false
  }

  private static func key(for item: Item) -> String? {
    switch item {
    case .gif: Prefs.screenRecordGIF
    case .systemAudio: Prefs.screenRecordSystemAudio
    case .microphone: Prefs.screenRecordMicrophone
    case .clicks: Prefs.screenRecordShowsClicks
    case .keys: Prefs.screenRecordShowsKeys
    case .camera: Prefs.screenRecordCamera
    case .captions: Prefs.transcribeLive
    case .cancel, .start: nil
    }
  }

  /// 开关的样子：符号（开 / 关形状不同）、强调色 / 主文字色；GIF 开着时声音那几颗变灰（禁用 0.35）。提示和旁白名字由
  /// ToggleButton 要显示时现算（describe）
  private func applyToggles(animated: Bool, only: Item? = nil) {
    let gif = isOn(.gif)
    for item in Item.toggles where only == nil || only == item {
      guard let button = button(for: item) as? ToggleButton else { continue }
      let on = isOn(item)
      button.isEnabled = !(gif && item.needsSound)
      if item == .gif {
        button.show(Self.gifBadge(filled: on), on: on)
        continue
      }
      let symbol =
        switch item {
        case .systemAudio: on ? "speaker.wave.2.fill" : "speaker.slash.fill"
        case .microphone: on ? "mic.fill" : "mic.slash.fill"
        case .keys: on ? "keyboard.fill" : "keyboard"
        case .camera: on ? "video.fill" : "video.slash.fill"
        case .captions: on ? "captions.bubble.fill" : "captions.bubble"
        default: on ? "cursorarrow.click.2" : "cursorarrow"
        }
      button.show(symbol, on: on, animated: animated)
    }
  }

  /// 「系统声音：开」「麦克风：开（MacBook Air 麦克风）」「显示点按：关」「显示按键：开」+ 提醒。device：查系统当前输入设备
  /// （写设备名、蓝牙提示）。GIF 开着时声音那几颗只说「GIF 没有声音」
  private func tip(for item: Item, device: Bool) -> String {
    let on = isOn(item)
    if item.needsSound, isOn(.gif) { return String(localized: "GIF 没有声音") }
    switch item {
    case .gif:
      return on ? String(localized: "录成 GIF：开\n不带声音，最长 1 分钟") : String(localized: "录成 GIF：关")
    case .systemAudio: return on ? String(localized: "系统声音：开") : String(localized: "系统声音：关")
    case .microphone:
      let input = device ? input : nil
      return Self.microphoneTip(on: on, device: input?.name, bluetooth: input?.bluetooth ?? false)
    case .keys:
      return Self.keysTip(
        on: on, shortcutsOnly: defaults.bool(forKey: Prefs.screenRecordKeysShortcutsOnly))
    case .camera: return Self.cameraTip(on: on)
    case .captions:
      return on
        ? String(localized: "边录边出字：开\n录完就是文字稿，存在录屏旁边") : String(localized: "边录边出字：关")
    default: return on ? String(localized: "显示点按：开") : String(localized: "显示点按：关")
    }
  }

  /// GIF 开关的图（模板图，ToggleButton 按开关染色）：圆角框里写「GIF」，关 = 空心框、开 = 实心块镂出字——两态换形状，
  /// 不只换颜色（同别的开关）。画图闭包在绘制时才跑（不保证在主 actor 上），只用传进去的值
  static func gifBadge(filled: Bool) -> NSImage {
    let image = NSImage(size: NSSize(width: 24, height: 16), flipped: false) { rect in
      let box = NSBezierPath(roundedRect: rect.insetBy(dx: 1, dy: 1), xRadius: 4, yRadius: 4)
      let base = NSFont.systemFont(ofSize: 9, weight: .heavy)
      let font =
        base.fontDescriptor.withDesign(.rounded).flatMap { NSFont(descriptor: $0, size: 9) } ?? base
      let text = NSAttributedString(
        string: "GIF", attributes: [.font: font, .foregroundColor: NSColor.black])
      let size = text.size()
      let origin = NSPoint(x: rect.midX - size.width / 2, y: rect.midY - size.height / 2 + 0.5)
      NSColor.black.set()
      if filled {
        box.fill()
        NSGraphicsContext.current?.compositingOperation = .destinationOut
      } else {
        box.lineWidth = 1.5
        box.stroke()
      }
      text.draw(at: origin)
      return true
    }
    image.isTemplate = true
    return image
  }

  /// 显示按键开关的提示（纯函数，配单测）：开着时提醒一句——按下的键都会进画面（不承诺密码不会显示：终端里输的密码
  /// 这类不一定走系统的安全输入）；设置里选了只显示快捷键时打字本来就不进画面，不用提密码，说明显示的是什么
  nonisolated static func keysTip(on: Bool, shortcutsOnly: Bool = false) -> String {
    guard on else { return String(localized: "显示按键：关") }
    return shortcutsOnly
      ? String(localized: "显示按键：开\n只显示快捷键，打字不进画面")
      : String(localized: "显示按键：开\n按下的键会录进画面，要输密码先关掉")
  }

  /// 摄像头开关的提示（纯函数）：开着时第二行说小窗能拖、在录制区域里的部分才录得进去（拖出选区就不进画面了）
  nonisolated static func cameraTip(on: Bool) -> String {
    on ? String(localized: "摄像头：开\n小窗能拖动，在录制区域里的部分会录进画面") : String(localized: "摄像头：关")
  }

  /// 麦克风开关的提示（纯函数，配单测）：开时带设备名；当前输入是蓝牙时（开关两态都）再加一句，免得打开了才发现音质变差
  nonisolated static func microphoneTip(on: Bool, device: String?, bluetooth: Bool) -> String {
    let state =
      !on
      ? String(localized: "麦克风：关")
      : device.map { String(localized: "麦克风：开（\($0)）") } ?? String(localized: "麦克风：开")
    return bluetooth ? state + "\n" + String(localized: "蓝牙耳机麦克风会变成通话音质") : state
  }

  /// AVCaptureDevice.transportType 是不是蓝牙（CoreAudio 的 kAudioDeviceTransportTypeBluetooth 'blue'、
  /// kAudioDeviceTransportTypeBluetoothLE 'blea'；不为两个常量引入 CoreAudio）
  nonisolated static func isBluetooth(_ transportType: Int32) -> Bool {
    [0x626C_7565, 0x626C_6561].contains(UInt32(bitPattern: transportType))
  }
}

/// 录制条的开关钮：符号放在按钮里的图像视图上（NSButton 换图没有符号过渡），换图走 .replace（减弱动态效果时直接换）；
/// 开 = 强调色（分层画）、关 = 主文字色（**单色画**：带斜杠的符号分层画时斜杠是主色、图标本身成了次级的灰，实测只有
/// 一半亮，和不带斜杠的光标、键盘不一样亮；mac-whisker §3「图标」的例外）。提示和旁白名字每次现算（麦克风要查当前输入
/// 设备）：提示走系统的懒提示（addToolTip + NSViewToolTipOwner），真要弹出时才问 describe，悬停出底的路径上不查设备
final class ToggleButton: BarButton, NSViewToolTipOwner {
  var describe: () -> String = { "" }
  private let symbol = PassiveImageView()
  private static let base = NSImage.SymbolConfiguration(pointSize: 15, weight: .medium)

  init() {
    // 一开始就是最终尺寸：图像视图按自动缩放掩码跟着按钮，从 0 × 0 长到 32 × 32 会被多撑出 32（图歪到右上角）
    super.init(frame: CGRect(x: 0, y: 0, width: 32, height: 32))
    title = ""
    imagePosition = .noImage
    isBordered = false
    refusesFirstResponder = true
    symbol.imageScaling = .scaleNone
    symbol.frame = bounds
    symbol.autoresizingMask = [.width, .height]
    addSubview(symbol)
    widthAnchor.constraint(equalToConstant: 32).isActive = true
    heightAnchor.constraint(equalToConstant: 32).isActive = true
    addToolTip(bounds, owner: self, userData: nil)  // 视图对 owner 是弱引用
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  /// 画好的图（录制条的 GIF：不是符号，没有 .replace 过渡；开关两态本来就是两张不同形状的图）
  func show(_ image: NSImage, on: Bool) {
    symbol.image = image
    symbol.contentTintColor = on ? Style.Shot.accent : Style.HUD.text
  }

  func show(_ name: String, on: Bool, animated: Bool) {
    guard let next = NSImage(systemSymbolName: name, accessibilityDescription: nil) else { return }
    symbol.symbolConfiguration = Self.base.applying(
      on ? .preferringHierarchical() : .preferringMonochrome())
    if animated, !Style.reduceMotion, symbol.image != nil {
      symbol.setSymbolImage(next, contentTransition: .replace)
    } else {
      symbol.image = next
    }
    symbol.contentTintColor = on ? Style.Shot.accent : Style.HUD.text
  }

  func view(
    _ view: NSView, stringForToolTip tag: NSView.ToolTipTag, point: NSPoint,
    userData data: UnsafeMutableRawPointer?
  ) -> String { describe() }

  override func accessibilityLabel() -> String? { describe() }
}

/// 工具栏最左头的把手（issue #65）：两列三行小圆点，告诉人这条栏拖得动。它不接按下（不重写 mouseDown）：按下顺着响应链
/// 落到遮罩，SelectionView 当作按在栏的空白处、开始拖。拖不了的人用 H 藏起工具栏，所以不进旁白
final class BarGrip: NSView {
  override init(frame: NSRect) {
    super.init(frame: frame)
    wantsLayer = true
    setAccessibilityElement(false)
    // 点 2 × 2，列距 / 行距 4（圆心）：6 × 10 的一小块，竖直居中、横向在 10 宽里居中
    for column in 0..<2 {
      for row in 0..<3 {
        let dot = CALayer()
        dot.frame = CGRect(
          x: 2 + CGFloat(column) * 4, y: 11 + CGFloat(row) * 4, width: 2, height: 2)
        dot.cornerRadius = 1
        dot.backgroundColor = Style.HUD.tertiaryText.cgColor
        layer?.addSublayer(dot)
      }
    }
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override var intrinsicContentSize: NSSize { NSSize(width: 10, height: 32) }
  /// 遮罩不是 key 的那块屏上也一按就拖（同栏上的按钮）
  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}

/// 只显示、不接鼠标的图像视图：点击落到外面的按钮上
final class PassiveImageView: NSImageView {
  override func hitTest(_ point: NSPoint) -> NSView? { nil }
}

// MARK: - 样式托盘

final class StyleBar: HUDBar {
  var onColor: (Annotation.Palette) -> Void = { _ in }
  var onWeight: (Annotation.Weight) -> Void = { _ in }
  var onOption: (Int) -> Void = { _ in }
  /// 「虚线」「点线」开 / 关（矩形、椭圆、箭头、直线）；给的是不是点线那颗
  var onDash: (Bool) -> Void = { _ in }
  /// 「更多样式」（任意颜色、不透明度、粗细）：调用方在这颗钮旁弹出 StylePanel（同字号菜单，归调用方管）
  var onMore: (NSView) -> Void = { _ in }
  /// 文字的 A− / A+：往小 / 往大换一档字号（Style.stepped）
  var onFontStep: (Int) -> Void = { _ in }
  /// 点了字号的数字：调用方在这颗钮旁弹出档位菜单（HUD 菜单归调用方管：同时最多开一个、Esc 先收它）
  var onFontMenu: (NSView) -> Void = { _ in }
  /// 选中序号时编号的 − / +（拍板 O2）
  var onNumber: (Int) -> Void = { _ in }
  /// 打码托盘上的「自动」：找出手机号、邮箱、密钥这些自动打码（拍板 C5）
  var onAutoRedact: () -> Void = {}
  /// 色点最后的吸管：调用方进入取色（拍板 O10）
  var onEyedropper: () -> Void = {}
  /// 按当前工具排好内容后的尺寸；位置由 SelectionView 定（move）
  private(set) var preferredSize = CGSize.zero
  private var tool: Annotation.Tool?
  private var number: Int?
  /// 现在排着的那个取色点（吸管取过色才有）：换了颜色要重排
  private var custom: Int?
  private var style: Annotation.Style?
  private var colors: [Swatch] = []
  private var weights: [Swatch] = []
  private var options: [BarButton] = []
  /// 「虚线」（tag 0）「点线」（tag 1）
  private var dashes: [BarButton] = []
  private var more: BarButton?
  /// 文字托盘里的字号数字、选中序号时的编号（只改字，不重排）
  private var sizeValue: BarButton?
  private var numberValue: NSTextField?

  /// 托盘高（工具栏放哪时要给它留地方）
  static let height: CGFloat = 34

  init() {
    super.init(radius: Style.Radius.card, height: Self.height, fill: Style.HUD.barFill)
    stack.edgeInsets = NSEdgeInsets(top: 0, left: 6, bottom: 0, right: 6)
    // 先给个尺寸：零宽的材质和 stack 的最小宽度约束冲突（第一次 move 前就会排一次版）
    frame.size = CGSize(width: 100, height: Self.height)
    applyGeometry()
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  /// 换了工具就重排内容（色点只给有颜色的工具、三档或字号、选项分段、选中序号时的编号），样式变了只改选中状态（色点 pop）。
  /// number：选中的是序号时它的编号（托盘多一段「编号 − n +」）；别的 nil
  func update(tool: Annotation.Tool, style: Annotation.Style, number: Int? = nil) {
    if tool != self.tool || (number == nil) != (self.number == nil)
      || (style.custom == nil) != (custom == nil)
    {
      rebuild(for: tool, numbered: number != nil, custom: style.custom)
      self.tool = tool
      self.custom = style.custom
      self.style = nil
    }
    // 换了取的颜色（拖着「更多样式」的滑杆）：只换那一颗的颜色，不重排整条托盘
    if let next = style.custom, next != custom, let swatch = colors.last {
      swatch.fill = Annotation.Palette.srgb(next)
      swatch.name = Self.customName(next)
      custom = next
    }
    self.number = number
    numberValue?.stringValue = number.map(String.init) ?? ""
    guard style != self.style else { return }
    if let sizeValue {
      Self.setValue(sizeValue, Self.sizeText(style.textSize))
      sizeValue.setAccessibilityValue(Self.sizeText(style.textSize))
    }
    let animated = self.style != nil
    self.style = style
    // 取过色时亮的是取色点（tag -1），预设色都不亮
    for swatch in colors {
      swatch.setChosen(
        style.custom == nil ? swatch.tag == style.color.rawValue : swatch.tag == -1,
        animated: animated)
    }
    // 序号拖角改过大小时三档都不亮；打码涂黑时三档灰掉（不藏：托盘不变宽，选项不从鼠标下面跑开）
    for swatch in weights {
      swatch.setChosen(
        style.diameter == nil && style.width == nil && swatch.tag == style.weight.rawValue,
        animated: animated)
      swatch.isEnabled = !tool.blacksOut(style)
    }
    for button in options { Self.mark(button, on: button.tag == style.option) }
    for dash in dashes {
      // 不透明的矩形、椭圆画不出虚线：灰掉、不藏（同打码涂黑时的三档）
      dash.isEnabled = tool.canDash(style)
      let on = (dash.tag == 1 ? style.dotted : style.dashed) == true
      Self.mark(dash, on: on)
      dash.setAccessibilityValue(on ? 1 : 0)
    }
  }

  private func rebuild(for tool: Annotation.Tool, numbered: Bool, custom: Int?) {
    for view in stack.arrangedSubviews { view.removeFromSuperview() }
    sizeValue = nil
    numberValue = nil
    colors =
      tool.hasColor
      ? Annotation.Palette.allCases.map { color in
        let swatch = Swatch(
          fill: color.color, diameter: 14, outlined: true, label: color.title)
        swatch.tag = color.rawValue
        swatch.target = self
        swatch.action = #selector(pickColor(_:))
        return swatch
      } : []
    if tool.hasColor, let custom {
      let swatch = Swatch(
        fill: Annotation.Palette.srgb(custom), diameter: 14, outlined: true,
        label: Self.customName(custom))
      swatch.tag = -1  // 已经在用它：点了不做事
      colors.append(swatch)
    }
    // 文字不出三档，换成字号：「A− 20 A+」（拍板 A1）
    weights = (tool == .text ? [] : tool.weightTitles).enumerated().map { index, title in
      let swatch = Swatch(
        fill: Style.HUD.text, diameter: [4, 7, 10][index], outlined: false,
        label: title)
      swatch.tag = index
      swatch.target = self
      swatch.action = #selector(pickWeight(_:))
      return swatch
    }
    var views: [NSView] = colors
    if tool.hasColor {
      // 吸管：从截图里取一个颜色（拍板 O10）
      views.append(
        iconButton(
          "eyedropper", String(localized: "吸管取色"), tip: String(localized: "吸管：从截图里取一个颜色"),
          #selector(eyedropper)))
      let more = iconButton(
        "slider.horizontal.3", StylePanel.menuLabel,
        tip: tool.widthRange == nil
          ? String(localized: "更多样式：任意颜色、不透明度") : String(localized: "更多样式：任意颜色、不透明度、粗细"),
        #selector(openMore(_:)))
      self.more = more
      views.append(more)
    } else {
      more = nil
    }
    if !colors.isEmpty { views.append(barSeparator()) }
    views += weights
    if tool == .text {
      let value = Self.chipButton(
        Self.sizeText(Annotation.Style().textSize), target: self,
        action: #selector(openFontMenu(_:)),
        label: String(localized: "字号"))
      value.toolTip = String(localized: "选择字号")
      sizeValue = value
      views.append(
        Self.chip([
          Self.chipButton(
            "A−", target: self, action: #selector(smallerFont), label: String(localized: "缩小字号")),
          value,
          Self.chipButton(
            "A+", target: self, action: #selector(largerFont), label: String(localized: "放大字号")),
        ]))
    }
    if numbered {
      let value = NSTextField(labelWithString: "")
      value.font = .monospacedDigitSystemFont(ofSize: 12, weight: .medium)
      value.textColor = Style.HUD.text
      value.alignment = .center
      value.widthAnchor.constraint(equalToConstant: 26).isActive = true
      value.setAccessibilityLabel(String(localized: "编号"))
      numberValue = value
      let chip = Self.chip([
        Self.chipButton(
          "−", target: self, action: #selector(lowerNumber), label: String(localized: "编号减一")),
        value,
        Self.chipButton(
          "+", target: self, action: #selector(raiseNumber), label: String(localized: "编号加一")),
      ])
      chip.toolTip = String(localized: "改这个序号的编号")
      views += [barSeparator(), chip]
    }
    options = tool.optionOrder.map { index in
      let button = option(tool.optionTitles[index], #selector(pickOption(_:)))
      button.tag = index
      return button
    }
    // 轨道高 26（选项 22 + 上下各 2）、圆角 control 6，里面的选项内缩 2、圆角 mini 4（同心）
    if !options.isEmpty { views += [barSeparator(), Self.chip(options)] }
    dashes =
      tool.hasDash
      ? [String(localized: "虚线"), String(localized: "点线")].enumerated().map { index, title in
        let button = option(title, #selector(toggleDash(_:)))
        button.tag = index
        button.setAccessibilityRole(.checkBox)
        return button
      } : []
    if !dashes.isEmpty { views += [barSeparator(), Self.chip(dashes)] }
    // 一个动作，放最后（拍板 C5）
    if tool == .mosaic {
      let auto = Self.chip([
        Self.chipButton(
          String(localized: "自动"), target: self, action: #selector(autoRedact),
          label: String(localized: "自动打码"))
      ])
      auto.toolTip = String(localized: "找出手机号、邮箱、银行卡号、身份证号和密钥，自动打码")
      views += [barSeparator(), auto]
    }
    views.forEach(stack.addArrangedSubview)
    preferredSize = CGSize(
      width: ceil(stack.fittingSize.width + 2 * Self.materialInset), height: Self.height)
  }

  private static func customName(_ rgb: Int) -> String {
    let hex = String(format: "#%06X", rgb)
    return String(localized: "取的颜色 \(hex)")
  }

  /// 色点后面的符号钮：吸管、更多样式
  private func iconButton(_ symbol: String, _ label: String, tip: String, _ action: Selector)
    -> BarButton
  {
    let button = BarButton(
      image: NSImage(systemSymbolName: symbol, accessibilityDescription: label)!, target: self,
      action: action)
    button.isBordered = false
    button.refusesFirstResponder = true
    button.layer?.cornerRadius = Style.Radius.mini
    button.contentTintColor = Style.HUD.text
    button.symbolConfiguration = .init(pointSize: 12, weight: .medium)
    button.toolTip = tip
    button.widthAnchor.constraint(equalToConstant: 26).isActive = true
    button.heightAnchor.constraint(equalToConstant: 26).isActive = true
    return button
  }

  /// 选项分段里的一颗、「虚线」「点线」
  private func option(_ title: String, _ action: Selector) -> BarButton {
    let button = BarButton(title: title, target: self, action: action)
    button.isBordered = false
    button.refusesFirstResponder = true
    button.showsHover = false
    button.setAccessibilityLabel(title)
    button.layer?.cornerRadius = Style.Radius.mini
    Self.mark(button, on: false)
    let width = ceil(button.attributedTitle.size().width) + 16
    button.widthAnchor.constraint(equalToConstant: width).isActive = true
    button.heightAnchor.constraint(equalToConstant: 22).isActive = true
    return button
  }

  /// 字号、编号那一段：同选项分段的轨道（高 26、圆角 control 6，内缩 2）
  private static func chip(_ views: [NSView]) -> NSStackView {
    let chip = NSStackView(views: views)
    chip.spacing = 0
    chip.edgeInsets = NSEdgeInsets(top: 2, left: 2, bottom: 2, right: 2)
    chip.wantsLayer = true
    chip.layer?.backgroundColor = Style.HUD.chipFill.cgColor
    chip.layer?.cornerRadius = Style.Radius.control
    chip.layer?.cornerCurve = .continuous
    return chip
  }

  /// 轨道里的一颗字钮（高 22、圆角 mini 4，悬停出底）
  private static func chipButton(
    _ title: String, target: AnyObject, action: Selector, label: String
  )
    -> BarButton
  {
    let button = BarButton(title: title, target: target, action: action)
    button.isBordered = false
    button.refusesFirstResponder = true
    button.layer?.cornerRadius = Style.Radius.mini
    button.setAccessibilityLabel(label)
    setValue(button, title)
    button.widthAnchor.constraint(greaterThanOrEqualToConstant: 26).isActive = true
    button.heightAnchor.constraint(equalToConstant: 22).isActive = true
    return button
  }

  private static func setValue(_ button: NSButton, _ title: String) {
    button.attributedTitle = NSAttributedString(
      string: title,
      attributes: [
        .font: NSFont.monospacedDigitSystemFont(ofSize: 12, weight: .medium),
        .foregroundColor: Style.HUD.text,
      ])
  }

  /// 字号的写法：整数不带小数
  static func sizeText(_ size: CGFloat) -> String {
    size.rounded() == size ? String(Int(size)) : String(format: "%.1f", size)
  }

  /// 选项分段：选中 HUD 选中底 + 主文字色，其余次文字色
  private static func mark(_ button: NSButton, on: Bool) {
    button.attributedTitle = NSAttributedString(
      string: button.title,
      attributes: [
        .font: NSFont.systemFont(ofSize: 12, weight: .medium),
        .foregroundColor: on ? Style.HUD.text : Style.HUD.barSecondaryText,
      ])
    button.layer?.backgroundColor = on ? Style.HUD.selectedFill.cgColor : nil
  }

  /// 从 anchorX（自身坐标，工具按钮的中线）靠栏那一侧长出来
  func setShown(_ show: Bool, anchorX: CGFloat = 0, growingFrom edge: Edge = .top) {
    setShown(
      show, anchor: CGPoint(x: anchorX, y: edge == .top ? bounds.height : 0),
      rise: edge == .top ? 6 : -6, scale: 0.9, delay: 0.04, bounce: 0.18)
  }

  /// 换工具时位置和宽度 settle 滑过去：模型值直接设成终点，图层从屏幕上现在的样子出发（材质跟着裁，内容已经是新的）。
  /// 取 presentation：同一轮里连改两次（选中标注的工具 → 当前工具）、上一段还没滑完又换工具，都不会先跳到旧终点
  func move(to target: CGRect, animated: Bool) {
    guard target != frame else { return }
    let shown = layer?.presentation()
    let old = CGRect(
      origin: shown?.position ?? frame.origin, size: shown?.bounds.size ?? frame.size)
    let oldShadow = shown?.shadowPath ?? layer?.shadowPath
    frame = target
    applyGeometry()
    layoutSubtreeIfNeeded()
    guard animated, !Style.reduceMotion, let layer, let inner = material.layer else { return }
    let inset = Self.materialInset * 2
    let changes: [(CALayer, String, Any?)] = [
      (layer, "position", NSValue(point: old.origin)),
      (layer, "bounds", NSValue(rect: CGRect(origin: .zero, size: old.size))),
      (layer, "shadowPath", oldShadow),
      (
        inner, "bounds",
        NSValue(rect: CGRect(x: 0, y: 0, width: old.width - inset, height: old.height - inset))
      ),
    ]
    for (owner, key, from) in changes {
      guard let slide = Style.Motion.settle.caAnimation(keyPath: key) as? CABasicAnimation else {
        continue
      }
      // 上一段还没滑完又换工具：位置、大小接上速度（设置焕新 B4）；阴影的路径拿不到速度，照旧从现在的样子起步
      if let from, let to = owner.value(forKeyPath: key) {
        owner.addSpring(slide, forKey: "settle.\(key)", from: from, to: to)
      } else {
        slide.fromValue = from
        owner.add(slide, forKey: "settle.\(key)")
      }
    }
  }

  @objc private func pickColor(_ sender: NSButton) {
    onColor(Annotation.Palette(rawValue: sender.tag)!)
  }

  @objc private func pickWeight(_ sender: NSButton) {
    onWeight(Annotation.Weight(rawValue: sender.tag)!)
  }

  @objc private func pickOption(_ sender: NSButton) { onOption(sender.tag) }
  @objc private func toggleDash(_ sender: NSButton) { onDash(sender.tag == 1) }
  @objc private func openMore(_ sender: NSButton) { onMore(sender) }
  @objc private func smallerFont() { onFontStep(-1) }
  @objc private func largerFont() { onFontStep(1) }
  @objc private func openFontMenu(_ sender: NSButton) { onFontMenu(sender) }
  /// 点在会弹菜单的钮上（字号的数字、「更多样式」；point：父视图坐标）：开着的菜单交给它自己收起 / 换（长图标注遮罩用）
  func opensMenu(at point: CGPoint) -> Bool {
    guard let superview else { return false }
    return [sizeValue, more].contains {
      $0.map { $0.convert($0.bounds, to: superview).contains(point) } ?? false
    }
  }

  @objc private func autoRedact() { onAutoRedact() }
  @objc private func eyedropper() { onEyedropper() }
  @objc private func lowerNumber() { onNumber(-1) }
  @objc private func raiseNumber() { onNumber(1) }
}

extension HUDMenu {
  /// 字号的档位菜单（勾着现在的字号），选了调 pick
  static func fontSizes(current: CGFloat, pick: @escaping (CGFloat) -> Void) -> HUDMenu {
    HUDMenu(
      Annotation.Style.fontSizes.map { size in
        Entry(title: "\(StyleBar.sizeText(size)) pt", checked: size == current) { pick(size) }
      }, label: fontMenuLabel)
  }

  static var fontMenuLabel: String { String(localized: "字号") }
}

/// 托盘里的色点 / 粗细点：选中时外圈 2 pt 品牌粉环（离点 2 pt）、整体放大 1.1（pop）。
/// 环用圆角 + 描边的普通图层：自己加的 CAShapeLayer 不继承屏幕的 contentsScale，Retina 上发糊
private final class Swatch: BarButton {
  private let body = CALayer()
  private let ring = CALayer()
  private let dot = CALayer()
  private var chosen = false

  var fill: NSColor {
    didSet {
      CATransaction.begin()
      CATransaction.setDisableActions(true)
      dot.backgroundColor = fill.cgColor
      CATransaction.commit()
    }
  }

  var name: String {
    didSet {
      toolTip = name
      setAccessibilityLabel(name)
    }
  }

  init(fill: NSColor, diameter: CGFloat, outlined: Bool, label: String) {
    self.fill = fill
    name = label
    super.init(frame: CGRect(x: 0, y: 0, width: 26, height: 26))
    title = ""
    imagePosition = .noImage
    isBordered = false
    refusesFirstResponder = true
    showsHover = false
    toolTip = label
    setAccessibilityLabel(label)
    widthAnchor.constraint(equalToConstant: 26).isActive = true
    heightAnchor.constraint(equalToConstant: 26).isActive = true
    dot.frame = CGRect(
      x: 13 - diameter / 2, y: 13 - diameter / 2, width: diameter, height: diameter)
    dot.cornerRadius = diameter / 2
    dot.backgroundColor = fill.cgColor
    if outlined {  // 黑色在深色栏上也看得见
      dot.borderWidth = 0.5
      dot.borderColor = Style.HUD.swatchStroke.cgColor
    }
    let ringSide = diameter + 8
    ring.frame = CGRect(
      x: 13 - ringSide / 2, y: 13 - ringSide / 2, width: ringSide, height: ringSide)
    ring.cornerRadius = ringSide / 2
    ring.borderColor = Style.Shot.accent.cgColor
    ring.borderWidth = 2
    ring.opacity = 0
    body.frame = CGRect(x: 0, y: 0, width: 26, height: 26)
    body.addSublayer(dot)
    body.addSublayer(ring)
    layer?.addSublayer(body)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  func setChosen(_ on: Bool, animated: Bool) {
    guard on != chosen else { return }
    chosen = on
    CATransaction.begin()
    CATransaction.setDisableActions(true)
    defer { CATransaction.commit() }
    let fromScale = body.presentation()?.value(forKeyPath: "transform.scale") ?? 1
    body.transform = on ? CATransform3DMakeScale(1.1, 1.1, 1) : CATransform3DIdentity
    ring.opacity = on ? 1 : 0
    guard animated, !Style.reduceMotion,
      let pop = Style.Motion.pop.caAnimation(keyPath: "transform.scale", reduced: false)
        as? CABasicAnimation
    else { return }
    pop.fromValue = fromScale
    body.add(pop, forKey: "pop")
    let fade = CABasicAnimation(keyPath: "opacity")
    fade.fromValue = on ? 0 : 1
    fade.duration = Style.fadeIn
    ring.add(fade, forKey: "fade")
  }
}

// MARK: - HUD 菜单

/// 遮罩里的 HUD 弹出菜单：锚点下方 6 pt（放不下放上方），snap 从锚点那侧放大出来；点了一项先收起再执行。
/// 调用方（SelectionView）同时最多开一个，Esc、点外面都先收它。旁白里是一组按钮（label 是组名），勾着的那项值是「已选中」
class HUDMenu: HUDBar {
  struct Entry {
    let title: String
    var key: String? = nil
    var checked = false
    var icon: NSImage? = nil
    let action: () -> Void
  }

  var onDismiss: () -> Void = {}
  private static let rowHeight: CGFloat = 28

  /// 空的一块（StylePanel 往 effect 里摆自己的东西）
  init(size: CGSize, label: String) {
    super.init(radius: Style.Radius.card, height: size.height)
    frame.size = size
    applyGeometry()
    setAccessibilityElement(true)
    setAccessibilityRole(.group)
    setAccessibilityLabel(label)
  }

  convenience init(_ entries: [Entry], label: String) {
    let checks = entries.contains { $0.checked }
    let rows = entries.map { HUDMenuRow($0, checkColumn: checks) }
    let width = max(130, rows.map(\.fittingWidth).max() ?? 0)
    let height = CGFloat(rows.count) * Self.rowHeight + 8
    self.init(size: CGSize(width: width + 8, height: height), label: label)
    // 按材质的高排（26 的 effect 是玻璃的 contentView，要等 Auto Layout 跑过才有尺寸；材质的 frame 刚设好）；
    // 四边离栏边 4：15 的材质已内缩 0.5
    let pad = 4 - Self.materialInset
    for (index, row) in rows.enumerated() {
      row.frame = CGRect(
        x: pad, y: material.frame.height - pad - CGFloat(index + 1) * Self.rowHeight,
        width: width, height: Self.rowHeight)
      let action = entries[index].action
      row.onPick = { [weak self] in
        self?.dismiss()
        action()
      }
      effect.addSubview(row)
    }
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  /// 行之间的边距不往下漏给遮罩（否则会当成点在外面）
  override func mouseDown(with event: NSEvent) {}
  override func rightMouseDown(with event: NSEvent) {}

  /// anchor：view 坐标里的锚点矩形（按钮）
  func present(in view: NSView, anchor: CGRect) {
    let size = frame.size
    let area = view.bounds
    let below = anchor.minY - 6 - size.height >= area.minY + 6
    frame.origin = CGPoint(
      x: max(area.minX + 6, min(anchor.minX, area.maxX - size.width - 6)),
      // 上下都放不下的长菜单（语言）夹在屏里，盖住一点锚点
      y: below
        ? anchor.minY - 6 - size.height
        : max(area.minY + 6, min(anchor.maxY + 6, area.maxY - 6 - size.height)))
    view.addSubview(self)
    setShown(
      true,
      anchor: CGPoint(
        x: min(max(anchor.midX - frame.minX, 0), size.width), y: below ? size.height : 0),
      rise: 0, scale: 0.94, curve: .snap)
  }

  func dismiss() {
    guard superview != nil else { return }
    removeFromSuperview()
    onDismiss()
  }
}

/// 菜单的一行：高 28、圆角 6 的悬停底；左边可选的粉色 ✓，右边键帽
private final class HUDMenuRow: NSView {
  var onPick: () -> Void = {}
  let fittingWidth: CGFloat
  private let entry: HUDMenu.Entry
  private let checkColumn: Bool
  private let title: NSAttributedString
  private let key: NSAttributedString?
  private var hovering = false {
    didSet { if hovering != oldValue { needsDisplay = true } }
  }

  init(_ entry: HUDMenu.Entry, checkColumn: Bool) {
    self.entry = entry
    self.checkColumn = checkColumn
    title = NSAttributedString(
      string: entry.title,
      attributes: [.font: NSFont.systemFont(ofSize: 13), .foregroundColor: Style.HUD.text])
    key = entry.key.map {
      NSAttributedString(
        string: $0,
        attributes: [.font: Style.HUD.keyFont, .foregroundColor: Style.HUD.secondaryText])
    }
    fittingWidth =
      ceil(
        9 + (checkColumn ? 14 : 0) + (entry.icon == nil ? 0 : 22) + title.size().width
          + (key.map { 18 + $0.size().width + 10 } ?? 0) + 9)
    super.init(frame: .zero)
    addTrackingArea(
      NSTrackingArea(
        rect: .zero, options: [.activeAlways, .inVisibleRect, .mouseEnteredAndExited], owner: self))
    setAccessibilityElement(true)
    setAccessibilityRole(.button)
    setAccessibilityLabel(entry.title)
    setAccessibilityHelp(entry.key)
    setAccessibilityValue(entry.checked ? String(localized: "已选中") : nil)
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  override func mouseEntered(with event: NSEvent) { hovering = true }
  override func mouseExited(with event: NSEvent) { hovering = false }
  override func mouseDown(with event: NSEvent) {}

  override func mouseUp(with event: NSEvent) {
    if bounds.contains(convert(event.locationInWindow, from: nil)) { onPick() }
  }

  override func accessibilityPerformPress() -> Bool {
    onPick()
    return true
  }

  override func draw(_ dirtyRect: NSRect) {
    if hovering {
      Style.HUD.hoverFill.setFill()
      NSBezierPath(
        roundedRect: bounds, xRadius: Style.Radius.control, yRadius: Style.Radius.control
      ).fill()
    }
    var x: CGFloat = 9
    if checkColumn {
      if entry.checked {
        let check = NSAttributedString(
          string: "✓",
          attributes: [
            .font: NSFont.systemFont(ofSize: 12, weight: .semibold),
            .foregroundColor: Style.Shot.accent,
          ])
        check.draw(at: CGPoint(x: x, y: (bounds.height - check.size().height) / 2))
      }
      x += 14
    }
    if let icon = entry.icon {
      icon.draw(in: CGRect(x: x, y: (bounds.height - 16) / 2, width: 16, height: 16))
      x += 22
    }
    title.draw(at: CGPoint(x: x, y: (bounds.height - title.size().height) / 2))
    guard let key else { return }
    let size = key.size()
    let cap = CGRect(
      x: bounds.maxX - 9 - size.width - 10, y: (bounds.height - 18) / 2, width: size.width + 10,
      height: 18)
    Style.HUD.chipFill.setFill()
    NSBezierPath(roundedRect: cap, xRadius: Style.Radius.mini, yRadius: Style.Radius.mini).fill()
    key.draw(at: CGPoint(x: cap.minX + 5, y: cap.midY - size.height / 2))
  }
}

// MARK: - 按钮

extension NSView {
  /// 栏里的图标按钮（截图工具栏、录制条、录制 HUD、长截图面板、钉图圆钮共用）：SF Symbols 分层 15 pt medium、
  /// HUD 主文字色，默认 32 × 32（各条 HUD 栏同一个大小）
  /// shifted：图要按视觉重心挪的那几颗（imageShift 只对它们生效，产品体检 V1 V3）
  func barButton(
    _ image: NSImage, tip: String, label: String? = nil, action: Selector,
    size: CGSize = CGSize(width: 32, height: 32), shifted: Bool = false
  ) -> BarButton {
    let button =
      shifted
      ? ShiftedBarButton(image: image, target: self, action: action)
      : BarButton(image: image, target: self, action: action)
    button.toolTip = tip
    button.setAccessibilityLabel(label ?? tip)
    button.isBordered = false
    button.refusesFirstResponder = true
    button.symbolConfiguration = NSImage.SymbolConfiguration(pointSize: 15, weight: .medium)
      .applying(.preferringHierarchical())
    button.contentTintColor = Style.HUD.text
    // 小图标钮（译文卡片的 24）用小圆角：12 在 24 的钮上画出来是个圆，和别处的小图标钮不一样
    if size.height < 28 { button.layer?.cornerRadius = Style.Radius.control }
    button.widthAnchor.constraint(equalToConstant: size.width).isActive = true
    button.heightAnchor.constraint(equalToConstant: size.height).isActive = true
    return button
  }

  /// 分组分隔线 1 × 18 white 0.14，两边各留 4 pt（HUD 永远深色）
  func barSeparator() -> NSView {
    let separator = NSView()
    separator.wantsLayer = true
    let line = CALayer()
    line.backgroundColor = Style.HUD.separator.cgColor
    line.frame = CGRect(x: 4, y: 0, width: 1, height: 18)
    separator.layer?.addSublayer(line)
    separator.widthAnchor.constraint(equalToConstant: 9).isActive = true
    separator.heightAnchor.constraint(equalToConstant: 18).isActive = true
    return separator
  }
}

/// 图按视觉重心挪的栏按钮：格子换成 BarButtonCell。只给要挪的那几颗用——格子换成自己的之后 AppKit 画图的路子跟着变，
/// 不挪的钮也会差 1 级灰（截图自检实测：截图工具栏整排都差），所以别的钮照旧是 BarButton
final class ShiftedBarButton: BarButton {
  override class var cellClass: AnyClass? {
    get { BarButtonCell.self }
    set {}
  }
}

/// 栏按钮的格子：画图时挪 shift（符号照旧按按钮的配置画：分层、着色都不变，只是位置）
final class BarButtonCell: NSButtonCell {
  var shift = CGSize.zero

  override func drawImage(_ image: NSImage, withFrame frame: NSRect, in controlView: NSView) {
    let dy = controlView.isFlipped ? shift.height : -shift.height
    super.drawImage(image, withFrame: frame.offsetBy(dx: shift.width, dy: dy), in: controlView)
  }
}

/// 栏里的按钮：遮罩不是 key 的那块屏上也一点就响应；悬停出 control 圆角的 white 0.10 底（0.10 s 淡入），
/// 按下缩到 0.90，禁用 0.35
class BarButton: NSButton {
  /// 主按钮、当前工具、色点不出悬停底
  var showsHover = true {
    didSet { if !showsHover { setHover(false) } }
  }
  /// 图按视觉重心挪多少（Style.opticalOffset 的口径：x 正 = 往右，y 正 = 往下；产品体检 V1 V3）。换图时跟着换；
  /// 只有 ShiftedBarButton（barButton(shifted: true)）挪得动
  var imageShift = CGSize.zero {
    didSet {
      (cell as? BarButtonCell)?.shift = imageShift
      needsDisplay = true
    }
  }
  private var hovering = false
  /// 拆成两半的钮的另一半（本体 ↔ 它的 ▾，join）
  private weak var partner: BarButton?

  override init(frame: NSRect) {
    super.init(frame: frame)
    wantsLayer = true
    // 悬停底的圆角：和当前工具的底块同一个（12）——栏圆角 16、钮离栏边 4，12 才和栏的圆角同心；原来是 control（6），
    // 栏两头的钮悬停时方角套在圆头里，缝一头宽一头窄（2026-11-06 用户截图）
    layer?.cornerRadius = Style.Shot.toolRadius
    layer?.cornerCurve = .continuous
    (cell as? NSButtonCell)?.imageDimsWhenDisabled = false  // 禁用时整体 0.35，不再叠系统的变灰
    addTrackingArea(
      NSTrackingArea(
        rect: .zero, options: [.activeAlways, .inVisibleRect, .mouseEnteredAndExited], owner: self))
  }

  required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

  override var isEnabled: Bool {
    didSet {
      alphaValue = isEnabled ? 1 : 0.35
      if !isEnabled { setHover(false) }
    }
  }

  /// 和自己的 ▾ 拼成一颗钮，返回装着两半的容器（放进栏里的是它）：悬停底是一整块，圆角由容器裁，指着的那半亮、另一半
  /// 淡一档，按下一起缩。各画各的话 ▾ 只有 14 宽，12 的圆角比半宽还大，画出来是两头尖的橄榄形（2026-12-31 用户截图）；
  /// 只圆 ▾ 的右边两个角也不行：图层画一个角最多用半宽，右上、右下各缺一小块（屏上实测）
  func join(_ caret: BarButton) -> NSView {
    partner = caret
    caret.partner = self
    let pair = NSStackView(views: [self, caret])
    pair.spacing = 0
    pair.distribution = .fill
    pair.wantsLayer = true
    pair.layer?.cornerRadius = Style.Shot.toolRadius
    pair.layer?.cornerCurve = .continuous
    pair.layer?.masksToBounds = true
    for half in [self, caret] { half.layer?.cornerRadius = 0 }
    return pair
  }

  override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
  /// 符号图自带的对齐内缩会把按钮的 frame 撑得比 32 × 32 大（悬停底、粉色底块跟着歪）：frame 就是布局尺寸，图照样居中
  override var alignmentRectInsets: NSEdgeInsets { NSEdgeInsetsZero }
  override func mouseEntered(with event: NSEvent) { setHover(true) }
  override func mouseExited(with event: NSEvent) { setHover(false) }

  override func viewDidHide() {
    super.viewDidHide()
    setHover(false)
  }

  override func mouseDown(with event: NSEvent) {
    if isEnabled { press(true) }  // 禁用的不缩；松手照样复位（点完撤销可能刚好变成禁用）
    super.mouseDown(with: event)  // 按钮自己的跟踪循环，松手才返回
    press(false)
  }

  private func setHover(_ on: Bool) {
    let on = on && showsHover && isEnabled
    guard on != hovering else { return }
    hovering = on
    showHover()
    partner?.showHover()
  }

  private func showHover() {
    guard let layer else { return }
    let full = Style.HUD.hoverFill
    let fill: NSColor =
      if hovering {
        full
      } else if partner?.hovering == true {
        full.withAlphaComponent(full.alphaComponent / 2)
      } else {
        .clear
      }
    let fade = CABasicAnimation(keyPath: "backgroundColor")
    fade.fromValue = layer.presentation()?.backgroundColor ?? layer.backgroundColor
    fade.duration = Style.Beat.hover
    layer.backgroundColor = fill.cgColor
    layer.add(fade, forKey: "hover")
  }

  /// 围绕中心缩放（拼成一颗的缩整个容器）：只加动画不改模型值（按钮的几何归 AppKit 管）
  private func press(_ down: Bool) {
    let whole = partner == nil ? self : superview ?? self
    guard let layer = whole.layer, !Style.reduceMotion else { return }
    let center = CGPoint(x: whole.bounds.midX, y: whole.bounds.midY)
    var target = CATransform3DIdentity
    if down {
      target = CATransform3DMakeTranslation(-center.x, -center.y, 0)
      target = CATransform3DConcat(target, CATransform3DMakeScale(0.9, 0.9, 1))
      target = CATransform3DConcat(target, CATransform3DMakeTranslation(center.x, center.y, 0))
    }
    let animation = CABasicAnimation(keyPath: "transform")
    animation.fromValue = NSValue(caTransform3D: layer.presentation()?.transform ?? layer.transform)
    animation.toValue = NSValue(caTransform3D: target)
    animation.duration = Style.Beat.quick
    animation.timingFunction = CAMediaTimingFunction(name: .easeOut)
    animation.fillMode = .forwards
    animation.isRemovedOnCompletion = false
    layer.add(animation, forKey: "press")
  }
}
