// 设置 › 保持唤醒页头下面的演示（2026-12-17「设置的演示」第 9 批，mac-whisker/settings.md「设置的演示」）。
// 右边一小块屏幕：窗口里一条进度在走（电脑在干活），菜单栏右上一只杯子（保持唤醒中亮）；没人用的电脑先熄屏、再睡着（月亮）。几段：
// - 现在：左边一圈计时，开一段（选的那一档）走满之前屏幕一直亮，走满了熄屏、睡着；无限期的那一圈一直满着、不睡；
// - 屏幕也不熄：保持唤醒中时间走过去——开着屏幕一直亮；关着屏幕熄掉、进度照走（只防系统睡眠）；
// - 按时段自动：左边一天的时间条，设的时段亮着（跨过半夜的分成两截、全天整条），下面七个点是周一到周日、勾了的亮；
//   一根「现在」的竖线走过一天，进了时段屏幕亮、出了睡着；定时关着时整条灰、字是灰的；
// - 这些 App 开着时：左边名单里的几个 App 图标，第一个打开（底下一个点）屏幕醒着，退出后熄屏、睡着；名单空着时字是灰的。
// - 锁屏后停（2026-12-17 合进 0.11.1 的自动停 C1）：左边杯子 + 一把锁，锁上以后屏幕盖一层锁屏；开着时杯子灭、屏幕熄、睡着，
//   关着时杯子照亮、锁屏一直亮着；
// - 电量低时停：左边杯子 + 一节电池往下掉（阈值那一格画一道），掉到设的那一档时停、屏幕熄、睡着；再演一回开着低电量模式
//   （电池变黄）也停；关着时一直不睡。
// 打开这一页先演一遍「现在」，停在哪一行演哪一段（时段的「全天 / 从 / 到」也演时段），改了演一遍。
// 一切是摆出来的：不开保持唤醒、不读系统的睡眠设置、不写偏好；「开始」选的那一档、App 名单由页面传进来。
// 舞台外框、小屏幕和「停在哪一行」是几块演示共用的（Settings/DemoStage.swift）。

import SwiftUI

enum KeepAwakeDemoScene: Hashable {
  case now, display, schedule, apps
  /// 自动停：锁屏后停、电量低（或开着低电量模式）时停
  case stopOnLock, lowBattery

  /// 介绍页一直轮着演的
  static let sample: [Self] = [.now, .display, .schedule, .stopOnLock]
}

typealias KeepAwakeDemoFocus = DemoFocus<KeepAwakeDemoScene>

/// 舞台此刻的样子
struct KeepAwakeDemoFrame: Equatable {
  /// 屏幕：亮着、熄了（电脑醒着）、睡着了
  enum Screen: Equatable { case lit, dark, asleep }

  var screen = Screen.lit
  /// 计时那一圈走了多少（0 … 1）
  var ring = 0.0
  /// 保持唤醒中（菜单栏的杯子亮）
  var active = false
  /// 一天里的「现在」（0 … 1）
  var marker = 0.0
  /// 名单里第一个 App 开着
  var running = false
  /// 窗口里那条进度（电脑在干活）
  var work = 0.3
  /// 锁屏了（屏幕上盖一层锁屏）
  var locked = false
  /// 电池还剩多少（%；0 = 这一段不画电池）、开着低电量模式（电池变黄）
  var battery = 0
  var lowPower = false

  static func still(_ scene: KeepAwakeDemoScene) -> Self {
    switch scene {
    case .now: Self(ring: 0.6, active: true, work: 0.55)
    case .display: Self(ring: 1, active: true, work: 0.7)
    case .schedule: Self(active: true, marker: 0.5, work: 0.6)
    case .apps: Self(active: true, running: true, work: 0.6)
    case .stopOnLock: Self(screen: .asleep, work: 0.6, locked: true)
    case .lowBattery: Self(screen: .asleep, work: 0.6, battery: 20)
    }
  }
}

struct KeepAwakeDemo: View {
  /// 截图自检：摆一段的某一步（不演）
  let staged: (scene: KeepAwakeDemoScene, frame: KeepAwakeDemoFrame)?
  /// 「开始」选的那一档（KeepAwakePlan.presets 的下标）
  let preset: Int
  /// 「这些 App 开着时」的名单（bundle id）
  let apps: [String]
  /// 介绍页：照一组例子演（定时当成开着）
  var sample = false
  @Environment(KeepAwakeDemoFocus.self) private var focus: KeepAwakeDemoFocus?
  @Environment(\.accessibilityReduceMotion) private var reduceMotion
  @Environment(\.appearsActive) private var appearsActive
  @AppStorage(Prefs.keepAwakeDisplay) private var display = true
  @AppStorage(Prefs.keepAwakeSchedule) private var scheduleText = ""
  @AppStorage(Prefs.keepAwakeStopOnLock) private var stopOnLock = true
  @AppStorage(Prefs.keepAwakeStopOnLowBattery) private var stopOnBattery = true
  @AppStorage(Prefs.keepAwakeBatteryThreshold) private var threshold = 20
  @State private var shown: KeepAwakeDemoScene
  @State private var frame: KeepAwakeDemoFrame

  init(
    staged: (scene: KeepAwakeDemoScene, frame: KeepAwakeDemoFrame)? = nil, preset: Int,
    apps: [String], sample: Bool = false
  ) {
    self.staged = staged
    self.preset = preset
    self.apps = apps
    self.sample = sample
    _shown = State(initialValue: staged?.scene ?? .now)
    _frame = State(initialValue: staged?.frame ?? .still(.now))
  }

  private var schedule: KeepAwakePlan.Schedule {
    var schedule = KeepAwakePlan.Schedule.decode(scheduleText)
    if sample { schedule.isOn = true }
    return schedule
  }

  private var choice: (title: String, minutes: Int?) {
    let presets = KeepAwakePlan.presets
    return presets[min(max(preset, 0), presets.count - 1)]
  }

  private var play: KeepAwakeDemoFocus.Play {
    let values = [
      "\(display)", scheduleText, "\(preset)", apps.joined(separator: "|"), "\(sample)",
      "\(stopOnLock)", "\(stopOnBattery)", "\(threshold)",
    ]
    if let staged {
      return .init(
        scenes: [staged.scene], loops: false, token: nil, values: values, animates: false)
    }
    return focus?.now(rest: .now, values: values, canAnimate: !reduceMotion && appearsActive)
      ?? .init(scenes: [.now], loops: false, token: nil, values: values, animates: false)
  }

  var body: some View {
    DemoStage(caption: caption) {
      device
    } screen: {
      DemoDesk(menuBar: 9) { size in desk(size) }
    }
    .task(id: play) {
      await KeepAwakeDemoFocus.run(
        play, focus: focus,
        still: { scene in
          withTransaction(.instant) {
            shown = scene
            frame = staged?.frame ?? still(scene)
          }
        },
        cycle: { scene in await cycle(scene) })
    }
  }

  /// 静止帧按设置摆：屏幕也不熄关着时熄屏，定时关着时睡着，名单空着时睡着
  private func still(_ scene: KeepAwakeDemoScene) -> KeepAwakeDemoFrame {
    var frame = KeepAwakeDemoFrame.still(scene)
    switch scene {
    case .now: if choice.minutes == nil { frame.ring = 1 }
    case .display: if !display { frame.screen = .dark }
    case .schedule:
      frame.marker = Self.mid(schedule)
      if !inside(frame.marker) {
        frame.screen = .asleep
        frame.active = false
      }
    case .apps:
      if apps.isEmpty {
        frame.screen = .asleep
        frame.active = false
        frame.running = false
      }
    case .stopOnLock:
      // 关着：锁了照样醒着
      if !stopOnLock {
        frame.screen = .lit
        frame.active = true
      }
    case .lowBattery:
      frame.battery = threshold
      if !stopOnBattery {
        frame.screen = .lit
        frame.active = true
      }
    }
    return frame
  }

  // MARK: 一行字

  private var caption: Text {
    switch shown {
    case .now:
      return .demoCaption(
        String(localized: "开一段「\(choice.title)」"),
        result: choice.minutes == nil ? String(localized: "一直不睡") : String(localized: "到点前不睡"))
    case .display:
      return .demoCaption(
        String(localized: "保持唤醒中"),
        result: display ? String(localized: "屏幕一直亮") : String(localized: "屏幕熄、电脑醒着"))
    case .schedule:
      guard schedule.isOn else {
        return .demoCaption(String(localized: "按时段自动"), result: nil, unset: .off)
      }
      return .demoCaption(schedule.summary, result: String(localized: "自动不睡"))
    case .apps:
      guard let first = apps.first else {
        return .demoCaption(String(localized: "这些 App 开着时"), result: nil)
      }
      return .demoCaption(
        String(localized: "「\(AppIcons.name(for: first) ?? first)」开着"),
        result: String(localized: "不睡"))
    case .stopOnLock:
      return .demoCaption(
        String(localized: "锁上屏幕"),
        result: stopOnLock ? Self.stops : String(localized: "照旧不睡"))
    case .lowBattery:
      return .demoCaption(
        frame.lowPower
          ? String(
            localized: "keepAwake.demo.lowPower", defaultValue: "开着低电量模式",
            comment: "设置演示的说明（短说法）：开着低电量模式 → 保持唤醒停下")
          : String(localized: "电量掉到 \(threshold)%"),
        result: stopOnBattery ? Self.stops : String(localized: "照旧不睡"))
    }
  }

  private static var stops: String { String(localized: "停下，屏幕照常睡") }

  // MARK: 左边

  @ViewBuilder private var device: some View {
    switch shown {
    case .now, .display: ring
    case .schedule: day
    case .apps: appIcons
    case .stopOnLock, .lowBattery: stopping
    }
  }

  /// 自动停：左边杯子（保持唤醒中亮），右边一把锁或一节电池
  private var stopping: some View {
    HStack(spacing: 18) {
      Image(symbol: "kitty.keep.awake")
        .font(.system(size: 22, weight: .medium))
        .foregroundStyle(frame.active ? Style.brand : Color.secondary)
        .animation(Style.Curve.fadeIn, value: frame.active)
      if shown == .stopOnLock {
        Image(systemName: frame.locked ? "lock.fill" : "lock.open.fill")
          .font(.system(size: 24, weight: .medium))
          .foregroundStyle(.primary)
          .contentTransition(.symbolEffect(.replace))
          .frame(width: 36)
      } else {
        battery
      }
    }
  }

  /// 一节电池：剩多少填多少（低电量模式黄、到了阈值红），阈值那一格画一道竖线，下面写百分比
  private var battery: some View {
    let width: CGFloat = 56
    let level = CGFloat(min(max(frame.battery, 0), 100)) / 100
    let fill: Color =
      frame.lowPower
      ? Color(nsColor: .systemYellow)
      : (frame.battery <= threshold ? Color(nsColor: .systemRed) : Color(nsColor: .systemGreen))
    return VStack(spacing: 5) {
      HStack(spacing: 2) {
        ZStack(alignment: .leading) {
          RoundedRectangle(cornerRadius: 5, style: .continuous)
            .strokeBorder(Color.primary.opacity(0.5), lineWidth: 1.5)
          RoundedRectangle(cornerRadius: 3, style: .continuous)
            .fill(fill)
            .frame(width: max(2, (width - 6) * level))
            .padding(3)
          Rectangle().fill(Color.primary.opacity(0.6))
            .frame(width: 1, height: 20)
            .offset(x: 3 + (width - 6) * CGFloat(threshold) / 100)
        }
        .frame(width: width, height: 26)
        Capsule().fill(Color.primary.opacity(0.5)).frame(width: 3, height: 9)
      }
      Text(verbatim: "\(frame.battery)%")
        .font(.system(size: 10, weight: .medium))
        .monospacedDigit()
        .foregroundStyle(.secondary)
    }
    .animation(Style.Motion.settle.curve, value: frame.battery)
    .animation(Style.Curve.fadeIn, value: frame.lowPower)
  }

  /// 计时那一圈：中间一只杯子；无限期的一直满着
  private var ring: some View {
    ZStack {
      Circle().stroke(Color.primary.opacity(0.1), lineWidth: 5)
      Circle().trim(from: 0, to: frame.ring)
        .stroke(Style.brand, style: StrokeStyle(lineWidth: 5, lineCap: .round))
        .rotationEffect(.degrees(-90))
      Image(symbol: "kitty.keep.awake")
        .font(.system(size: 20, weight: .medium))
        .foregroundStyle(frame.active ? Style.brand : Color.secondary)
        .animation(Style.Curve.fadeIn, value: frame.active)
    }
    .frame(width: 60, height: 60)
  }

  /// 一天的时间条：时段亮着，「现在」一根竖线走过去；下面七个点是周一到周日
  private var day: some View {
    let width: CGFloat = 176
    let on = schedule.isOn
    return VStack(spacing: 10) {
      ZStack(alignment: .leading) {
        Capsule().fill(Color.primary.opacity(0.1))
        ForEach(Array(Self.spans(schedule).enumerated()), id: \.offset) { _, span in
          RoundedRectangle(cornerRadius: 3, style: .continuous)
            .fill(on ? Style.brand : Color.secondary.opacity(0.45))
            .frame(width: max(3, width * (span.upperBound - span.lowerBound)))
            .offset(x: width * span.lowerBound)
        }
        // 0、6、12、18 点的刻度
        ForEach(1..<4, id: \.self) { index in
          Rectangle().fill(Color.primary.opacity(0.25)).frame(width: 1, height: 4)
            .offset(x: width * CGFloat(index) / 4, y: 9)
        }
        RoundedRectangle(cornerRadius: 1, style: .circular)
          .fill(Color.primary)
          .frame(width: 2, height: 20)
          .offset(x: width * frame.marker - 1)
      }
      .frame(width: width, height: 10)
      HStack(spacing: 9) {
        ForEach(KeepAwakePlan.Schedule.order, id: \.self) { weekday in
          let lit = schedule.weekdays.contains(weekday)
          Circle()
            .fill(lit && on ? Style.brand : Color.primary.opacity(lit ? 0.35 : 0.12))
            .frame(width: 7, height: 7)
            .overlay {
              if weekday == Self.today(schedule) {
                Circle().strokeBorder(Color.primary.opacity(0.6), lineWidth: 1).padding(-2.5)
              }
            }
        }
      }
    }
    .animation(Style.Motion.glide.curve, value: frame.marker)
  }

  /// 名单里的几个 App（最多三个）；第一个打开时弹一下、底下一个点；名单空着画三个灰块
  private var appIcons: some View {
    HStack(spacing: 12) {
      ForEach(0..<3, id: \.self) { index in
        let bundleID = apps.indices.contains(index) ? apps[index] : nil
        Group {
          if let bundleID, let icon = AppIcons.icon(for: bundleID) {
            Image(nsImage: icon).resizable()
          } else {
            RoundedRectangle(cornerRadius: 7, style: .continuous)
              .fill(Color.primary.opacity(bundleID == nil ? 0.08 : 0.2))
          }
        }
        .frame(width: 32, height: 32)
        .scaleEffect(index == 0 && frame.running ? 1.08 : 1)
        .overlay(alignment: .bottom) {
          Circle().fill(Color.primary.opacity(0.55)).frame(width: 4, height: 4)
            .offset(y: 7)
            .opacity(index == 0 && frame.running && !apps.isEmpty ? 1 : 0)
        }
      }
    }
    .animation(Style.Motion.pop.curve, value: frame.running)
  }

  // MARK: 右边

  private func desk(_ size: CGSize) -> some View {
    ZStack(alignment: .topLeading) {
      // 窗口里那条进度：电脑醒着就走
      Capsule().fill(Color.black.opacity(0.1))
        .frame(width: 110, height: 5)
        .overlay(alignment: .leading) {
          Capsule().fill(Style.brand).frame(width: 110 * frame.work)
        }
        .position(x: 91, y: 54)
        .animation(Style.Motion.settle.curve, value: frame.work)
      // 菜单栏右上那只杯子：保持唤醒中亮
      Image(symbol: "kitty.keep.awake")
        .font(.system(size: 7, weight: .semibold))
        .foregroundStyle(frame.active ? Style.brand : Color.black.opacity(0.35))
        .position(x: size.width - 12, y: 4.5)
        .animation(Style.Curve.fadeIn, value: frame.active)
      // 锁屏：盖一层、正中一把锁（睡着时被下面那层盖住）
      ZStack {
        Color.black.opacity(0.3)
        Image(systemName: "lock.fill")
          .font(.system(size: 12, weight: .semibold))
          .foregroundStyle(.white.opacity(0.9))
          .position(x: size.width / 2, y: 22)
      }
      .opacity(frame.locked ? 1 : 0)
      .animation(Style.Curve.fadeIn, value: frame.locked)
      Color.black
        .opacity(frame.screen == .lit ? 0 : (frame.screen == .dark ? 0.6 : 0.86))
        .animation(Style.Motion.settle.curve, value: frame.screen)
      Image(systemName: "moon.zzz.fill")
        .font(.system(size: 18))
        .foregroundStyle(.white.opacity(0.85))
        .position(x: size.width / 2, y: size.height / 2)
        .opacity(frame.screen == .asleep ? 1 : 0)
        .animation(Style.Curve.fadeIn, value: frame.screen)
    }
    .frame(width: size.width, height: size.height)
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

  /// 静止帧里「现在」停在哪：时段的正中（没有时段停在中午）
  static func mid(_ schedule: KeepAwakePlan.Schedule) -> Double {
    guard let span = spans(schedule).last else { return 0.5 }
    return (span.lowerBound + span.upperBound) / 2
  }

  /// 这一刻在不在时段里（今天勾了才算）
  private func inside(_ marker: Double) -> Bool {
    schedule.isOn && schedule.weekdays.contains(Self.today(schedule))
      && Self.spans(schedule).contains { $0.contains(marker) }
  }

  // MARK: 演

  private func cycle(_ scene: KeepAwakeDemoScene) async {
    let pause = KeepAwakeDemoFocus.pause
    withTransaction(.instant) {
      shown = scene
      frame = KeepAwakeDemoFrame()
    }
    guard await pause(400) else { return }
    switch scene {
    case .now:
      frame.active = true
      if choice.minutes == nil {
        withAnimation(Style.Motion.settle.curve) { frame.ring = 1 }
        for _ in 0..<4 {
          frame.work += 0.15
          guard await pause(600) else { return }
        }
      } else {
        // 一格格走满那一圈：这段时间里屏幕一直亮、进度照走
        for step in 1...4 {
          withAnimation(Style.Motion.settle.curve) { frame.ring = Double(step) / 4 }
          frame.work += 0.15
          guard await pause(600) else { return }
        }
        frame.active = false
        guard await pause(700) else { return }
        frame.screen = .dark
        guard await pause(900) else { return }
        frame.screen = .asleep
      }
      guard await pause(1400) else { return }
    case .display:
      frame.active = true
      withAnimation(Style.Motion.settle.curve) { frame.ring = 1 }
      guard await pause(900) else { return }
      if !display { frame.screen = .dark }
      for _ in 0..<5 {
        frame.work += 0.12
        guard await pause(500) else { return }
      }
      guard await pause(900) else { return }
    case .schedule:
      // 「现在」走过一天：一格三个钟头，进了时段亮、出了睡着
      for step in 0...8 {
        let marker = Double(step) / 8
        frame.marker = marker
        let awake = inside(marker)
        frame.active = awake
        frame.screen = awake ? .lit : .asleep
        if awake { frame.work = min(1, frame.work + 0.08) }
        guard await pause(480) else { return }
      }
      guard await pause(900) else { return }
    case .apps:
      frame.screen = .asleep
      guard await pause(700) else { return }
      guard !apps.isEmpty else {
        _ = await pause(1200)
        return
      }
      frame.running = true
      frame.active = true
      frame.screen = .lit
      for _ in 0..<3 {
        frame.work += 0.12
        guard await pause(500) else { return }
      }
      frame.running = false
      frame.active = false
      guard await pause(600) else { return }
      frame.screen = .dark
      guard await pause(800) else { return }
      frame.screen = .asleep
      guard await pause(1200) else { return }
    case .stopOnLock:
      frame.active = true
      frame.work = 0.4
      guard await pause(800) else { return }
      frame.locked = true
      guard await pause(600) else { return }
      guard await stopOrNot(stopOnLock) else { return }
    case .lowBattery:
      // 电量一格格往下掉到设的那一档；再演一回开着低电量模式
      frame.active = true
      withTransaction(.instant) { frame.battery = threshold + 20 }
      for step in 1...2 {
        guard await pause(600) else { return }
        frame.battery = threshold + 20 - 10 * step
        frame.work += 0.1
      }
      guard await pause(500), await stopOrNot(stopOnBattery) else { return }
      withTransaction(.instant) {
        frame = KeepAwakeDemoFrame(active: true, work: 0.4, battery: 60)
      }
      guard await pause(700) else { return }
      frame.lowPower = true
      guard await pause(600), await stopOrNot(stopOnBattery) else { return }
    }
    _ = await pause(400)
  }

  /// 自动停那一下：开着就停（杯子灭、熄屏、睡着），关着照旧醒着、进度照走
  private func stopOrNot(_ stops: Bool) async -> Bool {
    let pause = KeepAwakeDemoFocus.pause
    guard stops else {
      for _ in 0..<3 {
        frame.work += 0.1
        guard await pause(500) else { return false }
      }
      return await pause(600)
    }
    frame.active = false
    guard await pause(700) else { return false }
    frame.screen = .dark
    guard await pause(800) else { return false }
    frame.screen = .asleep
    return await pause(1200)
  }
}
