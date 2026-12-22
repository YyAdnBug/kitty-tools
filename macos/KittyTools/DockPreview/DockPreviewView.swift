// 程序坞预览的面板内容（第九族第 2 批；拍板 C4 C5 C6）：顶上一行 App 图标 + 名字，下面一排（多了换行）窗口卡片——缩略图（还没
// 截到 / 截不到画 App 图标）+ 标题，最小化 / 隐藏 / 在别的桌面的在图的左下角一个角标；悬停的那张底色变浅灰、往外抬 2 点，图的
// 左上角出 ✕（拿得到关闭钮的才有；Mac 上关闭都在左上角，2026-10-29 从右上角挪过来），在当前桌面上的旁边一颗 −（最小化，第四轮体检 X15）。
// 点卡片切过去，点 ✕ 或用中键点卡片关掉那扇（X15）。卡片的尺寸按 DockPreviewLayout 排好的方案；整块铺满宿主、
// 顶上对齐（装不下时也是：程序坞在左右两边时再贴着程序坞那一侧），面板的大小只由窗口定（换图标时窗口在滑，内容不另走
// 一条曲线）。换 App 时新旧两排叠在同一处交叉淡变。
// 角标和 ✕ 用卡片上小标记同一个底（hudMark：HUD 深底 + 内描边，永远深色）。没有屏幕录制授权时只有图标位和标题，
// 最底下多一行说明（拍板 A2），点它去授权（第四轮体检 U12③）。本 App 不激活，悬停靠 HoverTracker（activeAlways 追踪区）。

import AppKit
import SwiftUI

/// 面板要画的东西（DockPreview 填，视图只读）
@Observable final class DockPreviewModel {
  var appName = ""
  var appIcon: NSImage?
  /// 列出来的窗口（和 plan.thumbs 一一对应：多到排不下的已经去掉了）
  var windows: [DockWindow] = []
  var images: [CGWindowID: CGImage] = [:]
  /// 拿得到关闭钮的（别的桌面上的、没有关闭钮的不出 ✕）
  var closable: Set<CGWindowID> = []
  var plan = DockPreviewLayout.Plan(thumbs: [], lines: [], content: .zero, panel: .zero)
  var edge = DockPreviewLayout.Edge.bottom
  /// 有屏幕录制授权：截缩略图
  var showsThumbnails = true
  /// 换了一个 App 加一：卡片那几排拿它当 id，换 App 时交叉淡变
  var generation = 0
  /// 截图自检摆悬停的样子（Whisker §9 的静态参数）：这一扇画成悬停着的。正常使用一直是 nil
  var hovered: CGWindowID?
  var onOpen: (DockWindow) -> Void = { _ in }
  var onClose: (DockWindow) -> Void = { _ in }
  /// 卡片上的「最小化」（X15）
  var onMinimize: (DockWindow) -> Void = { _ in }
  /// 点了「允许屏幕录制后显示缩略图」
  var onGrant: () -> Void = {}
}

struct DockPreviewView: View {
  let model: DockPreviewModel

  var body: some View {
    VStack(spacing: 0) {
      header
      ZStack(alignment: .top) {
        cards
          .id(model.generation)
          .transition(.opacity)
      }
      if !model.showsThumbnails {
        // 一个按钮（U12③）：面板不当 key，宿主接第一下点击（acceptsFirstMouse）；点了去授权、面板收起
        Button(action: model.onGrant) {
          HStack(spacing: 2) {
            Text("允许屏幕录制后显示缩略图")
            Image(systemName: "chevron.right").font(.system(size: 9, weight: .semibold))
          }
          .font(.system(size: Style.FontSize.caption))
          .foregroundStyle(Style.brandInk)
          .frame(height: DockPreviewLayout.noteHeight)
          .frame(maxWidth: .infinity)
          .contentShape(.rect)
        }
        .buttonStyle(.plain)
        .pointerStyle(.link)
        .accessibilityLabel("允许屏幕录制")
        .accessibilityHint("去授权屏幕录制，允许后显示窗口的缩略图")
      }
    }
    .padding(DockPreviewLayout.padding)
    // minWidth / minHeight 0：装不下面板时（换图标，内容当场换、面板还在往新尺寸滑）贴着这边、多出的裁掉。没写的话这层
    // 撑到内容那么大，宿主把它上下左右居中：内容先跳一截、再跟着窗口走（2026-12-10，同启动器首字抖动）
    .frame(
      minWidth: 0, maxWidth: .infinity, minHeight: 0, maxHeight: .infinity,
      alignment: model.edge.contentAlignment
    )
    .overlay(PanelRim())
  }

  private var header: some View {
    HStack(spacing: 6) {
      if let icon = model.appIcon {
        Image(nsImage: icon).resizable().frame(width: 16, height: 16).accessibilityHidden(true)
      }
      Text(model.appName)
        .font(.system(size: Style.FontSize.body, weight: .semibold))
        .lineLimit(1)
        .truncationMode(.tail)
    }
    .frame(maxWidth: .infinity)
    .frame(height: DockPreviewLayout.headerHeight, alignment: .top)
    .accessibilityElement(children: .combine)
  }

  /// 卡片：程序坞在下面时一排排往上叠（每排横着），在左右两边时一列列往屏幕里排（每列竖着）
  private var cards: some View {
    let spacing = DockPreviewLayout.spacing
    let outer =
      model.edge.isHorizontal
      ? AnyLayout(VStackLayout(spacing: spacing))
      : AnyLayout(HStackLayout(alignment: .top, spacing: spacing))
    let inner =
      model.edge.isHorizontal
      ? AnyLayout(HStackLayout(alignment: .top, spacing: spacing))
      : AnyLayout(VStackLayout(spacing: spacing))
    return outer {
      ForEach(model.plan.lines, id: \.lowerBound) { line in
        inner {
          ForEach(line, id: \.self) { index in
            if index < model.windows.count, index < model.plan.thumbs.count {
              card(model.windows[index], size: model.plan.thumbs[index])
            }
          }
        }
      }
    }
  }

  private func card(_ window: DockWindow, size: CGSize) -> some View {
    PreviewCard(
      window: window, appName: model.appName, image: model.images[window.id],
      icon: model.appIcon, size: size, compact: !model.showsThumbnails,
      closable: model.closable.contains(window.id), hovered: model.hovered == window.id,
      open: { model.onOpen(window) }, close: { model.onClose(window) },
      minimize: { model.onMinimize(window) })
  }
}

extension DockPreviewLayout.Edge {
  /// 内容装不下面板时贴哪边：顶上；程序坞在左右两边时再贴着程序坞那一侧（面板从那边往屏幕里长，在下面时对着图标居中）
  var contentAlignment: Alignment {
    switch self {
    case .bottom: .top
    case .left: .topLeading
    case .right: .topTrailing
    }
  }
}

/// 一扇窗口：缩略图 + 标题。窗口切换器也用（selected 不是 nil：高亮跟着选中走、不跟悬停；标题前带 App 图标）
struct PreviewCard: View {
  let window: DockWindow
  /// 窗口没标题时写它（没有屏幕录制授权时别的桌面上的窗口都没标题）
  let appName: String
  let image: CGImage?
  let icon: NSImage?
  let size: CGSize
  /// 没有屏幕录制授权：图标位，不截图
  let compact: Bool
  let closable: Bool
  let open: () -> Void
  let close: () -> Void
  /// 最小化（X15）：在当前桌面上、拿得到关闭钮（能改它）的窗口才有
  let minimize: () -> Void
  /// 窗口切换器：选中的是不是这张（nil = 程序坞预览，悬停的那张高亮）
  let selected: Bool?
  /// 窗口切换器：选中换过来 / 走开时怎么动
  let motion: Style.Motion
  /// 窗口切换器：标题前的小 App 图标
  let titleIcon: NSImage?
  /// 悬停进出（窗口切换器拿它换选中）
  let onHover: (Bool) -> Void
  /// 窗口切换器的「更多自定义」：下面写不写标题、角标显不显示（2026-12-15 第 2 批）
  let showsTitle: Bool
  let showsBadge: Bool
  /// 窗口切换器：悬停时 ✕ − 旁边再一颗进出全屏（nil = 程序坞预览，没有）
  let fullScreen: (() -> Void)?
  @State private var hovered: Bool
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  init(
    window: DockWindow, appName: String, image: CGImage?, icon: NSImage?, size: CGSize,
    compact: Bool, closable: Bool, hovered: Bool, selected: Bool? = nil,
    motion: Style.Motion = .instant, titleIcon: NSImage? = nil, open: @escaping () -> Void,
    close: @escaping () -> Void,
    minimize: @escaping () -> Void = {}, onHover: @escaping (Bool) -> Void = { _ in },
    showsTitle: Bool = true, showsBadge: Bool = true, fullScreen: (() -> Void)? = nil
  ) {
    self.showsTitle = showsTitle
    self.showsBadge = showsBadge
    self.fullScreen = fullScreen
    self.window = window
    self.appName = appName
    self.image = image
    self.icon = icon
    self.size = size
    self.compact = compact
    self.closable = closable
    self.open = open
    self.close = close
    self.minimize = minimize
    self.selected = selected
    self.motion = motion
    self.titleIcon = titleIcon
    self.onHover = onHover
    _hovered = State(initialValue: hovered)
  }

  var body: some View {
    VStack(spacing: DockPreviewLayout.titleGap) {
      thumbnail.frame(width: size.width, height: size.height)
      if showsTitle {
        HStack(spacing: 4) {
          if let titleIcon {
            Image(nsImage: titleIcon).resizable().frame(width: 14, height: 14)
              .accessibilityHidden(true)
          }
          Text(title)
            .font(.system(size: Style.FontSize.caption))
            .lineLimit(1)
            .truncationMode(.tail)
        }
        .frame(width: size.width, height: DockPreviewLayout.titleHeight)
      }
    }
    .padding(DockPreviewLayout.cardPadding)
    // 同心圆角：卡片离面板边 10 点 → 16 − 10 = 6。底色 0.10 s 淡入（Whisker §3 悬停）；窗口切换器里是选中的那张
    // 一块中性选中高亮（同启动器、剪贴板的选中行），跟着键盘走、不跟悬停
    .background(
      RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
        .fill(
          selected.map { $0 ? Style.selectedFill : .clear } ?? (hovered ? Style.hoverFill : .clear)
        )
        .overlay {
          if selected == true {
            RoundedRectangle(cornerRadius: Style.Radius.control, style: .continuous)
              .contrastSelectionBorder()
          }
        }
        .animation(Style.Curve.hover, value: hovered)
        .animation(motion.animation(reduced: reduceMotion), value: selected)
    )
    // 抬起是指针驱动的位移（glide；减弱动态效果时不抬）。窗口切换器不抬：选中跟着键盘走，抬起会让两张一起动
    .offset(y: selected == nil && hovered && !reduceMotion ? -2 : 0)
    .animation(Style.Motion.glide.animation(reduced: reduceMotion), value: hovered)
    .contentShape(Rectangle())
    .onTapGesture(perform: open)
    // 中键点卡片：关掉那扇窗口（X15，同任务栏缩略图的习惯）
    .overlay { if closable { MiddleClick(action: close) } }
    .background {
      HoverTracker {
        hovered = $0
        onHover($0)
      }
    }
    .accessibilityElement(children: .ignore)
    .accessibilityLabel(title)
    .accessibilityValue(stateName ?? "")
    .accessibilityAddTraits(.isButton)
    .accessibilityAddTraits(selected == true ? .isSelected : [])
    .accessibilityAction(.default, open)
    .accessibilityActions {
      if closable { Button("关闭窗口", action: close) }
      if minimizable { Button("最小化窗口", action: minimize) }
      if minimizable, let fullScreen { Button("进入或退出全屏", action: fullScreen) }
    }
  }

  private var title: String { window.title.isEmpty ? appName : window.title }

  /// 能最小化：在当前桌面上（不是已经最小化、隐藏、在别的桌面）、拿得到它的关闭钮（辅助功能对象在手上）
  private var minimizable: Bool { closable && window.state == .shown }

  /// 图（或图标位）：角标、✕ 挂在图本身上（按比例缩进框里之后的那块），不挂在框上
  @ViewBuilder private var thumbnail: some View {
    // 同心圆角：图离卡片边 6 点 → 6 − 6 不到 4，用 mini
    let shape = RoundedRectangle(cornerRadius: Style.Radius.mini, style: .continuous)
    if let image, !compact {
      Image(decorative: image, scale: 2)
        .resizable()
        .aspectRatio(contentMode: .fit)
        .clipShape(shape)
        .overlay(shape.hairlineBorder())
        .overlay(alignment: .bottomLeading) { badge }
        .overlay(alignment: .topLeading) { closeButton }
    } else {
      shape.fill(Style.controlFill)
        .overlay {
          if let icon {
            Image(nsImage: icon).resizable().frame(width: 32, height: 32).accessibilityHidden(true)
          }
        }
        .overlay(alignment: .bottomLeading) { badge }
        .overlay(alignment: .topLeading) { closeButton }
    }
  }

  private var stateName: String? { window.state.name }

  @ViewBuilder private var badge: some View {
    if showsBadge, let stateName {
      Text(stateName)
        .font(.system(size: Style.FontSize.caption, weight: .medium))
        .padding(.horizontal, 6)
        .frame(height: 16)
        .hudMark(Capsule())
        .padding(4)
    }
  }

  /// 悬停时才有：22 pt 圆、10 pt 粗体 ✕（同常驻缩略图角上的圆钮），按下缩一点；能最小化的旁边一颗 −（X15）
  @ViewBuilder private var closeButton: some View {
    if hovered, closable {
      HStack(spacing: 4) {
        cornerButton("xmark", help: "关闭窗口", action: close)
        if minimizable { cornerButton("minus", help: "最小化窗口", action: minimize) }
        // 三颗约 82 点宽：窄的卡片（「小」档的竖长窗口）放不下第三颗，不出（旁白动作照有）
        if minimizable, let fullScreen, size.width >= 90 {
          cornerButton("arrow.up.left.and.arrow.down.right", help: "进入或退出全屏", action: fullScreen)
        }
      }
      .padding(4)
      .transition(.opacity)
    }
  }

  private func cornerButton(
    _ symbol: String, help: LocalizedStringResource, action: @escaping () -> Void
  ) -> some View {
    Button(action: action) {
      Image(systemName: symbol)
        .font(.system(size: 10, weight: .bold))
        .frame(width: 22, height: 22)
        .hudMark(Circle())
    }
    .buttonStyle(PressScale())
    .help(Text(help))
    .accessibilityLabel(Text(help))
  }
}

/// 中键点卡片关掉那扇窗口（X15）：只接中键，左键、右键、悬停都穿过去（hitTest 看当前事件是不是「其他键」）
private struct MiddleClick: NSViewRepresentable {
  let action: () -> Void

  func makeNSView(context: Context) -> Catcher { Catcher() }
  func updateNSView(_ view: Catcher, context: Context) { view.action = action }

  final class Catcher: NSView {
    var action: () -> Void = {}

    override func hitTest(_ point: NSPoint) -> NSView? {
      switch NSApp.currentEvent?.type {
      case .otherMouseDown?, .otherMouseUp?, .otherMouseDragged?: super.hitTest(point)
      default: nil
      }
    }

    override func otherMouseDown(with event: NSEvent) {}

    override func otherMouseUp(with event: NSEvent) {
      if event.buttonNumber == 2, bounds.contains(convert(event.locationInWindow, from: nil)) {
        action()
      }
    }
  }
}

extension DockWindow.State {
  /// 角标、旁白里的说明：最小化 / 隐藏 / 在别的桌面 / 没有窗口（露着的没有）
  var name: String? {
    switch self {
    case .shown: nil
    case .minimized: String(localized: "已最小化")
    case .hidden: String(localized: "已隐藏")
    case .elsewhere: String(localized: "在别的桌面")
    case .windowless: String(localized: "没有窗口")
    }
  }
}
