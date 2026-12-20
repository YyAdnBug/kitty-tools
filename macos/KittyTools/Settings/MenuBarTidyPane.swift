// 设置 › 菜单栏收纳在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 放大的一条带刘海的菜单栏：左边前台 App 的菜单，中间刘海，右边从右往左是时钟、控制中心、电池、Wi‑Fi、一直显示的图标、Kitty 的图标
// （照「图标样式」）和它左边的小箭头；收起的图标平时不在菜单栏上，点小箭头时照「点小箭头」打开菜单栏下面的面板（有刘海时用面板），
// 或者在菜单栏上露出来——露出来的挤到刘海后面、被挡住。停在哪一行描哪一块：
// - 菜单栏上的图标：描面板里收起的那几个；停在布局里的某一格（detail 是它的 bundle id）时那个 App 的真图标出现在它那一排、描它
// - 过程类停在行上循环演：点小箭头（点一下 → 面板 / 露出来）、展开后自动收回（露着、计时、收回；不自动收回时一直露着）、
//   出了问题（一键还原：小箭头没了、全部图标回到菜单栏上）
// - 始终隐藏：⌥ 点小箭头，面板里只列始终隐藏的那几个（关着时一圈虚线）
// 「高级…」里的行照旧在 ⓘ 里演（MenuBarTidyDemo(alone:)）。
// 一切是摆出来的：不读菜单栏、不拖图标、不写偏好；第三方的图标是几种常见样子的单色符号。

import SwiftUI

struct MenuBarTidyPane: View {
  let item: SettingsItem?
  /// 布局里停在哪一格（那个 App 的 bundle id）
  let detail: String?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.menuBarTidyClick) private var click = MenuBarSections.Click.auto.rawValue
  @AppStorage(Prefs.menuBarTidyRehide) private var rehide = 10
  @AppStorage(Prefs.menuBarTidyAlwaysHidden) private var alwaysHidden = false
  @AppStorage(Prefs.menuBarTidySections) private var sectionsText = ""
  @AppStorage(Prefs.statusItemStyle) private var iconStyle = StatusItem.IconStyle.template
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.colorScheme) private var colorScheme

  enum Spot: Hashable { case hidden, tile, chevron, always, bar }

  private static let size = SettingsPaneCard.picture
  private static let barHeight: CGFloat = 16
  /// 刘海：画面是放大的一截菜单栏，左边菜单挤一点，刘海不在正中（右边留出地方看露出来的图标挤到它后面）
  private static let notch = CGSize(width: 52, height: 16)
  private static let notchCenter: CGFloat = 98

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?, detail: String?) -> PanePoint {
    switch item {
    case .menuBarTidyApps?:
      if detail != nil {
        return PanePoint(spot: Spot.tile, tag: "这个 App", note: "拖到哪一排就放在哪一排；点它设分组、什么时候也露出来、演示时藏不藏。")
      }
      return PanePoint(spot: Spot.hidden, tag: "收起", note: "Kitty 图标左边的收起来，点小箭头才露出来；右边的一直显示。")
    case .menuBarTidyClick?:
      return PanePoint(
        spot: Spot.chevron, tag: "小箭头", note: "点 Kitty 图标左边的小箭头：有刘海时打开下面的面板，不会被刘海挡住；也可以直接在菜单栏上露出来。",
        beats: [1000, 2200])
    case .menuBarTidyRehide?:
      let seconds = UserDefaults.standard.object(forKey: Prefs.menuBarTidyRehide) as? Int ?? 10
      return PanePoint(
        spot: Spot.hidden, tag: "展开后自动收回", note: "露出来过这么久自己收回去；指针在菜单栏上、有菜单开着时会等一等。",
        beats: seconds == 0 ? [] : [2000, 1600])
    case .menuBarTidyAlwaysHidden?:
      return PanePoint(spot: Spot.always, tag: "始终隐藏", note: "再多一排：平时点小箭头也不露，⌥ 点小箭头才列出来。")
    case .menuBarTidyReset?:
      return PanePoint(
        spot: Spot.bar, tag: "一键还原", note: "把这个插件改过的全部撤回，图标都回到菜单栏上；要某个图标永远不出现，去系统设置里关掉它。",
        beats: [1200, 2200])
    default:
      return PanePoint(title: "菜单栏收纳现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  /// 演到哪一步：不是过程的行画最后的样子
  private var phase: Int { Self.point(item, detail: detail).beats.isEmpty ? 9 : step }

  // MARK: 菜单栏上的图标

  /// 一格：常见的几种单色符号，或者停着的那个 App 的真图标
  private enum Glyph: Hashable {
    case symbol(String)
    case app(String)
  }

  private static let shownSample: [Glyph] = [.symbol("bolt.fill")]
  private static let hiddenSample: [Glyph] = [
    .symbol("cloud.fill"), .symbol("music.note"), .symbol("timer"), .symbol("bubble.left.fill"),
  ]
  private static let alwaysSample: [Glyph] = [.symbol("tray.full.fill"), .symbol("cpu")]

  /// 停着的那一格在哪一排（照名单；没记的当一直显示）
  private var pointedSection: MenuBarSections.Section? {
    guard item == .menuBarTidyApps, let detail else { return nil }
    let section = MenuBarSections.section(of: detail, in: MenuBarSections.decode(sectionsText))
    return section == .alwaysHidden && !alwaysHidden ? .hidden : section
  }

  private func glyphs(_ section: MenuBarSections.Section) -> [Glyph] {
    let sample =
      switch section {
      case .shown: Self.shownSample
      case .hidden: Self.hiddenSample
      case .alwaysHidden: Self.alwaysSample
      }
    guard pointedSection == section, let detail else { return sample }
    return [.app(detail)] + sample.dropLast()
  }

  // MARK: 收起、露出来

  private enum Reveal { case collapsed, panel, bar, always, everything }

  /// 此刻是什么样子：点小箭头那一段先收着；自动收回那一段最后一步收回；一键还原最后一步全部回到菜单栏上
  private var reveal: Reveal {
    switch item {
    case .menuBarTidyClick?: phase >= 1 ? opened : .collapsed
    case .menuBarTidyRehide?: rehide != 0 && phase >= 1 ? .collapsed : opened
    case .menuBarTidyAlwaysHidden?: .always
    case .menuBarTidyReset?: phase >= 1 ? .everything : .collapsed
    default: .panel
    }
  }

  /// 点小箭头打开的：有刘海时用面板（画的这条有刘海）
  private var opened: Reveal {
    MenuBarSections.Click(rawValue: click) == .bar ? .bar : .panel
  }

  var body: some View {
    ZStack(alignment: .topLeading) {
      LinearGradient(
        colors: AppearanceThumbnail.wallpaper(dark: colorScheme == .dark), startPoint: .top,
        endPoint: .bottom)
      DockPreviewPaneShot(kind: .web, title: Text("Swift 6.2 新功能"))
        .frame(width: 150, height: 104)
        .offset(x: 14, y: 52)
        .paneDim(in: [])
      menuBar
      if reveal == .panel || reveal == .always {
        panel.transition(.opacity.combined(with: .scale(scale: 0.95, anchor: .top)))
      }
      if item == .menuBarTidyRehide {
        if reveal == .collapsed {
          // 收回去了：描圈落在面板原来那儿
          Color.clear.frame(width: 90, height: 28).paneSpot(Spot.hidden)
            .offset(x: 110, y: Self.barHeight + 4)
        } else {
          timer
        }
      }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: phase)
    .animation(reduceMotion ? nil : Style.Motion.settle.curve, value: changes)
    .accessibilityHidden(true)
  }

  private var changes: [String] { [click, "\(rehide)", "\(alwaysHidden)", iconStyle.rawValue] }

  // MARK: 菜单栏

  private var menuBar: some View {
    let dark = colorScheme == .dark
    let ink = dark ? Color.white.opacity(0.9) : Color.black.opacity(0.78)
    return ZStack(alignment: .top) {
      Color(white: dark ? 0 : 1, opacity: 0.4)
      HStack(spacing: 6) {
        Image(systemName: "apple.logo").font(.system(size: 7.5))
        Text(verbatim: "Safari").font(.system(size: 7, weight: .bold))
        Text("文件")
        Spacer(minLength: 0)
      }
      .font(.system(size: 7))
      .padding(.leading, 8)
      .frame(height: Self.barHeight)
      .paneDim(in: [])
      extras
        .frame(width: Self.size.width - 4, height: Self.barHeight, alignment: .trailing)
      // 刘海盖在最上面：露出来的挤到它后面就被挡住
      UnevenRoundedRectangle(bottomLeadingRadius: 6, bottomTrailingRadius: 6, style: .continuous)
        .fill(.black)
        .frame(width: Self.notch.width, height: Self.notch.height)
        .offset(x: Self.notchCenter - Self.size.width / 2)
    }
    .foregroundStyle(ink)
    .frame(width: Self.size.width, height: Self.barHeight)
  }

  /// 右半边：（露出来时）收起的、小箭头、Kitty 图标、一直显示的、系统的几个
  private var extras: some View {
    HStack(spacing: 4) {
      if reveal == .bar || reveal == .everything {
        HStack(spacing: 5) {
          if reveal == .everything { ForEach(glyphs(.alwaysHidden), id: \.self) { glyph($0) } }
          ForEach(glyphs(.hidden), id: \.self) { glyph($0) }
        }
        .modifier(HiddenSpot(on: reveal == .bar))
        .transition(.opacity)
      }
      if reveal != .everything {
        Image(systemName: reveal == .collapsed ? "chevron.left" : "chevron.right")
          .font(.system(size: 6.5, weight: .bold))
          .frame(width: 8, height: 12)
          .background(
            RoundedRectangle(cornerRadius: 2.5, style: .continuous)
              .fill(Color.primary.opacity(reveal == .panel || reveal == .always ? 0.16 : 0))
          )
          .paneSpot(Spot.chevron)
          .overlay(alignment: .topLeading) {
            if item == .menuBarTidyClick || item == .menuBarTidyAlwaysHidden {
              DemoPointer().scaleEffect(0.85).offset(x: 1, y: 4)
            }
          }
      }
      Image(nsImage: iconStyle.image).resizable().scaledToFit().frame(height: 9)
      HStack(spacing: 5) {
        ForEach(glyphs(.shown), id: \.self) { glyph($0) }
      }
      .modifier(ShownSpot(on: pointedSection == .shown))
      Image(systemName: "wifi")
      Image(systemName: "battery.75percent")
      Text(verbatim: "10:24")
    }
    .font(.system(size: 7, weight: .medium))
    .modifier(BarSpot())
  }

  @ViewBuilder private func glyph(_ glyph: Glyph) -> some View {
    switch glyph {
    case .symbol(let name):
      Image(systemName: name).font(.system(size: 7)).frame(width: 9)
    case .app(let bundle):
      PaneAppIcon(bundle: bundle, symbol: "app", color: .gray).frame(width: 10, height: 10)
        .paneSpot(Spot.tile)
    }
  }

  // MARK: 面板

  /// 小箭头下面的面板：收起的那几个（⌥ 点时只列始终隐藏的；关着时一圈虚线）
  private var panel: some View {
    let always = reveal == .always
    let shape = RoundedRectangle(cornerRadius: 8, style: .continuous)
    return VStack(alignment: .trailing, spacing: 3) {
      HStack(spacing: 4) {
        if always, !alwaysHidden {
          PaneGhost(radius: 5).frame(width: 52, height: 20).paneSpot(Spot.always)
        } else {
          HStack(spacing: 4) {
            ForEach(glyphs(always ? .alwaysHidden : .hidden), id: \.self) { glyph in
              Group {
                switch glyph {
                case .symbol(let name):
                  Image(systemName: name).font(.system(size: 9)).frame(width: 16, height: 16)
                case .app(let bundle):
                  PaneAppIcon(bundle: bundle, symbol: "app", color: .gray)
                    .frame(width: 14, height: 14).frame(width: 16, height: 16)
                    .paneSpot(Spot.tile)
                }
              }
              .background(
                RoundedRectangle(cornerRadius: 4, style: .continuous).fill(
                  Color.primary.opacity(0.06)))
            }
          }
          .paneSpot(always ? Spot.always : Spot.hidden, also: [Spot.tile, Spot.chevron])
        }
      }
      .padding(5)
      .background(.regularMaterial, in: shape)
      .overlay(shape.hairlineBorder())
      .shadow(color: .black.opacity(0.2), radius: 5, y: 2)
      if always {
        HStack(spacing: 2) {
          PaneKey(text: "⌥", pressed: true)
          Text("⌥ 点小箭头").font(.system(size: 6)).foregroundStyle(.secondary)
        }
      }
    }
    .frame(width: 200, alignment: .trailing)
    .offset(y: Self.barHeight + 4)
  }

  /// 展开后自动收回：面板旁边一个计时的小签
  private var timer: some View {
    let seconds = MenuBarTidyTab.rehideTitle(rehide)
    return HStack(spacing: 3) {
      Image(systemName: rehide == 0 ? "pin.fill" : "timer").font(
        .system(size: 7, weight: .semibold))
      Text(verbatim: seconds).font(.system(size: 7, weight: .medium)).monospacedDigit()
    }
    .padding(.horizontal, 6)
    .frame(height: 14)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .offset(x: 60, y: Self.barHeight + 10)
  }
}

/// 露在菜单栏上的收起的那几个（选了「在菜单栏上露出来」时）：描它们
private struct HiddenSpot: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on {
      content.paneSpot(MenuBarTidyPane.Spot.hidden, also: [MenuBarTidyPane.Spot.tile])
    } else {
      content
    }
  }
}

/// 一直显示的那几个：停着的那一格在这一排时不淡
private struct ShownSpot: ViewModifier {
  let on: Bool
  func body(content: Content) -> some View {
    if on { content } else { content.paneDim(in: [MenuBarTidyPane.Spot.bar]) }
  }
}

/// 一键还原描整个右半边
private struct BarSpot: ViewModifier {
  func body(content: Content) -> some View {
    content.paneSpot(
      MenuBarTidyPane.Spot.bar,
      also: [MenuBarTidyPane.Spot.chevron, MenuBarTidyPane.Spot.hidden, MenuBarTidyPane.Spot.tile])
  }
}
