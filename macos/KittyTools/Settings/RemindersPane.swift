// 设置 › 提醒在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页，骨架在 SettingsDemoPane.swift，共用小件在 PaneParts.swift）。
// 一小块写实的桌面，刘海上挂着一条真的提醒——摆出来的岛（Island(showing:)，不建窗口、不读本机状态、不响），同 ReminderCenter.pin：
// 闹钟圆底、标题「休息眼睛」和一句说明、「稍后 N 分钟」「知道了」两个按钮一开始就露着。停在哪一行：
// - 提醒（过程）：菜单栏的钟走到整点，提醒从刘海弹出来
// - 「稍后」推多久（过程）：点「稍后 N 分钟」→ 卡收回去，下面写几点再提醒 → 到点又弹出来
// - 专注模式开着时：菜单栏有月亮，到点的提醒照这一档——照常弹 / 只在刘海两边挂一个闹钟（压着几条）/ 先不响，专注结束再响
//   （刘海岛插件没添加时「只挂刘海」照弹、不出声）
// - 开会、通话时也算专注模式：另一扇通话窗口开着、菜单栏有橙色的麦克风点；开着时照上面那一档，关着照常弹
// 一切是摆出来的：不读真的专注模式和麦克风、不响、不写偏好。

import SwiftUI

struct RemindersPane: View {
  let item: SettingsItem?
  /// 过程类演到第几步（SettingsPaneCard 给；不是过程的行一直是 0）
  let step: Int
  @AppStorage(Prefs.remindersSnoozeMinutes) private var snooze = 5
  @AppStorage(Prefs.remindersDuringFocus) private var during = ReminderFocusStyle.light.rawValue
  @AppStorage(Prefs.remindersDuringCalls) private var duringCalls = true
  @AppStorage(Feature.island.prefsKey) private var islandOn = Feature.island.defaultOn
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case card, snooze, focus, call }

  private static let size = SettingsPaneCard.picture

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .remindersList?:
      PanePoint(
        spot: Spot.card, tag: "到点的提醒", note: "到点从刘海弹出来，挂着直到你点「知道了」或「稍后」。",
        beats: [1000, 2400])
    case .remindersSnooze?:
      PanePoint(
        spot: Spot.snooze, tag: "稍后", note: "点「稍后」，过这么久再提醒一次。",
        beats: [900, 300, 1400, 2000])
    case .remindersFocus?:
      PanePoint(spot: Spot.focus, tag: "专注模式时", note: "开着任何专注模式时，到点的提醒照这一档出；要紧的提醒在详情里另设。")
    case .remindersCalls?:
      PanePoint(spot: Spot.call, tag: "正在通话", note: "别的 App 正在用麦克风时，也照专注模式那一档出。")
    default:
      PanePoint(title: "提醒现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  var body: some View {
    ZStack(alignment: .topLeading) {
      PaneDesk {
        if focusOn {
          Image(systemName: "moon.fill").foregroundStyle(Color(nsColor: .systemIndigo))
            .paneSpot(Spot.focus)
            .transition(.scale.combined(with: .opacity))
        }
        if item == .remindersCalls {
          Circle().fill(Color(nsColor: .systemOrange)).frame(width: 4.5, height: 4.5)
        }
      }
      if item == .remindersCalls { callWindow.offset(x: 22, y: 64) }
      notch
      if item == .remindersSnooze, step == 2 { snoozeChip }
      if let note = outcomeNote { outcomeChip(note) }
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: ["\(snooze)", during, "\(duringCalls)", "\(islandOn)"]
    )
    .accessibilityHidden(true)
  }

  /// 专注模式开着（专注模式那一行；通话那一行开着「也算」时）
  private var focusOn: Bool { item == .remindersFocus }

  /// 到点的提醒这一刻怎么出
  private var outcome: ReminderDemoOutcome {
    let style = ReminderFocusStyle(rawValue: during) ?? .light
    switch item {
    case .remindersFocus?: return ReminderDemoOutcome(style, islandAdded: islandOn)
    case .remindersCalls?:
      return duringCalls ? ReminderDemoOutcome(style, islandAdded: islandOn) : .pop
    default: return .pop
    }
  }

  /// 卡片露着没有：提醒那一行到点了才弹；「稍后」那一行点了以后收回去、到点再出
  private var cardShown: Bool {
    switch item {
    case .remindersList?: step >= 1
    case .remindersSnooze?: step != 2
    default: outcome == .pop || outcome == .popSilent
    }
  }

  /// 10:00 往后 minutes 分钟（照界面语言的写法）
  private static func time(minutes: Int) -> String {
    let base = Calendar.current.date(bySettingHour: 10, minute: 0, second: 0, of: .now) ?? .now
    return base.addingTimeInterval(Double(minutes) * 60).formatted(date: .omitted, time: .shortened)
  }

  // MARK: 刘海

  /// 刘海上：挂着的那张卡（照 ReminderCenter.pin），或者只在两边挂一个闹钟（专注模式里压着），或者什么都没有
  private var notch: some View {
    let pressed = item == .remindersSnooze && step == 1
    var content = Island.Content(
      title: "休息眼睛", detail: "看看 6 米外的地方，20 秒", tone: .info, symbol: "alarm.fill",
      leading: .tone)
    content.isPinned = true
    let actions = [Island.Action("知道了") {}, Island.Action("稍后 \(snooze) 分钟") {}]
    let held = Island.Activity(
      id: "pane-held", kind: .heldReminder, title: content.title, detail: content.detail,
      symbol: "alarm.fill", trailing: .text("1"), tintsReading: true)
    return RemindersNotch(
      content: cardShown ? content : nil, actions: actions,
      activities: outcome == .ear ? [held] : [], selection: pressed ? 1 : nil
    )
    .frame(width: Self.size.width)
    .overlay(alignment: .top) {
      Group {
        if cardShown {
          Color.clear.frame(width: 150, height: 30)
        } else if outcome == .ear {
          Color.clear.frame(width: 136, height: 14)
        } else {
          PaneGhost(radius: 10).frame(width: 140, height: 26).padding(.top, 2)
        }
      }
      .paneSpot(spot, also: [Spot.card])
    }
  }

  /// 刘海上那块被指时算哪一块
  private var spot: Spot {
    switch item {
    case .remindersSnooze?: .snooze
    case .remindersFocus?: .focus
    case .remindersCalls?: .call
    default: .card
    }
  }

  /// 推到几点：卡收回去以后，刘海下面一张小签
  private var snoozeChip: some View {
    HStack(spacing: 3) {
      Image(systemName: "alarm").font(.system(size: 8, weight: .semibold))
      Text("\(Self.time(minutes: snooze)) 再提醒").font(.system(size: 8, weight: .medium))
        .monospacedDigit()
    }
    .padding(.horizontal, 7)
    .frame(height: 17)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .paneSpot(Spot.snooze)
    .frame(width: Self.size.width)
    .offset(y: 46)
    .transition(.opacity)
  }

  /// 不弹卡片时下面一句（不出声、等专注结束）
  private var outcomeNote: LocalizedStringResource? {
    guard item == .remindersFocus || item == .remindersCalls else { return nil }
    switch outcome {
    case .popSilent: return "不出声"
    case .hold: return "专注结束后再响"
    case .ear: return "挂在刘海两边，不弹出"
    case .pop: return nil
    }
  }

  private func outcomeChip(_ note: LocalizedStringResource) -> some View {
    HStack(spacing: 3) {
      Image(systemName: outcome == .popSilent ? "speaker.slash.fill" : "moon.fill")
        .font(.system(size: 7.5, weight: .semibold))
        .foregroundStyle(Color(nsColor: .systemIndigo))
      Text(plain: note).font(.system(size: 8, weight: .medium)).lineLimit(1)
    }
    .padding(.horizontal, 7)
    .frame(height: 17)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .frame(width: Self.size.width)
    .offset(y: outcome == .popSilent ? 60 : 44)
    .transition(.opacity)
  }

  /// 通话窗口：两个人的画面、底下一排红色挂断
  private var callWindow: some View {
    PaneWindow(title: Text(verbatim: "FaceTime"), size: CGSize(width: 140, height: 96)) {
      ZStack(alignment: .bottom) {
        LinearGradient(
          colors: [
            Color(red: 0.3, green: 0.36, blue: 0.42), Color(red: 0.16, green: 0.2, blue: 0.24),
          ],
          startPoint: .top, endPoint: .bottom)
        Image(systemName: "person.fill").font(.system(size: 34))
          .foregroundStyle(.white.opacity(0.55))
          .frame(maxHeight: .infinity)
        HStack(spacing: 6) {
          Image(systemName: "mic.fill")
          Image(systemName: "video.fill")
          Image(systemName: "phone.down.fill").foregroundStyle(.white)
            .frame(width: 16, height: 11)
            .background(Color(nsColor: .systemRed), in: Capsule())
        }
        .font(.system(size: 7))
        .foregroundStyle(.white.opacity(0.85))
        .padding(.bottom, 6)
      }
    }
    .paneSpot(Spot.call)
  }
}

/// 刘海上的岛：摆出来的（不建窗口、不读本机状态、不响），同 PaneNotice，多了按钮和两边的活动；缩小了画，只露刘海那一截。
/// 关于页的窗格（AboutPane）也用它摆更新的提示
struct RemindersNotch: View {
  let content: Island.Content?
  let actions: [Island.Action]
  let activities: [Island.Activity]
  /// 键盘选中了第几个按钮（演「稍后」按下去那一下）
  var selection: Int? = nil

  private static let scale: CGFloat = 0.55
  private static let geometry = Island.Geometry.notch(width: Island.drawnNotchWidth, height: 24)

  var body: some View {
    let size = Self.geometry.windowSize
    let island = Island(
      showing: content, geometry: Self.geometry, actions: content == nil ? [] : actions,
      buttonSelection: selection, activities: activities, drawnNotch: true, idleNotch: true)
    IslandView(island: island)
      // 换了样子：画面从头来（新的一座岛）
      .id(
        "\(content?.title ?? "-")|\(activities.count)|\(selection ?? -1)|\(actions.last?.title ?? "")"
      )
      .frame(width: size.width, height: size.height)
      .scaleEffect(Self.scale, anchor: .top)
      .frame(width: size.width * Self.scale, height: 62, alignment: .top)
      .transition(.opacity)
  }
}
