// 晾衣绳面板的内容（第十族，2026-10-26 拍板 C3 D1 + 同日手测反馈重做了线 / 夹子 / 动画；
// 长相见 mac-whisker/capture.md「晾衣绳」）：一根绳子横在屏幕顶上、中间断开给刘海岛让位，
// 挂着的截图一张张从两边往中间挂，每张上面一枚品牌粉的木夹子。
// **位置和角度每帧由弹簧给**（ClotheslineMotion；模型里的 hangs / ropes），这里只管画——
// 摆动、绳子的起伏都是那几根弹簧，卡片自己没有动画。刚飞到、历史还没记好的那张画占位图（model.provided），
// 飞过来那张的角标交给绳子上的这张弹（model.badges）。
// 卡片就是常驻缩略图那一张（圆角 10、white 0.25 发丝线描边 + black 0.28 / r16 / y6 阴影，Style.shotCard），
// 图是截图历史里那条的缩略图（ShotThumbnail：和历史窗口共用一份缓存，读盘在主线程外、每张卡只读一次）。
// 悬停压一层蒙层、右上角出 ✕（点它取下，拍板 D2）和它左边的图钉（点它固定 / 取消固定，2026-12-11）；单击拷贝、双击进标注窗口（录制的是打开）、拖出去是一个文件、
// 拖到废纸篓取下、右键是一整套菜单——鼠标全在 CardMouse 那块 AppKit 视图里收（本 App 不激活、面板平时不当 key——只有指针停在卡片上时临时接键盘，HoverKeyPanel，
// SwiftUI 的 onHover 和手势在这种窗口里都不稳，同常驻缩略图的做法）。
// 排法、静止时的样子由 ClotheslineLayout 算（面板内坐标，原点左上）。
// 面板是整块透明的（没有毛玻璃底）：透明的地方系统自己点穿，只有卡片接鼠标（Clothesline.makePanel）。

import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct ClotheslineView: View {
  let model: ClotheslineModel

  var body: some View {
    ZStack(alignment: .topLeading) {
      rope
      ForEach(model.hangs) { hang in
        Group {
          if let item = model.item(hang.id) {
            ClotheslineCard(model: model, item: item, width: hang.rect.width)
          } else if let placeholder = model.provided[hang.id] {
            PlaceholderCard(
              model: model, id: hang.id, placeholder: placeholder, width: hang.rect.width)
          }
        }
        .frame(width: hang.rect.width, height: hang.rect.height)
        // 绕挂点转（挂点是夹子那一点的绳子，在卡片顶边上面 hang(for:) 点）
        .rotationEffect(
          .radians(hang.angle),
          anchor: UnitPoint(
            x: 0.5 + ClotheslineLayout.clip(for: hang.id),
            y: -ClotheslineLayout.hang(for: hang.id) / hang.rect.height)
        )
        .position(x: hang.rect.midX, y: hang.rect.midY)
        // 取下：往下坠一截、淡出（卡片的离场是这个过渡，绳子那边是一个往上的弹）。
        // 进场是 identity：飞过来的那张落到那一帧就得在，不能再淡入
        .transition(
          .asymmetric(
            insertion: .identity,
            removal: .offset(y: ClotheslineLayout.leaveDrop).combined(with: .opacity)))
      }
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
  }

  /// 细线 + 投影 + 高光：1.5 pt 的墨色实线（圆头）、底下垫一道同形状、线宽 +1、往下偏 2.5 的黑影（看得出悬空），
  /// 上沿一道 0.5 pt 的白高光（看着是圆的）。两端不画挂点：四个端点钉在面板上沿以上，藏在菜单栏后面（2026-10-26 用户要求）
  private var rope: some View {
    let shape = RopeShape(ropes: model.ropes)
    return ZStack {
      shape
        .stroke(
          .black.opacity(ClotheslineLayout.ropeShadowInk),
          style: StrokeStyle(lineWidth: ClotheslineLayout.ropeWidth + 1, lineCap: .round)
        )
        .offset(y: ClotheslineLayout.ropeShadowOffset)
      shape
        .stroke(
          .primary.opacity(ClotheslineLayout.ropeInk),
          style: StrokeStyle(lineWidth: ClotheslineLayout.ropeWidth, lineCap: .round))
      shape
        .stroke(
          .white.opacity(ClotheslineLayout.ropeHighlight),
          style: StrokeStyle(lineWidth: ClotheslineLayout.ropeHighlightWidth, lineCap: .round)
        )
        .offset(y: ClotheslineLayout.ropeHighlightOffset)
    }
    .allowsHitTesting(false)
  }
}

/// 绳子：质点连成的线（相邻质点的中点当锚、质点当控制点，同样机的 ropePath，拐角才圆滑）。
/// nonisolated：path(in:) 可能在 SwiftUI 的渲染线程上调（mac-native §3），只读传进来的几何
nonisolated private struct RopeShape: Shape {
  let ropes: [[CGPoint]]

  func path(in rect: CGRect) -> Path {
    var path = Path()
    for points in ropes where points.count > 1 {
      path.move(to: points[0])
      for index in 1..<(points.count - 1) {
        let point = points[index]
        let next = points[index + 1]
        path.addQuadCurve(
          to: CGPoint(x: (point.x + next.x) / 2, y: (point.y + next.y) / 2), control: point)
      }
      path.addLine(to: points[points.count - 1])
    }
    return path
  }
}

/// 挂在绳子上的一张：缩略图 + 顶上那枚夹子 + 悬停时的蒙层、图钉和 ✕
private struct ClotheslineCard: View {
  let model: ClotheslineModel
  let item: ShotHistory.Item
  /// 卡片多宽（夹子横着挪多少按它算）
  let width: CGFloat
  private var isHovered: Bool { model.hovered == item.id }
  private var isKept: Bool { model.isKept(item.id) }
  private var lifted: Bool { isHovered && !Style.reduceMotion }

  var body: some View {
    // 代数跟着 redraws：改完标注、缩略图重做好之后重读（ShotThumbnails 不是 @Observable）。
    // 飞过来的那张图还在（占位还没换掉）就接着画它；同一个分支，换的时候鼠标视图不重建（不丢那一下单击、不掉悬停）
    ShotThumbnail(item: item, history: model.history, generation: model.redraws) { image in
      card(model.provided[item.id]?.image ?? image)
    }
  }

  private func card(_ image: NSImage?) -> some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    // 图放在 overlay 里铺满：比例和卡片不一样时也不会把卡片撑大（同常驻缩略图）
    return Color.clear
      .overlay {
        if let image {
          Image(nsImage: image).resizable().aspectRatio(contentMode: .fill)
        } else {
          Color(nsColor: Style.HUD.solidFill)
        }
      }
      // 不是截图的（长截图、录屏、录音、GIF）左下角一枚小角标，同历史窗口的网格
      .overlay(alignment: .bottomLeading) {
        if item.kind != .shot, !isHovered { KindBadge(kind: item.kind) }
      }
      // 悬停：右上角弹出图钉和 ✕（拍板 D3：不再压暗，看得清是哪张）
      .overlay(alignment: .topTrailing) {
        if isHovered {
          HStack(spacing: ClotheslineLayout.buttonGap) {
            roundButton(isKept ? "pin.fill" : "pin")
            roundButton("xmark")
          }
          .padding(ClotheslineLayout.closeInset)
          .transition(.scale(scale: 0.6).combined(with: .opacity))
        }
      }
      .shotCard(shape)
      // 悬停：以顶边为轴放大一点、阴影加深，像被拿起来一点（减弱动态效果时不放大）
      .shadow(color: Style.Shot.cardShadow.opacity(lifted ? 0.5 : 0), radius: 22, y: 9)
      .scaleEffect(
        lifted ? ClotheslineLayout.hoverLift : 1,
        anchor: UnitPoint(x: 0.5 + ClotheslineLayout.clip(for: item.id), y: 0)
      )
      .overlay(alignment: .top) {
        ClothesPin(id: item.id, kept: isKept, width: width)
      }
      .overlay(alignment: .topTrailing) { CardBadge(model: model, id: item.id) }
      .animation(
        Style.Motion.glide.animation() ?? .easeOut(duration: Style.fadeIn), value: isHovered
      )
      .overlay { mouse(image) }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(item.kind.title + Island.comma + ShotHistoryModel.caption(item))
      .accessibilityActions {
        ForEach(
          ClotheslineModel.menu(for: item, kept: isKept).flatMap { $0 }, id: \.self
        ) { command in
          Button(command.title) { model.onCommand(command, item) }
        }
      }
  }

  /// 鼠标：悬停、单击 / 双击、点图钉 / ✕、拖出去（见 CardMouse）
  private func mouse(_ image: NSImage?) -> some View {
    CardMouse(
      image: image, file: { [model] in model.dragFile(for: item) },
      // 从一张直接挪到相邻那张：后到的「离开」别把新停的那张清掉（停着的那张接着键盘，A3）。
      // 一样的就不写：每动一下鼠标都报，写了会让每张卡重画
      onHover: { inside in
        if inside {
          if model.hovered != item.id { model.hovered = item.id }
        } else if model.hovered == item.id {
          model.hovered = nil
        }
      },
      onClick: { model.onCommand(.copy, item) },
      // 录制的双击是用默认 App 打开（同截图历史窗口；原来一律进标注遮罩）
      onDoubleClick: { model.onCommand(item.filePath == nil ? .edit : .open, item) },
      // 点的那一刻再看固没固定（不用画的时候记下的）
      onKeep: { model.onCommand(model.isKept(item.id) ? .unkeep : .keep, item) },
      onClose: { model.onCommand(.unpeg, item) },
      onTrash: { model.onCommand(.unpeg, item) },
      // 拖进文件夹（访达在同一块盘上放下来是移动）：存在那儿了，卡片取下（还在历史里，第 3 批）
      onMoved: { model.onCommand(.unpeg, item) }
    )
    // 右键不归它：落到宿主上弹这个菜单（危险项交给系统画，mac-whisker §3「危险色」）
    .contextMenu {
      ForEach(
        Array(ClotheslineModel.menu(for: item, kept: isKept).enumerated()),
        id: \.offset
      ) { index, group in
        if index > 0 { Divider() }
        ForEach(group, id: \.self) { command in
          Button(command.title, role: command == .forget ? .destructive : nil) {
            model.onCommand(command, item)
          }
        }
      }
    }
  }

  /// 右上角的小圆钮（只是画：点击在 CardMouse 里按位置认；旁白走 accessibilityActions 里同名的动作）
  private func roundButton(_ symbol: String) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 10, weight: .bold))
      .frame(width: ClotheslineLayout.closeSide, height: ClotheslineLayout.closeSide)
      // 小圆钮不换玻璃：26 起玻璃在这么小的圆上画出来是一块带圆角的方块（Style.hudSkin 那条注释）
      .hudSkin(Circle(), glass: false)
      .accessibilityHidden(true)
  }

}

/// 空格看大图（第 3 批，同剪贴板、启动器的 ⌘Y 大卡）：Quick Look 放那个文件——截图是拖出去的那份成品，
/// 录制的是文件本身（视频能播）；不激活本 App
struct ClotheslinePreview: View {
  let model: ClotheslineModel

  var body: some View {
    if let url = model.previewURL {
      QuickLookFile(url: url).padding(6)
    } else {
      Color.clear
    }
  }
}

/// 不是截图的那几种（长截图、录屏、录音、GIF）左下角的小角标，同历史窗口的网格
private struct KindBadge: View {
  let kind: ShotHistory.Kind

  var body: some View {
    Text(kind.title)
      .font(.system(size: 10, weight: .semibold))
      .padding(.horizontal, 6)
      .padding(.vertical, 2)
      .background(Color(nsColor: Style.HUD.fill), in: Capsule())
      .foregroundStyle(.white)
      .padding(6)
      .accessibilityHidden(true)
  }
}

/// 刚飞到、历史还没记好的那张（一般不到一秒）：画飞过来的那张图；编号还没进历史，拿不到那条，没有鼠标和菜单
private struct PlaceholderCard: View {
  let model: ClotheslineModel
  let id: UUID
  let placeholder: ClotheslineModel.Placeholder
  let width: CGFloat

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    Color.clear
      .overlay { Image(nsImage: placeholder.image).resizable().aspectRatio(contentMode: .fill) }
      .overlay(alignment: .bottomLeading) {
        if placeholder.kind != .shot { KindBadge(kind: placeholder.kind) }
      }
      .shotCard(shape)
      .overlay(alignment: .top) { ClothesPin(id: id, kept: false, width: width) }
      .overlay(alignment: .topTrailing) { CardBadge(model: model, id: id) }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(placeholder.kind.title)
  }
}

/// 飞过来那张的角标（复制 / 保存成功了才有，FlyCard.Landing）：在绳子上这张卡的右上角弹出来，停一会儿淡掉
/// （位置同飞行卡片和常驻缩略图，FlyCardBadge.offset）
private struct CardBadge: View {
  let model: ClotheslineModel
  let id: UUID
  /// 卡片插进来的那一帧角标往往已经有了（复制比飞得快）：插进来的下一拍才算出来，弹的动画才放得出来
  @State private var appeared = false

  var body: some View {
    let badge = appeared ? model.badges[id]?.badge : nil
    ZStack {
      if let badge {
        FlyCardBadge(badge: badge, drawsOn: true)
          .offset(FlyCardBadge.offset)
          .transition(.scale(scale: 0.4).combined(with: .opacity))
      }
    }
    .animation(Style.Motion.pop.animation(reduced: Style.reduceMotion), value: badge != nil)
    .onChange(of: badge != nil, initial: true) { _, shown in
      if shown { model.badgeShown(id) }
    }
    .task { appeared = true }
    .allowsHitTesting(false)
    .accessibilityHidden(true)
  }
}

/// 弹簧夹（2026-12-09 重做第 2 批，拍板 D2：原来两根粉条加一道弧，「不像夹子，好假」）：夹在卡片顶边上，
/// 图钉在卡片上（图里 y = 0 那一点在卡片顶边上方 hangDrop），下端咬进卡片 6 点；绳子从夹腿上哪儿穿过每张不同
/// （卡片挂多远按编号散开，ClotheslineLayout.hang(for:)：绳子落在图里 y −9…3）。图是 PegArt 画好的
private struct ClothesPin: View {
  /// 哪一张（夹子夹在上沿的哪儿按它散开，ClotheslineLayout.clip）
  let id: UUID
  /// 固定住的那张：深灰（第 3 批）
  let kept: Bool
  /// 卡片多宽
  let width: CGFloat

  var body: some View {
    let bounds = PegArt.bounds
    Image(nsImage: PegArt.image(kept ? ClotheslineLayout.keptPeg : Style.Shot.accent))
      .frame(width: bounds.width, height: bounds.height)
      // 横着挪到夹子那儿（从上沿正中挪 clip × 卡片宽）
      .offset(
        x: CGFloat(ClotheslineLayout.clip(for: id)) * width,
        y: bounds.minY - ClotheslineLayout.hangDrop
      )
      .allowsHitTesting(false)
      .accessibilityHidden(true)
  }
}

/// 弹簧夹的图：照真夹子的结构画——一片夹腿（左亮右暗的渐变、一道竖高光、细边）、中间一圈金属弹簧（上亮下暗、
/// 四道圈纹）和往上的弹簧臂、往右下投的一点影；颜色跟强调色（默认品牌粉，同角标）。拍板页上的小样画法。
/// 画成一张 3 倍的位图缓存着：八张卡共用一张，随卡片转只是变换（不用 SwiftUI 的形状 + 渐变，那会每张卡栅格化一份，
/// Whisker §8）；强调色换了重画
private enum PegArt {
  /// 图的范围（点；原点是绳子穿过夹子的那一点，y 向下）：夹腿 y −18…12、宽 7.2，弹簧圈宽 9.4，四周留出投影
  static let bounds = CGRect(x: -7, y: -20, width: 14, height: 36)
  /// 按颜色缓存（强调色一种、固定的深灰一种，换过强调色的旧的留着也不大）
  private static var cache: [[CGFloat]: NSImage] = [:]

  static func image(_ accent: NSColor) -> NSImage {
    let color = accent.usingColorSpace(.sRGB) ?? accent
    let key = [color.redComponent, color.greenComponent, color.blueComponent]
    if let image = cache[key] { return image }
    let image = draw(color)
    cache[key] = image
    return image
  }

  /// 夹腿的轮廓：上头圆、中间两侧各一道卡弹簧的凹口、下头收窄成圆头的夹口
  private static var leg: CGPath {
    let path = CGMutablePath()
    path.move(to: CGPoint(x: -3.6, y: -15.5))
    path.addQuadCurve(to: CGPoint(x: -1.2, y: -18), control: CGPoint(x: -3.6, y: -18))
    path.addLine(to: CGPoint(x: 1.2, y: -18))
    path.addQuadCurve(to: CGPoint(x: 3.6, y: -15.5), control: CGPoint(x: 3.6, y: -18))
    for point in [(3.6, -11.0), (2.9, -10.0), (2.9, -7.2), (3.6, -6.2), (3.1, 9.5)] {
      path.addLine(to: CGPoint(x: point.0, y: point.1))
    }
    path.addQuadCurve(to: CGPoint(x: 0, y: 12), control: CGPoint(x: 2.9, y: 12))
    path.addQuadCurve(to: CGPoint(x: -3.1, y: 9.5), control: CGPoint(x: -2.9, y: 12))
    for point in [(-3.6, -6.2), (-2.9, -7.2), (-2.9, -10.0), (-3.6, -11.0)] {
      path.addLine(to: CGPoint(x: point.0, y: point.1))
    }
    path.closeSubpath()
    return path
  }

  private static func gray(_ hex: Int, _ alpha: CGFloat = 1) -> CGColor {
    NSColor(
      srgbRed: CGFloat(hex >> 16 & 0xFF) / 255, green: CGFloat(hex >> 8 & 0xFF) / 255,
      blue: CGFloat(hex & 0xFF) / 255, alpha: alpha
    ).cgColor
  }

  private static func draw(_ accent: NSColor) -> NSImage {
    let scale: CGFloat = 3
    guard let space = CGColorSpace(name: CGColorSpace.sRGB),
      let context = CGContext(
        data: nil, width: Int(bounds.width * scale), height: Int(bounds.height * scale),
        bitsPerComponent: 8, bytesPerRow: 0, space: space,
        bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
    else { return NSImage() }
    // 换成 y 向下、原点在绳子那一点的坐标（单位点）
    context.translateBy(x: 0, y: bounds.height * scale)
    context.scaleBy(x: scale, y: -scale)
    context.translateBy(x: -bounds.minX, y: -bounds.minY)
    context.setLineCap(.round)
    let leg = Self.leg
    // 投影：先用实色带影子填一遍（影子的偏移按设备坐标算，y 向上：往右下）
    context.saveGState()
    context.setShadow(
      offset: CGSize(width: 0.7 * scale, height: -1.3 * scale), blur: 2 * scale,
      color: NSColor.black.withAlphaComponent(0.35).cgColor)
    context.addPath(leg)
    context.setFillColor(accent.cgColor)
    context.fillPath()
    context.restoreGState()
    // 夹腿：左亮右暗（一片圆的木条 / 塑料条）
    let shades = [
      accent.blended(withFraction: 0.45, of: .white), accent,
      accent.blended(withFraction: 0.15, of: .black), accent.blended(withFraction: 0.4, of: .black),
    ].map { ($0 ?? accent).cgColor }
    context.saveGState()
    context.addPath(leg)
    context.clip()
    if let gradient = CGGradient(
      colorsSpace: space, colors: shades as CFArray, locations: [0, 0.35, 0.75, 1])
    {
      context.drawLinearGradient(
        gradient, start: CGPoint(x: -3.6, y: 0), end: CGPoint(x: 3.6, y: 0), options: [])
    }
    context.restoreGState()
    context.addPath(leg)
    context.setStrokeColor(gray(0x000000, 0.18))
    context.setLineWidth(0.35)
    context.strokePath()
    stroke(
      context, from: CGPoint(x: -2.5, y: -16), to: CGPoint(x: -2.5, y: 9), gray(0xFFFFFF, 0.55),
      0.55)
    // 弹簧圈：上亮下暗的金属，四道圈纹
    let coil = CGPath(
      roundedRect: CGRect(x: -4.7, y: -10.6, width: 9.4, height: 3.8), cornerWidth: 1.7,
      cornerHeight: 1.7, transform: nil)
    context.saveGState()
    context.addPath(coil)
    context.clip()
    if let metal = CGGradient(
      colorsSpace: space, colors: [gray(0xFBFBFC), gray(0xB3B8BF), gray(0xE4E7EB)] as CFArray,
      locations: [0, 0.55, 1])
    {
      context.drawLinearGradient(
        metal, start: CGPoint(x: 0, y: -10.6), end: CGPoint(x: 0, y: -6.8), options: [])
    }
    context.restoreGState()
    context.addPath(coil)
    context.setStrokeColor(gray(0x6F757D, 0.6))
    context.setLineWidth(0.3)
    context.strokePath()
    for x in [-2.8, -0.95, 0.95, 2.8] {
      stroke(context, from: CGPoint(x: x, y: -10.4), to: CGPoint(x: x, y: -7), gray(0x80868E), 0.4)
    }
    // 弹簧臂：从圈上往上压着夹腿
    stroke(
      context, from: CGPoint(x: 2.1, y: -10.6), to: CGPoint(x: 2.1, y: -16.4), gray(0xC9CDD3), 0.8)
    guard let image = context.makeImage() else { return NSImage() }
    return NSImage(cgImage: image, size: bounds.size)
  }

  private static func stroke(
    _ context: CGContext, from start: CGPoint, to end: CGPoint, _ color: CGColor,
    _ width: CGFloat
  ) {
    context.move(to: start)
    context.addLine(to: end)
    context.setStrokeColor(color)
    context.setLineWidth(width)
    context.strokePath()
  }
}

/// 一张卡片上的鼠标（第 2 批，拍板 C3）：本 App 从不激活、面板平时不当 key（HoverKeyPanel 只在停着时临时接键盘），SwiftUI 的 onHover 和点击手势在这种窗口里
/// 都不稳（常驻缩略图同样自建追踪区，mac-overlay-panel §8），所以悬停、单击 / 双击、点图钉 / ✕、拖出去都在这里收。
/// 单击当场拷贝、不等双击间隔（2026-12-11：等的话岛上的提示晚半秒）；双击的第一下也拷了，第二下再改标注 / 打开。
/// 拖出去用 AppKit 的拖拽会话，**拖到废纸篓（operation 是 .delete）、拖进文件夹（.move）就取下**——SwiftUI 的 onDrag
/// 没有结束回调，收不到这件事。拖出目录里那份才许 .move（ClotheslineLayout.dragOperations，第 3 批）：访达在同一块盘上
/// 放下来报移动；拖进别的 App 报拷贝，卡片留着。ponytail: 拖到另一块盘上访达也报拷贝，和拖进别的 App 分不出来，卡片留着；
/// 网页的拖放区把 dropEffect 设成 move 也会报移动、误取下（还在历史里，⌘Z 挂回）。
/// **只有拖出目录里的那一份许拖进废纸篓**（第三轮体检 R3）：废纸篓收下的是文件本身，原来拖的是用户存的截图、录像，
/// 一拖就真扔了。现在拖的是现合成的那份 / 拖的那一下才做的克隆（ShotHistory.dragFileNow）；克隆不了只能拖原文件
/// 时不给 .delete，废纸篓不接，那张卡就点 ✕ 取下。
/// 右键不接：落到宿主上弹 SwiftUI 的 contextMenu（危险项的红字交给系统画）
private struct CardMouse: NSViewRepresentable {
  let image: NSImage?
  /// 拖的那一下才问（录制的那时才克隆，截图给已经做好的那份）
  let file: () -> URL?
  let onHover: (Bool) -> Void
  let onClick: () -> Void
  let onDoubleClick: () -> Void
  let onKeep: () -> Void
  let onClose: () -> Void
  let onTrash: () -> Void
  let onMoved: () -> Void

  func makeNSView(context: Context) -> MouseView { MouseView() }

  func updateNSView(_ view: MouseView, context: Context) {
    view.image = image
    view.file = file
    view.onHover = onHover
    view.onClick = onClick
    view.onDoubleClick = onDoubleClick
    view.onKeep = onKeep
    view.onClose = onClose
    view.onTrash = onTrash
    view.onMoved = onMoved
  }

  final class MouseView: NSView, NSDraggingSource {
    var image: NSImage?
    var file: () -> URL? = { nil }
    /// 这一回拖的是哪个文件（结束前 sourceOperationMaskFor 看它）
    private var dragging: URL?
    var onHover: (Bool) -> Void = { _ in }
    var onClick: () -> Void = {}
    var onDoubleClick: () -> Void = {}
    var onKeep: () -> Void = {}
    var onClose: () -> Void = {}
    var onTrash: () -> Void = {}
    var onMoved: () -> Void = {}
    /// 按下的位置（拖过 4 点才开始拖）
    private var pressedAt: NSPoint?

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    /// 整张卡片都接鼠标；✕ 和图钉那两小块也归它（SwiftUI 画的按钮在这块真视图下面，点不到）。
    /// 第几个从右数：0 是 ✕，1 是它左边的图钉
    private func buttonRect(_ index: CGFloat) -> CGRect {
      let side = ClotheslineLayout.closeSide
      let inset = ClotheslineLayout.closeInset
      return CGRect(
        x: bounds.maxX - inset - side - index * (side + ClotheslineLayout.buttonGap),
        y: bounds.maxY - inset - side, width: side, height: side)
    }

    override func updateTrackingAreas() {
      super.updateTrackingAreas()
      for area in trackingAreas where area.owner === self { removeTrackingArea(area) }
      addTrackingArea(
        NSTrackingArea(
          rect: .zero,
          options: [.activeAlways, .mouseEnteredAndExited, .mouseMoved, .inVisibleRect],
          owner: self))
    }

    /// 进出每次都照报、不自己记「在不在里面」（一样的模型那边不写）：卡片在静止的光标下滑过来、滑走时系统不发进出，
    /// 自己记的话会一直以为还在里面，再移回来的那次「进来」被当成重复吞掉、不出钮（2026-12-11 用户：固定挪到最前之后
    /// 停上去没有图钉和 ✕）。滑过来的那张动一下鼠标也算进来（同常驻缩略图）；按下去当然也在里面
    override func mouseEntered(with event: NSEvent) { onHover(true) }
    override func mouseExited(with event: NSEvent) { onHover(false) }
    override func mouseMoved(with event: NSEvent) { onHover(true) }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      guard window == nil else { return }
      onHover(false)
    }

    override func mouseDown(with event: NSEvent) {
      onHover(true)
      pressedAt = convert(event.locationInWindow, from: nil)
    }

    override func mouseDragged(with event: NSEvent) {
      guard let pressedAt else { return }
      let point = convert(event.locationInWindow, from: nil)
      guard abs(point.x - pressedAt.x) > 4 || abs(point.y - pressedAt.y) > 4, let file = file()
      else { return }
      self.pressedAt = nil
      dragging = file
      let item = NSDraggingItem(pasteboardWriter: file as NSURL)
      item.setDraggingFrame(bounds, contents: image)
      beginDraggingSession(with: [item], event: event, source: self)
    }

    override func mouseUp(with event: NSEvent) {
      guard let pressedAt, bounds.contains(pressedAt) else { return }
      self.pressedAt = nil
      if buttonRect(0).contains(pressedAt) { return onClose() }
      if buttonRect(1).contains(pressedAt) { return onKeep() }
      guard event.clickCount < 2 else { return onDoubleClick() }
      // 单击当场拷贝（2026-12-11 用户：原来先等一个双击间隔、第二下没来才拷，岛上的「已复制」晚约半秒）。
      // 双击照旧改标注 / 打开，它的第一下已经拷过了——剪贴板里多了这张图，不碍事
      onClick()
    }

    func draggingSession(
      _ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext
    ) -> NSDragOperation {
      guard context != .withinApplication, let dragging else { return [] }
      return ClotheslineLayout.dragOperations(for: dragging)
    }

    func draggingSession(
      _ session: NSDraggingSession, endedAt screenPoint: NSPoint, operation: NSDragOperation
    ) {
      dragging = nil
      // 拖到废纸篓：取下（东西还在历史里，拍板 D2 不问）
      if operation == .delete { onTrash() }
      if operation == .move { onMoved() }
    }
  }
}
