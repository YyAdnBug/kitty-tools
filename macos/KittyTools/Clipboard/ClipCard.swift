// 卡片样式（issue #88，ClipShelfView）里的一张卡：236 × 248，顶上 54 高的色带（来源 App 的颜色压低饱和度，同 ⌘Y 大卡页眉
// 那一套取色和对比度；写类型、多久前，右上 40 pt App 图标，收藏的带 ★），中间按类型的预览（文字前几行、代码 / JSON 着色、
// 颜色整块填色、图片缩略图、文件缩略图、链接头图），底下 26 高一行「N 字 / 宽×高 / N 个文件」（有备注时写备注），
// 按住 ⌘ 时前 9 张左边出 ⌘1–⌘9。选中：外面一圈强调色 3 pt、离卡 2 pt（11-24 拍板 C2）；悬停淡淡一层底。
// 只收值、按值比较（同列表的行，mac-clipboard §5「列表的重画边界」）：选中、勾选、键帽、搜索词、呼出时刻由外面算好传进来。
// 点按、拖出去走 ClipPress（同列表的行），右键菜单和 ⌘K 同一份。

import SwiftUI

struct ClipCard: View, Equatable {
  let item: ClipItem
  let form: ContentForm?
  let query: String
  let isSelected: Bool
  /// nil = 不在多选状态
  let isChecked: Bool?
  /// 按住 ⌘ 时的键帽（前 9 张）
  let shortcut: Int?
  /// 这次呼出的时刻：只当刷新的由头（收起再呼出时「多久前」重算）
  let shownAt: Date
  /// 点按、拖动、右键菜单都经它；不参与比较（一块面板一直是同一个）
  let model: ClipboardPanelModel
  @State private var hovered = false
  @Environment(\.accessibilityReduceTransparency) private var reduceTransparency

  static let width: CGFloat = 236
  static let height: CGFloat = 248
  static let band: CGFloat = 54
  static let footer: CGFloat = 26

  static func == (lhs: Self, rhs: Self) -> Bool {
    lhs.item == rhs.item && lhs.form == rhs.form && lhs.query == rhs.query
      && lhs.isSelected == rhs.isSelected && lhs.isChecked == rhs.isChecked
      && lhs.shortcut == rhs.shortcut && lhs.shownAt == rhs.shownAt && lhs.model === rhs.model
  }

  var body: some View {
    let shape = RoundedRectangle(cornerRadius: Style.Radius.card, style: .continuous)
    VStack(spacing: 0) {
      header
      // 定高再裁：文字、代码排满整段（不补「…」），超出的裁掉、底下渐隐，不把色带和底行挤开
      content
        .frame(
          width: Self.width, height: Self.height - Self.band - Self.footer, alignment: .topLeading
        )
        .clipped()
        // 渐隐挂在定高的框上（挂在按理想高度撑开的文字上的话，渐隐落在被裁掉的那段、可见的底边是硬切）
        .mask { if fades { Self.fade } else { Color.black } }
      footer
    }
    .frame(width: Self.width, height: Self.height)
    // 降低透明度：纸不透（Whisker §7，只在 15；26 的玻璃自己变实）
    .background(
      Self.paper.opacity(Style.opaqueUnderlay(reduceTransparency: reduceTransparency) ? 1 : 0.92)
    )
    .overlay {
      if isChecked == true { Style.brand.opacity(0.14) }
      if hovered && !isSelected { Style.hoverFill }
    }
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .overlay {
      if isSelected {
        RoundedRectangle(cornerRadius: Style.Radius.card + 2, style: .continuous)
          .strokeBorder(Style.brand, lineWidth: 3)
          .padding(-5)
      }
    }
    .contentShape(.rect)
    .background { HoverTracker { inside in withAnimation(Style.Curve.hover) { hovered = inside } } }
    // 收起时窗口 orderOut、追踪区不发「移出」：每次呼出先清掉，免得上次鼠标停的那张还带着悬停底
    .onChange(of: shownAt) { hovered = false }
    .modifier(
      ClipPress(
        item: item, form: form, model: model,
        bounds: CGSize(width: Self.width, height: Self.height))
    )
    .accessibilityElement(children: .combine)
    .accessibilityAddTraits(isSelected ? [.isButton, .isSelected] : .isButton)
    .accessibilityValue(Lens.accessibilityValue(for: item, form: form))
    // 旁白「按下」= 只选中，粘贴在动作列表里（同列表的行）
    .accessibilityAction { model.click(item, as: .select) }
    .accessibilityActions {
      Button("粘贴") { model.paste([item]) }
      Button("放大预览") {
        model.select(item)
        model.toggleQuickLook()
      }
      if model.showsHistory {
        Button(item.favorite ? "取消收藏" : "收藏") { model.toggleFavorite([item.id]) }
      }
    }
    .contextMenu { ActionContextMenu { model.actions(for: item, targets: [item]) } }
  }

  /// 卡片的纸：浅色近白、深色近黑（同文本视图的底，平时透 0.92 让玻璃的颜色透上来）
  private static let paper = Color(nsColor: .textBackgroundColor)

  // MARK: 色带

  private var header: some View {
    let (tint, darkText) =
      item.sourceBundleID == nil
      ? (NSColor.secondarySystemFill, false)
      : Self.band(for: AppIcons.accentColor(for: item.sourceBundleID))
    let ink: Color =
      item.sourceBundleID == nil ? .primary : darkText ? .black.opacity(0.85) : .white
    return HStack(alignment: .top, spacing: 8) {
      VStack(alignment: .leading, spacing: 2) {
        Text(Lens.typeTitle(item, form: form)).font(
          .system(size: Style.FontSize.title, weight: .semibold))
        Text(ClipRowView.shortTime(item.copiedAt))
          .font(.system(size: Style.FontSize.caption)).opacity(0.85)
          .accessibilityLabel(item.copiedAt.formatted(.relative(presentation: .named)))
      }
      .lineLimit(1)
      .padding(.leading, isChecked == nil ? 0 : 24)
      Spacer(minLength: 0)
      if item.favorite {
        Image(systemName: "star.fill").font(.system(size: 12)).foregroundStyle(.yellow)
          .padding(.top, 2)
          .accessibilityLabel("已收藏")
      }
      if let icon = AppIcons.icon(for: item.sourceBundleID) {
        Image(nsImage: icon).resizable().frame(width: 40, height: 40)
          .shadow(color: .black.opacity(0.2), radius: 2, y: 1)
          .accessibilityHidden(true)
      } else {
        Image(systemName: Self.symbol(for: item.kind)).font(.system(size: 22))
          .frame(width: 40, height: 40)
          .accessibilityHidden(true)
      }
    }
    .foregroundStyle(ink)
    .padding(.horizontal, 12)
    .padding(.top, 7)
    .frame(height: Self.band, alignment: .top)
    .background(Color(nsColor: tint))
    .overlay(alignment: .topLeading) {
      if let isChecked {
        Image(systemName: isChecked ? "checkmark.circle.fill" : "circle")
          .font(.system(size: 18))
          .foregroundStyle(isChecked ? Style.onBrand : ink, isChecked ? Style.brand : .clear)
          .padding(.leading, 9)
          .padding(.top, 9)
          .accessibilityHidden(true)
      }
    }
  }

  /// 色带的颜色（11-24 C1 + #88 S2）：来源 App 的颜色压低饱和度（一排几张都是满饱和的 App 色太吵），再照 ⌘Y 大卡页眉的
  /// 对比度规则（白字不到 4.5 : 1 时压暗、太亮换黑字）。纯函数，单测锁住对比度
  static func band(for tint: NSColor) -> (background: NSColor, darkText: Bool) {
    guard let rgb = tint.usingColorSpace(.sRGB) else { return PreviewView.headerStyle(for: tint) }
    var (hue, saturation, brightness, alpha): (CGFloat, CGFloat, CGFloat, CGFloat) = (0, 0, 0, 0)
    rgb.getHue(&hue, saturation: &saturation, brightness: &brightness, alpha: &alpha)
    let soft = NSColor(hue: hue, saturation: saturation * 0.6, brightness: brightness, alpha: 1)
    return PreviewView.headerStyle(for: soft)
  }

  private static func symbol(for kind: ClipItem.Kind) -> String {
    switch kind {
    case .text: "text.alignleft"
    case .image: "photo"
    case .file: "doc"
    }
  }

  // MARK: 内容

  @ViewBuilder private var content: some View {
    switch item.kind {
    case .text:
      let text = item.text ?? ""
      if form == .color, let rgba = ContentForm.color(in: text) {
        ZStack {
          Checkerboard()
          Color(rgba)
          Text(text.trimmingCharacters(in: .whitespacesAndNewlines))
            .font(.system(size: Style.FontSize.heading, weight: .semibold, design: .rounded))
            .foregroundStyle(ColorCard.isLight(rgba) ? .black.opacity(0.85) : .white)
            .lineLimit(1)
            .padding(.horizontal, 12)
        }
      } else if form == .link, let url = ContentForm.firstLink(in: text) {
        LinkCard(url: url, text: text, shelf: true)
      } else if form == .code || form == .json {
        Text(
          Lens.swiftUI(
            SyntaxHighlight.attributed(
              String(model.displayText(of: item).prefix(600)),
              language: form == .json ? .json : .code,
              font: .monospacedSystemFont(ofSize: Style.FontSize.caption, weight: .regular)))
        )
        .lineSpacing(2)
        // 排满整段再裁（不在最后一行补「…」），底下渐隐，同纯文字
        .fixedSize(horizontal: false, vertical: true)
        .padding(12)
      } else {
        Text(highlighted(text))
          .font(.system(size: Style.FontSize.body))
          .lineSpacing(3)
          .foregroundStyle(Lens.ink)
          .fixedSize(horizontal: false, vertical: true)
          .padding(12)
      }
    case .image:
      ZStack {
        Checkerboard()
        // 透镜那一档（720）：和列表的透镜同一张、进同一个缓存（ThumbnailView.previews），一屏十来张不挤行图标的缓存
        ThumbnailView(
          id: item.id, images: model.store.images, maxPixel: ThumbnailView.lensPixel,
          contentMode: .fit
        )
        .padding(8)
      }
    case .file:
      let paths = item.filePaths ?? []
      VStack(alignment: .leading, spacing: 10) {
        HStack(spacing: -18) {
          ForEach(paths.prefix(3), id: \.self) { path in
            FileThumbnail(path: path, side: 72).frame(width: 72, height: 72)
          }
        }
        Text(paths.prefix(3).map { URL(filePath: $0).lastPathComponent }.joined(separator: "\n"))
          .font(.system(size: Style.FontSize.body))
          .foregroundStyle(Lens.ink)
          .lineLimit(3)
      }
      .padding(12)
    }
  }

  /// 文字、代码这几种底下渐隐（颜色、链接、图片、文件不渐隐）
  private var fades: Bool {
    item.kind == .text && form != .color && form != .link
  }

  /// 文字、代码底下渐隐（内容区固定高度裁切，同透镜）
  private static let fade = LinearGradient(
    stops: [.init(color: .black, location: 0.82), .init(color: .clear, location: 1)],
    startPoint: .top, endPoint: .bottom)

  /// 文字的前 400 字，搜索词黄底（同列表的命中高亮）
  private func highlighted(_ text: String) -> AttributedString {
    var result = AttributedString(String(text.prefix(400)))
    for token in Search.tokens(query) {
      var cursor = result.startIndex
      while let range = result[cursor...].range(of: token, options: .caseInsensitive) {
        result[range].backgroundColor = Color(nsColor: .systemYellow).opacity(0.35)
        cursor = range.upperBound
      }
    }
    return result
  }

  // MARK: 底行

  private var footer: some View {
    ZStack {
      Group {
        if let note = item.note, !note.isEmpty {
          Text(note).foregroundStyle(Style.noteText)
        } else {
          Text(detail).foregroundStyle(Style.metaText)
        }
      }
      // 键帽出来时字往里让（键帽那层不吃这个边距）
      .padding(.horizontal, shortcut == nil ? 12 : 44)
      if let shortcut {
        HStack {
          KeyCap("⌘\(shortcut)")
          Spacer()
        }
        .padding(.horizontal, 8)
        .transition(.opacity)
      }
    }
    .font(.system(size: Style.FontSize.caption))
    .lineLimit(1)
    .truncationMode(.tail)
    .frame(height: Self.footer)
  }

  /// 「70 字」/「1200×800 · 120 KB」/「2 个文件」（同透镜的元信息）
  private var detail: String {
    switch item.kind {
    case .text: LensView.characterCount(item.text ?? "")
    case .image:
      item.image.map {
        "\($0.width)×\($0.height) · \($0.byteCount.formatted(.byteCount(style: .file)))"
      } ?? ""
    case .file: String(localized: "\(item.filePaths?.count ?? 0) 个文件")
    }
  }
}
