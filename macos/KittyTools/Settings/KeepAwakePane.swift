// 设置 › 保持唤醒在右边演示窗格里的画面（2026-12-18 右侧窗格推到全部页；骨架在 SettingsDemoPane.swift，岛的挂法同
// IslandPane）。一小块桌面：一扇窗口在下载（电脑在干活），刘海两边挂着保持唤醒（真的岛：左耳一只杯子，右耳倒数）。停在哪一行描哪一块，有几行另摆一样东西：
// - 现在：刘海上展开的那张卡（保持唤醒 · 屏幕也不熄 · 停止）
// - 屏幕也不熄：关着时屏幕熄掉、窗口里的下载照走
// - 按时段自动：一张一天的时间条（设的时段亮着、跨过半夜分两截，「现在」一根竖线，下面周一到周日），定时关着时是灰的
// - 这些 App 开着时：程序坞里名单上的 App（摆的例子：终端、QuickTime Player）开着、底下一个点
// - 锁屏后停 / 电量低时停：停在行上循环演锁上屏幕、电量一格格往下掉，到了就停（刘海上的收起、熄屏睡着，或者岛上说为什么）；
//   关着照旧醒着
// 一切是摆出来的：不开保持唤醒、不读系统的睡眠设置和电池、不读真的 App 名单，不写偏好。

import SwiftUI
import UniformTypeIdentifiers

struct KeepAwakePane: View {
  let item: SettingsItem?
  let step: Int
  @AppStorage(Prefs.keepAwakeDisplay) private var display = true
  @AppStorage(Prefs.keepAwakeSchedule) private var scheduleText = ""
  @AppStorage(Prefs.keepAwakeStopOnLock) private var stopOnLock = true
  @AppStorage(Prefs.keepAwakeStopOnLowBattery) private var stopOnBattery = true
  @AppStorage(Prefs.keepAwakeBatteryThreshold) private var threshold = 20
  @Environment(\.accessibilityReduceMotion) private var reduceMotion

  /// 画面里能被指的几块
  enum Spot: Hashable { case island, screen, schedule, apps, battery }

  // MARK: 每一行怎么讲

  static func point(_ item: SettingsItem?) -> PanePoint {
    switch item {
    case .keepAwakeNow?:
      PanePoint(
        spot: Spot.island, tag: "保持唤醒中", note: "选多久再按「开始」；菜单栏、主界面、启动器里输入「awake 2小时」也能开。")
    case .keepAwakeDisplay?:
      PanePoint(spot: Spot.screen, tag: "屏幕", note: "开着屏幕一直亮；关掉只防电脑睡着，屏幕照常熄，下载、跑任务照常。")
    case .keepAwakeSchedule?:
      PanePoint(
        spot: Spot.schedule, tag: "时段", note: "在设的时段里自动保持唤醒，出了时段自动停；结束早于开始就是跨过半夜。")
    case .keepAwakeApps?:
      PanePoint(spot: Spot.apps, tag: "名单里的 App", note: "名单里的任何一个开着就保持唤醒，都退出了电脑照常睡。")
    case .keepAwakeStopOnLock?:
      PanePoint(
        spot: Spot.screen, tag: "锁屏以后", note: "锁上屏幕就停，电脑照常睡；定时和 App 开着时的那两样解锁后接着来。",
        beats: [1000, 1000, 2400])
    case .keepAwakeLowBattery?:
      PanePoint(
        spot: Spot.battery, tag: "电量", note: "没接电源、电量掉到这一档时停，开着低电量模式也停；接上电源后接着来。",
        beats: [900, 800, 2400])
    default:
      PanePoint(title: "保持唤醒现在的样子", note: "停在左边任意一行上，这里就指给你看它管的是哪一块。")
    }
  }

  // MARK: 画面

  private static let size = SettingsPaneCard.picture

  private var schedule: KeepAwakePlan.Schedule { .decode(scheduleText) }

  /// 此刻在不在保持唤醒（刘海上挂着）
  private var awake: Bool {
    switch item {
    case .keepAwakeSchedule?: schedule.isOn
    case .keepAwakeStopOnLock?: !(stopOnLock && step >= 2)
    case .keepAwakeLowBattery?: !(stopOnBattery && step >= 2)
    default: true
    }
  }

  /// 屏幕：亮着、熄了（电脑醒着）、睡着了
  private var screen: (dark: Bool, asleep: Bool) {
    switch item {
    case .keepAwakeDisplay?: (!display, false)
    // 电量低停下的那一下屏幕还亮着：岛上说为什么
    case .keepAwakeStopOnLock?: (false, !awake)
    default: (false, false)
    }
  }

  var body: some View {
    let screen = screen
    ZStack(alignment: .topLeading) {
      PaneDesk()
      download.offset(x: 22, y: 46).paneDim(in: [Spot.screen])
      if item == .keepAwakeApps { dock }
      if item == .keepAwakeSchedule { scheduleCard.offset(x: 22, y: 112) }
      if item == .keepAwakeLowBattery { battery.offset(x: Self.size.width - 66, y: 16) }
      if item == .keepAwakeStopOnLock, step >= 1, !screen.asleep {
        lockScreen.transition(.opacity)
      }
      island
      // 熄屏、睡着：整块屏暗下去（岛也在屏上）
      Color.black.opacity(screen.asleep ? 0.86 : (screen.dark ? 0.6 : 0))
        .allowsHitTesting(false)
      if screen.asleep {
        Image(systemName: "moon.zzz.fill").font(.system(size: 20))
          .foregroundStyle(.white.opacity(0.85))
          .frame(width: Self.size.width, height: Self.size.height)
          .transition(.opacity)
      }
      // 屏幕那一圈（亮着、熄掉、锁屏都是它）
      Color.clear.frame(width: Self.size.width, height: Self.size.height)
        .paneSpot(Spot.screen, also: [Spot.island])
    }
    .frame(width: Self.size.width, height: Self.size.height, alignment: .topLeading)
    .clipped()
    .animation(
      reduceMotion ? nil : Style.Motion.settle.curve,
      value: ["\(display)", scheduleText, "\(stopOnLock)", "\(stopOnBattery)", "\(threshold)"]
    )
    .accessibilityHidden(true)
  }

  /// 刘海上：现在那一行展开成卡片，别的时候挂在两边；电量低停下的那一下岛上说为什么
  @ViewBuilder private var island: some View {
    if item == .keepAwakeLowBattery, stopOnBattery, step >= 2 {
      PaneNotice(content: Self.stopped(threshold), scale: IslandPane.scale)
        .frame(width: Self.size.width)
        .paneDim(in: [Spot.battery, Spot.island])
    } else if awake {
      KeepAwakePaneIsland(expanded: item == .keepAwakeNow)
        .id(item == .keepAwakeNow)
        .transition(.opacity)
    }
  }

  /// 停下时岛上那一条（同 KeepAwake 的说法）
  private static func stopped(_ threshold: Int) -> Island.Content {
    var content = Island.Content(
      title: "已停止保持唤醒", detail: "\(KeepAwake.Pause.battery(threshold).reason)", tone: .info,
      symbol: "cup.and.saucer.fill", leading: .tone)
    content.dwell = 3600
    return content
  }

  /// 一扇窗口在下载：电脑在干活
  private var download: some View {
    PaneWindow(title: Text("下载"), size: CGSize(width: 150, height: 58)) {
      HStack(spacing: 7) {
        PaneFileIcon(type: .diskImage).frame(width: 22, height: 22)
        VStack(alignment: .leading, spacing: 3) {
          Text(verbatim: "Xcode_27.dmg").font(.system(size: 7, weight: .semibold)).lineLimit(1)
          Capsule().fill(Color.primary.opacity(0.12)).frame(height: 3)
            .overlay(alignment: .leading) {
              Capsule().fill(Style.brand).frame(width: 64, height: 3)
            }
          Text("还剩 12 分钟").font(.system(size: 6)).foregroundStyle(.secondary).lineLimit(1)
        }
      }
      .padding(8)
    }
  }

  /// 程序坞：名单上的 App 开着（底下一个点）
  private var dock: some View {
    let others: [(String, String, Color)] = [
      ("com.apple.finder", "face.smiling", .blue), ("com.apple.Safari", "safari", .blue),
    ]
    let listed: [(String, String, Color)] = [
      ("com.apple.Terminal", "terminal", .gray),
      ("com.apple.QuickTimePlayerX", "play.rectangle.fill", .blue),
    ]
    return HStack(spacing: 4) {
      ForEach(others, id: \.0) { app in
        PaneAppIcon(bundle: app.0, symbol: app.1, color: app.2).frame(width: 20, height: 20)
      }
      HStack(spacing: 4) {
        ForEach(listed, id: \.0) { app in
          PaneAppIcon(bundle: app.0, symbol: app.1, color: app.2).frame(width: 20, height: 20)
            .overlay(alignment: .bottom) {
              Circle().fill(Color.primary.opacity(0.6)).frame(width: 2.5, height: 2.5).offset(y: 3)
            }
        }
      }
      .paneSpot(Spot.apps)
    }
    .padding(4)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .frame(width: Self.size.width)
    .offset(y: Self.size.height - 34)
  }

  /// 一天的时间条：设的时段亮着（定时关着时灰），「现在」一根竖线，下面周一到周日（勾了的亮）
  private var scheduleCard: some View {
    let width: CGFloat = 186
    let on = schedule.isOn
    let now = Self.mid(schedule)
    let today = Self.today(schedule)
    return VStack(alignment: .leading, spacing: 5) {
      HStack {
        Text(verbatim: schedule.summary).font(.system(size: 7, weight: .semibold)).lineLimit(1)
        Spacer(minLength: 4)
        if !on { Text("关").font(.system(size: 7)).foregroundStyle(.secondary) }
      }
      ZStack(alignment: .leading) {
        Capsule().fill(Color.primary.opacity(0.1))
        ForEach(Array(Self.spans(schedule).enumerated()), id: \.offset) { _, span in
          RoundedRectangle(cornerRadius: 2, style: .continuous)
            .fill(on ? Style.brand : Color.secondary.opacity(0.45))
            .frame(width: max(3, width * (span.upperBound - span.lowerBound)))
            .offset(x: width * span.lowerBound)
        }
        RoundedRectangle(cornerRadius: 1, style: .circular).fill(Color.primary)
          .frame(width: 1.5, height: 12)
          .offset(x: width * now - 0.75)
      }
      .frame(width: width, height: 6)
      HStack(spacing: 0) {
        ForEach(["0", "6", "12", "18", "24"], id: \.self) { hour in
          Text(verbatim: hour).font(.system(size: 5.5)).foregroundStyle(.tertiary)
            .frame(
              maxWidth: .infinity,
              alignment: hour == "0" ? .leading : (hour == "24" ? .trailing : .center))
        }
      }
      .frame(width: width)
      HStack(spacing: 7) {
        ForEach(KeepAwakePlan.Schedule.order, id: \.self) { weekday in
          let lit = schedule.weekdays.contains(weekday)
          Circle()
            .fill(lit && on ? Style.brand : Color.primary.opacity(lit ? 0.35 : 0.12))
            .frame(width: 5, height: 5)
            .overlay {
              if weekday == today {
                Circle().strokeBorder(Color.primary.opacity(0.6), lineWidth: 0.8).padding(-1.8)
              }
            }
        }
      }
    }
    .padding(8)
    .frame(width: width + 16, alignment: .leading)
    .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 8, style: .continuous))
    .overlay(RoundedRectangle(cornerRadius: 8, style: .continuous).hairlineBorder())
    .paneSpot(Spot.schedule)
  }

  /// 菜单栏下面一块电池：剩多少填多少（到了那一档红），旁边写百分比；一步步往下掉
  private var battery: some View {
    let percent = max(threshold + 20 - 10 * min(step, 2), 0)
    let width: CGFloat = 26
    let level = CGFloat(min(percent, 100)) / 100
    return HStack(spacing: 4) {
      HStack(spacing: 1) {
        ZStack(alignment: .leading) {
          RoundedRectangle(cornerRadius: 2.5, style: .continuous)
            .strokeBorder(Color.primary.opacity(0.5), lineWidth: 1)
          RoundedRectangle(cornerRadius: 1.5, style: .continuous)
            .fill(percent <= threshold ? Color(nsColor: .systemRed) : Color(nsColor: .systemGreen))
            .frame(width: max(2, (width - 4) * level))
            .padding(2)
        }
        .frame(width: width, height: 12)
        Capsule().fill(Color.primary.opacity(0.5)).frame(width: 1.5, height: 4)
      }
      Text(verbatim: "\(percent)%").font(.system(size: 8, weight: .semibold)).monospacedDigit()
    }
    .padding(.horizontal, 6)
    .frame(height: 20)
    .background(.regularMaterial, in: Capsule())
    .overlay(Capsule().hairlineBorder())
    .paneSpot(Spot.battery)
  }

  /// 锁上屏幕：盖一层、正中一把锁和时间
  private var lockScreen: some View {
    ZStack {
      Color.black.opacity(0.35)
      VStack(spacing: 4) {
        Image(systemName: "lock.fill").font(.system(size: 11, weight: .semibold))
        Text(verbatim: "10:24").font(.system(size: 24, weight: .semibold, design: .rounded))
      }
      .foregroundStyle(.white.opacity(0.9))
      .offset(y: -6)
    }
    .frame(width: Self.size.width, height: Self.size.height)
  }

  // MARK: 时段

  /// 设的时段在一天里占的几截（0 … 1）：全天整条，跨过半夜的分成两截，开始等于结束的没有
  static func spans(_ schedule: KeepAwakePlan.Schedule) -> [ClosedRange<Double>] {
    if schedule.allDay { return [0...1] }
    let start = Double(schedule.start) / 1440
    let end = Double(schedule.end) / 1440
    if start == end { return [] }
    return start < end ? [start...end] : [0...end, start...1]
  }

  /// 「今天」是周几：勾了的里面从周一数第一个（一天都没勾就是周一）
  static func today(_ schedule: KeepAwakePlan.Schedule) -> Int {
    KeepAwakePlan.Schedule.order.first(where: schedule.weekdays.contains) ?? 2
  }

  /// 「现在」那根线停在哪：时段的正中（没有时段停在中午）
  static func mid(_ schedule: KeepAwakePlan.Schedule) -> Double {
    guard let span = spans(schedule).last else { return 0.5 }
    return (span.lowerBound + span.upperBound) / 2
  }
}

/// 刘海上挂着的保持唤醒（摆出来的岛：右耳倒数一个小时；expanded：展开成卡片）
private struct KeepAwakePaneIsland: View {
  @State private var island: Island

  init(expanded: Bool) {
    let island = Island(
      showing: nil, geometry: IslandPane.geometry,
      activities: [KeepAwake.activity(until: .now.addingTimeInterval(3600), display: true) {}],
      drawnNotch: true, idleNotch: true)
    if expanded { island.expandActivity() }
    _island = State(initialValue: island)
  }

  var body: some View {
    IslandPaneMount(island: island, spot: KeepAwakePane.Spot.island)
  }
}
