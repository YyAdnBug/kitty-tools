// 截图遮罩外观的纯几何：洞 / 高亮框的圆角路径元素数恒定（S5 变形要求）、工具栏放哪、HUD 小控件的外圈描边、
// 工具栏图标在 macOS 15 上都有

import AppKit
import Testing

@testable import KittyTools

@MainActor @Suite
struct ShotChromeTests {
  private func elements(_ path: CGPath) -> [CGPathElementType] {
    var types: [CGPathElementType] = []
    path.applyWithBlock { types.append($0.pointee.type) }
    return types
  }

  // 窗口（圆角 10）、光标处的零尺寸占位、选区（圆角 0）三种洞的路径结构一样，才能互相插值
  @Test func roundedPathKeepsElementsForMorphing() {
    let window = SelectionView.roundedPath(
      CGRect(x: 10, y: 20, width: 300, height: 200), radius: 10)
    let spot = SelectionView.roundedPath(CGRect(x: 50, y: 60, width: 0, height: 0), radius: 10)
    let selection = SelectionView.roundedPath(
      CGRect(x: 10, y: 20, width: 300, height: 200), radius: 0)
    #expect(elements(window).count == 10)
    #expect(elements(window) == elements(spot))
    #expect(elements(window) == elements(selection))
    #expect(spot.boundingBoxOfPath == CGRect(x: 50, y: 60, width: 0, height: 0))
    #expect(window.boundingBoxOfPath == CGRect(x: 10, y: 20, width: 300, height: 200))
  }

  // 选区下方放不下 → 上方；上下都放不下（整屏）→ 选区底部里面；横向夹在屏内 10 pt
  @Test func toolbarPlacement() {
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let size = CGSize(width: 700, height: 40)
    let below = SelectionView.toolbarPlacement(
      size: size, selection: CGRect(x: 300, y: 200, width: 400, height: 300), in: bounds)
    #expect(below.origin == CGPoint(x: 150, y: 150))
    #expect(below.edge == .top)
    let above = SelectionView.toolbarPlacement(
      size: size, selection: CGRect(x: 0, y: 20, width: 200, height: 300), in: bounds)
    #expect(above.origin == CGPoint(x: 10, y: 330))
    #expect(above.edge == .bottom)
    let inside = SelectionView.toolbarPlacement(size: size, selection: bounds, in: bounds)
    #expect(inside.origin == CGPoint(x: 250, y: 10))
    #expect(inside.edge == .bottom)
    // 鼠标给的小数点选区：栏落在整点上（图标、描边不发糊）
    let fractional = SelectionView.toolbarPlacement(
      size: size, selection: CGRect(x: 300.3, y: 200.6, width: 400.5, height: 300), in: bounds)
    #expect(fractional.origin == CGPoint(x: 151, y: 151))
    // 录屏的录制条没有样式托盘（tray 0）：选区下方只剩 20 pt 也放在下方，不白让 40 pt 挤进选区
    let tall = CGRect(x: 300, y: 70, width: 400, height: 710)
    let shot = SelectionView.toolbarPlacement(size: size, selection: tall, in: bounds)
    #expect(shot.origin.y == 80 && shot.edge == .bottom)
    let record = SelectionView.toolbarPlacement(size: size, selection: tall, in: bounds, tray: 0)
    #expect(record.origin == CGPoint(x: 150, y: 20))
    #expect(record.edge == .top)
  }

  // 尺寸胶囊（2026-12-11 用户拍板「先下面再里面」）：一律贴着选区左边那条线——左上角外 → 左下角外 → 选区里左上角
  // （离边 8）→ 又高又窄时才去两侧（先左后右，和上边对齐，不竖直居中贴着中间的拉手）；挂着译文卡片时两侧排在选区里前面
  // （同日拍板「贴上面的角放两侧」）；挡到栏 / 提示（左右留 6）的跳过
  @Test func sizeFieldOrigin() {
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let size = CGSize(width: 150, height: 26)
    func place(_ selection: CGRect, _ obstacles: [CGRect] = [], card: Bool = false) -> CGPoint? {
      SelectionView.sizeFieldOrigin(
        size: size, selection: selection, in: bounds, avoiding: obstacles, sidesFirst: card)
    }
    // 平常：左上角外 8；小数点的选区落在整点上
    #expect(place(CGRect(x: 300, y: 300, width: 400, height: 200)) == CGPoint(x: 300, y: 508))
    #expect(place(CGRect(x: 300.4, y: 300.6, width: 400, height: 200)) == CGPoint(x: 300, y: 509))
    // 很小（菜单栏、程序坞图标）照样在左上角外
    #expect(place(CGRect(x: 500, y: 400, width: 20, height: 20)) == CGPoint(x: 500, y: 428))
    // 贴左、贴右：横向夹在屏内
    #expect(place(CGRect(x: 0, y: 300, width: 400, height: 200)) == CGPoint(x: 0, y: 508))
    #expect(place(CGRect(x: 1150, y: 300, width: 50, height: 200)) == CGPoint(x: 1050, y: 508))
    // 贴顶：左下角外 8
    let top = CGRect(x: 300, y: 700, width: 400, height: 100)
    #expect(place(top) == CGPoint(x: 300, y: 666))
    // 贴顶、下面左边被工具栏占着：进选区左上角，不去右侧
    let toolbar = CGRect(x: 250, y: 646, width: 450, height: 44)
    #expect(place(top, [toolbar]) == CGPoint(x: 308, y: 766))
    // 贴底、工具栏翻到上方占着左上角外：下面出屏，进选区
    let bottom = CGRect(x: 300, y: 0, width: 400, height: 100)
    #expect(
      place(bottom, [CGRect(x: 200, y: 110, width: 500, height: 44)]) == CGPoint(x: 308, y: 66))
    // 顶部提示挡着左上角外：去左下角外
    let underHint = CGRect(x: 300, y: 650, width: 400, height: 100)
    #expect(
      place(underHint, [CGRect(x: 200, y: 750, width: 800, height: 28)]) == CGPoint(x: 300, y: 616))
    // 左右留 6：栏离胶囊右边只差 4 也算挡着
    let middle = CGRect(x: 300, y: 300, width: 400, height: 200)
    #expect(
      place(middle, [CGRect(x: 454, y: 500, width: 200, height: 44)]) == CGPoint(x: 300, y: 266))
    #expect(
      place(middle, [CGRect(x: 457, y: 500, width: 200, height: 44)]) == CGPoint(x: 300, y: 508))
    // 整屏、贴顶贴底的高窗口：进选区左上角
    #expect(place(bounds) == CGPoint(x: 8, y: 766))
    #expect(place(CGRect(x: 300, y: 0, width: 400, height: 800)) == CGPoint(x: 308, y: 766))
    // 又高又窄、里面放不下：左侧外 8、和上边对齐（原来去右侧、竖直居中到 y 387）；左边贴屏时去右侧
    #expect(place(CGRect(x: 500, y: 0, width: 100, height: 800)) == CGPoint(x: 342, y: 774))
    #expect(place(CGRect(x: 0, y: 0, width: 100, height: 800)) == CGPoint(x: 108, y: 774))
    // 比胶囊矮的贴顶小图标、下面被栏占着：左侧竖直居中，夹在屏内
    let icon = CGRect(x: 500, y: 776, width: 60, height: 24)
    #expect(
      place(icon, [CGRect(x: 300, y: 722, width: 450, height: 44)]) == CGPoint(x: 342, y: 774))
    // 挂着译文卡片（上面卡片、下面工具栏）：先两侧（贴左上角、和上边对齐），不进选区挡译文；没有卡片时照样进选区
    let translated = CGRect(x: 300, y: 300, width: 400, height: 200)
    let card = CGRect(x: 300, y: 510, width: 400, height: 120)
    let below = CGRect(x: 0, y: 246, width: 700, height: 44)
    #expect(place(translated, [card, below], card: true) == CGPoint(x: 142, y: 474))
    #expect(place(translated, [card, below]) == CGPoint(x: 308, y: 466))
    // 左边也贴屏：去右侧；两侧都放不下才进选区
    let wide = CGRect(x: 0, y: 300, width: 1200, height: 200)
    let wideCard = CGRect(x: 0, y: 510, width: 420, height: 120)
    let wideBar = CGRect(x: 0, y: 246, width: 1200, height: 44)
    #expect(place(wide, [wideCard, wideBar], card: true) == CGPoint(x: 8, y: 466))
    // 哪儿都放不下：nil（调用方放进选区、只读）
    #expect(place(bounds, [bounds]) == nil)
  }

  // 靠右（设置 › 截图「工具栏位置」，2026-11-05 拍板）：栏的右边线对齐选区右边线、夹在屏内 10 pt；翻到上方同样右对齐；
  // 放进选区时离选区右边 10（不压能拖的边和角手柄）。长出来的锚点对着选区右边的角，够不着时取栏上离角最近的点；居中是中点
  @Test func toolbarPlacementAlignsRight() throws {
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let size = CGSize(width: 700, height: 40)
    func place(_ selection: CGRect) -> (origin: CGPoint, edge: PopView.Edge, anchorX: CGFloat) {
      SelectionView.toolbarPlacement(size: size, selection: selection, in: bounds, alignRight: true)
    }
    let below = place(CGRect(x: 600, y: 200, width: 400, height: 300))
    #expect(below.origin == CGPoint(x: 300, y: 150) && below.edge == .top)
    #expect(below.anchorX == 700)  // 栏的右头 = 选区右下角
    // 选区右边线离屏幕左边不到 710：栏被屏幕左边顶住（同居中），锚点对着选区右下角
    let pinned = place(CGRect(x: 100, y: 200, width: 300, height: 300))
    #expect(pinned.origin == CGPoint(x: 10, y: 150) && pinned.anchorX == 390)
    // 贴着屏幕右边的选区：栏夹在屏内 10，锚点不出栏
    let flush = place(CGRect(x: 900, y: 200, width: 300, height: 300))
    #expect(flush.origin == CGPoint(x: 490, y: 150) && flush.anchorX == 700)
    let above = place(CGRect(x: 600, y: 20, width: 400, height: 300))
    #expect(above.origin == CGPoint(x: 300, y: 330) && above.edge == .bottom)
    let inside = place(bounds)
    #expect(inside.origin == CGPoint(x: 490, y: 10) && inside.edge == .bottom)
    #expect(inside.anchorX == 700)
    let insideNarrow = place(CGRect(x: 100, y: 0, width: 900, height: 800))
    #expect(insideNarrow.origin == CGPoint(x: 290, y: 10))  // 1000 − 10 − 700
    // 小数点的选区落在整点上
    let fractional = place(CGRect(x: 600.3, y: 200.6, width: 400.5, height: 300))
    #expect(fractional.origin == CGPoint(x: 301, y: 151))
    // 居中（默认参数）的锚点是中点、位置不变
    let centered = SelectionView.toolbarPlacement(
      size: size, selection: CGRect(x: 600, y: 200, width: 400, height: 300), in: bounds)
    #expect(centered.origin == CGPoint(x: 450, y: 150) && centered.anchorX == 350)
    // 偏好：没存过、认不出来都算靠右，只有 center 是居中
    let suite = TestDefaults.name("kitty-test-toolbar-align")
    let defaults = try #require(UserDefaults(suiteName: suite))
    defer { TestDefaults.remove(suite) }
    #expect(Prefs.toolbarAlignsRight(defaults))
    defaults.set("center", forKey: Prefs.screenshotToolbarAlign)
    #expect(!Prefs.toolbarAlignsRight(defaults))
    defaults.set("left", forKey: Prefs.screenshotToolbarAlign)
    #expect(Prefs.toolbarAlignsRight(defaults))
  }

  // 上下占满、旁边放得下（issue #65）：放到选区旁边、和选区底边对齐，不进选区；靠右先试右边，居中先试空得多的那边；
  // 两边都放不下才进选区。长出来的点对着离选区近的那头
  @Test func toolbarPlacementBesideTallSelection() {
    let bounds = CGRect(x: 0, y: 0, width: 1600, height: 800)
    let size = CGSize(width: 700, height: 40)
    func place(_ selection: CGRect, alignRight: Bool = true, tray: CGFloat = 40) -> (
      origin: CGPoint, edge: PopView.Edge, anchorX: CGFloat
    ) {
      SelectionView.toolbarPlacement(
        size: size, selection: selection, in: bounds, tray: tray, alignRight: alignRight)
    }
    // 左半屏的窗口：右边空 800，放右边
    let left = place(CGRect(x: 0, y: 0, width: 800, height: 800))
    #expect(left.origin == CGPoint(x: 810, y: 10) && left.edge == .bottom && left.anchorX == 0)
    // 右半屏：右边没地方，放左边，长出来的点在栏的右头
    let right = place(CGRect(x: 800, y: 0, width: 800, height: 800))
    #expect(right.origin == CGPoint(x: 90, y: 10) && right.anchorX == 700)
    // 居中：先试空得多的那边（左边 760、右边 280 → 左边）
    let centered = place(CGRect(x: 760, y: 0, width: 560, height: 800), alignRight: false)
    #expect(centered.origin == CGPoint(x: 50, y: 10))
    // 靠右时右边放得下就放右边，即使左边更空
    let prefersRight = place(CGRect(x: 760, y: 0, width: 120, height: 800))
    #expect(prefersRight.origin == CGPoint(x: 890, y: 10))
    // 选区没到屏幕底：和选区底边对齐；小数点的选区落在整点上
    let raised = place(CGRect(x: 100.4, y: 60.3, width: 600, height: 739.7))
    #expect(raised.origin == CGPoint(x: 710, y: 60))
    // 旁边差一点放不下（要栏宽 + 两边各 10）：照旧进选区底部
    let tight = place(CGRect(x: 0, y: 0, width: 881, height: 800))
    #expect(tight.origin == CGPoint(x: 171, y: 10) && tight.edge == .bottom)
    let fits = place(CGRect(x: 0, y: 0, width: 880, height: 800))
    #expect(fits.origin == CGPoint(x: 890, y: 10))
    // 整屏：照旧进选区
    #expect(place(bounds).origin == CGPoint(x: 890, y: 10))
    // 录制条（tray 0）同一个摆法
    #expect(place(CGRect(x: 0, y: 0, width: 800, height: 800), tray: 0).origin.x == 810)
    // 选区下方 / 上方放得下时不变
    #expect(place(CGRect(x: 0, y: 200, width: 800, height: 400)).edge == .top)
  }

  // 拖过的工具栏（issue #65）：夹在屏内 10、取整；托盘叠在离选区远的一侧（栏在选区中线下面 → .top，往下叠）
  @Test func draggedToolbarClampsAndPicksTraySide() {
    let bounds = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let size = CGSize(width: 700, height: 40)
    let selection = CGRect(x: 0, y: 0, width: 1200, height: 800)
    let low = SelectionView.draggedToolbar(
      CGPoint(x: 120.6, y: 300.2), size: size, selection: selection, in: bounds)
    #expect(low.origin == CGPoint(x: 121, y: 300) && low.edge == .top && low.anchorX == 350)
    let high = SelectionView.draggedToolbar(
      CGPoint(x: 120, y: 500), size: size, selection: selection, in: bounds)
    #expect(high.edge == .bottom)
    // 拖出屏幕：夹回屏内 10
    let out = SelectionView.draggedToolbar(
      CGPoint(x: 900, y: -50), size: size, selection: selection, in: bounds)
    #expect(out.origin == CGPoint(x: 490, y: 10))
    let corner = SelectionView.draggedToolbar(
      CGPoint(x: -40, y: 900), size: size, selection: selection, in: bounds)
    #expect(corner.origin == CGPoint(x: 10, y: 750))
  }

  // 纯图层画的 HUD 小控件（尺寸胶囊、提示、信息卡）也有外圈 0.5 pt black 0.5：边外 0.5、圆角大 0.5，跟着尺寸走，不重复加
  @Test func hudSkinHasOuterStroke() throws {
    let layer = CALayer()
    Style.HUD.applySkin(to: layer, radius: 6)
    layer.bounds = CGRect(x: 0, y: 0, width: 120, height: 26)
    Style.HUD.applySkin(to: layer, radius: 13, curve: .circular)
    #expect(layer.sublayers?.count == 1)
    let ring = try #require(layer.sublayers?.first)
    #expect(ring.frame == CGRect(x: -0.5, y: -0.5, width: 121, height: 27))
    #expect(ring.borderWidth == 0.5 && ring.cornerRadius == 13.5 && ring.cornerCurve == .circular)
    #expect(ring.borderColor == Style.HUD.outerStroke.cgColor)
    // 尺寸胶囊：15 是这套皮肤；macOS 26 是深色液态玻璃（零件在玻璃里，不画皮肤和阴影）
    let field = SizeField()
    field.show(width: 640, height: 480, interactive: true, ratio: "自由", locked: false)
    if #available(macOS 26, *) {
      let glass = try #require(field.subviews.first as? NSGlassEffectView)
      #expect(field.subviews.count == 1 && glass.cornerRadius == Style.Radius.control)
      #expect(field.layer?.borderWidth == 0 && field.layer?.shadowPath == nil)
    } else {
      let outer = try #require(field.layer?.sublayers?.first { $0.name == ring.name })
      #expect(outer.frame == field.bounds.insetBy(dx: -0.5, dy: -0.5))
    }
  }

  // HUD 材质（Whisker §2）：15 是内缩 0.5 的 .hudWindow 毛玻璃 + 外圈描边 + 阴影；macOS 26 是铺满的深色液态玻璃，
  // 不画描边和自绘阴影；内容（按钮栈）都在 effect 里
  @Test func hudBarMaterialPerSystem() throws {
    let bar = HUDBar(radius: Style.Radius.panel, height: 40)
    bar.install([NSView(frame: CGRect(x: 0, y: 0, width: 60, height: 20))])
    let material = try #require(bar.subviews.first)
    #expect(bar.stack.superview === bar.effect)
    if #available(macOS 26, *) {
      let glass = try #require(material as? NSGlassEffectView)
      #expect(glass.cornerRadius == Style.Radius.panel && glass.contentView === bar.effect)
      #expect(glass.appearance?.name == .darkAqua)
      #expect(material.frame == bar.bounds)
      // 垫的底：默认是 HUD 底色，截图那几条窄栏浅一档
      #expect(bar.effect.layer?.backgroundColor == Style.HUD.fill.cgColor)
      #expect(StyleBar().effect.layer?.backgroundColor == Style.HUD.barFill.cgColor)
      #expect(bar.layer?.borderWidth == 0 && bar.layer?.shadowPath == nil)
    } else {
      let effect = try #require(material as? NSVisualEffectView)
      #expect(effect === bar.effect && effect.material == .hudWindow)
      #expect(material.frame == bar.bounds.insetBy(dx: 0.5, dy: 0.5))
      #expect(bar.layer?.borderWidth == 0.5 && bar.layer?.shadowPath != nil)
    }
  }

  // 窄栏的底调浅了也要看得清：玻璃「透明」时几乎全透，按垫的底直接压在白页面上算，主文字 ≥ 4.5:1；没选中的分段
  // （坐在 chipFill 上）不比底是 0.82、字是 0.60 时差
  @Test func barFillKeepsContrast() {
    func contrast(fill: NSColor, chip: CGFloat, text: NSColor) -> Double {
      func linear(_ c: Double) -> Double {
        c <= 0.03928 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4)
      }
      let page = fill.whiteComponent * fill.alphaComponent + (1 - fill.alphaComponent)
      let base = page + (1 - page) * chip
      let ink = text.alphaComponent + (1 - text.alphaComponent) * base
      return (linear(ink) + 0.05) / (linear(base) + 0.05)
    }
    #expect(contrast(fill: Style.HUD.barFill, chip: 0, text: Style.HUD.text) >= 4.5)
    let chip = Style.HUD.chipFill.alphaComponent
    if #available(macOS 26, *) {
      #expect(
        contrast(fill: Style.HUD.barFill, chip: chip, text: Style.HUD.barSecondaryText)
          >= contrast(fill: Style.HUD.fill, chip: chip, text: Style.HUD.secondaryText))
    } else {
      #expect(Style.HUD.barSecondaryText == Style.HUD.secondaryText)
    }
  }

  // 栏按钮的悬停底要画得出圆角：圆角不超过短边的一半（▾ 只有 14 宽，12 的圆角画出来是两头尖的橄榄形）；拼成一颗的两半
  // 自己不圆，由容器裁
  @Test func barButtonHoverCornersFit() throws {
    func all(_ view: NSView) -> [NSView] { view.subviews.flatMap { [$0] + all($0) } }
    let card = TranslationCard(
      [], translation: "x", toggles: true, service: nil, isBlock: false, width: 320, maxHeight: 200)
    let tray = StyleBar()
    tray.update(tool: .rectangle, style: .init(color: .pink, weight: .medium, option: 1))
    for bar in [EditorToolbar(), EditorToolbar(mode: .longShot), ScrollCaptureHUD(), tray, card] {
      let buttons = all(bar).compactMap { $0 as? BarButton }
      try #require(!buttons.isEmpty)
      for button in buttons {
        let size = button.fittingSize
        let radius = try #require(button.layer).cornerRadius
        #expect(radius * 2 <= min(size.width, size.height), "\(button.toolTip ?? "")")
        guard size.width == 14 else { continue }
        let pair = try #require(button.superview)
        #expect(pair.fittingSize == CGSize(width: 44, height: 32) && radius == 0)
        #expect(pair.layer?.cornerRadius == Style.Shot.toolRadius)
        #expect(pair.layer?.masksToBounds == true)
      }
    }
  }

  // 本体和它的 ▾ 是一颗钮：停在哪一半上两半都出底、指着的那半亮；移到另一半换过来，移出都收
  @Test func caretSharesHoverWithItsButton() throws {
    let bar = EditorToolbar()
    let body = try #require(bar.button(for: .output(.save)))
    let caret = try #require(bar.button(for: .saveMenu))
    func move(_ type: NSEvent.EventType, _ button: NSButton) throws {
      let event = try #require(
        NSEvent.enterExitEvent(
          with: type, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: 0,
          context: nil, eventNumber: 0, trackingNumber: 0, userData: nil))
      if type == .mouseEntered {
        button.mouseEntered(with: event)
      } else {
        button.mouseExited(with: event)
      }
    }
    func fill(_ button: NSButton) -> CGFloat { button.layer?.backgroundColor?.alpha ?? 0 }
    try move(.mouseEntered, caret)
    #expect(fill(caret) > fill(body) && fill(body) > 0)
    try move(.mouseExited, caret)
    try move(.mouseEntered, body)
    #expect(fill(body) > fill(caret) && fill(caret) > 0)
    try move(.mouseExited, body)
    #expect(fill(body) == 0 && fill(caret) == 0)
  }

  // 长截图面板：普通 NSView 包材质（15 毛玻璃，圆角裁切和描边在毛玻璃自己的图层上、外壳透明；26 液态玻璃），
  // 内容都在材质（26 是玻璃的 contentView）里
  @Test func scrollHUDMaterialPerSystem() throws {
    let hud = ScrollCaptureHUD()
    let material = try #require(hud.subviews.first)
    #expect(hud.subviews.count == 1)
    #expect(hud.layer?.borderWidth == 0 && hud.layer?.masksToBounds == false)
    if #available(macOS 26, *) {
      let glass = try #require(material as? NSGlassEffectView)
      #expect(glass.cornerRadius == Style.Radius.panel && glass.contentView?.subviews.count == 1)
    } else {
      #expect((material as? NSVisualEffectView)?.material == .hudWindow)
      #expect(material.subviews.filter { $0 is NSStackView }.count == 1)  // 预览、状态、按钮那一列
      let layer = try #require(material.layer)
      #expect(
        layer.borderWidth == 0.5 && layer.masksToBounds && layer.cornerRadius == Style.Radius.panel)
    }
  }

  // 长截图面板的按钮行和状态区（2026-10-12 视觉对齐）：▶ ｜ 另存为 存储 ｜ ✕ ✓（同截图工具栏、录制条：取消紧挨主圆钮、
  // 隔 4），钮 32 × 32、主圆钮 28；行在面板里水平居中、宽度是定死的（原来宽度不定——内容宽到面板内宽之间都满足约束，
  // 有时被拉满、整行偏左 14.5 pt）；四周内缩 10；状态区固定两行高：换成两行的提示时上面的高度读数不跳
  @Test func scrollHUDButtonRowAndStatus() throws {
    let hud = ScrollCaptureHUD()
    let window = NSWindow(
      contentRect: CGRect(x: -20000, y: -20000, width: ScrollCaptureHUD.width, height: 360),
      styleMask: [.borderless], backing: .buffered, defer: true)
    window.isReleasedWhenClosed = false
    window.contentView = hud
    func all(_ view: NSView) -> [NSView] { view.subviews.flatMap { [$0] + all($0) } }
    func frame(_ view: NSView) -> CGRect { view.convert(view.bounds, to: hud) }
    let short = ScrollCapture.status(
      notice: nil, isFull: false, isLost: false, isAutoScrolling: false
    ).text
    hud.show(short, width: 1200, height: 480)
    window.layoutIfNeeded()
    let buttons = all(hud).compactMap { $0 as? BarButton }.sorted {
      frame($0).minX < frame($1).minX
    }
    // ▶ 标注 ｜ 存储 ▾ ｜ ✕ ✓（2026-10-26 加「标注」，另存为收进了 ▾）
    #expect(
      buttons.map(\.toolTip) == [
        "自动滚动（空格）", "标注（A）", ScreenshotOutput.saveTitle + "（⌘S）",
        ScreenshotOutput.saveTitle + " / 另存为…",
        "取消（Esc）", "拷贝（↩）",
      ])
    let rects = buttons.map(frame)
    #expect(rects[0].size == CGSize(width: 32, height: 32))
    #expect(rects[1].size == rects[0].size && rects[4].size == rects[0].size)
    #expect(rects[2].size == CGSize(width: 30, height: 32))  // 存储本体 + 右边 14 的 ▾，贴着
    #expect(rects[3].size == CGSize(width: 14, height: 32) && rects[3].minX == rects[2].maxX)
    #expect(rects[5].size == CGSize(width: 28, height: 28))
    #expect(rects[5].minX - rects[4].maxX == 4 && rects[4].minX - rects[3].maxX > 4)
    // 行居中、不歧义；上下左右内缩 10（按钮行离底 10，预览离顶 10）
    let row = try #require(buttons[0].superview as? NSStackView)
    #expect(!row.hasAmbiguousLayout)
    #expect(abs(rects[0].minX - (hud.bounds.maxX - rects[5].maxX)) < 0.01)
    #expect(rects[0].minY == 10 && frame(row).height == 32)
    let preview = try #require(all(hud).first { $0 is NSImageView && !($0.superview is NSButton) })
    #expect(frame(preview).maxY == hud.bounds.maxY - 10 && frame(preview).minX == 10)
    // 状态一行 → 两行 → 一行：读数、预览、按钮都不挪；状态文字自己在两行高的区域里竖直居中
    let status = try #require(
      all(hud).compactMap { $0 as? NSTextField }.first { $0.maximumNumberOfLines == 2 })
    let reading = try #require(
      all(hud).first { String(describing: type(of: $0)).contains("NSHostingView") })
    let (readingFrame, previewFrame, oneLine) = (frame(reading), frame(preview), frame(status))
    hud.show("自动滚动需要「辅助功能」授权，授权后点 ▶ 开始", tone: .warning, width: 1200, height: 480)
    window.layoutIfNeeded()
    #expect(frame(status).height > oneLine.height * 1.5)
    #expect(frame(reading) == readingFrame && frame(preview) == previewFrame)
    #expect(buttons.map(frame) == rects)
    #expect(abs(frame(status).midY - oneLine.midY) < 0.6)
    // 平常的几句都是一行（面板内宽 196）：操作说明、自动滚动中、对不上、最长了
    for (isFull, isLost, auto, browsing) in [
      (false, false, true, false), (false, true, false, false), (true, false, false, false),
      (false, false, false, true),
    ] {
      let text = ScrollCapture.status(
        notice: nil, isFull: isFull, isLost: isLost, isAutoScrolling: auto, isBrowsing: browsing
      ).text
      hud.show(text, width: 1200, height: 480)
      window.layoutIfNeeded()
      #expect(frame(status).height == oneLine.height, "\(text)")
    }
  }

  // 样式托盘的选项分段（2026-10-12 视觉对齐，落到刻度上）：选项高 22、圆角 mini 4、12 pt medium；轨道高 26（上下各 2）、
  // 圆角 control 6（和里面的选项同心）
  @Test func styleBarSegmentsSitOnTheScale() throws {
    let tray = StyleBar()
    tray.update(tool: .rectangle, style: .init(color: .pink, weight: .medium, option: 1))
    tray.frame.size = tray.preferredSize
    tray.layoutSubtreeIfNeeded()
    // 最后一组是单独的「虚线」，三选一在它前面
    let segment = try #require(
      tray.stack.arrangedSubviews.compactMap { $0 as? NSStackView }.dropLast().last)
    #expect(segment.frame.height == 26 && segment.layer?.cornerRadius == Style.Radius.control)
    let options = segment.arrangedSubviews.compactMap { $0 as? NSButton }
    #expect(options.count == 3)
    for option in options {
      #expect(option.frame.height == 22 && option.layer?.cornerRadius == Style.Radius.mini)
      let font = option.attributedTitle.attribute(.font, at: 0, effectiveRange: nil) as? NSFont
      #expect(font == NSFont.systemFont(ofSize: 12, weight: .medium))
    }
  }

  // 栏里用到的 SF Symbols（连同菜单栏 / 快捷键页的热键动作图标，那些是自画的 kitty.*）在最低系统上都存在（force unwrap 不会崩）
  @Test func toolbarSymbolsExist() {
    let symbols =
      Annotation.Tool.allCases.map(\.symbol) + HotKeyAction.allCases.map(\.symbol) + [
        "arrow.uturn.backward", "arrow.uturn.forward", "text.viewfinder", "translate",
        "rectangle.expand.vertical", "pin", "square.and.arrow.down", "chevron.down", "xmark",
        "checkmark",
      ]
    for symbol in symbols {
      #expect(NSImage.symbol(symbol) != nil, "\(symbol)")
    }
  }

  // 两段胶囊并排、间距 6；每个工具按钮都在左段里
  @Test func toolbarLayout() throws {
    let toolbar = EditorToolbar()
    #expect(toolbar.frame.height == 40)
    let frames = Annotation.Tool.allCases.map(toolbar.toolButtonFrame)
    #expect(frames.allSatisfy { $0.width == 32 && $0.height == 32 }, "\(frames)")
    #expect(zip(frames, frames.dropFirst()).allSatisfy { $0.maxX < $1.minX })
    let save = try #require(toolbar.button(for: .output(.save)))
    #expect(save.convert(save.bounds, to: toolbar).minX > frames.last!.maxX + 6)
  }
}
