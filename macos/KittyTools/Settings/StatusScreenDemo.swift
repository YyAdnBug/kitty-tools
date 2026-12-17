// 设置 › 状态屏页头下面的演示（2026-12-17「设置的演示」第 8 批，mac-whisker/settings.md「设置的演示」）。
// 左边手上的东西（状态列表、快捷键、动画开关、下载表情、Esc 键、鼠标），下面一行「怎么做 → 会怎样」，右边一小块屏幕演结果。几段——
// 状态（进入排在最前面的那个 → 照它的样式盖住屏幕）、按快捷键直接进入（开着直接进；关着先出一排卡片再选）、告示上的动画（表情跳 /
// 不动）、自动下载动画表情（下好了才动 / 先显示缩略图；提醒页「图标」那一行同一个偏好，同一块画法）、怎么退出（按住 Esc 两秒，
// 圈走满告示收起）、有人碰键盘鼠标时显示怎么退出（底下冒出提示 / 不冒）。
// 详情页（StatusPresetDetail）的样式、电源缩略图和几个 ⓘ 弹出框也在这里（缩小的告示 StatusNoticeSketch 共用）。
// 一切是摆出来的：不进入状态屏、不拦输入、不下载表情（DemoEmoji 只画已经有的静止画面或缩略图）、不写偏好；状态列表由页面传进来。

import SwiftUI

enum StatusDemoScene: Hashable {
  case list, entersFirst, animations, emojiDownloads, exit, exitHint
}

typealias StatusDemoFocus = DemoFocus<StatusDemoScene>

/// 舞台此刻的样子
struct StatusDemoFrame: Equatable {
  /// 0 = 起始，1 = 手上那一下（按键、选卡片、碰鼠标），2 = 结果，3 = 后续（选了卡片之后进去）
  var beat = 2
  /// Esc 按住了多少 / 表情下了多少（0 … 1）
  var progress = 0.0
  /// 表情跳了几下（动画开着时）
  var wiggle = 0

  /// 静止帧：结果那一下
  static func still(_ scene: StatusDemoScene) -> Self {
    switch scene {
    case .exit: Self(beat: 1, progress: 0.6)
    case .emojiDownloads: Self(beat: 2, progress: 1)
    default: Self(beat: 2)
    }
  }
}

struct StatusScreenDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: StatusDemoScene, frame: StatusDemoFrame)?
  /// 状态列表（页面给：截图自检传固定的那份）
  let presets: [StatusPreset]
  @Environment(StatusDemoFocus.self) private var focus: StatusDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.statusScreenHotKeyEntersFirst) private var entersFirst = false
  @AppStorage(Prefs.statusScreenAnimations) private var animations = true
  @AppStorage(Prefs.statusScreenExitHint) private var exitHint = true
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true
  @State private var shown: StatusDemoScene
  @State private var frame: StatusDemoFrame

  init(staged: (scene: StatusDemoScene, frame: StatusDemoFrame)? = nil, presets: [StatusPreset]) {
    self.staged = staged
    self.presets = presets
    _shown = State(initialValue: staged?.scene ?? .list)
    _frame = State(initialValue: staged?.frame ?? .still(.list))
  }

  private var play: StatusDemoFocus.Play {
    let values = [
      "\(entersFirst)", "\(animations)", "\(exitHint)", "\(downloads)",
      presets.map { "\($0.id)\($0.symbol)\($0.style.rawValue)" }.joined(separator: ","),
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .list, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.list], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
        .animation(Style.Motion.pop.curve, value: frame.beat)
    } screen: {
      DemoDesk(window: shown == .emojiDownloads ? 0 : 1, menuBar: 7) { size in screen(size) }
    }
    .task(id: play) {
      await StatusDemoFocus.run(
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

  /// 排在最前面的那个（列表、快捷键两段照它画：熄屏就是一片黑，同真的）
  private var first: StatusPreset { presets.first ?? StatusPreset.builtIn[0] }

  /// 动画、退出几段要看得见告示：挑第一个告示 / 透出的，没有就用自带的「马上回来」
  private var visible: StatusPreset {
    presets.first { $0.style == .sign || $0.style == .dim }
      ?? StatusPreset.builtIn.first { $0.id == "back" } ?? StatusPreset.builtIn[0]
  }

  /// 状态屏的全局快捷键（键帽上的字）；没设是空的
  private var hotKeys: [String] { KeyCombo.caps(HotKeyAction.statusScreen.hotKey?.display ?? "") }

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .list:
      return .demoCaption(String(localized: "进入一个状态"), result: String(localized: "盖住屏幕显示告示"))
    case .entersFirst:
      return .demoCaption(
        String(
          localized: "statusScreen.demo.hotkey", defaultValue: "按状态屏的快捷键",
          comment: "短说法：设置 › 状态屏演示里那句说明的前一半（按状态屏的全局快捷键）"),
        result: entersFirst ? String(localized: "直接进第一个状态") : String(localized: "先出一排卡片再选"))
    case .animations:
      return .demoCaption(
        String(localized: "进入一个状态"),
        result: animations ? String(localized: "表情会动") : String(localized: "表情停着不动"))
    case .emojiDownloads: return EmojiDownloadSketch.caption(on: downloads)
    case .exit:
      return .demoCaption(String(localized: "按住 Esc 两秒"), result: String(localized: "退出状态屏"))
    case .exitHint:
      return .demoCaption(
        String(localized: "有人动了鼠标"),
        result: exitHint ? String(localized: "底下提示怎么退出") : String(localized: "不提示，只能按住 Esc"))
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .list: presetCards
    case .entersFirst:
      if hotKeys.isEmpty {
        DemoKey(held: frame.beat == 1, lit: frame.beat >= 1) {
          Image(systemName: "keyboard")
            .font(.system(size: 16, weight: .medium))
            .frame(width: 44, height: 32)
        }
      } else {
        DemoKeyCombo(keys: hotKeys, held: frame.beat == 1, lit: frame.beat >= 1)
      }
    case .animations:
      HStack(spacing: 10) {
        Image(systemName: "sparkles")
          .font(.system(size: 24, weight: .medium))
          .foregroundStyle(animations ? Style.brand : .secondary)
        DemoToggleIndicator(isOn: animations)
      }
    case .emojiDownloads: EmojiDownloadSketch.Device(on: downloads)
    case .exit:
      DemoKey(held: frame.beat == 1, lit: frame.progress >= 1) {
        Text(verbatim: "esc")
          .font(.system(size: 13, weight: .medium, design: .rounded))
          .frame(width: 44, height: 32)
      }
      .overlay {
        Circle()
          .trim(from: 0, to: frame.progress)
          .stroke(Style.brand, style: StrokeStyle(lineWidth: 2.5, lineCap: .round))
          .rotationEffect(.degrees(-90))
          .frame(width: 62, height: 62)
          .animation(
            frame.progress > 0 ? Style.Curve.keyHold(seconds: ExitHold.seconds) : nil,
            value: frame.progress)
      }
    case .exitHint:
      Image(systemName: "computermouse.fill")
        .font(.system(size: 30))
        .foregroundStyle(frame.beat >= 1 ? Style.brand : .secondary)
        .offset(x: frame.beat == 1 ? 10 : 0, y: frame.beat == 1 ? -4 : 0)
        .animation(Style.Motion.glide.curve, value: frame.beat)
    }
  }

  /// 状态列表的前三个：表情 + 两条字，排在最前面的那一张按下去时描强调色
  private var presetCards: some View {
    VStack(alignment: .leading, spacing: 5) {
      ForEach(Array(presets.prefix(3).enumerated()), id: \.offset) { index, preset in
        HStack(spacing: 6) {
          DemoEmoji(id: preset.symbol, size: 15, plain: true)
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(Color.primary.opacity(0.4)).frame(width: 44, height: 3)
            Capsule().fill(Color.primary.opacity(0.18)).frame(width: 30, height: 3)
          }
          Spacer(minLength: 0)
        }
        .padding(.horizontal, 6)
        .frame(width: 108, height: 22)
        .background(
          RoundedRectangle(cornerRadius: 5, style: .continuous)
            .fill(Color.primary.opacity(0.05))
        )
        .overlay {
          if index == 0 && frame.beat >= 1 {
            RoundedRectangle(cornerRadius: 5, style: .continuous)
              .strokeBorder(Style.brand, lineWidth: 1.5)
          }
        }
        .opacity(index == 0 ? 1 : 0.55)
      }
    }
  }

  // MARK: 小屏幕

  @ViewBuilder private func screen(_ size: CGSize) -> some View {
    ZStack {
      switch shown {
      case .list:
        if frame.beat >= 2 {
          notice(first).transition(.opacity.combined(with: .scale(scale: 0.96)))
        }
      case .entersFirst:
        if entersFirst ? frame.beat >= 2 : frame.beat >= 3 {
          notice(first).transition(.opacity.combined(with: .scale(scale: 0.96)))
        } else if !entersFirst && frame.beat == 2 {
          picker(size).transition(.opacity)
        }
      case .animations:
        if frame.beat >= 1 {
          notice(visible, bounce: animations && frame.wiggle % 2 == 1, peek: animations)
            .transition(
              animations
                ? AnyTransition.opacity.combined(with: .scale(scale: 0.85)) : AnyTransition.identity
            )
        }
      case .emojiDownloads:
        EmojiDownloadSketch.Screen(on: downloads, progress: frame.progress, wiggle: frame.wiggle)
      case .exit:
        if frame.beat < 2 {
          notice(visible, hint: frame.beat == 1 ? frame.progress : nil)
            .transition(.opacity)
        }
      case .exitHint:
        notice(visible, hint: exitHint && frame.beat >= 2 ? 0 : nil)
      }
    }
    .frame(width: size.width, height: size.height)
    .animation(Style.Motion.settle.curve, value: frame.beat)
    .overlay {
      // 有人碰鼠标那一段：指针在告示上晃一下
      if shown == .exitHint && frame.beat >= 1 {
        DemoPointer()
          .position(
            x: size.width * (frame.beat == 1 ? 0.62 : 0.58), y: size.height * 0.62
          )
          .animation(Style.Motion.glide.curve, value: frame.beat)
      }
    }
  }

  private func notice(
    _ preset: StatusPreset, bounce: Bool = false, peek: Bool = false, hint: Double? = nil
  ) -> some View {
    StatusNoticeSketch(
      look: preset.style, symbol: preset.symbol, hasDetail: preset.detail != nil,
      showsTime: preset.showsClock, hint: hint, bounce: bounce, peek: peek)
  }

  /// 按快捷键先出的一排卡片（选状态的面板）：前三个状态缩小的告示，排在最前面的那张描强调色
  private func picker(_ size: CGSize) -> some View {
    ZStack {
      Color.black.opacity(0.35)
      HStack(spacing: 8) {
        ForEach(Array(presets.prefix(3).enumerated()), id: \.offset) { index, preset in
          ZStack {
            Color(white: 0.3)
            StatusNoticeSketch(
              look: preset.style, symbol: preset.symbol, hasDetail: preset.detail != nil,
              showsTime: preset.showsClock)
          }
          .frame(width: 64, height: 40)
          .clipShape(RoundedRectangle(cornerRadius: 4, style: .continuous))
          .overlay {
            if index == 0 {
              RoundedRectangle(cornerRadius: 6, style: .continuous)
                .strokeBorder(Style.brand, lineWidth: 2)
                .padding(-3)
            }
          }
        }
      }
    }
  }

  // MARK: 演

  private func cycle(_ scene: StatusDemoScene) async {
    let pause = StatusDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = StatusDemoFrame(beat: 0)
    }
    guard await pause(500) else { return }
    switch scene {
    case .list, .entersFirst:
      frame.beat = 1
      guard await pause(500) else { return }
      frame.beat = 2
      guard await pause(scene == .entersFirst && !entersFirst ? 1300 : 2200) else { return }
      if scene == .entersFirst && !entersFirst {
        frame.beat = 3
        guard await pause(2000) else { return }
      }
    case .animations:
      frame.beat = 1
      guard animations else {
        _ = await pause(2400)
        return
      }
      for _ in 0..<4 {
        guard await pause(450) else { return }
        frame.wiggle += 1
      }
      guard await pause(1200) else { return }
    case .emojiDownloads:
      frame.beat = 1
      guard downloads else {
        _ = await pause(2400)
        return
      }
      frame.progress = 1
      guard await pause(1100) else { return }
      frame.beat = 2
      for _ in 0..<4 {
        guard await pause(420) else { return }
        frame.wiggle += 1
      }
      guard await pause(900) else { return }
    case .exit:
      frame.beat = 1
      guard await pause(80) else { return }
      frame.progress = 1
      guard await pause(Int(ExitHold.seconds * 1000) + 100) else { return }
      frame.beat = 2
      guard await pause(1600) else { return }
    case .exitHint:
      frame.beat = 1
      guard await pause(600) else { return }
      frame.beat = 2
      guard await pause(2200) else { return }
    }
    _ = await pause(400)
  }
}

// MARK: 几块共用的小件

/// 舞台里的一个表情：静止画面（没解好、没下好的画缩略图），不去下载；自己挑的系统表情画那个字；空的、熄屏样式画家族色块
struct DemoEmoji: View {
  let id: String
  var size: CGFloat
  /// 没表情时画不画家族色块（列表里的那一格）；false 时空着
  var plain = false
  /// 家族色块里的符号和颜色（提醒用闹钟）
  var plainSymbol = StatusPreset.plainSymbol
  var plainColor = Style.Family.statusScreen

  var body: some View {
    let symbol = StatusEmoji.canonical(id)
    if StatusEmoji.isCustom(symbol) {
      Text(symbol).font(.system(size: size * 0.82)).frame(width: size, height: size)
    } else if !symbol.isEmpty,
      let still = StatusEmoji.still(symbol) ?? StatusEmoji.thumbnail(symbol)
    {
      Image(decorative: still, scale: 1)
        .resizable()
        .interpolation(.high)
        .frame(width: size, height: size)
    } else if plain || !symbol.isEmpty {
      KindTile(symbol: plainSymbol, color: plainColor, size: size)
    } else {
      Color.clear.frame(width: size, height: size)
    }
  }
}

/// 缩小的状态屏：照四种样式画——熄屏纯黑；告示黑底、正中表情 + 两条字（+ 一条时间）；透出压暗（后面的桌面由调用的地方垫）；
/// 不遮屏只在菜单栏下面一颗胶囊。图里不写字（标题、说明、时间是几条横线）；大小跟着给的地方走（舞台、缩略图、ⓘ 都用它）
struct StatusNoticeSketch: View {
  /// 标题 / 说明哪一条描强调色（ⓘ「标题和说明出现在哪」）
  enum Line { case title, detail }

  var look: StatusPreset.Look = .sign
  var symbol = "alarm-clock"
  var hasDetail = true
  var showsTime = true
  /// 底下「按住 Esc」那颗提示：nil = 不露；数值 = 按住了多少（0 … 1）
  var hint: Double? = nil
  /// 表情跳一下（动画开着时）
  var bounce = false
  /// 屏幕右边探出一双眼睛（动画开着时，同真的；熄屏、不遮屏不探）
  var peek = false
  var highlight: Line? = nil

  var body: some View {
    GeometryReader { proxy in
      let size = proxy.size
      let unit = size.height / 100
      ZStack {
        switch look {
        case .blackout: Color.black
        case .sign: Color(white: 0.07)
        case .dim: Color.black.opacity(0.6)
        case .clear: Color.clear
        }
        if look == .sign || look == .dim {
          VStack(spacing: 5 * unit) {
            if !symbol.isEmpty {
              DemoEmoji(id: symbol, size: 30 * unit)
                // 颜色很深的表情（开会的两个人影）垫一团柔和的亮光，同告示上的
                .background {
                  if StatusEmoji.dim.contains(StatusEmoji.canonical(symbol)) {
                    Circle().fill(.white.opacity(0.35)).blur(radius: 8 * unit)
                  }
                }
                .scaleEffect(bounce ? 1.14 : 1)
                .rotationEffect(.degrees(bounce ? -8 : 0))
                .animation(Style.Motion.pop.curve, value: bounce)
            }
            line(.title, width: size.width * 0.34, height: max(2, 6 * unit), opacity: 0.92)
            if hasDetail {
              line(.detail, width: size.width * 0.24, height: max(1.5, 3.5 * unit), opacity: 0.5)
            }
            if showsTime {
              Capsule().fill(.white.opacity(0.3))
                .frame(width: size.width * 0.14, height: max(1.5, 3 * unit))
                .padding(.top, 2 * unit)
            }
          }
        }
        if look == .clear {
          HStack(spacing: 4 * unit) {
            if !symbol.isEmpty { DemoEmoji(id: symbol, size: 10 * unit) }
            line(.title, width: size.width * 0.16, height: max(1.5, 3.5 * unit), opacity: 0.9)
          }
          .padding(.horizontal, 6 * unit)
          .frame(height: 15 * unit)
          .background(.black.opacity(0.78), in: Capsule())
          .frame(maxHeight: .infinity, alignment: .top)
          .padding(.top, 12 * unit)
        }
        if peek && (look == .sign || look == .dim) {
          DemoEmoji(id: StatusEmoji.eyes, size: 24 * unit)
            .rotationEffect(.degrees(-90))
            .position(x: size.width - 4 * unit, y: size.height * 0.7)
            .transition(.move(edge: .trailing))
        }
        if let hint {
          // 底下那颗「按住 Esc 退出」：按住时强调色从左往右填
          Capsule().fill(.white.opacity(0.2))
            .overlay(alignment: .leading) {
              GeometryReader { bar in
                Capsule().fill(Style.brand).frame(width: bar.size.width * min(1, max(0, hint)))
              }
            }
            .overlay {
              Capsule().fill(.white.opacity(0.8)).frame(
                width: size.width * 0.12, height: 2.5 * unit)
            }
            .frame(width: size.width * 0.3, height: 11 * unit)
            .frame(maxHeight: .infinity, alignment: .bottom)
            .padding(.bottom, 8 * unit)
            .transition(.opacity.combined(with: .move(edge: .bottom)))
            .animation(
              hint > 0 ? Style.Curve.keyHold(seconds: ExitHold.seconds) : nil, value: hint)
        }
      }
      .frame(width: size.width, height: size.height)
      .clipped()
    }
  }

  private func line(_ which: Line, width: CGFloat, height: CGFloat, opacity: Double) -> some View {
    Capsule()
      .fill(highlight == which ? Style.brand : .white.opacity(opacity))
      .frame(width: width, height: height)
      .overlay {
        if highlight == which {
          Capsule().strokeBorder(.white.opacity(0.9), lineWidth: 1).padding(-2.5)
        }
      }
  }
}

/// 「自动下载动画表情」（状态屏「动画」、提醒「图标」两处同一个偏好，两块舞台共用）：左边下载的云 + 开关，右边一排表情格子，
/// 选中的那格开着时一圈进度走满、表情换成清楚的会跳；关着时一直是糊一点的缩略图
enum EmojiDownloadSketch {
  /// 演示用的三个：都不在包里（第一次用到时才下）
  static let ids = ["rocket", "party-popper", "black-cat"]

  static func caption(on: Bool) -> Text {
    on
      ? .demoCaption(String(localized: "第一次用到表情"), result: String(localized: "下载好就会动"))
      : .demoCaption(String(localized: "没下好的表情"), result: String(localized: "先显示缩略图"))
  }

  struct Device: View {
    let on: Bool

    var body: some View {
      HStack(spacing: 10) {
        Image(systemName: "icloud.and.arrow.down")
          .font(.system(size: 24, weight: .medium))
          .foregroundStyle(on ? Style.brand : .secondary)
        DemoToggleIndicator(isOn: on)
      }
    }
  }

  struct Screen: View {
    let on: Bool
    /// 下了多少（0 … 1）
    let progress: Double
    let wiggle: Int

    var body: some View {
      HStack(spacing: 10) {
        ForEach(ids, id: \.self) { id in
          let selected = id == ids[1]
          let ready = selected && on && progress >= 1
          ZStack {
            RoundedRectangle(cornerRadius: 7, style: .continuous)
              .fill(Color(nsColor: .controlBackgroundColor).opacity(0.85))
            // 没下好的是缩略图：糊一点、淡一点
            DemoEmoji(id: id, size: 30)
              .blur(radius: ready || !selected ? 0 : 1.4)
              .saturation(ready || !selected ? 1 : 0.5)
              .opacity(ready || !selected ? 1 : 0.55)
              .scaleEffect(ready && wiggle % 2 == 1 ? 1.16 : 1)
              .rotationEffect(.degrees(ready && wiggle % 2 == 1 ? -9 : 0))
              .animation(Style.Motion.pop.curve, value: wiggle)
            if selected && on {
              Circle()
                .trim(from: 0, to: progress)
                .stroke(Style.brand, style: StrokeStyle(lineWidth: 2.5, lineCap: .round))
                .rotationEffect(.degrees(-90))
                .frame(width: 40, height: 40)
                .opacity(progress >= 1 ? 0 : 1)
                .animation(Style.Motion.glide.curve, value: progress)
            }
          }
          .frame(width: 48, height: 48)
          .overlay {
            if selected {
              RoundedRectangle(cornerRadius: 9, style: .continuous)
                .strokeBorder(Style.brand, lineWidth: 2)
                .padding(-3)
            }
          }
          .opacity(selected ? 1 : 0.6)
        }
      }
    }
  }
}

// MARK: 详情页（StatusPresetDetail）

/// 「样式」的大卡：熄屏 / 告示 / 透出 / 不遮屏，在一小块桌面上画那个样子
struct StatusLookThumbnail: View {
  let look: StatusPreset.Look
  var symbol = "alarm-clock"

  var body: some View {
    ThumbnailDesk {
      ZStack(alignment: .topLeading) {
        ThumbnailBlock(radius: 3).frame(width: 40, height: 24).offset(x: 8, y: 10)
        StatusNoticeSketch(look: look, symbol: symbol, hasDetail: true, showsTime: look.hasClock)
      }
    }
  }
}

/// 「电源」的小缩略图：照常（闲着屏幕熄了、电脑睡了：月亮）/ 不睡眠（屏幕熄了、电脑醒着：咖啡杯）/ 屏幕常亮（亮着：太阳）
struct StatusPowerThumbnail: View {
  let power: StatusPreset.Power

  var body: some View {
    ThumbnailDesk {
      ZStack {
        Color.black.opacity(power == .displayOn ? 0 : 0.82)
        Image(systemName: symbol)
          .font(.system(size: 15, weight: .semibold))
          .foregroundStyle(power == .displayOn ? Style.brand : .white.opacity(0.9))
          .padding(5)
          .background(
            Circle().fill(power == .displayOn ? .white.opacity(0.85) : .white.opacity(0.12)))
      }
    }
  }

  private var symbol: String {
    switch power {
    case .normal: "moon.zzz.fill"
    case .awake: "cup.and.saucer.fill"
    case .displayOn: "sun.max.fill"
    }
  }
}

/// ⓘ 里一块桌面（同舞台的小屏幕，画小一点）+ 下面一句「怎么做 → 会怎样」
struct StatusPopoverStage<Content: View>: View {
  let caption: Text
  @ViewBuilder let content: (CGSize) -> Content

  var body: some View {
    VStack(spacing: 6) {
      DemoDesk(window: 1, menuBar: 6) { size in content(size) }
        .frame(width: 190, height: 70)
        .clipShape(RoundedRectangle(cornerRadius: 6, style: .continuous))
      caption
        .font(.caption)
        .lineLimit(1)
        .minimumScaleFactor(0.85)
    }
    .padding(.vertical, 8)
  }
}

/// 「鼠标和触控板也拦」：不遮屏时指针去点后面的窗口——拦着时指针上一个停用标、点不进去；不拦时窗口亮一下
struct StatusPointerDemo: View {
  let blocks: Bool
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      StatusPopoverStage(
        caption: .demoCaption(
          String(localized: "不遮屏时点窗口"),
          result: blocks ? String(localized: "点不进去") : String(localized: "照常能点"))
      ) { size in
        ZStack(alignment: .topLeading) {
          StatusNoticeSketch(look: .clear, symbol: "glowing-star", showsTime: false)
          RoundedRectangle(cornerRadius: 4, style: .continuous)
            .strokeBorder(Style.brand, lineWidth: 1.5)
            .frame(width: 150, height: 58)
            .offset(x: 16, y: 18)
            .opacity(step >= 1 && !blocks ? 1 : 0)
          ZStack(alignment: .bottomTrailing) {
            DemoPointer()
            if blocks && step >= 1 {
              Image(systemName: "nosign")
                .font(.system(size: 9, weight: .bold))
                .foregroundStyle(Color(nsColor: .systemOrange))
                .background(Circle().fill(.white).padding(-1))
                .offset(x: 8, y: 6)
            }
          }
          .position(x: step >= 1 ? size.width * 0.5 : size.width * 0.8, y: size.height * 0.62)
        }
        .frame(width: size.width, height: size.height)
      }
    }
  }
}

/// 「显示时间」：告示下面那一行时间（开着有、关着没有）
struct StatusClockDemo: View {
  let shows: Bool

  var body: some View {
    StatusPopoverStage(
      caption: .demoCaption(
        String(localized: "告示下面"),
        result: shows ? String(localized: "写几点开始、过了多久") : String(localized: "不写时间"))
    ) { _ in
      StatusNoticeSketch(look: .sign, symbol: "alarm-clock", hasDetail: false, showsTime: shows)
    }
  }
}

/// 「自动结束」：一圈倒数走完，告示收起（不结束：圈一直不走）
struct StatusAutoEndDemo: View {
  let minutes: Int
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: minutes == 0 ? 0 : 2, staged: staged) { step in
      StatusPopoverStage(
        caption: minutes == 0
          ? .demoCaption(String(localized: "不自动结束"), result: String(localized: "要自己按住 Esc 退出"))
          : .demoCaption(
            String(localized: "过了 \(minutes) 分钟"), result: String(localized: "自己退出状态屏"))
      ) { size in
        ZStack {
          if step < 2 {
            StatusNoticeSketch(
              look: .sign, symbol: "alarm-clock", hasDetail: false, showsTime: true
            )
            .transition(.opacity)
          }
          // 右上角一圈倒数
          Circle()
            .trim(from: 0, to: minutes == 0 ? 1 : 1 - Double(step) / 2)
            .stroke(
              minutes == 0 ? Color.white.opacity(0.35) : Style.brand,
              style: StrokeStyle(lineWidth: 2, lineCap: .round)
            )
            .rotationEffect(.degrees(-90))
            .frame(width: 14, height: 14)
            .position(x: size.width - 14, y: 18)
            .opacity(step < 2 ? 1 : 0)
        }
        .frame(width: size.width, height: size.height)
      }
    }
  }
}

/// 「标题」「说明」：出现在告示正中的哪一条（描强调色）
struct StatusTextDemo: View {
  let line: StatusNoticeSketch.Line

  var body: some View {
    StatusPopoverStage(
      caption: .demoCaption(
        line == .title ? String(localized: "标题") : String(localized: "说明"),
        result: line == .title ? String(localized: "告示正中的大字") : String(localized: "标题下面一行小字"))
    ) { _ in
      StatusNoticeSketch(
        look: .sign, symbol: "alarm-clock", hasDetail: true, showsTime: false, highlight: line)
    }
  }
}
