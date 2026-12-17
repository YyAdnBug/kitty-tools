// 设置 › 通用页头下面的演示（2026-12-17「设置的演示」第 7 批，mac-whisker/settings.md「设置的演示」）。
// 左边是手上的东西（功能的开关、插件的「＋」、语言的三颗键、登录时按 ↩、关窗口的红灯、提示停多久的三条、全屏键、截图键），
// 下面一行「怎么做 → 会怎样」，右边一小块屏幕演结果。几段——
// 功能（关掉一个 → 主界面里它那一格、菜单栏菜单、快捷键都藏起来；通用 › 功能 里停在哪一行演哪一个）、插件（添加一个 → 多出它的入口）、
// 语言（选一种 → 重新打开后字换过去）、登录时自动打开（登录这台 Mac → 菜单栏图标亮起）、在程序坞显示图标（关上设置窗口 →
// 程序坞图标留着 / 收起）、提示停多久（提示冒出来、细条走完收起，时长照 Island.dwell × 档位）、全屏时藏起来、截图录屏时藏起来。
// 「高级…」里触控板触感、数据目录的 ⓘ 演示也在这里（GeneralHapticsDemo / GeneralDataFolderDemo）。
// 一切是摆出来的：不读真的系统状态、不发键、不写偏好；开着的功能、界面语言、登录项由页面传进来（GeneralTab 跟着偏好重读）。
// 主界面那块格子、刘海上的提示是几块舞台共用的小件（GeneralHomeSketch / GeneralNoticePill）。

import SwiftUI

enum GeneralDemoScene: Hashable {
  /// 功能：nil = 通用页那一行（演第一个开着的功能），某一个 = 通用 › 功能 里它那一行
  case features(Feature?)
  case plugins, language, login, dockIcon
  /// 「提示」那一组
  case noticeLength, hidesInFullScreen, hidesFromCapture
}

typealias GeneralDemoFocus = DemoFocus<GeneralDemoScene>

/// 舞台此刻的样子
struct GeneralDemoFrame: Equatable {
  /// 0 = 起始，1 = 手上那一下（拨开关、按键、点红灯），2 = 结果
  var beat = 2
  /// 提示停了多少（0 … 1，提示停多久那一段的细条）
  var elapsed = 0.0

  /// 静止帧：结果那一下（提示停多久摆成提示正挂着、细条走了一半）
  static func still(_ scene: GeneralDemoScene) -> Self {
    switch scene {
    case .noticeLength: Self(beat: 1, elapsed: 0.45)
    // 功能：摆成现在的样子（没拨）
    case .features: Self(beat: 0)
    default: Self(beat: 2)
    }
  }
}

struct GeneralDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: GeneralDemoScene, frame: GeneralDemoFrame)?
  /// 此刻开着的功能和插件（页面给）
  let enabled: Set<Feature>
  /// 设置里选的界面语言（页面给：存在本 App 的 AppleLanguages 里，@AppStorage 读不到「没存过」）
  let language: InterfaceLanguage
  /// 登录时自动打开开着没有（页面给：登录项的状态在系统里）
  let loginOn: Bool
  @Environment(GeneralDemoFocus.self) private var focus: GeneralDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @Environment(\.colorScheme) private var colorScheme
  @AppStorage(Prefs.dockIconOnTahoe) private var dockIcon = true
  @AppStorage(Prefs.islandNoticeLength) private var noticeLength = Island.DwellLength.standard
    .rawValue
  @AppStorage(Prefs.islandHidesInFullScreen) private var hidesInFullScreen = false
  @AppStorage(Prefs.islandHidesFromCapture) private var hidesFromCapture = false
  @AppStorage(Prefs.statusItemStyle) private var iconStyle = StatusItem.IconStyle.template
  @State private var shown: GeneralDemoScene
  @State private var frame: GeneralDemoFrame

  init(
    staged: (scene: GeneralDemoScene, frame: GeneralDemoFrame)? = nil, enabled: Set<Feature>,
    language: InterfaceLanguage, loginOn: Bool
  ) {
    self.staged = staged
    self.enabled = enabled
    self.language = language
    self.loginOn = loginOn
    _shown = State(initialValue: staged?.scene ?? .features(nil))
    _frame = State(initialValue: staged?.frame ?? .still(.features(nil)))
  }

  private var play: GeneralDemoFocus.Play {
    let values = [
      enabled.map(\.rawValue).sorted().joined(separator: ","), language.rawValue, "\(loginOn)",
      "\(dockIcon)", noticeLength, "\(hidesInFullScreen)", "\(hidesFromCapture)",
      iconStyle.rawValue,
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(
      rest: .features(nil), values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.features(nil)], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
        .animation(Style.Motion.pop.curve, value: frame.beat)
    } screen: {
      DemoDesk(window: Self.bareDesk.contains(shown) ? 0 : 1, menuBar: 12) { size in screen(size) }
    }
    .task(id: play) {
      await GeneralDemoFocus.run(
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

  /// 这几段的小屏幕上不摆那扇窗口（字、提示挂在正中，别和它叠在一起）
  private static let bareDesk: Set<GeneralDemoScene> = [
    .language, .noticeLength, .hidesInFullScreen, .hidesFromCapture,
  ]

  // MARK: 读设置

  /// 演哪一个功能：指定了就是它，没指定就是第一个开着的（都关着时第一个）
  private func target(_ feature: Feature?) -> Feature {
    feature ?? Feature.listed.first(where: enabled.contains) ?? Feature.listed.first ?? .clipboard
  }

  /// 功能那一段：这一下拨过去了（第 1 拍拨成相反的，第 2 拍拨回来）
  private var flipped: Bool { frame.beat == 1 }

  /// 舞台上这个功能开着没有
  private func isOn(_ feature: Feature, target: Feature) -> Bool {
    feature == target ? enabled.contains(feature) != flipped : enabled.contains(feature)
  }

  private var dwell: Island.DwellLength { Island.DwellLength(rawValue: noticeLength) ?? .standard }

  /// 提示停多久：带一行详情的提示的基础时长 × 档位（同 Island.show）
  private var seconds: Double {
    Island.dwell(tone: .success, hasDetail: true, hasActions: false) * dwell.scale
  }

  /// 添加时演的插件：还没添加的里头挑一个常用的
  private var newPlugin: Feature {
    [Feature.notes, .reminders, .island, .keepAwake].first { !enabled.contains($0) } ?? .keepAwake
  }

  /// 界面会是哪种：跟随系统时照系统的语言列表推
  private var resolvedLanguage: InterfaceLanguage {
    InterfaceLanguage.resolved(
      language, system: InterfaceLanguage.systemLanguages, localizations: Bundle.main.localizations)
  }

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .features(let feature):
      let feature = target(feature)
      return enabled.contains(feature)
        ? .demoCaption(
          String(localized: "关掉「\(feature.title)」"), result: String(localized: "它的入口都藏起来"))
        : .demoCaption(String(localized: "「\(feature.title)」"), result: nil, unset: .off)
    case .plugins:
      return .demoCaption(String(localized: "添加一个插件"), result: String(localized: "多出它的入口"))
    case .language:
      return .demoCaption(String(localized: "选一种语言"), result: String(localized: "重新打开后换过去"))
    case .login:
      return .demoCaption(
        String(localized: "登录这台 Mac"), result: loginOn ? String(localized: "菜单栏图标亮起") : nil,
        unset: .off)
    case .dockIcon:
      return .demoCaption(
        String(localized: "关上设置窗口"),
        result: dockIcon ? String(localized: "程序坞图标留着") : String(localized: "程序坞图标收起"))
    case .noticeLength:
      let text = seconds.formatted(.number.precision(.fractionLength(0...1)))
      return .demoCaption(String(localized: "提示冒出来"), result: String(localized: "停约 \(text) 秒"))
    case .hidesInFullScreen:
      return .demoCaption(
        String(localized: "全屏看视频时"),
        result: hidesInFullScreen ? String(localized: "提示不冒出来") : nil, unset: .off)
    case .hidesFromCapture:
      return .demoCaption(
        String(localized: "截图、录屏时"), result: hidesFromCapture ? String(localized: "拍不到提示") : nil,
        unset: .off)
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .features(let feature): featureSwitches(target(feature))
    case .plugins:
      ZStack(alignment: .bottomTrailing) {
        KindTile(symbol: SettingsPage.plugins.symbol, color: Style.Family.general, size: 44)
        Image(systemName: "plus.circle.fill")
          .font(.system(size: 18, weight: .semibold))
          .foregroundStyle(frame.beat >= 1 ? Style.brand : .secondary)
          .background(Circle().fill(Color(nsColor: .controlBackgroundColor)).padding(1))
          .scaleEffect(frame.beat == 1 ? 1.2 : 1)
          .offset(x: 7, y: 7)
      }
    case .language: languageKeys
    case .login:
      HStack(spacing: 12) {
        VStack(spacing: 7) {
          Image(systemName: "person.crop.circle.fill")
            .font(.system(size: 30))
            .foregroundStyle(.secondary)
          HStack(spacing: 4) {
            ForEach(0..<5, id: \.self) { index in
              Circle().fill(Color.primary.opacity(frame.beat >= 1 || index < 3 ? 0.6 : 0.15))
                .frame(width: 4, height: 4)
            }
          }
          .frame(width: 62, height: 14)
          .background(Capsule().fill(Color.primary.opacity(0.07)))
        }
        DemoKeyCombo(keys: ["↩"], held: frame.beat == 1, lit: frame.beat == 1)
      }
    case .dockIcon: closingWindow
    case .noticeLength: lengthBars
    case .hidesInFullScreen:
      DemoKey(held: frame.beat == 1, lit: frame.beat >= 1) {
        Image(systemName: "arrow.up.left.and.arrow.down.right")
          .font(.system(size: 15, weight: .semibold))
          .frame(width: 40, height: 34)
      }
    case .hidesFromCapture:
      DemoKey(held: frame.beat == 1, lit: frame.beat >= 1) {
        Image(systemName: "camera.viewfinder")
          .font(.system(size: 17, weight: .medium))
          .frame(width: 40, height: 34)
      }
    }
  }

  /// 三行功能开关（要演的那一行在里面，别的淡一点）
  private func featureSwitches(_ target: Feature) -> some View {
    var rows = Array(Feature.listed.prefix(3))
    if !rows.contains(target) { rows[rows.count - 1] = target }
    return VStack(alignment: .leading, spacing: 7) {
      ForEach(rows, id: \.self) { feature in
        HStack(spacing: 8) {
          KindTile(symbol: feature.page.symbol, color: feature.page.color, size: 18)
          Capsule().fill(Color.primary.opacity(0.22)).frame(width: 46, height: 4)
          DemoToggleIndicator(isOn: isOn(feature, target: target))
        }
        .opacity(feature == target ? 1 : 0.45)
      }
    }
  }

  /// 语言：跟随系统、中、A 三颗键，选的那颗亮
  private var languageKeys: some View {
    HStack(spacing: 8) {
      ForEach(InterfaceLanguage.allCases) { option in
        let lit = option == language && frame.beat >= 1
        DemoKey(held: option == language && frame.beat == 1, lit: lit) {
          Group {
            switch option {
            case .system: Image(systemName: "gearshape.fill").font(.system(size: 14))
            case .chinese: Text(verbatim: "中").font(.system(size: 15, weight: .medium))
            case .english: Text(verbatim: "A").font(.system(size: 15, weight: .medium))
            }
          }
          .frame(width: 34, height: 32)
        }
      }
    }
  }

  /// 一扇小窗口：三颗红绿灯，第 1 拍按红灯，第 2 拍窗口收走
  private var closingWindow: some View {
    VStack(alignment: .leading, spacing: 6) {
      HStack(spacing: 4) {
        Circle().fill(Color(nsColor: .systemRed))
          .frame(width: 8, height: 8)
          .overlay {
            if frame.beat == 1 {
              Image(systemName: "xmark").font(.system(size: 5, weight: .black)).foregroundStyle(
                .black.opacity(0.6))
            }
          }
          .scaleEffect(frame.beat == 1 ? 1.25 : 1)
        Circle().fill(Color(nsColor: .systemYellow)).frame(width: 8, height: 8)
        Circle().fill(Color(nsColor: .systemGreen)).frame(width: 8, height: 8)
      }
      // 画在 ThumbnailBlock（深色里也是浅的）上：用黑
      Capsule().fill(Color.black.opacity(0.22)).frame(width: 50, height: 4)
      Capsule().fill(Color.black.opacity(0.14)).frame(width: 36, height: 4)
    }
    .padding(8)
    .frame(width: 92, height: 60, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 6))
    .scaleEffect(frame.beat == 2 ? 0.6 : 1)
    .opacity(frame.beat == 2 ? 0 : 1)
    // 关掉以后原地留一圈虚线：看得出窗口没了
    .background {
      RoundedRectangle(cornerRadius: 6, style: .continuous)
        .strokeBorder(
          Color.secondary.opacity(0.5), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5])
        )
        .frame(width: 92, height: 60)
        .opacity(frame.beat == 2 ? 1 : 0)
    }
  }

  /// 提示停多久：短、标准、长三条（长短照档位），选的那条强调色
  private var lengthBars: some View {
    VStack(alignment: .leading, spacing: 6) {
      ForEach(Island.DwellLength.allCases, id: \.self) { length in
        HStack(spacing: 6) {
          Image(systemName: "timer").font(.system(size: 10, weight: .semibold))
            .foregroundStyle(length == dwell ? Style.brand : .secondary)
          Capsule()
            .fill(length == dwell ? Style.brand : Color.primary.opacity(0.18))
            .frame(width: 34 * length.scale, height: 6)
        }
      }
    }
    .frame(width: 100, alignment: .leading)
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      switch shown {
      case .features(let feature):
        statusIcon(size)
        home(feature: target(feature), plugin: nil).position(x: size.width - 58, y: 54)
      case .plugins:
        statusIcon(size)
        home(feature: nil, plugin: frame.beat >= 2 ? newPlugin : nil)
          .position(x: size.width - 58, y: 54)
      case .language:
        languageWindow.position(x: size.width / 2, y: size.height / 2 + 6)
      case .login: loginScreen(size)
      case .dockIcon: dock(size)
      case .noticeLength:
        if frame.beat == 1 {
          GeneralNoticePill(progress: 1 - frame.elapsed)
            .animation(
              frame.elapsed > 0 ? Style.Curve.keyHold(seconds: seconds) : nil,
              value: frame.elapsed
            )
            .transition(.opacity.combined(with: .scale(scale: 0.7, anchor: .top)))
            .position(x: size.width / 2, y: 26)
        }
      case .hidesInFullScreen: fullScreen(size)
      case .hidesFromCapture: capture(size)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    .animation(Style.Motion.pop.curve, value: frame.beat)
  }

  /// 菜单栏右边的 Kitty 图标（照「图标样式」）和两颗别人的
  private func statusIcon(_ size: CGSize) -> some View {
    HStack(spacing: 6) {
      ForEach(0..<2, id: \.self) { _ in
        RoundedRectangle(cornerRadius: 1.5, style: .continuous).frame(width: 7, height: 7)
          .opacity(0.5)
      }
      Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(height: 9)
    }
    .foregroundStyle(colorScheme == .dark ? Color.white : Color.black)
    .position(x: size.width - 30, y: 6)
  }

  /// 主界面：开着的功能一节、添加了的插件一节（最多四格）；feature 是要演的那个功能（关着时那格是一圈虚线），
  /// plugin 是刚添加的那个插件（描一圈强调色）
  private func home(feature: Feature?, plugin: Feature?) -> some View {
    let core = Feature.listed.compactMap { item -> GeneralHomeSketch.Item? in
      if item == feature {
        return .init(
          id: item.rawValue, symbol: item.page.symbol, color: item.page.color,
          state: isOn(item, target: item) ? .highlighted : .ghost)
      }
      guard enabled.contains(item) else { return nil }
      return .init(id: item.rawValue, symbol: item.page.symbol, color: item.page.color)
    }
    var plugins = Feature.allCases.filter { $0.isPlugin && enabled.contains($0) }.prefix(4).map {
      GeneralHomeSketch.Item(id: $0.rawValue, symbol: $0.page.symbol, color: $0.page.color)
    }
    if let plugin {
      plugins.append(
        .init(
          id: plugin.rawValue, symbol: plugin.page.symbol, color: plugin.page.color,
          state: .highlighted))
    }
    return GeneralHomeSketch(
      sections: [.init(titled: true, items: core)]
        + (plugins.isEmpty ? [] : [.init(titled: true, items: Array(plugins))]),
      tile: 13, columns: 4)
  }

  /// 一扇缩小的设置窗口：侧栏三行，字跟着语言换
  private var languageWindow: some View {
    let english = frame.beat >= 2 ? resolvedLanguage == .english : resolvedLanguage != .english
    let words = english ? ["General", "Clipboard", "Translate"] : ["通用", "剪贴板", "翻译"]
    let tiles: [(String, Color)] = [
      (SettingsPage.general.symbol, Style.Family.general),
      (SettingsPage.clipboard.symbol, Style.Family.clipboard),
      (SettingsPage.translate.symbol, Style.Family.translate),
    ]
    return HStack(alignment: .top, spacing: 0) {
      VStack(alignment: .leading, spacing: 5) {
        HStack(spacing: 3) {
          ForEach([NSColor.systemRed, .systemYellow, .systemGreen], id: \.self) {
            Circle().fill(Color(nsColor: $0)).frame(width: 5, height: 5)
          }
        }
        .padding(.bottom, 2)
        ForEach(words.indices, id: \.self) { index in
          HStack(spacing: 4) {
            KindTile(symbol: tiles[index].0, color: tiles[index].1, size: 11)
            Text(verbatim: words[index])
              .font(.system(size: 8.5, weight: index == 0 ? .semibold : .regular))
              .foregroundStyle(.black.opacity(0.75))
              .contentTransition(.opacity)
          }
        }
      }
      .padding(7)
      .frame(width: 78, alignment: .leading)
      .background(Color.black.opacity(0.05))
      VStack(alignment: .leading, spacing: 5) {
        Capsule().fill(Color.black.opacity(0.22)).frame(width: 46, height: 4)
        Capsule().fill(Color.black.opacity(0.12)).frame(width: 60, height: 4)
        Capsule().fill(Color.black.opacity(0.12)).frame(width: 52, height: 4)
      }
      .padding(9)
    }
    .frame(width: 170, height: 70, alignment: .topLeading)
    .background(ThumbnailBlock(radius: 6))
    .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
    .overlay(alignment: .topTrailing) {
      // 重新打开的那一下：右上角转一圈的箭头
      Image(systemName: "arrow.clockwise.circle.fill")
        .font(.system(size: 13))
        .foregroundStyle(Style.brand)
        .background(Circle().fill(.white).padding(1))
        .rotationEffect(.degrees(frame.beat >= 2 ? 360 : 0))
        .opacity(frame.beat == 1 ? 1 : 0)
        .offset(x: 5, y: -5)
    }
  }

  /// 登录：锁着的屏幕（暗一层、正中一个头像），登进去以后菜单栏上 Kitty 的图标亮起（开着时）
  private func loginScreen(_ size: CGSize) -> some View {
    let unlocked = frame.beat >= 2
    return ZStack(alignment: .topLeading) {
      if unlocked && loginOn {
        statusIcon(size)
          .transition(.scale(scale: 0.4).combined(with: .opacity))
      } else if unlocked {
        // 关着：别人的两颗照常亮，Kitty 那一格空着
        HStack(spacing: 6) {
          ForEach(0..<2, id: \.self) { _ in
            RoundedRectangle(cornerRadius: 1.5, style: .continuous).frame(width: 7, height: 7)
              .opacity(0.5)
          }
          Color.clear.frame(width: 12, height: 9)
        }
        .foregroundStyle(colorScheme == .dark ? Color.white : Color.black)
        .position(x: size.width - 30, y: 6)
      }
      if !unlocked {
        Color.black.opacity(0.45)
          .transition(.opacity)
        Image(systemName: "person.crop.circle.fill")
          .font(.system(size: 26))
          .foregroundStyle(.white.opacity(0.85))
          .position(x: size.width / 2, y: size.height / 2)
          .transition(.opacity)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .topLeading)
    // 亮起那一下描一圈强调色
    .overlay(alignment: .topTrailing) {
      if unlocked && loginOn {
        RoundedRectangle(cornerRadius: 3, style: .continuous)
          .strokeBorder(Style.brand, lineWidth: 1.2)
          .frame(width: 18, height: 13)
          .offset(x: -8, y: 0)
          .transition(.scale(scale: 1.6).combined(with: .opacity))
      }
    }
  }

  /// 底下一条程序坞：三个别的 App + Kitty（带开着的小点）；关窗口以后照设置留着或收起
  private func dock(_ size: CGSize) -> some View {
    let gone = frame.beat >= 2 && !dockIcon
    return HStack(spacing: 5) {
      ForEach(
        [Style.Family.clipboard, Style.Family.translate, Style.Family.notes], id: \.self
      ) {
        RoundedRectangle(cornerRadius: 4, style: .continuous).fill($0.opacity(0.8))
          .frame(width: 18, height: 18)
      }
      if !gone {
        Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 20, height: 20)
          .overlay(alignment: .bottom) {
            Circle().fill(Color.primary.opacity(0.7)).frame(width: 3, height: 3).offset(y: 4)
          }
          .overlay {
            RoundedRectangle(cornerRadius: 6, style: .continuous)
              .strokeBorder(Style.brand, lineWidth: 1.5)
              .padding(-2)
              .opacity(frame.beat >= 2 ? 1 : 0)
          }
          .transition(.scale(scale: 0.3).combined(with: .opacity))
      }
    }
    .padding(5)
    .background(
      Color.white.opacity(0.35), in: RoundedRectangle(cornerRadius: 8, style: .continuous)
    )
    .position(x: size.width / 2, y: size.height - 17)
  }

  /// 全屏看视频：第 1 拍黑底铺满，第 2 拍来了一条提示——藏起来时顶上只露一个淡淡的静音铃铛，不藏就盖在视频上
  private func fullScreen(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      if frame.beat >= 1 {
        ZStack {
          Color.black
          Image(systemName: "play.fill").font(.system(size: 16)).foregroundStyle(
            .white.opacity(0.8))
          Capsule().fill(.white.opacity(0.35)).frame(width: size.width - 60, height: 3)
            .overlay(alignment: .leading) {
              Capsule().fill(.white).frame(width: (size.width - 60) * 0.35, height: 3)
            }
            .position(x: size.width / 2, y: size.height - 12)
        }
        .frame(width: size.width, height: size.height)
        .transition(.scale(scale: 0.45, anchor: .topLeading).combined(with: .opacity))
      }
      if frame.beat >= 2 {
        Group {
          if hidesInFullScreen {
            Image(systemName: "bell.slash.fill")
              .font(.system(size: 10))
              .foregroundStyle(.white.opacity(0.45))
          } else {
            GeneralNoticePill()
          }
        }
        .transition(.opacity.combined(with: .scale(scale: 0.7, anchor: .top)))
        .position(x: size.width / 2, y: 18)
      }
    }
  }

  /// 截图：桌面上挂着一条提示，第 1 拍框选住上半块，第 2 拍拍好的那张缩到右下角——藏起来时那张里没有提示
  private func capture(_ size: CGSize) -> some View {
    let region = CGRect(x: size.width / 2 - 90, y: 4, width: 180, height: 50)
    return ZStack(alignment: .topLeading) {
      GeneralNoticePill().position(x: size.width / 2, y: 24)
      if frame.beat == 1 {
        Rectangle()
          .strokeBorder(.white, style: StrokeStyle(lineWidth: 1.2, dash: [4, 3]))
          .frame(width: region.width, height: region.height)
          .position(x: region.midX, y: region.midY)
          .transition(.opacity)
      }
      if frame.beat >= 2 {
        capturedCard
          .transition(.scale(scale: 2.2, anchor: .top).combined(with: .opacity))
          .position(x: size.width - 52, y: size.height - 26)
      }
    }
  }

  /// 拍好的那张：一小块桌面，没藏时上面带着那条提示
  private var capturedCard: some View {
    ZStack(alignment: .top) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      if !hidesFromCapture {
        Capsule().fill(.black).frame(width: 40, height: 9).padding(.top, 6)
      }
    }
    .frame(width: 72, height: 30)
    .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
    .shotCard(RoundedRectangle(cornerRadius: 4, style: .continuous))
  }

  // MARK: 演

  private func cycle(_ scene: GeneralDemoScene) async {
    let pause = GeneralDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = GeneralDemoFrame(beat: 0)
    }
    guard await pause(700) else { return }
    switch scene {
    case .noticeLength:
      frame.beat = 1
      guard await pause(350) else { return }
      frame.elapsed = 1
      guard await pause(Int(seconds * 1000)) else { return }
      frame.beat = 2
      guard await pause(600) else { return }
    case .features:
      // 拨过去、看一会儿入口没了，再拨回来
      frame.beat = 1
      guard await pause(1800) else { return }
      frame.beat = 0
      guard await pause(900) else { return }
    default:
      frame.beat = 1
      guard await pause(scene == .hidesInFullScreen ? 900 : 650) else { return }
      frame.beat = 2
      guard await pause(1900) else { return }
    }
    _ = await pause(500)
  }
}

// MARK: 几块舞台共用的小件

/// 刘海上冒出来的一条提示：黑底胶囊，左边一个语气色的符号、右边两行；progress 不是 nil 时底下一条细条（还剩多少）
struct GeneralNoticePill: View {
  var symbol = "checkmark.circle.fill"
  var tint: Color = Color(nsColor: .systemGreen)
  /// 来源 App 的图标位（外来提示）：一块家族色的小方块代替真图标
  var source: Color? = nil
  var progress: Double? = nil

  var body: some View {
    HStack(spacing: 6) {
      ZStack(alignment: .bottomTrailing) {
        if let source {
          RoundedRectangle(cornerRadius: 3, style: .continuous).fill(source)
            .frame(width: 13, height: 13)
          Circle().fill(tint).frame(width: 6, height: 6).offset(x: 2, y: 2)
        } else {
          Image(systemName: symbol).font(.system(size: 11, weight: .semibold))
            .foregroundStyle(tint)
            .contentTransition(.symbolEffect(.replace))
        }
      }
      VStack(alignment: .leading, spacing: 3) {
        Capsule().fill(.white.opacity(0.85)).frame(width: 46, height: 3)
        Capsule().fill(.white.opacity(0.45)).frame(width: 32, height: 3)
      }
      Spacer(minLength: 0)
    }
    .padding(.horizontal, 9)
    .frame(width: 108, height: 24)
    .background(.black, in: Capsule())
    .overlay(alignment: .bottom) {
      if let progress {
        GeometryReader { bar in
          Capsule().fill(Style.brand).frame(width: bar.size.width * max(0, progress), height: 2)
        }
        .frame(width: 72, height: 2)
        .padding(.bottom, 2)
      }
    }
  }
}

/// 主界面（菜单栏左键点开的那块）缩小版：一节一节的格子，节上一条短横当标题；highlighted 描一圈强调色，ghost 是一圈虚线（藏掉 /
/// 关掉的那一格）
struct GeneralHomeSketch: View {
  struct Item: Identifiable, Equatable {
    enum State { case normal, highlighted, ghost }
    let id: String
    var symbol: String? = nil
    let color: Color
    var state: State = .normal
  }

  struct Section: Equatable {
    var titled: Bool
    var items: [Item]
  }

  let sections: [Section]
  var tile: CGFloat = 13
  var columns = 5
  /// 格子之间
  var gap: CGFloat = 3

  var body: some View {
    VStack(alignment: .leading, spacing: gap + 2) {
      ForEach(sections.indices, id: \.self) { index in
        let section = sections[index]
        VStack(alignment: .leading, spacing: gap) {
          if section.titled {
            Capsule().fill(Color.black.opacity(0.22)).frame(width: tile * 1.6, height: 2.5)
          }
          LazyVGrid(
            columns: Array(repeating: GridItem(.fixed(tile), spacing: gap), count: columns),
            alignment: .leading, spacing: gap
          ) {
            ForEach(section.items) { cell($0) }
          }
        }
      }
    }
    .padding(6)
    .frame(width: CGFloat(columns) * tile + CGFloat(columns - 1) * gap + 12, alignment: .leading)
    .background(ThumbnailBlock(radius: 6))
  }

  /// 格子多（添加了很多插件）时缩小一点放得下：从 8 往下挑最大的一档（间距 2、一行 columns 格）
  static func tile(fitting sections: [Section], height: CGFloat, columns: Int = 5) -> CGFloat {
    let gap: CGFloat = 2
    for tile in stride(from: CGFloat(8), to: 4, by: -1) {
      let body = sections.reduce(CGFloat(0)) { sum, section in
        let rows = CGFloat((section.items.count + columns - 1) / columns)
        return sum + (section.titled ? 2.5 + gap : 0) + rows * tile + max(0, rows - 1) * gap
      }
      if 12 + body + CGFloat(max(0, sections.count - 1)) * (gap + 2) <= height { return tile }
    }
    return 4
  }

  @ViewBuilder private func cell(_ item: Item) -> some View {
    let ring = RoundedRectangle(cornerRadius: Style.Radius.tile(tile) + 2, style: .continuous)
    switch item.state {
    case .ghost:
      RoundedRectangle(cornerRadius: Style.Radius.tile(tile), style: .continuous)
        .strokeBorder(Color.black.opacity(0.4), style: StrokeStyle(lineWidth: 1, dash: [2.5, 2]))
        .frame(width: tile, height: tile)
        .transition(.opacity)
    case .normal, .highlighted:
      Group {
        if let symbol = item.symbol, tile >= 12 {
          KindTile(symbol: symbol, color: item.color, size: tile)
        } else {
          RoundedRectangle(cornerRadius: Style.Radius.tile(tile), style: .continuous)
            .fill(item.color.opacity(0.85))
            .frame(width: tile, height: tile)
        }
      }
      .overlay {
        if item.state == .highlighted {
          ring.strokeBorder(Style.brand, lineWidth: 1.5).padding(-2.5)
        }
      }
      .transition(.scale(scale: 0.4).combined(with: .opacity))
    }
  }
}

// MARK: 「高级…」里的 ⓘ 演示

/// 触控板触感：左边一块框选往窗口边上拖、吸住，右边触控板上一圈波纹（关着时没有波纹）
struct GeneralHapticsDemo: View {
  let on: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "框选吸到窗口边"), result: on ? String(localized: "触控板轻轻一下") : nil,
          unset: .off)
      ) {
        HStack(spacing: 16) {
          // 一扇窗口，框选的虚线框往它的右边吸
          ZStack(alignment: .topLeading) {
            VStack(spacing: 0) {
              Color.primary.opacity(0.12).frame(height: 7)
              Color(nsColor: .textBackgroundColor)
            }
            .frame(width: 52, height: 40)
            .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
            .overlay(
              RoundedRectangle(cornerRadius: 4, style: .continuous)
                .strokeBorder(Color(nsColor: .tertiaryLabelColor), lineWidth: 1))
            Rectangle()
              .strokeBorder(Style.brand, style: StrokeStyle(lineWidth: 1.2, dash: [3, 2]))
              // 吸住时框贴着窗口外沿（往外让 2 pt，窗口的边还看得见）
              .frame(width: step >= 1 ? 56 : 40, height: step >= 1 ? 44 : 30)
              .offset(x: step >= 1 ? -2 : 8, y: step >= 1 ? -2 : 6)
          }
          .frame(width: 80, height: 60)
          DemoHapticRipple(
            enabled: on, pulse: step >= 1 ? 0.7 : 0, size: CGSize(width: 96, height: 60))
        }
      }
    }
  }
}

/// 数据目录：一份数据飞进文件夹、落进去打个勾
struct GeneralDataFolderDemo: View {
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      DemoCanvas(caption: "数据库、图片、备份 → 都在这里") {
        DemoFolderDrop(artifact: .document, progress: step >= 1 ? 1 : 0.15)
      }
    }
  }
}
