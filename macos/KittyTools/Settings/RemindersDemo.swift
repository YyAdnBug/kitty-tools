// 设置 › 提醒页头下面的演示（2026-12-17「设置的演示」第 8 批，mac-whisker/settings.md「设置的演示」）。
// 左边手上的东西（提醒列表、「稍后」那颗键、专注模式的月亮、正在开会的视频图标、下载表情），下面一行「怎么做 → 会怎样」，
// 右边一小块屏幕演结果。几段——提醒（到点从刘海弹出一张卡）、「稍后」推多久（点了卡收回去，时间轴走到推到的那一刻再弹）、
// 专注模式开着时（照常弹 / 只挂在刘海上 / 先不响，专注结束再弹；刘海岛没添加时「只挂刘海」照弹、不出声）、开会通话时也算
// 专注模式（开着照上面那一档，关着照常）、自动下载动画表情（同状态屏那一段，StatusScreenDemo.swift 的 EmojiDownloadSketch）。
// 刘海上那张卡（ReminderNotchSketch）详情页的缩略图、ⓘ 弹出框也用（ReminderDetailDemos.swift）。
// 一切是摆出来的：不读真的专注模式、麦克风，不响、不写偏好；提醒列表、刘海岛添加没有由页面传进来。

import SwiftUI

enum RemindersDemoScene: Hashable {
  case list, snooze, focus, calls, emojiDownloads
}

typealias RemindersDemoFocus = DemoFocus<RemindersDemoScene>

/// 舞台此刻的样子
struct RemindersDemoFrame: Equatable {
  /// 0 = 起始，1 = 手上那一下（到点、点「稍后」、打开专注模式），2 = 结果，3 = 后续（推到的那一刻、专注结束）
  var beat = 2
  /// 「稍后」那一段：时间走了多少（0 … 1 = 推到的那一刻）
  var elapsed = 0.0
  /// 表情下了多少（0 … 1）
  var progress = 0.0
  /// 表情跳了几下
  var wiggle = 0

  static func still(_ scene: RemindersDemoScene) -> Self {
    switch scene {
    case .snooze: Self(beat: 2, elapsed: 0.5)
    case .emojiDownloads: Self(beat: 2, progress: 1)
    default: Self(beat: 2)
    }
  }
}

/// 专注模式（或开会）时到点的提醒怎么出（同 ReminderCenter.focusOutcome 的分法）
enum ReminderDemoOutcome: Equatable {
  /// 照常弹出来
  case pop
  /// 照弹、不出声（选了「只挂在刘海上」但刘海岛没添加）
  case popSilent
  /// 只在刘海上挂一个图标
  case ear
  /// 先不响，专注结束再弹
  case hold

  init(_ style: ReminderFocusStyle, islandAdded: Bool) {
    switch style {
    case .light: self = islandAdded ? .ear : .popSilent
    case .hold: self = .hold
    default: self = .pop
    }
  }

  /// 说明的后一半
  var result: String {
    switch self {
    case .pop: String(localized: "照常弹出来")
    case .popSilent: String(localized: "照常弹出、不出声")
    case .ear: String(localized: "只挂在刘海上")
    case .hold: String(localized: "等专注结束再响")
    }
  }
}

struct RemindersDemo: View {
  /// 截图自检：摆一段的某一样（不演）
  let staged: (scene: RemindersDemoScene, frame: RemindersDemoFrame)?
  /// 提醒列表（页面给：截图自检传固定的那份）
  let reminders: [Reminder]
  /// 刘海岛添加没有（页面给：截图自检按传进来的）
  let islandAdded: Bool
  @Environment(RemindersDemoFocus.self) private var focus: RemindersDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.remindersSnoozeMinutes) private var snooze = 5
  @AppStorage(Prefs.remindersDuringFocus) private var during = ReminderFocusStyle.light.rawValue
  @AppStorage(Prefs.remindersDuringCalls) private var duringCalls = true
  @AppStorage(Prefs.emojiPackDownloads) private var downloads = true
  @State private var shown: RemindersDemoScene
  @State private var frame: RemindersDemoFrame

  init(
    staged: (scene: RemindersDemoScene, frame: RemindersDemoFrame)? = nil, reminders: [Reminder],
    islandAdded: Bool
  ) {
    self.staged = staged
    self.reminders = reminders
    self.islandAdded = islandAdded
    _shown = State(initialValue: staged?.scene ?? .list)
    _frame = State(initialValue: staged?.frame ?? .still(.list))
  }

  private var play: RemindersDemoFocus.Play {
    let values = [
      "\(snooze)", during, "\(duringCalls)", "\(downloads)", "\(islandAdded)",
      sample.map { "\($0.id)\($0.symbol)" }.joined(separator: ","),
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
      // 时间轴、表情格子那两段不摆窗口（别和它们叠在一起）
      DemoDesk(window: shown == .snooze || shown == .emojiDownloads ? 0 : 1, menuBar: 7) { size in
        screen(size)
      }
    }
    .task(id: play) {
      await RemindersDemoFocus.run(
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

  /// 左边那几行：列表里的前三条，空着的用示例
  private var sample: [Reminder] {
    Array((reminders.isEmpty ? Reminder.examples : reminders).prefix(3))
  }

  /// 弹出来的那一条
  private var due: Reminder { sample.first ?? Reminder.examples[0] }

  private var style: ReminderFocusStyle { ReminderFocusStyle(rawValue: during) ?? .light }

  /// 这一段到点时怎么出：专注那段照选的那档；开会那段开着照那档、关着照常
  private var outcome: ReminderDemoOutcome {
    switch shown {
    case .focus: ReminderDemoOutcome(style, islandAdded: islandAdded)
    case .calls: duringCalls ? ReminderDemoOutcome(style, islandAdded: islandAdded) : .pop
    default: .pop
    }
  }

  // MARK: 说明

  private var caption: Text {
    switch shown {
    case .list:
      return .demoCaption(String(localized: "到点"), result: String(localized: "从刘海弹出提醒"))
    case .snooze:
      return .demoCaption(
        String(localized: "点「稍后」"), result: String(localized: "\(snooze) 分钟后再提醒"))
    case .focus: return .demoCaption(String(localized: "专注模式时到点"), result: outcome.result)
    case .calls: return .demoCaption(String(localized: "开会、通话时到点"), result: outcome.result)
    case .emojiDownloads: return EmojiDownloadSketch.caption(on: downloads)
    }
  }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .list: rows
    case .snooze:
      DemoKey(held: frame.beat == 1, lit: frame.beat == 1) {
        Image(systemName: "zzz")
          .font(.system(size: 16, weight: .semibold))
          .frame(width: 48, height: 34)
      }
      .overlay(alignment: .topTrailing) {
        // 推多久：数字角标
        Text(verbatim: "\(snooze)")
          .font(.system(size: 10, weight: .bold).monospacedDigit())
          .foregroundStyle(Style.onBrand)
          .padding(.horizontal, 5)
          .frame(height: 15)
          .background(Capsule().fill(Style.brand))
          .offset(x: 8, y: -7)
      }
    case .focus:
      HStack(spacing: 10) {
        Image(systemName: "moon.fill")
          .font(.system(size: 15, weight: .semibold))
          .foregroundStyle(.white)
          .frame(width: 30, height: 30)
          .background(Circle().fill(Color(nsColor: .systemIndigo)))
          .opacity(focusOn ? 1 : 0.45)
        DemoToggleIndicator(isOn: focusOn)
      }
    case .calls:
      Image(systemName: "video.fill")
        .font(.system(size: 15, weight: .semibold))
        .foregroundStyle(.white)
        .frame(width: 40, height: 30)
        .background(
          RoundedRectangle(cornerRadius: 7, style: .continuous).fill(Color(nsColor: .systemGreen))
        )
        .overlay(alignment: .topTrailing) {
          // 麦克风在用：系统菜单栏里那颗橙点
          Circle().fill(Color(nsColor: .systemOrange)).frame(width: 9, height: 9)
            .overlay(Circle().strokeBorder(.white, lineWidth: 1.5))
            .offset(x: 4, y: -4)
            .opacity(focusOn ? 1 : 0)
        }
    case .emojiDownloads: EmojiDownloadSketch.Device(on: downloads)
    }
  }

  /// 专注模式 / 开会开着的那几拍（专注结束那一拍关掉）
  private var focusOn: Bool { frame.beat >= 1 && !(outcome == .hold && frame.beat >= 3) }

  /// 列表里的前三条：图标 + 两条字 + 开关，第一条到点时描强调色
  private var rows: some View {
    VStack(alignment: .leading, spacing: 5) {
      ForEach(Array(sample.enumerated()), id: \.offset) { index, reminder in
        HStack(spacing: 6) {
          DemoEmoji(
            id: reminder.symbol, size: 14, plain: true,
            plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders)
          VStack(alignment: .leading, spacing: 3) {
            Capsule().fill(Color.primary.opacity(0.4)).frame(width: 40, height: 3)
            Capsule().fill(Color.primary.opacity(0.18)).frame(width: 28, height: 3)
          }
          Spacer(minLength: 0)
          DemoToggleIndicator(isOn: reminder.isOn || index == 0)
            .scaleEffect(0.7)
        }
        .padding(.leading, 6)
        .frame(width: 120, height: 22)
        .background(
          RoundedRectangle(cornerRadius: 5, style: .continuous).fill(Color.primary.opacity(0.05))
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
    ZStack(alignment: .top) {
      switch shown {
      case .list:
        ReminderNotchSketch(look: frame.beat >= 2 ? .card : .idle, reminder: due)
      case .snooze:
        ReminderNotchSketch(
          look: frame.beat == 2 ? .idle : .card, reminder: due, pressedLater: frame.beat == 1)
        timeline(size)
      case .focus, .calls:
        focusScreen
      case .emojiDownloads:
        EmojiDownloadSketch.Screen(on: downloads, progress: frame.progress, wiggle: frame.wiggle)
          .frame(maxHeight: .infinity)
      }
    }
    .frame(width: size.width, height: size.height, alignment: .top)
    .overlay(alignment: .topTrailing) {
      // 菜单栏右边：专注模式的月亮 / 麦克风在用的橙点
      if (shown == .focus || shown == .calls) && focusOn {
        Group {
          if shown == .focus {
            Image(systemName: "moon.fill").font(.system(size: 6, weight: .bold))
              .foregroundStyle(Color(nsColor: .systemIndigo))
          } else {
            Circle().fill(Color(nsColor: .systemOrange)).frame(width: 5, height: 5)
          }
        }
        .frame(height: 7)
        .padding(.trailing, 12)
        .transition(.opacity)
      }
    }
    .animation(Style.Motion.settle.curve, value: frame.beat)
  }

  /// 专注 / 开会那两段的结果：弹出、不出声地弹出、只挂在刘海上，或者先空着（虚线是它本来出现的地方）专注结束再弹
  @ViewBuilder private var focusScreen: some View {
    let result = frame.beat >= 2
    switch outcome {
    case .pop, .popSilent:
      ReminderNotchSketch(look: result ? .card : .idle, reminder: due, muted: outcome == .popSilent)
    case .ear:
      ReminderNotchSketch(look: result ? .ear : .idle, reminder: due)
    case .hold:
      ReminderNotchSketch(look: frame.beat >= 3 ? .card : .idle, reminder: due)
        .background(alignment: .top) {
          UnevenRoundedRectangle(
            bottomLeadingRadius: 10, bottomTrailingRadius: 10, style: .continuous
          )
          .strokeBorder(
            Color.white.opacity(0.85), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5])
          )
          .frame(
            width: ReminderNotchSketch.cardSize.width, height: ReminderNotchSketch.cardSize.height
          )
          .opacity(frame.beat == 2 ? 1 : 0)
        }
    }
  }

  /// 「稍后」的时间轴：现在的点从左往右走到推到的那一刻（铃铛），刻度每 5 分钟一格
  private func timeline(_ size: CGSize) -> some View {
    let left: CGFloat = 26
    let right = size.width - 26
    let y = size.height - 22
    let span = 35.0
    let x = { (minutes: Double) in left + (right - left) * minutes / span }
    let bell = x(Double(snooze))
    return ZStack(alignment: .topLeading) {
      Capsule().fill(Color.white.opacity(0.75))
        .frame(width: right - left, height: 2)
        .position(x: (left + right) / 2, y: y)
      ForEach(Array(stride(from: 0, through: 35, by: 5)), id: \.self) { minute in
        Capsule().fill(Color.white.opacity(0.75))
          .frame(width: 1, height: minute == 0 ? 7 : 4)
          .position(x: x(Double(minute)), y: y)
      }
      Image(systemName: "bell.fill")
        .font(.system(size: 10, weight: .semibold))
        .foregroundStyle(Style.brand)
        .background(Circle().fill(.white).frame(width: 15, height: 15))
        .scaleEffect(frame.beat == 3 ? 1.25 : 1)
        .position(x: bell, y: y - 11)
      Text(verbatim: "\(snooze)")
        .font(.system(size: 8, weight: .bold).monospacedDigit())
        .foregroundStyle(.white)
        .position(x: bell, y: y + 9)
      Circle().fill(Style.brand)
        .overlay(Circle().strokeBorder(.white, lineWidth: 1.5))
        .frame(width: 9, height: 9)
        .position(x: left + (bell - left) * frame.elapsed, y: y)
        .animation(
          frame.elapsed > 0 ? Style.Curve.keyHold(seconds: Self.snoozeRun) : nil,
          value: frame.elapsed)
    }
    .frame(width: size.width, height: size.height)
  }

  /// 演示里时间轴走完要多久（不是真的那几分钟）
  private static let snoozeRun = 1.8

  // MARK: 演

  private func cycle(_ scene: RemindersDemoScene) async {
    let pause = RemindersDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = RemindersDemoFrame(beat: 0)
    }
    guard await pause(500) else { return }
    switch scene {
    case .list:
      frame.beat = 1
      guard await pause(550) else { return }
      frame.beat = 2
      guard await pause(2400) else { return }
    case .snooze:
      // 卡挂着 → 点「稍后」→ 收回去、时间轴走到那一刻 → 再弹出来
      guard await pause(400) else { return }
      frame.beat = 1
      guard await pause(500) else { return }
      frame.beat = 2
      guard await pause(250) else { return }
      frame.elapsed = 1
      guard await pause(Int(Self.snoozeRun * 1000) + 100) else { return }
      frame.beat = 3
      guard await pause(1800) else { return }
    case .focus, .calls:
      frame.beat = 1
      guard await pause(800) else { return }
      frame.beat = 2
      guard await pause(outcome == .hold ? 1500 : 2400) else { return }
      if outcome == .hold {
        frame.beat = 3
        guard await pause(2000) else { return }
      }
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
    }
    _ = await pause(400)
  }
}

/// 刘海上的提醒：收着时一颗刘海（ear：右边耳朵上挂着它的图标），到点长成一张卡（左边图标、两行字、右边「稍后」「知道了」两颗）。
/// 贴着屏幕上沿，宽高、圆角跟着岛长开的弹簧变（同真的刘海岛）。图里不写字
struct ReminderNotchSketch: View {
  enum Look: Equatable { case idle, ear, card }
  enum Line { case title, detail }

  var look: Look
  var reminder: Reminder
  /// 「稍后」那颗按下去（亮）
  var pressedLater = false
  /// 不出声（刘海岛没添加、专注模式时的轻提醒）：卡上一个静音的喇叭
  var muted = false
  /// 标题 / 说明哪一条描强调色（ⓘ「标题和说明出现在哪」）
  var highlight: Line? = nil
  /// 整个缩放（缩略图里画小）
  var scale: CGFloat = 1

  static let cardSize = CGSize(width: 156, height: 38)

  var body: some View {
    let card = look == .card
    let size =
      card
      ? Self.cardSize : CGSize(width: look == .ear ? 74 : 42, height: look == .ear ? 12 : 9)
    let shape = UnevenRoundedRectangle(
      bottomLeadingRadius: (card ? 11 : 5) * scale, bottomTrailingRadius: (card ? 11 : 5) * scale,
      style: .continuous)
    ZStack {
      shape.fill(.black)
      if card {
        content.transition(.opacity)
      } else if look == .ear {
        DemoEmoji(
          id: reminder.symbol, size: 10 * scale, plain: true,
          plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders
        )
        .frame(maxWidth: .infinity, alignment: .trailing)
        .padding(.trailing, 4 * scale)
        .transition(.opacity)
      }
    }
    .frame(width: size.width * scale, height: size.height * scale)
    .animation(Style.Curve.islandGrow, value: look)
  }

  private var content: some View {
    HStack(spacing: 6 * scale) {
      DemoEmoji(
        id: reminder.symbol, size: 20 * scale, plain: true,
        plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders)
      VStack(alignment: .leading, spacing: 4 * scale) {
        line(.title, width: 44, height: 3.5, opacity: 0.92)
        if reminder.detail != nil || highlight == .detail {
          line(.detail, width: 32, height: 2.5, opacity: 0.45)
        }
      }
      Spacer(minLength: 0)
      if muted {
        Image(systemName: "speaker.slash.fill")
          .font(.system(size: 7 * scale, weight: .semibold))
          .foregroundStyle(.white.opacity(0.7))
      }
      HStack(spacing: 3 * scale) {
        Capsule().fill(pressedLater ? Style.brand : .white.opacity(0.22))
          .frame(width: 20 * scale, height: 10 * scale)
          .scaleEffect(pressedLater ? 0.92 : 1)
        Capsule().fill(.white.opacity(0.85)).frame(width: 22 * scale, height: 10 * scale)
      }
    }
    .padding(.horizontal, 9 * scale)
    .padding(.top, 4 * scale)
  }

  private func line(_ which: Line, width: CGFloat, height: CGFloat, opacity: Double) -> some View {
    Capsule()
      .fill(highlight == which ? Style.brand : .white.opacity(opacity))
      .frame(width: width * scale, height: height * scale)
      .overlay {
        if highlight == which {
          Capsule().strokeBorder(.white.opacity(0.9), lineWidth: 1).padding(-2)
        }
      }
  }
}
