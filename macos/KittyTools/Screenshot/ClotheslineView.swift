// 晾衣绳面板的内容（第十族，2026-10-26 拍板 C3 D1 + 同日手测反馈重做了线 / 夹子 / 动画；
// 长相见 mac-whisker/capture.md「晾衣绳」）：一根绳子横在屏幕顶上、中间断开给刘海岛让位，
// 挂着的截图一张张从两边往中间挂，每张上面一枚品牌粉的木夹子。
// **位置和角度每帧由弹簧给**（ClotheslineMotion；模型里的 hangs / ropes），这里只管画——
// 摆动、绳子的起伏都是那几根弹簧，卡片自己没有动画。刚飞到、历史还没记好的那张画占位图（model.provided），
// 飞过来那张的角标交给绳子上的这张弹（model.badges）。
// 卡片就是常驻缩略图那一张（圆角 10、white 0.25 发丝线描边 + black 0.28 / r16 / y6 阴影，Style.shotCard），
// 图是截图历史里那条的缩略图（ShotThumbnail：和历史窗口共用一份缓存，读盘在主线程外、每张卡只读一次）。
// 悬停压一层蒙层、右上角出 ✕（点它取下，拍板 D2）；单击拷贝、双击进标注窗口（录制的是打开）、拖出去是一个文件、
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
            ClotheslineCard(model: model, item: item)
          } else if let placeholder = model.provided[hang.id] {
            PlaceholderCard(model: model, id: hang.id, placeholder: placeholder)
          }
        }
        .frame(width: hang.rect.width, height: hang.rect.height)
        // 绕挂点转（挂点在卡片顶边上面 hangDrop 点，夹子就在那儿）
        .rotationEffect(
          .radians(hang.angle),
          anchor: UnitPoint(x: 0.5, y: -ClotheslineLayout.hangDrop / hang.rect.height)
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

  /// 细线 + 投影：1.5 pt 的墨色实线（圆头）、底下垫一道同形状、线宽 +1、往下偏 2.5 的黑影（看得出悬空）。
  /// 两端不画挂点：四个端点钉在面板上沿以上，藏在菜单栏后面（2026-10-26 用户要求）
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

/// 挂在绳子上的一张：缩略图 + 顶上那枚夹子 + 悬停时的蒙层和 ✕
private struct ClotheslineCard: View {
  let model: ClotheslineModel
  let item: ShotHistory.Item
  private var isHovered: Bool { model.hovered == item.id }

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
      .overlay {
        if isHovered {
          ZStack {
            Style.Shot.cardScrim
            closeButton.frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topTrailing)
          }
          .transition(.opacity)
        }
      }
      .shotCard(shape)
      // 夹子夹在卡片顶边上：中心在顶边上方 clipCenterAboveCard，绳子正好从两片之间穿过去
      .overlay(alignment: .top) {
        Clip()
          .offset(y: -ClotheslineLayout.clipBar.height / 2 - ClotheslineLayout.clipCenterAboveCard)
      }
      .overlay(alignment: .topTrailing) { CardBadge(model: model, id: item.id) }
      .animation(.easeOut(duration: 0.12), value: isHovered)
      .overlay { mouse(image) }
      .accessibilityElement(children: .ignore)
      .accessibilityLabel(item.kind.title + Island.comma + ShotHistoryModel.caption(item))
      .accessibilityActions {
        ForEach(ClotheslineModel.menu(for: item).flatMap { $0 }, id: \.self) { command in
          Button(command.title) { model.onCommand(command, item) }
        }
      }
  }

  /// 鼠标：悬停、单击 / 双击、点 ✕、拖出去（见 CardMouse）
  private func mouse(_ image: NSImage?) -> some View {
    CardMouse(
      image: image, file: { [model] in model.dragFile(for: item) },
      // 从一张直接挪到相邻那张：后到的「离开」别把新停的那张清掉（停着的那张接着键盘，A3）
      onHover: { inside in
        if inside {
          model.hovered = item.id
        } else if model.hovered == item.id {
          model.hovered = nil
        }
      },
      onClick: { model.onCommand(.copy, item) },
      // 录制的双击是用默认 App 打开（同截图历史窗口；原来一律进标注遮罩）
      onDoubleClick: { model.onCommand(item.filePath == nil ? .edit : .open, item) },
      onClose: { model.onCommand(.unpeg, item) },
      onTrash: { model.onCommand(.unpeg, item) }
    )
    // 右键不归它：落到宿主上弹这个菜单（危险项交给系统画，mac-whisker §3「危险色」）
    .contextMenu {
      ForEach(Array(ClotheslineModel.menu(for: item).enumerated()), id: \.offset) { index, group in
        if index > 0 { Divider() }
        ForEach(group, id: \.self) { command in
          Button(command.title, role: command == .forget ? .destructive : nil) {
            model.onCommand(command, item)
          }
        }
      }
    }
  }

  private var closeButton: some View {
    Image(systemName: "xmark")
      .font(.system(size: 10, weight: .bold))
      .frame(width: ClotheslineLayout.closeSide, height: ClotheslineLayout.closeSide)
      // 小圆钮不换玻璃：26 起玻璃在这么小的圆上画出来是一块带圆角的方块（Style.hudSkin 那条注释）
      .hudSkin(Circle(), glass: false)
      .padding(ClotheslineLayout.closeInset)
      .accessibilityHidden(true)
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

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    Color.clear
      .overlay { Image(nsImage: placeholder.image).resizable().aspectRatio(contentMode: .fill) }
      .overlay(alignment: .bottomLeading) {
        if placeholder.kind != .shot { KindBadge(kind: placeholder.kind) }
      }
      .shotCard(shape)
      .overlay(alignment: .top) {
        Clip()
          .offset(y: -ClotheslineLayout.clipBar.height / 2 - ClotheslineLayout.clipCenterAboveCard)
      }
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

/// 木夹子（2026-10-26 手测反馈「要真的像夹子」，样机里挑的那个）：品牌粉的两片圆角竖条
/// （各 4.5 × 20、圆角 2、0.9 透明度，中间留 1.5 的缝）+ 中间一道 0.65 透明度的弧当弹簧
private struct Clip: View {
  var body: some View {
    let bar = ClotheslineLayout.clipBar
    let pink = Color(nsColor: Style.Shot.accent)
    ZStack {
      HStack(spacing: ClotheslineLayout.clipGap) {
        ForEach(0..<2, id: \.self) { _ in
          RoundedRectangle(cornerRadius: ClotheslineLayout.clipRadius, style: .continuous)
            .fill(pink.opacity(0.9))
            .frame(width: bar.width, height: bar.height)
        }
      }
      Spring()
        .stroke(
          pink.opacity(0.65),
          style: StrokeStyle(lineWidth: ClotheslineLayout.clipSpringWidth, lineCap: .round))
    }
    .frame(width: bar.width * 2 + ClotheslineLayout.clipGap, height: bar.height)
    .shadow(color: Style.Shot.cardShadow, radius: 3, y: 1)
    .accessibilityHidden(true)
  }
}

/// 夹子中间那道弹簧：半径 4.6 的弧，从 0.15π 到 0.85π（下半圈），圆心在中心往上 1 点。
/// nonisolated：同 RopeShape
nonisolated private struct Spring: Shape {
  func path(in rect: CGRect) -> Path {
    var path = Path()
    path.addArc(
      center: CGPoint(x: rect.midX, y: rect.midY - 1),
      radius: ClotheslineLayout.clipSpringRadius, startAngle: .radians(.pi * 0.15),
      endAngle: .radians(.pi * 0.85), clockwise: false)
    return path
  }
}

/// 一张卡片上的鼠标（第 2 批，拍板 C3）：本 App 从不激活、面板平时不当 key（HoverKeyPanel 只在停着时临时接键盘），SwiftUI 的 onHover 和点击手势在这种窗口里
/// 都不稳（常驻缩略图同样自建追踪区，mac-overlay-panel §8），所以悬停、单击 / 双击、点 ✕、拖出去都在这里收。
/// 单击和双击分得开：单击先排在双击间隔之后，期间来了第二下就作废（SwiftUI 两个 tap 手势叠着时单击会先响一次）。
/// 拖出去用 AppKit 的拖拽会话，**拖到废纸篓（operation 是 .delete）就取下**——SwiftUI 的 onDrag 没有结束回调，
/// 收不到这件事；ponytail: 拖进文件夹和拖进别的 App 系统给的都是 .copy，分不出来，所以这两样都只发一份、卡片留着
/// （拍板 C3 的「拖进文件夹存下并取下」做不到，要分得出来得自己接管落点）。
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
  let onClose: () -> Void
  let onTrash: () -> Void

  func makeNSView(context: Context) -> MouseView { MouseView() }

  func updateNSView(_ view: MouseView, context: Context) {
    view.image = image
    view.file = file
    view.onHover = onHover
    view.onClick = onClick
    view.onDoubleClick = onDoubleClick
    view.onClose = onClose
    view.onTrash = onTrash
  }

  final class MouseView: NSView, NSDraggingSource {
    var image: NSImage?
    var file: () -> URL? = { nil }
    /// 这一回拖的是哪个文件（结束前 sourceOperationMaskFor 看它）
    private var dragging: URL?
    var onHover: (Bool) -> Void = { _ in }
    var onClick: () -> Void = {}
    var onDoubleClick: () -> Void = {}
    var onClose: () -> Void = {}
    var onTrash: () -> Void = {}
    /// 按下的位置（拖过 4 点才开始拖）
    private var pressedAt: NSPoint?
    private var isInside = false

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    /// 整张卡片都接鼠标；✕ 那一小块也归它（SwiftUI 画的按钮在这块真视图下面，点不到）
    private var closeRect: CGRect {
      let side = ClotheslineLayout.closeSide
      let inset = ClotheslineLayout.closeInset
      return CGRect(
        x: bounds.maxX - inset - side, y: bounds.maxY - inset - side, width: side, height: side)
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

    /// 卡片出现在静止的光标下时没有 mouseEntered：动一下鼠标也算进来（同常驻缩略图）
    override func mouseEntered(with event: NSEvent) { setInside(true) }
    override func mouseExited(with event: NSEvent) { setInside(false) }
    override func mouseMoved(with event: NSEvent) { if !isInside { setInside(true) } }

    override func viewDidMoveToWindow() {
      super.viewDidMoveToWindow()
      guard window == nil else { return }
      // 卡片被取下 / 面板收起：等着的那一下单击作废（不然动作落在已经不在绳子上的那条上）
      NSObject.cancelPreviousPerformRequests(
        withTarget: self, selector: #selector(fireClick), object: nil)
      setInside(false)
    }

    private func setInside(_ inside: Bool) {
      guard inside != isInside else { return }
      isInside = inside
      onHover(inside)
    }

    override func mouseDown(with event: NSEvent) {
      pressedAt = convert(event.locationInWindow, from: nil)
    }

    override func mouseDragged(with event: NSEvent) {
      guard let pressedAt else { return }
      let point = convert(event.locationInWindow, from: nil)
      guard abs(point.x - pressedAt.x) > 4 || abs(point.y - pressedAt.y) > 4, let file = file()
      else { return }
      self.pressedAt = nil
      dragging = file
      NSObject.cancelPreviousPerformRequests(
        withTarget: self, selector: #selector(fireClick), object: nil)
      let item = NSDraggingItem(pasteboardWriter: file as NSURL)
      item.setDraggingFrame(bounds, contents: image)
      beginDraggingSession(with: [item], event: event, source: self)
    }

    override func mouseUp(with event: NSEvent) {
      guard let pressedAt, bounds.contains(pressedAt) else { return }
      self.pressedAt = nil
      if closeRect.contains(pressedAt) { return onClose() }
      NSObject.cancelPreviousPerformRequests(
        withTarget: self, selector: #selector(fireClick), object: nil)
      guard event.clickCount < 2 else { return onDoubleClick() }
      // 单击先等一个双击间隔：第二下来了就作废
      perform(#selector(fireClick), with: nil, afterDelay: NSEvent.doubleClickInterval)
    }

    @objc private func fireClick() { onClick() }

    func draggingSession(
      _ session: NSDraggingSession, sourceOperationMaskFor context: NSDraggingContext
    ) -> NSDragOperation {
      guard context != .withinApplication, let dragging else { return [] }
      return ShotHistory.isDisposable(dragging) ? [.copy, .delete] : .copy
    }

    func draggingSession(
      _ session: NSDraggingSession, endedAt screenPoint: NSPoint, operation: NSDragOperation
    ) {
      dragging = nil
      // 拖到废纸篓：取下（东西还在历史里，拍板 D2 不问）
      if operation == .delete { onTrash() }
    }
  }
}
