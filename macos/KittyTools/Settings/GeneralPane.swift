// 设置 › 通用在右边演示窗格里的画面（2026-12-18 改右侧窗格，试点第三页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 通用管的是全 App 的事，一张图放不下，按行分几种写实的小场景（同一种场景里扫过只是那一圈挪）：
// - 主界面（功能、插件、菜单栏子页、没停在哪一行时）：菜单栏上 Kitty 的图标（照「在菜单栏显示图标」「图标样式」画）和左键点开的
//   主界面——真的分节和格子（Home.catalog / arranged：开着的功能、添加了的插件、藏掉的格子、分不分组），停在哪个功能、哪一格
//   就描它（关着的、藏掉的画成一圈虚线占着位置），插件那一节在下面时面板往上挪一点露出来
// - 登录时自动打开（过程）：登录窗口 → 桌面 → 菜单栏上冒出图标（关着时那里一圈虚线）
// - 设置窗口（语言、外观、强调色）：一扇缩小的设置窗，侧栏和右边的字照选的语言写，浅色 / 深色 / 跟随系统（斜着一半一半），
//   选中的那一行、开关、外观缩略图的圈跟着强调色
// - 提示（停多久、全屏时、截图录屏时）：刘海上一条真的提示（摆出来的岛）；停多久停在行上循环演冒出来、停那么久、收走；
//   全屏时是一部全屏的片子，开着时提示不出来；截图录屏时右下角那张截下来的图里有没有它
// - 在程序坞显示图标（只在 26 上，过程）：关上设置窗口，程序坞上 Kitty 的图标留着 / 收起
// 其他 App 发来的提示、权限、同步、备份与导出导入几个子页的场景在 GeneralSubpagePane.swift（同一个视图的 extension）。
// 一切是摆出来的：不读系统的授权、不碰同步文件夹和备份、不发网址、不写偏好；开着的功能、界面语言、强调色、外观照现在的设置。

import ServiceManagement
import SwiftUI

struct GeneralPane: View {
  let item: SettingsItem?
  /// 一个登记项底下的哪一行：功能（Feature 的 rawValue）、主界面的一格（Home.Tile.id）、来源（PublicLinks.Source.key）、
  /// 同步的一类（NoteSyncer.notesPart / SyncRecords.Kind 的 rawValue）
  let detail: String?
  let step: Int
  @AppStorage(Prefs.statusItemVisible) var iconVisible = true
  @AppStorage(Prefs.statusItemStyle) var iconStyle = StatusItem.IconStyle.template
  @AppStorage(Prefs.homeOrder) var orderText = ""
  @AppStorage(Prefs.homeHidden) var hiddenText = ""
  @AppStorage(Prefs.homeGrouped) var grouped = true
  @AppStorage(Prefs.appearance) var appearance = AppAppearance.system
  @AppStorage(Prefs.islandNoticeLength) var noticeLength = Island.DwellLength.standard.rawValue
  @AppStorage(Prefs.islandHidesInFullScreen) var hidesInFullScreen = false
  @AppStorage(Prefs.islandHidesFromCapture) var hidesFromCapture = false
  @AppStorage(Prefs.dockIconOnTahoe) var dockIcon = true
  @AppStorage(Prefs.externalNotices) var externalOn = false
  @AppStorage(Prefs.externalSources) var sourcesData: Data?
  @AppStorage(Prefs.externalSound) var externalSound: String?
  @AppStorage(Prefs.settingsBackupFolder) var mirrorFolder: String?
  /// 开着的功能、登录项、界面语言不在 @AppStorage 里：出现时读，偏好变了重读
  @State var enabled = Feature.enabled
  @State var language = InterfaceLanguage.stored
  @State var loginOn = LaunchAtLogin.status == .enabled
  @Environment(\.accessibilityReduceMotion) var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable {
    case grid, feature, plugins, tile, icon, sidebar, window, accent, notice, shot, dock
    case sound, command, grant, folder, card, peer, file, list, row, mirror
  }

  static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .generalFeatures?:
      if let feature = detail.flatMap(Feature.init(rawValue:)) {
        return PanePoint(
          spot: Spot.feature, tag: "\(feature.title)",
          note: "关掉的功能，主界面、菜单栏、快捷键和启动器里都没有它；数据留着，打开就回来。")
      }
      return PanePoint(
        spot: Spot.grid, tag: "功能", note: "关掉的功能，主界面、菜单栏、快捷键和启动器里都没有它；数据留着，打开就回来。")
    case .generalPlugins?:
      return PanePoint(
        spot: Spot.plugins, tag: "插件", note: "便签、提醒、刘海岛这些是插件：在「插件」页添加，添加了的排在主界面最后一节。")
    case .generalLanguage?:
      return PanePoint(
        spot: Spot.sidebar, tag: "界面文字", note: "跟随系统，或者固定成简体中文、English；重新打开 Kitty Tools 后换过去。")
    case .generalAppearance?:
      return PanePoint(
        spot: Spot.window, tag: "浅色 / 深色", note: "面板和设置窗口跟系统，或者固定浅色、深色；刘海岛一直是黑的。")
    case .generalAccent?:
      return PanePoint(spot: Spot.accent, tag: "强调色", note: "选中、开关、按钮这些地方的颜色；跟随系统时用系统设置里选的那个。")
    case .generalLogin?:
      return PanePoint(
        spot: Spot.icon, tag: "菜单栏图标", note: "登录这台 Mac 后自己打开，菜单栏上就有它。", beats: [1000, 700, 2200])
    case .generalDockIcon?:
      return PanePoint(
        spot: Spot.dock, tag: "程序坞图标", note: "这一版系统上收起程序坞图标，之后弹出的面板可能接不到键盘，所以默认一直留着。",
        beats: [900, 500, 2200])
    case .generalNoticeLength?:
      let length = Island.DwellLength(
        rawValue: UserDefaults.standard.string(forKey: Prefs.islandNoticeLength) ?? "")
      return PanePoint(
        spot: Spot.notice, tag: "提示", note: "屏幕顶上冒出来的提示停多久；带按钮的、出错的跟着变长变短。",
        beats: [Int(noticeSeconds(length ?? .standard) * 1000), 900, 50])
    case .generalHidesInFullScreen?:
      return PanePoint(spot: Spot.notice, tag: "提示", note: "看视频、玩游戏全屏时提示不出现；到点的提醒照常出现。")
    case .generalHidesFromCapture?:
      return PanePoint(spot: Spot.shot, tag: "截下来的图", note: "截图、录屏里拍不到屏幕顶上的提示。")
    case .generalMenuBarIcon?:
      return PanePoint(
        spot: Spot.icon, tag: "菜单栏图标", note: "点它打开主界面；藏起来以后快捷键照常能用，再打开一次 App 就打开主界面。")
    case .generalIconStyle?:
      return PanePoint(spot: Spot.icon, tag: "图标样式", note: "单色是跟着菜单栏深浅变色的剪影，彩色是 App 图标的样子。")
    case .generalHomeClick?:
      // 2026-12-19 并进测试版时补的：只指图标、写一句，菜单垂下来的样子还没画（原来的 MenuBarHomeDemo 画过）
      return PanePoint(
        spot: Spot.icon, tag: "左键点图标",
        note: "左键点它打开主界面；选了弹出菜单，或者主界面一格都没有时，弹出菜单。")
    case .generalHomeGrouped?:
      return PanePoint(spot: Spot.grid, tag: "主界面", note: "每个功能一节、带小标题；关掉就整片排在一起。")
    case .generalHomeTiles?:
      return PanePoint(
        spot: detail == nil ? Spot.grid : Spot.tile, tag: "格子",
        note: "关掉的只是主界面上不显示，快捷键、菜单和启动器里照旧有；拖动调整先后。")
    default:
      if let point = subpagePoint(item, detail: detail) { return point }
      return PanePoint(title: "Kitty Tools 现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 提示停多久（秒）：同岛上一条带说明的成功提示（Island.dwell）× 档位
  static func noticeSeconds(_ length: Island.DwellLength) -> Double {
    Island.dwell(tone: .success, hasDetail: true, hasActions: false) * length.scale
  }

  // MARK: 画面

  private enum Scene { case home, login, window, notice, dock, external, permissions, sync, backup }

  private var scene: Scene {
    switch item {
    case .generalLogin?: .login
    case .generalLanguage?, .generalAppearance?, .generalAccent?: .window
    case .generalNoticeLength?, .generalHidesInFullScreen?, .generalHidesFromCapture?: .notice
    case .generalDockIcon?: .dock
    case .generalExternalNotices?, .generalExternalSound?, .generalExternalFormat?: .external
    case .generalAccessibility?, .generalScreenRecording?, .generalMicrophone?,
      .generalClipboardAccess?:
      .permissions
    case .generalSync?, .generalSyncPeers?: .sync
    case .generalTransfer?, .generalBackup?, .generalRestore?, .generalMirror?: .backup
    default: .home
    }
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      switch scene {
      case .home: homeScene
      case .login: loginScene
      case .window: windowScene
      case .notice: noticeScene
      case .dock: dockScene
      case .external: externalScene
      case .permissions: permissionsScene
      case .sync: syncScene
      case .backup: backupScene
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    // 改了设置：从原来的样子过渡到新的样子；减弱动态效果时一下子换
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .onReceive(NotificationCenter.default.publisher(for: UserDefaults.didChangeNotification)) {
      _ in
      let now = Feature.enabled
      if now != enabled { enabled = now }
      let stored = InterfaceLanguage.stored
      if stored != language { language = stored }
    }
    // 登录项不在偏好里：出现时、演到下一步时读上一次记下的状态（拨了开关之后跟上）
    .onAppear { loginOn = LaunchAtLogin.status == .enabled }
    .onChange(of: step) { loginOn = LaunchAtLogin.status == .enabled }
    .accessibilityHidden(true)
  }

  /// 读到的这些设置：任何一样变了，画面照 settle 过渡过去
  private var changes: [String] {
    [
      "\(iconVisible)", iconStyle.rawValue, orderText, hiddenText, "\(grouped)",
      appearance.rawValue,
      noticeLength, "\(hidesInFullScreen)", "\(hidesFromCapture)", "\(dockIcon)", "\(externalOn)",
      externalSound ?? "-", mirrorFolder ?? "-", language.rawValue,
      enabled.map(\.rawValue).sorted().joined(separator: ","),
    ]
  }

  // MARK: 菜单栏

  /// 桌面 + 菜单栏上 Kitty 的图标（藏着时、指着它时一圈虚线）
  func desk(icon shown: Bool = true) -> some View {
    PaneDesk {
      if shown && iconVisible {
        Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(height: 8)
          .padding(.horizontal, 1.5)
          .background(
            RoundedRectangle(cornerRadius: 2, style: .continuous)
              .fill(Color.primary.opacity(scene == .home && item != .generalLogin ? 0.16 : 0))
          )
          .paneSpot(Spot.icon, also: [Spot.grid])
          .transition(.scale(scale: 0.4).combined(with: .opacity))
      } else if item == .generalMenuBarIcon || item == .generalIconStyle || item == .generalLogin {
        PaneGhost(radius: 2).frame(width: 11, height: 8).paneSpot(Spot.icon)
      }
    }
  }

  // MARK: 主界面

  /// 主界面的格子：开着的功能、添加了的插件（指着一个关着的功能时也排进来，画成虚线），照偏好藏、排、分组
  private var sections: [Home.Section] {
    var available = enabled.filter(\.isAvailable)
    if let feature = pointedFeature { available.insert(feature) }
    var hidden = Set(Home.Layout.ids(hiddenText))
    if let tile = pointedTile { hidden.remove(tile) }
    let layout = Home.Layout(order: Home.Layout.ids(orderText), hidden: hidden, grouped: grouped)
    return Home.arranged(Home.catalog(available: available), layout: layout)
  }

  /// 通用 › 功能里停在哪个功能上
  private var pointedFeature: Feature? {
    item == .generalFeatures ? detail.flatMap(Feature.init(rawValue:)) : nil
  }

  /// 菜单栏 › 主界面的格子里停在哪一格上
  private var pointedTile: String? { item == .generalHomeTiles ? detail : nil }

  /// 这一格画成虚线（关着的功能、藏掉的格子）
  private func isGhost(_ tile: Home.Tile) -> Bool {
    if tile.id == pointedTile { return Home.Layout.ids(hiddenText).contains(tile.id) }
    guard let feature = pointedFeature, !enabled.contains(feature),
      case .action(let action) = tile.target
    else { return false }
    return action.feature == feature
  }

  /// 这一格被指着时是哪一块
  private func spot(of tile: Home.Tile) -> Spot? {
    if tile.id == pointedTile { return .tile }
    if let feature = pointedFeature, case .action(let action) = tile.target,
      action.feature == feature
    {
      return .feature
    }
    return nil
  }

  private static let column: CGFloat = 44
  private static let cell: CGFloat = 27
  private static let title: CGFloat = 11
  /// 主界面露在画面里的高（从面板上沿到画面底下留一点）
  private static let visible: CGFloat = size.height - 13 - 10

  /// 指着的那一块在下面露不出来时，格子往上挪多少（插件那一节、某个功能、某一格）
  private func scroll(_ sections: [Home.Section]) -> CGFloat {
    var y: CGFloat = 6
    var bottom: CGFloat = 0
    for section in sections {
      let rows = CGFloat((section.tiles.count + Home.columns - 1) / Home.columns)
      let height = (section.title == nil ? 0 : Self.title) + rows * Self.cell
      let pointed =
        (item == .generalPlugins && section.title == Home.pluginsTitle)
        || section.tiles.contains { spot(of: $0) != nil }
      if pointed { bottom = max(bottom, y + height) }
      y += height + 3
    }
    return max(0, bottom - Self.visible)
  }

  private var homeScene: some View {
    ZStack(alignment: .topLeading) {
      desk()
      homePanel.offset(x: 10, y: 13)
    }
  }

  /// 主界面：一节一节的格子（家族色块 + 名字），没添加插件时指着「插件」那一行在最后画一节虚线
  private var homePanel: some View {
    let sections = sections
    let shape = RoundedRectangle(cornerRadius: 10, style: .continuous)
    return VStack(alignment: .leading, spacing: 3) {
      ForEach(Array(sections.enumerated()), id: \.offset) { _, section in
        homeSection(section)
      }
      if item == .generalPlugins, !sections.contains(where: { $0.title == Home.pluginsTitle }) {
        PaneGhost().frame(height: 34).paneSpot(Spot.plugins)
      }
    }
    .padding(6)
    .offset(y: -scroll(sections))
    .frame(width: 236, height: Self.size.height, alignment: .topLeading)
    .clipShape(shape)
    .background(
      Style.dynamic(light: NSColor(white: 0.985, alpha: 1), dark: NSColor(white: 0.17, alpha: 1)),
      in: shape
    )
    .overlay(shape.hairlineBorder())
    .shadow(color: .black.opacity(0.22), radius: 8, y: 3)
    .paneRing(Spot.grid)
  }

  @ViewBuilder private func homeSection(_ section: Home.Section) -> some View {
    let isPlugins = section.title == Home.pluginsTitle
    let block = VStack(alignment: .leading, spacing: 0) {
      if let title = section.title {
        Text(verbatim: title).font(.system(size: 6.5, weight: .semibold)).foregroundStyle(.tertiary)
          .lineLimit(1)
          .frame(height: Self.title, alignment: .bottom)
          .padding(.leading, 3)
      }
      LazyVGrid(
        columns: Array(repeating: GridItem(.fixed(Self.column), spacing: 0), count: Home.columns),
        alignment: .leading, spacing: 0
      ) {
        ForEach(section.tiles) { tileCell($0) }
      }
    }
    if isPlugins {
      block.paneSpot(Spot.plugins, also: [Spot.grid])
    } else {
      block.paneDim(in: [Spot.grid, Spot.feature, Spot.tile])
    }
  }

  @ViewBuilder private func tileCell(_ tile: Home.Tile) -> some View {
    let ghost = isGhost(tile)
    let cell = VStack(spacing: 2) {
      if ghost {
        PaneGhost(radius: 4).frame(width: 15, height: 15)
      } else {
        KindTile(symbol: tile.symbol, color: tile.color, size: 15)
      }
      Text(verbatim: tile.label).font(.system(size: 5.8)).lineLimit(1)
        .minimumScaleFactor(0.8)
        .foregroundStyle(ghost ? AnyShapeStyle(.tertiary) : AnyShapeStyle(.primary))
    }
    .frame(width: Self.column - 2, height: Self.cell)
    .transition(.scale(scale: 0.5).combined(with: .opacity))
    if let spot = spot(of: tile) {
      cell.paneSpot(spot, also: [Spot.grid])
    } else {
      cell.paneDim(in: [Spot.grid, Spot.plugins])
    }
  }

  // MARK: 登录时自动打开

  /// 第 0 步登录窗口，第 1 步进了桌面，第 2 步菜单栏上冒出图标（关着时那里一圈虚线）
  private var loginScene: some View {
    ZStack(alignment: .topLeading) {
      desk(icon: loginOn && step >= 2)
      if step == 0 {
        ZStack {
          Color.black.opacity(0.35)
          VStack(spacing: 6) {
            Image(systemName: "person.crop.circle.fill").font(.system(size: 30))
              .foregroundStyle(.white.opacity(0.9))
            HStack(spacing: 2) {
              Text(verbatim: "••••••").font(.system(size: 8, weight: .bold))
              Spacer(minLength: 0)
              Image(systemName: "arrow.right.circle.fill").font(.system(size: 9))
            }
            .foregroundStyle(.white.opacity(0.85))
            .padding(.horizontal, 6)
            .frame(width: 84, height: 16)
            .background(.white.opacity(0.22), in: Capsule())
          }
        }
        .frame(width: Self.size.width, height: Self.size.height)
        .transition(.opacity)
      }
    }
  }

  // MARK: 设置窗口（语言、外观、强调色）

  /// 设置窗口里的字照选的语言写（跟随系统 = 系统语言列表第一个）
  private var english: Bool {
    switch language {
    case .english: true
    case .chinese: false
    case .system: !(InterfaceLanguage.systemLanguages.first ?? "zh").hasPrefix("zh")
    }
  }

  private func say(_ text: LocalizedStringResource) -> String {
    english ? text.english : text.chinese
  }

  private var windowScene: some View {
    ZStack(alignment: .topLeading) {
      desk()
      Group {
        switch appearance {
        case .light: settingsWindow.environment(\.colorScheme, .light)
        case .dark: settingsWindow.environment(\.colorScheme, .dark)
        case .system:
          // 跟随系统：浅色、深色沿斜线各一半（同外观的缩略图）
          ZStack {
            settingsWindow.environment(\.colorScheme, .light)
            settingsWindow.environment(\.colorScheme, .dark)
              .mask(
                Path {
                  $0.addLines([
                    CGPoint(x: 150, y: 0), CGPoint(x: 240, y: 0), CGPoint(x: 240, y: 160),
                    CGPoint(x: 70, y: 160),
                  ])
                })
          }
        }
      }
      .paneSpot(Spot.window, also: [Spot.sidebar, Spot.accent])
      .offset(x: 14, y: 22)
    }
  }

  private static let pages: [SettingsPage] = [
    .general, .clipboard, .launcher, .translate, .screenshot,
  ]

  private var settingsWindow: some View {
    PaneWindow(size: CGSize(width: 228, height: 146)) {
      HStack(spacing: 0) {
        VStack(alignment: .leading, spacing: 1) {
          HStack(spacing: 3) {
            Image(systemName: "magnifyingglass").font(.system(size: 6))
            Text(verbatim: say("搜索设置")).font(.system(size: 6.5)).lineLimit(1)
          }
          .foregroundStyle(.tertiary)
          .padding(.horizontal, 4)
          .frame(maxWidth: .infinity, minHeight: 12, alignment: .leading)
          .background(Style.inputFill, in: RoundedRectangle(cornerRadius: 3, style: .continuous))
          .padding(.bottom, 3)
          ForEach(Self.pages, id: \.self) { page in
            let on = page == .general
            HStack(spacing: 4) {
              KindTile(symbol: page.symbol, color: page.color, size: 9)
              Text(verbatim: say(page.titleResource)).font(.system(size: 7)).lineLimit(1)
                .foregroundStyle(on ? AnyShapeStyle(Style.onBrand) : AnyShapeStyle(.primary))
            }
            .padding(.horizontal, 3)
            .frame(maxWidth: .infinity, minHeight: 14, alignment: .leading)
            .background(
              RoundedRectangle(cornerRadius: 3, style: .continuous).fill(
                on ? Style.brand : .clear)
            )
          }
        }
        .padding(5)
        .frame(width: 80)
        .frame(maxHeight: .infinity, alignment: .top)
        .background(Color.primary.opacity(0.04))
        .paneSpot(Spot.sidebar, also: [Spot.window, Spot.accent])
        settingsContent
      }
    }
  }

  private var settingsContent: some View {
    VStack(alignment: .leading, spacing: 5) {
      Text(verbatim: say(SettingsPage.general.titleResource))
        .font(.system(size: 9.5, weight: .bold))
      VStack(spacing: 0) {
        contentRow(say("登录时自动打开")) {
          Capsule().fill(Style.brand).frame(width: 16, height: 9)
            .overlay(alignment: .trailing) { Circle().fill(.white).padding(1) }
        }
        Hairline()
        contentRow(say("外观")) {
          HStack(spacing: 2) {
            ForEach(AppAppearance.allCases) { option in
              AppearanceThumbnail(appearance: option)
                .scaleEffect(0.3, anchor: .topLeading)
                .frame(width: 17.4, height: 11.4, alignment: .topLeading)
                .overlay {
                  if option == appearance {
                    RoundedRectangle(cornerRadius: 3, style: .continuous)
                      .strokeBorder(Style.brand, lineWidth: 1).padding(-1.5)
                  }
                }
            }
          }
        }
        Hairline()
        contentRow(say("强调色")) {
          HStack(spacing: 2.5) {
            ForEach(AccentChoice.allCases) { choice in
              Circle()
                .fill(
                  choice.fixed.map { AnyShapeStyle(Color(nsColor: $0.light)) }
                    ?? AnyShapeStyle(
                      AngularGradient(
                        colors: [.red, .orange, .yellow, .green, .blue, .purple, .red],
                        center: .center))
                )
                .frame(width: 6, height: 6)
                .overlay {
                  if choice == Accent.shared.choice {
                    Circle().fill(.white).frame(width: 2, height: 2)
                  }
                }
            }
          }
        }
      }
      .padding(.horizontal, 5)
      .background(
        Color.primary.opacity(0.04), in: RoundedRectangle(cornerRadius: 5, style: .continuous)
      )
      // 跟着强调色的几处（开关、外观的圈、强调色那一排）都在这一组里；侧栏选中那一行也是，描它会把整扇窗圈进去
      .paneSpot(Spot.accent, also: [Spot.window, Spot.sidebar])
    }
    .padding(7)
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
  }

  private func contentRow(_ title: String, @ViewBuilder control: () -> some View) -> some View {
    HStack(spacing: 4) {
      Text(verbatim: title).font(.system(size: 7)).lineLimit(1)
      Spacer(minLength: 2)
      control()
    }
    .frame(height: 19)
  }

  // MARK: 提示

  /// 一条写实的提示（成功、带一句说明）
  private static var copied: Island.Content {
    var content = Island.Content(
      title: "已拷贝到剪贴板", detail: "3 张截图", tone: .success, symbol: "checkmark.circle.fill",
      leading: .tone)
    content.dwell = 3600
    return content
  }

  /// 提示在不在：停多久第 0 步挂着（停那么久）、第 1 步收走、第 2 步再冒出来（不演时停在这一步）；全屏时开着「藏起来」就不出来
  private var noticeShown: Bool {
    switch item {
    case .generalNoticeLength?: step != 1
    case .generalHidesInFullScreen?: !hidesInFullScreen
    default: true
    }
  }

  private var noticeScene: some View {
    ZStack(alignment: .topLeading) {
      if item == .generalHidesInFullScreen {
        fullScreenVideo
      } else {
        desk()
      }
      PaneNotice(content: noticeShown ? Self.copied : nil)
        .frame(width: Self.size.width)
        .overlay(alignment: .top) {
          Group {
            if noticeShown {
              Color.clear.frame(width: PaneNotice.notice.width, height: PaneNotice.notice.height)
            } else if item == .generalHidesInFullScreen {
              PaneGhost(radius: 12).frame(
                width: PaneNotice.notice.width, height: PaneNotice.notice.height - 4
              )
              .padding(.top, 2)
            }
          }
          .paneSpot(Spot.notice)
        }
      if item == .generalNoticeLength { dwellLabel }
      if item == .generalHidesFromCapture { capturedShot }
    }
  }

  /// 提示停多久：冒出来时下面一个计时的小签（几秒）
  private var dwellLabel: some View {
    let length = Island.DwellLength(rawValue: noticeLength) ?? .standard
    let seconds = Self.noticeSeconds(length).formatted(.number.precision(.fractionLength(0...1)))
    return HStack(spacing: 3) {
      Image(systemName: "timer").font(.system(size: 8, weight: .semibold))
      Text("停 \(seconds) 秒").font(.system(size: 8, weight: .medium)).monospacedDigit()
    }
    .padding(.horizontal, 7)
    .frame(height: 16)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .opacity(step == 1 ? 0.55 : 1)
    .paneSpot(Spot.notice)
    .frame(width: Self.size.width)
    .offset(y: 50)
  }

  /// 全屏的片子：菜单栏藏起来，黑底、中间一个播放键、底下进度条
  private var fullScreenVideo: some View {
    ZStack(alignment: .bottom) {
      LinearGradient(
        colors: [
          Color(red: 0.1, green: 0.16, blue: 0.24), Color(red: 0.05, green: 0.08, blue: 0.1),
        ],
        startPoint: .top, endPoint: .bottom)
      PanePhoto().opacity(0.55).padding(.vertical, 26)
      Image(systemName: "play.fill").font(.system(size: 22)).foregroundStyle(.white.opacity(0.85))
        .frame(maxHeight: .infinity)
      HStack(spacing: 5) {
        Image(systemName: "pause.fill").font(.system(size: 7))
        Capsule().fill(.white.opacity(0.3)).frame(height: 2.5)
          .overlay(alignment: .leading) {
            Capsule().fill(.white).frame(width: 70, height: 2.5)
          }
        Text(verbatim: "12:08").font(.system(size: 6.5)).monospacedDigit()
      }
      .foregroundStyle(.white.opacity(0.85))
      .padding(.horizontal, 12)
      .padding(.bottom, 10)
    }
    .frame(width: Self.size.width, height: Self.size.height)
    .paneDim(in: [Spot.notice])
  }

  /// 截下来的那张图（右下角的缩略图）：开着「藏起来」时图里没有提示
  private var capturedShot: some View {
    let shape = RoundedRectangle(cornerRadius: 5, style: .continuous)
    return ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: false), startPoint: .top, endPoint: .bottom)
      Color.white.opacity(0.4).frame(height: 5)
      if !hidesFromCapture {
        Capsule().fill(.black).frame(width: 40, height: 9).padding(.top, 1)
          .overlay {
            Capsule().fill(.white.opacity(0.7)).frame(width: 22, height: 2)
          }
          .transition(.opacity)
      }
    }
    .frame(width: 96, height: 60)
    .clipShape(shape)
    .overlay(shape.strokeBorder(.white, lineWidth: 2))
    .shadow(color: .black.opacity(0.3), radius: 6, y: 2)
    .paneSpot(Spot.shot)
    .offset(x: Self.size.width - 108, y: Self.size.height - 74)
  }

  // MARK: 程序坞图标

  /// 第 0 步设置窗开着，第 1 步点关闭，第 2 步窗口没了：图标留着（开着）/ 收起（关着，那里一圈虚线）
  private var dockScene: some View {
    let keeps = step < 2 || dockIcon
    let icons: [(String, String, Color)] = [
      ("com.apple.finder", "face.smiling", .blue), ("com.apple.Safari", "safari", .blue),
      ("com.apple.Notes", "note.text", .yellow),
      ("com.apple.systempreferences", "gearshape.fill", .gray),
    ]
    return ZStack(alignment: .topLeading) {
      desk()
      if step < 2 {
        PaneWindow(title: Text("设置"), size: CGSize(width: 150, height: 90), closing: step == 1) {
          Color.clear
        }
        .offset(x: 53, y: 26)
        .transition(.scale(scale: 0.9).combined(with: .opacity))
      }
      HStack(spacing: 4) {
        ForEach(icons, id: \.0) { icon in
          PaneAppIcon(bundle: icon.0, symbol: icon.1, color: icon.2).frame(width: 20, height: 20)
        }
        Group {
          if keeps {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 20, height: 20)
              .transition(.scale(scale: 0.4).combined(with: .opacity))
          } else {
            PaneGhost(radius: 5).frame(width: 20, height: 20)
          }
        }
        .paneSpot(Spot.dock)
      }
      .padding(4)
      .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
      .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
      .frame(width: Self.size.width)
      .offset(y: Self.size.height - 34)
    }
  }
}
