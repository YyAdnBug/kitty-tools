// 设置 › 截图在右边演示窗格里的画面（2026-12-18 推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面：一扇 Safari 开着一篇徒步路线的网页，右边一列桌面图标。按行分四种场景（同一种场景里扫过只是那一圈挪）：
// - 框选（没停在哪一行、按键、识字，和「框选与截取」子页框选时那几行）：选区外压暗（保持原色时不压），选区一圈强调色、
//   左上角尺寸胶囊、底下两段深色 HUD 工具栏（真的那一套符号：十个标注工具 ｜ 撤销重做；识字 ▾、翻译 ▾、长截图、录屏、钉图 ｜
//   存储 ▾ ｜ 取消、拷贝），照「工具栏位置」靠右或居中；放大镜（照档位画色值）、顶上的操作提示、悬停时认出的那一块、
//   识字以后标在图上的字（在图上选字 / 整段拷走）；按键停在行上循环演拖动框选 → 按 1 画方框 → ↩ 拷贝
// - 截完以后（截完图放哪、叫出晾衣绳、截图拷贝为、快速保存到、快门声）：角落的缩略图 / 菜单栏下面的晾衣绳 / 只闪一下，
//   菜单栏上认的那一段和绳子滑下来，粘进「信息」里是一张图还是一个文件，存进访达里那个文件夹，咔嚓一声
// - 截下来的图、截图历史两个子页的场景在 ScreenshotSubpagePane.swift（同一个视图的 extension）
// 一切是摆出来的：不截屏、不读剪贴板、不碰保存的文件夹（名字是选的那一刻存下的）、不写偏好。

import SwiftUI
import UniformTypeIdentifiers

struct ScreenshotPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.screenshotPlacement) var placement = Prefs.ShotPlacement.corner.rawValue
  @AppStorage(Prefs.clotheslineReveal) var reveal = Prefs.ClotheslineReveal.left.rawValue
  @AppStorage(Prefs.screenshotCopyAs) var copyAs = "image"
  @AppStorage(Prefs.screenshotSavesJPEG) var savesJPEG = false
  @AppStorage(Prefs.screenshotPicksText) var picksText = false
  @AppStorage(Prefs.screenshotSaveDirectory) var savedDirectory: String?
  @AppStorage(Prefs.screenshotSaveDirectoryName) var savedName: String?
  @AppStorage(Prefs.screenshotShutterSound) var shutter = true
  @AppStorage(ShotKey.rectangle.prefsKey) var rectangleKey: Data?
  @AppStorage(ShotKey.save.prefsKey) var saveKey: Data?
  @AppStorage(Prefs.screenshotLoupe) var loupe = Prefs.Loupe.full.rawValue
  @AppStorage(Prefs.screenshotToolbarAlign) var toolbarAlign = "right"
  @AppStorage(Prefs.screenshotFindsElements) var findsElements = false
  @AppStorage(Prefs.screenshotFindsWebElements) var findsWeb = false
  @AppStorage(Prefs.screenshotKeepsColors) var keepsColors = false
  @AppStorage(Prefs.screenshotShowsHint) var showsHint = true
  @AppStorage(Prefs.screenshotCornerRadius) var cornerRadius = Prefs.screenshotCornerRadiusDefault
  @AppStorage(Prefs.screenshotWindowShadow) var windowShadow = true
  @AppStorage(Prefs.screenshotCursor) var cursor = false
  @AppStorage(Prefs.captureHideDesktopIcons) var hidesIcons = false
  @AppStorage(Prefs.shotHistory) var keepsHistory = true
  @AppStorage(Prefs.shotHistoryDays) var historyDays = 30
  @AppStorage(Prefs.shotHistoryMegabytes) var historyMegabytes = 2 * 1024
  @Environment(\.accessibilityReduceMotion) var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case toolbar, loupe, hint, element, dim, icons, ocr, keys
    case placed, zone, chat, folder, speaker
    case shot, pointer, history, old, storage, window, trash
  }

  static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .screenshotPlacement?:
      PanePoint(
        spot: Spot.placed, tag: "截完的图", note: "角落留一张缩略图，能拖出、钉图；晾衣绳挂在屏幕顶上，最多 8 张；都不要就只闪一下。")
    case .screenshotClotheslineReveal?:
      PanePoint(
        spot: Spot.zone, tag: "停在这一段", note: "指针在菜单栏这一段停住一会儿，晾衣绳就从菜单栏后面滑下来。",
        beats: [1000, 2200])
    case .screenshotCopyAs?:
      PanePoint(
        spot: Spot.chat, tag: "粘贴出来的", note: "拷成图像，粘进去是一张图；拷成文件，粘进去是一个图片文件，只认文件的地方也收得下。")
    case .screenshotPicksText?:
      PanePoint(
        spot: Spot.ocr, tag: "认出来的字", note: "工具栏的「识字」：拷贝全部文字是认出来整段拷走；在图上选字是拖着挑几句，⌘C 拷贝。")
    case .screenshotSaveFolder?:
      PanePoint(
        spot: Spot.folder, tag: "快速保存到", note: "按 ⌘S 或点「存储」，截图直接存进这个文件夹；录屏、录音也存这里。",
        beats: [900, 2200])
    case .screenshotShutter?:
      PanePoint(
        spot: Spot.speaker, tag: "快门声", note: "拷贝、存储、钉图的那一下咔嚓一声；截图翻译、识字不出声。",
        beats: [800, 300, 1800])
    case .screenshotKeys?:
      PanePoint(
        spot: Spot.keys, tag: "按的键", note: "拖动框选，数字键换标注工具，↩ 拷贝、Esc 取消；速查表里列着全部。",
        beats: [1000, 1200, 1800])
    case .screenshotEditKeys?:
      PanePoint(
        spot: Spot.keys, tag: "截图时的键", note: "框选、标注时按的这些键在快捷键页里改，工具栏上的提示跟着变。")
    default:
      subpagePoint(item)
        ?? PanePoint(title: "截图现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  enum Scene { case select, after, shot, history }

  var scene: Scene {
    switch item {
    case .screenshotPlacement?, .screenshotClotheslineReveal?, .screenshotCopyAs?,
      .screenshotSaveFolder?, .screenshotShutter?, .screenshotUploadService?,
      .screenshotUploadAuto?, .screenshotUploadFormat?:
      .after
    case .screenshotCorners?, .screenshotWindowShadow?, .screenshotCursor?: .shot
    case .screenshotHistory?, .screenshotHistoryDays?, .screenshotHistorySize?,
      .screenshotHistoryOpen?, .screenshotHistoryClear?:
      .history
    default: .select
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      switch scene {
      case .select: selectScene
      case .after: afterScene
      case .shot: shotScene
      case .history: historyScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    // 改了设置：从原来的样子过渡到新的样子；减弱动态效果时一下子换
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  /// 读到的这些设置：任何一样变了，画面照 settle 过渡过去
  private var changes: [String] {
    [
      placement, reveal, copyAs, "\(savesJPEG)", "\(picksText)", savedDirectory ?? "-",
      "\(shutter)", loupe, toolbarAlign, "\(findsElements)", "\(findsWeb)", "\(keepsColors)",
      "\(showsHint)", "\(cornerRadius)", "\(windowShadow)", "\(cursor)", "\(hidesIcons)",
      "\(keepsHistory)", "\(historyDays)", "\(historyMegabytes)",
    ]
  }

  // MARK: 网页那扇窗口

  /// Safari 窗口：左上角、大小（画面坐标）
  static let window = CGRect(x: 8, y: 16, width: 210, height: 150)
  /// 网页里几块的位置（画面坐标）：侧栏、头图、标题、正文三行
  static let sidebar = CGRect(x: 8, y: 30, width: 46, height: 136)
  static let hero = CGRect(x: 60, y: 36, width: 150, height: 44)
  static let heading = CGRect(x: 60, y: 84, width: 150, height: 10)
  static func bodyLine(_ index: Int) -> CGRect {
    CGRect(x: 60, y: 97 + CGFloat(index) * 9, width: 150, height: 8)
  }
  /// 框好的选区：头图、标题和正文头两行
  static let selection = CGRect(x: 56, y: 32, width: 158, height: 85)

  /// 一扇 Safari：侧栏（收藏夹、阅读列表…）+ 一篇徒步路线的网页（头图、标题、三行正文）
  var safari: some View {
    PaneWindow(title: Text("城郊徒步路线：十二条周末小路"), size: Self.window.size) {
      HStack(spacing: 0) {
        VStack(alignment: .leading, spacing: 5) {
          // Safari 中文界面叫「个人收藏」（不是剪贴板的收藏夹）
          sidebarRow("star", "个人收藏")
          sidebarRow("eyeglasses", "阅读列表")
          sidebarRow("person.2", "与你共享")
          sidebarRow("clock", "历史记录")
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 4)
        .padding(.top, 6)
        .frame(width: Self.sidebar.width)
        .frame(maxHeight: .infinity, alignment: .top)
        .background(Color.primary.opacity(0.05))
        VStack(alignment: .leading, spacing: 0) {
          PaneWebHero()
            .frame(width: Self.hero.width, height: Self.hero.height)
            .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
            .padding(.top, 6)
          Text("城郊徒步路线：十二条周末小路")
            .font(.system(size: 7.5, weight: .bold))
            .lineLimit(1)
            .frame(height: Self.heading.height, alignment: .leading)
            .padding(.top, 4)
          VStack(alignment: .leading, spacing: 1) {
            Text("秋天的城郊最适合走一走，这十二条小路地铁都能到。").frame(height: 8)
            Text("最短的两公里，最长的要走上一整天。").frame(height: 8)
            Text("每条都写了起点、补给和回程的末班车。").frame(height: 8)
          }
          .font(.system(size: 6))
          .foregroundStyle(.secondary)
          .lineLimit(1)
          .padding(.top, 3)
          Spacer(minLength: 0)
        }
        .frame(width: Self.hero.width)
        .padding(.leading, 6)
        Spacer(minLength: 0)
      }
      .foregroundStyle(Color(nsColor: .textColor))
    }
  }

  private func sidebarRow(_ symbol: String, _ title: LocalizedStringResource) -> some View {
    HStack(spacing: 2.5) {
      Image(systemName: symbol).font(.system(size: 5.5)).foregroundStyle(
        Color(nsColor: .systemBlue)
      )
      .frame(width: 7)
      Text(plain: title).font(.system(size: 5.5)).lineLimit(1)
    }
  }

  /// 右边一列桌面图标（文件夹、PDF、照片）；截图时藏起来的话指着这一行画虚线
  var desktopIcons: some View {
    VStack(spacing: 4) {
      desktopIcon(.folder, "项目资料")
      desktopIcon(.pdf, "报价单.pdf")
      desktopIcon(.jpeg, "海边.jpg")
    }
    .frame(width: 30)
    .offset(x: 224, y: 18)
  }

  private func desktopIcon(_ type: UTType, _ name: LocalizedStringResource) -> some View {
    let hidden = hidesIcons && scene == .select
    return VStack(spacing: 1) {
      if hidden {
        PaneGhost(radius: 3).frame(width: 15, height: 15)
          .opacity(item == .screenshotHideDesktop ? 1 : 0)
      } else {
        PaneFileIcon(type: type).frame(width: 15, height: 15)
      }
      Text(plain: name).font(.system(size: 4.5, weight: .medium))
        .foregroundStyle(.white)
        .shadow(color: .black.opacity(0.6), radius: 0.5)
        .lineLimit(1)
        .opacity(hidden ? 0 : 1)
    }
    .paneSpot(Spot.icons)
  }

  // MARK: 框选

  /// 框选的这一刻处在哪一步：悬停认元素 / 拖着（放大镜、按键第 0 步）/ 框好了（工具栏出来）
  private enum Phase { case hover, dragging, framed }

  private var phase: Phase {
    switch item {
    case .screenshotElements?: .hover
    case .screenshotLoupe?: .dragging
    case .screenshotKeys?: step == 0 ? .dragging : .framed
    default: .framed
    }
  }

  /// 现在的选区：按键第 0 步还拖到一半
  private var selection: CGRect {
    phase == .dragging && item == .screenshotKeys
      ? CGRect(origin: Self.selection.origin, size: CGSize(width: 92, height: 54)) : Self.selection
  }

  /// 拷贝了（按键最后一步）：选区和工具栏收走，截下来的图飞到角落
  private var copied: Bool { item == .screenshotKeys && step >= 2 }

  var selectScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      desktopIcons
      safari.offset(x: Self.window.minX, y: Self.window.minY)
      if item == .screenshotPicksText { ocrMarks }
      if item == .screenshotKeys, step >= 1 { annotation }
      if !copied {
        scrim
        if phase == .hover { hovered } else { framed }
      }
      if copied { copiedCard }
      selectExtras
    }
  }

  /// 选区外压暗（保持原色时不压）：一层黑，挖掉选区（悬停时挖掉认出的那一块）
  private var scrim: some View {
    let hole = phase == .hover ? hoverRect : selection
    return ScreenshotPaneHole(hole: hole)
      .fill(.black.opacity(keepsColors ? 0 : 0.42), style: FillStyle(eoFill: true))
      .frame(width: Self.size.width, height: Self.size.height)
      // 压暗这一层不跟着淡（淡了整块屏幕就亮了）：指着保持原色时描整块
      .paneRing(Spot.dim)
      .allowsHitTesting(false)
  }

  /// 框好的选区：一圈强调色、四角把手、左上角尺寸胶囊，底下工具栏（拖着的时候还没有）
  private var framed: some View {
    let rect = selection
    return ZStack(alignment: .topLeading) {
      Rectangle().strokeBorder(Style.brand, lineWidth: 1)
        .frame(width: rect.width, height: rect.height)
        .overlay {
          ForEach(0..<4, id: \.self) { corner in
            Circle().fill(.white).overlay(Circle().strokeBorder(Style.brand, lineWidth: 0.8))
              .frame(width: 4, height: 4)
              .frame(
                maxWidth: .infinity, maxHeight: .infinity,
                alignment: [.topLeading, .topTrailing, .bottomLeading, .bottomTrailing][corner]
              )
              .padding(-2)
          }
        }
        .offset(x: rect.minX, y: rect.minY)
      sizeLabel(rect).offset(x: rect.minX, y: rect.minY - 10)
      if phase == .framed {
        toolbar
          .frame(
            width: toolbarAlign == "center" ? rect.midX * 2 : rect.maxX,
            alignment: toolbarAlign == "center" ? .center : .trailing
          )
          .offset(y: rect.maxY + 4)
          .transition(.opacity.combined(with: .scale(scale: 0.94, anchor: .top)))
      }
    }
  }

  /// 左上角那颗尺寸胶囊（Retina 屏上是两倍的像素）
  private func sizeLabel(_ rect: CGRect) -> some View {
    Text(verbatim: "\(Int(rect.width) * 8) × \(Int(rect.height) * 8)")
      .font(.system(size: 5.5, weight: .medium).monospacedDigit())
      .foregroundStyle(Color(nsColor: Style.HUD.text))
      .padding(.horizontal, 3.5)
      .frame(height: 8)
      .background(Color(nsColor: Style.HUD.fill), in: Capsule())
  }

  // MARK: 工具栏

  /// 两段深色 HUD：左段十个标注工具 ｜ 撤销、重做；右段识字 ▾、翻译 ▾、长截图、录屏、钉图 ｜ 存储 ▾ ｜ 取消、拷贝
  var toolbar: some View {
    HStack(spacing: 2) {
      hudBar {
        Image(systemName: "line.3.horizontal").font(.system(size: 3.5)).frame(width: 4)
          .foregroundStyle(Color(nsColor: Style.HUD.tertiaryText))
        ForEach(Annotation.Tool.allCases, id: \.self) { tool in
          toolButton(tool.symbol, lit: activeTool == tool)
        }
        hudSeparator
        toolButton("arrow.uturn.backward")
        toolButton("arrow.uturn.forward")
      }
      hudBar {
        toolButton("text.viewfinder", tinted: item == .screenshotPicksText && picksText)
        chevron
        toolButton("translate")
        chevron
        toolButton("rectangle.expand.vertical")
        toolButton("record.circle")
        toolButton("pin")
        hudSeparator
        toolButton("square.and.arrow.down")
        chevron
        hudSeparator
        toolButton("xmark")
        Image(systemName: "checkmark").font(.system(size: 4.5, weight: .bold))
          .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
          .frame(width: 8.5, height: 8.5)
          .background(Circle().fill(Color(nsColor: Style.Shot.accent)))
          .scaleEffect(item == .screenshotKeys && step >= 2 ? 0.85 : 1)
          .padding(.leading, 1)
      }
    }
    .fixedSize()
    .paneSpot(Spot.toolbar, also: [Spot.ocr, Spot.keys])
  }

  /// 按键演到第 1 步：方框那个工具亮着
  private var activeTool: Annotation.Tool? {
    item == .screenshotKeys && step >= 1 ? .rectangle : nil
  }

  private func hudBar(@ViewBuilder _ content: () -> some View) -> some View {
    HStack(spacing: 0.5) { content() }
      .padding(.horizontal, 2.5)
      .frame(height: 12)
      .background(
        Color(nsColor: Style.HUD.fill), in: RoundedRectangle(cornerRadius: 4.5, style: .continuous)
      )
      .overlay(
        RoundedRectangle(cornerRadius: 4.5, style: .continuous)
          .strokeBorder(Color(nsColor: Style.HUD.innerStroke), lineWidth: 0.4)
      )
      .shadow(color: .black.opacity(0.3), radius: 2, y: 1)
  }

  private func toolButton(_ symbol: String, lit: Bool = false, tinted: Bool = false) -> some View {
    Image(systemName: symbol)
      .font(.system(size: 4.8, weight: .semibold))
      .foregroundStyle(
        lit
          ? Color(nsColor: Style.Shot.onAccent)
          : tinted ? Color(nsColor: Style.Shot.accent) : Color(nsColor: Style.HUD.text)
      )
      .frame(width: 7.5, height: 8)
      .background {
        if lit {
          RoundedRectangle(cornerRadius: 2.5, style: .continuous)
            .fill(Color(nsColor: Style.Shot.accent))
        }
      }
  }

  private var chevron: some View {
    Image(systemName: "chevron.down").font(.system(size: 2.8, weight: .bold))
      .foregroundStyle(Color(nsColor: Style.HUD.secondaryText))
      .frame(width: 3.5)
  }

  private var hudSeparator: some View {
    Rectangle().fill(Color(nsColor: Style.HUD.separator)).frame(width: 0.5, height: 6)
      .padding(.horizontal, 1)
  }

  // MARK: 悬停时识别

  /// 认出的那一块：关着是整扇窗口，窗口里的元素是侧栏，连网页里的也认是那张头图
  private var hoverRect: CGRect {
    switch ScreenshotTab.ElementDetection(finds: findsElements, web: findsWeb) {
    case .off: Self.window
    case .windows: Self.sidebar
    case .web: Self.hero
    }
  }

  /// 悬停：那一块描一圈强调色、淡淡染一层（保持原色时只描边），指针停在它上面
  private var hovered: some View {
    let rect = hoverRect
    return ZStack(alignment: .topLeading) {
      RoundedRectangle(cornerRadius: rect == Self.window ? 7 : 3, style: .continuous)
        .fill(Style.brand.opacity(keepsColors ? 0 : 0.16))
        .overlay(
          RoundedRectangle(cornerRadius: rect == Self.window ? 7 : 3, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: 1.2)
        )
        .frame(width: rect.width, height: rect.height)
        .paneSpot(Spot.element)
        .offset(x: rect.minX, y: rect.minY)
      StageCursor().offset(x: rect.midX - 2, y: rect.midY - 2)
    }
  }

  // MARK: 按行另摆的

  @ViewBuilder private var selectExtras: some View {
    switch item {
    case .screenshotLoupe?: loupeView
    case .screenshotHint?: hint
    case .screenshotKeys?: keysStrip.offset(x: 8, y: Self.size.height - 26)
    case .screenshotEditKeys?: editKeysStrip.offset(x: 8, y: Self.size.height - 26)
    default: EmptyView()
    }
  }

  /// 放大镜：拖着的时候跟着指针（十字），一圈放大的像素、正中一格；带色值的下面一张小卡「#4F7FA6  C」
  private var loupeView: some View {
    let choice = Prefs.Loupe(rawValue: loupe) ?? .full
    let corner = CGPoint(x: selection.maxX, y: selection.maxY)
    return ZStack(alignment: .topLeading) {
      ScreenshotPaneCrosshair().stroke(.white, lineWidth: 0.8)
        .shadow(color: .black.opacity(0.5), radius: 0.5)
        .frame(width: 11, height: 11)
        .offset(x: corner.x - 5.5, y: corner.y - 5.5)
      if choice != .off {
        VStack(spacing: 3) {
          ZStack {
            PaneWebHero().scaleEffect(5, anchor: UnitPoint(x: 0.98, y: 0.98))
            Rectangle().strokeBorder(.white, lineWidth: 0.8).frame(width: 4, height: 4)
          }
          .frame(width: 34, height: 34)
          .clipShape(Circle())
          .overlay(Circle().strokeBorder(.white, lineWidth: 1.2))
          .shadow(color: .black.opacity(0.35), radius: 3, y: 1)
          if choice == .full {
            HStack(spacing: 3) {
              Text(verbatim: "#4F7FA6").font(.system(size: 5.5, weight: .medium).monospacedDigit())
              Text(verbatim: "C").font(.system(size: 4.5, weight: .semibold, design: .rounded))
                .padding(.horizontal, 2).background(
                  RoundedRectangle(cornerRadius: 1.5).fill(Color(nsColor: Style.HUD.chipFill)))
            }
            .foregroundStyle(Color(nsColor: Style.HUD.text))
            .padding(.horizontal, 4)
            .frame(height: 10)
            .background(Color(nsColor: Style.HUD.fill), in: Capsule())
            .transition(.opacity)
          }
        }
        .paneSpot(Spot.loupe)
        .offset(x: corner.x - 46, y: corner.y + 4)
        .transition(.opacity.combined(with: .scale(scale: 0.6, anchor: .topLeading)))
      } else {
        PaneGhost(radius: 17).frame(width: 34, height: 34)
          .paneSpot(Spot.loupe)
          .offset(x: corner.x - 46, y: corner.y + 4)
      }
    }
  }

  /// 顶上的操作提示（真的那几句：拖动框选 · 单击选中窗口 · 双击直接拷贝 · Esc 取消）；关着时那里一圈虚线
  private var hint: some View {
    Group {
      if showsHint {
        HStack(spacing: 3) {
          Text("拖动框选")
          Text(verbatim: "·").foregroundStyle(Color(nsColor: Style.HUD.tertiaryText))
          Text("单击选中窗口")
          Text(verbatim: "·").foregroundStyle(Color(nsColor: Style.HUD.tertiaryText))
          Text("双击直接拷贝")
          Text(verbatim: "·").foregroundStyle(Color(nsColor: Style.HUD.tertiaryText))
          Text("Esc 取消")
        }
        .font(.system(size: 5.5, weight: .medium))
        .foregroundStyle(Color(nsColor: Style.HUD.text))
        .lineLimit(1)
        .fixedSize()
        .padding(.horizontal, 6)
        .frame(height: 11)
        .background(Color(nsColor: Style.HUD.fill), in: Capsule())
        .transition(.opacity.combined(with: .move(edge: .top)))
      } else {
        PaneGhost(radius: 5.5).frame(width: 150, height: 11)
      }
    }
    .paneSpot(Spot.hint)
    .frame(width: Self.size.width)
    .offset(y: 13)
  }

  /// 识字以后：在图上选字时认出的每一行描一圈浅框、拖过的那一句选上；拷贝全部文字时整段都选上、角上一个「已拷贝」
  private var ocrMarks: some View {
    let lines = [Self.heading, Self.bodyLine(0), Self.bodyLine(1)]
    return ZStack(alignment: .topLeading) {
      ForEach(lines.indices, id: \.self) { index in
        let rect = lines[index].insetBy(dx: -1.5, dy: -0.5)
        let selected = picksText ? index == 1 : true
        RoundedRectangle(cornerRadius: 1.5, style: .continuous)
          .fill(Color(nsColor: .selectedTextBackgroundColor).opacity(selected ? 0.85 : 0))
          .overlay(
            RoundedRectangle(cornerRadius: 1.5, style: .continuous)
              .strokeBorder(.white.opacity(picksText && !selected ? 0.9 : 0), lineWidth: 0.6)
              .shadow(color: .black.opacity(0.3), radius: 0.5)
          )
          .frame(width: index == 0 ? 112 : rect.width * 0.86, height: rect.height)
          .paneSpot(Spot.ocr)
          .offset(x: rect.minX, y: rect.minY)
      }
      if picksText {
        Text("⌘C 拷贝").font(.system(size: 5, weight: .semibold))
          .foregroundStyle(Color(nsColor: Style.HUD.text))
          .padding(.horizontal, 3).frame(height: 8)
          .background(Color(nsColor: Style.HUD.fill), in: Capsule())
          .paneSpot(Spot.ocr)
          .offset(x: Self.bodyLine(0).minX + 96, y: Self.bodyLine(0).minY - 9)
      } else {
        FlyCardBadge(badge: .copied).scaleEffect(0.5)
          .frame(width: 11, height: 11)
          .paneSpot(Spot.ocr)
          .offset(x: Self.selection.maxX - 8, y: Self.selection.minY - 3)
      }
    }
  }

  /// 按 1 画的那个方框（框住标题）
  private var annotation: some View {
    let rect = Self.heading.insetBy(dx: -3, dy: -2.5)
    return RoundedRectangle(cornerRadius: 1, style: .continuous)
      .strokeBorder(Color(nsColor: .systemRed), lineWidth: 1.2)
      .frame(width: 120, height: rect.height)
      .offset(x: rect.minX, y: rect.minY)
      .transition(.opacity.combined(with: .scale(scale: 0.6, anchor: .topLeading)))
  }

  /// 拷贝了：截下来的那一张落在右下角（带方框）、角上一个对勾
  private var copiedCard: some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    return
      miniCapture
      .frame(width: 60, height: 32)
      .shotCard(shape)
      .overlay(alignment: .topTrailing) {
        FlyCardBadge(badge: .copied).scaleEffect(0.5).frame(width: 11, height: 11).offset(
          x: 4, y: -4)
      }
      .offset(x: Self.size.width - 70, y: Self.size.height - 44)
      .transition(.offset(x: -60, y: -60).combined(with: .scale(scale: 1.6)))
  }

  /// 截下来的那一块（头图、标题、一行字）缩小了画：角落的缩略图、晾衣绳、信息里的那张图共用
  var miniCapture: some View {
    VStack(alignment: .leading, spacing: 1.5) {
      PaneWebHero().frame(height: 18).clipShape(RoundedRectangle(cornerRadius: 1))
      Capsule().fill(Color.black.opacity(0.65)).frame(width: 34, height: 2)
      Capsule().fill(Color.black.opacity(0.3)).frame(width: 40, height: 1.5)
    }
    .padding(2.5)
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    .background(Color.white)
  }

  /// 按键（过程）：左下角一排键帽，演到哪一步哪个按下去：拖动 → 1（方框）→ ↩
  private var keysStrip: some View {
    let rect = HotKey.stored(rectangleKey, fallback: ShotKey.rectangle.defaultKey)?.display
    return HStack(spacing: 6) {
      keyStep(Text("拖动框选"), key: nil, on: step == 0)
      if let rect {
        keyStep(Text(verbatim: Annotation.Tool.rectangle.title), key: rect, on: step == 1)
      }
      keyStep(Text("拷贝"), key: "↩", on: step >= 2)
    }
    .paneSpot(Spot.keys)
  }

  /// 截图里的快捷键：照改过的写的几样（矩形、存储、钉图、拷贝）
  private var editKeysStrip: some View {
    let rect = HotKey.stored(rectangleKey, fallback: ShotKey.rectangle.defaultKey)?.display
    let save = HotKey.stored(saveKey, fallback: ShotKey.save.defaultKey)?.display
    return HStack(spacing: 6) {
      if let rect { keyStep(Text(verbatim: Annotation.Tool.rectangle.title), key: rect, on: false) }
      if let save { keyStep(Text("存储"), key: save, on: false) }
      keyStep(Text("拷贝"), key: "↩", on: false)
      keyStep(Text("取消"), key: "Esc", on: false)
    }
    .paneSpot(Spot.keys)
  }

  private func keyStep(_ title: Text, key: String?, on: Bool) -> some View {
    HStack(spacing: 2.5) {
      if let key { PaneKey(text: key, primary: on, pressed: on) }
      title.font(.system(size: 6, weight: on ? .semibold : .regular))
        .foregroundStyle(.white.opacity(on || key != nil ? 0.95 : 0.7))
        .lineLimit(1)
    }
    .fixedSize()
    .padding(.horizontal, 4)
    .frame(height: 14)
    .background(Color(nsColor: Style.HUD.fill), in: Capsule())
  }
}

/// 压暗那一层：整块减去挖掉的那一块（eoFill）；挖掉的那一块换的时候滑过去
nonisolated private struct ScreenshotPaneHole: Shape {
  var hole: CGRect

  var animatableData:
    AnimatablePair<AnimatablePair<CGFloat, CGFloat>, AnimatablePair<CGFloat, CGFloat>>
  {
    get {
      AnimatablePair(
        AnimatablePair(hole.origin.x, hole.origin.y),
        AnimatablePair(hole.size.width, hole.size.height))
    }
    set {
      hole = CGRect(
        x: newValue.first.first, y: newValue.first.second, width: newValue.second.first,
        height: newValue.second.second)
    }
  }

  func path(in rect: CGRect) -> Path {
    var path = Path(rect)
    path.addRect(hole)
    return path
  }
}

/// 拖着时的十字
nonisolated struct ScreenshotPaneCrosshair: Shape {
  func path(in rect: CGRect) -> Path {
    var path = Path()
    path.move(to: CGPoint(x: rect.midX, y: rect.minY))
    path.addLine(to: CGPoint(x: rect.midX, y: rect.maxY))
    path.move(to: CGPoint(x: rect.minX, y: rect.midY))
    path.addLine(to: CGPoint(x: rect.maxX, y: rect.midY))
    return path
  }
}

// MARK: 截完以后

extension ScreenshotPane {
  /// 快速保存的文件夹叫什么：选过的那个在访达里的名字；没选过 = 系统截屏的位置（只读它的偏好，不碰磁盘），都没有是桌面
  var folderName: String {
    if let name = SaveFolderName.of(directory: savedDirectory, name: savedName) { return name }
    if let path = UserDefaults(suiteName: "com.apple.screencapture")?.string(forKey: "location") {
      return (path as NSString).lastPathComponent
    }
    return String(localized: "桌面")
  }

  var afterScene: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      safari.offset(x: Self.window.minX, y: Self.window.minY)
      switch item {
      case .screenshotClotheslineReveal?: revealZone
      case .screenshotCopyAs?: messages
      case .screenshotSaveFolder?: finder
      case .screenshotShutter?: shutterMoment
      default: placed
      }
    }
  }

  /// 截完图放哪：角落一张缩略图 / 菜单栏下面的晾衣绳 / 只闪一下（那里一圈虚线）
  @ViewBuilder var placed: some View {
    switch Prefs.ShotPlacement(rawValue: placement) ?? .corner {
    case .corner: cornerCard(badge: nil)
    case .clothesline: clothesline.transition(.move(edge: .top).combined(with: .opacity))
    case .none:
      PaneGhost(radius: 4).frame(width: 64, height: 36)
        .paneSpot(Spot.placed)
        .offset(x: Self.size.width - 74, y: Self.size.height - 46)
    }
  }

  /// 角落的缩略图：截下来的那一块，阴影和描边同真的卡片；badge：存进了哪个文件夹（快速保存）
  func cornerCard(badge: String?) -> some View {
    let shape = RoundedRectangle(cornerRadius: 4, style: .continuous)
    return
      miniCapture
      .frame(width: 64, height: 36)
      .shotCard(shape)
      .overlay(alignment: .topTrailing) {
        if let badge {
          Label {
            Text(verbatim: badge)
          } icon: {
            Image(systemName: "folder.fill")
          }
          .font(.system(size: 5.5, weight: .semibold))
          .lineLimit(1)
          .fixedSize()
          .foregroundStyle(Color(nsColor: Style.Shot.onAccent))
          .padding(.horizontal, 4)
          .frame(height: 10)
          .background(Capsule().fill(Color(nsColor: Style.Shot.accent)))
          .offset(x: 5, y: -5)
          .transition(.scale(scale: 0.4).combined(with: .opacity))
        }
      }
      .paneSpot(Spot.placed, also: [Spot.folder, Spot.speaker])
      .offset(x: Self.size.width - 74, y: Self.size.height - 46)
  }

  /// 晾衣绳：菜单栏下面一根垂下来的绳子，三个强调色夹子夹着三张（刚截的那张在最右）
  var clothesline: some View {
    ZStack(alignment: .topLeading) {
      ScreenshotPaneRope().stroke(Color(white: 0.92), lineWidth: 0.8)
        .shadow(color: .black.opacity(0.35), radius: 0.8, y: 0.5)
        .frame(width: Self.size.width, height: 40)
      ForEach(0..<3, id: \.self) { index in
        let x = 46 + CGFloat(index) * 62
        let y = ScreenshotPaneRope.y(at: x, width: Self.size.width)
        let shape = RoundedRectangle(cornerRadius: 3, style: .continuous)
        Group {
          switch index {
          case 0: PanePhoto()
          case 1: ScreenshotPaneVideo()
          default: miniCapture
          }
        }
        .frame(width: 48, height: 28)
        .shotCard(shape)
        .rotationEffect(.degrees([-3, 2, -1.5][index]), anchor: .top)
        .offset(x: x - 24, y: y + 1.5)
        Capsule().fill(Style.brand).frame(width: 3, height: 7)
          .offset(x: x - 1.5, y: y - 2.5)
      }
    }
    // 绳子连三张卡那么大一块（里面的东西是挪过去的，不撑开它）
    .frame(width: Self.size.width, height: 62, alignment: .topLeading)
    .paneSpot(Spot.placed, also: [Spot.zone])
  }

  /// 叫出晾衣绳：菜单栏上认的那一段亮起来（刘海左边 / 右边 / 整条除了刘海 / 不用），指针停在那里，绳子滑下来
  var revealZone: some View {
    let choice = Prefs.ClotheslineReveal(rawValue: reveal) ?? .left
    let notch = CGRect(x: Self.size.width / 2 - 18, y: 0, width: 36, height: 9)
    let left = CGRect(x: 0, y: 0, width: notch.minX, height: PaneDesk<EmptyView>.menuBar)
    let right = CGRect(
      x: notch.maxX, y: 0, width: Self.size.width - notch.maxX, height: PaneDesk<EmptyView>.menuBar)
    let zones: [CGRect] =
      switch choice {
      case .left: [left]
      case .right: [right]
      case .whole: [left, right]
      case .off: []
      }
    let pointer = choice == .right ? CGPoint(x: 196, y: 3) : CGPoint(x: 62, y: 3)
    return ZStack(alignment: .topLeading) {
      if step >= 1, choice != .off {
        clothesline.transition(.move(edge: .top).combined(with: .opacity))
      }
      ForEach(zones.indices, id: \.self) { index in
        Rectangle().fill(Style.brand.opacity(0.32))
          .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 1))
          .frame(width: zones[index].width, height: zones[index].height)
          .offset(x: zones[index].minX)
      }
      .paneSpot(Spot.zone)
      if zones.isEmpty {
        PaneGhost(radius: 2).frame(width: Self.size.width - 4, height: 9).offset(x: 2)
          .paneSpot(Spot.zone)
      }
      UnevenRoundedRectangle(bottomLeadingRadius: 4, bottomTrailingRadius: 4, style: .continuous)
        .fill(.black)
        .frame(width: notch.width, height: notch.height)
        .offset(x: notch.minX)
      StageCursor().offset(x: pointer.x, y: pointer.y)
    }
  }

  /// 截图拷贝为：「信息」里粘进去的是一张图，还是一个 PNG / JPG 文件
  var messages: some View {
    let file = copyAs == "file"
    return PaneWindow(title: Text("林晓"), size: CGSize(width: 140, height: 124)) {
      VStack(alignment: .leading, spacing: 5) {
        Text("截一下那条路线给我看看？")
          .font(.system(size: 6))
          .padding(.horizontal, 5).padding(.vertical, 3)
          .background(Color.primary.opacity(0.09), in: RoundedRectangle(cornerRadius: 6))
          .lineLimit(1)
        Group {
          if file {
            HStack(spacing: 4) {
              PaneFileIcon(type: savesJPEG ? .jpeg : .png).frame(width: 18, height: 18)
              VStack(alignment: .leading, spacing: 1) {
                Text(savesJPEG ? "截图 2026-12-18 10.24.jpg" : "截图 2026-12-18 10.24.png")
                  .font(.system(size: 5.5, weight: .medium)).lineLimit(1)
                Text(
                  verbatim: (savesJPEG ? 286_000 : 1_240_000).formatted(.byteCount(style: .file))
                )
                .font(.system(size: 5)).foregroundStyle(.secondary)
              }
            }
            .padding(4)
            .background(
              Color(nsColor: .controlBackgroundColor), in: RoundedRectangle(cornerRadius: 6)
            )
            .overlay(RoundedRectangle(cornerRadius: 6).strokeBorder(Color.primary.opacity(0.12)))
            .frame(width: 104, alignment: .leading)
          } else {
            miniCapture.frame(width: 84, height: 48)
              .clipShape(RoundedRectangle(cornerRadius: 7, style: .continuous))
              .overlay(
                RoundedRectangle(cornerRadius: 7, style: .continuous)
                  .strokeBorder(Color.black.opacity(0.15), lineWidth: 0.5))
          }
        }
        .transition(.opacity.combined(with: .scale(scale: 0.9, anchor: .trailing)))
        .paneSpot(Spot.chat)
        .frame(maxWidth: .infinity, alignment: .trailing)
        Spacer(minLength: 0)
        HStack(spacing: 3) {
          Capsule().strokeBorder(Color.primary.opacity(0.2), lineWidth: 0.6)
            .frame(height: 10)
            .overlay(alignment: .leading) {
              Text("信息").font(.system(size: 5)).foregroundStyle(.tertiary).padding(.leading, 4)
            }
        }
      }
      .padding(6)
    }
    .offset(x: 108, y: 36)
  }

  /// 快速保存到：访达里那个文件夹，刚存的那张排在最前面、选中着；按的是存储键，角落的缩略图上一枚「文件夹名」
  var finder: some View {
    let key = HotKey.stored(saveKey, fallback: ShotKey.save.defaultKey)?.display
    let saved = step >= 1
    return ZStack(alignment: .topLeading) {
      ScreenshotPaneFinder(
        folder: folderName,
        rows: (saved ? [(UTType.png, Text("截图 2026-12-18 10.24.png"))] : [])
          + [
            (.png, Text("截图 2026-12-17 18.02.png")), (.mpeg4Movie, Text("录屏 2026-12-16 09.30.mp4")),
            (.pdf, Text("报价单.pdf")),
          ],
        selected: saved ? 0 : nil
      )
      .paneSpot(Spot.folder)
      .offset(x: 12, y: 74)
      cornerCard(badge: saved ? folderName : nil)
      if let key, !saved {
        PaneKey(text: key, primary: true, pressed: true).scaleEffect(1.3)
          .offset(x: Self.size.width - 60, y: Self.size.height - 58)
      }
    }
  }

  /// 快门声：选区闪一下白，旁边喇叭散出声波（关着是斜杠的喇叭），截下来的落到角落
  var shutterMoment: some View {
    let rect = Self.selection
    return ZStack(alignment: .topLeading) {
      if step < 2 {
        Rectangle().fill(.white.opacity(step == 1 ? 0.85 : 0))
          .overlay(Rectangle().strokeBorder(Style.brand, lineWidth: 1))
          .frame(width: rect.width, height: rect.height)
          .offset(x: rect.minX, y: rect.minY)
          .transition(.opacity)
      } else {
        cornerCard(badge: nil).transition(.offset(x: -60, y: -60).combined(with: .opacity))
      }
      Image(
        systemName: !shutter
          ? "speaker.slash.fill" : step >= 1 ? "speaker.wave.3.fill" : "speaker.fill"
      )
      .font(.system(size: 11, weight: .medium))
      .foregroundStyle(shutter ? AnyShapeStyle(Style.brand) : AnyShapeStyle(.secondary))
      .contentTransition(.symbolEffect(.replace))
      .frame(width: 30, height: 24)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
      .paneSpot(Spot.speaker)
      .offset(x: Self.size.width - 36, y: 22)
    }
  }
}

/// 访达里的一个文件夹（录制页「保存到」也用）：标题是文件夹名，一行一个文件（图标 + 名字），刚存进来的那行选中着
struct ScreenshotPaneFinder: View {
  let folder: String
  let rows: [(type: UTType, name: Text)]
  var selected: Int? = nil

  var body: some View {
    PaneWindow(title: Text(verbatim: folder), size: CGSize(width: 150, height: 92)) {
      VStack(alignment: .leading, spacing: 1) {
        ForEach(rows.indices, id: \.self) { index in
          HStack(spacing: 4) {
            PaneFileIcon(type: rows[index].type).frame(width: 11, height: 11)
            rows[index].name.font(.system(size: 5.5)).lineLimit(1)
            Spacer(minLength: 0)
          }
          .foregroundStyle(index == selected ? Color.white : Color(nsColor: .textColor))
          .padding(.horizontal, 3)
          .frame(height: 13)
          .background(
            RoundedRectangle(cornerRadius: 3).fill(
              index == selected ? Color(nsColor: .selectedContentBackgroundColor) : .clear)
          )
          .transition(.opacity.combined(with: .move(edge: .top)))
        }
      }
      .padding(4)
    }
  }
}

/// 晾衣绳：两头挂在菜单栏下面，中间垂下来
nonisolated struct ScreenshotPaneRope: Shape {
  /// 绳子在 x 处多高（同 path 的二次曲线）
  static func y(at x: CGFloat, width: CGFloat) -> CGFloat {
    let t = x / width
    return 13 * (1 - t) * (1 - t) + 2 * 31 * t * (1 - t) + 13 * t * t
  }

  func path(in rect: CGRect) -> Path {
    var path = Path()
    path.move(to: CGPoint(x: rect.minX, y: 13))
    path.addQuadCurve(to: CGPoint(x: rect.maxX, y: 13), control: CGPoint(x: rect.midX, y: 31))
    return path
  }
}

/// 一段录好的视频的样子：深色画面、正中播放符号、左下角时长（同角落的视频卡）
struct ScreenshotPaneVideo: View {
  var body: some View {
    ZStack {
      LinearGradient(
        colors: [Color(white: 0.24), Color(white: 0.12)], startPoint: .top, endPoint: .bottom)
      Image(systemName: "play.fill").font(.system(size: 6, weight: .bold))
        .foregroundStyle(Color(nsColor: Style.HUD.text))
        .frame(width: 11, height: 11)
        .background(Color(nsColor: Style.HUD.fill), in: Circle())
      Text(verbatim: "0:12").font(.system(size: 4.5, weight: .semibold).monospacedDigit())
        .foregroundStyle(Color(nsColor: Style.HUD.text))
        .padding(.horizontal, 2).frame(height: 6)
        .background(Color(nsColor: Style.HUD.fill), in: Capsule())
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomLeading)
        .padding(2)
    }
  }
}
