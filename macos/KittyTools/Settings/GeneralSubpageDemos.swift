// 设置 › 通用 的三个子页钉在页头下面的演示（2026-12-17「设置的演示」第 7 批，mac-whisker/settings.md「设置的演示」）：
// - 菜单栏（MenuBarHomeDemo）：左键点菜单栏图标 → 主界面垂下来（图标照「在菜单栏显示图标」「图标样式」画；「左键点图标」选了弹出菜单、
//   主界面一格都没有时垂下来的是菜单，2026-12-19）；按功能分组（每节一条短横当
//   标题 / 整片排在一起）；主界面里的格子（停在哪一行，那一格描一圈；关掉的是一圈虚线）。主界面的格子照偏好现排（Home.arranged）。
// - 其他 App 发来的提示（ExternalNoticesDemo）：脚本发个网址 → 刘海上冒提示（总开关关着时不冒）；提示音（带 sound=1 的响一声）；
//   来源名单里的一个 App（允许的弹、关掉的不再显示）；怎么发（网址里的级别换了，提示的语气跟着换）。
// - 权限（PermissionsDemo）：四种授权各演给了和没给的对比（DemoPermissionCompare），打开这一页先轮一遍。
// 一切是摆出来的：不读系统的授权状态、不发网址、不放声音（试听按钮在页面的行上）、不写偏好。

import SwiftUI

// MARK: 菜单栏

enum MenuBarHomeDemoScene: Hashable {
  /// 左键点菜单栏图标 → 主界面（菜单栏图标那两行也演它）
  case open
  case grouped
  /// 主界面里的一格（Home.Tile.id）
  case tile(String)
}

typealias MenuBarHomeDemoFocus = DemoFocus<MenuBarHomeDemoScene>

struct MenuBarHomeDemoFrame: Equatable {
  /// 0 = 起始，1 = 点下去 / 拨过去，2 = 结果
  var beat = 2

  static func still(_ scene: MenuBarHomeDemoScene) -> Self {
    // 分组和一格：摆成现在的样子（没拨）
    scene == .open ? Self(beat: 2) : Self(beat: 0)
  }
}

struct MenuBarHomeDemo: View {
  let staged: (scene: MenuBarHomeDemoScene, frame: MenuBarHomeDemoFrame)?
  /// 此刻开着的功能和插件（页面给）：主界面只有它们的格子
  let enabled: Set<Feature>
  @Environment(MenuBarHomeDemoFocus.self) private var focus: MenuBarHomeDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.statusItemVisible) private var visible = true
  @AppStorage(Prefs.statusItemStyle) private var iconStyle = StatusItem.IconStyle.template
  @AppStorage(Prefs.homeOrder) private var orderText = ""
  @AppStorage(Prefs.homeHidden) private var hiddenText = ""
  @AppStorage(Prefs.homeGrouped) private var grouped = true
  @AppStorage(Prefs.homeOnLeftClick) private var opensHome = true
  @State private var shown: MenuBarHomeDemoScene
  @State private var frame: MenuBarHomeDemoFrame

  init(
    staged: (scene: MenuBarHomeDemoScene, frame: MenuBarHomeDemoFrame)? = nil,
    enabled: Set<Feature>
  ) {
    self.staged = staged
    self.enabled = enabled
    _shown = State(initialValue: staged?.scene ?? .open)
    _frame = State(initialValue: staged?.frame ?? .still(.open))
  }

  private var play: MenuBarHomeDemoFocus.Play {
    let values = [
      "\(visible)", iconStyle.rawValue, orderText, hiddenText, "\(grouped)", "\(opensHome)",
      enabled.map(\.rawValue).sorted().joined(separator: ","),
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .open, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.open], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device.animation(Style.Motion.pop.curve, value: frame.beat)
    } screen: {
      DemoDesk(menuBar: 12) { size in screen(size) }
    }
    .task(id: play) {
      await MenuBarHomeDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 读设置

  private var flipped: Bool { frame.beat == 1 }

  /// 这台系统上开着的功能的全部格子（同主界面：关着的功能、没添加的插件不出现）
  private var catalog: [Home.Group] {
    Home.catalog(available: enabled.filter(\.isAvailable))
  }

  private func tile(_ id: String) -> Home.Tile? {
    catalog.lazy.flatMap(\.tiles).first { $0.id == id }
  }

  /// 舞台上这一格显示不显示（拨过去的那一下反过来）
  private func tileShown(_ id: String) -> Bool {
    let hidden = Home.Layout.ids(hiddenText).contains(id)
    return hidden == flipped
  }

  /// 左键点图标弹的是菜单（同 AppDelegate 的 prefersMenu：选了弹出菜单，或者主界面一格都没有）
  private var clickShowsMenu: Bool {
    !opensHome
      || Home.arranged(
        catalog,
        layout: Home.Layout(order: orderText, hidden: hiddenText, grouped: grouped)
      ).isEmpty
  }

  /// 主界面的格子：照偏好排；focused 那一格描一圈（藏着时是一圈虚线，占着原来的位置）
  private func sections(focused: String?) -> [GeneralHomeSketch.Section] {
    var hidden = Set(Home.Layout.ids(hiddenText))
    if let focused { hidden.remove(focused) }
    let isGrouped = shown == .grouped ? grouped != flipped : grouped
    let layout = Home.Layout(order: Home.Layout.ids(orderText), hidden: hidden, grouped: isGrouped)
    return Home.arranged(catalog, layout: layout).map { section in
      .init(
        titled: section.title != nil,
        items: section.tiles.map { tile in
          let state: GeneralHomeSketch.Item.State =
            tile.id == focused ? (tileShown(tile.id) ? .highlighted : .ghost) : .normal
          return .init(id: tile.id, color: tile.color, state: state)
        })
    }
  }

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .open:
      return visible
        ? .demoCaption(
          String(localized: "左键点菜单栏图标"),
          result: clickShowsMenu ? String(localized: "弹出菜单") : String(localized: "打开主界面"))
        : .demoCaption(String(localized: "图标藏着时"), result: String(localized: "再打开一次 App"))
    case .grouped:
      return grouped
        ? .demoCaption(
          // 显式 key：行名「按功能分组」的英文是句子写法，演示说明要 Title Case
          String(localized: "general.demo.grouped", defaultValue: "按功能分组"),
          result: String(localized: "每节一个小标题"))
        : .demoCaption(String(localized: "不分组"), result: String(localized: "整片排在一起"))
    case .tile(let id):
      guard let tile = tile(id) else {
        return .demoCaption(String(localized: "这一格"), result: nil, unset: .off)
      }
      return .demoCaption(
        String(localized: "「\(tile.title)」"),
        result: tileShown(id) ? String(localized: "在主界面显示") : nil, unset: .off)
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .open where !visible:
      // 图标藏着：再打开一次 App（在启动器或访达里）叫出主界面
      Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 48, height: 48)
        .scaleEffect(frame.beat == 1 ? 0.9 : 1)
    case .open:
      // 放大的菜单栏右端：两颗别人的图标 + Kitty 的；指针点下去，那一格亮一下
      ZStack(alignment: .bottomTrailing) {
        HStack(spacing: 12) {
          ForEach(0..<2, id: \.self) { _ in
            RoundedRectangle(cornerRadius: 3, style: .continuous).frame(width: 14, height: 14)
              .opacity(0.45)
          }
          Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(height: 17)
            .padding(4)
            .background(
              RoundedRectangle(cornerRadius: 5, style: .continuous)
                .fill(Color.primary.opacity(frame.beat >= 1 ? 0.14 : 0))
            )
            .opacity(visible ? 1 : 0)
        }
        .foregroundStyle(.primary)
        .padding(.horizontal, 12)
        .frame(height: 32)
        .background(Capsule().fill(Color.primary.opacity(0.06)))
        DemoPointer()
          .scaleEffect(1.5)
          .offset(x: -14, y: frame.beat == 1 ? 12 : 16)
          .opacity(visible ? 1 : 0)
      }
    case .grouped:
      HStack(spacing: 10) {
        Image(systemName: "square.grid.3x1.below.line.grid.1x2")
          .font(.system(size: 26, weight: .medium))
          .foregroundStyle(.secondary)
        DemoToggleIndicator(isOn: grouped != flipped)
      }
    case .tile(let id):
      HStack(spacing: 10) {
        if let tile = tile(id) {
          KindTile(symbol: tile.symbol, color: tile.color, size: 30)
        }
        Capsule().fill(Color.primary.opacity(0.22)).frame(width: 46, height: 4)
        DemoToggleIndicator(isOn: tileShown(id))
      }
    }
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    let focused: String? =
      if case .tile(let id) = shown { id } else { nil }
    let opened = shown != .open || frame.beat >= 2
    ZStack(alignment: .topLeading) {
      HStack(spacing: 6) {
        ForEach(0..<2, id: \.self) { _ in
          RoundedRectangle(cornerRadius: 1.5, style: .continuous).frame(width: 7, height: 7)
            .opacity(0.5)
        }
        Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(height: 9)
          .padding(.horizontal, 2)
          .background(
            RoundedRectangle(cornerRadius: 2, style: .continuous)
              .fill(Color.primary.opacity(opened && shown == .open ? 0.2 : 0))
          )
          .opacity(visible ? 1 : 0)
      }
      .foregroundStyle(colorScheme == .dark ? Color.white : Color.black)
      .position(x: size.width - 30, y: 6)
      if opened && shown == .open && clickShowsMenu {
        menu
          .transition(.scale(scale: 0.6, anchor: .top).combined(with: .opacity))
          .frame(width: size.width - 12, alignment: .topTrailing)
          .padding(.top, 14)
      } else if opened {
        let grid = sections(focused: focused)
        GeneralHomeSketch(
          sections: grid,
          tile: GeneralHomeSketch.tile(fitting: grid, height: size.height - 16),
          gap: 2
        )
        .fixedSize()
        .transition(.scale(scale: 0.6, anchor: .top).combined(with: .opacity))
        .frame(width: size.width - 12, alignment: .topTrailing)
        .padding(.top, 14)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: frame.beat)
  }

  /// 左键弹出的菜单：几道字、一条分隔线
  private var menu: some View {
    VStack(alignment: .leading, spacing: 5) {
      ForEach(Array([34.0, 26, 38, 0, 22, 30].enumerated()), id: \.offset) { _, width in
        if width == 0 {
          Rectangle().fill(Color.black.opacity(0.12)).frame(height: 1)
        } else {
          Capsule().fill(Color.black.opacity(0.26)).frame(width: width, height: 3)
        }
      }
    }
    .padding(7)
    .frame(width: 56, alignment: .leading)
    .background(ThumbnailBlock(radius: 6))
    .padding(.trailing, 12)
  }

  // MARK: 演

  private func cycle(_ scene: MenuBarHomeDemoScene) async {
    let pause = MenuBarHomeDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = MenuBarHomeDemoFrame(beat: 0)
    }
    guard await pause(700) else { return }
    frame.beat = 1
    if scene == .open {
      guard await pause(350) else { return }
      frame.beat = 2
      guard await pause(2000) else { return }
    } else {
      // 拨过去、看一会儿，再拨回来
      guard await pause(1800) else { return }
      frame.beat = 0
      guard await pause(1000) else { return }
    }
    _ = await pause(400)
  }
}

// MARK: 其他 App 发来的提示

enum ExternalNoticesDemoScene: Hashable {
  /// 总开关
  case receive
  case sound
  /// 来源名单里的一个（PublicLinks.Source.key）
  case source(String)
  /// 怎么发：网址里的字段
  case format
}

typealias ExternalNoticesDemoFocus = DemoFocus<ExternalNoticesDemoScene>

struct ExternalNoticesDemoFrame: Equatable {
  /// 0 = 起始，1 = 发出去，2 = 提示冒出来
  var beat = 2
  /// 怎么发那一段：网址里写的级别（0 info、1 success、2 warning、3 error）
  var level = 1

  static func still(_ scene: ExternalNoticesDemoScene) -> Self { Self() }
}

struct ExternalNoticesDemo: View {
  let staged: (scene: ExternalNoticesDemoScene, frame: ExternalNoticesDemoFrame)?
  @Environment(ExternalNoticesDemoFocus.self) private var focus: ExternalNoticesDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.externalNotices) private var isOn = false
  @AppStorage(Prefs.externalSources) private var sourcesData: Data?
  @AppStorage(Prefs.externalSound) private var sound: String?
  @State private var shown: ExternalNoticesDemoScene
  @State private var frame: ExternalNoticesDemoFrame

  init(staged: (scene: ExternalNoticesDemoScene, frame: ExternalNoticesDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .receive)
    _frame = State(initialValue: staged?.frame ?? .still(.receive))
  }

  private var play: ExternalNoticesDemoFocus.Play {
    let values = [
      "\(isOn)", sourcesData?.base64EncodedString() ?? "-", sound ?? "-",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .receive, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.receive], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device.animation(Style.Motion.pop.curve, value: frame)
    } screen: {
      DemoDesk(window: 0, menuBar: 12) { size in screen(size) }
    }
    .task(id: play) {
      await ExternalNoticesDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  // MARK: 读设置

  /// 选了响哪一声（空串 = 不响；没存过 = 玻璃，同页面）
  private var rings: Bool { (sound ?? Reminder.defaultChime) != "" }

  private func allowed(_ key: String) -> Bool {
    PublicLinks.decode(sourcesData).first { $0.key == key }?.allowed ?? true
  }

  /// 这一段里提示冒不冒出来
  private var delivers: Bool {
    switch shown {
    case .receive, .sound, .format: isOn
    case .source(let key): isOn && allowed(key)
    }
  }

  /// 网址里的级别 → 提示的符号和语气色（同 Island 的四种语气）
  private static let levels: [(symbol: String, color: NSColor)] = [
    ("info.circle.fill", .systemBlue), ("checkmark.circle.fill", .systemGreen),
    ("exclamationmark.triangle.fill", .systemOrange), ("xmark.octagon.fill", .systemRed),
  ]

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .receive:
      return .demoCaption(
        String(localized: "脚本跑完发个网址"), result: isOn ? String(localized: "屏幕顶上冒提示") : nil,
        unset: .off)
    case .sound:
      return .demoCaption(
        String(localized: "带 sound=1 的提示"), result: isOn && rings ? String(localized: "响一声") : nil,
        unset: .off)
    case .source(let key):
      return .demoCaption(
        String(localized: "这个 App 发来"),
        result: isOn && allowed(key) ? String(localized: "弹出提示") : nil,
        unset: .off)
    case .format:
      return .demoCaption(String(localized: "网址里写标题、级别"), result: String(localized: "照着显示"))
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .receive, .format: terminal
    case .sound:
      DemoSpeakerWaves(enabled: rings, wave: frame.beat >= 2 && rings ? 3 : 0)
    case .source(let key):
      HStack(spacing: 10) {
        KindTile(symbol: "app.fill", color: Style.Family.command, size: 30)
        Capsule().fill(Color.primary.opacity(0.22)).frame(width: 40, height: 4)
        DemoToggleIndicator(isOn: allowed(key))
      }
    }
  }

  /// 一扇终端：提示符 + 一行网址（几段色块：方案、标题、级别那一点照级别的颜色），回车那一下整行亮
  private var terminal: some View {
    let level = Self.levels[frame.level]
    return VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 3) {
        ForEach([NSColor.systemRed, .systemYellow, .systemGreen], id: \.self) {
          Circle().fill(Color(nsColor: $0)).frame(width: 5, height: 5)
        }
      }
      HStack(spacing: 4) {
        Text(verbatim: ">")
          .font(.system(size: 10, weight: .bold, design: .monospaced))
          .foregroundStyle(Color(nsColor: .systemGreen))
        Capsule().fill(frame.beat >= 1 ? Style.brand : .white.opacity(0.6)).frame(
          width: 22, height: 4)
        Capsule().fill(.white.opacity(0.4)).frame(width: 18, height: 4)
        if shown == .format {
          Circle().fill(Color(nsColor: level.color)).frame(width: 6, height: 6)
        }
      }
      Capsule().fill(.white.opacity(0.22)).frame(width: 30, height: 4)
    }
    .padding(8)
    .frame(width: 112, height: 58, alignment: .topLeading)
    .background(Color(white: 0.12), in: RoundedRectangle(cornerRadius: 7, style: .continuous))
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    let level = Self.levels[shown == .format ? frame.level : 1]
    ZStack(alignment: .topLeading) {
      if frame.beat >= 2 {
        Group {
          if delivers {
            GeneralNoticePill(
              symbol: level.symbol, tint: Color(nsColor: level.color),
              source: shown == .format ? nil : Style.Family.command
            )
            .overlay(alignment: .trailing) {
              if shown == .sound, rings {
                Image(systemName: "speaker.wave.2.fill")
                  .font(.system(size: 9, weight: .semibold))
                  .foregroundStyle(Style.brand)
                  .padding(.trailing, 9)
              }
            }
          } else {
            // 没接收 / 这个 App 关掉了：顶上只露一个淡淡的静音铃铛
            Image(systemName: "bell.slash.fill")
              .font(.system(size: 11))
              .foregroundStyle(.secondary)
          }
        }
        .transition(.opacity.combined(with: .scale(scale: 0.7, anchor: .top)))
        .position(x: size.width / 2, y: 26)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: frame)
  }

  // MARK: 演

  private func cycle(_ scene: ExternalNoticesDemoScene) async {
    let pause = ExternalNoticesDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = ExternalNoticesDemoFrame(beat: 0)
    }
    guard await pause(700) else { return }
    if scene == .format {
      // 换着级别发几条，提示的语气跟着换
      for level in [1, 2, 3, 0] {
        frame = ExternalNoticesDemoFrame(beat: 1, level: level)
        guard await pause(300) else { return }
        frame.beat = 2
        guard await pause(1100) else { return }
      }
      return
    }
    frame.beat = 1
    guard await pause(500) else { return }
    frame.beat = 2
    guard await pause(2000) else { return }
    _ = await pause(400)
  }
}

// MARK: 权限

enum PermissionsDemoScene: Hashable {
  case accessibility, screenRecording, microphone, clipboard

  /// 打开这一页先轮一遍
  static let tour: [Self] = [.accessibility, .screenRecording, .microphone, .clipboard]
}

typealias PermissionsDemoFocus = DemoFocus<PermissionsDemoScene>

struct PermissionsDemoFrame: Equatable {
  /// 0 = 起始，1 = 动起来（粘过去、电平跳、记下一条）
  var beat = 1
  /// 电平的相位（麦克风那一段一直跳）
  var phase = 0.4

  static func still(_ scene: PermissionsDemoScene) -> Self { Self() }
}

struct PermissionsDemo: View {
  let staged: (scene: PermissionsDemoScene, frame: PermissionsDemoFrame)?
  @Environment(PermissionsDemoFocus.self) private var focus: PermissionsDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @State private var shown: PermissionsDemoScene
  @State private var frame: PermissionsDemoFrame

  init(staged: (scene: PermissionsDemoScene, frame: PermissionsDemoFrame)? = nil) {
    self.staged = staged
    _shown = State(initialValue: staged?.scene ?? .accessibility)
    _frame = State(initialValue: staged?.frame ?? .still(.accessibility))
  }

  private var play: PermissionsDemoFocus.Play {
    if let staged {
      return .init(scenes: [staged.scene], loops: false, token: nil, values: [], animates: false)
    }
    return focus?.now(rest: .accessibility, values: [], canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.accessibility], loops: false, token: nil, values: [], animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      KindTile(symbol: symbol, color: color, size: 44)
    } screen: {
      DemoPermissionCompare {
        granted(true)
      } denied: {
        granted(false)
      }
      .padding(.vertical, 6)
      .background(Color.primary.opacity(0.02))
    }
    .task(id: play) {
      await PermissionsDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? .still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  /// 同 设置 › 通用 › 权限 那一行的色块
  private var symbol: String {
    switch shown {
    case .accessibility: "hand.raised.fill"
    case .screenRecording: HotKeyAction.screenRecord.symbol
    case .microphone: "mic.fill"
    case .clipboard: HotKeyAction.clipboard.symbol
    }
  }

  private var color: Color {
    switch shown {
    case .accessibility: Style.Family.command
    case .screenRecording, .microphone: Style.Family.screenshot
    case .clipboard: Style.Family.clipboard
    }
  }

  private var caption: Text {
    switch shown {
    case .accessibility:
      .demoCaption(String(localized: "给了辅助功能"), result: String(localized: "能粘贴回原 App"))
    case .screenRecording:
      .demoCaption(String(localized: "给了屏幕录制"), result: String(localized: "截得到窗口里的东西"))
    case .microphone:
      .demoCaption(String(localized: "给了麦克风"), result: String(localized: "录得到你的声音"))
    case .clipboard:
      .demoCaption(String(localized: "允许读剪贴板"), result: String(localized: "记得下复制的内容"))
    }
  }

  /// 给了 / 没给的那一半
  @ViewBuilder private func granted(_ allowed: Bool) -> some View {
    switch shown {
    case .accessibility:
      DemoPasteTransferStub(succeeds: allowed, progress: frame.beat >= 1 ? 1 : 0)
    case .screenRecording:
      DemoWindowPreviewStub(hasThumbnail: allowed)
    case .microphone:
      DemoAudioMeter(active: allowed, phase: frame.phase)
    case .clipboard:
      GeneralClipboardAccessStub(hasAccess: allowed, recorded: frame.beat >= 1)
    }
  }

  private func cycle(_ scene: PermissionsDemoScene) async {
    let pause = PermissionsDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = PermissionsDemoFrame(beat: 0)
    }
    guard await pause(600) else { return }
    frame.beat = 1
    if scene == .microphone {
      for tick in 1...8 {
        frame.phase = Double(tick) * 0.18
        guard await pause(220) else { return }
      }
    } else {
      guard await pause(1900) else { return }
    }
  }
}

/// 剪贴板访问：允许时别的 App 复制的一条落进历史（三行，最上面那行强调色），不允许时历史是空的、上面一把锁
struct GeneralClipboardAccessStub: View {
  let hasAccess: Bool
  let recorded: Bool

  var body: some View {
    VStack(alignment: .leading, spacing: 4) {
      if hasAccess {
        if recorded {
          row(Style.brand, width: 30).transition(.move(edge: .top).combined(with: .opacity))
        }
        row(Color.primary.opacity(0.35), width: 24)
        row(Color.primary.opacity(0.25), width: 34)
      } else {
        Image(systemName: "lock.fill")
          .font(.system(size: 15, weight: .medium))
          .foregroundStyle(.secondary)
          .frame(maxWidth: .infinity)
      }
    }
    .padding(6)
    .frame(width: 66, height: 46, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 5))
    .animation(Style.Motion.pop.curve, value: recorded)
  }

  private func row(_ color: Color, width: CGFloat) -> some View {
    HStack(spacing: 4) {
      RoundedRectangle(cornerRadius: 1.5, style: .continuous).fill(
        Style.Family.clipboard.opacity(0.7)
      )
      .frame(width: 7, height: 7)
      Capsule().fill(color).frame(width: width, height: 3)
    }
  }
}
