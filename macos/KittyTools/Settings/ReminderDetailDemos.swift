// 设置 › 提醒 › 某一条（ReminderDetail）里的演示（2026-12-17「设置的演示」第 8 批）：详情页不钉大舞台，
// 「提醒方式」是整行大卡（刘海岛 / 边框 / 全屏 / 状态屏四张缩略图），别的开关和过程放进行尾 ⓘ 的弹出框：多久自己收起、进入哪个状态、
// 专注模式时也照常提醒、没理会时再催（时间轴）、重复（一个月的日历上标出会响的日子）、标题和说明出现在哪。
// 声音、提示音是行上的喇叭 + 试听（真的放，在 ReminderDetail 里）。
// 刘海上那张卡（ReminderNotchSketch）、专注模式时怎么出（ReminderDemoOutcome，右边演示窗格 RemindersPane 也用）在本文件末尾；
// 缩小的告示、ⓘ 里的小桌面是 StatusScreenDemo.swift 的。一切是摆出来的。

import SwiftUI

/// 全屏提醒那块底板：表情、标题、说明，一排「稍后」三颗 +「知道了」；countdown 不是 nil 时底下一条倒数（还剩多少）
struct ReminderFullCard: View {
  let reminder: Reminder
  var countdown: Double? = nil

  var body: some View {
    VStack(spacing: 5) {
      DemoEmoji(
        id: reminder.symbol, size: 16, plain: true, plainSymbol: SettingsPage.reminders.symbol,
        plainColor: Style.Family.reminders)
      Capsule().fill(.white.opacity(0.92)).frame(width: 40, height: 3.5)
      Capsule().fill(.white.opacity(0.45)).frame(width: 28, height: 2.5)
      HStack(spacing: 3) {
        ForEach(0..<3, id: \.self) { _ in
          Capsule().fill(.white.opacity(0.2)).frame(width: 13, height: 7)
        }
        Capsule().fill(.white.opacity(0.85)).frame(width: 18, height: 7)
      }
      .padding(.top, 1)
      if let countdown {
        GeometryReader { bar in
          Capsule().fill(.white.opacity(0.15))
            .overlay(alignment: .leading) {
              Capsule().fill(Style.brand).frame(width: bar.size.width * max(0, countdown))
            }
        }
        .frame(width: 70, height: 2)
      }
    }
    .padding(.horizontal, 9)
    .padding(.vertical, 6)
    .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(Color(white: 0.15)))
  }
}

/// 提醒到点的四种样子（在一块 190 宽的小桌面上按真的比例摆）：刘海上一张卡 / 四边一圈强调色的光 + 那张卡 / 整屏压暗、正中一块底板 /
/// 进入状态屏（缩小的告示）。缩略图把它整个缩小，ⓘ 里原样用
struct ReminderAlertSketch: View {
  let alert: Reminder.Alert
  let reminder: Reminder
  /// 进入状态屏时进的那个（没有就画自带的「马上回来」）
  var status: StatusPreset? = nil
  var countdown: Double? = nil

  var body: some View {
    ZStack(alignment: .top) {
      switch alert {
      case .light:
        ReminderNotchSketch(look: .card, reminder: reminder)
      case .glow:
        Rectangle()
          .strokeBorder(Style.brand, lineWidth: 7)
          .blur(radius: 5)
          .opacity(0.9)
        ReminderNotchSketch(look: .card, reminder: reminder)
      case .full:
        Color.black.opacity(0.55)
        ReminderFullCard(reminder: reminder, countdown: countdown)
          .frame(maxHeight: .infinity)
      case .status:
        let preset =
          status ?? StatusPreset.builtIn.first { $0.id == "back" } ?? StatusPreset.builtIn[0]
        StatusNoticeSketch(
          look: preset.style, symbol: preset.symbol, hasDetail: preset.detail != nil,
          showsTime: preset.showsClock)
      }
    }
    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
  }
}

/// 「提醒方式」的大卡：小桌面 + 那种提醒，整个按卡的宽缩小（坐标按 190 宽摆）
struct ReminderAlertThumbnail: View {
  let alert: Reminder.Alert
  let reminder: Reminder

  var body: some View {
    GeometryReader { proxy in
      let scale = proxy.size.width / 190
      DemoDesk(window: 1, menuBar: 7) { _ in ReminderAlertSketch(alert: alert, reminder: reminder) }
        .frame(width: 190, height: proxy.size.height / scale)
        .scaleEffect(scale, anchor: .topLeading)
    }
  }
}

/// 「多久自己收起」：全屏提醒底下的倒数走完自己收（点了才收：指针去点「知道了」）
struct ReminderFullCloseDemo: View {
  let seconds: Int
  let reminder: Reminder
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 2, staged: staged) { step in
      StatusPopoverStage(
        caption: seconds == 0
          ? .demoCaption(String(localized: "点「知道了」"), result: String(localized: "全屏提醒才收起"))
          : .demoCaption(
            String(localized: "过了 \(Reminder.durationTitle(seconds))"),
            result: String(localized: "全屏提醒自己收起"))
      ) { size in
        ZStack {
          if step < 2 {
            ReminderAlertSketch(
              alert: .full, reminder: reminder,
              countdown: seconds == 0 ? nil : (step == 0 ? 1 : 0)
            )
            .transition(.opacity)
          }
          if seconds == 0 {
            DemoPointer()
              .position(
                x: step >= 1 ? size.width / 2 + 28 : size.width * 0.85,
                y: step >= 1 ? size.height / 2 + 14 : size.height * 0.85)
          }
        }
        .frame(width: size.width, height: size.height)
      }
    }
  }
}

/// 「进入哪个状态」：到点直接进入那个状态（缩小的告示盖住屏幕）
struct ReminderStatusDemo: View {
  let preset: StatusPreset?
  let reminder: Reminder
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: 1, staged: staged) { step in
      StatusPopoverStage(
        caption: .demoCaption(
          String(localized: "到点"),
          result: preset.map { String(localized: "进入「\($0.displayTitle)」") }
            ?? Reminder.Alert.status.title)
      ) { size in
        ZStack(alignment: .top) {
          if step >= 1 {
            ReminderAlertSketch(alert: .status, reminder: reminder, status: preset)
              .transition(.opacity)
          } else {
            ReminderNotchSketch(look: .idle, reminder: reminder)
          }
        }
        .frame(width: size.width, height: size.height, alignment: .top)
      }
    }
  }
}

/// 「专注模式时也照常提醒」：专注模式开着（菜单栏一个月亮）时到点——开着这一条照常弹出来，关着照页面上「专注模式」那一档
struct ReminderDuringFocusDemo: View {
  let on: Bool
  /// 关着时照哪一档（页面上「专注模式开着时」那一行）
  let outcome: ReminderDemoOutcome
  let reminder: Reminder
  var staged: Int? = nil

  var body: some View {
    let shown: ReminderDemoOutcome = on ? .pop : outcome
    DemoStepper(last: 1, staged: staged) { step in
      StatusPopoverStage(
        caption: .demoCaption(
          String(localized: "专注模式时到点"),
          result: on ? String(localized: "这一条照常弹出来") : outcome.result)
      ) { size in
        ZStack(alignment: .top) {
          switch shown {
          case .pop, .popSilent:
            ReminderNotchSketch(
              look: step >= 1 ? .card : .idle, reminder: reminder, muted: shown == .popSilent)
          case .ear:
            ReminderNotchSketch(look: step >= 1 ? .ear : .idle, reminder: reminder)
          case .hold:
            ReminderNotchSketch(look: .idle, reminder: reminder)
              .background(alignment: .top) {
                UnevenRoundedRectangle(
                  bottomLeadingRadius: 10, bottomTrailingRadius: 10, style: .continuous
                )
                .strokeBorder(
                  Color.white.opacity(0.85), style: StrokeStyle(lineWidth: 1, dash: [3, 2.5])
                )
                .frame(
                  width: ReminderNotchSketch.cardSize.width,
                  height: ReminderNotchSketch.cardSize.height
                )
                .opacity(step >= 1 ? 1 : 0)
              }
          }
        }
        .frame(width: size.width, height: size.height, alignment: .top)
        .overlay(alignment: .topTrailing) {
          Image(systemName: "moon.fill").font(.system(size: 5, weight: .bold))
            .foregroundStyle(Color(nsColor: .systemIndigo))
            .frame(height: 6)
            .padding(.trailing, 10)
        }
      }
    }
  }
}

/// 「没理会时再催」：时间轴上第一次到点、隔 N 分钟再响一次，第 3 次换成全屏；不催的只有第一次
struct ReminderNagDemo: View {
  let minutes: Int
  var staged: Int? = nil

  var body: some View {
    DemoStepper(last: minutes == 0 ? 1 : 3, staged: staged) { step in
      StagePlainCanvas(
        caption: .demoCaption(
          String(localized: "没点「知道了」"),
          result: minutes == 0
            ? String(localized: "不再催") : String(localized: "每 \(minutes) 分钟再响")
        )
      ) {
        GeometryReader { proxy in
          let width = proxy.size.width
          let y = proxy.size.height * 0.62
          let xs = [width * 0.16, width * 0.5, width * 0.84]
          ZStack {
            Capsule().fill(Color.secondary.opacity(0.35))
              .frame(width: xs[2] - xs[0] + 20, height: 1.5)
              .position(x: width / 2, y: y)
            ForEach(0..<3, id: \.self) { index in
              let active = step >= index + 1 && (minutes > 0 || index == 0)
              VStack(spacing: 5) {
                marker(index)
                  .opacity(active ? 1 : (minutes == 0 && index > 0 ? 0.12 : 0.3))
                  .scaleEffect(active ? 1 : 0.88)
                Circle().fill(active ? Style.brand : Color.secondary.opacity(0.4))
                  .frame(width: 6, height: 6)
                Text(verbatim: index == 0 ? "0" : "+\(minutes * index)")
                  .font(.system(size: 9, weight: .semibold).monospacedDigit())
                  .foregroundStyle(.secondary)
                  .opacity(minutes == 0 && index > 0 ? 0 : 1)
              }
              .position(x: xs[index], y: y - 8)
            }
          }
        }
      }
    }
  }

  /// 前两次是刘海上的卡，第 3 次是全屏（一块整个压暗的屏）
  @ViewBuilder private func marker(_ index: Int) -> some View {
    if index < 2 {
      UnevenRoundedRectangle(bottomLeadingRadius: 6, bottomTrailingRadius: 6, style: .continuous)
        .fill(.black)
        .frame(width: 44, height: 14)
        .overlay(alignment: .leading) {
          Circle().fill(Style.Family.reminders).frame(width: 7, height: 7).padding(.leading, 5)
        }
    } else {
      RoundedRectangle(cornerRadius: 3, style: .continuous)
        .fill(Color.black.opacity(0.75))
        .frame(width: 44, height: 28)
        .overlay {
          RoundedRectangle(cornerRadius: 2, style: .continuous).fill(Color(white: 0.3))
            .frame(width: 20, height: 12)
        }
    }
  }
}

/// 「重复」：一个月的日历（周一在前，周末两列底色深一点），会响的日子填强调色（每隔一阵的那几天里多三个小点：一天响好几次），
/// 今天描一圈。一次性的画它那一天所在的月份。图里不写字
struct ReminderCalendarDemo: View {
  let schedule: Reminder.Schedule
  let now: Date

  var body: some View {
    let days = Self.month(schedule, now: now)
    StagePlainCanvas(
      caption: .demoCaption(schedule.repeats.title, result: String(localized: "标着的日子会响"))
    ) {
      let columns = Array(repeating: GridItem(.fixed(16), spacing: 3), count: 7)
      LazyVGrid(columns: columns, spacing: 2.5) {
        ForEach(days.indices, id: \.self) { index in cell(days[index], column: index % 7) }
      }
      .fixedSize()
    }
  }

  @ViewBuilder private func cell(_ day: Day?, column: Int) -> some View {
    let shape = RoundedRectangle(cornerRadius: 2.5, style: .continuous)
    if let day {
      shape
        .fill(
          day.rings > 0
            ? Style.brand : Color.primary.opacity(column >= 5 ? 0.13 : 0.07)
        )
        .overlay {
          if day.rings > 1 {
            HStack(spacing: 1.5) {
              ForEach(0..<3, id: \.self) { _ in
                Circle().fill(Style.onBrand).frame(width: 2, height: 2)
              }
            }
          }
        }
        .overlay {
          if day.isToday { shape.strokeBorder(Color.primary.opacity(0.7), lineWidth: 1) }
        }
        .frame(width: 16, height: 9)
    } else {
      Color.clear.frame(width: 16, height: 9)
    }
  }

  struct Day: Equatable {
    /// 0 不响、1 响一次、2 一天响好几次（每隔一阵）
    let rings: Int
    let isToday: Bool
  }

  /// 那个月按周一在前排好（月初前面空几格是 nil；纯函数）
  static func month(_ schedule: Reminder.Schedule, now: Date, calendar: Calendar = .current)
    -> [Day?]
  {
    let anchor = schedule.kind == .once && schedule.date > .distantPast ? schedule.date : now
    guard let interval = calendar.dateInterval(of: .month, for: anchor),
      let count = calendar.range(of: .day, in: .month, for: anchor)?.count
    else { return [] }
    let lead = (calendar.component(.weekday, from: interval.start) + 5) % 7
    var result: [Day?] = Array(repeating: nil, count: lead)
    for offset in 0..<count {
      guard let date = calendar.date(byAdding: .day, value: offset, to: interval.start) else {
        continue
      }
      let weekday = calendar.component(.weekday, from: date)
      let rings: Int =
        switch schedule.kind {
        case .once: calendar.isDate(date, inSameDayAs: schedule.date) ? 1 : 0
        case .weekly: schedule.days.contains(weekday) ? 1 : 0
        case .monthly: offset + 1 == min(schedule.day, count) ? 1 : 0
        case .interval: schedule.days.contains(weekday) ? 2 : 0
        }
      result.append(Day(rings: rings, isToday: calendar.isDate(date, inSameDayAs: now)))
    }
    return result
  }
}

/// 「标题」「说明」：出现在刘海上那张卡的哪一行（描强调色；全屏、状态屏上也是这两行）
struct ReminderTextDemo: View {
  let line: ReminderNotchSketch.Line
  let reminder: Reminder

  var body: some View {
    StatusPopoverStage(
      caption: .demoCaption(
        line == .title ? String(localized: "标题") : String(localized: "说明"),
        result: line == .title
          ? String(localized: "刘海上那张卡的第一行") : String(localized: "标题下面一行小字"))
    ) { size in
      ReminderNotchSketch(look: .card, reminder: reminder, highlight: line)
        .frame(width: size.width, height: size.height, alignment: .top)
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

/// 刘海上的提醒：收着时一颗刘海（ear：右边耳朵上挂着它的图标），到点长成一张卡（左边图标、两行字、右边「稍后」「知道了」两颗）。
/// 贴着屏幕上沿，宽高、圆角跟着岛长开的弹簧变（同真的刘海岛）。图里不写字
struct ReminderNotchSketch: View {
  enum Look: Equatable { case idle, ear, card }
  enum Line { case title, detail }

  var look: Look
  var reminder: Reminder
  /// 不出声（刘海岛没添加、专注模式时的轻提醒）：卡上一个静音的喇叭
  var muted = false
  /// 标题 / 说明哪一条描强调色（ⓘ「标题和说明出现在哪」）
  var highlight: Line? = nil

  static let cardSize = CGSize(width: 156, height: 38)

  var body: some View {
    let card = look == .card
    let size =
      card
      ? Self.cardSize : CGSize(width: look == .ear ? 74 : 42, height: look == .ear ? 12 : 9)
    let shape = UnevenRoundedRectangle(
      bottomLeadingRadius: card ? 11 : 5, bottomTrailingRadius: card ? 11 : 5,
      style: .continuous)
    ZStack {
      shape.fill(.black)
      if card {
        content.transition(.opacity)
      } else if look == .ear {
        DemoEmoji(
          id: reminder.symbol, size: 10, plain: true,
          plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders
        )
        .frame(maxWidth: .infinity, alignment: .trailing)
        .padding(.trailing, 4)
        .transition(.opacity)
      }
    }
    .frame(width: size.width, height: size.height)
    .animation(Style.Curve.islandGrow, value: look)
  }

  private var content: some View {
    HStack(spacing: 6) {
      DemoEmoji(
        id: reminder.symbol, size: 20, plain: true,
        plainSymbol: SettingsPage.reminders.symbol, plainColor: Style.Family.reminders)
      VStack(alignment: .leading, spacing: 4) {
        line(.title, width: 44, height: 3.5, opacity: 0.92)
        if reminder.detail != nil || highlight == .detail {
          line(.detail, width: 32, height: 2.5, opacity: 0.45)
        }
      }
      Spacer(minLength: 0)
      if muted {
        Image(systemName: "speaker.slash.fill")
          .font(.system(size: 7, weight: .semibold))
          .foregroundStyle(.white.opacity(0.7))
      }
      HStack(spacing: 3) {
        Capsule().fill(.white.opacity(0.22)).frame(width: 20, height: 10)
        Capsule().fill(.white.opacity(0.85)).frame(width: 22, height: 10)
      }
    }
    .padding(.horizontal, 9)
    .padding(.top, 4)
  }

  private func line(_ which: Line, width: CGFloat, height: CGFloat, opacity: Double) -> some View {
    Capsule()
      .fill(highlight == which ? Style.brand : .white.opacity(opacity))
      .frame(width: width, height: height)
      .overlay {
        if highlight == which {
          Capsule().strokeBorder(.white.opacity(0.9), lineWidth: 1).padding(-2)
        }
      }
  }
}
