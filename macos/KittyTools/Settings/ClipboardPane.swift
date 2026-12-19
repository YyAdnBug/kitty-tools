// 设置 › 剪贴板在右边演示窗格里的画面（2026-12-18 改右侧窗格，试点第一页；骨架在 SettingsDemoPane.swift）。
// 一小块写实的桌面，剪贴板面板照现在的设置画：搜索框（开着「搜索框右边显示收藏和收藏夹」时右边一排全部 / 收藏 / 收藏夹）、
// 五条真样子的记录（备忘录里的会议、截图、网页链接、终端里的命令、一条收藏的回复，各配那个 App 的图标和时间）、选中那条
// （开着「选中时原地展开预览」时原地多露一行）、图片条（开着「列表里直接显示图片」时是一张小图）、链接条（开着「链接显示网页
// 标题和图片」时是网页标题 + 配图）、底栏按键；「面板样式」选卡片时换成屏幕底部一排卡片。停在哪一行描哪一块，有几行另摆上一样东西：
// - 面板位置：左下角一小块屏幕，画面板出现在哪（同那一行的缩略图）
// - 单击条目直接粘贴 / 默认粘贴为纯文本：右边一扇文稿窗口，演单击一条、按 ↩ 之后粘进去的样子（带格式的几段 / 纯文本）
// - 保留普通历史 / 自动清空 / 立即清空：列表里过期的（或全部普通的）那几条淡出、落进右下角的废纸篓，带星的收藏留着
// - 图片最多占用 / 图片当前占用：左下角一条占用条，超了先删最旧的那张图
// - 不记录疑似密钥和银行卡号：复制一串卡号，开着被挡在外面、关着照样进历史
// - 不记录这些 App 里的复制：在「密码」里复制，不进历史
// 一切是摆出来的：不读剪贴板、真的历史和名单，不写偏好；App 图标是系统自带 App 的真图标（只读）。

import SwiftUI

struct ClipboardPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.clipboardStyle) private var style = "list"
  @AppStorage(Prefs.clipboardPanelPosition) private var position = "top"
  @AppStorage(Prefs.clipboardListTabs) private var listTabs = false
  @AppStorage(Prefs.clipboardShowPreview) private var lens = true
  @AppStorage(Prefs.clipboardImageRows) private var imageRows = true
  @AppStorage(Prefs.clipboardLinkPreview) private var linkPreview = true
  @AppStorage(Prefs.clipboardPasteOnClick) private var pasteOnClick = false
  @AppStorage(Prefs.clipboardPastePlain) private var pastePlain = false
  @AppStorage(Prefs.clipboardBlockSensitive) private var blockSensitive = true
  @AppStorage(Prefs.clipboardRetentionDays) private var retentionDays = 7
  @AppStorage(Prefs.clipboardImageBudgetMB) private var imageBudgetMB = 512
  @AppStorage(Prefs.clipboardClearOnQuit) private var clearOnQuit = false
  @AppStorage(Prefs.clipboardClearOnLock) private var clearOnLock = false
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case panel, position, tabs, lens, image, link, doc, history, storage, sensitive, excluded
  }

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .clipboardStyle?:
      PanePoint(
        spot: Spot.panel, tag: "面板", note: "列表贴在屏幕上方；卡片是屏幕底部一排，一屏看到的更多。")
    case .clipboardPanelPosition?:
      PanePoint(
        spot: Spot.position, tag: "出现在哪",
        note: "屏幕上方是鼠标所在屏幕的上方正中，跟随鼠标是光标旁边，上次位置是上次拖到的地方。")
    case .clipboardListTabs?:
      PanePoint(
        spot: Spot.tabs, tag: "收藏 / 收藏夹", note: "搜索框右边多一排全部、收藏、收藏夹，点一下就筛，不用按 Tab 轮着换。")
    case .clipboardLens?:
      PanePoint(spot: Spot.lens, tag: "原地展开", note: "选中一条时，它在列表里原地展开，多露出几行内容。")
    case .clipboardImageRows?:
      PanePoint(spot: Spot.image, tag: "图片", note: "图片条目直接显示成一张小图，不只写「图片」。")
    case .clipboardLinkPreview?:
      PanePoint(spot: Spot.link, tag: "网页标题和图片", note: "链接显示网页的标题和配图；选中链接时才联网读取。")
    case .clipboardPasteOnClick?:
      PanePoint(
        spot: Spot.doc, tag: "粘进去的地方", note: "单击一条就粘贴到原来的 App，不用再按 ↩。",
        beats: [700, 250, 1800])
    case .clipboardPastePlain?:
      PanePoint(
        spot: Spot.doc, tag: "粘出来的样子", note: "按 ↩ 粘出来的是不带格式的纯文本；⌥↩ 保留格式。",
        beats: [700, 250, 1800])
    case .clipboardBlockSensitive?:
      PanePoint(
        spot: Spot.sensitive, tag: "疑似卡号", note: "复制的像银行卡号、密钥这类内容不进历史。",
        beats: [700, 600, 1800])
    case .clipboardRetention?:
      PanePoint(
        spot: Spot.history, tag: "普通历史", note: "超过这么久的普通历史自动删掉；带星的收藏和片段一直留着。",
        beats: [900, 700, 1800])
    case .clipboardAutoClear?:
      PanePoint(
        spot: Spot.history, tag: "普通历史", note: "退出 App 或锁屏时清空普通历史；收藏和片段留着。",
        beats: [900, 700, 1800])
    case .clipboardClearNow?:
      PanePoint(
        spot: Spot.history, tag: "普通历史", note: "现在就清空普通历史；收藏和片段留着。",
        beats: [900, 700, 1800])
    case .clipboardImageBudget?:
      PanePoint(
        spot: Spot.storage, tag: "图片占用", note: "普通历史里的图片超过上限时，先删最旧的；收藏的图片不算。",
        beats: [900, 700, 1800])
    case .clipboardImageUsage?:
      PanePoint(spot: Spot.storage, tag: "图片占用", note: "普通历史里的图片现在占了多少；收藏留下的另算。")
    case .clipboardExcludedApps?:
      PanePoint(
        spot: Spot.excluded, tag: "名单里的 App", note: "在名单里的 App 里复制的内容不进历史。",
        beats: [700, 500, 1800])
    default:
      PanePoint(
        title: "剪贴板面板现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  /// 画面多大（SettingsPaneCard.picture）
  private static let size = SettingsPaneCard.picture
  /// 列表面板的左上角、宽
  private static let panelOrigin = CGPoint(x: 16, y: 13)
  private static let panelWidth: CGFloat = 224

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk()
      if style == "cards" { shelf } else { listPanel }
      extras
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    // 改了设置：从原来的样子过渡到新的样子
    // 减弱动态效果：一下子换（这里挪的、长的都是位置和大小）
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: [style, position, "\(listTabs)", "\(lens)", "\(imageRows)", "\(linkPreview)"]
    )
    .animation(
      reduceMotion ? nil : Style.Motion.pop.curve,
      value: [
        "\(pasteOnClick)", "\(pastePlain)", "\(blockSensitive)", "\(retentionDays)",
        "\(imageBudgetMB)", "\(clearOnQuit)", "\(clearOnLock)",
      ]
    )
    .accessibilityHidden(true)
  }

  /// 按行另摆的东西
  @ViewBuilder private var extras: some View {
    switch item {
    case .clipboardPanelPosition?: positionMap
    case .clipboardPasteOnClick?, .clipboardPastePlain?:
      document.offset(x: 132, y: 40)
    case .clipboardRetention?, .clipboardAutoClear?, .clipboardClearNow?:
      trash
      if item != .clipboardRetention { clearTrigger.offset(x: 10, y: Self.size.height - 26) }
    case .clipboardImageBudget?, .clipboardImageUsage?:
      trash
      storageBar.offset(x: 10, y: Self.size.height - 42)
    case .clipboardBlockSensitive?: sensitiveCopy
    case .clipboardExcludedApps?: excludedCopy
    default: EmptyView()
    }
  }

  // MARK: 记录

  /// 一条记录：哪个 App、写什么、多久前、收没收藏
  private enum Clip: Hashable {
    case meeting, image, link, code, reply, card
  }

  /// 面板里现在有哪几条（过程演到哪一步：过期的删掉、卡号进来）
  private var clips: [Clip] {
    var clips: [Clip] = [.meeting, .image, .link, .code, .reply]
    if expired.isEmpty == false, step >= 2 { clips.removeAll { expired.contains($0) } }
    if item == .clipboardBlockSensitive, !blockSensitive, step >= 2 {
      clips.insert(.card, at: 0)
      clips.removeLast()
    }
    return clips
  }

  /// 这一行演的时候要删掉哪几条：保留天数过了的普通条目、清空时的全部普通条目、超出图片上限时的那张图（收藏的不删）
  private var expired: Set<Clip> {
    switch item {
    case .clipboardRetention?:
      retentionDays == 0 ? [] : retentionDays == 1 ? [.link, .code] : [.code]
    case .clipboardAutoClear? where clearOnQuit || clearOnLock: [.meeting, .image, .link, .code]
    case .clipboardClearNow?: [.meeting, .image, .link, .code]
    case .clipboardImageBudget? where imageBudgetMB != 0: [.image]
    default: []
    }
  }

  /// 第 1 步：要删的几条先标出来
  private var marking: Bool { step == 1 && !expired.isEmpty }

  /// 选中的是哪一条（单击粘贴关着时，单击换了选中）
  private var selected: Clip {
    item == .clipboardPasteOnClick && !pasteOnClick && step >= 2 ? .code : clips.first ?? .meeting
  }

  /// 多久前：代码那一条刚过保留期限（演保留多久时看得出删的是哪一条）
  private func age(_ clip: Clip) -> String {
    let minute: TimeInterval = 60
    let day: TimeInterval = 86_400
    let seconds: TimeInterval =
      switch clip {
      case .meeting, .card: 0
      case .image: 2 * minute
      case .link: day
      case .reply: 21 * day
      case .code:
        switch retentionDays {
        case 1: 2 * day
        case 30: 35 * day
        case 90: 120 * day
        case 365: 400 * day
        default: 8 * day
        }
      }
    return Date.now.addingTimeInterval(-seconds).formatted(
      .relative(presentation: .named, unitsStyle: .abbreviated))
  }

  private func icon(_ clip: Clip) -> PaneAppIcon {
    switch clip {
    case .meeting: PaneAppIcon(bundle: "com.apple.Notes", symbol: "note.text", color: .yellow)
    case .image:
      PaneAppIcon(
        bundle: "com.apple.screenshot.launcher", symbol: "camera.viewfinder", color: .gray)
    case .link: PaneAppIcon(bundle: "com.apple.Safari", symbol: "safari", color: .blue)
    case .code: PaneAppIcon(bundle: "com.apple.Terminal", symbol: "terminal", color: .black)
    case .reply: PaneAppIcon(bundle: "com.apple.MobileSMS", symbol: "message.fill", color: .green)
    case .card: PaneAppIcon(bundle: "com.apple.Safari", symbol: "safari", color: .blue)
    }
  }

  /// 各条在面板里属于哪几块（被指的不是这几块时淡下去）
  private func members(_ clip: Clip) -> [AnyHashable] {
    var ids: [AnyHashable] = [Spot.panel, Spot.history, Spot.doc]
    if clip == .image { ids.append(Spot.storage) }
    return ids
  }

  /// 各条自己被指的那一块
  private func spot(_ clip: Clip) -> Spot? {
    switch clip {
    case .meeting: .lens
    case .image: .image
    case .link: .link
    default: nil
    }
  }

  // MARK: 列表面板

  private var listPanel: some View {
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    return VStack(spacing: 0) {
      searchBar
      Hairline()
      VStack(spacing: 1) {
        ForEach(clips, id: \.self) { clip in
          rowMarked(clip)
            .transition(
              .asymmetric(
                insertion: .opacity.combined(with: .move(edge: .top)),
                removal: .offset(x: 70, y: 70).combined(with: .scale(scale: 0.3)).combined(
                  with: .opacity)))
        }
      }
      .padding(4)
      .paneRing(Spot.history)
      Hairline()
      footer
    }
    .frame(width: Self.panelWidth)
    .background(Self.panelFill, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
    .opacity(panelHidden ? 0 : 1)
    .scaleEffect(panelHidden ? 0.97 : 1, anchor: .top)
    .paneRing(Spot.panel)
    .offset(x: Self.panelOrigin.x, y: Self.panelOrigin.y)
  }

  /// 单击粘贴开着：单击之后面板收走
  private var panelHidden: Bool { item == .clipboardPasteOnClick && pasteOnClick && step >= 2 }

  /// 面板底：同真面板的浅 / 深
  private static let panelFill = Style.dynamic(
    light: NSColor(white: 0.985, alpha: 1), dark: NSColor(white: 0.17, alpha: 1))

  private var searchBar: some View {
    HStack(spacing: 5) {
      Image(systemName: "magnifyingglass").font(.system(size: 8.5, weight: .medium))
        .foregroundStyle(.secondary)
      Group { if listTabs { Text("搜索剪贴板") } else { Text("搜索剪贴板，Tab 筛选") } }
        .font(.system(size: 9)).foregroundStyle(.tertiary).lineLimit(1)
      Spacer(minLength: 4)
      if listTabs {
        tabs.transition(.opacity.combined(with: .scale(scale: 0.8, anchor: .trailing)))
      } else if item == .clipboardListTabs {
        // 关着时指着这一行：虚线框出那一排会长在哪
        Capsule().strokeBorder(.secondary, style: StrokeStyle(lineWidth: 0.8, dash: [2.5, 2]))
          .frame(width: 70, height: 15)
          .transition(.opacity)
      }
    }
    .padding(.horizontal, 8)
    .frame(height: 21)
    .paneSpot(Spot.tabs, also: [Spot.panel])
  }

  /// 全部 · 收藏 · 一个收藏夹：同真面板的范围标签（选中的强调色字 + 粉底）
  private var tabs: some View {
    HStack(spacing: 1) {
      tab(symbol: "tray.full", title: ClipboardPanelModel.Scope.all.titleResource, on: true)
      tab(symbol: "star", title: nil, on: false)
      tab(symbol: "folder", title: nil, on: false)
    }
    .padding(1.5)
    .background(Capsule().fill(Style.inputFill))
  }

  private func tab(symbol: String, title: LocalizedStringResource?, on: Bool) -> some View {
    HStack(spacing: 2) {
      Image(systemName: symbol).font(.system(size: 7))
      if let title { Text(plain: title).font(.system(size: 7.5, weight: .semibold)) }
    }
    .padding(.horizontal, 5)
    .frame(height: 13)
    .foregroundStyle(on ? Style.brandInk : Color.secondary)
    .background(Capsule().fill(on ? Style.brand.opacity(0.14) : .clear))
  }

  private func rowMarked(_ clip: Clip) -> some View {
    Group {
      if let spot = spot(clip) {
        row(clip).paneSpot(spot, also: members(clip))
      } else {
        row(clip).paneDim(in: members(clip))
      }
    }
  }

  /// 一条：App 图标、内容、（收藏的星）、多久前；选中的那条中性底，开着原地展开时多露一行
  private func row(_ clip: Clip) -> some View {
    let isSelected = clip == selected
    let doomed = marking && expired.contains(clip)
    return VStack(alignment: .leading, spacing: 2) {
      HStack(alignment: clip == .link && linkPreview ? .top : .center, spacing: 6) {
        icon(clip).frame(width: 13, height: 13)
        content(clip)
        Spacer(minLength: 4)
        if clip == .reply {
          Image(systemName: "star.fill").font(.system(size: 7))
            .foregroundStyle(Color(nsColor: .systemYellow))
        }
        Text(verbatim: age(clip)).font(.system(size: 7.5))
          .foregroundStyle(doomed ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.tertiary))
          .lineLimit(1)
      }
      if isSelected, clip == .meeting, lens {
        Text("会议室 3B，记得带上上一版的问题清单").font(.system(size: 8)).foregroundStyle(.secondary)
          .lineLimit(1)
          .padding(.leading, 19)
          .transition(.opacity)
      }
    }
    .padding(.horizontal, 5)
    .padding(.vertical, 2)
    .frame(minHeight: 17)
    .background(
      RoundedRectangle(cornerRadius: 5, style: .continuous)
        .fill(doomed ? Style.danger.opacity(0.12) : isSelected ? Style.selectedFill : .clear)
    )
    .overlay(alignment: .topLeading) {
      if clip == .code, item == .clipboardPasteOnClick { clickCursor }
    }
  }

  /// 文字类的几条写什么（列表、卡片各配字号）
  private func text(_ clip: Clip) -> Text {
    switch clip {
    case .meeting: Text("下周三上午 10 点评审会议，带上设计稿")
    case .image: Text("图片 \(String(1280))×\(String(720))")
    case .link: Text(verbatim: "https://trails.example.cn/autumn")
    case .code: Text(verbatim: "git commit -m \"fix: panel corners\"")
    case .reply: Text("收到，我晚点看一下")
    case .card: Text(verbatim: Self.cardNumber)
    }
  }

  /// 代码、卡号用等宽字
  private func monospaced(_ clip: Clip) -> Bool { clip == .code || clip == .card }

  @ViewBuilder private func content(_ clip: Clip) -> some View {
    switch clip {
    case .image where imageRows:
      HStack(spacing: 6) {
        PanePhoto().frame(width: 40, height: 20)
          .clipShape(RoundedRectangle(cornerRadius: 3, style: .continuous))
        Text(verbatim: "1280 × 720").font(.system(size: 8.5)).foregroundStyle(.secondary)
      }
    case .link where linkPreview:
      VStack(alignment: .leading, spacing: 2) {
        Text("城郊徒步路线：十二条周末小路").font(.system(size: 8.5, weight: .semibold)).lineLimit(1)
        HStack(spacing: 4) {
          PaneWebHero().frame(width: 22, height: 10)
            .clipShape(RoundedRectangle(cornerRadius: 2, style: .continuous))
          Text(verbatim: "trails.example.cn").font(.system(size: 7.5)).foregroundStyle(.tertiary)
        }
      }
    default:
      text(clip).font(
        .system(size: monospaced(clip) ? 8.5 : 9, design: monospaced(clip) ? .monospaced : .default)
      )
      .lineLimit(1)
    }
  }

  /// 底栏：条数 ｜ 粘贴 ↩ · 操作 ⌘K（演纯文本时 ↩ 按下去）
  private var footer: some View {
    let pressed = item == .clipboardPastePlain && step == 1
    return HStack(spacing: 4) {
      Text("\(clips.count) 条")
      Spacer()
      Text("粘贴")
      PaneKey(text: "↩", primary: true, pressed: pressed)
      Text(verbatim: "·").foregroundStyle(.tertiary)
      Text("操作")
      PaneKey(text: "⌘K")
    }
    .font(.system(size: 7.5))
    .foregroundStyle(.secondary)
    .padding(.horizontal, 8)
    .frame(height: 16)
    .paneDim(in: [Spot.panel, Spot.doc])
  }

  // MARK: 卡片样式

  /// 屏幕底部一排卡片：顶栏（搜索 + 范围标签，卡片样式一直有这一排）+ 四张卡
  private var shelf: some View {
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    let shown = clips.filter { $0 != .reply }.prefix(4)
    return VStack(spacing: 5) {
      HStack(spacing: 5) {
        Image(systemName: "magnifyingglass").font(.system(size: 8, weight: .medium))
          .foregroundStyle(.secondary)
        Text("搜索剪贴板").font(.system(size: 8.5)).foregroundStyle(.tertiary)
        Spacer(minLength: 4)
        tabs
      }
      .paneSpot(Spot.tabs, also: [Spot.panel])
      HStack(alignment: .top, spacing: 5) {
        ForEach(Array(shown), id: \.self) { clip in
          Group {
            if let spot = spot(clip) {
              card(clip).paneSpot(spot, also: members(clip))
            } else {
              card(clip).paneDim(in: members(clip))
            }
          }
          .transition(
            .offset(x: 60, y: 30).combined(with: .scale(scale: 0.3)).combined(with: .opacity))
        }
        Spacer(minLength: 0)
      }
      .paneRing(Spot.history)
    }
    .padding(6)
    .frame(width: Self.size.width - 12, height: 104, alignment: .top)
    .background(Self.panelFill, in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
    .opacity(panelHidden ? 0 : 1)
    .paneRing(Spot.panel)
    .offset(x: 6, y: Self.size.height - 110)
  }

  /// 一张卡：顶上一条来源 App 的颜色（图标 + 多久前），下面内容
  private func card(_ clip: Clip) -> some View {
    let shape = RoundedRectangle(cornerRadius: 6, style: .continuous)
    let isSelected = clip == selected
    return VStack(alignment: .leading, spacing: 0) {
      HStack(spacing: 3) {
        icon(clip).frame(width: 9, height: 9)
        Spacer(minLength: 0)
        Text(verbatim: age(clip)).font(.system(size: 6)).lineLimit(1)
      }
      .foregroundStyle(.white)
      .padding(.horizontal, 4)
      .frame(height: 13)
      .background(Color(nsColor: AppIcons.accentColor(for: icon(clip).bundle)))
      Group {
        switch clip {
        case .image: PanePhoto()
        case .link where linkPreview:
          VStack(alignment: .leading, spacing: 2) {
            PaneWebHero().frame(height: 22)
            Text("城郊徒步路线：十二条周末小路").font(.system(size: 6.5, weight: .semibold)).lineLimit(2)
              .padding(.horizontal, 3)
          }
        default:
          text(clip).font(.system(size: 7, design: monospaced(clip) ? .monospaced : .default))
            .lineLimit(4).padding(4)
        }
      }
      .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
    .frame(width: 54, height: 64)
    .background(Color(nsColor: .textBackgroundColor), in: shape)
    .clipShape(shape)
    .overlay(shape.hairlineBorder())
    .overlay {
      if isSelected { shape.strokeBorder(Style.brand, lineWidth: 1.5).padding(-1.5) }
    }
  }

  // MARK: 按行另摆的

  /// 面板出现在哪：左下角一小块屏幕（同那一行的缩略图，放大一点）
  private var positionMap: some View {
    PanelPositionThumbnail(position: position)
      .frame(width: 72, height: 46)
      .scaleEffect(1.25, anchor: .topLeading)
      .frame(width: 90, height: 57.5, alignment: .topLeading)
      .clipShape(RoundedRectangle(cornerRadius: 5, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 5, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.25), radius: 5, y: 2)
      .paneSpot(Spot.position)
      .offset(x: 12, y: Self.size.height - 70)
  }

  /// 文稿窗口：粘进去的那一行。带格式的是几段（加粗、红字、下划线），纯文本是一段普通字
  private var document: some View {
    let pasted =
      switch item {
      case .clipboardPasteOnClick?: pasteOnClick && step >= 2
      default: step >= 2
      }
    let flash = pasted && step == 2 && item != nil
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    return VStack(alignment: .leading, spacing: 0) {
      HStack(spacing: 3) {
        ForEach([Color.red, .yellow, .green], id: \.self) { color in
          Circle().fill(color.opacity(0.85)).frame(width: 4.5, height: 4.5)
        }
        Text("会议纪要").font(.system(size: 7, weight: .medium)).foregroundStyle(.secondary)
          .frame(maxWidth: .infinity)
          .padding(.trailing, 14)
      }
      .padding(.horizontal, 5)
      .frame(height: 13)
      Hairline()
      VStack(alignment: .leading, spacing: 3) {
        Text("评审要点").font(.system(size: 8, weight: .semibold))
        Text("1. 首页卡片改成两列").font(.system(size: 7.5))
        Text("2. 搜索框挪到顶上").font(.system(size: 7.5))
        pastedLine(pasted: pasted)
          .padding(.horizontal, 2)
          .padding(.vertical, 1)
          .background(
            RoundedRectangle(cornerRadius: 2).fill(Style.brand.opacity(flash ? 0.22 : 0)))
      }
      .foregroundStyle(Color(nsColor: .textColor))
      .padding(6)
      Spacer(minLength: 0)
    }
    .frame(width: 116, height: 92, alignment: .top)
    .background(Color(nsColor: .textBackgroundColor), in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 7, y: 3)
    .paneSpot(Spot.doc)
  }

  @ViewBuilder private func pastedLine(pasted: Bool) -> some View {
    if !pasted {
      Rectangle().fill(Style.brand).frame(width: 1, height: 9)
    } else if item == .clipboardPasteOnClick {
      Text(verbatim: "git commit -m \"fix: panel corners\"")
        .font(.system(size: 6.5, design: .monospaced)).lineLimit(1)
    } else if pastePlain {
      Text("下周三上午 10 点评审会议").font(.system(size: 7.5)).lineLimit(1)
    } else {
      // 带格式：照备忘录里的样子，加粗红字、普通、下划线三段
      (Text(
        LocalizedStringResource(
          "pane.clipboard.rich.day", defaultValue: "下周三", comment: "设置演示：带格式粘贴的第一段（加粗红字）")
      )
      .font(.system(size: 8.5, weight: .bold)).foregroundStyle(Color(nsColor: .systemRed))
        + Text(
          LocalizedStringResource(
            "pane.clipboard.rich.time", defaultValue: "上午 10 点", comment: "设置演示：带格式粘贴的第二段（普通）")
        )
        .font(.system(size: 7.5))
        + Text(
          LocalizedStringResource(
            "pane.clipboard.rich.event", defaultValue: "评审会议", comment: "设置演示：带格式粘贴的第三段（下划线）")
        )
        .font(.system(size: 8, design: .serif)).underline())
        .lineLimit(1)
    }
  }

  /// 单击条目：指针点在代码那一条上（挂在那一条上，跟着它的位置）
  private var clickCursor: some View {
    StageCursor()
      .scaleEffect(step == 1 ? 0.85 : 1, anchor: .topLeading)
      .offset(x: 80, y: 5)
  }

  /// 右下角的废纸篓：删的那一下跳一下
  private var trash: some View {
    Image(systemName: expired.isEmpty || step < 2 ? "trash" : "trash.fill")
      .font(.system(size: 14, weight: .regular))
      .foregroundStyle(.secondary)
      .symbolEffect(.bounce, value: step >= 2 && !expired.isEmpty)
      .frame(width: 30, height: 30)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
      .shadow(color: .black.opacity(0.2), radius: 4, y: 2)
      .paneDim(in: [Spot.history, Spot.storage])
      .offset(x: Self.size.width - 40, y: Self.size.height - 40)
  }

  /// 什么时候清：退出 / 锁屏 / 两样都（从不：灰的，不清）；立即清空是那个危险色按钮
  private var clearTrigger: some View {
    let lit = step >= 1 && !expired.isEmpty
    let now = item == .clipboardClearNow
    let choice = ClipboardTab.AutoClear(quit: clearOnQuit, lock: clearOnLock)
    let symbol =
      now ? "trash" : choice == .onLock ? "lock.fill" : choice == .never ? "nosign" : "power"
    return HStack(spacing: 4) {
      Image(systemName: symbol).font(.system(size: 8, weight: .semibold))
      if now {
        Text("立即清空普通历史…").font(.system(size: 8, weight: .medium))
      } else {
        Text(plain: choice.title).font(.system(size: 8, weight: .medium))
      }
    }
    .padding(.horizontal, 7)
    .frame(height: 18)
    .foregroundStyle(
      lit
        ? AnyShapeStyle(Style.onBrand) : now ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.primary)
    )
    .background(
      Capsule().fill(
        lit ? AnyShapeStyle(now ? Style.danger : Style.brand) : AnyShapeStyle(.regularMaterial))
    )
    .overlay(Capsule().hairlineBorder())
    .scaleEffect(lit && step == 1 ? 0.94 : 1)
    .paneDim(in: [Spot.history])
  }

  /// 图片占用：一条占用条，上限画一道竖线；超了（第 0 步）先删最旧的那张图，降到线下
  private var storageBar: some View {
    let limit = Double(imageBudgetMB)
    let usedMB: Double =
      item == .clipboardImageBudget && limit > 0 ? (step >= 2 ? limit * 0.78 : limit * 1.08) : 412
    let scale = max(limit * 1.25, 640)
    let over = limit > 0 && usedMB > limit
    let mb = { (value: Double) in (Int64(value) * 1_000_000).formatted(.byteCount(style: .file)) }
    return VStack(alignment: .leading, spacing: 4) {
      HStack(spacing: 4) {
        Image(systemName: "photo.on.rectangle").font(.system(size: 8))
        Text("图片").font(.system(size: 8, weight: .medium))
        Spacer(minLength: 4)
        Text(verbatim: limit > 0 ? "\(mb(usedMB)) / \(mb(limit))" : mb(usedMB))
          .font(.system(size: 7.5)).monospacedDigit()
          .foregroundStyle(over ? AnyShapeStyle(Style.danger) : AnyShapeStyle(.secondary))
      }
      GeometryReader { proxy in
        ZStack(alignment: .leading) {
          Capsule().fill(.primary.opacity(0.1))
          Capsule().fill(over ? Style.danger : Color(nsColor: .systemBlue))
            .frame(width: proxy.size.width * min(usedMB / scale, 1))
          if limit > 0 {
            Rectangle().fill(.primary.opacity(0.7)).frame(width: 1.5, height: 9)
              .offset(x: proxy.size.width * limit / scale - 0.75)
          }
        }
      }
      .frame(height: 6)
    }
    .padding(.horizontal, 8)
    .frame(width: 150, height: 32)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 7, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 7, style: .continuous).hairlineBorder())
    .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
    .paneSpot(Spot.storage)
  }

  /// 一串卡号（摆出来的，不是真的）
  private static let cardNumber = "6222 0200 1234 5678"

  /// 复制一串卡号：飞向面板，开着时被挡回来（盖停用标），关着时进历史成了第一条
  private var sensitiveCopy: some View {
    let landed = !blockSensitive && step >= 2
    let blocked = blockSensitive && step >= 2
    let x: CGFloat = step == 1 ? 104 : 128
    return HStack(spacing: 4) {
      Image(systemName: "creditcard.fill").font(.system(size: 9))
        .foregroundStyle(Style.Family.keyboard)
      Text(verbatim: Self.cardNumber).font(.system(size: 8, design: .monospaced))
        .foregroundStyle(Color(nsColor: .textColor))
    }
    .padding(.horizontal, 6)
    .frame(height: 20)
    .background(Color(nsColor: .textBackgroundColor), in: RoundedRectangle(cornerRadius: 5))
    .overlay(RoundedRectangle(cornerRadius: 5).hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 5, y: 2)
    .overlay(alignment: .topTrailing) {
      if blocked {
        Self.blockedBadge.offset(x: 6, y: -6).transition(.scale.combined(with: .opacity))
      }
    }
    .overlay(alignment: .bottomLeading) {
      if step == 0 { PaneKey(text: "⌘C", pressed: false).offset(x: -4, y: 14) }
    }
    .opacity(landed ? 0 : blocked ? 0.75 : 1)
    .scaleEffect(landed ? 0.5 : 1)
    .paneSpot(Spot.sensitive)
    .offset(x: x - (landed ? 60 : 0), y: landed ? 46 : Self.size.height - 50)
  }

  /// 在「密码」里复制：名单里的 App，不进历史（盖停用标）
  private var excludedCopy: some View {
    let blocked = step >= 2
    let shape = RoundedRectangle(cornerRadius: 7, style: .continuous)
    return VStack(alignment: .leading, spacing: 4) {
      HStack(spacing: 4) {
        PaneAppIcon(bundle: "com.apple.Passwords", symbol: "key.fill", color: .blue)
          .frame(width: 13, height: 13)
        Text("密码").font(.system(size: 8, weight: .semibold))
      }
      HStack(spacing: 4) {
        Text(verbatim: "••••••••••").font(.system(size: 8, design: .monospaced))
        Spacer(minLength: 0)
        PaneKey(text: "⌘C", pressed: step == 1)
      }
    }
    .foregroundStyle(Color(nsColor: .textColor))
    .padding(6)
    .frame(width: 96)
    .background(Color(nsColor: .textBackgroundColor), in: shape)
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.25), radius: 6, y: 2)
    .overlay(alignment: .topTrailing) {
      if blocked {
        Self.blockedBadge.offset(x: 6, y: -6).transition(.scale.combined(with: .opacity))
      }
    }
    .paneSpot(Spot.excluded)
    .offset(x: Self.size.width - 116, y: Self.size.height - 64)
  }

  /// 挡住了：橙色停用标
  private static var blockedBadge: some View {
    Image(systemName: "nosign")
      .font(.system(size: 12, weight: .semibold))
      .foregroundStyle(Color(nsColor: .systemOrange))
      .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(-1))
  }
}
