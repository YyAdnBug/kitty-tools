// 设置 › 便签在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，便签照现在的设置画：屏幕边上那叠（照位置、样式、大小：竖着的纸色标签斜 3° 叠着、标题竖排；收着时是一条
// 深色药丸，一条便签一道色条）、从边上滑出来打开的那一张（照正文字号、行距、Markdown 样式画「周三评审」：标题、两个任务、
// 一句加粗），左边浮着一张固定的便签（拖出来浮在屏幕上的样子）。停在哪一行描哪一块，有几行换一种场景：
// - 全部便签：「全部便签」窗口（左边一列便签，右边正文）
// - 便签的按键（过程）：按 ⌥N 叫出快速记一条，下面一排键（↩ 记下、⇧↩ 换行、⌘1 记成新便签、Esc 关）
// - 导出为 Markdown（过程）：几张便签飞进访达里新建的那个文件夹，一条一个 .md，图片在 attachments
// - 从 Markdown 导入（过程）：几个 .md 拖进全部便签窗口，变成新便签
// 「屏幕边缘」子页的场景在 NotesSubpagePane.swift（同一个视图的 extension）：两块屏、感应范围、一直展开、不显示药丸、
// 悬停预览 / 悬停即打开、盖在全屏 App 上、便签大小。
// 一切是摆出来的：不读真的便签、不碰文件、不写偏好；便签的字是写实的假内容，走 String Catalog。

import SwiftUI
import UniformTypeIdentifiers

struct NotesPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.notesFontSize) var fontSize = 15
  @AppStorage(Prefs.notesLineSpacing) var lineSpacing = NoteStyles.Spacing.standard
  @AppStorage(Prefs.notesMarkdown) var markdown = true
  @AppStorage(Prefs.notesDeckEnabled) var deckEnabled = true
  @AppStorage(Prefs.notesDeckEdge) var edge = NoteDeckOptions.Edge.right
  @AppStorage(Prefs.notesDeckDisplay) var display = NoteDeckOptions.DisplayMode.main
  @AppStorage(Prefs.notesDeckStyle) var style = NoteDeckOptions.TabStyle.tabs
  @AppStorage(Prefs.notesDeckSize) var deckSize = NoteDeckOptions.Size.standard
  @AppStorage(Prefs.notesDeckSense) var sense = 14
  @AppStorage(Prefs.notesDeckAlwaysFanned) var alwaysFanned = false
  @AppStorage(Prefs.notesDeckHidesPill) var hidesPill = false
  @AppStorage(Prefs.notesDeckPreview) var showsPreview = true
  @AppStorage(Prefs.notesDeckOpensOnHover) var opensOnHover = false
  @AppStorage(Prefs.notesDeckOverFullScreen) var overFullScreen = false
  @AppStorage(Prefs.notesDeckNoteSize) var noteSize = NoteDeckOptions.NoteSize.medium
  @Environment(\.accessibilityReduceMotion) var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case deck, pill, tabs, note, text, floating, window, capture, keys, folder, files
    case displays, sense, preview, fullScreen
  }

  static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String? = nil) -> PanePoint {
    switch item {
    case .notesFontSize?:
      return PanePoint(spot: Spot.text, tag: "正文", note: "全部便签窗口、屏幕边缘和浮在屏幕上的便签，正文都是这个大小。")
    case .notesLineSpacing?:
      return PanePoint(spot: Spot.text, tag: "行距", note: "所有便签里正文行与行之间隔多远。")
    case .notesMarkdown?:
      return PanePoint(
        spot: Spot.text, tag: "Markdown", note: "# 标题、**粗体**、任务这些写法直接显示成样式；关掉照原样显示。")
    case .notesOpenAll?:
      return PanePoint(spot: Spot.window, tag: "全部便签", note: "在一扇窗口里看、改、搜索、归档便签，找回删掉的。")
    case .notesKeys?:
      return PanePoint(
        spot: Spot.keys, tag: "快速记一条", note: "⌥N 叫出快速记一条：↩ 记下，⌘1 记成新便签，Esc 收起。",
        beats: [700, 400, 2000])
    case .notesExport?:
      return PanePoint(
        spot: Spot.folder, tag: "导出的文件夹", note: "每条便签一个 .md 文件，图片放在旁边的 attachments 里。",
        beats: [800, 700, 1900])
    case .notesImport?:
      return PanePoint(
        spot: Spot.files, tag: "导进来的文件", note: "每个 .md 文件变成一条便签；导出过又导回来的不会重复。",
        beats: [800, 700, 1900])
    default:
      if var point = subpagePoint(item) {
        // 页面上「屏幕边缘 ›」那一行（推进去之前）
        if detail != nil { point.title = "屏幕边缘" }
        return point
      }
      return PanePoint(title: "便签现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 场景

  enum Scene { case deck, window, capture, export, importing, displays, fullScreen }

  var scene: Scene {
    switch item {
    case .notesOpenAll?: .window
    case .notesKeys?: .capture
    case .notesExport?: .export
    case .notesImport?: .importing
    case .notesDeckDisplay?: .displays
    case .notesDeckOverFullScreen?: .fullScreen
    default: .deck
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      switch scene {
      case .deck: deckScene
      case .window: windowScene
      case .capture: captureScene
      case .export: exportScene
      case .importing: importScene
      case .displays: displaysScene
      case .fullScreen: fullScreenScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    // 改了设置：从原来的样子过渡到新的样子；减弱动态效果时一下子换
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] {
    [
      "\(fontSize)", lineSpacing.rawValue, "\(markdown)", "\(deckEnabled)", edge.rawValue,
      display.rawValue, style.rawValue, deckSize.rawValue, "\(sense)", "\(alwaysFanned)",
      "\(hidesPill)", "\(showsPreview)", "\(opensOnHover)", "\(overFullScreen)", noteSize.rawValue,
    ]
  }

  // MARK: 便签（摆出来的几条）

  /// 一条：标题、纸色（NotePaper.all 的下标）、摘要（按标题认是哪一条）
  struct Sample: Equatable {
    static func == (lhs: Sample, rhs: Sample) -> Bool { lhs.title.key == rhs.title.key }

    let title: LocalizedStringResource
    let paper: Int
    let excerpt: LocalizedStringResource
  }

  static let samples: [Sample] = [
    Sample(title: "周三评审", paper: 0, excerpt: "首页卡片改成两列，搜索框挪到顶上"),
    Sample(title: "周末采购", paper: 5, excerpt: "牛奶、鸡蛋、咖啡豆"),
    Sample(title: "读书笔记", paper: 4, excerpt: "第三章：习惯的回路是提示、惯常行为、奖赏"),
    Sample(title: "旅行清单", paper: 1, excerpt: "护照、转换插头、充电宝"),
    Sample(title: "灵感", paper: 2, excerpt: "启动器里直接查快递单号"),
  ]

  static func paper(_ sample: Sample) -> NotePaper { NotePaper.all[sample.paper] }

  // MARK: 屏幕边上那叠

  /// 那叠现在什么样：收着（药丸）、扇出（一列标签）、扇出并打开了第 opened 张
  enum DeckLook: Equatable {
    case collapsed, fanned
    case opened(Int)
    /// 指针停在第几张上（悬停预览、悬停即打开）
    case hovering(Int)
  }

  /// 标签多宽（朝屏幕里探出来那么多）、露出的那一截多高、一张压一张压住多少
  var tabWidth: CGFloat { (style == .chips ? 14 : 18) * deckSize.scale }
  var tabStep: CGFloat { (style == .chips ? 17 : 25) * deckSize.scale }
  private var tabOverlap: CGFloat { style == .chips ? 0 : 9 * deckSize.scale }

  /// 一列标签在画面里的上沿（竖直居中在菜单栏下面那块里）
  func tabsTop(count: Int, height: CGFloat = size.height) -> CGFloat {
    let column = CGFloat(count - 1) * tabStep + tabStep + tabOverlap
    return max(PaneDesk<EmptyView>.menuBar + 8, (PaneDesk<EmptyView>.menuBar + height - column) / 2)
  }

  /// 那叠：贴在 edge 那一边（画面宽 width）。收着时一条药丸（不显示药丸时什么都不画），扇出时一列标签
  func deck(_ look: DeckLook, width: CGFloat = size.width, height: CGFloat = size.height)
    -> some View
  {
    let samples = Self.samples
    let top = tabsTop(count: samples.count, height: height)
    // 一列标签放在贴边的一条里（描圈描这一条，不描整张画面）
    let column = CGSize(
      width: tabWidth + 4, height: CGFloat(samples.count) * tabStep + tabOverlap)
    return ZStack(alignment: .topLeading) {
      if look == .collapsed {
        pill(height: height)
          .transition(.opacity)
      } else {
        ZStack(alignment: .topLeading) {
          ForEach(Array(samples.enumerated()), id: \.offset) { index, sample in
            tab(sample, look: look, index: index)
              .offset(
                x: tabX(index: index, look: look, width: column.width), y: CGFloat(index) * tabStep
              )
              .transition(.offset(x: edge == .right ? 20 : -20).combined(with: .opacity))
          }
        }
        .frame(width: column.width, height: column.height, alignment: .topLeading)
        .paneRing(Spot.deck)
        .offset(x: edge == .right ? width - column.width : 0, y: top)
      }
    }
    .frame(width: width, height: height, alignment: .topLeading)
  }

  /// 一张标签的左沿：贴着边；指着 / 打开的那张往里探出来一点
  private func tabX(index: Int, look: DeckLook, width: CGFloat) -> CGFloat {
    let out: CGFloat =
      switch look {
      case .opened(let opened) where opened == index: 3
      case .hovering(let hovered) where hovered == index: 1.5
      default: 0
      }
    return edge == .right ? width - tabWidth - out : out
  }

  /// 一张标签：纸色的底、朝里两角圆、贴边两角方，标题竖排；只有色块时是一块纸色带色条色的边
  private func tab(_ sample: Sample, look: DeckLook, index: Int) -> some View {
    let paper = Self.paper(sample)
    let opened = look == .opened(index)
    let radius: CGFloat = style == .chips ? 2.5 : 4
    let shape = UnevenRoundedRectangle(
      topLeadingRadius: edge == .right ? radius : 0,
      bottomLeadingRadius: edge == .right ? radius : 0,
      bottomTrailingRadius: edge == .left ? radius : 0,
      topTrailingRadius: edge == .left ? radius : 0, style: .continuous)
    let height = style == .chips ? tabStep - 3 * deckSize.scale : tabStep + tabOverlap
    return ZStack(alignment: edge == .right ? .leading : .trailing) {
      shape.fill(paper.paper)
      if style == .chips {
        shape.strokeBorder(paper.strip, lineWidth: 1)
      } else {
        shape.strokeBorder(paper.rule(.standard), lineWidth: 0.5)
        verticalTitle(String(localized: sample.title), ink: paper.ink)
          .frame(maxWidth: .infinity, maxHeight: tabStep, alignment: .top)
          .padding(.top, 2)
          .frame(maxHeight: .infinity, alignment: .top)
      }
      if opened {
        Rectangle().fill(paper.strip).frame(width: 1.5)
      }
    }
    .frame(width: tabWidth, height: height)
    .shadow(color: .black.opacity(0.18), radius: 2, x: edge == .right ? -0.8 : 0.8, y: 0.6)
    // 一列都斜 3°（绕贴边那一侧的中点转）；打开的那张立正
    .rotationEffect(
      .degrees(opened ? 0 : edge == .right ? -3 : 3),
      anchor: edge == .right ? .trailing : .leading
    )
    .paneSpot(Spot.tabs, also: [Spot.deck])
  }

  /// 标题竖排：中日韩字一字一格；别的文字整段转 90°
  private func verticalTitle(_ title: String, ink: Color) -> some View {
    let font = Font.system(size: 6 * deckSize.scale, weight: .semibold)
    let cjk = title.unicodeScalars.contains { $0.value >= 0x2E80 }
    return Group {
      if cjk {
        VStack(spacing: -1.5) {
          ForEach(Array(title.prefix(4).enumerated()), id: \.offset) { _, char in
            Text(verbatim: String(char)).font(font)
          }
        }
      } else {
        // 先在横着的一截里截短（放不下的加「…」），再转过来竖着摆进标签露出的那一截
        Text(verbatim: title).font(font).lineLimit(1).truncationMode(.tail)
          .frame(width: tabStep - 4)
          .rotationEffect(.degrees(90))
          .frame(width: 8, height: tabStep - 4)
      }
    }
    .foregroundStyle(ink)
  }

  /// 收着时的药丸：贴边一条深色竖胶囊，一条便签一道色条（深色那套里提亮的色条）
  @ViewBuilder func pill(height: CGFloat = size.height) -> some View {
    let samples = Self.samples
    let pillHeight = CGFloat(samples.count) * 5 + CGFloat(samples.count - 1) * 2 + 6
    let top = (PaneDesk<EmptyView>.menuBar + height - pillHeight) / 2
    Group {
      if hidesPill {
        if item == .notesDeckHidesPill {
          PaneGhost(radius: 2.5).frame(width: 5, height: pillHeight)
        }
      } else {
        VStack(spacing: 2) {
          ForEach(Array(samples.enumerated()), id: \.offset) { _, sample in
            RoundedRectangle(cornerRadius: 1).fill(Color(nsColor: Self.paper(sample).brightStrip))
              .frame(width: 2.5, height: 5)
          }
        }
        .frame(width: 5, height: pillHeight)
        .background(Capsule().fill(Color.black.opacity(0.82)))
      }
    }
    .paneSpot(Spot.pill, also: [Spot.deck])
    .paneRing(Spot.deck)
    .frame(maxWidth: .infinity, alignment: edge == .right ? .trailing : .leading)
    .padding(.horizontal, 1)
    .offset(y: top)
  }

  // MARK: 打开的便签

  /// 打开的便签多大（四档，按 1440 宽的屏幕缩下来）
  var openSize: CGSize {
    switch noteSize {
    case .small: CGSize(width: 104, height: 84)
    case .medium: CGSize(width: 120, height: 98)
    case .large: CGSize(width: 142, height: 116)
    case .extraLarge: CGSize(width: 168, height: 138)
    }
  }

  /// 正文字号（四档按画面缩一半）、行距
  private var bodySize: CGFloat { CGFloat(fontSize) * 0.5 }
  private var bodySpacing: CGFloat {
    switch lineSpacing {
    case .compact: 0.5
    case .standard: 2
    case .relaxed: 3.5
    }
  }

  /// 一张便签：纸色的底、墨色的字。正文照字号、行距、Markdown 画「周三评审」
  /// marksText：正文算「正文」那一块（只给打开的那一张：浮着的那张也跟着字号变，但不另描一圈）
  func note(_ sample: Sample, size: CGSize, pinned: Bool = false, marksText: Bool = true)
    -> some View
  {
    let paper = Self.paper(sample)
    let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
    return VStack(alignment: .leading, spacing: 0) {
      HStack(spacing: 3) {
        Spacer(minLength: 0)
        if pinned { Image(systemName: "pin.fill").font(.system(size: 5.5)) }
        Image(systemName: "ellipsis.circle").font(.system(size: 6))
      }
      .foregroundStyle(paper.secondaryInk)
      .padding(.bottom, 2)
      if marksText {
        noteBody(sample).paneSpot(Spot.text, also: [Spot.note, Spot.deck])
      } else {
        noteBody(sample)
      }
      Spacer(minLength: 0)
    }
    .padding(6)
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .background(paper.paper, in: shape)
    .overlay(shape.strokeBorder(paper.rule(.standard), lineWidth: 0.5))
    .shadow(color: .black.opacity(0.22), radius: 6, y: 3)
  }

  @ViewBuilder private func noteBody(_ sample: Sample) -> some View {
    let paper = Self.paper(sample)
    if sample == Self.samples[0] {
      reviewBody(paper)
    } else {
      VStack(alignment: .leading, spacing: bodySpacing) {
        Text(plain: sample.title).font(.system(size: bodySize + 1.5, weight: .bold))
        Text(plain: sample.excerpt).font(.system(size: bodySize))
          .fixedSize(horizontal: false, vertical: true)
      }
      .foregroundStyle(paper.ink)
    }
  }

  /// 「周三评审」：Markdown 开着时标题、任务框、粗体都显示成样式；关着照原样露出 # - [x] **
  private func reviewBody(_ paper: NotePaper) -> some View {
    let title = String(localized: "周三评审")
    let done = String(localized: "首页卡片改成两列")
    let todo = String(localized: "搜索框挪到顶上")
    let bold = String(localized: "带上设计稿")
    let rest = String(localized: "，会议室 3B")
    return VStack(alignment: .leading, spacing: bodySpacing) {
      if markdown {
        Text(verbatim: title).font(.system(size: bodySize + 2, weight: .bold))
        task(done, done: true, paper: paper)
        task(todo, done: false, paper: paper)
        (Text(verbatim: bold).bold() + Text(verbatim: rest)).font(.system(size: bodySize))
      } else {
        Group {
          Text(verbatim: "# " + title)
          Text(verbatim: "- [x] " + done)
          Text(verbatim: "- [ ] " + todo)
          Text(verbatim: "**" + bold + "**" + rest)
        }
        .font(.system(size: bodySize))
      }
    }
    .lineLimit(1)
    .foregroundStyle(paper.ink)
  }

  private func task(_ text: String, done: Bool, paper: NotePaper) -> some View {
    HStack(spacing: 3) {
      Image(systemName: done ? "checkmark.square.fill" : "square")
        .font(.system(size: bodySize))
        .foregroundStyle(done ? paper.strip : paper.secondaryInk)
      Text(verbatim: text).font(.system(size: bodySize))
        .strikethrough(done)
        .foregroundStyle(done ? paper.ink.opacity(NotePaper.doneOpacity) : paper.ink)
    }
  }

  /// 打开的那张挨着标签列（隔一点），竖直对着它自己那张标签（夹在画面里）
  func openedNote(index: Int, width: CGFloat = size.width, height: CGFloat = size.height)
    -> some View
  {
    let size = openSize
    let top = tabsTop(count: Self.samples.count, height: height) + CGFloat(index) * tabStep
    let y = min(max(top - 10, PaneDesk<EmptyView>.menuBar + 4), height - size.height - 4)
    let x = edge == .right ? width - tabWidth - 5 - size.width : tabWidth + 5
    return note(Self.samples[index], size: size)
      .paneSpot(Spot.note, also: [Spot.text, Spot.deck])
      .offset(x: x, y: y)
      .transition(
        .offset(x: edge == .right ? 16 : -16).combined(with: .scale(scale: 0.97)).combined(
          with: .opacity))
  }

  // MARK: 那叠那一幕（没停在哪一行、字号、行距、Markdown、屏幕边缘的多数行）

  /// 这一行要那叠摆成什么样
  var deckLook: DeckLook {
    switch item {
    case .notesDeckAlwaysFanned?, .notesDeckHidesPill?:
      alwaysFanned ? .fanned : .collapsed
    case .notesDeckSense?:
      step >= 2 ? .fanned : .collapsed
    case .notesDeckPreview?:
      .hovering(2)
    case .notesDeckOpensOnHover?:
      step >= 2 ? .opened(2) : step >= 1 ? .hovering(2) : .fanned
    case .notesDeckStyle?, .notesDeckSize?, .notesDeckEdge?:
      .fanned
    default:
      .opened(0)
    }
  }

  private var deckScene: some View {
    let look = deckLook
    let base = item == nil || item == .notesDeck
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      // 浮着的那张放在那叠对面；打开的那张大（大、特大）时会叠上去，不摆
      if base || item == .notesFontSize || item == .notesLineSpacing || item == .notesMarkdown,
        openSize.width < 140
      {
        floatingNote
      }
      if item == .notesDeckSense { senseBand }
      if deckEnabled {
        deck(look)
        if case .opened(let index) = look { openedNote(index: index) }
        if case .hovering(let index) = look, item == .notesDeckPreview, showsPreview {
          previewCard(index: index)
        }
      } else if item == .notesDeck {
        PaneGhost(radius: 3).frame(width: tabWidth, height: 120)
          .paneSpot(Spot.deck)
          .offset(x: edge == .right ? Self.size.width - tabWidth - 2 : 2, y: 34)
      }
      if item == .notesDeckSense || item == .notesDeckOpensOnHover || item == .notesDeckPreview {
        pointer(look)
      }
    }
  }

  /// 浮在屏幕上的那张（从那叠里拖出来的，固定着）：放在那叠的对面
  private var floatingNote: some View {
    note(Self.samples[1], size: CGSize(width: 78, height: 62), pinned: true, marksText: false)
      .paneSpot(Spot.floating, also: [Spot.text])
      .offset(x: edge == .right ? 12 : Self.size.width - 90, y: 22)
  }

  /// 悬停预览：标签旁边一张小卡，标题和开头几行
  func previewCard(index: Int) -> some View {
    let sample = Self.samples[index]
    let paper = Self.paper(sample)
    let top = tabsTop(count: Self.samples.count) + CGFloat(index) * tabStep
    let width: CGFloat = 78
    return VStack(alignment: .leading, spacing: 2) {
      Text(plain: sample.title).font(.system(size: 7, weight: .semibold)).foregroundStyle(paper.ink)
      Text(plain: sample.excerpt).font(.system(size: 6.5)).foregroundStyle(paper.secondaryInk)
        .lineLimit(3).fixedSize(horizontal: false, vertical: true)
    }
    .padding(.horizontal, 5)
    .padding(.vertical, 4)
    .frame(width: width, alignment: .leading)
    .background(paper.paper, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
    .overlay(
      RoundedRectangle(cornerRadius: 5, style: .continuous).strokeBorder(
        paper.rule(.standard), lineWidth: 0.5)
    )
    .shadow(color: .black.opacity(0.25), radius: 6, y: 3)
    .paneSpot(Spot.preview)
    .offset(
      x: edge == .right ? Self.size.width - tabWidth - 6 - width : tabWidth + 6, y: top
    )
    .transition(.offset(x: edge == .right ? 8 : -8).combined(with: .opacity))
  }

  /// 指针：感应范围那一行从远处挪到边上；悬停那两行停在第三张标签上（悬停即打开不用点；要点时按一下）
  private func pointer(_ look: DeckLook) -> some View {
    let top = tabsTop(count: Self.samples.count) + 2 * tabStep + 6
    let near = edge == .right ? Self.size.width - tabWidth + 2 : tabWidth - 8
    let x: CGFloat
    let y: CGFloat
    if item == .notesDeckSense {
      let far = edge == .right ? Self.size.width - 96 : 86
      x = step == 0 ? far : edge == .right ? Self.size.width - 6 : 0
      y = 92
    } else {
      x = near
      y = top
    }
    return StageCursor()
      .scaleEffect(item == .notesDeckOpensOnHover && !opensOnHover && step == 1 ? 0.85 : 1)
      .offset(x: x, y: y)
  }

  /// 感应范围：边上一条淡淡的强调色带子（指针进到里面就展开）
  private var senseBand: some View {
    let width = CGFloat(sense) * 0.5
    return Rectangle().fill(Style.brand.opacity(0.16))
      .overlay(alignment: edge == .right ? .leading : .trailing) {
        Rectangle().fill(Style.brand.opacity(0.55)).frame(width: 1)
      }
      .frame(width: width, height: Self.size.height - PaneDesk<EmptyView>.menuBar)
      .paneSpot(Spot.sense)
      .offset(x: edge == .right ? Self.size.width - width : 0, y: PaneDesk<EmptyView>.menuBar)
  }

  // MARK: 全部便签窗口

  private var windowScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      allNotesWindow(new: 0).offset(x: 10, y: 18)
    }
  }

  /// 「全部便签」窗口：左边一列（纸色圆点、标题、摘要），右边选中那条的正文。new：最上面几条是刚导进来的（亮一下）
  func allNotesWindow(new: Int) -> some View {
    let rows = Array(Self.importedSamples.prefix(new)) + Array(Self.samples.prefix(4 - min(new, 2)))
    return PaneWindow(
      title: Text(HotKeyAction.noteAll.title), size: CGSize(width: 236, height: 152)
    ) {
      HStack(spacing: 0) {
        VStack(alignment: .leading, spacing: 1) {
          ForEach(Array(rows.enumerated()), id: \.offset) { index, sample in
            listRow(sample, selected: new == 0 && index == 0, fresh: index < new)
              .transition(.move(edge: .top).combined(with: .opacity))
          }
          Spacer(minLength: 0)
        }
        .padding(4)
        .frame(width: 92)
        .background(Color.primary.opacity(0.03))
        .paneSpot(Spot.files, also: [Spot.window])
        Hairline(vertical: true)
        let open = rows.first ?? Self.samples[0]
        noteBody(open)
          .padding(7)
          .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
          .background(Self.paper(open).paper)
      }
    }
    .paneSpot(Spot.window, also: [Spot.files])
  }

  private func listRow(_ sample: Sample, selected: Bool, fresh: Bool) -> some View {
    HStack(alignment: .top, spacing: 4) {
      Circle().fill(Self.paper(sample).paper)
        .overlay(Circle().strokeBorder(Self.paper(sample).strip, lineWidth: 1))
        .frame(width: 6, height: 6)
        .padding(.top, 2)
      VStack(alignment: .leading, spacing: 1) {
        Text(plain: sample.title).font(.system(size: 7, weight: .semibold)).lineLimit(1)
        Text(plain: sample.excerpt).font(.system(size: 6)).foregroundStyle(.secondary).lineLimit(1)
      }
    }
    .padding(.horizontal, 4)
    .padding(.vertical, 3)
    .frame(maxWidth: .infinity, alignment: .leading)
    .background(
      RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
        fresh ? Style.brand.opacity(0.14) : selected ? Style.selectedFill : .clear))
  }

  // MARK: 快速记一条

  private var captureScene: some View {
    let shown = step >= 1
    let pressed = step == 1
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      deck(.collapsed)
      HStack(spacing: 2) {
        PaneKey(text: "⌥", pressed: pressed)
        PaneKey(text: "N", pressed: pressed)
      }
      .padding(4)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .offset(x: 12, y: Self.size.height - 30)
      if shown {
        capturePanel(typed: step >= 2)
          .offset(x: 34, y: 26)
          .transition(.scale(scale: 0.94, anchor: .top).combined(with: .opacity))
      }
    }
  }

  /// 快速记一条：纸色的一块，打着一句；下面一排键
  private func capturePanel(typed: Bool) -> some View {
    let paper = NotePaper.all[0]
    let shape = RoundedRectangle(cornerRadius: 9, style: .continuous)
    return VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 4) {
        Image(systemName: "square.and.pencil").font(.system(size: 7, weight: .semibold))
          .foregroundStyle(Style.Family.notes)
        Text(HotKeyAction.noteCapture.title).font(.system(size: 7.5, weight: .semibold))
        Spacer(minLength: 0)
      }
      .foregroundStyle(.secondary)
      HStack(spacing: 0) {
        if typed {
          Text("周五前把报销单交给财务").font(.system(size: 8.5)).foregroundStyle(paper.ink)
        }
        Rectangle().fill(Style.brand).frame(width: 1, height: 10)
        Spacer(minLength: 0)
      }
      .padding(6)
      .frame(height: 34, alignment: .topLeading)
      .background(paper.paper, in: RoundedRectangle(cornerRadius: 5, style: .continuous))
      HStack(spacing: 6) {
        captureKey(["↩"], "记下")
        captureKey(["⌘", "1"], "新便签")
        captureKey(
          ["Esc"],
          LocalizedStringResource(
            "pane.notes.captureClose", defaultValue: "收起", comment: "设置演示：快速记一条底下 Esc 那颗键做什么"))
      }
      .paneSpot(Spot.keys)
    }
    .padding(8)
    .frame(width: 188, alignment: .leading)
    .background(Color(nsColor: .windowBackgroundColor), in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 8, y: 3)
    .paneDim(in: [Spot.keys, Spot.capture])
  }

  private func captureKey(_ keys: [String], _ title: LocalizedStringResource) -> some View {
    HStack(spacing: 2) {
      ForEach(keys, id: \.self) { PaneKey(text: $0) }
      Text(plain: title).font(.system(size: 6.5)).foregroundStyle(.secondary).lineLimit(1)
    }
  }

  // MARK: 导出、导入

  /// 访达窗口：新建的「Kitty Tools 便签 日期」文件夹里一条一个 .md，旁边 attachments
  private var exportScene: some View {
    let landed = step >= 2
    return ZStack(alignment: .topLeading) {
      PaneDesk()
      deck(.collapsed)
      finder(files: landed ? 4 : 0)
        .offset(x: 12, y: 50)
      if step == 1 {
        HStack(spacing: -10) {
          ForEach(Array(Self.samples.prefix(3).enumerated()), id: \.offset) { index, sample in
            RoundedRectangle(cornerRadius: 3, style: .continuous).fill(Self.paper(sample).paper)
              .overlay(
                RoundedRectangle(cornerRadius: 3, style: .continuous).strokeBorder(
                  Self.paper(sample).strip, lineWidth: 0.8)
              )
              .frame(width: 24, height: 20)
              .rotationEffect(.degrees(Double(index - 1) * 8))
          }
        }
        .shadow(color: .black.opacity(0.2), radius: 3, y: 1)
        .offset(x: 150, y: 70)
        .transition(.opacity)
      }
    }
  }

  /// 访达里的那个文件夹（导出写的；导入从这里拖）
  private func finder(files: Int) -> some View {
    let name = NoteMarkdownFiles.folderName()
    let titles = Self.samples.prefix(files).map { String(localized: $0.title) + ".md" }
    return PaneWindow(title: Text(verbatim: name), size: CGSize(width: 200, height: 96)) {
      HStack(alignment: .top, spacing: 8) {
        fileItem(PaneFileIcon(type: .folder), name: "attachments")
          .opacity(files > 0 ? 1 : 0)
        ForEach(titles, id: \.self) { title in
          fileItem(PaneFileIcon(type: Self.markdown), name: title)
            .transition(.scale(scale: 0.6).combined(with: .opacity))
        }
        Spacer(minLength: 0)
      }
      .padding(8)
    }
    .paneSpot(Spot.folder, also: [Spot.files])
  }

  static let markdown = UTType(filenameExtension: "md") ?? .plainText

  private func fileItem(_ icon: PaneFileIcon, name: String) -> some View {
    VStack(spacing: 2) {
      icon.frame(width: 24, height: 24)
      Text(verbatim: name).font(.system(size: 5.5)).lineLimit(2).multilineTextAlignment(.center)
        .frame(width: 36)
    }
  }

  /// 导进来的两条
  static let importedSamples: [Sample] = [
    Sample(title: "会议纪要", paper: 3, excerpt: "下季度路线图：先做同步，再做插件"),
    Sample(title: "菜谱", paper: 6, excerpt: "番茄炒蛋：先炒蛋，再下番茄"),
  ]

  /// 几个 .md 拖进全部便签窗口，最上面多出两条新便签（亮一下）
  private var importScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      allNotesWindow(new: step >= 2 ? 2 : 0).offset(x: 10, y: 18)
      if step < 2 {
        HStack(spacing: 2) {
          ForEach(0..<2, id: \.self) { _ in
            PaneFileIcon(type: Self.markdown).frame(width: 22, height: 22)
          }
        }
        .paneSpot(Spot.files)
        .offset(x: step == 0 ? 170 : 40, y: step == 0 ? 130 : 60)
        .transition(.opacity)
      }
    }
  }
}
